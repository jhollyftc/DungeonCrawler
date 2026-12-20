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
        static Mesh band;
        static Material paint;

        void Awake()
        {
            hp = GetComponent<Health>();
            hp.RefreshMitigators();
            hull = GetComponent<CapsuleCollider>();
            GetComponent<Carryable>().displayName = "Powder barrel";
            if (!band) BuildBand();
            var marking = new GameObject("Powder warning");
            marking.transform.SetParent(transform,false);
            marking.transform.localPosition = hull.center;
            marking.transform.localRotation = Quaternion.FromToRotation(Vector3.up,Vector3.forward);
            marking.transform.localScale = new Vector3(hull.radius,hull.height,hull.radius);
            marking.AddComponent<MeshFilter>().sharedMesh = band;
            marking.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }

        static void BuildBand()
        {
            const int count = 40;
            var v = new Vector3[(count+1)*2];
            var uv = new Vector2[v.Length];
            var triangles = new int[count*6];
            for(int i=0;i<=count;i++)
            {
                float u=(float)i/count, a=u*2*Mathf.PI;
                var p = new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*1.018f;
                int j=2*i;
                v[j]=p-Vector3.up*.147f;
                v[j+1]=p+Vector3.up*.147f;
                uv[j]=new Vector2(u*5,0);
                uv[j+1]=new Vector2(u*5,1);
                if(i==count) break;
                int k=i*6;
                triangles[k]=j;triangles[k+1]=j+2;triangles[k+2]=j+1;
                triangles[k+3]=j+2;triangles[k+4]=j+3;triangles[k+5]=j+1;
            }
            band=new Mesh {name="Painted powder warning",vertices=v,uv=uv,triangles=triangles};
            band.RecalculateNormals();
            paint=new Material(Resources.Load<Shader>("CombatProps/PowderPaint"));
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
