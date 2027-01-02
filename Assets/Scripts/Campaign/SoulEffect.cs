using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    // One animated batch of wisps. Each head and its trailing beads sample
    // the same curved path at staggered ages. No per-frame particle objects.
    internal sealed class SoulEffect : MonoBehaviour
    {
        const int Count=46, Tail=8, N=Count*Tail;
        readonly Vector3[] points=new Vector3[N*4];
        readonly Color[] colors=new Color[N*4];
        readonly Material[] mats=new Material[3];
        Mesh mist;
        Transform veil;
        internal Material Window=>mats[0];
        bool portal;
        float time;
        internal Light Glow;
        internal float Pull;
        internal Vector3 Target;

        internal static SoulEffect Make(Transform parent,bool passage)
        {
            var effect=new GameObject(passage?"Sanctuary passage":"Souls of the forgotten").AddComponent<SoulEffect>();
            effect.transform.SetParent(parent,false);
            effect.portal=passage;
            effect.Build();
            return effect;
        }

        Material Surface(int mode)
        {
            var mat=mats[mode]=new Material(Resources.Load<Shader>("VeilPassage"));
            mat.SetFloat("_Mode",mode);
            return mat;
        }

        Transform Disc(int mode,Vector3 pos)
        {
            var go=GameObject.CreatePrimitive(portal?PrimitiveType.Sphere:PrimitiveType.Quad);
            go.GetComponent<Collider>().enabled=false;
            go.transform.SetParent(transform,false);
            go.transform.localPosition=pos;
            var render=go.GetComponent<MeshRenderer>();
            render.shadowCastingMode=ShadowCastingMode.Off;
            render.sharedMaterial=Surface(mode);
            return go.transform;
        }
        void Build()
        {
            if(portal)veil=Disc(0,new Vector3(0,1.2f,0));
            Glow=new GameObject("Veillight").AddComponent<Light>();
            Glow.transform.SetParent(transform,false);
            Glow.transform.localPosition=portal?Vector3.up*1.08f:new Vector3(0,.39f,.27f);
            Glow.color=new Color(.13f,.98f,.81f);
            Glow.range=portal?4.75f:3.8f;
            var uv=new Vector2[N*4];
            var ix=new int[N*6];
            for(int i=0;i<N;i++)
            {
                int n=i*4,j=i*6;
                uv[n+1]=Vector2.right;uv[n+2]=Vector2.one;uv[n+3]=Vector2.up;
                ix[j]=ix[j+3]=n;ix[j+1]=n+1;ix[j+2]=ix[j+4]=n+2;ix[j+5]=n+3;
            }
            mist=new Mesh{name="Soul trails"};
            mist.MarkDynamic();
            mist.vertices=points;mist.uv=uv;mist.triangles=ix;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mist;
            var mr=gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial=Surface(2);
            mr.shadowCastingMode=ShadowCastingMode.Off;
            Restart();
        }

        internal void Hold(bool hidden)
        {
            enabled=!hidden;
            Glow.enabled=!hidden;
            foreach(var r in GetComponentsInChildren<MeshRenderer>())r.enabled=!hidden;
            GetComponent<RecallWindow>().standby=hidden;
        }
        internal void Restart()
        {
            time=0;
            if(veil)veil.localScale=Vector3.zero;
        }
        void LateUpdate()
        {
            var eye=Camera.main;
            if(!eye || Time.timeScale<=0)return;
            time+=Time.deltaTime;
            float grow=Mathf.SmoothStep(0,1,time*2.35f);
            if(portal)
            {
                veil.localScale=Vector3.one*(2.34f*grow);
                Window.SetVector("_Orb",new Vector4(veil.position.x,veil.position.y,veil.position.z,1.17f*grow));
                Glow.intensity=grow*(1.65f+.22f*Mathf.Sin(4.3f*time));
            }
            var up=transform.InverseTransformDirection(eye.transform.up);
            var right=transform.InverseTransformDirection(eye.transform.right);
            var target=transform.InverseTransformPoint(Target);
            for(int i=0;i<Count;i++)
            {
                float seed=i*.618034f%1;
                float t=time*(.22f+.34f*seed)+i*.3211f;
                float spin=i*7.43f+time*(portal?.13f:.75f);
                float size=(i%5==0?.103f:.042f)*(.54f+seed);
                var dye=i%7==0?new Color(1.58f,.87f,.31f):new Color(.29f,1.48f,1.25f);
                for(int j=0;j<Tail;j++)
                {
                    float u=Mathf.Repeat(t-j*.0075f,1),a=spin+u*(portal?2.86f:5.4f);
                    float r=portal?(1.21f+.46f*seed*(1-u)-.36f*u*u):.17f+seed*.29f;
                    var p=new Vector3(Mathf.Cos(a)*r,portal?1.20f+Mathf.Sin(a)*r:-.24f+u*(1.25f+seed*.83f),
                        portal?.29f*Mathf.Sin(a*3+i):Mathf.Sin(a)*r);
                    if(portal){
                        p=Quaternion.Euler(0,i*137.5f+time*7,0)*new Vector3(p.x,p.y-1.2f,0)+Vector3.up*1.2f;
                        size*=j==0?.35f:1;
                        dye=new Color(.49f,1.18f,1.72f);
                        p=Vector3.Lerp(Vector3.up*1.2f,p,grow);
                    }
                    else if(Pull>0)
                    {
                        var curve=Vector3.Lerp(new Vector3(p.x,-.19f,p.z),target,u);
                        curve.y+=Mathf.Sin(u*Mathf.PI)*(.44f+seed*.42f);
                        curve.x+=Mathf.Sin(u*Mathf.PI)*p.x;
                        p=Vector3.Lerp(p,curve,Mathf.SmoothStep(0,1,Pull*3));
                    }
                    float k=1-j/(float)Tail;
                    float width=size*(j==0?1:.52f*k);
                    dye.a=k*Mathf.Clamp01(Mathf.Min(u,1-u)*6)*grow;
                    var x=right*width;var y=up*width;
                    int n=(i*Tail+j)*4;
                    points[n]=p-x-y;points[n+1]=p+x-y;points[n+2]=p+x+y;points[n+3]=p-x+y;
                    colors[n]=colors[n+1]=colors[n+2]=colors[n+3]=dye;
                }
            }
            mist.vertices=points;mist.colors=colors;
            mist.bounds=new Bounds(Vector3.up,Vector3.one*8);
        }
        void OnDestroy()
        {
            if(mist)Destroy(mist);
            foreach(var m in mats)if(m)Destroy(m);
        }
    }
}
