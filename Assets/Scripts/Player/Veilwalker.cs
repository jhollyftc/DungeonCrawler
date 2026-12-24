using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // Visual rig only. No input, combat colliders, lights or player tag.
    public sealed partial class Veilwalker : MonoBehaviour
    {
        readonly List<Mesh> meshes=new();
        Material veil,smoke;
        Transform chest,mask,blade,guard;
        readonly Transform[] arms=new Transform[4];

        Transform Pivot(string label,Transform parent,Vector3 pos=default)
        {
            var t=new GameObject(label).transform;
            t.SetParent(parent,false);t.localPosition=pos;
            return t;
        }

        struct Row
        {
            public Vector3 p;
            public Color c;
            public Row(Vector3 pos,float value,float mist=0,float glow=0,float alpha=1){
                p=pos;c=new Color(value,mist,glow,alpha);
            }
        }
        Mesh Surface(Transform t,Material mat)
        {
            var m=new Mesh{name=t.name};meshes.Add(m);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return m;
        }

        void Loft(Transform t,int rings,System.Func<int,float,Row> shape,int sides=48)
        {
            var v=new Vector3[rings*sides];var c=new Color[v.Length];
            var tris=new int[(rings-1)*sides*6];
            int j=0;
            for(int r=0;r<rings;r++)for(int a=0;a<sides;a++){
                int k=r*sides+a;
                var row=shape(r,a*2*PI/sides);
                v[k]=row.p;c[k]=row.c;
                if(r==0)continue;
                int b=r*sides+(a+1)%sides;
                tris[j++]=k-sides;tris[j++]=b-sides;tris[j++]=k;
                tris[j++]=k;tris[j++]=b-sides;tris[j++]=b;
            }
            var m=Surface(t,veil);
            m.vertices=v;m.colors=c;m.triangles=tris;m.RecalculateNormals();
            m.bounds=new Bounds(m.bounds.center,m.bounds.size+Vector3.one*.28f);
        }

        void Tailor()
        {
            chest=Pivot("Mantle",transform,new Vector3(0,1.34f,0));
            mask=Pivot("Cowl",chest,new Vector3(0,.278f,.093f));
            // Recessed face, rolled rim and a swept crown.
            float[] depth={-.24f,-.189f,-.075f,.054f,.142f,.186f,.178f,.145f,.141f};
            float[] width={.006f,.118f,.18f,.174f,.161f,.15f,.136f,.116f,.002f};
            float[] values={.24f,.57f,.79f,1,.84f,1.24f,.55f,.035f,.01f};
            Loft(mask,width.Length,(r,a)=>{
                float x=Sin(a),y=Cos(a),fold=.007f*Cos(8*a+.27f*r);
                float edge=Max(0,1-Abs(x)*3)*Max(0,y);
                var p=new Vector3(x*(width[r]+fold)*(1-.24f*y),
                    (.223f*y-.04f*Abs(x)-.022f*edge)*(width[r]/.17f),
                    depth[r]+(r>2?.046f*y-.026f*Abs(x)+.056f*edge:-.034f*y));
                return new Row(p,values[r]*(1+.25f*Sin(9*a)),0,r==5?.048f:0);
            });
            for(int s=-1;s<=1;s+=2){
                var eye=Pivot("Soul light",mask,new Vector3(.064f*s,.003f,.174f));
                eye.localRotation=Quaternion.Euler(0,11*s,9*s);
                Loft(eye,7,(r,a)=>{
                    float t=r/6f;
                    return new Row(new Vector3((t-.5f)*.063f,.012f*Sin(PI*t)*Sin(a),.013f*Sin(PI*t)*Cos(a)),0,0,5.6f);
                },12);
            }
            float[] levels={-1.3f,-1.14f,-.87f,-.59f,-.43f,-.18f,0,.106f,.179f};
            float[] spans={.18f,.22f,.254f,.204f,.182f,.236f,.308f,.161f,.08f};
            Loft(Pivot("Shroud",chest),levels.Length,(r,a)=>{
                float flow=Pow(1-r/8f,2);
                float rad=spans[r]+(.013f+.038f*flow)*Sin(10*a+r*.24f);
                return new Row(new Vector3(rad*Sin(a),levels[r]+flow*.15f*Sin(7*a),
                    rad*.67f*Cos(a)-.19f*flow),.47f+.25f*Cos(10*a),flow*1.2f,0,Clamp01(r*.36f));
            },64);
            // A single surface folded back on itself at each overlapping band.
            float[] shawl={.437f,.44f,.421f,.37f,.376f,.391f,.38f,.309f,.323f,.33f,.279f,.204f,.115f};
            float[] fronts={.22f,.229f,.23f,.196f,.217f,.237f,.238f,.202f,.22f,.222f,.195f,.154f,.071f};
            float[] drop={-.13f,-.114f,-.09f,-.05f,-.062f,-.048f,-.021f,.026f,.015f,.037f,.068f,.091f,.111f};
            Loft(Pivot("Fold",chest),shawl.Length,(r,a)=>{
                float x=Sin(a),z=Cos(a),ridge=Sin(a*9+r*.16f);
                float top=r/12f;
                float y=drop[r]+(.016f*Sin(3*a)+.034f*x*Cos(r*.63f)-.146f*Pow(Abs(z),4))*(1-top);
                float span=shawl[r]+.012f*ridge;
                bool seam=r==1||r==5||r==9;
                return new Row(new Vector3(span*x,y,fronts[r]*z+.006f*ridge),
                    (r==3||r==7?.16f:.81f)+.19f*ridge,0,seam?.069f:0);
            },72);
            // A torn train. Vary the length, width and twist of each streamer.
            for(int i=0;i<15;i++){
                float a=(i-7)*.238f;
                Loft(Pivot("Hem",chest),11,(r,b)=>{
                    float t=r/10f,drop=1-t;
                    float w=(.061f+.039f*t)*(.04f+.96f*Sin(t*PI*.65f));
                    float x=Sin(a)*(.29f+.074f*drop)+w*Cos(b)+.047f*drop*Sin(8*t+7*a);
                    float z=-Cos(a)*.235f-.236f*drop+.045f*Sin(6*a+t*7)+.047f*t*Sin(b);
                    return new Row(new Vector3(x,-.048f-drop*(1.13f+.128f*Sin(17*a)),z),
                        .58f+.27f*Sin(a*13),drop,0,Clamp01(t*2.3f));
                },9);
            }
            for(int i=0;i<4;i++){
                bool wrist=i%2==1;
                var arm=arms[i]=Pivot("Veil sleeve",transform);
                Loft(arm,10,(r,a)=>{
                    float t=r/9f;
                    float rad=(wrist?.086f:.103f)*(.73f-.18f*t+.37f*Sin(t*PI)+.11f*Sin(5*a+3*t))*(r==0||r==9?.26f:1);
                    return new Row(new Vector3(rad*Cos(a),1.32f*t-.16f,rad*Sin(a)),.29f+.18f*Sin(5*a+3*t),wrist?.46f*t:.12f,0,wrist?1-t*.82f:1);
                },16);
            }
            // Matching luminous lozenge on both sides of the clasp.
            foreach(int side in new[]{1,-1}){
                var sigil=Pivot("Oath",chest,new Vector3(0,-.131f,.254f*side));
                Loft(sigil,4,(r,a)=>{
                    float w=r==0?.052f:r==1?.042f:r==2?.027f:.001f;
                    return new Row(new Vector3(w*Sin(a),w*1.44f*Cos(a),.008f*r*side),.4f,0,r==1?.63f:r==3?1.6f:.04f);
                },4);
            }
        }

        void Sleeve(int i,Vector3 a,Vector3 b)
        {
            var arm=arms[i];
            arm.localPosition=a;
            arm.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
            arm.localScale=new Vector3(1,(b-a).magnitude,1);
        }

        const int Flecks=170;
        Mesh mist;
        readonly Vector3[] points=new Vector3[Flecks*4];
        readonly Color[] tones=new Color[Flecks*4];
        void Haze()
        {
            smoke=new Material(Resources.Load<Shader>("SpectralTrace"));
            mist=Surface(Pivot("Afterimage",transform),smoke);
            mist.MarkDynamic();
            var uv=new Vector2[points.Length];
            var indices=new int[Flecks*6];
            for(int i=0;i<Flecks;i++){
                int k=i*4,b=i*6;
                uv[k]=new(-1,-1);uv[k+1]=new(1,-1);uv[k+2]=new(-1,1);uv[k+3]=new(1,1);
                indices[b]=k;indices[b+1]=k+1;indices[b+2]=k+2;
                indices[b+3]=k+2;indices[b+4]=k+1;indices[b+5]=k+3;
            }
            mist.vertices=points;mist.uv=uv;mist.triangles=indices;
            mist.bounds=new Bounds(new Vector3(0,1,-.35f),Vector3.one*4);
        }

        void Drift(float time,float speed,Transform camera)
        {
            var x=transform.InverseTransformDirection(camera.right);
            var y=transform.InverseTransformDirection(camera.up);
            for(int i=0;i<Flecks;i++){
                float a=i*2.39996f;
                float t=Repeat(i*.618033f+time*(.41f+.13f*Cos(a)),1);
                float amount=Sin(PI*t);
                bool spark=i%8==0;
                float radius=spark?.014f:.185f+.125f*t;
                var p=new Vector3((.27f+.24f*t)*Cos(a)+.065f*Sin(6*t+a),
                    .045f+t*(i%3==0?1.77f:.55f),.207f*Sin(a)-.21f-speed*t*.87f);
                float opacity=amount*(spark?.78f:.33f);
                var c=spark?new Color(.22f,.74f,1.4f,1)*opacity:
                    new Color(.003f,.009f,.017f,1)*opacity;
                int k=i*4;
                var dx=x*radius;var dy=y*(radius*(spark?1.72f:1.39f));
                points[k]=p-dx-dy;points[k+1]=p+dx-dy;points[k+2]=p-dx+dy;points[k+3]=p+dx+dy;
                tones[k]=tones[k+1]=tones[k+2]=tones[k+3]=c;
            }
            mist.vertices=points;mist.colors=tones;
        }

        Transform Gear(MeshFilter source,float length)
        {
            var t=Pivot(source.name,transform);
            t.localScale=Vector3.one*(length/source.sharedMesh.bounds.size.z);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=source.GetComponent<Renderer>().sharedMaterials;
            return t;
        }
        public void Build(MeshFilter sword,MeshFilter shield)
        {
            veil=new Material(Resources.Load<Shader>("Veilwalker"));
            Tailor();Haze();
            blade=Gear(sword,1.04f);guard=Gear(shield,.88f);
        }

        internal void SetWeapon(MeshFilter model)
        {
            if(!model || !model.sharedMesh)return;
            var size=model.sharedMesh.bounds.size;
            blade.GetComponent<MeshFilter>().sharedMesh=model.sharedMesh;
            blade.GetComponent<MeshRenderer>().sharedMaterials=model.GetComponent<Renderer>().sharedMaterials;
            blade.localScale=Vector3.one*(1.04f/Max(.01f,Max(size.x,Max(size.y,size.z))));
        }
        public void Pose(Transform viewer,float time,float speed,float block,float wind,float cut)
        {
            float breath=Sin(time*2.84f);
            float sway=.014f*breath+speed*.026f*Sin(7*time);
            chest.localPosition=new Vector3(0,1.34f+sway,0);
            chest.localRotation=Quaternion.Euler(5*speed+6*block,-12*block+27*wind-38*cut,3*wind-4*cut);
            var aim=chest.InverseTransformDirection(viewer.position-mask.position);
            mask.localRotation=Quaternion.Euler(Clamp(-Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Rad2Deg,-20,21),
                Clamp(Atan2(aim.x,aim.z)*Rad2Deg,-37,37)*Clamp01(1+aim.normalized.z),-3+1.8f*breath);
            var hand=new Vector3(.412f+.135f*wind-.59f*cut,.913f+sway+.61f*wind+.077f*cut,.264f+.48f*cut+.09f*speed);
            var grip=new Vector3(-.373f+.24f*block-.14f*cut,1.018f+sway+.107f*block,.276f+.246f*block-.175f*wind-.23f*cut);
            blade.localPosition=hand;
            blade.localRotation=Quaternion.Euler(26-124*wind+22*cut+breath*3,17-53*wind-92*cut,0)*Quaternion.LookRotation(Vector3.back,Vector3.right);
            guard.localPosition=grip;
            guard.localRotation=Quaternion.Euler(7-10*block,-29+29*block,5+breath*2)*Quaternion.LookRotation(Vector3.up,Vector3.left);
            if(bow)PoseKit(ref hand,ref grip,sway,cut);
            for(int i=0;i<2;i++){
                int side=i==0?1:-1;
                var a=transform.InverseTransformPoint(chest.TransformPoint(.242f*side,-.028f,0));
                var b=i==0?hand:grip;
                var elbow=Vector3.Lerp(a,b,.55f)+new Vector3(.107f*side,-.102f,-.14f);
                Sleeve(i*2,a,elbow);Sleeve(i*2+1,elbow,b);
            }
            Drift(time,speed,viewer);
        }

        void OnDestroy()
        {
            foreach(var m in meshes)if(m)Destroy(m);
            if(veil)Destroy(veil);
            if(smoke)Destroy(smoke);
        }
    }
}
