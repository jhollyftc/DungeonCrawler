using UnityEngine;

namespace DungeonGen
{
    public sealed class LureStone : MonoBehaviour
    {
        Vector3 velocity;
        int mask;
        bool struck;
        const float Radius=.045f;

        internal static void Throw(Vector3 eye,Vector3 aim)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name="Loose shale";
            go.GetComponent<Collider>().enabled=false;
            var renderer=go.GetComponent<Renderer>();
            var tint=new MaterialPropertyBlock();
            var slate=new Color(.36f,.31f,.26f);
            tint.SetColor("_Color",slate);
            tint.SetColor("_BaseColor",slate);
            renderer.SetPropertyBlock(tint);
            var stone=go.AddComponent<LureStone>();
            stone.mask=LayerMask.GetMask("Default","NPC","Doors","DoorBarred","Props","Destructible","Water");
            go.transform.position=eye-Vector3.up*.14f;
            go.transform.localScale=new Vector3(.1f,.062f,.082f);
            stone.velocity=aim*10.2f+Vector3.up*1.38f;
            Destroy(go,2.4f);
        }

        void FixedUpdate()
        {
            float dt=Time.fixedDeltaTime;
            velocity+=Physics.gravity*dt;
            transform.Rotate(390*dt,0,170*dt);
            if(!Physics.SphereCast(transform.position,Radius,velocity,out var hit,velocity.magnitude*dt,mask,QueryTriggerInteraction.Ignore))
            {
                transform.position+=velocity*dt;
                return;
            }
            if(struck){Destroy(gameObject);return;}
            struck=true;
            var point=hit.point+hit.normal*(Radius+.025f);
            transform.position=point;
            velocity=Vector3.Reflect(velocity,hit.normal)*.23f;
            // A single navigable clue at the contact, never at the thrower's feet.
            OneShotAudioPool.Play(Resources.Load<AudioClip>("LureStone"),point,.72f,1.17f,null,AudioSpatial.Default);
            if(!CoopSession.Guest)NoiseBus.Emit(point,.86f,transform,Faction.Player,NoiseKind.Distraction);
        }
    }
}
