using UnityEngine;

namespace DungeonGen
{
    // A dangerous barrel still carries, rolls and fractures like ordinary cargo.
    // Preserve its final HP until the fuse expires, even on a lethal first hit.
    [DisallowMultipleComponent, RequireComponent(typeof(DestructibleProp),typeof(CapsuleCollider))]
    public sealed class PowderBarrel : MonoBehaviour, IDamageMitigator
    {
        Health hp;
        CapsuleCollider hull;
        HazardFire fuse;
        bool vented;
        static Material paint;

        void Awake()
        {
            hp = GetComponent<Health>();
            hp.RefreshMitigators();
            hull = GetComponent<CapsuleCollider>();
            GetComponent<Carryable>().displayName = "Powder barrel";
            // Project pigment onto the exact staves, including the recessed faces.
            // The capsule is only a height reference, never the paint surface.
            if (!paint) paint=new Material(Resources.Load<Shader>("CombatProps/PowderPaint"));
            // An extra pass on the single-submesh barrel follows its LOD,
            // visibility and physics exactly, even when it is picked up.
            var renderer=GetComponent<MeshRenderer>();
            renderer.sharedMaterials=new[]{renderer.sharedMaterial,paint};
            var props=new MaterialPropertyBlock();
            var p=hull.center;
            props.SetVector("_Band",new Vector4(p.x,p.y,p.z,1f/(.294f*hull.height)));
            renderer.SetPropertyBlock(props,1);
        }

        public Mitigation Mitigate(ref DamageInfo info)
        {
            if (!vented && info.amount>0)
            {
                Ignite(false);
                info.amount=Mathf.Min(info.amount,Mathf.Max(0,hp.Current-1));
            }
            return Mitigation.None;
        }

        internal void Ignite(bool chain)
        {
            if (!vented && !fuse && !hp.IsDead)
                fuse=HazardFire.LightFuse(this,hull,chain ? .85f : 1.65f);
        }

        internal void Burst()
        {
            vented=true;
            var prop=GetComponent<DestructibleProp>();
            prop.burstForce=4.4f;
            prop.burstUpBias=.39f;
            hp.TakeDamage(new DamageInfo {amount=hp.max,point=hull.bounds.center,
                type=DamageType.Environment});
        }
    }
}
