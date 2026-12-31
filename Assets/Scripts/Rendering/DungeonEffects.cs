using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // All transient details share a single camera-local draw. No colliders, scene
    // objects per insect or random calls on the gameplay stream.
    [DefaultExecutionOrder(850)]
    public sealed partial class DungeonEffects : MonoBehaviour
    {
        enum Kind { Drip, Web, Roach, Spores }
        sealed class Site
        {
            public Kind kind;
            public Vector3 p, axis, normal;
            public float phase;
            public Walker insect;
            public GlowcapPatch harvest;
            public CrawlwayPortals.Tile portal;
        }
        sealed class Walker
        {
            public Vector3 forward, target, origin, across;
            public float wait, speed, stride, length, radius, panic, rest, size;
            public uint state;

            public float Range(float low, float high)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return Lerp(low, high, (state & 0xffff) / 65535f);
            }
        }

        // Keep all walkable flag tiles, including those without an initial brood.
        readonly Dictionary<Vector3Int, Matrix4x4> floors = new();
        Vector3 gridOrigin;
        Vector3Int TileKey(Vector3 p) => Vector3Int.RoundToInt((p-gridOrigin)/3f);

        readonly List<Site> sites = new();
        Mesh mesh;
        MeshRenderer output;
        Material material;
        Stonework stone;
        int salt;
        byte[] heights;
        readonly List<Vector3> vertices = new(8192);
        readonly List<Vector2> uv = new(8192);
        readonly List<Color> colors = new(8192);
        readonly List<int> indices = new(16384);
        readonly List<int> insectIndices = new(4096);
        Material insects;
        bool drawingRoach;
        readonly Plane[] planes = new Plane[6];
        Vector3 eye, right, up;
        ChestHinge[] chests;
        static readonly Vector3 Y = Vector3.up;

        internal void Initialize(RoomStyle style, int seed)
        {
            salt = seed;
            chests = transform.parent.GetComponentsInChildren<ChestHinge>();
            ambience = GetComponentInParent<AmbientDirector>();
            if (!ambience) ambience = FindFirstObjectByType<AmbientDirector>();
            for(int i=0;i<drops.Length;i++) drops[i]=Resources.Load<AudioClip>("DungeonAtmosphere/Drop"+(i+1));
            material = style.detailEffects;
            surfaces = style.woundSurfaces;
            stone = style.stonework;
            heights = style.flagHeights ? style.flagHeights.bytes : null;
            mesh = new Mesh { name = "Dungeon transient details" };
            mesh.MarkDynamic();
            var child = new GameObject("Local effects");
            child.transform.SetParent(transform, true);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            output = child.AddComponent<MeshRenderer>();
            // Composite the whole insect, including its soft contact shadow, before
            // both the local mist banks and the transparent ground fog billboards.
            // Other transient effects (sparks, weapon trails) keep their own queue.
            var mist = DungeonMist.BankShader;
            int fogQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (mist) fogQueue = Min(fogQueue, mist.renderQueue);
            insects = new Material(material) { name="Under ground fog", renderQueue=fogQueue-1 };
            output.sharedMaterials=new[]{material,insects};
            output.enabled = false;
            output.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            output.receiveShadows = false;
            output.allowOcclusionWhenDynamic = false;
        }

        internal void RegisterHarvest(GlowcapPatch patch)
        {
            var p=patch.transform.position;
            sites.Add(new Site {kind=Kind.Spores, p=p, harvest=patch,
                phase=Stonework.Roll(Vector3Int.RoundToInt(p*10), salt ^ 8791)*.31f});
        }

        internal void Register(Mesh source, Material mat, int sub, List<Matrix4x4> poses, List<CrawlwayPortals.Tile> portals)
        {
            if (poses.Count == 0) return;
            Kind kind;
            if (source.name.StartsWith("CrawlSpace_Pipe_Straight_") && mat.name == "Water_Material") kind = Kind.Drip;
            else if (source.name == "Cobweb_Corner" && sub == 0) kind = Kind.Web;
            else if (source.name == "Glowcaps" && sub == 0) kind = Kind.Spores;
            else if (stone != null && source == stone.flags && heights?.Length == 128*128 &&
                     Vector3.Dot(poses[0].MultiplyVector(Vector3.forward),Y) > 0) kind = Kind.Roach;
            else return;

            var center = source.GetSubMesh(sub).bounds.center;
            for (int i = 0; i < poses.Count; ++i)
            {
                var m = poses[i];
                Vector3 p = m.MultiplyPoint3x4(center);
                var cell = Vector3Int.RoundToInt(p * 10);
                int roll = Stonework.Roll(cell, salt);
                if (kind == Kind.Roach)
                {
                    var origin = m.MultiplyPoint3x4(Vector3.zero);
                    if (floors.Count == 0) gridOrigin = origin;
                    floors[TileKey(origin)] = m;
                    if (roll < (mat == stone.lichen ? 19 : mat == stone.originalFloor ? 4 : 0))
                        SeedRoaches(origin, cell);
                    continue;
                }
                if (kind == Kind.Web && roll >= 46 || kind == Kind.Drip && roll >= 74) continue;
                var s = new Site { kind = kind, p = p, phase = Stonework.Roll(cell, salt ^ 8791)*.31f,
                    portal = portals?[i] };
                if (kind == Kind.Web)
                {
                    // Barycentric path inside the dense fan of Cobweb_Corner.
                    var a = m.MultiplyPoint3x4(new Vector3(-.016026f,0,0));
                    var b = m.MultiplyPoint3x4(new Vector3(0,0,-.015004f));
                    var c = m.MultiplyPoint3x4(new Vector3(0,-.018698f,0));
                    s.normal = Vector3.Cross(b-a,c-a).normalized;
                    if (Vector3.Dot(s.normal,b-m.MultiplyPoint3x4(Vector3.zero)) < 0) s.normal = -s.normal;
                    s.p = a*.23f + b*.49f + c*.28f;
                    s.axis = c-b;
                    s.insect = NewWalker(cell);
                    s.insect.across = a-b;
                    s.insect.origin = b;
                    s.insect.forward = s.axis.normalized;
                }
                if (kind == Kind.Drip)
                    s.p += m.MultiplyVector(new Vector3(.0016f*Sin(s.phase),.0024f*Cos(s.phase),0));
                sites.Add(s);
            }
        }

        void OnEnable()
        {
            PlayerMelee.ArcaneBurst += RecordSpell;
            SlimeCombat.ElementHit += RecordSpell;
            SlimeCombat.Splatter += SplatterGel;
            PlayerMelee.StaffImpact += RefractSpell;
            HazardFire.Detonated += PowderBlast;
            WallEmber.Snuffed += Snuff;
            OgreFootfall.GroundStrike += OgreStrike;
            SkeletonAmbush.Gathering += GatherBones;
            KoboldBodyLanguage.ClawSweep += SweepClaws;
            KoboldBodyLanguage.JawSnap += SnapDroplets;
            CreatureWear.Shed += ShedMatter;
            MeleeAttack.ShieldContact += ShieldContact;
            OgreBodyLanguage.SlamImpact += SlamImpact;
            SurfaceImpact.Contact += Impact;
            SurfaceImpact.Scenery += StrikeScenery;
            SurfaceImpact.CreatureDamage += Wound;
        }
        void OnDisable()
        {
            PlayerMelee.ArcaneBurst -= RecordSpell;
            SlimeCombat.ElementHit -= RecordSpell;
            SlimeCombat.Splatter -= SplatterGel;
            PlayerMelee.StaffImpact -= RefractSpell;
            HazardFire.Detonated -= PowderBlast;
            WallEmber.Snuffed -= Snuff;
            waveCount=0;
            puddleCount=0;
            if (spellLight) spellLight.enabled=false;
            if (sourceLight) sourceLight.enabled=false;
            OgreFootfall.GroundStrike -= OgreStrike;
            SkeletonAmbush.Gathering -= GatherBones;
            KoboldBodyLanguage.ClawSweep -= SweepClaws;
            KoboldBodyLanguage.JawSnap -= SnapDroplets;
            CreatureWear.Shed -= ShedMatter;
            MeleeAttack.ShieldContact -= ShieldContact;
            OgreBodyLanguage.SlamImpact -= SlamImpact;
            SurfaceImpact.Contact -= Impact;
            SurfaceImpact.Scenery -= StrikeScenery;
            if (scarRenderer) scarRenderer.enabled=false;
            SurfaceImpact.CreatureDamage -= Wound;
            if (ribbon) ribbon.enabled = false;
            if (output) output.enabled = false;
        }
        void OnDestroy()
        {
            if(chipMesh)Destroy(chipMesh);
            if(insects)Destroy(insects);
            if(waveMaterial)Destroy(waveMaterial);
            if(puddleMaterial)Destroy(puddleMaterial);
            if (mesh) Destroy(mesh);
            if (trailMesh) Destroy(trailMesh);
            if (gelPose) Destroy(gelPose);
            if (scarMesh) Destroy(scarMesh);
            if (scarMaterial) Destroy(scarMaterial);
        }

        void LateUpdate()
        {
            charge=0;
            var cam = Camera.main;
            if (!mesh || !cam || !material)
            {
                if (spellLight) spellLight.enabled=false;
                if (sourceLight) sourceLight.enabled=false;
                if (output) output.enabled = false;
                if (ribbon) ribbon.enabled = false;
                return;
            }
            eye = cam.transform.position;
            right = cam.transform.right;
            up = cam.transform.up;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            insectIndices.Clear(); vertices.Clear(); indices.Clear(); colors.Clear(); uv.Clear();
            float now = Time.time;
            chipCount=0;
            // Finish the overlay batch before adding world-space geometry.
            Viewmodel(cam, now);
            DrawWaves(cam,now);
            DrawPuddles(cam,now);
            DrawChestGlints(now);
            DrawSpells(now);
            DrawElementals(now);
            DrawAfflictions(now);
            DrawPressure(now);
            DrawCombustion(now);
            DrawHits(now);
            DrawSpiderEffects(now);
            LimestoneGrotto.HazardVisuals(this,now);
            Crumbling(cam,now);
            DrawBursts(now);
            DrawBoneLight();
            DrawKoboldStrikes(now);
            DrawScars(now);
            DrawDraught(now);
            if(chipCount>0){
                var draw=new RenderParams(chipSurface){camera=cam,receiveShadows=true,
                    shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off};
                Graphics.RenderMeshInstanced(draw,chipMesh,0,chipTransforms,chipCount);
            }
            foreach (var s in sites)
            {
                if (s.kind==Kind.Drip && (s.p-eye).sqrMagnitude<12.96f) SoundDrop(s,now);
                if (vertices.Count > 30000) continue;
                var delta = eye - s.p;
                float d = delta.sqrMagnitude;
                if (d > 64) continue;
                if (s.insect != null) Advance(s, Min(.05f,Time.deltaTime), delta);
                if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(s.p, Vector3.one*3)) ||
                    s.portal != null && !s.portal.Visible(eye, Time.frameCount)) continue;
                float t = now+s.phase;
                switch (s.kind)
                {
                    case Kind.Web:
                    case Kind.Roach:
                        var w = s.insect;
                        bool spider = s.kind == Kind.Web;
                        drawingRoach=groundLit=!spider;
                        Bug(s.p, spider ? s.normal : Y, w.forward, spider ? .043f : w.size,
                            w.stride, spider, Clamp01(w.speed * 12));
                        drawingRoach=groundLit=false;
                        break;
                    case Kind.Drip: Drip(s.p,t,s.phase); break;
                    case Kind.Spores:
                        if (s.harvest is null || (s.harvest && s.harvest.Remaining!=0)) Spores(s.p,t);
                        break;
                }
            }
            output.enabled = vertices.Count > 0;
            if (!output.enabled) return;
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,uv);
            mesh.subMeshCount=2;
            mesh.SetTriangles(indices,0,false);
            mesh.SetTriangles(insectIndices,1,false);
            mesh.RecalculateBounds();

        }

        readonly List<Vector4> boneLight = new(36);
        void GatherBones(Vector3 p,float age)
        {
            if (boneLight.Count<72 && (eye-p).sqrMagnitude<100)
                boneLight.Add(new Vector4(p.x,p.y,p.z,age));
        }
        void DrawBoneLight()
        {
            for(int i=0;i<boneLight.Count;i++)
            {
                var light=boneLight[i];
                float a=Sin(PI*light.w);
                Vector3 p=light;
                Glow(p,.19f,new Color(.04f,.54f,.61f,.48f*a));
                for(int j=0;j<4;j++)
                {
                    float t=light.w*8+i+j*1.57f;
                    var q=p+Radial(t)*(.12f*a)+Y*(.1f*Sin(t*2));
                    Glow(q,.015f,new Color(.37f,1.56f,1.78f,.93f*a));
                }
            }
            boneLight.Clear();
        }
        bool groundLit, arcane;
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, float soft = 0, float uvBand = 0)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            float x=groundLit ? 4 : arcane && uvBand==0 ? 8 : uvBand;
            uv.Add(new(x-soft,-soft)); uv.Add(new(x-soft,soft)); uv.Add(new(x+soft,soft)); uv.Add(new(x+soft,-soft));
            for (int j=0;j<4;j++) colors.Add(tint);
            var list=drawingRoach?insectIndices:indices;
            list.Add(i); list.Add(i+1); list.Add(i+2);
            list.Add(i); list.Add(i+2); list.Add(i+3);
        }
        void DrawChestGlints(float now)
        {
            foreach (var chest in chests)
            {
                if (!chest || !chest.isActiveAndEnabled || !chest.HasTreasureGlint) continue;
                var t = chest.transform;
                Vector3 p = t.position - t.right*.343f + Vector3.up*.36f;
                Vector3 delta = eye - p;
                if (delta.sqrMagnitude > 144 || Vector3.Dot(delta,t.right) >= 0) continue;
                float pulse = Pow(Max(0, Cos(now*1.9f + p.x + p.z)), 12);
                float alpha = (1 - SmoothStep(0,1,InverseLerp(7,12,delta.magnitude)));
                Glow(p,.115f,new Color(1,.46f,.09f,alpha*(.16f+.32f*pulse)));
                Glow(p,.027f+.019f*pulse,new Color(2.6f,1.45f,.42f,alpha*(.46f+.54f*pulse)));
            }
        }

        void Glow(Vector3 p, float r, Color c) =>
            Quad(p-right*r-up*r,p-right*r+up*r,p+right*r+up*r,p+right*r-up*r,c,1);
        void Line(Vector3 a, Vector3 b, float w, Color c, float taper=1)
        {
            var side = Vector3.Cross((b-a).normalized,(eye-a).normalized).normalized*w;
            Quad(a-side,a+side,b+side*taper,b-side*taper,c);
        }
        static Vector3 Radial(float a) => new(Cos(a),0,Sin(a));

        AmbientDirector ambience;
        readonly AudioClip[] drops = new AudioClip[4];
        float nextPipeDrop;
        int dropIndex;
        static float DropAge(float time,float seed) => Repeat(time,2.85f+.83f*Sin(seed))-.557f;

        void SoundDrop(Site site,float now)
        {
            if (!ambience || !ambience.isActiveAndEnabled || now<nextPipeDrop) return;
            float age=DropAge(now+site.phase,site.phase);
            if (age<0 || age>=Min(.1f,Time.deltaTime)) return;
            var clip=drops[dropIndex++ % drops.Length];
            if (!clip) return;
            nextPipeDrop=now+1.9f+.6f*Sin(site.phase+now);
            var spatial=AudioSpatial.Default;
            spatial.minDistance=.48f;
            spatial.maxDistance=3.6f;
            spatial.rolloff=AudioRolloffMode.Linear;
            spatial.customRolloff=false;
            OneShotAudioPool.Play(clip,site.p,.26f*ambience.oneShotVolume,.91f+.06f*Cos(site.phase+now),
                ambience.oneShotGroup,spatial);
        }

        void Drip(Vector3 p, float time, float seed)
        {
            const float h=1.52f;
            float t=DropAge(time,seed);
            var water = new Color(.37f,.72f,.59f,.85f);
            if (t<0)
            {
                float age=t+.557f;
                var drop = p + Y*(h-4.87f*age*age);
                Line(drop,drop+Y*(.022f+.14f*age),.009f,water,.13f);
                Glow(drop,.016f,new Color(1.4f,2,2.2f));
                Glow(drop,.023f,new Color(.3f,.65f,.8f,.16f));
            }
            else
            {
                if(t<.31f)
                for(int j=0;j<8;j++)
                {
                    var v = Radial(j*2.4f+seed)*(.31f+.18f*Sin(j))+Y*(1.1f+.41f*Sin(j*12.2f));
                    var q=p+t*(v-Y*4.9f*t);
                    if(q.y>p.y) Line(q,q+(v-Y*9.8f*t)*.025f,.005f,water,.45f);
                }
                for(int ring=0;ring<2;ring++)
                {
                    float age=t-ring*.125f;
                    if(age<0 || age>.73f) continue;
                    float r=.018f+.55f*age-.21f*age*age;
                    water.a=(.68f-ring*.28f)*(1-age/.73f);
                    var origin=p+Y*.005f;
                    var a=Vector3.right;
                    for(int j=1;j<=32;j++)
                    {
                        var b=Radial(j*PI/16);
                        Quad(origin+a*r,origin+b*r,origin+b*(r+.009f),origin+a*(r+.009f),water);
                        a=b;
                    }
                }
            }
            Glow(p+Y*h,.019f,new Color(.56f,.81f,.94f,.7f));
        }

        void Spores(Vector3 p, float t)
        {
            for(int j=0;j<21;j++)
            {
                float age=Repeat(t*(.19f+.06f*Sin(j))+j*.618f,1);
                var q=p+Radial(j*3.9f+t*.43f)*(.12f+.39f*age)+Y*(.12f+age*.89f);
                float a=Sin(age*PI)*(.59f+.28f*Cos(j+t*3));
                Glow(q,.039f,new Color(.04f,.64f,.57f,a*.21f));
                Glow(q,.009f,new Color(.35f,1.45f,1.15f,a));
            }
        }

        float StoneHeight(Vector3 local)
        {
            // 128 samples over 3 metres, millimetres biased by 100.
            int i=Clamp(RoundToInt(64+local.x*(128/.03f)),1,126)
                +128*Clamp(RoundToInt(64+local.y*(128/.03f)),1,126);
            int top=heights[i];
            for(int y=-128;y<=128;y+=128)
                for(int x=-1;x<=1;x++) top=Max(top,(int)heights[i+x+y]);
            return (top-100)*.00001f;
        }

        Walker NewWalker(Vector3Int cell)
        {
            uint seed = unchecked((uint)(cell.GetHashCode() ^ salt));
            return new Walker { state = seed | 1u };
        }

        void SeedRoaches(Vector3 origin, Vector3Int cell)
        {
            int count = 2 + Stonework.Roll(cell,salt ^ 782) % 5;
            for(int j=0;j<count;j++)
            {
                var w = NewWalker(cell + new Vector3Int(97*j,31*j,57*j));
                w.forward = Radial(w.Range(0,2*PI));
                w.radius = w.Range(.86f,1.63f);
                w.size = w.Range(.033f,.045f);
                w.wait = w.Range(0,1.6f);
                var p = origin + new Vector3(w.Range(-1.15f,1.15f),0,w.Range(-1.15f,1.15f));
                Floor(ref p);
                sites.Add(new Site { kind=Kind.Roach, p=p, insect=w });
            }
        }

        bool Floor(ref Vector3 p)
        {
            if (!floors.TryGetValue(TileKey(p),out var m)) return false;
            var local = m.inverse.MultiplyPoint3x4(p);
            local.z = StoneHeight(local);
            p = m.MultiplyPoint3x4(local);
            return true;
        }

        void Advance(Site s, float dt, Vector3 delta)
        {
            var w = s.insect;
            bool spider = s.kind == Kind.Web;
            if (!spider)
            {
                w.rest -= dt;
                w.panic -= dt;
                var away = new Vector3(-delta.x,0,-delta.z);
                if (w.rest <= 0 && Abs(delta.y)<2.25f && away.sqrMagnitude < w.radius*w.radius)
                {
                    w.panic = w.Range(.46f,1.18f);
                    w.rest = w.panic+w.Range(.35f,1.4f);
                    w.wait = w.Range(.02f,.19f);
                    w.length = 0;
                    if (away.sqrMagnitude>.001f)
                        w.target = Quaternion.AngleAxis(w.Range(-52,52),Y)*away.normalized;
                    else w.target = w.forward;
                }
            }
            w.wait -= dt;
            if (w.wait>0) return;
            if (w.length<=0)
            {
                if (spider)
                {
                    // Stay within the silk triangle. Vary both distance and direction.
                    // Try a side branch before allowing an immediate reversal
                    // at an outer edge where choices are limited.
                    for (int attempt=0;attempt<8;attempt++)
                    {
                        float a = w.Range(.14f,.37f);
                        var goal = w.origin+w.across*a+s.axis*w.Range(.15f,.68f-a);
                        var path = goal-s.p;
                        if (path.sqrMagnitude<.0049f) continue;
                        var heading = path.normalized;
                        if (attempt<7 && Vector3.Dot(heading,w.forward)<-.68f) continue;
                        w.length = path.magnitude;
                        w.target = heading;
                        w.speed = w.Range(.065f,.165f);
                        break;
                    }
                    if (w.length<=0) return;
                }
                else
                {
                    bool fleeing = w.panic>0;
                    w.speed = fleeing ? w.Range(1.04f,1.92f) : w.Range(.105f,.36f);
                    w.length = fleeing ? w.speed*w.panic : w.Range(.12f,1.08f);
                    float turn = fleeing ? 18 : 105;
                    w.target = Quaternion.AngleAxis(w.Range(-turn,turn),Y)*(fleeing ? w.target : w.forward);
                }
            }

            w.forward = Vector3.RotateTowards(w.forward,w.target,dt*(spider ? 4 : w.panic>0 ? 27 : 14),0);
            if (Vector3.Dot(w.forward,w.target)<.997f) return;
            float step = Min(w.length,dt*w.speed);
            var next = s.p+w.target*step;
            if (!spider)
            {
                // Stop before gaps, walls, doors and furniture, even during a sprint.
                var probe = next+w.target*.067f;
                if (!Floor(ref probe) || !Floor(ref next) ||
                    Physics.SphereCast(s.p+Y*.09f,.032f,w.target,out _,step+.066f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    w.target = Quaternion.AngleAxis(w.Range(98,238),Y)*w.forward;
                    if (w.panic<=0) w.forward=w.target;
                    w.length = 0;
                    w.speed = 0;
                    w.wait = w.Range(.025f,.12f);
                    return;
                }
                next.y = Lerp(s.p.y,next.y,1-Exp(-dt*55));
            }
            s.p = next;
            w.stride += Min(step*(spider ? 83 : 107),dt*70);
            w.length -= step;
            if (w.length<=0)
            {
                w.speed=0;
                w.wait = spider ? w.Range(.35f,1.72f) : w.Range(.06f,1.47f);
            }
        }

        void Bug(Vector3 p, Vector3 n, Vector3 f, float size, float t, bool spider, float gait)
        {
            Vector3 x=Vector3.Cross(n,f).normalized*size, z=f*size, y=n*size;
            var shell=spider ? new Color(.026f,.013f,.01f) : new Color(.067f,.029f,.011f);
            var dark=new Color(.012f,.006f,.004f);
            int count=spider ? 4 : 3;
            var root=p+y*(spider ? .63f : .28f);
            if(!spider)
            {
                var shadow=p+y*.106f;
                Quad(shadow-x-z*1.85f,shadow-x+z*1.85f,shadow+x+z*1.85f,shadow+x-z*1.85f,new Color(0,0,0,.91f),1);
            }
            for(int side=-1; side<=1; side+=2)
            {
                for(int i=0;i<count;i++)
                {
                    float row=i*2f/(count-1)-1;
                    float step=t+PI*i+side*PI*.5f;
                    var lateral=x*side*(spider ? 1.48f : .89f)*(1-.32f*Abs(row));
                    var joint=root+lateral+y*(spider ? .45f : .07f)+z*row;
                    var foot=p+lateral*1.52f+z*(row*(spider ? 2.08f : 1.1f)+.32f*gait*Sin(step))
                        +y*(.05f+.4f*gait*Max(0,Cos(step)));
                    Line(root+z*row*.37f,joint,size*(spider ? .103f : .067f),dark,.76f);
                    Line(joint,foot,size*(spider ? .081f : .052f),dark,.16f);
                }
                if(!spider)
                {
                    float sweep=Sin(Time.time*6+side+t*.024f);
                    var bend=root+z*1.8f+x*side*(.39f+.18f*sweep)+y*.33f;
                    Line(root+z*.89f,bend,size*.032f,dark,.66f);
                    Line(bend,bend+z*.91f+x*side*(.57f+.2f*sweep)-y*.14f,size*.022f,dark,.14f);
                }
            }
            // Draw only the visible shell faces. Transparent triangles do not
            // write depth, so a far-side face would otherwise cover the near one.
            var body=root-z*.31f;
            Carapace(body,x,y,z,spider ? .68f : .46f,spider ? .6f : .269f,
                spider ? .77f : 1.13f,shell,!spider);
            Carapace(root+z*.65f,x,y,z,.42f,.31f,.46f,dark,false);
            if(spider)
            {
                var mark=body+y*.605f;
                Quad(mark-x*.135f,mark+z*.21f,mark+x*.135f,mark-z*.22f,new Color(.18f,.013f,.006f));
            }
        }

        void Carapace(Vector3 p, Vector3 x, Vector3 y, Vector3 z,
            float width, float height, float depth, Color baseColor, bool wings)
        {
            var view=(eye-p).normalized;
            var light=(Y+view).normalized;
            for (int j=0;j<8;j++)
            {
                float a=(j-4)*PI/8, b=a+PI/8;
                var start=p+z*(depth*Sin(a));
                var end=p+z*(depth*Sin(b));
                for (int k=0;k<10;k++)
                {
                    float u=k*PI/5, v=u+PI/5;
                    var edge=x*(width*Sin(u))+y*(height*Cos(u));
                    var next=x*(width*Sin(v))+y*(height*Cos(v));
                    var normal=((x*(Sin(u+PI/10)/width)+y*(Cos(u+PI/10)/height))*Cos(a+PI/16)
                        +z*(Sin(a+PI/16)/depth)).normalized;
                    if(Vector3.Dot(view,normal)<=0) continue;
                    float gloss=Pow(Max(0,Vector3.Dot(light,normal)),16);
                    var color=baseColor*(.28f+.65f*Max(0,Vector3.Dot(normal,light)));
                    color+=new Color(.075f,.051f,.032f)*gloss;
                    if(wings && (k==1 || k==8)) color*=.71f;
                    color.a=1;
                    Quad(start+edge*Cos(a),start+next*Cos(a),end+next*Cos(b),end+edge*Cos(b),color);
                }
                if(wings && Vector3.Dot(view,y)>0)
                    Line(start+y*(height*Cos(a)),end+y*(height*Cos(b)),x.magnitude*.024f,
                        new Color(.016f,.005f,.002f));
            }
        }

        struct Hit
        {
            public Vector3 point, recoil;
            public float time;
            public bool parry, metal, guard, firstPerson;
        }
        readonly Hit[] hits = new Hit[16];
        int head;
        void Impact(SurfaceType surface, Vector3 point, Vector3 direction, DamageOutcome outcome, Health victim)
        {
            bool parry = outcome == DamageOutcome.Parried;
            if (surface == SurfaceType.Wood && outcome == DamageOutcome.None)
            {
                Spray(Matter.Splinter,point,point.y-1,-direction.normalized,7,.76f,0);
                return;
            }
            bool metal = surface == SurfaceType.Metal || parry || outcome == DamageOutcome.Blocked;
            if (!metal && surface != SurfaceType.Stone) return;
            bool firstPerson = outcome != DamageOutcome.None && victim && victim.TryGetComponent<PlayerMelee>(out var player) &&
                BindShield(player);
            hits[head] = new Hit { point=point, recoil=-direction.normalized,
                time=Time.time, parry=parry, metal=metal, guard=outcome!=DamageOutcome.None, firstPerson=firstPerson };
            head = (head+1) % hits.Length;
        }

        void DrawHits(float now, bool overlay=false)
        {
            for(int i=0;i<hits.Length;i++)
            {
                var hit=hits[i];
                if (hit.firstPerson!=overlay) continue;
                float t=now-hit.time;
                if (hit.time<=0 || t>.43f) continue;
                var p=overlay ? ShieldPoint() : hit.point;
                if ((p-eye).sqrMagnitude>144) continue;
                float scale=overlay ? Clamp((eye-p).magnitude*.58f,.19f,.86f) : 1;
                var tint=hit.parry ? new Color(2.2f,3,4) : new Color(3.6f,.86f,.095f);
                if (hit.metal && t<.105f)
                {
                    float flash=1-t/.105f;
                    tint.a=flash;
                    Glow(p,scale*flash*(hit.parry ? (overlay ? .29f : .14f) : .16f),tint);
                    if(hit.parry)
                    {
                        var slash=(right+up*.49f)*flash*.39f*scale;
                        Line(p,p+slash,.014f*scale,tint,0);
                        Line(p,p-slash,.014f*scale,tint,0);
                    }
                }
                int count=hit.parry ? 24 : hit.metal ? 13 : 7;
                var normal=overlay ? Vector3.Cross(right,up) :
                    hit.recoil.sqrMagnitude>.01f ? hit.recoil : (eye-p).normalized;
                var x=Vector3.Cross(normal,Abs(normal.y)>.9f ? Vector3.right : Y).normalized;
                var y=Vector3.Cross(normal,x);
                if (hit.guard && t<.16f)
                {
                    float u=t/.16f;
                    float radius=scale*(hit.parry ? .37f : .23f)*Sqrt(u);
                    for (int arc=0;arc<3;arc++)
                    {
                        float a=arc*2.094f+i*.74f;
                        for (int k=0;k<9;k++,a+=.118f)
                        {
                            var start=p+radius*(x*Cos(a)+y*Sin(a));
                            var end=p+radius*(x*Cos(a+.118f)+y*Sin(a+.118f));
                            tint.a=(1-u)*.48f;
                            Line(start,end,scale*.006f*(1-u)*Sin((k+.5f)*PI/9),tint);
                        }
                    }
                }
                for(int j=0;j<count;j++)
                {
                    float a=j*2.4f+i;
                    float speed=(hit.parry ? 4.3f : 3.2f)*(1+.41f*Sin(j*42.3f));
                    float life=.32f+.11f*Sin(a*7);
                    if(t>=life) continue;
                    var v=(x*Cos(a)+y*Sin(a)+normal*.38f)*speed+Y*.73f;
                    var pos=p+scale*(v*(t-.99f*t*t)-Y*(4.9f*t*t));
                    float fade=1-t/life;
                    tint.a=fade;
                    if(hit.metal)
                    {
                        Glow(pos,scale*.011f*fade,tint);
                        float tail=overlay ? Min(t,.057f*fade) : .057f*fade;
                        Line(pos,pos-(v*(1-1.98f*t)-Y*9.8f*t)*(tail*scale),.0046f*scale*fade,tint,.04f);
                    }
                    else
                        Line(pos,pos+Radial(a+t*18)*.032f,.012f,new Color(.24f,.19f,.13f,fade),.32f);
                }
            }
        }
    }
}
