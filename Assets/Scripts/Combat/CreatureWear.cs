using UnityEngine;
using static UnityEngine.Mathf;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    // Created on the first resolved wound or shield block. Combat never depends on
    // renderer visibility. Local-space anchors are chosen once, at impact.
    [DefaultExecutionOrder(125)]
    public sealed partial class CreatureWear : MonoBehaviour
    {
        internal enum Zone : byte { Torso, Head, LeftArm, RightArm, LeftLeg, RightLeg, Tail }
        internal enum Hide : byte { Flesh=1, Bone, Arcane, Gel, Shell, Wood, Vine, Shield, Plate }
        internal Zone Last {get; private set;}
        internal int Regions {get; private set;}
        internal int Blocks {get; private set;}
        internal bool Broken => Blocks>=capacity;
        internal bool Has(Zone zone) => (Regions & (1 << (int)zone))!=0;
        internal float Side {get; private set;}
        Health life;
        Hide hide;
        int capacity;
        bool lowBody, tail, goblin;
        float size;
        MeshRenderer shield;
        Renderer[] skins;
        Transform[] joints;
        Transform carapace;
        static readonly int CrustU=Shader.PropertyToID("_CrustU"), CrustV=Shader.PropertyToID("_CrustV");
        MaterialPropertyBlock block;
        static readonly int Wear=Shader.PropertyToID("_Wear");
        static readonly int[] Sites={Shader.PropertyToID("_ScarA"),Shader.PropertyToID("_ScarB"),Shader.PropertyToID("_ScarC")};
        struct Scar
        {
            public Transform bone;
            public Vector3 local;
            public float radius;
            public int kind;
        }
        readonly Scar[] scars=new Scar[3];
        int head, count;
        bool finalMark;
        float nextDraw;
        internal static CreatureWear Ensure(Health hp)
        {
            if(hp.Wear)return hp.Wear;
            if(!hp.WearTarget())return null;
            var wear=hp.gameObject.AddComponent<CreatureWear>();
            hp.Wear=wear;
            wear.Bind(hp);
            return wear;
        }

        void Bind(Health hp)
        {
            life=hp;
            bool skeleton=TryGetComponent<SkeletonBodyLanguage>(out _);
            bool armed=TryGetComponent<SkeletonGuard>(out _);
            bool rat=TryGetComponent<DungeonRat>(out _);
            bool mimic=TryGetComponent<ChestMimic>(out _);
            if(TryGetComponent<StoneToad>(out var toad))carapace=toad.Carapace;
            hide=skeleton ? TryGetComponent<ShrineNecromancer>(out _) ? Hide.Arcane : armed ? Hide.Plate : Hide.Bone :
                TryGetComponent<SlimeCombat>(out _) ? Hide.Gel :
                carapace || TryGetComponent<SpiderHunt>(out _) ? Hide.Shell :
                mimic ? Hide.Wood : Hide.Flesh;
            lowBody=rat || hide==Hide.Shell || hide==Hide.Gel;
            tail=TryGetComponent<KoboldBodyLanguage>(out _) || (rat && hide==Hide.Flesh);
            size=TryGetComponent<Collider>(out var col)?Clamp(col.bounds.size.y,.45f,4):1.5f;
            if(hide==Hide.Gel)size=Min(size,1.09f);
            capacity=armed?4:3;
            block=new MaterialPropertyBlock();
            skins=mimic && GetComponentInChildren<ChestHinge>() is ChestHinge chest
                ? chest.GetComponentsInChildren<MeshRenderer>(true) : GetComponentsInChildren<SkinnedMeshRenderer>();
            indexed=rat;
            var list=new System.Collections.Generic.List<Transform>();
            foreach(var r in skins)
                if(r is SkinnedMeshRenderer skin)list.AddRange(skin.bones);
                else if(r is MeshRenderer)list.Add(r.transform);
            joints=list.ToArray();
            goblin=TryGetComponent<GoblinBodyLanguage>(out _);
            if(armed || goblin)
                foreach(var r in GetComponentsInChildren<MeshRenderer>())
                    if(r.name=="Shield"){shield=r;break;}
            SetupDetails();
        }

        bool indexed;
        internal void Record(DamageInfo hit,bool pulse,DamageOutcome result,Vector3 site)
        {
            if(life.Current<=0)
            {
                // A killing blow can leave a mark even on a one-hit kill.
                // Never overwrite an earlier wound or trigger a live reaction.
                finalMark=goblin && count<scars.Length;
                if(finalMark)Mark(transform.position+transform.rotation*site,hit);
                nextDraw=0;
                return;
            }
            if(result==DamageOutcome.Blocked)
            {
                if(shield && !Broken && shield.transform.IsChildOf(transform))
                {
                    Blocks++;
                    PaintShield();
                    if(Broken)Shatter(hit);
                }
                // A glancing blow can still deal chip damage, without placing a cut on the body.
                if(hit.amount>0)Advance(hit);
                return;
            }
            if(result!=DamageOutcome.None || hit.amount<=0)return;
            if(!pulse)
            {
                var p=transform.position+transform.rotation*site;
                Last=Region(site);
                Regions|=1<<(int)Last;
                Side=site.x<0?-1:1;
                Mark(p,hit);
                if(hide==Hide.Bone && hit.type is DamageType.Melee or DamageType.Projectile or DamageType.Thrown)
                    Fracture(hit,site);
            }
            Advance(hit);
            nextDraw=0;
        }

        Zone Region(Vector3 site)
        {
            float y=site.y/size;
            if(tail && site.z < -size*(lowBody?.5f:.24f) && y<.65f)return Zone.Tail;
            if(lowBody)
            {
                if(site.z>size*(hide==Hide.Shell?.33f:.42f))return Zone.Head;
                if(y<.34f || Abs(site.x)>.36f*size)return site.x<0?Zone.LeftLeg:Zone.RightLeg;
                return Zone.Torso;
            }
            if(y>.79f)return Zone.Head;
            if(y<.38f)return site.x<0?Zone.LeftLeg:Zone.RightLeg;
            if(Abs(site.x)>.133f*size)return site.x<0?Zone.LeftArm:Zone.RightArm;
            return Zone.Torso;
        }

        void Mark(Vector3 point,DamageInfo hit)
        {
            if((point-transform.position).sqrMagnitude>size*size*2.56f)point=transform.position+Vector3.up*size*.56f;
            float best=float.PositiveInfinity;
            Transform anchor=transform;
            foreach(var joint in joints)
            {
                if(!joint)continue;
                float d=(joint.position-point).sqrMagnitude;
                if(d<best){best=d;anchor=joint;}
            }
            var pos=Vector3.Lerp(point,anchor.position,hide==Hide.Shell?.075f:.21f);
            int kind=hit.type==DamageType.Burn?1:hit.type==DamageType.Venom?4:Element(hit.element);
            scars[head]=new Scar{bone=anchor,local=anchor.InverseTransformPoint(pos),
                radius=hide==Hide.Shell ? Clamp(size*.34f,.19f,.32f) : Clamp(size*.162f,.145f,.39f),kind=kind};
            head=(head+1)%3;
            count=Min(3,count+1);
        }

        static int Element(Power power)=>power switch
        {
            Power.Flame=>1,Power.Frost=>2,Power.Storm=>3,Power.Bloom=>4,_=>0
        };

        internal void Attach(Transform bone,Vector3 point)
        {
            if(goblin && life.Current<=0 && !finalMark)return;
            if(count==0 || !bone)return;
            ref var s=ref scars[(head+2)%3];
            s.bone=bone;
            s.local=bone.InverseTransformPoint(point);
        }

        void PaintShield()
        {
            shield.GetPropertyBlock(block);
            block.SetVector(Wear,new Vector4((float)Hide.Shield,(float)Blocks/capacity,0,0));
            shield.SetPropertyBlock(block);
        }

        internal void Restore()
        {
            Regions=count=head=stage=pieces=0;
            Side=0;
            Last=Zone.Torso;
            if(hide==Hide.Wood)GetComponentInChildren<MimicMouth>()?.Crack(0);
            if(brokenBody && intact)brokenBody.sharedMesh=intact;
            RestoreBones();
            Paint(0,true);
            enabled=false;
        }

        void LateUpdate()
        {
            if(!life || (life.IsDead && !goblin))
            {
                // World-space anchors would otherwise hang in the air during a ragdoll.
                count=0;
                Paint(1,true);
                enabled=false;
                return;
            }
            if(Time.time<nextDraw)return;
            bool visible=false;
            foreach(var r in skins)
                if(r && r.isVisible && r.enabled){visible=true;break;}
            if(!visible){nextDraw=Time.time+.19f;return;}
            float severity=1-life.Health01;
            if(severity<=0){Restore();return;}
            Paint(severity,false);
            // Scars are bone-local. Keep transforming them through the fall
            // and sink, without playing any breathing or injury behaviours.
            if(!life.IsDead)Present(severity);
        }

        void Paint(float severity,bool all)
        {
            int kinds=0;
            for(int i=0;i<count;i++)kinds|=scars[i].kind<<(3*i);
            var state=new Vector4((float)hide,severity,kinds,count);
            foreach(var r in skins)
            {
                if(!r || (!all && (!r.enabled || !r.isVisible)))continue;
                if(indexed)r.GetPropertyBlock(block,0);else r.GetPropertyBlock(block);
                block.SetVector(Wear,state);
                // The toad's mirrored UV islands meet on its nose and throat.
                // Project the cracks in the moving shell's own frame across the join.
                if(carapace)
                {
                    var t=carapace.position;
                    var u=(carapace.right+carapace.forward*.28f)*.44f;
                    var v=(carapace.up+carapace.forward*.63f)*.44f;
                    block.SetVector(CrustU,new Vector4(u.x,u.y,u.z,-Vector3.Dot(u,t)));
                    block.SetVector(CrustV,new Vector4(v.x,v.y,v.z,-Vector3.Dot(v,t)));
                }
                for(int i=0;i<count;i++)
                {
                    var s=scars[i];
                    Vector4 v=s.bone?s.bone.TransformPoint(s.local):Vector3.zero;
                    v.w=s.radius;
                    block.SetVector(Sites[i],v);
                }
                if(indexed)r.SetPropertyBlock(block,0);else r.SetPropertyBlock(block);
            }

        }
    }
}
