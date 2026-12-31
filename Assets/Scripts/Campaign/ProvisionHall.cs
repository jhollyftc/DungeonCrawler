using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // Both dates use the same masonry, counter and hearth. The northern wall
    // is the match cut to the Lower Cells, so leave its middle bay bare.
    internal sealed class ProvisionHall : MonoBehaviour
    {
        internal const string RootName = "Provisioner’s Hall";
        internal Transform Mate { get; set; }
        bool physical, passage;
        Transform furnishings, office, kitchen, ruin, working;
        readonly List<(Rect rect, Transform prop)> barriers = new();
        readonly HeldTorchFire[] flames = new HeldTorchFire[5];
        Light firelight;
        Material hiddenWeb, vapour;

        internal static ProvisionHall Make(Transform stage, Camera witness = null, bool passage = false)
        {
            var hall = new GameObject(RootName).AddComponent<ProvisionHall>();
            hall.transform.SetParent(stage, false);
            hall.passage = passage;
            hall.Build(witness);
            return hall;
        }

        internal static ProvisionHall BuildPhysical(Transform parent, ProvisionPort port)
        {
            // Fit props and their colliders on local axes before turning the
            // whole kit to face the generated corridor.
            var hall = new GameObject(RootName).AddComponent<ProvisionHall>();
            hall.physical = hall.passage = true;
            hall.Build(null);
            hall.transform.SetParent(parent, false);
            hall.transform.SetLocalPositionAndRotation(port.centre, port.rotation);
            ProvisionCounter.Place(hall);
            return hall;
        }

        Transform Node(string label, Transform parent, Vector3 position)
        {
            var t = new GameObject(label).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        Transform Set(string name, float x, float y, float z, float yaw = 0, float scale = 1, Transform era = null)
        {
            var source = furnishings.Find(name) ?? office.Find(name) ?? kitchen.Find(name);
            var t = Instantiate(source, era ? era : transform, false);
            t.localPosition = new(x, y, z);
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            t.localScale *= scale;
            return t;
        }

        static Bounds Extents(Transform t)
        {
            var parts = t.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        void Block(Transform t)
        {
            var b = Extents(t);
            var p = transform.InverseTransformPoint(b.center);
            if (physical)
            {
                Solid(p, b.size);
                return;
            }
            const float radius = .22f;
            barriers.Add((new Rect(p.x-b.extents.x-radius, p.z-b.extents.z-radius,
                b.size.x+2*radius, b.size.z+2*radius), t));
        }

        internal Vector3 Move(Vector3 from, Vector3 to)
        {
            to.x = Clamp(to.x, -4, 4);
            to.z = Clamp(to.z, passage ? -6.77f : -4, 4);
            if (passage && Min(from.z, to.z) < -3.88f)
            {
                if (Abs(from.x) > .6f) to.z = Max(to.z, -3.88f);
                else to.x = Clamp(to.x, -.6f, .6f);
            }
            foreach (var (r, prop) in barriers)
            {
                if (!prop.gameObject.activeInHierarchy) continue;
                if (r.Contains(new Vector2(to.x, from.z))) to.x = from.x;
                if (r.Contains(new Vector2(to.x, to.z))) to.z = from.z;
            }
            return to;
        }

        Light Pool(Transform era, Vector3 p, Color tint, float intensity, float radius)
        {
            var light = Node("Reflected light", era, p).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            if (!physical) light.cullingMask = 1 << 30;
            light.color = tint;
            light.range = radius;
            light.intensity = intensity;
            return light;
        }

        void Build(Camera witness)
        {
            furnishings = Resources.Load<GameObject>("Memories/Furnishings").transform;
            office = Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            kitchen = Resources.Load<GameObject>("Memories/ProvisionKit").transform;
            ruin = Node("Cold kitchen", transform, Vector3.zero);
            working = Node("Evening service", transform, Vector3.zero);
            working.gameObject.SetActive(false);
            for (int i = -1; i <= 1; ++i)
            {
                float a = 3*i;
                for (int j = -1; j <= 1; ++j)
                {
                    Set("HallFloor", a, -.079f, j*3);
                    Set("HallCeiling", a, 2.94f, j*3);
                }
                Set("Stone", a, 0, 4.5f, 180);
                if (i != 0) Set("Stone", a, 0, -4.46f);
                Set("Stone", -4.46f, 0, a, 90);
                if (i != 0) Set("Stone", 4.46f, 0, a, -90);
            }
            Entrance();
            Set("Stone", 5.45f, 0, 0, -90);
            Set("Window", 4.74f, 0, 0, -90, 1, ruin);
            if (!physical) CleanWindow();

            var counter = Set("Table", 0, 0, 3.35f);
            var size = Extents(counter).size;
            counter.localScale = new(2.84f/size.x, 1/size.y, 1.12f/size.z);
            Block(counter);
            Cookhouse(witness);
            Stores();
            Neglect();
            Pool(transform, new(3.54f, 2.04f, .12f), new(.39f,.65f,1), 4.9f, 6.3f);
            Pool(ruin, new(-2.66f, 2.23f, 1.96f), new(.48f,.64f,.92f), 3.37f, 5.98f);
            Pool(ruin, new(2.74f, 1.92f, 2.08f), new(.56f,.64f,.77f), 1.82f, 4.37f);
            Pool(ruin, new(-1.4f, 1.9f, -3.17f), new(.79f,.57f,.39f), 2.54f, 5.56f);
            if (physical)
            {
                enabled = false;
                return;
            }
            Pool(working, new(2.78f, 2.12f, 2.42f), new(1,.69f,.38f), 3.64f, 5.55f);
            Pool(working, new(-.84f, 1.92f, -3.42f), new(1,.63f,.32f), 4.11f, 6.64f);
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
        }

        void Solid(Vector3 centre, Vector3 size)
        {
            Node("Solid", transform, centre).gameObject.AddComponent<BoxCollider>().size = size;
        }

        void Entrance()
        {
            // The office arch includes an 18 cm sill. Sink it flush with the
            // flagstones while keeping the keystone at the 3 m ceiling.
            void Arch(float z) => Set("Vault", 0, -.19f, z).localScale = new(1, 1.064f, .805f);
            if (!passage)
            {
                Set("OakDoor", 0, 0, -4.46f);
                Set("Stone", 0, 0, -5.25f);
                return;
            }
            Arch(-4.46f);
            Set("HallFloor", 0, -.079f, -6);
            Set("HallCeiling", 0, 2.94f, -6);
            Set("Stone", -1.45f, 0, -6, 90);
            Set("Stone", 1.45f, 0, -6, -90);
            Set("Lantern", -.96f, 1.55f, -6.05f, 22);
            Pool(transform, new(-.77f, 1.79f, -5.95f), new(1,.58f,.26f), 2.64f, 4.21f);
            if (!physical)
            {
                Set("OakDoor", 0, 0, -7.5f);
                Set("Stone", 0, 0, -8.28f);
                return;
            }
            Arch(-7.5f);
            Solid(new(0,-.12f,0), new(9,.24f,9));
            Solid(new(0,3.12f,0), new(9,.24f,9));
            Solid(new(0,-.12f,-6), new(3,.24f,3));
            Solid(new(0,3.12f,-6), new(3,.24f,3));
            Solid(new(0,1.5f,4.5f), new(9,3,.37f));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Solid(new(sign*4.46f,1.5f,0), new(.36f,3,9));
                Solid(new(sign*3,1.5f,-4.46f), new(3,3,.37f));
                Solid(new(sign*1.45f,1.5f,-6), new(.34f,3,3));
                Solid(new(sign*1.10f,1.5f,-4.46f), new(.82f,3,.72f));
                Solid(new(sign*1.10f,1.5f,-7.5f), new(.82f,3,.72f));
            }
            Solid(new(0,2.63f,-4.46f), new(1.62f,.74f,.68f));
            Solid(new(0,2.63f,-7.5f), new(1.62f,.74f,.68f));
        }

        void CleanWindow()
        {
            var glass = Set("Window", 4.74f, 0, 0, -90, 1, working).GetComponentInChildren<MeshRenderer>(true);
            var slots = glass.sharedMaterials;
            hiddenWeb = new Material(Resources.Load<Shader>("Memories/Office"));
            hiddenWeb.SetFloat("_Mode", 3);
            for (int i = 0; i < slots.Length; ++i)
                if (slots[i] && slots[i].name.StartsWith("cobweb", System.StringComparison.OrdinalIgnoreCase))
                    slots[i] = hiddenWeb;
            glass.sharedMaterials = slots;
        }

        void Cookhouse(Camera witness)
        {
            Block(Set("Oven", -3.55f, 0, 2.74f, 90, .91f));
            Block(Set("CraneHearth", -3.55f, 0, .23f, 90));
            Block(Set("WashStation", -3.74f, 0, -2.48f, 90));
            Block(Set("SuppliesCrock", -2.89f, .012f, -2.87f, 62, .91f));
            if (physical) return;
            Block(Set("RootBasket", -2.68f, .013f, -2.09f, 16, .89f, working));
            Block(Set("SuppliesCrock", -3.54f, .012f, -.81f, -22, .86f, working));
            Block(Set("OliveCrockSetting", -3.14f, .012f, -.92f, 14, .89f, working));
            var fire = Resources.Load<Material>("CombatProps/WorldFire");
            for (int i = 0; i < flames.Length; ++i)
            {
                var t = Node("Hearth coals", working, new(-3.31f + (i%2)*.086f, .17f, .23f+(i-2)*.166f));
                var tongue = flames[i] = t.gameObject.AddComponent<HeldTorchFire>();
                if (witness) tongue.eye = witness.transform;
                tongue.worldFire = true;
                tongue.animateWhilePaused = true;
                tongue.fire = fire;
                tongue.radius = .138f;
                tongue.height = .38f;
                tongue.sparksPerSecond = i == 2 ? 8 : 2;
            }
            firelight = Pool(working, new(-2.83f, .73f, .39f), new(1,.43f,.15f), 7.8f, 7.2f);
            Steam();
        }

        void Steam()
        {
            var plume = Node("Simmering pot", working, new(-3.27f, .98f, .23f));
            plume.localRotation = Quaternion.Euler(-90,0,0);
            var particles = plume.gameObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.65f, 2.47f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.36f, .47f);
            main.startSize = new ParticleSystem.MinMaxCurve(.27f, .53f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 2*PI);
            main.startColor = new Color(.67f, .61f, .53f, .12f);
            main.maxParticles = 32;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 11;
            shape.radius = .106f;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .29f, 1, 1.4f));
            var spin = particles.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            var colour = particles.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(0, 1) });
            colour.color = fade;
            vapour = new Material(Resources.Load<Shader>("CombatProps/BlastSmoke"));
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = vapour;
        }

        void Stores()
        {
            var shelf = Set("ProvisionShelf", 3.93f, 0, 2.77f, -90, .94f, ruin);
            Block(shelf);
            Block(Set("Sacks", 2.71f, .014f, 3.39f, -12, .66f));
            var board = Set("CooksBoard", 3.61f, 0, -.12f, -90, .94f);
            Block(board);
            var worktop = Extents(board).size.y;
            Set("DrawstringBag", 3.37f, worktop, -.51f, 33, .66f);
            Set("PotRack", 2.64f, 1.38f, 4.19f, 180);
            Block(Set("Cask", 3.66f, .011f, -2.24f, 44, .97f));
            Block(Set("Cask", 3.54f, .011f, -3.36f, -12, .91f));
            var crate = Set("Crate", 2.48f, .012f, -3.48f, -7, .79f);
            Block(crate);
            if (physical) return;
            Set("Sacks", 2.48f, .012f+Extents(crate).size.y, -3.48f, 19, .56f, working);
            Set("CutWheelSetting", 3.52f, worktop, .11f, -64, .92f, working);
            Set("OliveCrockSetting", 3.88f, worktop, -.48f, 11, .84f, working);
            // The old pantry shelf is a single mesh including its spoiled food.
            // Match that footprint with stacked oak workbenches in the past so
            // the crocks and fresh roots actually rest on the wooden tiers.
            var size = Extents(shelf).size;
            float tier = size.y / 3;
            for (int i = 0; i < 3; ++i)
            {
                var shelfBoard = Set("Table", 3.93f, tier*i, 2.77f, -90, 1, working);
                var d = Extents(shelfBoard).size;
                shelfBoard.localScale = new(size.z/d.z, tier/d.y, size.x/d.x);
                if (i == 0) Block(shelfBoard);
            }
            Set("SuppliesCrock", 3.93f, .013f, 3.24f, 31, .96f, working);
            Set("SuppliesCrock", 3.91f, .013f, 2.76f, -41, .82f, working);
            Set("RootBasket", 3.91f, tier, 3.17f, 95, .81f, working);
            Set("DrawstringBag", 3.94f, tier, 2.55f, 36, .85f, working);
            Set("OliveCrockSetting", 3.93f, tier, 2.21f, 0, .88f, working);
            Set("RootBasket", 3.92f, 2*tier, 2.35f, 86, .87f, working);
            Set("SuppliesCrock", 3.83f, 2*tier, 3.33f, 14, .79f, working);
            Set("OliveCrockSetting", 4.04f, 2*tier, 3.02f, -7, .86f, working);
            Set("SuppliesCrock", 3.93f, size.y, 3.47f, 31, .77f, working);
            Set("OliveCrockSetting", 3.89f, size.y, 3.04f, -74, .94f, working);
            Set("RootBasket", 3.92f, size.y, 2.17f, 93, .74f, working);
            Set("DryingBraid", 3.57f, 1.04f, 3.72f, -97, .77f, working);
        }

        void Neglect()
        {
            // The actual anchor is the high tip of the corner web mesh.
            void Corner(float x, float z, float yaw, float scale)
            {
                var p = new Vector3(x, 3, z)-Quaternion.Euler(0,yaw,0)*new Vector3(.801f,1.50f,-.935f)*scale;
                Set("CornerWeb", p.x, p.y, p.z, yaw, scale, ruin);
            }
            Corner(4.27f, -4.29f, 0, 1.24f);
            Corner(-4.28f, -4.29f, 90, .82f);
            Corner(4.28f, 4.32f, -90, 1.01f);
            Corner(-4.28f, 4.32f, 180, .77f);
            Set("Canopy", -2.37f, 2.47f, .74f, 0, .83f, ruin);
            Set("Canopy", .92f, 2.63f, -2.58f, 0, .59f, ruin);
            Set("Rubble", -2.79f, .012f, 1.43f, 27, .92f, ruin);
            Set("Rubble", 2.84f, .012f, -1.88f, -11, .74f, ruin);
            Set("Rubble", 2.27f, .012f, 2.75f, 62, .58f, ruin);
            Set("Rubble", -2.24f, .012f, -3.81f, 148, .65f, ruin);
        }

        internal void SetPast(bool past)
        {
            working.gameObject.SetActive(past);
            ruin.gameObject.SetActive(!past);
        }

        void LateUpdate()
        {
            if (!working.gameObject.activeSelf) return;
            float t = Time.unscaledTime;
            firelight.intensity = 7.7f + .43f*Sin(11*t) + .31f*Cos(23*t);
            for (int i = 0; i < flames.Length; ++i)
                flames[i].height = (.55f-.081f*Abs(i-2))*(.71f+.55f*PerlinNoise(3.7f*i,t*3.8f));
        }

        void OnDestroy()
        {
            if (hiddenWeb) Destroy(hiddenWeb);
            if (vapour) Destroy(vapour);
        }
    }
}
