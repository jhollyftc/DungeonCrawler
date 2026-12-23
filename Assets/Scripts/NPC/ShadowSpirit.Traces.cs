using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class ShadowSpirit
    {
        // Same soft, light-absorbing traces and head/shoulder proportions as
        // the passing shade. Limbs are curves in world space, with frayed ends.
        const int Count=2+36*2+2*(50+25+32)+8*22;
        readonly Vector3[] points=new Vector3[Count*4];
        readonly Color[] colors=new Color[Count*4];
        Mesh mesh;
        Material ink, pool;
        MeshRenderer shadow, spill;
        System.Action<Vector3,float,float,float> shadeTrace;
        int cursor;
        Vector3 x,y;

        void InitTraces()
        {
            shadeTrace=(p,w,h,a)=>Trace(p,w,h,a);
            // Project onto the actual masonry, keeping the warning anchored
            // at the original contact while the shade pulls away.
            pool=new Material(Resources.Load<Shader>("ShadowGather"));
            MeshRenderer Project(Vector3 normal,Vector3 vertical,Vector3 size)
            {
                var patch=new GameObject("Gathering shadow");
                patch.transform.SetParent(transform,false);
                patch.transform.rotation=Quaternion.LookRotation(normal,vertical);
                patch.transform.localScale=size;
                patch.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var surface=patch.AddComponent<MeshRenderer>();
                surface.sharedMaterial=pool;
                surface.shadowCastingMode=ShadowCastingMode.Off;
                surface.receiveShadows=false;
                return surface;
            }
            if(wall.sqrMagnitude>.01f){
                shadow=Project(wall,up,new Vector3(2.48f,2.52f,.54f));
                // At a grazing angle let the shadow spill onto the adjacent flagstones.
                spill=Project(up,wall,new Vector3(2.4f,2.2f,.4f));
            }
            else shadow=Project(up,heading,new Vector3(2.48f,3.1f,.45f));
            var uv=new Vector2[points.Length];
            var indices=new int[Count*6];
            for(int j=0;j<Count;j++){
                int i=j*4,k=j*6;
                uv[i]=new(-1,-1);uv[i+1]=new(1,-1);uv[i+2]=new(-1,1);uv[i+3]=new(1,1);
                indices[k]=i;indices[k+1]=i+1;indices[k+2]=i+2;
                indices[k+3]=i+2;indices[k+4]=i+1;indices[k+5]=i+3;
            }
            mesh=new Mesh{name="Shade ribbons"};
            mesh.MarkDynamic();
            mesh.vertices=points;mesh.uv=uv;mesh.triangles=indices;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            ink=new Material(Resources.Load<Shader>("SpectralTrace")){renderQueue=2976};
            renderer.sharedMaterial=ink;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.allowOcclusionWhenDynamic=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }

        bool imploding;
        Material lens;
        Transform vortex;
        static readonly Vector3 Heart=Vector3.up*1.02f;
        void BeginImplosion()
        {
            if(imploding || Dispersing)return;
            imploding=true;
            var shader=Resources.Load<Shader>("ShadeRefraction");
            if(!shader || !shader.isSupported)return;
            lens=new Material(shader);
            vortex=new GameObject("Shadow lens").transform;
            vortex.SetParent(transform,false);
            vortex.localPosition=Heart;
            vortex.localScale=Vector3.one*2.45f;
            vortex.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer=vortex.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=lens;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        void OnDestroy(){if(lens)Destroy(lens);if(voice)AudioOcclusion.Unregister(voice);if(mesh)Destroy(mesh);if(ink)Destroy(ink);if(pool)Destroy(pool);}

        void Trace(Vector3 p,float w,float h,float dark,float mist=0)
        {
            var a=x*w;var b=y*h;
            points[cursor]=p-a-b;points[cursor+1]=p+a-b;
            points[cursor+2]=p-a+b;points[cursor+3]=p+a+b;
            var c=new Color(.45f*mist,.64f*mist,mist,dark);
            for(int i=0;i<4;i++)colors[cursor++]=c;
        }

        void LateUpdate()
        {
            if(!eye)return;
            x=eye.right;y=eye.up;
            var side=Vector3.Cross(up,heading);
            float time=Time.time-born,t=Time.time-since;
            float rise=phase==Phase.Gathering?0:phase==Phase.Rising?Ease(0,Emergence,t):1;
            var seam=wall.sqrMagnitude>.01f?wall.normalized:Vector3.zero;
            if(shadow){
                shadow.transform.position=floor+wall+seam*.39f+(seam==Vector3.zero?Vector3.zero:up*1.04f);
                float grow=Ease(0,Warning,time);
                if(spill)spill.transform.position=floor+wall*(1.22f-.68f*grow);
                float fade=Ease(0,.22f,time)*(1-rise);
                pool.SetVector("_Gather",new Vector4(.09f+.91f*grow-.38f*rise,fade,time,0));
                if(rise>=1){
                    Destroy(shadow.gameObject);
                    if(spill)Destroy(spill.gameObject);
                }
            }
            if(phase==Phase.Gathering)return;
            float dust=phase==Phase.Scatter?Clamp01(t/.56f):0;
            float alpha=opacity*(1-Ease(0,.39f,dust));
            float draw=phase==Phase.Draw?Ease(0,Windup,t):phase==Phase.Sweep?1-Ease(0,Contact,t):0;
            float swing=phase==Phase.Sweep?Ease(0,Contact,t)*(1-Ease(Contact,.34f,t)):0;
            float follow=phase==Phase.Sweep?Ease(.13f,.34f,t):phase==Phase.Recover?1-Ease(0,.43f,t):0;
            float arms=Clamp01(draw+swing+follow)*alpha;
            float lean=seam==Vector3.zero?hand:-Sign(Vector3.Dot(seam,side));
            var drift=(heading*.68f+side*lean*(.72f+.18f*Sin(time*2))).normalized;
            var trailing=-drift*.55f;
            var origin=seam*(1-rise)*.31f;
            float height=seam==Vector3.zero?rise:.65f+.35f*rise;
            var chest=origin+up*(height*(1.18f+.048f*Sin(time*4.6f))-.09f*swing)
                      +heading*(.13f*swing-.14f*recoil)+side*(hand*.1f*(draw-swing));
            cursor=0;
            DungeonHaunt.Silhouette(chest,drift,up*height,hand,time,alpha,shadeTrace);

            if(arms>0)for(int s=-1;s<=1;s+=2){
                bool leading=s==hand;
                float lift=leading?draw:0,lash=leading?swing:0;
                var shoulder=chest+side*(s*.205f);
                var elbow=shoulder+side*(s*(.24f+.22f*lift-.18f*lash))
                    +up*(-.34f+.55f*lift+.42f*lash)+heading*(.11f-.31f*lift+lash*.61f);
                var end=shoulder+side*(s*(.17f+.37f*lift-.48f*lash))
                    +up*(-.74f+1.22f*lift+.77f*lash+.065f*Sin(time*7+s))
                    +heading*(.31f-.65f*lift+lash*(reach-.31f));
                if(leading){
                    end-=(side*s*.75f+up*.08f)*follow;
                    elbow-=side*s*.36f*follow;
                }
                for(int j=0;j<50;j++){
                    float u=j/49f;
                    var p=Vector3.Lerp(Vector3.Lerp(shoulder,elbow,u),Vector3.Lerp(elbow,end,u),u);
                    float curl=Sin(u*9+time*7+s);
                    p+=side*(u*.047f*curl)+up*(u*.03f*Cos(u*11+time*9));
                    float r=.18f*(1-.64f*Pow(u,4))+.035f*lift;
                    Trace(p,r,r*1.14f,.34f*arms);
                    if(j%2==0)Trace(p+side*s*(.095f+u*.059f*curl)-heading*(u*lash*.33f),
                        .12f,.13f,.13f*arms,.003f*arms*(lift+lash));
                }
                // Thin curls peel off the forearms and hang in the wake of the swing.
                for(int j=0;j<32;j++){
                    float u=j/31f;
                    float a=u*6+time*5+s;
                    var p=Vector3.Lerp(elbow,end,u)+side*s*(.086f+.065f*Sin(a))
                        -up*(u*.17f+.035f*Cos(2*a))-heading*(u*.11f+lash*.36f);
                    Trace(p,.049f+.032f*u,.076f,.23f*arms,.002f*arms);
                }
            }
            // Death draws the existing silhouette and a frayed spiral into one point.
            // A shade that merely withdraws still blows away along its exit direction.
            if(imploding){
                float phase01=Clamp01(t/.72f);
                if(vortex){
                    vortex.rotation=eye.rotation;
                    lens.SetFloat("_Phase",phase01);
                }
                float pull=Ease(.04f,.68f,phase01);
                for(int i=0;i<cursor;i++){
                    points[i]=Vector3.Lerp(points[i],Heart,pull);
                    colors[i]=new Color(0,0,0,.19f*opacity*(1-pull));
                }
                for(int i=0;i<8;i++)for(int j=0;j<22;j++){
                    float u=j/21f;
                    float z=Ease(.12f*u,.69f+.24f*u,phase01);
                    float a=i*2.4f+z*4.4f-u*.9f;
                    float r=(1-z)*(.68f+.38f*u+.13f*Sin(17*i));
                    var p=Heart+r*(x*Cos(a)+y*Sin(a)+heading*(.34f*Sin(i*7+u)));
                    float w=(.16f-.115f*u)*(.38f+.62f*(1-z));
                    float k=Ease(0,.19f,phase01)*(1-Ease(.66f,1,z));
                    Trace(p,w,w*1.15f,k*.65f,k*.014f);
                }
            }
            else if(dust>0)for(int i=0;i<8;i++){
                float a=i*2.4f+time*1.1f;
                var d=side*Sin(a)+heading*Cos(a);
                float lift=Repeat(i*.38197f+time*.56f,1);
                for(int j=0;j<22;j++){
                    float u=j/21f;
                    float curl=u*6+time*4+i*2;
                    var p=up*(.04f+lift*1.12f+u*.54f)*rise
                        +d*(.31f+.095f*Sin(curl)+u*.085f)+trailing*(1-lift)
                        +scatterDirection*dust*.73f+(d+up*(.39f+Sin(i)))*dust*(.56f+u*.43f);
                    float r=.028f+.075f*(1-u)+.078f*dust;
                    float f=Sin(PI*lift)*Sin(PI*u)*opacity*(1-dust)*Ease(0,.14f,dust);
                    Trace(p,r,r*1.44f,f*(.32f+.43f*dust),f*(.006f+.032f*dust));
                }
            }
            // Collapse unused arm and breakup quads before uploading the mesh.
            System.Array.Clear(points,cursor,points.Length-cursor);
            mesh.vertices=points;mesh.colors=colors;mesh.RecalculateBounds();
        }
    }
}
