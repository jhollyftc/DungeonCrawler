using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        WoundSurfaces surfaces;
        readonly List<SkinnedMeshRenderer> renderers = new();
        readonly Matrix4x4[] poses = new Matrix4x4[128];
        readonly Injury[] injuries = new Injury[32];

        struct Injury
        {
            public Health owner;
            public BloodKind kind;
            public Transform primary, secondary;
            public WoundSurfaces.Sample site;
            public Vector3 cut, previous;
            public float opened, until, last, interval, size, severity, offset;

            public Vector3 Position => Vector3.Lerp(primary.TransformPoint(site.a),
                secondary.TransformPoint(site.b),site.blend);
        }

        void OpenWound(Health owner, Vector3 point, Vector3 cut, DamageInfo hit, bool lethal, BloodKind kind)
        {
            if (!surfaces || surfaces.skins==null ||
                (hit.type!=DamageType.Melee && hit.type!=DamageType.Projectile && hit.type!=DamageType.Thrown))
                return;

            // Resolve the capsule contact against the posed flesh, once per hit.
            // Subsequent frames transform only the chosen point.
            owner.GetComponentsInChildren(false,renderers);
            var front = (eye-owner.transform.position).normalized;
            if (hit.instigator)
                front=(hit.instigator.transform.position-owner.transform.position).normalized;
            float best=.65f*.65f;
            var wound=new Injury{kind=kind};
            Vector3 center=default;
            foreach (var renderer in renderers)
            foreach (var skin in surfaces.skins)
            {
                if (renderer.sharedMesh!=skin.mesh || !renderer.enabled) continue;
                var bones=renderer.bones;
                if (bones.Length>poses.Length) continue;
                for (int j=0;j<bones.Length;j++)
                    if (bones[j]) poses[j]=bones[j].localToWorldMatrix;
                foreach (var site in skin.points)
                {
                    if (site.primary>=bones.Length || site.secondary>=bones.Length) continue;
                    var matrix=poses[site.primary];
                    var p=Vector3.Lerp(matrix.MultiplyPoint3x4(site.a),
                        poses[site.secondary].MultiplyPoint3x4(site.b),site.blend);
                    float cost=(p-point).sqrMagnitude;
                    if (cost>=best) continue;
                    var normal=matrix.MultiplyVector(site.normal).normalized;
                    float facing=Vector3.Dot(front,normal);
                    cost+=.013f*(1-facing);
                    if (cost>=best || !bones[site.primary] || !bones[site.secondary]) continue;
                    wound.primary=bones[site.primary];
                    wound.secondary=bones[site.secondary];
                    wound.site=site;
                    center=p;
                    best=cost;
                }
            }
            renderers.Clear();
            if (!wound.primary) return;
            if(owner.Wear)owner.Wear.Attach(wound.primary,center);
            // Repeated strikes at one location reopen it. Cap at two per enemy.
            float now=Time.time, oldest=float.MaxValue, ownOldest=float.MaxValue;
            int index=0, own=-1, count=0;
            for (int i=0;i<injuries.Length;i++)
            {
                ref var other=ref injuries[i];
                float expiry=other.owner ? other.until : -1;
                if (expiry<oldest) { oldest=expiry; index=i; }
                if (other.owner!=owner || expiry<=now) continue;
                if (other.primary && other.secondary && (other.Position-center).sqrMagnitude<.0144f)
                {
                    index=i;
                    count=0;
                    break;
                }
                if (expiry<ownOldest) { ownOldest=expiry; own=i; }
                count++;
            }
            if (count>=2) index=own;

            wound.owner=owner;
            wound.cut=wound.primary.InverseTransformDirection(cut);
            wound.severity=Clamp01(hit.amount/38f + .6f*(1-owner.Health01));
            wound.opened=now;
            wound.until=now+(lethal ? 1.25f : Lerp(5,12,wound.severity)+7*owner.WoundSeverity);
            wound.size=Lerp(.012f,.019f,wound.severity);
            wound.last=now+.14f;
            wound.interval=Lerp(.55f,.27f,wound.severity);
            wound.previous=center;
            wound.offset=Sample()-.5f;
            injuries[index]=wound;
        }

        void DrawWounds(float now)
        {
            for (int i=0;i<injuries.Length;i++)
            {
                ref var w=ref injuries[i];
                if (!w.owner || !w.primary || !w.secondary || now>=w.until ||
                    !w.owner.gameObject.activeInHierarchy || w.owner.Health01>=1)
                {
                    w=default;
                    continue;
                }
                if (w.owner.IsDead) w.until=Min(w.until,now+1.25f);
                var position=w.Position;
                var velocity=Vector3.ClampMagnitude((position-w.previous)/Max(.001f,Time.deltaTime),2.4f);
                w.previous=position;
                if ((eye-position).sqrMagnitude>144 || now<w.last) continue;
                var normal=w.primary.TransformDirection(w.site.normal).normalized;
                var along=Vector3.ProjectOnPlane(w.primary.TransformDirection(w.cut),normal);
                if (along.sqrMagnitude<.04f) along=Vector3.Cross(normal,Abs(normal.y)<.89f ? Y : Vector3.right);
                along.Normalize();
                var across=Vector3.Cross(along,normal);
                var start=position+normal*.009f;
                float remaining=Clamp01((w.until-now)*1.4f);
                float growth=Clamp01((now-w.last)/w.interval);
                float size=w.size;
                var shear=along*size*2.7f;
                var width=across*size*.62f;
                // Break the edge of the cut and let blood collect at its low end.
                var crease=start+width*.37f;
                var dark=new Color(.046f,.0007f,.002f,remaining);
                var red=new Color(.162f,.0015f,.003f,remaining);
                Quad(start-shear,crease+width,start+shear*.24f,start-width*.71f,dark);
                Quad(start-width*.42f,crease+width*.66f,start+shear-width*.38f,crease+shear*.48f,dark);
                Quad(start-shear*.89f,crease+width*.32f,start+shear*.77f-width*.25f,start-width*.36f,red);
                float low=Clamp(-along.y*1.6f+w.offset*.65f,-.69f,.69f);
                var lip=start+shear*low+normal*(size*.38f);
                var bend=lip-Y*(size*.86f)+along*(size*w.offset);
                var tip=bend-Y*(size*(.24f+growth*growth*1.88f));
                float r=size*(.24f+.67f*growth);
                Line(lip,bend,size*.51f,red,.63f);
                Line(bend,tip,size*.32f,red,.44f);
                // Lobed bead with a small wet glint, no emissive halo.
                var x=right*r;
                var y=up*r*(.9f+.29f*growth);
                Quad(tip-x,tip+y*1.55f,tip+x,tip,red);
                Quad(tip-x,tip+x,tip+x*.84f-y*.62f,tip-x*.84f-y*.62f,red);
                Quad(tip-x*.84f-y*.62f,tip+x*.84f-y*.62f,tip+x*.34f-y,tip-x*.34f-y,dark);
                Glow(tip+(up-right)*r*.24f,r*.49f,new Color(.53f,.054f,.027f,remaining*.85f));
                if (growth<1 || remaining<.5f) continue;
                // Detach into world space, inheriting a little limb momentum.
                var v=velocity*.29f+normal*.18f-Y*.38f;
                float floor=w.owner.transform.position.y;
                float height=tip.y-floor;
                if (height>.045f)
                {
                    float flight=(v.y+Sqrt(v.y*v.y+19.62f*height))/9.81f;
                    blood[nextDrop]=new Drop { start=tip,velocity=v,born=now,
                        life=flight,radius=size*1.23f,tail=.037f,shade=.185f };
                    nextDrop=(nextDrop+1)%blood.Length;
                    Spatter(tip,v,flight,floor,now+flight,size*(2+Sample()*1.5f),w.kind);
                }
                w.last=now;
                w.offset=Clamp(w.offset+(Sample()-.5f)*.27f,-.6f,.6f);
                w.interval=Lerp(.72f,.26f,w.severity)*(.68f+Sample()*.68f)
                    *(1+Min(1,(now-w.opened)*.11f));
            }
        }
    }
}
