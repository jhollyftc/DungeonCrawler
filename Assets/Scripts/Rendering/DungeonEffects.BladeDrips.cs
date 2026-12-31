using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // Draw through the weapon camera for the same projection as the blade.
        // Only the growing bead has a parent. Once free, integrate in world units.
        struct Bead
        {
            public Transform parent;
            public Vector3 local, towardGrip, towardTip, lip;
            public Vector3 point, velocity, tail;
            public float radius, start, grow, slide;
            public int layer;
        }
        readonly Bead[] beads = new Bead[4];
        bool hasDrips;
        float nextBead;
        readonly List<Vector3> bladePoints = new();
        readonly List<Vector2> bladeUV = new();
        Mesh sampledBlade;

        void FindDripPath(Renderer blade, Transform mount, Vector3 down, ref Bead bead)
        {
            if (melee.Chain)
            {
                bead.local=mount.InverseTransformPoint(mount.position + down*.077f);
                return;
            }
            var section=blade.sharedMaterial.GetVector("_BladeSection");
            var model=blade.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            float target=.48f+.32f*Sample();
            if (model!=sampledBlade)
            {
                sampledBlade=model;
                bladePoints.Clear();
                bladeUV.Clear();
                if (model && model.isReadable)
                {
                    model.GetVertices(bladePoints);
                    if (section.w==1.25f) model.GetUVs(1,bladeUV);
                }
            }
            // The original straight sword is a non-readable FBX. Use its authored
            // stain coordinates. On curved or asymmetric blades find an actual
            // surface vertex near the selected section, favouring the underside.
            var outward=(eye-mount.position).normalized;
            var along=mount.forward;
            var across=Vector3.Cross(along,outward).normalized;
            across*=Sign(Vector3.Dot(down,across));
            bead.lip=mount.InverseTransformDirection(across);
            var bias=mount.localToWorldMatrix.transpose.MultiplyVector(across+outward*.26f);
            float length=section.z*mount.TransformVector(Vector3.forward).magnitude;
            // Sample both directions on the same lip once. Rotating the sword
            // changes the downhill direction without jumping to another edge.
            float span=Min(.18f,.12f/length);
            Vector3 Edge(float t)=>new(0,Sign(bias.y)*section.x*(1-.12f*t),-section.y-t*section.z);
            bead.local=Edge(target);
            var grip=Edge(target-span);
            var tip=Edge(target+span);
            float best=float.NegativeInfinity, bestGrip=best, bestTip=best;
            for(int i=0;i<bladePoints.Count;i++)
            {
                var p=bladePoints[i];
                float distance=bladeUV.Count>i ? bladeUV[i].y : -p.z;
                float t=(distance-section.y)/section.z;
                if (t<.29f || t>1.05f) continue;
                float edge=Vector3.Dot(bias,p);
                float score=edge-Abs(target-t)*length;
                if(score>best){best=score;bead.local=p;}
                score=edge-Abs(target-span-t)*length;
                if(score>bestGrip){bestGrip=score;grip=p;}
                score=edge-Abs(target+span-t)*length;
                if(score>bestTip){bestTip=score;tip=p;}
            }
            bead.towardGrip=grip-bead.local;
            bead.towardTip=tip-bead.local;
        }

        void DrawBladeDrips(Renderer blade,float wet,float now)
        {
            Vector3 gravity=Physics.gravity;
            var down=gravity.normalized;
            var mount=blade ? (melee.Chain ? melee.Chain.Head : blade.transform) : null;
            hasDrips=false;
            for(int i=0;i<beads.Length;i++)
            {
                ref var b=ref beads[i];
                if(b.radius<=0)
                {
                    if(!mount || now<nextBead || Time.deltaTime<=0)continue;
                    b=new Bead{parent=mount, start=now, grow=.70f+.28f*Sample(),
                        radius=.0043f+.0031f*wet+.0018f*Sample(),
                        layer=blade.gameObject.layer};
                    FindDripPath(blade,mount,down,ref b);
                    b.point=mount.TransformPoint(b.local);
                    nextBead=now+b.grow+(.09f+.39f*Sample())*Lerp(4,.62f,wet);
                }
                float t=now-b.start;
                float r=b.radius;
                Vector3 neck;
                if(b.grow>0)
                {
                    if(!b.parent || b.parent!=mount){b=default;continue;}
                    float u=Clamp01(t/b.grow);
                    r*=Sqrt(u);
                    // A small bead sticks. As it fills it flows more readily
                    // along the edge, driven only by gravity parallel to it.
                    var tangent=mount.TransformVector(b.towardTip-b.towardGrip).normalized;
                    float previous=Clamp01((t-Time.deltaTime)/b.grow);
                    float Flow(float age)=>age*(.28f+.72f*age);
                    b.slide+=Vector3.Dot(down,tangent)*(Flow(u)-Flow(previous));
                    var run=mount.TransformVector(b.slide<0 ? b.towardGrip : b.towardTip)*Abs(b.slide);
                    neck=mount.TransformPoint(b.local)+run;
                    var lip=mount.TransformDirection(b.lip);
                    var front=(eye-neck).normalized;
                    var point=neck+down*(r*(.55f+2.6f*Pow(u,6)))+(lip*.92f+front*.70f)*r;
                    // The narrow wet streak feeds into the bead and draws up
                    // just before the neck separates from the steel.
                    float film=1-SmoothStep(0,1,InverseLerp(.78f,1,u));
                    if(run.sqrMagnitude>r*r && film>0 && (eye-point).sqrMagnitude>=.025f)
                    {
                        var edge=neck+(lip*.75f+front*.78f)*r;
                        Line(edge,edge-run*(.64f*film),r*.43f,new Color(.13f,.002f,.003f,.92f*film),.14f);
                    }
                    if(Time.deltaTime>0)
                        b.velocity=Vector3.ClampMagnitude((point-b.point)/Time.deltaTime,2.4f);
                    b.point=point;
                    if(u>=1)
                    {
                        b.tail=point-neck;
                        b.parent=null;
                        b.grow=0;
                        b.start=now;
                    }
                }
                else
                {
                    if(t>1f){b=default;continue;}
                    float dt=Time.deltaTime;
                    var end=b.point+(b.velocity+.5f*gravity*dt)*dt;
                    if(Physics.Linecast(b.point,end,out var hit,1,QueryTriggerInteraction.Ignore))
                    {
                        if(hit.normal.y>.85f)
                            Spatter(b.point,b.velocity,dt,hit.point.y,now,r*6,BloodKind.Red);
                        b=default;
                        continue;
                    }
                    b.point=end;
                    b.velocity+=gravity*dt;
                    // Let the pinched neck retract as the drop pulls free.
                    neck=end-Vector3.Lerp(b.tail,b.velocity*.007f,SmoothStep(0,1,t/.075f));
                }
                hasDrips=true;
                if((eye-b.point).sqrMagnitude<.025f)continue;
                ribbon.gameObject.layer=b.layer;
                DrawBead(neck,b.point,r);
            }
        }

        void DrawBead(Vector3 neck, Vector3 p, float r)
        {
            var axis=Vector3.ProjectOnPlane(p-neck,eye-p).normalized;
            if(axis.sqrMagnitude<.01f)axis=-up;
            var side=Vector3.Cross(axis,(eye-p).normalized)*r;
            var cap=axis*r;
            if(Vector3.Dot(p-neck,axis)<r)neck=p-cap;
            var red=new Color(.16f,.002f,.003f,.99f);
            var dark=new Color(.047f,.001f,.002f,.97f);
            var edge=p-cap*.47f;
            Quad(neck-side*.36f,neck+side*.36f,edge+side*.87f,edge-side*.87f,red);
            Quad(edge-side*.87f,edge+side*.87f,p+side,p-side,red);
            var rim=p+cap*.68f;
            Quad(p-side,p+side,rim+side*.72f,rim-side*.72f,red);
            Quad(rim-side*.72f,rim+side*.72f,p+cap+side*.22f,p+cap-side*.22f,dark);
            Line(p-side*.84f,rim-side*.65f,r*.14f,dark);
            Glow(p+side*.31f-cap*.15f,r*.48f,new Color(.76f,.15f,.09f,.86f));
        }
    }
}
