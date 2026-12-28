using UnityEngine;
using UnityEngine.Audio;

namespace DungeonGen
{
    // Cosmetic projectile. Sweep the whole step without creating a collider
    // that can block the player, absorb hits or set off a trap.
    public sealed class TossedFlask : MonoBehaviour
    {
        const float Radius = .055f;
        static int solid;
        static int Solid => solid != 0 ? solid :
            (solid=LayerMask.GetMask("Default","Doors","DoorJam","Props","Destructible","DoorBarred"));
        Vector3 velocity, spin;
        AudioClip impact, tap;
        AudioMixerGroup bus;
        Mesh shard;
        bool broken;

        public static void Launch(Transform source, ViewmodelCamera view, AudioClip impact,
                                  AudioClip tap, AudioMixerGroup group)
        {
            var camera = view.GetComponent<Camera>();
            var eye = camera.transform;
            // Keep apparent size and position across the overlay/world FOV change.
            Vector3 local = eye.InverseTransformPoint(source.position);
            local.z *= Mathf.Tan(view.viewmodelFieldOfView * Mathf.Deg2Rad * .5f) /
                       Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            Vector3 delta = eye.TransformVector(local);
            if (Physics.SphereCast(eye.position, Radius, delta.normalized, out var wall,
                                   delta.magnitude, Solid, QueryTriggerInteraction.Ignore))
                delta = delta.normalized * Mathf.Max(0,wall.distance-.005f);

            Spawn(source,eye.position+delta,eye,impact,tap,group);
        }

        internal static void Spawn(Transform source,Vector3 start,Transform eye,AudioClip impact,
                                    AudioClip tap,AudioMixerGroup group,bool companion=false)
        {
            var go = Instantiate(source.gameObject, start, source.rotation);
            if(companion)go.transform.localScale=source.lossyScale;
            go.name = "Empty flask";
            go.layer = 0;
            var empty = new MaterialPropertyBlock();
            source.GetComponent<MeshRenderer>().GetPropertyBlock(empty);
            empty.SetFloat("_Drink",1);
            var glass=go.GetComponent<MeshRenderer>();
            glass.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            glass.SetPropertyBlock(empty);
            var bottle = go.AddComponent<TossedFlask>();
            bottle.impact = impact;
            bottle.tap = tap;
            bottle.bus = group;
            Vector3 right = Vector3.ProjectOnPlane(eye.right,Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right,Vector3.up);
            bottle.velocity = forward * 3.25f + right * Random.Range(1.65f,2.1f)
                + Vector3.up * (1.25f + eye.forward.y * 1.7f);
            bottle.spin = right*510 - forward*660;
            Destroy(go,6);
        }

        void Update()
        {
            if (FloorTransition.Active) { Destroy(gameObject); return; }
            if (broken) return;
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            Vector3 step = (velocity + Physics.gravity * (.5f*dt))*dt;
            velocity += Physics.gravity * dt;
            transform.Rotate(spin.normalized,spin.magnitude*dt,Space.World);
            if (!Physics.SphereCast(transform.position,Radius,step.normalized,out var hit,
                                    step.magnitude,Solid,QueryTriggerInteraction.Ignore))
            {
                transform.position += step;
                return;
            }

            transform.position = hit.point + hit.normal*(Radius+.003f);
            if (hit.normal.y < .5f)
            {
                // Glance off masonry, then break on the floor.
                velocity = Vector3.Reflect(velocity,hit.normal)*.38f;
                spin *= -.58f;
                OneShotAudioPool.Play(tap,hit.point,.23f,1,bus,AudioSpatial.Default);
                tap = null;
                return;
            }

            broken = true;
            var glass = GetComponent<MeshRenderer>();
            glass.enabled = false;
            OneShotAudioPool.Play(impact,hit.point,.54f,Random.Range(.96f,1.04f),bus,AudioSpatial.Default);
            Burst(hit.normal,glass.sharedMaterial);
            Destroy(gameObject,2.4f);
        }

        void Burst(Vector3 normal, Material material)
        {
            // Draw the tumbling slivers as one mesh particle burst.
            shard = new Mesh { name = "Flask splinter" };
            shard.vertices = new[] {new Vector3(-.5f,0,-.22f), new Vector3(.45f,0,-.1f),
                new Vector3(.19f,.13f,.27f), new Vector3(-.38f,.04f,.14f)};
            shard.triangles = new[]{0,2,1,0,3,2};
            shard.RecalculateNormals();
            transform.rotation = Quaternion.FromToRotation(Vector3.forward,normal);
            var pieces = new GameObject("Glass shards");
            pieces.transform.SetParent(transform,false);
            var system = pieces.AddComponent<ParticleSystem>();
            system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.75f,2.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.8f,3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.022f,.068f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0,6.28f);
            main.gravityModifier = 1;
            main.maxParticles = 32;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 81;
            shape.radius = .034f;
            var roll = system.rotationOverLifetime;
            roll.enabled = true;
            roll.separateAxes = true;
            roll.x = 15;
            roll.y = 9;
            roll.z = 6;
            var bounce = system.collision;
            bounce.enabled = true;
            bounce.type = ParticleSystemCollisionType.World;
            bounce.collidesWith = Solid;
            bounce.bounce = .34f;
            bounce.dampen = .35f;
            bounce.radiusScale = .36f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,1),
                new Keyframe(.62f,1),new Keyframe(1,0)));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = shard;
            renderer.sharedMaterial = material;
            var splinter = new MaterialPropertyBlock();
            splinter.SetFloat("_Splinter",1);
            renderer.SetPropertyBlock(splinter);
            system.Play();
            system.Emit(32);
        }

        void OnDestroy() { if (shard) Destroy(shard); }
    }
}
