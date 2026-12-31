using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        const int StageLayer=30;
        Transform kit;
        Vector3 startAt=new(0,1.57f,-2.22f),startFocus=new(0,1.3f,1);
        Material brass,iron,wood,ember,wax,leather,black,ivory,wine,gold,cold,red;
        Shader relic;
        Material typeface;
        float wick=1;
        static readonly Vector3 Door=new(0,1.35f,4.18f);
        static readonly Color Honey=new(1,.57f,.25f), Ice=new(.31f,.67f,.88f);
        Transform New(string name,Transform parent=null)
        {
            var obj=new GameObject(name){layer=StageLayer};
            obj.transform.SetParent(parent?parent:stage,false);
            return obj.transform;
        }
        static void SetLayer(Transform t)
        {
            t.gameObject.layer=StageLayer;
            foreach(Transform c in t)SetLayer(c);
        }
        Transform At(string key,float x,float y,float z,float turn=0,float size=1)
        {
            var obj=Instantiate(kit.Find(key),stage,false);
            obj.localPosition=new Vector3(x,y,z);
            obj.localRotation=Quaternion.Euler(0,turn,0);
            obj.localScale*=size;
            SetLayer(obj);
            return obj;
        }
        Transform Relic(string key,Vector3 pos,float size,float turn=0,Material surface=null)
        {
            var root=New(key);
            var obj=Instantiate(Resources.Load<GameObject>(key),root,false).transform;
            var renderers=obj.GetComponentsInChildren<MeshRenderer>();
            var bounds=renderers[0].bounds;
            if(!surface)surface=Own(Restoration.ToolMaterial());
            foreach(var r in renderers){bounds.Encapsulate(r.bounds);r.sharedMaterial=surface;}
            obj.localPosition-=bounds.center-stage.position;
            root.localPosition=pos;
            root.localScale=Vector3.one*(size/Max(bounds.size.x,bounds.size.y,bounds.size.z));
            root.localRotation=Quaternion.Euler(0,turn,0);
            SetLayer(root);
            return root;
        }
        Material Pigment(string html,float metal=0,float glow=0)
        {
            ColorUtility.TryParseHtmlString("#"+html,out var color);
            var m=Own(new Material(relic));
            m.color=color;
            m.SetFloat("_Metal",metal);m.SetFloat("_Glow",glow);
            return m;
        }
        Transform Shape(PrimitiveType kind,Material mat,Vector3 pos,Vector3 scale,Transform parent=null)
        {
            var go=GameObject.CreatePrimitive(kind);
            var hit=go.GetComponent<Collider>();hit.enabled=false;Destroy(hit);
            go.layer=StageLayer;
            go.transform.SetParent(parent?parent:stage,false);
            go.transform.localPosition=pos;go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=mat;
            return go.transform;
        }
        Transform Box(Material mat,Vector3 p,Vector3 dimensions,Transform parent=null)=>
            Shape(PrimitiveType.Cube,mat,p,dimensions,parent);
        Transform Orb(Material mat,Vector3 p,Vector3 size,Transform parent=null)=>
            Shape(PrimitiveType.Sphere,mat,p,size,parent);
        Transform Rod(Material mat,Vector3 a,Vector3 b,float radius,Transform parent=null)
        {
            var d=b-a;
            var cylinder=Shape(PrimitiveType.Cylinder,mat,(a+b)*.5f,new Vector3(radius*2,d.magnitude*.5f,radius*2),parent);
            cylinder.localRotation=Quaternion.FromToRotation(Vector3.up,d.normalized);
            return cylinder;
        }
        Transform Disc(Material mat,Vector3 center,float radius,float thick,Transform parent=null)=>
            Rod(mat,center-Vector3.up*thick*.5f,center+Vector3.up*thick*.5f,radius,parent);
        Transform Type(string content,Vector3 pos,float width,Color color,Transform parent=null,bool flat=true,FontStyle style=FontStyle.Normal)
        {
            var obj=New("Inscription",parent);
            var text=obj.gameObject.AddComponent<TextMesh>();
            text.font=letters;text.fontSize=90;text.characterSize=.1f;text.fontStyle=style;
            text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
            text.color=color;text.text=content;
            var r=obj.GetComponent<MeshRenderer>();
            if(!typeface)
            {
                typeface=Own(new Material(Resources.Load<Shader>("Memories/Letterpress")));
                atmosphere+=_=>typeface.mainTexture=letters.material.mainTexture;
            }
            r.sharedMaterial=typeface;
            obj.localScale=Vector3.one*(width/Max(.001f,r.localBounds.size.x));
            obj.localPosition=pos;
            obj.localRotation=Quaternion.Euler(flat?90:0,0,0);
            return obj;
        }
        Light Lamp(Vector3 p,Color color,float strength,float reach)
        {
            var lamp=New("Pool of light").gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.cullingMask=1<<StageLayer;
            lamp.transform.localPosition=p;lamp.color=color;
            lamp.range=reach;lamp.intensity=strength;
            return lamp;
        }
        Transform Taper(Vector3 at,float size=1,bool main=false)
        {
            var root=New("Beeswax");root.localPosition=at;root.localScale=Vector3.one*size;
            Disc(brass,new(0,.012f,0),.103f,.022f,root);
            Disc(iron,new(0,.029f,0),.077f,.018f,root);
            Disc(brass,new(0,.06f,0),.036f,.058f,root);
            Disc(brass,new(0,.09f,0),.074f,.015f,root);
            Disc(wax,new(0,.215f,0),.042f,.237f,root);
            for(int i=0;i<6;i++)
            {
                float x=Sin(i*2.33f),z=Cos(i*2.33f);
                Orb(wax,new(x*.04f,.303f,z*.04f),new(.013f,.085f+.036f*x,.013f),root);
            }
            Rod(black,new(0,.33f,0),new(.004f,.36f,0),.0038f,root);
            var flame=New("Flame",root);
            flame.localPosition=new(0,.35f,0);
            Orb(ember,new(0,.04f,0),new(.046f,.105f,.046f),flame);
            Orb(gold,new(.004f,.073f,0),new(.025f,.088f,.023f),flame);
            float seed=at.x*3+at.z;
            var l=main?Lamp(at+Vector3.up*(size*.48f),Honey,1.8f,3.85f):null;
            atmosphere+=_=>{
                float f=.94f+.045f*Sin(13*clock+seed)+.055f*Cos(27*clock+seed);
                float power=(main?wick:1)*SmoothStep(0,1,InverseLerp(.56f,.85f,phase));
                flame.localScale=new Vector3(1,f,1)*power;
                flame.localRotation=Quaternion.Euler(0,0,Sin(12*clock+seed)*7);
                if(l)l.intensity=power*1.72f*f;
            };
            return root;
        }
        void Dust()
        {
            var particles=New("Dust in the light").gameObject.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;
            main.useUnscaledTime=true;main.startLifetime=12;main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.startSize=chapter==0 ? new ParticleSystem.MinMaxCurve(.0007f,.0021f)
                : new ParticleSystem.MinMaxCurve(.002f,.009f);
            main.startSpeed=0;main.maxParticles=165;
            var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(7,3.3f,7);
            var emit=particles.emission;emit.rateOverTime=13;
            var v=particles.velocityOverLifetime;v.enabled=true;v.y=.049f;v.x=.021f;
            var noise=particles.noise;noise.enabled=true;noise.strength=.12f;noise.frequency=.62f;
            particles.transform.localPosition=Vector3.up*1.24f;
            var dust=particles.GetComponent<ParticleSystemRenderer>();
            dust.sharedMaterial=gold;
            if(chapter==0)dust.maxParticleSize=.0019f;
            particles.Simulate(10);particles.Play();
        }
        void Room(bool high,bool open)
        {
            for(int i=-1;i<=1;i++)
            {
                for(int j=-1;j<=1;j++)
                {
                    At("Slab",3*i,-.035f,3*j);
                    var top=At("Slab",3*i,high?5.99f:2.99f,3*j);
                    top.localRotation=Quaternion.Euler(180,0,0);
                }
                for(int n=0;n<(high?2:1);n++)
                {
                    var y=n*3;
                    At("Stone",i*3,y,-4.59f,0);
                    At("Stone",4.6f,y,i*3,-90);
                    At("Stone",-4.6f,y,i*3,90);
                    if(i!=0 || !open || n!=0)At("Stone",i*3,y,4.59f,180);
                    else
                    {
                        At(chapter==10?"Arch":"Bars",0,-.33f,4.43f);
                        At("Slab",0,-.035f,6);
                        if(chapter!=10)At("Stone",0,0,6.2f,180);
                    }
                }
            }
            foreach(float side in new[]{-1,1})
            {
                for(int j=0;j<(high?2:1);j++)
                {
                    At("Pier",side*4,j*2.975f,3.97f,side*90);
                    At("Pier",side*4,j*2.975f,-3.97f,side*90);
                    At("Pier",side*4.08f,j*2.975f,0,side*90);
                }
                At("Shelf",side*2,0,-4.12f,0);
                At("Votive",side*2.61f,0,3.61f);
                Lamp(new(side*2.58f,1.03f,3.58f),Honey,2.85f,5.1f);
                Lamp(new(side*3.22f,1.96f,-2.67f),Honey,2.4f,6);
            }
            Lamp(new(0,2.49f,-.73f),new Color(1,.76f,.46f),1.48f,5);
            Lamp(new(-.23f,2.16f,3.32f),Ice,2.42f,4.8f);
            Dust();
        }
        void StageChapter(GameObject visitor)
        {
            kit=Resources.Load<GameObject>("Memories/Furnishings").transform;
            relic=Resources.Load<Shader>("Memories/Relic");
            brass=Pigment("bd7834",.85f);iron=Pigment("352c29",.38f);
            wood=Pigment("72402a");leather=Pigment("552014");
            ember=Pigment("ffe291",0,2.9f);gold=Pigment("ffad4d",.42f,.48f);
            wax=Pigment("ebc480");cold=Pigment("7bebe1",0,1.25f);
            ivory=Pigment("f9ce88");red=Pigment("8c201d");black=Pigment("100809");
            wine=Pigment("5f2020");
            RegisterOffice original=null;
            if(chapter==0)
            {
                // Mirror a tight generated gallery in the memory entered at this desk.
                var layout=run!=null && run.depth==DepthAtlas.WardenDepth ?
                    FindAnyObjectByType<DungeonVisualizer>()?.Generator?.Office : null;
                original=layout?.room;
                office=RegisterOffice.Make(stage,layout,memory:true);
                Dust();
            }
            else if(chapter!=1)Room(chapter is 3 or 9 or 10,chapter is 4 or 5 or 6 or 7 or 8 or 10);
            switch(chapter)
            {
                case 0:WetInk(visitor,original);break;
                case 1:SecondPlace(visitor);break;
                case 2:Channel();break;
                case 3:Chapel();break;
                case 4:Promise(false);break;
                case 5:Brother();break;
                case 6:Promise(true);break;
                case 7:Cell();break;
                case 8:OtherSide();break;
                case 9:Audience();break;
                case 10:Dawn();break;
                default:throw new System.InvalidOperationException();
            }
        }
    }
}
