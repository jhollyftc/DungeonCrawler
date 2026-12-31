using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class RegisterOffice
    {
        Material paper,leaf,numberPaint,edges;
        Transform cellPanel,portraitFrame,chestLid,bust;
        Vector3 bustPosition;
        Quaternion bustRotation,chestRest;
        void Materials()
        {
            face=Hold(Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","DejaVu Serif"},48));
            letters=Hold(new Material(Resources.Load<Shader>("Memories/Letterpress")));
            var model=details.Find("OfficePlate").GetComponent<MeshRenderer>().sharedMaterial;
            var grain=Surface(false);
            Material Finish(string colour,float metal=0,float outline=.00075f)
            {
                ColorUtility.TryParseHtmlString("#"+colour,out var pigment);
                var m=Hold(new Material(model.shader));
                m.SetColor("_BaseColor",pigment);
                m.SetTexture("_BaseMap",grain);
                m.SetFloat("_OutlineWidth",outline);
                m.SetFloat("_BumpScale",0);
                m.SetColor("_SpecColor",new Color(.32f,.25f,.18f)*metal);
                return m;
            }
            gilt=Finish("ecb669",.78f);
            iron=Finish("493731",.37f);
            brown=Finish("743c28");
            oxblood=Finish("882b1d",.15f,.00021f);
            cream=Finish("dbb47a",0,.00023f);
            soot=Finish("110b0a",.1f,0);
            numberPaint=Finish("ffd383",.30f,0);
            edges=Finish("f3d5a0",0,0);
            edges.SetTexture("_BaseMap",Surface(true));
            // Transfer the painted film plate to the same lit surface as the
            // binding. Only the animated ink and live text need separate passes.
            var plate=Resources.Load<Texture2D>("Memories/Ink/Roll");
            var printer=Hold(new Material(Resources.Load<Shader>("Memories/Office")));
            Material Print(int mode,int width,int height)
            {
                var target=Hold(new RenderTexture(width,height,0,RenderTextureFormat.ARGB32)
                    {name="Register parchment",useMipMap=true,filterMode=FilterMode.Trilinear,anisoLevel=4});
                printer.SetFloat("_Mode",mode);
                var old=RenderTexture.active;
                Graphics.Blit(plate,target,printer);
                RenderTexture.active=old;
                var mat=Finish("ffffff",0,0);
                mat.SetTexture("_BaseMap",target);
                return mat;
            }
            paper=Print(1,1024,640);
            leaf=Print(2,256,384);
        }
        Transform Form(Transform parent,Material m,Vector3 p,Vector3 size,PrimitiveType kind=PrimitiveType.Cube)
        {
            var o=GameObject.CreatePrimitive(kind);
            var collider=o.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            o.transform.SetParent(parent,false);o.transform.localPosition=p;o.transform.localScale=size;
            o.GetComponent<Renderer>().sharedMaterial=m;
            return o.transform;
        }
        // Radii and heights follow the turned profile from the foot to the lip.
        Transform Turn(Transform parent,Vector3 p,Material m,params Vector2[] profile)
        {
            const int count=28;
            var t=Node("Turned metalwork",p,parent);
            var mesh=Hold(new Mesh());
            var pos=new Vector3[profile.Length*(count+1)];
            var uv=new Vector2[pos.Length];
            var indices=new int[(profile.Length-1)*count*6];
            int k=0;
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=count;i++)
            {
                float a=i*2*PI/count;
                int v=j*(count+1)+i;
                pos[v]=new Vector3(Cos(a)*profile[j].x,profile[j].y,Sin(a)*profile[j].x);
                uv[v]=new Vector2(i/(float)count,j/(profile.Length-1f));
                if(i==count || j==profile.Length-1)continue;
                indices[k++]=v;indices[k++]=v+count+1;indices[k++]=v+1;
                indices[k++]=v+1;indices[k++]=v+count+1;indices[k++]=v+count+2;
            }
            mesh.vertices=pos;mesh.uv=uv;mesh.triangles=indices;mesh.RecalculateNormals();mesh.RecalculateTangents();
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=m;
            return t;
        }
        void Text(Transform parent,string words,Vector3 at,float width,Color colour,bool flat)
        {
            var t=Node(words,at,parent);
            var tm=t.gameObject.AddComponent<TextMesh>();
            tm.font=face;tm.fontSize=88;tm.characterSize=.1f;tm.color=colour;
            tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.text=words;
            var r=t.GetComponent<MeshRenderer>();r.sharedMaterial=letters;
            t.localScale=Vector3.one*width/Max(r.localBounds.size.x,.0001f);
            if(flat)t.localRotation=Quaternion.Euler(90,0,0);
        }
        void CellNumber(string number,Vector3 at,float yaw)
        {
            // The base is recessed inside the projecting rim of this Tripo plate.
            // Its lettering gets the same dungeon lighting as the frame.
            var plate=Set("CellPlate",at.x,2.68f,at.z,yaw+180);
            plate.localPosition+=plate.localRotation*Vector3.forward*.391f;
            var paint=Set("Paint"+number,0,0,.0045f,0,1,plate);
            paint.GetComponent<MeshRenderer>().sharedMaterial=numberPaint;
        }
        internal PhysicsDoor OakPanel {get; private set;}
        internal Transform Keyway {get; private set;}
        internal const float DoorZ=-4.5f;
        static readonly WorldCue creak=new("OakHinge",1);

        void Entrance()
        {
            // Seat the standard arch's 18 cm sill at floor level. Only the oak
            // leaf and its hardware come from the raised wooden doorway.
            Set("Vault",0,-.19f,DoorZ,180).localScale=new(1,1.064f,.805f);
            var frame=Set("OakDoor",0,0,DoorZ,180);
            var door=frame.GetChild(0).Find("Wooden_Door");
            var fit=Node("Oak and iron",new(0,0,DoorZ));
            door.SetParent(fit,true);
            frame.gameObject.SetActive(false);
            Destroy(frame.gameObject);
            fit.localScale=new(1.10f,1.093f,1);
            fit.localPosition+=new Vector3(-.008f,-.277f,0);

            // PhysicsDoor uses a local Z hinge. Leave the hinge unscaled so
            // the lock and sign travel rigidly with the panel.
            var pivot=Node("Office door",new(-.705f,0,DoorZ-.05f));
            pivot.localRotation=Quaternion.Euler(-90,0,0);
            fit.SetParent(pivot,true);
            Set("OfficePlate",0,2.047f,DoorZ-.107f,180).SetParent(pivot,true);
            var ironwork=Resources.Load<CampaignKit>("CampaignKit")["TreasuryLock"];
            Keyway=Instantiate(ironwork,transform.TransformPoint(.364f,1.225f,DoorZ-.156f),
                Quaternion.LookRotation(-transform.forward),pivot).transform;
            Keyway.localScale=Vector3.one*.72f;
            if(!physical)
            {
                pivot.localRotation=Quaternion.Euler(0,-95,0)*pivot.localRotation;
                Block(new(-.77f,1.1f,-3.8f),new(.36f,2.2f,1.37f));
                return;
            }

            var panel=pivot.gameObject;
            panel.layer=LayerMask.NameToLayer("Doors");
            var hit=panel.AddComponent<BoxCollider>();
            hit.center=new(.705f,.025f,1.11f);
            hit.size=new(1.38f,.16f,2.15f);
            panel.AddComponent<Rigidbody>().useGravity=false;
            var hinge=panel.AddComponent<HingeJoint>();
            hinge.axis=Vector3.forward;
            hinge.anchor=Vector3.zero;
            OakPanel=panel.AddComponent<PhysicsDoor>();
            OakPanel.OnSwingStart+=speed=>creak.Play(Keyway.position,.46f,.86f);
            OakPanel.OnClosed+=speed=>WorldCue.Stop.Play(Keyway.position,.55f,.88f);
        }

        void ClosedCell(Vector3 at,float yaw,string number)
        {
            var turn=Quaternion.Euler(0,yaw,0);
            var normal=turn*Vector3.forward;
            Set("PrisonGate",at.x,-.342f,at.z,yaw+180);
            CellNumber(number,at,yaw);
            var litter=at+normal*1.18f+turn*Vector3.right*.64f;
            Set("Rubble",litter.x,0,litter.z,27+yaw,.53f,ruins);
            var glow=at+normal*1.14f+Vector3.up*1.37f;
            Pool(glow,new(.52f,.58f,.71f),1.94f,3.05f);
        }
        void CellDoor()
        {
            // Use the same frame and grille as the prison cells. Swing the leaf about
            // its left jamb, leaving the aperture and the walk to the cup clear.
            var gate=Set("PrisonGate",0,-.342f,5.53f,180);
            var leaf=gate.GetChild(0).Find("Prison_Door");
            cellPanel=Node("XVII · hinge",new(-.727f,0,5.395f));
            leaf.SetParent(cellPanel,true);
            cellPanel.localRotation=Quaternion.Euler(0,106,0);
            if(physical)
            {
                var bars=cellPanel.gameObject.AddComponent<BoxCollider>();
                bars.center=new(.73f,1.1f,.135f);
                bars.size=new(1.5f,2.2f,.22f);
            }
            else Block(new(0,1.18f,5.53f),new(1.55f,2.36f,.21f));
        }

        void Neglect(Transform shelf,Transform portrait,Transform chest)
        {
            portraitFrame=portrait;
            portraitFrame.localRotation=Quaternion.Euler(0,0,-7);
            chestLid=chest.GetChild(0).Find("hinge");
            chestRest=chestLid.localRotation;
            chestLid.localRotation=Quaternion.Euler(0,96,0)*chestRest;
            bust=shelf.GetChild(0).Find("Bust_01");
            bustPosition=bust.localPosition;
            bustRotation=bust.localRotation;
            bust.localRotation=Quaternion.Euler(8,38,-83)*bustRotation;
            bust.position=transform.TransformPoint(new(-2.67f,0,-3.32f));
            var bottom=bust.GetComponentInChildren<Renderer>().bounds.min.y;
            bust.position+=Vector3.up*(transform.position.y+.031f-bottom);
        }

        void RestoreOffice()
        {
            cellPanel.localRotation=Quaternion.identity;
            bust.localPosition=bustPosition;
            bust.localRotation=bustRotation;
            portraitFrame.localRotation=Quaternion.identity;
            chestLid.localRotation=chestRest;
            // The original window includes three cobweb submeshes. Alter only
            // this instance so the world and other memories retain their webs.
            var glass=barredWindow.GetComponentInChildren<MeshRenderer>();
            var slots=glass.sharedMaterials;
            var hidden=Hold(new Material(Resources.Load<Shader>("Memories/Office")));
            hidden.SetFloat("_Mode",3);
            for(int i=0;i<slots.Length;i++)
                if(slots[i] && slots[i].name.StartsWith("cobweb",System.StringComparison.OrdinalIgnoreCase))
                    slots[i]=hidden;
            glass.sharedMaterials=slots;
        }

        void WritingTools()
        {
            Set("ShortCandle",-.625f,.987f,.21f+DeskShift,-12,1.12f);
            var pot=Node("Ink",new(.574f,.986f,.19f+DeskShift));
            Turn(pot,Vector3.zero,iron,new(.073f,0),new(.083f,.015f),new(.088f,.063f),new(.081f,.087f),new(.057f,.106f),
                new(.033f,.12f),new(.032f,.15f),new(.021f,.153f),new(.02f,.12f),new(0,.117f));
            foreach(float y in new[]{.01f,.092f,.144f})
            {
                float r=y>.1f?.041f:.083f;
                Turn(pot,new(0,y,0),gilt,new(r-.008f,0),new(r,.004f),new(r,.009f),new(r-.012f,.014f));
            }
            for(int i=0;i<14;i++)
            {
                float a=i*PI/7;
                Form(pot,gilt,new(.084f*Cos(a),.056f,.084f*Sin(a)),new(.009f,.063f,.009f),PrimitiveType.Sphere);
            }
            // A sheaf of transfer orders. Wax and cord stay on the working desk.
            var packet=Node("Transfers",new(.834f,.987f,.07f+DeskShift));
            packet.localRotation=Quaternion.Euler(0,-12,0);
            for(int j=0;j<7;j++)
                Form(packet,cream,new(.006f*Sin(j*8),.004f+j*.006f,0),new(.246f,.006f,.354f))
                    .localRotation=Quaternion.Euler(0,Sin(j*2)*4,0);
            Form(packet,brown,new(0,.044f,0),new(.013f,.004f,.364f));
            Form(packet,brown,new(0,.045f,0),new(.26f,.004f,.012f));
            Turn(packet,new(0,.046f,0),oxblood,new(.036f,0),new(.039f,.007f),new(.031f,.012f),new(.025f,.009f),new(0,.01f));
            Form(packet,gilt,new(0,.056f,0),new(.017f,.002f,.018f)).localRotation=Quaternion.Euler(0,45,0);
        }
        void FinishRoom()
        {
            // Small pools of real candlelight make the books and the survey desk legible.
            Set("TallCandle",3.76f,1.77f,-2.6f,-17,.81f);
            Set("ShortCandle",-2.62f,1.055f,1.98f,8,1.2f);
            Set("ShortCandle",-2.93f,1.055f,1.96f,37,.91f);
            // The clerk's loose folios are single sheets from the same painted roll.
            // Heights follow the high points of these flagstones. Two small
            // overlapping piles trail from the shelf toward the desk.
            int folio=0;
            void Scatter(float x,float z,float angle,float height)
            {
                var p=Node("Loose register leaf",new(x,height,z),ruins);
                p.localRotation=Quaternion.Euler(0,angle,0);
                Sheet(p,leaf,.235f,.311f,0,++folio);
            }
            Scatter(-1.57f,-.72f,22,.060f);
            Scatter(-1.61f,-1.39f,-31,.056f);
            Scatter(-1.75f,-1.35f,17,.064f);
            Scatter(-1.34f,-1.73f,-48,.056f);
            Scatter(-1.79f,-1.96f,5,.056f);
            Scatter(-2.36f,-2.18f,-22,.063f);
            Scatter(-2.45f,-2.12f,30,.071f);
            Scatter(-2.36f,-1.56f,36,.063f);
            Scatter(-1.42f,-2.71f,70,.058f);
            if(kept)
            {
                Set("Crest",3.13f,1.18f,2.29f,180,.83f,kept);
                Set("DrawstringBag",-.91f,.99f,.39f+DeskShift,28,.61f,kept);
            }
        }
        // Explicit UVs keep the volume's binding, gilding and page margins in
        // register from any viewing angle. Loose leaves curl at their outside edge.
        void Sheet(Transform parent,Material mat,float w,float d,float y,int variant)
        {
            var t=Node("Painted vellum",new(0,y,0),parent);
            const int across=12, stride=across+1;
            var v=new Vector3[stride*3];
            var uv=new Vector2[v.Length];
            var tris=new int[across*12];
            int j=0;
            for(int z=0;z<=2;z++) for(int x=0;x<=across;x++)
            {
                int i=x+stride*z;
                float u=(float)x/across, q=z*.5f;
                float curl=variant==0?0:.003f*Sin(x*.45f+variant)+.017f*Pow(u,5)*(.52f+.45f*Cos(variant+z));
                v[i]=new((u-.5f)*w,curl,(q-.5f)*d);
                uv[i]=new(u,q);
                if(x==across || z==2)continue;
                tris[j++]=i;tris[j++]=i+stride;tris[j++]=i+1;
                tris[j++]=i+stride;tris[j++]=i+stride+1;tris[j++]=i+1;
            }
            var mesh=Hold(new Mesh{name="Vellum",vertices=v,uv=uv,triangles=tris});
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=t.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial=mat;
            if(variant!=0)
            {
                var props=new MaterialPropertyBlock();
                float value=.82f+.13f*Sin(variant*3.76f);
                props.SetColor("_BaseColor",new Color(value,value,value));
                mr.SetPropertyBlock(props);
            }
        }

        void OnLocationBook()
        {
            var binding=Node("Warden Rusk’s register",Page,ruins);
            binding.localRotation=Quaternion.Euler(-6,0,0);
            BindingEdges(binding,.028f,.886f,.525f);
            Sheet(binding,paper,.886f,.525f,.028f,0);
            var sepia=new Color(.136f,.054f,.022f);
            var russet=new Color(.35f,.065f,.018f);
            void Print(string s,float x,float z,float w,bool header=false)=>
                Text(binding,s,new(x,.029f,z),w,header?russet:sepia,true);
            for(int side=-1;side<=1;side+=2)
                foreach(float z in new[]{.154f,.081f,-.011f,-.103f,-.195f})
                    Form(binding,oxblood,new(.207f*side,.028f,z),new(.371f,.0007f,.0014f));
            Print("PRISON  REGISTER",-.213f,.19f,.307f,true);
            Print("WARDEN  RUSK",.213f,.19f,.264f,true);
            Print("Prisoner",-.251f,.114f,.133f,true);
            Print("Age",-.069f,.114f,.061f,true);
            Print("Location",.115f,.114f,.132f,true);
            Print("Status",.314f,.114f,.094f,true);
            void Row(float z,string name,float width,string years,string place,float span)
            {
                Print(name,-.254f,z,width);Print(years,-.069f,z,.022f*years.Length);
                Print(place,.115f,z,span);
            }
            Row(.036f,"Thomas Moss",.232f,"13","High Gallery",.176f);
            Row(-.056f,"Ada Moss",.18f,"8","Lower Cells",.169f);
            Row(-.148f,"Matthias Grey",.226f,"46","Cell XVII",.142f);
            Print("Transferred",.305f,.036f,.147f);
            Print("Dead",.311f,-.148f,.092f);
            Blot=Node("Ink over Ada’s entry",new(.312f,.029f,-.056f),binding);
            Form(Blot,soot,Vector3.zero,new(.151f,.002f,.053f),PrimitiveType.Sphere);
            for(int i=0;i<23;i++)
            {
                float a=i*2.4f,d=i<17?.8f:1.19f,r=i<17?.016f+.013f*Sin(i*3.6f):.006f;
                Form(Blot,soot,new(.076f*d*Cos(a),0,.028f*d*Sin(a)),new(r,.002f,r),PrimitiveType.Sphere);
            }
        }
    }
}
