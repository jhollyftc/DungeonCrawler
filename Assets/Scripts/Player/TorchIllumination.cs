using UnityEngine;

namespace DungeonGen
{
    // HeldTorchFire resolves sway and flame motion at 500. Sample its final
    // position before rendering so shadows and highlights follow the same fire.
    [DefaultExecutionOrder(550)]
    public sealed class TorchIllumination : MonoBehaviour
    {
        static readonly int ReturnLight = Shader.PropertyToID("_DungeonFireReturn");
        int solidMask;
        PlayerTorch owner;
        Light source;
        Transform eye;
        Vector3 rest, flame, lastOffset;
        float pulse, clearance = 1;
        Color original;
        LightShadows shadows;
        int flameFrame = -1;
        Vector3 reflection;
        float energy;

        internal void Init(PlayerTorch torch)
        {
            solidMask = LayerMask.GetMask("Default", "Doors", "Props", "Destructible", "DoorBarred");
            owner = torch;
            source = torch.torchLight;
            eye = source.transform.parent;
            rest = lastOffset = source.transform.localPosition;
            original = source.color;
            shadows = source.shadows;
            flame = source.transform.position;
        }

        internal void Follow(Vector3 point,float swing)
        {
            flame = point;
            pulse = swing;
            flameFrame = Time.frameCount;
        }

        void LateUpdate()
        {
            if (!owner || !owner.isActiveAndEnabled || !source || !source.isActiveAndEnabled || !eye)
            {
                Shader.SetGlobalVector(ReturnLight,Vector4.zero);
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            float raised = Mathf.SmoothStep(0,1,owner.Raise);
            float slow = Mathf.PerlinNoise(Time.time*2.6f,18.7f)-.5f;
            float side = Mathf.PerlinNoise(53.6f,Time.time*3.4f)-.5f;
            Vector3 right = Vector3.ProjectOnPlane(eye.right,Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right,Vector3.up);
            Vector3 belt = eye.position + right*.47f + forward*.48f - Vector3.up*.49f;
            bool tracking = flameFrame == Time.frameCount;
            if (tracking) lastOffset = eye.InverseTransformPoint(flame);
            else if (owner.IsHeld) lastOffset = Vector3.Lerp(lastOffset, rest, 8f * dt);
            Vector3 head = eye.TransformPoint(lastOffset);
            Vector3 point = Vector3.Lerp(belt,head,raised);
            point += (right*side*.115f + Vector3.up*(slow*.11f+pulse*.12f))*(.33f+.67f*raised);

            // The overlay can pass through a gate or a corner. Keep the world
            // light on the player's side and ease it back out after clearing it.
            Vector3 offset = point-eye.position;
            float length = offset.magnitude;
            float limit = 1;
            if (length>.001f && Physics.SphereCast(eye.position,.13f,offset/length,out var hit,
                                                    length,solidMask,QueryTriggerInteraction.Ignore))
                limit = Mathf.Clamp01((hit.distance-.025f)/length);
            clearance = Mathf.Min(limit,Mathf.MoveTowards(clearance,1,dt*5));
            point = eye.position + offset*clearance;
            source.transform.position = point;
            var mode = TorchCullingManager.ShadowsEnabled ? shadows : LightShadows.None;
            if (source.shadows != mode) source.shadows = mode;
            // Retain the authored hue of custom torches. Amber flame cores are
            // less saturated when the flame lengthens, redder near the belt.
            float heat = Mathf.Clamp01(.22f+.55f*raised+.74f*pulse+.19f*slow);
            if (original.r > original.g && original.g > original.b)
                source.color = new Color(original.r, original.g * (.83f+.19f*heat),
                    Mathf.Lerp(original.b, original.g, .34f+.25f*heat), original.a);
            if (!tracking) pulse = Mathf.MoveTowards(pulse,0,dt);
            UpdateReflection(point,forward,raised,dt);
        }

        // One broad diffuse return from nearby masonry. No second point light
        // and no extra shadow map. At the edge of an opening, ease the energy.
        void UpdateReflection(Vector3 point,Vector3 forward,float raised,float dt)
        {
            float gain = 0;
            Vector3 center = point;
            Vector3 ray = (forward + Vector3.down*.96f).normalized;
            if (Physics.Raycast(point,ray,out var hit,3.45f,solidMask,QueryTriggerInteraction.Ignore))
            {
                center = hit.point + hit.normal*.28f;
                gain = Mathf.Clamp01(1-hit.distance/3.45f);
            }
            float ease = 1-Mathf.Exp(-dt*11);
            if ((center-reflection).sqrMagnitude>9) { reflection=center; energy=0; }
            if (gain>0) reflection = Vector3.Lerp(reflection,center,ease);
            energy = Mathf.Lerp(energy,gain,ease);
            float amount = energy*source.intensity*Mathf.Lerp(.032f,.024f,raised);
            Shader.SetGlobalVector(ReturnLight,new Vector4(reflection.x,reflection.y,reflection.z,amount));
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(ReturnLight,Vector4.zero);
            if (!source) return;
            source.color = original;
            source.shadows = shadows;
            source.transform.localPosition = rest;
        }
    }
}