using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        sealed class Sluice
        {
            internal Transform wheel;
            internal readonly Transform[] gates=new Transform[2];
            internal readonly Light[] pools=new Light[2];
            internal Material water,fall;
            internal void Flow(float valve,float time,float distance,float breath=0)
            {
                if(!wheel.gameObject.activeInHierarchy)return;
                wheel.localRotation=Quaternion.AngleAxis(265*valve,Vector3.forward)*Quaternion.Euler(-90,0,0);
                var flow=new Vector4(valve,time,distance,0);
                water.SetVector("_Flow",flow);
                fall.SetVector("_Flow",flow);
                for(int i=0;i<2;i++)
                {
                    float open=i==0?1-valve:valve;
                    gates[i].localPosition=new((i*2-1)*1.62f,.40f+.56f*open,2.46f);
                    pools[i].intensity=(.48f+open*(3.95f+breath*2.8f))*(1+.048f*Sin(time*3.18f+i));
                }
            }
        }

        Sluice Fittings(Transform room,bool restored)
        {
            var valve=new Sluice();
            var shader=Resources.Load<GameObject>("Memories/ProvisionKit").transform.Find("Bowl")
                .GetComponentInChildren<MeshRenderer>().sharedMaterial.shader;
            // Keep the iron frames and the bronze guides in the same palette
            // as the castings. The gates need wear even at the waterline.
            var grain=Own(new Texture2D(128,128,TextureFormat.RGB24,true));
            var pixels=new Color32[128*128];
            for(int j=0;j<pixels.Length;j++)
            {
                float u=(j%128)/128f,v=(j/128)/128f;
                float edge=SmoothStep(0,1,Min(Min(u,1-u),Min(v,1-v))*31);
                float pits=PerlinNoise(u*19,v*9)+.46f*PerlinNoise(u*71,v*46);
                float m=Clamp01(.91f-.42f*edge+.33f*pits);
                pixels[j]=new Color(m,m,m);
            }
            grain.SetPixels32(pixels);
            grain.Apply(true,true);
            Material Metal(Color tint)
            {
                var m=Own(new Material(shader));
                m.SetTexture("_BaseMap",grain);
                m.SetColor("_BaseColor",tint);
                m.SetColor("_SpecColor",new Color(.25f,.19f,.115f));
                m.SetFloat("_OutlineWidth",.0015f);
                m.SetFloat("_BumpScale",0);
                return m;
            }
            var band=Metal(restored?new Color32(201,137,64,255):new Color32(149,92,43,255));
            var steel=Metal(new Color32(81,74,71,255));
            var depth=Metal(new Color32(18,26,28,255));
            var ironWheel=Metal(restored?new Color(1.3f,1.19f,1.08f):Color.white);
            ironWheel.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/IronWheel"));
            valve.wheel=Relic("Undercroft/IronWheel",Valve,1.06f,0,ironWheel);
            valve.wheel.SetParent(room,false);
            Disc(steel,new(0,.066f,.27f),.33f,.14f,room);
            Disc(band,new(0,.14f,.27f),.28f,.05f,room);
            Rod(steel,new(0,.166f,.27f),new(0,1.09f,.27f),.15f,room);
            foreach(float y in new[]{.24f,.82f,1.08f})
                Disc(band,new(0,y,.27f),.176f,.064f,room);
            Rod(steel,new(0,Valve.y,-.16f),new(0,Valve.y,.48f),.125f,room);
            Rod(band,new(0,Valve.y,.11f),new(0,Valve.y,.18f),.176f,room);
            Lamp(new(0,1.96f,-1.34f),Honey,restored?4.6f:3.38f,3.65f).transform.SetParent(room,false);

            valve.water=Own(new Material(Resources.Load<Shader>("Memories/ChannelWater")));
            valve.water.SetFloat("_Past",restored?1:0);
            var pool=Shape(PrimitiveType.Quad,valve.water,new(0,-.16f,1.55f),new(15,2.15f,1),room);
            pool.localRotation=Quaternion.Euler(90,0,0);
            // The valve alternately lifts one of the opposite bank's two
            // sluices. Their moving sheets of water land in the same canal.
            var fall=valve.fall=Own(new Material(valve.water));
            fall.SetFloat("_Fall",1);
            for(int i=0;i<2;i++)
            {
                float horn=(2*i-1)*2.25f;
                ChannelHorn.Make(room,horn,restored);
                Disc(steel,new(horn,-.076f,.26f),.383f,.16f,room);
                Lamp(new(horn-.45f,2.31f,-.87f),new Color(1,.78f,.53f),restored?3.55f:1.91f,3.85f)
                    .transform.SetParent(room,false);
                var light=Lamp(new(horn,.72f,-.87f),new Color(.73f,.78f,.93f),3,3.2f);
                light.transform.SetParent(room,false);
                valve.pools[i]=light;
                float x=(2*i-1)*1.62f;
                var arch=Detail(room,"Vault",x,-.43f,2.95f,180,.82f);
                arch.localScale=new(.82f,.756f,1.3f);
                At("Stone",x,-.82f,3.75f,180,.89f).SetParent(room,false);
                Lamp(new(x+.46f,1.33f,1.32f),restored?Honey:Ice,1.63f,3.7f).transform.SetParent(room,false);
                Box(depth,new(x,.36f,2.64f),new(1.32f,1.35f,.28f),room);
                Shape(PrimitiveType.Quad,fall,new(x,.18f,2.24f),new(1.04f,.86f,1),room)
                    .localRotation=Quaternion.Euler(22,0,0);
                var gate=valve.gates[i]=New("Sluice gate",room);
                Rod(steel,new(0,.4f,0),new(0,1.2f,0),.055f,gate);
                Disc(band,new(0,1.21f,0),.084f,.055f,gate);
                Box(steel,Vector3.zero,new(1.12f,.89f,.1f),gate);
                foreach(float y in new[]{-.39f,.37f})
                    Box(band,new(0,y,-.065f),new(1.11f,.068f,.063f),gate);
                for(int j=-2;j<=2;j++)
                {
                    Box(steel,new(j*.205f,0,-.07f),new(.054f,.72f,.055f),gate);
                    Orb(band,new(j*.205f,-.386f,-.099f),Vector3.one*.053f,gate);
                }
                for(int s=-1;s<=1;s+=2)
                {
                    float edge=x+.634f*s;
                    Box(steel,new(edge,.7f,2.47f),new(.176f,1.85f,.34f),room);
                    Box(band,new(edge,1.5f,2.47f),new(.21f,.105f,.38f),room);
                    Box(band,new(edge,.13f,2.47f),new(.21f,.128f,.38f),room);
                    foreach(float y in new[]{.13f,.82f,1.5f})
                        Rod(steel,new(edge,y,2.29f),new(edge,y,2.24f),.042f,room);
                    if(edge*s>0)
                    {
                        Rod(steel,new(edge,1.54f,2.52f),new(edge,1.54f,7.33f),.081f,room);
                        Rod(steel,new(edge,1.54f,6.5f),new(edge,6,6.5f),.109f,room);
                        foreach(float y in new[]{1.67f,3.16f,4.86f,5.72f})
                            Disc(band,new(edge,y,6.5f),.14f,.09f,room);
                    }
                }
                Rod(band,new(x-.73f,1.58f,2.47f),new(x+.73f,1.58f,2.47f),.08f,room);
            }
            valve.Flow(0,0,0);
            return valve;
        }
    }
}
