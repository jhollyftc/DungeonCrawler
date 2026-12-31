using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    /// <summary>Depth-tested slices through a moving volume of fire, plus individual airborne embers.</summary>
    [DefaultExecutionOrder(500)]
    public sealed class HeldTorchFire : MonoBehaviour
    {
        public Material fire;
        public PlayerTorch owner;
        internal bool worldFire;
        [Range(.12f, .4f)] public float height = .265f;
        [Range(.04f, .14f)] public float radius = .093f;
        [Range(0, 2)] public float drag = 1f;
        [Range(0, 1)] public float gripSway = .32f;
        [Range(0, 30)] public float sparksPerSecond = 13f;

        const int Count = 14;
        const int Slices = 20, Rows = 9;
        const int VolumeVertices = 2 * Slices * Rows;
        const int VertexCount = VolumeVertices + Count * 4;
        struct Spark
        {
            public Vector3 p, velocity;
            public float age, life, size;
        }

        readonly Spark[] sparks = new Spark[Count];
        readonly Vector3[] vertices = new Vector3[VertexCount];
        readonly Vector2[] uv = new Vector2[VertexCount];
        readonly Color32[] tint = new Color32[VertexCount];
        Mesh mesh;
        MeshRenderer target;
        MaterialPropertyBlock properties;
        // A memory renders into its own camera while the dungeon is paused.
        internal Transform eye;
        Vector3 previous;
        Vector3 wind, wake;
        float clock, credit;
        uint random = 7139;
        bool tracking;
        static readonly int Flow = Shader.PropertyToID("_TimeSeconds");
        static readonly int Loss = Shader.PropertyToID("_ShadeLoss");
        static readonly int Step = Shader.PropertyToID("_Step");

        float Sample()
        {
            random = unchecked(random * 1664525u + 1013904223u);
            return (random >> 8) / 16777216f;
        }

        void Awake()
        {
            if (!eye)
            {
                var camera = worldFire ? Camera.main : GetComponentInParent<Camera>();
                if (camera) eye = camera.transform;
            }
            if (!eye || !fire) { enabled = false; return; }
            if (worldFire) clock=Mathf.Repeat(transform.position.x*3.1f+transform.position.z,13);
            var go = new GameObject(worldFire ? "Burning fuel" : "Hand flame and sparks") { layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            target = go.AddComponent<MeshRenderer>();
            target.sharedMaterial = fire;
            target.shadowCastingMode = ShadowCastingMode.Off;
            target.receiveShadows = false;
            target.allowOcclusionWhenDynamic = false;
            target.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            properties = new MaterialPropertyBlock();
            mesh = new Mesh { name = "Torch plume" };
            mesh.MarkDynamic();
            int[] triangles = new int[6 * (Slices * (Rows - 1) + Count)];
            int t = 0;
            for (int slice = 0; slice < Slices; slice++)
            for (int j = 0; j < Rows - 1; j++)
            {
                int a = 2 * (slice * Rows + j);
                triangles[t++] = a; triangles[t++] = a+1; triangles[t++] = a+2;
                triangles[t++] = a+1; triangles[t++] = a+3; triangles[t++] = a+2;
            }
            for (int i = 0; i < Count; i++, t += 6)
            {
                int v = VolumeVertices + i * 4;
                uv[v] = Vector2.zero; uv[v+1] = Vector2.right;
                uv[v+2] = Vector2.one; uv[v+3] = Vector2.up;
                triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
                triangles[t+3] = v; triangles[t+4] = v+2; triangles[t+5] = v+3;
            }
            for (int k = 0; k < Slices; k++)
            for (int j = 0; j < Rows; j++)
            {
                int v = 2 * (k * Rows + j);
                float h = (j - 2) * .24f;
                float half = HalfWidth(k);
                uv[v] = new Vector2(-half, h);
                uv[v+1] = new Vector2(half, h);
                tint[v] = tint[v+1] = new Color32(0, (byte)(255f * (k + .5f) / Slices), 0, 255);
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (worldFire ? 5f : 2f));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        // Trim empty corners of the cylindrical volume to save transparent overdraw.
        static float HalfWidth(int k)
        {
            float z = 1.75f * (1f - (2f * k + 1f) / Slices);
            return Mathf.Sqrt(1.75f * 1.75f - z * z);
        }

        void OnEnable()
        {
            tracking = false;
            if (target) target.enabled = true;
        }

        void OnDisable()
        {
            if (target) target.enabled = false;
            if (owner) owner.ResetFlame();
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }

        void Quad(int i, Vector3 center, Vector3 across, Vector3 along, Color32 color)
        {
            int v = VolumeVertices + i * 4;
            vertices[v] = center - across - along;
            vertices[v+1] = center + across - along;
            vertices[v+2] = center + across + along;
            vertices[v+3] = center - across + along;
            tint[v] = tint[v+1] = tint[v+2] = tint[v+3] = color;
        }

        internal bool animateWhilePaused;

        void LateUpdate()
        {
            if (!eye) return;
            float dt = animateWhilePaused ? Time.unscaledDeltaTime : Time.deltaTime;
            var delta = transform.position - previous;
            previous = transform.position;
            if (!tracking || dt > .12f || delta.sqrMagnitude > 1f)
            {
                tracking = true;
                delta = Vector3.zero;
                wind = wake = Vector3.zero;
                credit = 0;
                System.Array.Clear(sparks, 0, Count);
            }
            if (dt <= 0) return;
            clock += dt;
            // Work in world metres. Forward motion streams fire back toward
            // the player. It doesn't become a horizontal screen-space offset.
            var inverse = transform.worldToLocalMatrix;
            var axis = worldFire ? Vector3.up : (previous - transform.parent.position).normalized;
            var up = worldFire ? Vector3.up : Vector3.Slerp(eye.up, Vector3.up, .48f);
            var depth = Vector3.ProjectOnPlane(previous - eye.position, up).normalized;
            var right = Vector3.Cross(up, depth).normalized;
            var air = Vector3.ClampMagnitude(-delta * (.15f * drag / dt), .75f);
            wind = Vector3.Lerp(wind, air, 1f - Mathf.Exp(-dt * 19f));
            wake = Vector3.Lerp(wake, wind, 1f - Mathf.Exp(-dt * 10f));
            Vector3 bend = Vector3.ProjectOnPlane(wake, up);
            float pulse = (Mathf.PerlinNoise(clock * 4.7f, 2.34f) - .5f) * .31f
                        + (Mathf.PerlinNoise(7.21f, clock * 11f) - .5f) * .115f;
            float length = height * Mathf.Clamp(1.02f + pulse + Vector3.Dot(wake, up) * .35f
                - .29f * bend.magnitude, .6f, 1.28f);
            float loss = ShadeLight.Loss(previous)*(worldFire?1f:.72f);
            length *= 1f-.74f*loss;
            float width = radius * (1.20f - pulse * .4f);
            Vector3 drift = height * .73f * bend;
            // Cut the plume back-to-front around its curved spine. The lower
            // sections follow the actual shaft, even as the hand rolls over.
            float spacing = width * 3.5f / Slices;
            for (int j = 0; j < Rows; j++)
            {
                float h = (j - 2) * .24f;
                float rise = h * length;
                float y = Mathf.Clamp01(h);
                Vector3 middle = h < 0 ? axis * (.083f * (j - 2))
                    : up * rise + drift * (y * y) + axis * (.018f * Mathf.Sin(y * Mathf.PI));
                Vector3 across = inverse.MultiplyVector(right * width);
                for (int k = 0; k < Slices; k++)
                {
                    float z = (Slices * .5f - k - .5f) * spacing;
                    Vector3 center = inverse.MultiplyVector(middle + depth * z);
                    int v = 2 * (k * Rows + j);
                    var extent = across * uv[v+1].x;
                    vertices[v] = center - extent;
                    vertices[v+1] = center + extent;
                }
            }
            properties.SetFloat(Loss, loss);
            properties.SetFloat(Flow, clock);
            properties.SetFloat(Step, worldFire ? .92f : spacing / .016f);
            target.SetPropertyBlock(properties);
            if (owner) owner.FollowFlame(previous + up * (length * .32f) + drift * .15f, pulse);

            credit = Mathf.Min(2f, credit + sparksPerSecond * dt * (1f-loss) * (1 + wind.magnitude * .6f));
            for (int i = 0; i < Count; i++)
            {
                ref Spark s = ref sparks[i];
                if (s.age >= s.life && credit >= 1f)
                {
                    credit--;
                    s.age = 0;
                    s.life = .16f + Sample() * .34f;
                    s.size = .0011f + Sample() * .0018f;
                    s.p = right * ((Sample() - .5f) * width * 1.58f) + up * length * .2f
                        + depth * ((Sample() - .5f) * width);
                    s.velocity = right * ((Sample() - .5f) * .51f) + up * (.57f + Sample() * .48f) + wind * .3f;
                    if (worldFire) { s.size *= 3; s.velocity *= 2; }
                }
                if (s.age >= s.life)
                {
                    Quad(i, default, default, default, default);
                    continue;
                }
                s.age += dt;
                float age = Mathf.Clamp01(s.age / s.life);
                Vector3 motion = s.velocity + wind * .91f;
                s.p += motion * dt;
                Vector3 along = Vector3.ProjectOnPlane(motion, eye.forward).normalized;
                Quad(i, inverse.MultiplyVector(s.p), inverse.MultiplyVector(Vector3.Cross(along, eye.forward) * s.size),
                    inverse.MultiplyVector(along * (s.size + .004f * motion.magnitude)),
                    new Color32(255, (byte)(255 * age), 0, (byte)(255 * (1 - age * age))));
            }
            mesh.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
            mesh.colors32 = tint;
        }
    }
}

