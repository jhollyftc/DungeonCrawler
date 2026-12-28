using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    /// <summary>
    /// Draws dungeon geometry and props with Graphics.RenderMeshInstanced.
    ///
    /// Culling and batching are DECOUPLED (the fix for tiny fragmented batches):
    ///   - Instances are grouped into big batches by (mesh, submesh, material)
    ///     only — NOT by chunk — so draw submissions consolidate (few large
    ///     RenderMeshInstanced calls instead of thousands of ~25-instance ones).
    ///   - Culling is per-instance each frame by DISTANCE and FRUSTUM: visible
    ///     instances are packed into a reusable scratch array and drawn. No
    ///     chunk-boundary slop, so the render distance is a true radius.
    ///     (It is a linear scan, not a spatial grid — an earlier version of this
    ///     comment claimed a grid and a `cullCellSize` field was plumbed through
    ///     for one, but neither ever existed. Removed rather than left to be
    ///     believed; a spatial grid is still the right move if the scan ever
    ///     shows up in a profile.)
    ///   - BOTH culls are ours to do. Unity culls a RenderMeshInstanced call as a
    ///     UNIT against RenderParams.worldBounds, and batches here are deliberately
    ///     not chunk-keyed, so those bounds span the whole dungeon and never reject
    ///     anything. Nothing is culled by the engine on this path.
    ///
    /// Usage unchanged: AddInstance(prefab, matrix) repeatedly, then Commit()
    /// (idempotent/additive — call after each placement pass).
    ///
    /// Visual only; collision comes from the greybox mesh. Batches aren't
    /// serialized — regenerate after a recompile.
    /// </summary>
    [ExecuteAlways]
    public class InstancedDungeonRenderer : MonoBehaviour
    {
        [Tooltip("True cull radius in meters. Instances beyond this from the camera aren't drawn. Pair with fog fading to dark before this distance. 0 = draw everything.")]
        public float renderDistance = 45f;

        [Tooltip("Radius within which instances are allowed to CAST shadows, in meters. Much shorter than renderDistance on purpose — a point light's shadows are a 6-face cubemap, so every casting instance is rasterized six times per shadow-casting torch.\n\nSize it to the URP asset's Shadow Distance plus a small margin: past that nothing it casts can land anywhere visible. 0 = casters are not distance-limited (the old behaviour).")]
        public float shadowDistance = 18f;

        [Tooltip("Skip instances outside the camera frustum.\n\nThis path gets NO frustum culling from Unity: RenderMeshInstanced culls per DRAW against worldBounds, and batches here span the whole dungeon, so everything within renderDistance was submitted whether or not it was behind you. Off = that old behaviour.\n\nShadow casters are deliberately exempt — one behind the camera still throws its shadow into view.")]
        public bool frustumCull = true;

        [Tooltip("Skip instances in cells you cannot reach without walking a long way — occlusion culling, computed from the GRID rather than from geometry. In a corridor the frustum is far wider than what you can actually see, and almost everything in it is behind a wall.\n\nOff restores frustum + distance only.")]
        public bool occlusionCull = true;

        /// <summary>
        /// Set by DungeonVisualizer at generation. Null = occlusion culling is inert, which is the
        /// correct behaviour rather than a failure: it fails OPEN and everything draws.
        /// </summary>
        [System.NonSerialized] public DungeonVisibility visibility;

        class Batch
        {
            public Mesh Mesh;
            public HashSet<int> Animated;
            public Mesh Distant;
            public float SwitchSq;
            public Matrix4x4[] FarScratch;
            public bool TileWasDistant;
            public Mesh ShadowProxy;
            public bool UsingShadowProxy;
            public bool[] DistantTiles;
            public float TileReturnSq;
            public List<CrawlwayPortals.Tile> Tiles;
            public int Submesh;
            public Material Material;
            public bool CastShadows = true;                       // receiveShadows stays true for ALL batches
            public List<Matrix4x4> All = new List<Matrix4x4>();  // every instance
            public List<Vector3> Positions = new List<Vector3>(); // parallel, for culling
            /// <summary>Flat grid cell per instance, resolved ONCE at AddInstance. -1 = off-grid.</summary>
            public List<int> Cells = new List<int>();
            public Matrix4x4[] Scratch;                           // per-frame visible set
            public Matrix4x4[] ShadowScratch;                     // per-frame CASTING subset
            public Bounds Bounds;
            public bool HasBounds;
            public readonly List<Bounds> WorldBoxes = new();
        }

        class Proto
        {
            public bool Prisoner;
            public List<(Mesh mesh, int submesh, Material mat, Matrix4x4 local)> Parts
                = new List<(Mesh, int, Material, Matrix4x4)>();
        }

        // CastShadows is part of the key: shadow-casting and non-casting
        // instances of the same (mesh, submesh, material) must live in
        // separate batches, since the flag maps to a per-RenderParams mode.
        struct BatchKey : System.IEquatable<BatchKey>
        {
            public Mesh Mesh; public int Submesh; public Material Mat; public bool CastShadows;
            public Mesh Distant;
            public float SwitchSq;
            public bool IsTube;
            public bool Equals(BatchKey o) =>
                Mesh == o.Mesh && Submesh == o.Submesh && Mat == o.Mat && CastShadows == o.CastShadows
                && Distant == o.Distant && SwitchSq == o.SwitchSq && IsTube == o.IsTube;
            public override int GetHashCode() =>
                (Mesh ? Mesh.GetHashCode() : 0) ^ (Mat ? Mat.GetHashCode() * 397 : 0) ^ Submesh * 31
                ^ (CastShadows ? 0x10000 : 0) ^ (IsTube ? 0x20000 : 0)
                ^ (Distant ? Distant.GetHashCode() : 0) ^ SwitchSq.GetHashCode();
            public override bool Equals(object o) => o is BatchKey k && Equals(k);
        }

        // NAMED MARKERS BECAUSE THE TWO HALVES OF Update() ANSWER DIFFERENT QUESTIONS AND A
        // SINGLE TIMING CANNOT SEPARATE THEM. "Cull" is the per-instance scan whose cost decides
        // whether a spatial grid is worth building; "Submit" is the RenderMeshInstanced calls,
        // which are bounded by batch count rather than instance count. Without the split you get
        // one number for InstancedDungeonRenderer.Update and no way to act on it.
        //
        // They exist so the question can be answered WITHOUT deep profiling, which inflates every
        // managed call and made a List indexer look like 0.73ms across 19k calls — a measurement
        // dominated by the act of measuring. These cost a few nanoseconds when nothing is
        // recording, so they can stay in permanently.
        static readonly ProfilerMarker s_Cull = new ProfilerMarker("Instanced.Cull");
        static readonly ProfilerMarker s_Submit = new ProfilerMarker("Instanced.Submit");
        static readonly ProfilerMarker s_Visibility = new ProfilerMarker("Instanced.VisibilityFill");

        // Reused: CalculateFrustumPlanes(Camera) allocates a fresh array per call, and the plane
        // components are unpacked into flats so the inner loop touches no struct properties.
        readonly Plane[] frustumPlanes = new Plane[6];
        readonly float[] planeNX = new float[6], planeNY = new float[6],
                         planeNZ = new float[6], planeD = new float[6];

        readonly List<Batch> batches = new List<Batch>();
        readonly Dictionary<GameObject, Proto> protoCache = new Dictionary<GameObject, Proto>();
        readonly Dictionary<BatchKey, Batch> batchLookup = new Dictionary<BatchKey, Batch>();
        readonly Dictionary<Mesh, RoomStyle.TileDetail> tileDetails = new();
        bool splitTileBatches;

        // Configure once before registration. Kit entries may point straight to an FBX
        // or use prefab wrappers, so resolve these by the imported mesh reference.
        readonly Dictionary<Mesh, Mesh> shadowProxies = new();

        public void SetTileDetails(RoomStyle.TileDetail[] entries, bool split,
            RoomStyle.TileDetail[] structures = null, bool simplifyShadows = false,
            RoomStyle.TileDetail[] props = null)
        {
            splitTileBatches = split;
            tileDetails.Clear();
            shadowProxies.Clear();
            RegisterDetails(entries, false);
            RegisterDetails(structures, simplifyShadows);
            RegisterDetails(props, false);
        }

        void RegisterDetails(RoomStyle.TileDetail[] entries, bool simplifyShadows)
        {
            if (entries == null) return;
            foreach (var entry in entries)
                if (entry.source && entry.distant && entry.distance >= 6f &&
                    entry.distant.subMeshCount == entry.source.subMeshCount)
                {
                    tileDetails[entry.source] = entry;
                    if (simplifyShadows) shadowProxies[entry.source] = entry.distant;
                }
        }

        public int InstanceCount { get; private set; }
        readonly Dictionary<(Mesh, Material), RoomStyle.ArchitecturalVariant> architecture = new();
        // Consumed once when KitSurface registers the faces after enumeration.
        readonly Dictionary<(GameObject, Matrix4x4), Mesh> surfaceOverrides = new();
        internal Mesh SurfaceOverride(GameObject prefab, Matrix4x4 placement) =>
            surfaceOverrides.TryGetValue((prefab, placement), out var mesh) ? mesh : null;
        internal void FinishSurfaces() => surfaceOverrides.Clear();
        int architectureSalt;
        Vector3 architectureOrigin;

        // Called after SetTileDetails. Inherit the authored switch distance and
        // shadow policy, but never swap a damaged piece back to its intact shape.
        public void SetArchitecture(RoomStyle.ArchitecturalVariant[] variants, int seed, int depth, Vector3 origin)
        {
            architecture.Clear();
            surfaceOverrides.Clear();
            architectureSalt = unchecked(seed + depth * 486187739);
            architectureOrigin = origin;
            if (variants == null) return;
            foreach (var v in variants)
            {
                if (!v.source || !v.material || !v.replacement || v.percent <= 0 ||
                    v.source.subMeshCount != 1 || v.replacement.subMeshCount != 1) continue;
                if (tileDetails.TryGetValue(v.source, out var detail))
                {
                    if (!v.distant || v.distant.subMeshCount != 1) continue;
                    detail.source = v.replacement;
                    detail.distant = v.distant;
                    tileDetails[v.replacement] = detail;
                    if (shadowProxies.ContainsKey(v.source)) shadowProxies[v.replacement] = v.distant;
                }
                architecture[(v.source, v.material)] = v;
            }
        }

        Mesh ArchitecturalMesh(Mesh source, Material material, Matrix4x4 placement)
        {
            if (!architecture.TryGetValue((source, material), out var variant)) return source;
            if (variant.percent >= 100) return variant.replacement;
            Vector3 position = placement.GetColumn(3);
            var key = Vector3Int.RoundToInt((position - architectureOrigin) * 10f);
            return Stonework.Roll(key, architectureSalt) < variant.percent ? variant.replacement : source;
        }

        public int BatchCount => batches.Count;

        // The main view's visibility grid does not include the far side of a recall portal.
        internal void CollectPortalRoom(RecallWindow window,Vector3 at,float range)
        {
            foreach(var b in batches){
                if(!b.Mesh || !b.Material || b.Bounds.SqrDistance(at)>range*range)continue;
                for(int i=0;i<b.All.Count;i++){
                    if(b.WorldBoxes[i].SqrDistance(at)>range*range)continue;
                    window.Add(b.Mesh,b.Material,b.Submesh,b.All[i],b.WorldBoxes[i]);
                }
            }
        }
        internal WallStories wallStories;

        public void Clear()
        {
            surfaceOverrides.Clear();
            batches.Clear();
            protoCache.Clear();
            batchLookup.Clear();
            InstanceCount = 0;
        }

        /// <summary>
        /// `replaceMat`/`withMat` swap ONE of the prefab's materials for this placement —
        /// the seam for per-instance appearance without giving up instancing. There's no
        /// MaterialPropertyBlock here to tint (nothing renders through the prefab's
        /// MeshRenderer; it's only harvested once into a Proto), so varying a material
        /// means varying the MATERIAL — and BatchKey already includes it, so a swapped
        /// material simply lands in its own batch and draws its own colour for free.
        /// Callers are expected to hand in a CACHED variant per distinct look, or every
        /// placement becomes its own batch.
        /// </summary>
        public void AddInstance(GameObject prefab, Matrix4x4 placement, bool castShadows = true,
                                Material replaceMat = null, Material withMat = null,
                                CrawlwayPortals.Tile crawlway = null, Stonework.Pick finish = default, int glowcapYield = 0)
        {
            if (prefab == null) return;
            if (!protoCache.TryGetValue(prefab, out Proto proto))
            {
                proto = BuildProto(prefab);
                protoCache[prefab] = proto;
            }

            var detail = crawlway != null ? prefab.GetComponent<CrawlwayDetail>() : null;
            GlowcapPatch.Bundle bundle = null;
            foreach (var part in proto.Parts)
            {
                Material mat = (replaceMat != null && withMat != null && part.mat == replaceMat)
                    ? withMat : part.mat;
                if (finish.palette != null) mat = finish.Apply(part.mesh, mat);

                var mesh = crawlway == null ? ArchitecturalMesh(part.mesh, mat, placement) : part.mesh;
                if (wallStories != null && finish.palette != null)
                    wallStories.Offer(finish, part.mesh, mat, mesh != part.mesh);
                if (finish.palette != null && part.mesh == finish.palette.masonry &&
                    mesh != part.mesh && proto.Parts.Count == 1)
                    surfaceOverrides[(prefab, placement)] = mesh;
                // Detach just the edible part, even for composite tables and wall stories.
                if(Application.isPlaying && (Campaign.Active || glowcapYield>0 && !CoopSession.Live) &&
                    mesh.name=="Glowcaps"){
                    if(part.submesh==0){
                        if(glowcapYield>0)bundle ??= new GlowcapPatch.Bundle(glowcapYield);
                        GlowcapPatch.Place(transform,placement*part.local,mesh,mat,castShadows,bundle);
                    }
                    continue;
                }
                var key = new BatchKey { Mesh = mesh, Submesh = part.submesh, Mat = mat, CastShadows = castShadows };
                key.IsTube = crawlway != null;
                if (detail && detail.source == part.mesh && detail.distant &&
                    detail.distant.subMeshCount == part.mesh.subMeshCount)
                {
                    key.Distant = detail.distant;
                    key.SwitchSq = detail.distance * detail.distance;
                }
                // Keep unchanged mortar, water and grate sections in one draw.
                else if (!key.IsTube && tileDetails.TryGetValue(mesh, out var tile) &&
                         tile.distant.GetIndexCount(part.submesh) < mesh.GetIndexCount(part.submesh))
                {
                    key.Distant = tile.distant;
                    key.SwitchSq = tile.distance * tile.distance;
                }
                if (!batchLookup.TryGetValue(key, out Batch b))
                {
                    b = new Batch { Mesh = mesh, Submesh = part.submesh, Material = mat, CastShadows = castShadows,
                        Distant = key.Distant, SwitchSq = key.SwitchSq,
                        Tiles = key.IsTube ? new List<CrawlwayPortals.Tile>() : null };
                    if (!key.IsTube && key.Distant)
                    {
                        // Leave half a metre between transitions so a small camera
                        // movement near the threshold can't repeatedly swap a tile.
                        float returnDistance = Mathf.Sqrt(key.SwitchSq) - .5f;
                        b.TileReturnSq = returnDistance * returnDistance;
                        if (castShadows && shadowProxies.TryGetValue(mesh, out var proxy) &&
                            proxy == key.Distant)
                            b.ShadowProxy = proxy;
                    }
                    batchLookup[key] = b;
                    batches.Add(b);
                }

                Matrix4x4 m = placement * part.local;
                Vector3 p = m.GetColumn(3);
                if (proto.Prisoner && part.submesh == WindowPrisoner.Slot)
                    RegisterPrisoner(b,m,mat);
                b.All.Add(m);
                b.Tiles?.Add(crawlway);
                b.Positions.Add(p);
                // Resolved once, here, rather than per frame: the world-to-cell conversion is a
                // divide and three floors, which is nothing once and ~20k times a frame is not.
                b.Cells.Add(visibility != null ? visibility.IndexOf(p) : -1);

                // Bound the actual geometry, including off-centre pivots and rotated
                // non-uniform scales. Include both LODs and leave room for outlines.
                Bounds local = mesh.bounds;
                if (b.Distant) local.Encapsulate(b.Distant.bounds);
                Vector3 e = local.extents;
                Vector3 extent = new Vector3(
                    Mathf.Abs(m.m00)*e.x + Mathf.Abs(m.m01)*e.y + Mathf.Abs(m.m02)*e.z,
                    Mathf.Abs(m.m10)*e.x + Mathf.Abs(m.m11)*e.y + Mathf.Abs(m.m12)*e.z,
                    Mathf.Abs(m.m20)*e.x + Mathf.Abs(m.m21)*e.y + Mathf.Abs(m.m22)*e.z);
                var bb = new Bounds(m.MultiplyPoint3x4(local.center), (extent + Vector3.one * .2f) * 2f);
                b.WorldBoxes.Add(bb);
                bb.Encapsulate(p); // Whole-batch distance rejection uses pivots.
                if (!b.HasBounds) { b.Bounds = bb; b.HasBounds = true; }
                else b.Bounds.Encapsulate(bb);
            }
            InstanceCount++;
        }

        internal void BuildEffects(RoomStyle style, int salt)
        {
            var fx = gameObject.AddComponent<DungeonEffects>();
            fx.Initialize(style, salt);
            foreach (var patch in GetComponentsInChildren<GlowcapPatch>(true))
                if (patch.Grouped) fx.RegisterHarvest(patch);
            foreach (var b in batches)
                fx.Register(b.Mesh, b.Material, b.Submesh, b.All, b.Tiles);
        }

        public void Commit()
        {
            // Ensure each batch has a scratch buffer big enough for all its
            // instances (worst case: everything visible).
            foreach (var b in batches)
            {
                if (b.Scratch == null || b.Scratch.Length < b.All.Count)
                    b.Scratch = new Matrix4x4[b.All.Count];
                if (b.CastShadows && (b.ShadowScratch == null || b.ShadowScratch.Length < b.All.Count))
                    b.ShadowScratch = new Matrix4x4[b.All.Count];
            }
        }

        void RegisterPrisoner(Batch batch, Matrix4x4 placement, Material material)
        {
            int index = batch.All.Count;
            WindowPrisoner.Register(transform,placement,material,active =>
            {
                if (active) (batch.Animated ??= new HashSet<int>()).Add(index);
                else if (batch.Animated != null && batch.Animated.Remove(index) && batch.Animated.Count == 0)
                    batch.Animated = null;
            });
        }

        Proto BuildProto(GameObject prefab)
        {
            var proto = new Proto { Prisoner = Application.isPlaying && prefab.name == WindowPrisoner.WallName };
            Transform root = prefab.transform;
            Matrix4x4 rootCorrection =
                Matrix4x4.TRS(Vector3.zero, root.rotation, root.lossyScale) * root.worldToLocalMatrix;

            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;

                Matrix4x4 local = rootCorrection * mf.transform.localToWorldMatrix;
                Material[] mats = mr.sharedMaterials;
                int subCount = Mathf.Min(mf.sharedMesh.subMeshCount, mats.Length);
                for (int s = 0; s < subCount; s++)
                {
                    Material mat = mats[s];
                    if (mat == null) continue;
                    if (!mat.enableInstancing)
                    {
                        mat.enableInstancing = true;
                        Debug.LogWarning($"[Instanced] Enabled GPU Instancing on material '{mat.name}'. Consider ticking it in the material asset.");
                    }
                    proto.Parts.Add((mf.sharedMesh, s, mat, local));
                }
            }

            if (proto.Parts.Count == 0)
                Debug.LogWarning($"[Instanced] Prefab '{prefab.name}' has no MeshRenderer parts to instance.");
            return proto;
        }

        void Update()
        {
            Vector3 camPos = Vector3.zero;
            bool haveCam = false;
            Camera cam = null;
            if (Application.isPlaying)
            {
                var mc = Camera.main;
                if (mc != null) { cam = mc; camPos = mc.transform.position; haveCam = true; }
            }
#if UNITY_EDITOR
            else
            {
                var sv = UnityEditor.SceneView.lastActiveSceneView;
                if (sv != null && sv.camera != null)
                { cam = sv.camera; camPos = sv.camera.transform.position; haveCam = true; }
            }
#endif
            bool cull = haveCam && renderDistance > 0f;
            float maxSq = renderDistance * renderDistance;

            // PER-INSTANCE FRUSTUM CULLING, WHICH THIS PATH OTHERWISE GETS NONE OF.
            //
            // Unity frustum-culls a RenderMeshInstanced call as a UNIT against
            // RenderParams.worldBounds. Batching here is deliberately not chunk-keyed, so those
            // bounds span the WHOLE DUNGEON and always intersect the frustum — meaning every
            // instance inside renderDistance was submitted regardless of whether it sat behind
            // the camera. Not "poorly culled": not culled at all. Same root cause as the shadow
            // re-submission above, and the reason renderDistance had to be generous enough for
            // the longest sightline while paying for a full sphere of geometry in every view.
            //
            // The plane components are unpacked into flat floats once per frame rather than
            // calling Plane.GetDistanceToPoint per instance: this runs over ~20k instances every
            // frame on the main thread, which is already the busier half of the frame.
            // Rebuilt only when the viewer crosses a cell boundary — RefreshFor early-outs
            // otherwise, so this is a Vector3Int compare on the frames it does nothing.
            bool occlude = haveCam && occlusionCull && visibility != null;
            if (occlude)
            {
                // Its own marker because it is SPIKY, not steady: it does nothing on most frames
                // and runs a whole flood fill on the ones where you cross a cell boundary. Averaged
                // into the cull scan it would look like noise; on its own, a hitch every few
                // metres of walking is visible as exactly that.
                s_Visibility.Begin();
                visibility.RefreshFor(camPos);
                s_Visibility.End();
            }

            bool frustum = haveCam && frustumCull && cam != null;
            if (frustum)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
                if (occlude && Application.isPlaying && visibility.CavernHidesKit(camPos, frustumPlanes)) return;
                for (int p = 0; p < 6; p++)
                {
                    Vector3 n = frustumPlanes[p].normal;
                    planeNX[p] = n.x; planeNY[p] = n.y; planeNZ[p] = n.z;
                    planeD[p] = frustumPlanes[p].distance;
                }
            }

            // SHADOW CASTING IS SUBMITTED SEPARATELY, ON A SHORTER RADIUS, WITH ITS OWN
            // TIGHT BOUNDS — and both halves of that are load-bearing.
            //
            // Unity culls a RenderMeshInstanced call as a UNIT against RenderParams.worldBounds;
            // there is no per-instance culling on the engine side (the renderDistance pack loop
            // below is us doing it ourselves, and only against the CAMERA). Batching here is
            // deliberately not chunk-keyed, so a batch's bounds span the WHOLE DUNGEON — which
            // means a casting batch intersects every torch's shadow volume and cannot be culled
            // out of any of them. A point light's shadows are a 6-face cubemap, so at N casting
            // torches the entire renderDistance set was being rasterized 6N times, against a URP
            // Shadow Distance far shorter than renderDistance. Measured at 6 casters: 1479
            // instanced draws for 21.4k instances (~14.5 per call) where the lit pass alone runs
            // ~37 per call, and 166M triangles against a 114M baseline.
            //
            // So casting batches now draw twice: the lit set with casting OFF, and a much smaller
            // near-camera subset as ShadowsOnly. The tight bounds is the half that is easy to skip
            // and does most of the work — with whole-dungeon bounds the shadow draw is still
            // submitted to every face regardless of how few instances it holds.
            float shadowRadius = shadowDistance;
            // Clamped to renderDistance because the whole-batch early-out below tests against
            // renderDistance: a caster past it is skipped entirely, so a larger shadow radius
            // would silently claim a range it cannot actually serve.
            if (cull && shadowRadius > renderDistance) shadowRadius = renderDistance;
            bool splitShadows = haveCam && shadowRadius > 0f;
            float shadowSq = shadowRadius * shadowRadius;

            for (int i = 0; i < batches.Count; i++)
            {
                Batch b = batches[i];
                int total = b.All.Count;
                if (total == 0 || !b.HasBounds) continue;
                if (b.Scratch == null || b.Scratch.Length < total) b.Scratch = new Matrix4x4[total];

                // Whole batch beyond range? skip without touching instances.
                if (cull && b.Bounds.SqrDistance(camPos) > maxSq) continue;

                bool splitThis = b.CastShadows && splitShadows;
                if (splitThis && (b.ShadowScratch == null || b.ShadowScratch.Length < total))
                    b.ShadowScratch = new Matrix4x4[total];

                // Pack visible instances into the scratch buffer, and the casting subset into
                // its own. The straight copy survives only where neither cull applies.
                int visible = 0, casting = 0, distant = 0;
                bool useDetail = haveCam && b.Distant != null;
                bool grouped = useDetail && b.TileReturnSq > 0 && !splitTileBatches;
                float switchSq = grouped && b.TileWasDistant ? b.TileReturnSq : b.SwitchSq;
                bool allDistant = grouped;
                // The simplified silhouette can self-shadow the original surface up close.
                // Keep the entire caster batch detailed near the player, including behind them.
                bool useProxy = splitThis && b.ShadowProxy != null;
                float proxySwitchSq = b.SwitchSq * (b.UsingShadowProxy ? .5f * .5f : .55f * .55f);
                if (useDetail && !grouped && (b.FarScratch == null || b.FarScratch.Length < total))
                {
                    b.FarScratch = new Matrix4x4[total];
                    if (b.TileReturnSq > 0) b.DistantTiles = new bool[total];
                }
                var tiles = occlude && !visibility.FailedOpen ? b.Tiles : null;
                int frame = tiles != null ? Time.frameCount : 0;
                Vector3 sMin = Vector3.zero, sMax = Vector3.zero;

                s_Cull.Begin();
                if (!cull && !splitThis && !frustum && !occlude && !useDetail && b.Animated == null)
                {
                    visible = total;
                    b.All.CopyTo(b.Scratch);
                }
                else
                {
                    var positions = b.Positions;
                    var all = b.All;
                    var cells = b.Cells;
                    for (int k = 0; k < total; k++)
                    {
                        if (b.Animated != null && b.Animated.Contains(k)) continue;
                        Vector3 p = positions[k];
                        Vector3 d = p - camPos;
                        float dsq = d.x * d.x + d.y * d.y + d.z * d.z;
                        if (cull && dsq > maxSq) continue;

                        // SHADOW CASTERS ARE PACKED BEFORE THE FRUSTUM TEST AND ARE NEVER SUBJECT
                        // TO IT. A caster standing behind the camera still throws a shadow INTO
                        // view — that is most of what a torch behind you is doing — so frustum
                        // culling the shadow set would delete shadows whose casters simply happen
                        // to be off screen, which reads as objects losing their shadow when you
                        // turn. The two subsets are therefore no longer nested: shadow is
                        // distance-only, lit is distance AND frustum.
                        if (splitThis && dsq <= shadowSq)
                        {
                            if (dsq < proxySwitchSq) useProxy = false;
                            b.ShadowScratch[casting] = all[k];
                            Bounds box = b.WorldBoxes[k];
                            if (casting == 0) { sMin = box.min; sMax = box.max; }
                            else { sMin = Vector3.Min(sMin, box.min); sMax = Vector3.Max(sMax, box.max); }
                            casting++;
                        }

                        // OCCLUSION BEFORE FRUSTUM, because it is one array index against up to
                        // six plane tests, and in a corridor it rejects the larger share. Like the
                        // frustum test it applies to the LIT set only — a caster behind a wall can
                        // still throw a shadow through a doorway into view.
                        if (occlude && !visibility.IsVisible(cells[k])) continue;

                        // Project each box onto the frustum plane normal. A batch-wide
                        // sphere overestimates thin objects such as floors and grates.
                        if (frustum)
                        {
                            Bounds box = b.WorldBoxes[k];
                            Vector3 c = box.center, e = box.extents;
                            bool outside = false;
                            for (int q = 0; q < 6; q++)
                            {
                                float x = planeNX[q], y = planeNY[q], z = planeNZ[q];
                                float r = Mathf.Abs(x)*e.x + Mathf.Abs(y)*e.y + Mathf.Abs(z)*e.z;
                                if (x*c.x + y*c.y + z*c.z + planeD[q] < -r) { outside = true; break; }
                            }
                            if (outside) continue;
                        }

                        if (tiles != null && !tiles[k].Visible(camPos, frame)) continue;
                        // RenderMeshInstanced always uses LOD0. Submit a separate
                        // mesh at range and leave the independent shadow set intact.
                        // By default a single nearby tile promotes the batch to full
                        // detail. Tubes and opt-in split tiles switch independently.
                        if (grouped)
                        {
                            if (dsq < switchSq) allDistant = false;
                        }
                        else if (useDetail)
                        {
                            bool far = dsq >= switchSq;
                            if (b.DistantTiles != null)
                            {
                                far |= b.DistantTiles[k] && dsq >= b.TileReturnSq;
                                b.DistantTiles[k] = far;
                            }
                            if (far)
                            {
                                b.FarScratch[distant++] = all[k];
                                continue;
                            }
                        }
                        b.Scratch[visible++] = all[k];
                    }
                }
                s_Cull.End();

                s_Submit.Begin();
                if (visible > 0 || distant > 0)
                {
                    var rp = new RenderParams(b.Material)
                    {
                        worldBounds = b.Bounds,
                        // Static shell batches never cast (wall-on-wall shadows are invisible
                        // but dominate the cubemap passes); everything still RECEIVES so detail
                        // shadows fall across walls and floors. A batch that DOES cast has its
                        // casting served by the ShadowsOnly draw below, so it opts out here —
                        // leaving it On would submit the full lit set to every face again and
                        // undo the whole thing.
                        shadowCastingMode = (b.CastShadows && !splitThis)
                            ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        receiveShadows = true,
                    };
                    b.TileWasDistant = allDistant;
                    if (visible > 0) DrawChunked(rp, b, b.Scratch, visible, allDistant ? b.Distant : null);
                    if (distant > 0) DrawChunked(rp, b, b.FarScratch, distant, b.Distant);
                }

                if (splitThis && casting > 0)
                {
                    // All nearby casters contribute, even those behind the player.
                    var tight = new Bounds();
                    tight.SetMinMax(sMin, sMax);

                    var rp = new RenderParams(b.Material)
                    {
                        worldBounds = tight,
                        shadowCastingMode = ShadowCastingMode.ShadowsOnly,
                        receiveShadows = false,
                        // NO `forceMeshLod` HERE, AND IT IS NOT AN OVERSIGHT — MESH LOD DOES NOT
                        // WORK ON THIS PATH. A shadow caster would be the ideal place to spend
                        // coarse geometry, and Unity's docs list RenderMeshInstanced as taking
                        // `forceMeshLod` since it gets no automatic screen-size selection. It is
                        // range-checked and then ignored: a mesh whose LOD 7 is visibly decimated
                        // in the Inspector renders identically at forceMeshLod 7, with no GPU
                        // time change across half the dungeon's geometry — while an out-of-range
                        // value makes geometry vanish, which is what proves the field is READ.
                        // The docs' other line, that "GPU instancing" always uses LOD0, is the
                        // one that governs. See §5 before trying this again.
                    };
                    b.UsingShadowProxy = useProxy;
                    DrawChunked(rp, b, b.ShadowScratch, casting, useProxy ? b.ShadowProxy : null);
                }
                s_Submit.End();
            }
        }

        /// <summary>
        /// Rank the meshes THIS RENDERER ACTUALLY DRAWS by their total geometry cost
        /// (vertices x instances) — the targeting tool for roadmap 28b.
        ///
        /// IT MEASURES WHAT IS DRAWN, NOT WHAT IS IN THE PROJECT, and that is the point:
        /// `BuildProto` harvests `MeshFilter.sharedMesh` off the kit prefabs, and cost is
        /// per-instance detail MULTIPLIED BY how often the generator places it — which no
        /// inspection of the Project window can tell you. The first run found a ceiling tile at
        /// 24,749 verts x 1006 instances, i.e. 38% of the dungeon's geometry on the surface
        /// players look at least, which nobody had suspected.
        ///
        /// IT ALSO SURFACES DUPLICATE MESHES. Two entries with an identical vertex count and a
        /// Blender `.001` suffix are one mesh imported twice — and since `BatchKey` includes the
        /// mesh, duplicates can NEVER merge, so that is two batches drawing the same thing.
        ///
        /// `lodCount` is reported for information only. Mesh LOD does not work on this path
        /// (see the shadow submission above), so a mesh carrying LODs gains nothing here today.
        /// </summary>
        [ContextMenu("Log Geometry Cost Report")]
        public void LogGeometryCostReport()
        {
            if (batches.Count == 0)
            {
                // NOT NECESSARILY "you forgot to generate". `batches` is a plain field and is
                // NOT serialized, so a script recompile's domain reload empties it while the
                // GameObject survives — the component is found, holds nothing, and the instanced
                // geometry stops drawing. That is this class's standing "regenerate after a
                // recompile" note arriving as a diagnostic, and it is the common case while
                // iterating on the renderer itself.
                Debug.LogWarning("[Instanced] This renderer holds no batches. If the dungeon LOOKS " +
                                 "generated, a script recompile has since wiped them (batches are not " +
                                 "serialized) — regenerate and run this again. Otherwise generate " +
                                 "first, and check geometryMode is InstancedKit.", this);
                return;
            }

            // Instances are summed PER MESH, not per batch: one mesh split across several
            // materials or submeshes is several batches, and a per-batch listing would divide its
            // true cost between rows and hide the worst offender.
            var instancesOf = new Dictionary<Mesh, int>();
            foreach (var b in batches)
            {
                if (b.Mesh == null) continue;
                instancesOf.TryGetValue(b.Mesh, out int n);
                instancesOf[b.Mesh] = n + b.All.Count;
            }

            // vertexCount rather than triangles.Length: `triangles` needs the mesh to be
            // Read/Write Enabled, which most kit pieces are not (§10's build-only navmesh trap is
            // the same import flag), and a diagnostic that throws on the assets it was written to
            // inspect is worse than one reporting a proxy.
            var rows = new List<(Mesh mesh, int instances, long cost)>();
            long total = 0;
            foreach (var kv in instancesOf)
            {
                long cost = (long)kv.Key.vertexCount * kv.Value;
                total += cost;
                rows.Add((kv.Key, kv.Value, cost));
            }
            rows.Sort((a, z) => z.cost.CompareTo(a.cost));

            var sb = new System.Text.StringBuilder();
            sb.Append($"[Instanced] Geometry cost, worst first — {rows.Count} distinct mesh(es), " +
                      $"{total / 1000000f:0.0}M verts across the dungeon:");
            foreach (var r in rows)
                sb.Append($"\n  {r.cost / 1000000f,6:0.00}M  {100f * r.cost / Mathf.Max(1, total),5:0.0}%  " +
                          $"{r.mesh.name}  ({r.mesh.vertexCount} verts x {r.instances}" +
                          $"{(r.mesh.lodCount > 1 ? $", lodCount {r.mesh.lodCount}" : "")})");

            // FILE AS WELL AS CONSOLE. The Console's log-level toggles and search filter both
            // hide output silently, and a report that never appears is indistinguishable from a
            // method that never ran — which has cost this project several rounds. A file cannot
            // be filtered.
            Debug.LogWarning(sb.ToString(), this);
            try
            {
                string path = System.IO.Path.Combine(Application.dataPath, "..", "GeometryCostReport.txt");
                System.IO.File.WriteAllText(path, sb.ToString());
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Instanced] Could not write report file: {e.Message}", this);
            }
        }

        static void DrawChunked(in RenderParams rp, Batch b, Matrix4x4[] buffer, int count, Mesh alternate = null)
        {
            for (int start = 0; start < count; start += 1023)
                Graphics.RenderMeshInstanced(rp, alternate ?? b.Mesh, b.Submesh, buffer,
                                             Mathf.Min(1023, count - start), start);
        }


    }

    /// <summary>
    /// Authoring for <see cref="InstancedDungeonRenderer"/>, held on `DungeonVisualizer`.
    ///
    /// IT LIVES THERE BECAUSE THE RENDERER ONLY EXISTS IN PLAY MODE. `DungeonVisualizer` builds
    /// `DungeonInstanced` with `AddComponent` during generation, so the component takes its C#
    /// defaults on EVERY generate and there is no serialized row anywhere to author. Anything
    /// typed into that inspector is lost on the next F1 — which made every dial here effectively
    /// a compile-time constant, and made an inspector-driven experiment silently test nothing.
    /// Same reason `FogSettings` and `OcclusionSettings` sit on the visualizer rather than on the
    /// runtime component they configure; `TorchSettings` → `TorchCullingManager` is the pattern
    /// this copies.
    /// </summary>
    [System.Serializable]
    public class InstancedSettings
    {
        [Tooltip("True cull radius in metres for instanced geometry. Pair with fog fading to dark before this distance. 0 = draw everything.")]
        public float renderDistance = 45f;

        [Tooltip("Skip instances outside the camera frustum. This path gets none from Unity — RenderMeshInstanced culls per DRAW against bounds that span the whole dungeon — so everything within renderDistance was drawn whether or not it was behind you.\n\nShadow casters stay exempt: one behind the camera still throws its shadow into view.")]
        public bool frustumCull = true;

        [Tooltip("Occlusion culling from the GRID: skip instances in cells you could not walk to without going a long way round, which is what 'behind a wall' means in a cell dungeon. Unity's own occlusion culling cannot help here — baked occlusion needs a static scene, and GPU occlusion needs the Resident Drawer, which does not drive RenderMeshInstanced.\n\nIn a corridor the frustum is far wider than what you can see, so this is where the remaining geometry goes.")]
        public bool occlusionCull = true;

        [Tooltip("Radius within which instanced geometry may CAST shadows. Much shorter than renderDistance: a point light's shadows are a 6-face cubemap, so a caster in range of N shadow-casting torches is rasterized 6N times. Size it to the URP asset's Shadow Distance plus a margin. 0 = casters are not distance-limited.")]
        public float shadowDistance = 18f;

        public void ApplyTo(InstancedDungeonRenderer ir)
        {
            if (ir == null) return;
            ir.renderDistance = renderDistance;
            ir.frustumCull = frustumCull;
            ir.occlusionCull = occlusionCull;
            ir.shadowDistance = shadowDistance;
        }
    }
}
