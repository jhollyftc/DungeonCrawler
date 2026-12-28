using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DungeonGen
{
    // Room cues use the same seed and geometry as the generated kit. Only nearby
    // sites own real lights. Sill patterns are clipped against the world depth.
    internal sealed class DungeonLightSpill : MonoBehaviour
    {
        const int Budget = 6;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int Door = Shader.PropertyToID("_Door");
        MaterialPropertyBlock properties;
        readonly List<Site> sites = new();
        readonly List<Site> active = new(Budget);
        readonly List<Site> desired = new(Budget);
        readonly Light[] lights = new Light[Budget];
        Mesh volume;
        Material material;
        FogSettings settings;
        float nextSelection;
        int layerMask;

        sealed class Site
        {
            public Vector3 point;
            public Color color;
            public float range, power, seed, score;
            public Light flame;
            public TorchFlicker flicker;
            public GameObject coals;
            public float weight;
            public bool corner, barred, accent;
            public DungeonDoorMarker marker;
            public PhysicsDoor leaf;
            public Quaternion closed;
            public Matrix4x4 frame;
            public MeshRenderer projector;
            public float width, sill;
        }

        static Color Palette(RoomType type) => type switch
        {
            RoomType.Barracks => new Color(1,.53f,.24f),
            RoomType.Armory => new Color(.69f,.8f,1),
            RoomType.Shrine => new Color(.76f,.4f,1),
            RoomType.Reliquary => new Color(1,.16f,.36f),
            RoomType.ThroneRoom or RoomType.Start => new Color(.23f,.86f,.95f),
            RoomType.Exit => new Color(1,.28f,.48f),
            RoomType.Study or RoomType.Library => new Color(.51f,.6f,1),
            RoomType.Merchant => new Color(.49f,.76f,1),
            RoomType.Kitchen => new Color(1,.44f,.16f),
            RoomType.Pantry => new Color(.75f,.81f,.46f),
            RoomType.Treasury => new Color(1,.75f,.26f),
            RoomType.ChestVault => new Color(.86f,.72f,.54f),
            _ => new Color(.47f,.72f,.86f)
        };

        internal void Build(DungeonVisualizer dungeon, GameObject sconces)
        {
            properties = new MaterialPropertyBlock();
            settings = dungeon.fog;
            var gen = dungeon.Generator;
            var grid = gen.Grid;
            float size = dungeon.cellSize;
            Vector3 origin = dungeon.transform.position;
            Vector3 Floor(Vector3Int cell) => origin + (cell + new Vector3(.5f,0,.5f))*size;
            var random = new System.Random(gen.DecorSalt(17354));
            float Phase() => (float)random.NextDouble()*80;
            layerMask = LayerMask.GetMask("Default","Doors","Props","NPC","Destructible","DoorBarred");

            foreach (var marker in dungeon.GetComponentsInChildren<DungeonDoorMarker>())
            {
                var room = gen.Rooms[marker.roomIndex];
                Vector3 inward = marker.direction;
                Vector3 floor = Floor(marker.hallwayCell)+inward*(.5f*size);
                var leaf = marker.GetComponentInChildren<PhysicsDoor>();
                var panel = leaf ? leaf.GetComponentInChildren<Renderer>() : null;
                Bounds bounds = panel ? panel.bounds : new Bounds(floor,Vector3.one*1.6f);
                float width = inward.x==0 ? bounds.extents.x : bounds.extents.z;
                sites.Add(new Site {
                    marker = marker, leaf = leaf, closed = leaf ? leaf.transform.rotation : Quaternion.identity,
                    barred = leaf && leaf.name.Contains("Prison"),
                    width = Mathf.Clamp(width,.5f,1.12f), sill = Mathf.Clamp(bounds.min.y-floor.y,.04f,.26f),
                    frame = Matrix4x4.TRS(floor,Quaternion.LookRotation(-inward),Vector3.one),
                    point = floor+inward*1.15f+Vector3.up*1.16f, range = 2.65f,
                    power = leaf ? 1.15f : .86f, color = Palette(room.Type), seed = Phase()
                });
            }

            // Low raking light gives the inhabitants and columns a silhouette.
            foreach (var room in gen.Rooms)
            {
                if (room.Type is not (RoomType.Barracks or RoomType.Armory or RoomType.ThroneRoom
                    or RoomType.Shrine or RoomType.Reliquary or RoomType.Exit)) continue;
                var cell = room.InteriorFloorCell;
                if (room.Holes.Contains(cell)) continue;
                sites.Add(new Site { point=Floor(cell)+Vector3.up*.94f, range=3.75f,
                    power=1.28f, color=Palette(room.Type), seed=Phase() });
            }

            // A nearby flame can throw a much softer return off the opposite
            // masonry at a bend. Never borrow firelight through a solid wall.
            if (sconces)
            {
                var used = new HashSet<Vector3Int>();
                bool Hall(Vector3Int c) => grid.InBounds(c) && grid[c]==CellType.Hallway;
                int solid = LayerMask.GetMask("Default","Doors","Props","DoorBarred");
                foreach (var flame in sconces.GetComponentsInChildren<Light>(true))
                {
                    Vector3 source = flame.transform.position;
                    var c = Vector3Int.FloorToInt((source-origin)/size);
                    float best = size*size*2.56f;
                    bool found = false;
                    Vector3Int bend = default;
                    Vector3 point = default;
                    for (int dx=-1;dx<=1;dx++)
                    for (int dz=-1;dz<=1;dz++)
                    {
                        var cell = c+new Vector3Int(dx,0,dz);
                        if (!Hall(cell) || used.Contains(cell)) continue;
                        if (!(Hall(cell+Vector3Int.left)||Hall(cell+Vector3Int.right)) ||
                            !(Hall(cell+Vector3Int.forward)||Hall(cell+Vector3Int.back))) continue;
                        var center = Floor(cell)+Vector3.up*1.1f;
                        float d = (center-source).sqrMagnitude;
                        if (d>=best || Physics.Linecast(source,center,solid,QueryTriggerInteraction.Ignore)) continue;
                        found=true;
                        best=d;
                        point=center;
                        bend=cell;
                    }
                    if (!found) continue;
                    used.Add(bend);
                    sites.Add(new Site { point=point, range=2.85f, power=.85f, corner=true,
                        flame=flame, flicker=flame.GetComponent<TorchFlicker>(), color=flame.color, seed=Phase() });
                }
            }

            // These share the existing six slots with door and corner bounce.
            foreach (var a in dungeon.roomAccents)
            {
                if(a.power<=0)continue; // particle-only sites share the air mesh
                var s = new Site { point=a.light, range=a.range, power=a.power,
                    color=a.color, seed=Phase(), accent=true };
                if (a.motion==RoomAccent.Drift.Cinders)
                {
                    // Reuse the hearth volume. Only wake it with its nearby
                    // light, once the gameplay camera exists on the live depth.
                    var go = s.coals = new GameObject("Cookhouse coals");
                    go.SetActive(false);
                    go.transform.SetParent(transform,false);
                    go.transform.position = a.source;
                    var fire = go.AddComponent<HeldTorchFire>();
                    fire.worldFire = true;
                    fire.fire = Resources.Load<Material>("CombatProps/WorldFire");
                    fire.height = .235f;
                    fire.radius = .112f;
                    fire.sparksPerSecond = 0;
                }
                sites.Add(s);
            }

            var shader = Resources.Load<Shader>("ThresholdLight");
            if (shader && shader.isSupported)
            {
                material = new Material(shader);
                volume = new Mesh { name="Threshold projection" };
                Vector3[] points = new Vector3[8];
                for(int i=0;i<8;i++) points[i]=new Vector3((i&1)==0?-1.5f:1.5f,
                    (i&2)==0?-.7f:.7f,(i&4)==0?-.45f:2.9f);
                volume.vertices = points;
                volume.triangles = new[]{0,2,1,1,2,3,4,5,6,5,7,6,0,4,2,2,4,6,
                    1,3,5,3,7,5,0,1,4,1,5,4,2,6,3,3,6,7};
                volume.UploadMeshData(true);
                foreach (var s in sites)
                {
                    if (!s.marker) continue;
                    var go = new GameObject("Threshold spill");
                    go.transform.SetParent(transform,false);
                    go.transform.SetPositionAndRotation(s.frame.GetColumn(3),s.frame.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = volume;
                    var r = s.projector = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.allowOcclusionWhenDynamic = false;
                    r.enabled = false;
                }
            }
        }

        void Select(Vector3 eye)
        {
            foreach (var s in sites)
            {
                Vector3 delta = s.point-eye;
                // A distant fireplace two storeys up should not displace
                // a lamp just down the aisle on the player's floor.
                if (s.accent) delta.y *= 2.5f;
                float d = delta.sqrMagnitude;
                float radius = s.accent ? 21 : 12;
                s.score = d<radius*radius && (!s.corner || (s.flame && s.flame.isActiveAndEnabled))
                    ? (1f-d/(radius*radius))*(active.Contains(s) ? 1.12f : 1) : 0;
            }
            desired.Clear();
            foreach (var s in sites)
            {
                if (s.score<=0) continue;
                int at=0;
                while (at<desired.Count && desired[at].score>=s.score) at++;
                if (at==Budget) continue;
                if (desired.Count==Budget) desired.RemoveAt(Budget-1);
                desired.Insert(at,s);
            }
            // Retiring lights keep their slot until dark. This avoids a flash
            // when several floors overlap within the selection radius.
            for (int i=active.Count-1;i>=0;i--)
            {
                var s=active[i];
                if (desired.Contains(s) || (s.score>0 && s.weight>0)) continue;
                if (s.projector) s.projector.enabled=false;
                if (s.coals) s.coals.SetActive(false);
                s.weight=0;
                active.RemoveAt(i);
            }
            foreach (var s in desired)
            {
                if (active.Count>=Budget) break;
                if (!active.Contains(s)) active.Add(s);
            }
        }

        Light GetLight(int index)
        {
            if (lights[index]) return lights[index];
            var go = new GameObject("Reflected light");
            go.transform.SetParent(transform,false);
            var lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.cullingMask = layerMask;
            lights[index] = lamp;
            return lamp;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam || settings==null || settings.spillStrength<=0) { DisableLights(); return; }
            Vector3 eye = cam.transform.position;
            if (Time.time>=nextSelection)
            {
                Select(eye);
                nextSelection = Time.time+.12f;
            }
            bool project = material && cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                && data.requiresDepthTexture;
            int index=0;
            foreach (var s in active)
            {
                float d = Vector3.Distance(eye,s.point);
                float fade = 1-Mathf.SmoothStep(0,1,s.accent ? Mathf.InverseLerp(12,21,d) : Mathf.InverseLerp(6,12,d));
                float ripple = Mathf.PerlinNoise(s.seed,Time.time*3.15f)-.5f;
                float slow = Mathf.Sin(s.seed+Time.time*1.52f);
                s.weight = Mathf.MoveTowards(s.weight,desired.Contains(s)?1:0,Time.deltaTime*5);
                float gain = settings.spillStrength*fade*s.weight*(1+.33f*ripple+.075f*slow);
                if (s.corner)
                {
                    float reference = s.flicker ? s.flicker.BaseIntensity : 1;
                    gain *= s.flame && s.flame.isActiveAndEnabled
                        ? Mathf.Clamp(s.flame.intensity/Mathf.Max(.1f,reference),0,1.35f) : 0;
                }
                var lamp = GetLight(index++);
                lamp.transform.position = s.point;
                lamp.color = s.color;
                lamp.range = s.range;
                lamp.intensity = s.power*gain;
                lamp.enabled = lamp.intensity>.002f;
                if (s.coals && s.coals.activeSelf!=lamp.enabled) s.coals.SetActive(lamp.enabled);

                if (!s.projector) continue;
                s.projector.enabled = project && s.marker && gain>0;
                if (!s.projector.enabled) continue;
                float open = s.leaf ? Mathf.SmoothStep(0,1,Quaternion.Angle(s.closed,s.leaf.transform.rotation)/42) : 1;
                properties.SetVector(Tint,(Vector4)s.color.linear*(.067f*gain));
                properties.SetVector(Door,new Vector4(open,s.barred?1:0,s.width,s.sill));
                s.projector.SetPropertyBlock(properties);
            }
            for (;index<Budget;index++) if (lights[index]) lights[index].enabled=false;
        }

        void DisableLights()
        {
            foreach(var site in active)
            {
                if(site.projector) site.projector.enabled=false;
                if(site.coals) site.coals.SetActive(false);
            }
            foreach (var lamp in lights) if (lamp) lamp.enabled=false;
        }
        void OnDisable() => DisableLights();
        void OnDestroy()
        {
            if (volume) Destroy(volume);
            if (material) Destroy(material);
        }
    }
}
