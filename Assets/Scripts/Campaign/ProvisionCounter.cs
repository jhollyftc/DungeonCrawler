using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    // Each copy of the room owns its parchment and stroke state. The two
    // sheets are on camera at once as the ruined hall gives way to service.
    internal sealed class ProvisionCounter : MonoBehaviour
    {
        static readonly Color Sepia=new(.14f,.055f,.018f),Russet=new(.41f,.085f,.025f);
        readonly List<Object> owned=new();
        Material printer,letters;
        RenderTexture roll;
        Texture2D parchment;
        float printed=-1;
        Font face;
        Transform thomas,ada,first,second;
        internal Vector3 Focus {get;private set;}

        internal static ProvisionCounter Place(ProvisionHall room,bool past=false)
        {
            var counter=new GameObject("Serving counter").AddComponent<ProvisionCounter>();
            counter.transform.SetParent(room.transform,false);
            var bowl=Resources.Load<GameObject>("Memories/ProvisionKit").transform.Find("Bowl");
            counter.BreadList(bowl.GetComponentInChildren<MeshRenderer>().sharedMaterial.shader);
            counter.BreadInk(past?0:1);
            counter.Dress(room,past,bowl);
            foreach(var t in counter.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer=room.gameObject.layer;
            return counter;
        }
        T Own<T>(T item) where T:Object {owned.Add(item);return item;}
        void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
        void LateUpdate(){if(face && letters)letters.mainTexture=face.material.mainTexture;}

        static Transform New(string label,Transform parent)
        {
            var t=new GameObject(label).transform;
            t.SetParent(parent,false);
            return t;
        }
        static Transform Box(Material mat,Vector3 pos,Vector3 size,Transform parent,
            PrimitiveType kind=PrimitiveType.Cube)
        {
            var go=GameObject.CreatePrimitive(kind);
            var collider=go.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;
            go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=mat;
            return go.transform;
        }
        static void Orb(Material mat,Vector3 pos,Vector3 size,Transform parent)=>
            Box(mat,pos,size,parent,PrimitiveType.Sphere);

        void Dress(ProvisionHall room,bool past,Transform bowl)
        {
            Transform Bowl(float x,float z)
            {
                var t=Instantiate(bowl,transform,false);
                t.localPosition=new(x,1.06f,z);
                return t;
            }
            Bowl(-.216f,3.12f);
            room.Mate=Bowl(.217f,3.09f);
            if(!past)room.Mate.localRotation=Quaternion.Euler(0,0,180);
            var kit=Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            var candle=Instantiate(kit.Find(past?"TallCandle":"ShortCandle"),transform,false);
            candle.localPosition=new(-.79f,1,3.23f);
            candle.localRotation=Quaternion.Euler(0,18,0);
            candle.localScale*=1.22f;
            var lamp=New("Candlelight",transform).gameObject.AddComponent<Light>();
            // Bias the candle bounce toward the player to light the pottery
            // and keep a hot spot off the left column of the roll.
            lamp.transform.localPosition=new(-.65f,1.57f,2.8f);
            lamp.type=LightType.Point;
            lamp.cullingMask=1<<room.gameObject.layer;
            lamp.color=new(1,.76f,.53f);
            lamp.intensity=past?1.48f:1.15f;
            lamp.range=3.82f;
        }

        // As in Wet Ink, print the artwork into the albedo so that the
        // parchment and the strokes receive the same light as the stand.
        void Paint(RenderTexture surface)
        {
            var old=RenderTexture.active;
            Graphics.Blit(parchment,surface,printer);
            RenderTexture.active=old;
        }

        void BreadList(Shader dungeon)
        {
            var foot=New("Evening bread",transform);
            foot.localPosition=new(0,1,3.58f);
            var board=New("Oak reading stand",foot);
            board.localPosition=new(0,.444f,0);
            board.localRotation=Quaternion.Euler(18,0,0);
            printer=Own(new Material(Resources.Load<Shader>("Memories/Ink/Bread")));
            parchment=Resources.Load<Texture2D>("Memories/Ink/Roll");
            RenderTexture Surface(string label,int w,int h) =>
                Own(new RenderTexture(w,h,0,RenderTextureFormat.ARGB32)
                    {name=label,useMipMap=true,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4});
            Material Finish(Color tint,Texture grain=null,float outline=.0015f,float glint=0)
            {
                var mat=Own(new Material(dungeon));
                mat.SetColor("_BaseColor",tint);
                if(grain)mat.SetTexture("_BaseMap",grain);
                mat.SetFloat("_BumpScale",0);
                mat.SetFloat("_OutlineWidth",outline);
                mat.SetColor("_SpecColor",new Color(.32f,.25f,.18f)*glint);
                return mat;
            }
            var grain=Surface("Reading stand oak",512,384);
            printer.SetFloat("_Oak",1);
            Paint(grain);
            printer.SetFloat("_Oak",0);
            roll=Surface("Evening bread list",1024,704);
            var paper=Finish(Color.white,roll,0);
            var wood=Finish(new Color32(139,80,53,255),grain);
            var brass=Finish(new Color32(219,156,82,255),null,.00075f,.76f);
            var oak=Finish(new Color32(108,61,40,255),grain);
            Box(oak,Vector3.zero,new(1.18f,.816f,.052f),board);
            foreach(int sign in new[]{-1,1})
            {
                // The angled back rests on two horizontal runners and their stays.
                float x=.435f*sign;
                Box(oak,new(x,.026f,0),new(.09f,.052f,.38f),foot);
                Box(oak,new(x,.359f,.145f),new(.047f,.632f,.052f),foot)
                    .localRotation=Quaternion.Euler(-5,0,0);
                Box(wood,new(.575f*sign,0,-.027f),new(.03f,.827f,.021f),board);
                Box(wood,new(0,.397f*sign,-.029f),new(1.196f,.029f,.023f),board);
                Box(brass,new(0,.386f*sign,-.039f),new(1.15f,.004f,.006f),board);
                foreach(int end in new[]{-1,1})
                {
                    Box(brass,new(sign*.564f,end*.389f,-.041f),new(.065f,.044f,.009f),board);
                    Orb(brass,new(sign*.564f,end*.389f,-.048f),new(.021f,.021f,.014f),board);
                }
            }
            var sheet=New("Kitchen roll",board);
            sheet.localPosition=Vector3.back*.028f;
            var page=Own(new Mesh{name="Bread allocations"});
            page.vertices=new[]{new Vector3(-.55f,-.376f,0),new Vector3(-.55f,.376f,0),
                new Vector3(.55f,.376f,0),new Vector3(.55f,-.376f,0)};
            page.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            page.triangles=new[]{0,1,2,0,2,3};
            page.RecalculateNormals();
            page.RecalculateTangents();
            sheet.gameObject.AddComponent<MeshFilter>().sharedMesh=page;
            sheet.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paper;
            foreach(int sign in new[]{-1,1})
                Orb(brass,new(.47f*sign,.302f,-.004f),new(.021f,.021f,.012f),sheet);
            Focus=transform.InverseTransformPoint(sheet.TransformPoint(0,-.073f,0));

            face=Own(Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","DejaVu Serif","Arial"},44));
            letters=Own(new Material(Resources.Load<Shader>("Memories/Letterpress")));
            Transform Print(string s,float x,float y,float w,Color dye,FontStyle style=FontStyle.Normal)
            {
                var t=New(s,sheet);
                var text=t.gameObject.AddComponent<TextMesh>();
                text.font=face;text.fontSize=90;text.characterSize=.1f;text.fontStyle=style;
                text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
                text.color=dye;text.text=s;
                var renderer=t.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=letters;
                t.localPosition=new(x,y,-.0025f);
                t.localScale=Vector3.one*(w/Max(.001f,renderer.localBounds.size.x));
                return t;
            }
            Print("EVENING  BREAD",0,.275f,.59f,Russet);
            Print("Prisoner",-.266f,.174f,.178f,Russet);
            Print("Age",.004f,.174f,.078f,Russet);
            Print("Ration",.272f,.174f,.141f,Russet);
            var faded=new Color(.22f,.102f,.043f,.71f);
            Transform Row(string name,string years,float y,float width,bool child)
            {
                var dye=child?Sepia:faded;
                Print(name,-.459f+width*.5f,y,width,dye,FontStyle.Italic);
                Print(years,.004f,y,years.Length*(child?.030f:.022f),dye);
                return Print("One loaf",.271f,y,child?.196f:.172f,dye,FontStyle.Italic);
            }
            Row("John Hale","41",.081f,.206f,false);
            thomas=Row("Thomas Moss","13",-.026f,.364f,true);
            ada=Row("Ada Moss","8",-.143f,.262f,true);
            Row("Peter Finch","36",-.261f,.237f,false);
            var ink=new Color(.37f,.044f,.019f);
            first=Print("No bread issued",.27f,-.026f,.375f,ink,FontStyle.Italic);
            second=Print("No bread issued",.27f,-.143f,.375f,ink,FontStyle.Italic);
            letters.mainTexture=face.material.mainTexture;
        }
        internal void BreadInk(float progress)
        {
            void Withhold(Transform ration,Transform refusal,float t)
            {
                bool struck=t>=.76f;
                ration.gameObject.SetActive(!struck);
                refusal.gameObject.SetActive(struck);
            }
            progress=Clamp01(progress);
            if(progress==printed)return;
            printed=progress;
            printer.SetFloat("_Ink",progress);
            Paint(roll);
            Withhold(thomas,first,2*progress);
            Withhold(ada,second,2*progress-1);
        }
    }
}
