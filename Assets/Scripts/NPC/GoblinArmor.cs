using UnityEngine;

namespace DungeonGen
{
    // The plates share the live skeleton, including its ragdoll. Keep the
    // existing shield and parry responses independent of passive protection.
    internal sealed class GoblinArmor : MonoBehaviour,IDamageMitigator
    {
        internal static int Tier(int depth)=>depth>=10?3:depth>=7?2:depth>=4?1:0;
        internal int Grade {get;private set;}
        internal static float Physical(int grade,float pierce)=>Mathf.Lerp(grade switch{1=>.85f,2=>.75f,3=>.65f,_=>1},1,pierce);
        public int MitigationOrder=>100;
        public Mitigation Mitigate(ref DamageInfo hit)
        {
            if(hit.amount>0 && !hit.spell && hit.type is DamageType.Melee or DamageType.Thrown or DamageType.Projectile)
                hit.amount*=Physical(Grade,hit.roll.Pierce);
            return Mitigation.None;
        }
        internal static void Equip(Transform mob,int depth)
        {
            int tier=Tier(depth);
            if(tier==0 || !mob.TryGetComponent<GoblinBodyLanguage>(out _) || mob.TryGetComponent<GoblinArmor>(out _) ||
                !mob.TryGetComponent<Health>(out var hp) || hp.fragile)return;
            var body=mob.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh=Resources.Load<Mesh>("GoblinIron/Tier"+tier);
            var iron=Resources.Load<Material>("GoblinIron/Forged");
            if(!body || !iron || !mesh || body.bones.Length!=mesh.bindposeCount)
            {
                Debug.LogWarning("Goblin armor could not fit "+mob.name);
                return;
            }
            var plates=new GameObject("Riveted armor"){layer=body.gameObject.layer}.AddComponent<SkinnedMeshRenderer>();
            plates.transform.SetParent(body.transform,false);
            plates.sharedMesh=mesh;
            plates.sharedMaterial=iron;
            plates.bones=body.bones;
            plates.rootBone=body.rootBone;
            var bounds=body.localBounds;
            bounds.Expand(.2f);
            plates.localBounds=bounds;
            plates.quality=SkinQuality.Bone1;
            mob.gameObject.AddComponent<GoblinArmor>().Grade=tier;
            hp.RefreshMitigators();
        }
    }
}
