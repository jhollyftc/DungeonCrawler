using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    /// <summary>
    /// Distance-culls the GENERATED GAMEOBJECT RENDERERS — doors, FullGameObject props,
    /// carryables, chests, grates.
    ///
    /// WHY THIS EXISTS: only the instanced path was ever distance-culled.
    /// `InstancedDungeonRenderer` packs visible instances by `renderDistance` because it owns
    /// its own submission; everything rendering as a real GameObject had nothing but Unity's
    /// FRUSTUM culling, so an object eighty metres down a corridor was still submitted every
    /// frame. Measured at depth 20, turning on the spot: 21.0ms frame against **2.8ms GPU** —
    /// CPU-bound on draw submission — with 2314 single-instance draws appearing purely because
    /// the sightline got longer. The instanced count barely moved between the two, which is what
    /// pointed here (§5).
    ///
    /// IT TOGGLES `Renderer.enabled`, NEVER `GameObject.SetActive`, and that is the whole
    /// safety argument. Deactivating the object would take out its collider, its `PhysicsDoor`,
    /// its `Carryable`, its lights and every script on it — and a `StaticCollider` prop IS its
    /// collider, so the world would become walkable-through at range. Worse for doors: the
    /// collider vanishing lets an NPC walk through a closed doorway, and re-activating could
    /// leave a body inside the door. Disabling only the renderer changes nothing behavioural:
    /// an NPC shoves an invisible door open exactly as it would a visible one, and it comes back
    /// at whatever angle it now sits.
    ///
    /// SEPARATE FROM NPC DORMANCY (roadmap 26), which caps the cost of AI rather than of draws
    /// and toggles `NpcLocomotion`. Each system owns a different property on a different
    /// component, so they compose without knowing about each other — the same one-owner-per-
    /// property discipline that keeps TorchFlicker and facingLockedFrame from fighting.
    /// </summary>
    [RequireComponent(typeof(DungeonVisualizer))]
    public class DungeonRendererCulling : MonoBehaviour
    {
        [Tooltip("Master switch. Turning it off at runtime restores every renderer it was managing, so it is safe to A/B in play mode.")]
        public bool cullingEnabled = true;

        [Tooltip("Metres beyond which a generated renderer stops drawing.\n\nSIZE IT TO THE FOG, not to taste: DungeonFogController washes distant geometry toward the room's fog colour, so past that point an object's disappearance is invisible. That is exactly why InstancedDungeonRenderer.renderDistance gets away with the same trick today. Too short and things pop in front of you; too long and it saves nothing.")]
        public float cullDistance = 60f;

        [Tooltip("Extra metres an object must come back INSIDE before it is drawn again. Without a band, anything sitting exactly at the boundary flickers on and off as you breathe — the same hysteresis NpcBrain's approach bands and TorchAudioPool's steal margin exist for.")]
        public float hysteresis = 6f;

        [Tooltip("Metres beyond which a generated renderer stops CASTING shadows, while still drawing normally out to cullDistance.\n\nMUCH SHORTER THAN cullDistance, and for a different reason. cullDistance is sized to the fog, because that is where vanishing stops being visible. This is sized to the URP asset's Shadow Distance, because past that a cast shadow has nowhere to land — and a point light's shadows are a 6-face cubemap, so a caster in range of N shadow-casting torches is rasterized 6N extra times.\n\nDoors dominate the tracked set (190 at depth 20), so this is mostly a door dial. 0 disables the split and every renderer keeps its authored casting mode.")]
        public float shadowDistance = 18f;

        [Tooltip("How many renderers to test per frame. THE SLICING IS NOT OPTIONAL: testing every renderer each frame is itself the CPU cost this exists to remove, and reading transform.position is a managed-to-native transition per access — the exact profile that made Separation() 58% of NpcLocomotion until it was batched. A few frames of latency on a cull decision is invisible; a per-frame sweep of 3000 renderers is not.")]
        public int checksPerFrame = 250;

        [Tooltip("Skip ordinary renderer tracking for these roots. DungeonMesh is a single combined shell. Moving NPCs have their own distance check.")]
        public string[] excludeRoots = { "DungeonNpcs", "DungeonMesh" };

        [Tooltip("Hide distant enemies beyond the instanced dungeon's draw range, with extra space for large bodies and weapons. Does not suspend AI or physics.")]
        public bool cullDistantNpcs = true;

        sealed class NpcVisuals
        {
            public Transform root;
            public readonly List<Renderer> hidden = new();
        }

        readonly List<NpcVisuals> actors = new();
        readonly List<Renderer> parts = new();
        DungeonVisualizer visualizer;

        void UpdateNpcVisibility(Vector3 eye, bool restore = false)
        {
            float distance = !restore && cullDistantNpcs && visualizer &&
                visualizer.geometryMode == DungeonVisualizer.GeometryMode.InstancedKit
                ? visualizer.instanced.renderDistance : 0f;
            foreach (var actor in actors)
            {
                // Track the moving root, never a cached spawn cell or animated skin bounds.
                var root = actor.root;
                float range = distance + (actor.hidden.Count == 0 ? 6f : 4f);
                bool hide = distance > 0 && root && (root.position - eye).sqrMagnitude > range * range;
                if (hide && actor.hidden.Count == 0)
                {
                    root.GetComponentsInChildren(true, parts);
                    foreach (var part in parts)
                    {
                        if (part.forceRenderingOff) continue;
                        part.forceRenderingOff = true;
                        actor.hidden.Add(part);
                    }
                    parts.Clear();
                    continue;
                }

                // Release dropped equipment even when its former owner is still distant.
                for (int j = actor.hidden.Count - 1; j >= 0; j--)
                {
                    var part = actor.hidden[j];
                    if (hide && part && part.transform.IsChildOf(root)) continue;
                    if (part) part.forceRenderingOff = false;
                    actor.hidden.RemoveAt(j);
                }
            }
        }

        [Tooltip("Log how many renderers are tracked and how many are currently culled, once per second.")]
        public bool debugCulling = false;

        readonly List<Renderer> tracked = new List<Renderer>();
        // A portal needs authored renderers even when the player's grid has culled them.
        internal void CollectHidden(HashSet<Renderer> hidden)
        {
            for(int i=0;i<tracked.Count;i++)
                if(!lastVisible[i] && tracked[i])hidden.Add(tracked[i]);
        }
        // What WE last decided for each tracked renderer, parallel to `tracked`. Writing only on
        // a CHANGE keeps this off the native side almost entirely, and means a renderer some
        // other system switched off is not fought over every frame.
        readonly List<bool> lastVisible = new List<bool>();
        // Casting is tracked separately from visibility because the two radii differ, and the
        // AUTHORED mode is captured rather than assumed: a prefab may legitimately ship as Off
        // or ShadowsOnly, and restoring everything to On would quietly turn casting ON for
        // geometry an artist had deliberately excluded.
        readonly List<ShadowCastingMode> authoredShadows = new List<ShadowCastingMode>();
        readonly List<bool> lastCasting = new List<bool>();

        // OCCLUSION IS TRACKED SEPARATELY FROM DISTANCE because the two are decided on different
        // schedules — distance by the sliced sweep a few hundred renderers per frame, occlusion
        // for ALL of them at once whenever the visibility set is rebuilt. `enabled` is the AND of
        // the two, so each needs its own remembered answer or the pass that runs second would
        // undo the pass that ran first.
        // Visibility only indexes nonnegative cells. Keep campaign masonry
        // distinct from loose items (-1) so the length of the nave fits in view.
        const int CampaignWingCell = -2;
        const int SanctuaryCell = -3;
        CampaignWing sanctuary;
        bool showingHall;

        // The first sightline is longer on seeds with a long exit corridor.
        // Open the entire view together before reaching the arch, independent
        // of the sliced distance pass. Keep normal culling in the rest of the level.
        void UpdateApproach(Vector3 eye)
        {
            if (!sanctuary) return;
            Vector3 p = sanctuary.transform.InverseTransformPoint(eye);
            float margin = showingHall ? 5f : 0f;
            bool visible = p.z >= sanctuary.approachStart - 18f - margin && p.z < 86f + margin
                && Mathf.Abs(p.x - 3f) < 19f + margin && Mathf.Abs(p.y) < 13f + margin;
            if (visible == showingHall) return;
            showingHall = visible;
            if (!visible) return;

            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] != SanctuaryCell || !tracked[i]) continue;
                lastInRange[i] = true;
                if (lastVisible[i] || !lastUnoccluded[i]) continue;
                tracked[i].enabled = lastVisible[i] = true;
                culledCount--;
            }
        }
        readonly List<int> cells = new List<int>();
        readonly List<bool> lastUnoccluded = new List<bool>();
        readonly List<bool> lastInRange = new List<bool>();

        /// <summary>
        /// NO FRUSTUM TEST HERE, DELIBERATELY. Unity already frustum-culls a real Renderer every
        /// frame, natively and off the main thread — that is exactly what
        /// `InstancedDungeonRenderer` does NOT get, because RenderMeshInstanced opts out of engine
        /// culling by construction and needed a hand-rolled test. Adding one here would duplicate
        /// native work in C#. Occlusion is the half Unity genuinely cannot do for us: baked
        /// occlusion needs a static scene, and the dungeon does not exist until Generate() runs.
        /// </summary>
        [System.NonSerialized] public DungeonVisibility visibility;
        DungeonVisibility appliedVisibility;
        int appliedRevision;

        int cursor;
        int culledCount;
        Transform cam;
        float debugTimer;
        bool wasEnabled = true;

        // Only a few generated props use regular renderers. Check these every frame
        // so picking up a prop or changing rooms restores the near mesh immediately.
        readonly List<(MeshFilter filter, RoomStyle.TileDetail detail)> propMeshes = new();

        void UpdatePropMeshes(Vector3 eye, bool restore = false)
        {
            for (int i = propMeshes.Count - 1; i >= 0; i--)
            {
                var (filter, detail) = propMeshes[i];
                if (!filter)
                {
                    propMeshes.RemoveAt(i);
                    continue;
                }
                var current = filter.sharedMesh;
                if (current != detail.source && current != detail.distant) continue;
                float range = detail.distance - (current == detail.distant ? .5f : 0f);
                var target = restore || (filter.transform.position - eye).sqrMagnitude < range * range
                    ? detail.source : detail.distant;
                if (target != current) filter.sharedMesh = target;
            }
        }

        /// <summary>Called by DungeonVisualizer at the end of BuildMesh, after every placer has run.</summary>
        public void Rebuild()
        {
            appliedVisibility = null;
            UpdateNpcVisibility(default, true);
            actors.Clear();
            visualizer = GetComponent<DungeonVisualizer>();
            UpdatePropMeshes(default, true);
            propMeshes.Clear();
            var style = visualizer.roomStyle;
            var props = new Dictionary<Mesh, RoomStyle.TileDetail>();
            if (style && style.propDetails != null)
                foreach (var d in style.propDetails)
                    if (d.source && d.distant && d.distance >= 6f && d.source.subMeshCount == d.distant.subMeshCount)
                        props[d.source] = d;
            sanctuary = null;
            showingHall = false;
            tracked.Clear();
            lastVisible.Clear();
            authoredShadows.Clear();
            lastCasting.Clear();
            cells.Clear();
            lastUnoccluded.Clear();
            lastInRange.Clear();
            cursor = 0;
            culledCount = 0;

            var buffer = new List<Renderer>();
            foreach (Transform child in transform)
            {
                if (child.name == "DungeonNpcs" && Application.isPlaying)
                {
                    foreach (Transform actor in child)
                        actors.Add(new NpcVisuals { root = actor });
                    continue;
                }
                if (child.name=="DungeonGrotto" || IsExcluded(child.name)) continue;

                // The hand-built approaches occupy EMPTY cells outside the flood fill.
                // They still use the normal distance and shadow budgets.
                bool wing = child.TryGetComponent<CampaignWing>(out var campaign);
                bool arrival = wing && campaign.arrivalWing;
                bool outsideGrid = wing || child.TryGetComponent<RegisterOffice>(out _) || child.TryGetComponent<ProvisionHall>(out _);
                if (arrival) sanctuary = campaign;
                buffer.Clear();
                child.GetComponentsInChildren(true, buffer);
                foreach (var r in buffer)
                {
                    // Only manage renderers that are ON right now. Anything already disabled is
                    // disabled for someone else's reason, and adopting it would mean switching
                    // it back on the moment the player walked near.
                    if (r == null || !r.enabled) continue;
                    if (props.Count > 0 && r is MeshRenderer && !r.isPartOfStaticBatch &&
                        r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                        props.TryGetValue(filter.sharedMesh, out var detail) && !r.GetComponentInParent<LODGroup>())
                        propMeshes.Add((filter, detail));
                    tracked.Add(r);
                    lastVisible.Add(true);
                    authoredShadows.Add(r.shadowCastingMode);
                    lastCasting.Add(true);
                    // Resolved ONCE, here. These renderers never move — a door swings about its
                    // hinge and a carryable can be picked up, but neither leaves its cell, and a
                    // prop that did would simply be culled by the cell it was born in. Cheaper
                    // than a transform read per renderer per sweep, which is the cost this whole
                    // component exists to avoid.
                    cells.Add(arrival ? SanctuaryCell : outsideGrid ? CampaignWingCell : visibility != null ? visibility.IndexOf(r.transform.position) : -1);
                    lastUnoccluded.Add(true);
                    lastInRange.Add(true);
                }
            }

            if (debugCulling)
                Debug.Log($"[Cull] tracking {tracked.Count} generated renderer(s) beyond {cullDistance}m " +
                          $"(+{hysteresis}m hysteresis), {checksPerFrame}/frame — " +
                          $"a full sweep every {Mathf.CeilToInt(tracked.Count / Mathf.Max(1f, checksPerFrame))} frame(s).", this);
        }

        // A swallowed pickup is no longer in its authored cell. Keep distance
        // culling active for this renderer as the slime travels and releases it.
        internal void UnpinLoot(Renderer item)
        {
            int i=tracked.IndexOf(item);
            if(i<0)return;
            cells[i]=-1;
            lastUnoccluded[i]=true;
            if(!lastVisible[i] && lastInRange[i])
            {
                item.enabled=lastVisible[i]=true;
                culledCount--;
            }
        }

        bool IsExcluded(string rootName)
        {
            if (excludeRoots == null) return false;
            foreach (var n in excludeRoots)
                if (n == rootName) return true;
            return false;
        }

        void LateUpdate()
        {
            if (tracked.Count == 0 && actors.Count == 0) return;

            // Turning the switch off must UNDO the culling rather than merely stop updating it,
            // or half the dungeon stays invisible and looks like a bug in whatever changed next.
            if (cullingEnabled != wasEnabled)
            {
                wasEnabled = cullingEnabled;
                if (!cullingEnabled) { RestoreAll(); return; }
            }
            if (!cullingEnabled) return;

            if (cam == null)
            {
                // Re-resolved rather than cached once: the player is destroyed and respawned on
                // every regenerate, so a reference taken at build time goes stale on the first F1.
                Camera main = Camera.main;
                if (main == null) return;
                cam = main.transform;
            }

            // OCCLUSION IS SWEPT WHOLE, NOT SLICED, AND ONLY WHEN THE ANSWER CHANGES.
            //
            // The slice exists because reading `transform.position` is a managed-to-native call
            // per renderer — that is the cost this component was written to avoid. Occlusion needs
            // NO transform read: the cell was resolved once at Rebuild, so the whole set is a
            // couple of array lookups each and is affordable in one go.
            //
            // And it has to be whole, because slicing it would show. Rounding a corner changes the
            // answer for hundreds of renderers at once, and at 250 a frame a door would fade in
            // several frames after the wall stopped hiding it. Distance tolerates that latency
            // because it changes gradually and has a hysteresis band; occlusion changes all at
            // once, at exactly the moment you are looking.
            // The instancer may have refreshed the shared grid in Update. A false
            // return from RefreshFor only means that the grid is already current.
            Vector3 eye = cam.position;
            UpdateApproach(eye);
            visibility?.RefreshFor(eye);
            if (visibility != null && (visibility != appliedVisibility || visibility.Revision != appliedRevision))
            {
                appliedVisibility = visibility;
                appliedRevision = visibility.Revision;
                for (int i = 0; i < tracked.Count; i++)
                {
                    var rr = tracked[i];
                    if (rr == null) continue;
                    bool unoccluded = visibility.IsVisible(cells[i]);
                    if (unoccluded == lastUnoccluded[i]) continue;

                    lastUnoccluded[i] = unoccluded;
                    bool nowVisible = unoccluded && lastInRange[i];
                    if (nowVisible != lastVisible[i])
                    {
                        rr.enabled = nowVisible;
                        lastVisible[i] = nowVisible;
                        culledCount += nowVisible ? -1 : 1;
                    }
                }
            }

            UpdateNpcVisibility(eye);
            UpdatePropMeshes(eye);
            float off = cullDistance * cullDistance;
            float on = (cullDistance - Mathf.Max(0f, hysteresis));
            on *= on;

            // The Rose sits 23 m beyond the threshold. Wake the nave before
            // the player reaches the last arch, even on tighter dungeon settings.
            float wingOn = Mathf.Max(on, 36f * 36f);
            float wingOff = Mathf.Max(off, 40f * 40f);
            bool splitShadows = shadowDistance > 0f;
            float shadowOff = shadowDistance * shadowDistance;
            float shadowOn = Mathf.Max(0f, shadowDistance - Mathf.Max(0f, hysteresis));
            shadowOn *= shadowOn;

            int checks = Mathf.Min(checksPerFrame, tracked.Count);
            for (int i = 0; i < checks; i++)
            {
                if (cursor >= tracked.Count) cursor = 0;
                var r = tracked[cursor];

                if (r == null)
                {
                    // Destroyed under us — a barrel that broke, or a regenerate racing this.
                    // Swap-remove so the sweep stays O(1) and the cursor keeps its place.
                    int last = tracked.Count - 1;
                    tracked[cursor] = tracked[last]; tracked.RemoveAt(last);
                    lastVisible[cursor] = lastVisible[last]; lastVisible.RemoveAt(last);
                    authoredShadows[cursor] = authoredShadows[last]; authoredShadows.RemoveAt(last);
                    lastCasting[cursor] = lastCasting[last]; lastCasting.RemoveAt(last);
                    cells[cursor] = cells[last]; cells.RemoveAt(last);
                    lastUnoccluded[cursor] = lastUnoccluded[last]; lastUnoccluded.RemoveAt(last);
                    lastInRange[cursor] = lastInRange[last]; lastInRange.RemoveAt(last);
                    continue;
                }

                // Squared distance, and the transform read is the reason this is sliced.
                float sq = (r.transform.position - eye).sqrMagnitude;
                bool inRange = cells[cursor] == CampaignWingCell || cells[cursor] == SanctuaryCell
                    ? (showingHall && cells[cursor] == SanctuaryCell) || sq <= (lastInRange[cursor] ? wingOff : wingOn)
                    : sq <= (lastInRange[cursor] ? off : on);
                lastInRange[cursor] = inRange;

                bool visible = inRange && lastUnoccluded[cursor];
                if (visible != lastVisible[cursor])
                {
                    r.enabled = visible;
                    lastVisible[cursor] = visible;
                    culledCount += visible ? -1 : 1;
                }

                if (splitShadows)
                {
                    bool casting = lastCasting[cursor] ? sq <= shadowOff : sq <= shadowOn;
                    if (casting != lastCasting[cursor])
                    {
                        r.shadowCastingMode = casting ? authoredShadows[cursor] : ShadowCastingMode.Off;
                        lastCasting[cursor] = casting;
                    }
                }
                cursor++;
            }

            if (!debugCulling) return;
            debugTimer -= Time.unscaledDeltaTime;
            if (debugTimer > 0f) return;
            debugTimer = 1f;
            Debug.Log($"[Cull] {culledCount}/{tracked.Count} generated renderer(s) culled beyond {cullDistance}m.", this);
        }

        void RestoreAll()
        {
            appliedVisibility = null;
            UpdateNpcVisibility(default, true);
            UpdatePropMeshes(default, true);
            for (int i = 0; i < tracked.Count; i++)
            {
                if (tracked[i] != null)
                {
                    tracked[i].enabled = true;
                    // Back to the AUTHORED mode, not to On — see authoredShadows.
                    tracked[i].shadowCastingMode = authoredShadows[i];
                }
                lastVisible[i] = true;
                lastCasting[i] = true;
                lastUnoccluded[i] = true;
                lastInRange[i] = true;
            }
            culledCount = 0;
        }

        // A disabled component must not leave half the dungeon invisible.
        void OnDisable() => RestoreAll();
    }
}
