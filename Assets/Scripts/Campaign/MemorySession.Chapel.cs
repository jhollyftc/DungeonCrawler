using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        int funeralDepth;
        internal static bool VisitChapel(GameObject player,int depth)
        {
            if(!player || Playing || Campaign.Active || CoopSession.Live || Hitstop.Paused ||
                FloorTransition.Active || DepthCrossing.Streaming || depth is not (10 or 11 or 12 or 14 or 16))return false;
            return Begin(depth switch {14=>3,16=>4,_=>2},null,null,player,false,funeral:depth);
        }

        internal static bool Funeral(GameObject hero,Transform nave)=>hero && Campaign.Active && !Playing && !Hitstop.Paused &&
            !FloorTransition.Active && Begin(2,null,null,hero,false,funeral:1,nave:nave);

        Transform Prop(string key,Vector3 p,float yaw=0)
        {
            var t=Instantiate(Resources.Load<GameObject>("Memories/"+key),stage,false).transform;
            t.SetLocalPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
            SetLayer(t);
            return t;
        }
        Vector3 ChapelWalk(Vector3 from,Vector3 to)=>funeralDepth==1?from:to;
        Transform naveRoot;
        System.Action returnToAisle;
        void MorningLight(Vector3 shroud)
        {
            // WindowLight integrates to the first opaque surface in world space.
            lens.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
            var rays=new DungeonAir.WindowRays();
            void Ray(Vector3 from,Vector3 axis,float lean,float slope,float width,float height,float reach,Color tint)
                =>rays.Beam(stage.TransformPoint(from),axis,lean,slope,width,height,reach,tint);
            Vector3 rose=new(0,7.14f,8.94f);
            var axisToBier=shroud-rose;
            float slope=axisToBier.y/-axisToBier.z;
            float reach=-axisToBier.z*1.85f;
            Ray(rose,Vector3.back,0,slope,1.68f,2.12f,reach,new(.166f,.119f,.061f,0));
            Ray(rose,Vector3.back,0,slope,.39f,1.26f,reach,new(.16f,.11f,.057f,0));
            var sunlight=Lamp(rose+axisToBier*.52f,new Color(1,.85f,.6f),19,6);
            sunlight.type=LightType.Spot;
            sunlight.innerSpotAngle=23;
            sunlight.spotAngle=55;
            sunlight.transform.localRotation=Quaternion.LookRotation(axisToBier);
            foreach(int side in new[]{-1,1}){
                Ray(rose+new Vector3(side*.94f,.31f,0),Vector3.back,side*.14f,slope,
                    .32f,.91f,reach,new(.142f,.102f,.054f,1));
                Ray(new(side*7,4.5f,9),Vector3.left*side,-.27f*side,-.61f,1.04f,1.52f,8,new(.125f,.18f,.25f,3));
                Ray(new(side*7,4.5f,3),Vector3.left*side,.24f*side,-.51f,1.05f,1.24f,8,new(.092f,.065f,.045f,5));
                Lamp(new(side*3.9f,5.4f,2),new Color(1,.82f,.56f),19,9);
            }
            var mesh=Own(new Mesh{name="Chapel daylight"});
            mesh.SetVertices(rays.vertices);
            mesh.SetColors(rays.colors);
            mesh.SetTriangles(rays.indices,0);
            rays.Finish(mesh);
            var beams=New("Light through the Rose");
            beams.position=Vector3.zero;
            beams.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=beams.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial=Own(new Material(Resources.Load<Shader>("WindowLight")));
        }

        void Chapel(GameObject visitor)
        {
            if(funeralDepth==1)
            {
                Prop("FuneralChapel",Vector3.zero);
                Dust();
                var stone=Own(new Material(Resources.Load<Shader>("Undercroft/Relief")));
                stone.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/Lamplighter"));
                stone.SetFloat("_Stone",1);
                // The memory's steps are centred .92 m forward of their 6.9 m pivot.
                const float bierZ=6.9f-.92f;
                var bier=Prop("FuneralBier",new(0,.36f,bierZ),180);
                var bierRenderer=bier.GetComponentInChildren<Renderer>();
                var finish=Own(new Material(bierRenderer.sharedMaterial));
                finish.SetFloat("_BierWood",.39f);
                bierRenderer.sharedMaterial=finish;
                var bounds=bierRenderer.bounds;
                bier.position+=stage.TransformPoint(new(0,.36f,bierZ))-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                Lamp(new(0,3.4f,bierZ-1),new Color(1,.84f,.61f),10,9);
                Lamp(new(0,6,7),Ice,15,11);
                var candles=Resources.Load<GameObject>("Memories/OfficeDetails").transform;
                void Candle(bool tall,float x,float z,float yaw,float size){
                    var candle=Instantiate(candles.Find(tall?"TallCandle":"ShortCandle"),stage,false);
                    candle.localPosition=new(x,.36f,z);
                    candle.localRotation=Quaternion.Euler(0,yaw,0);
                    candle.localScale*=size;
                    SetLayer(candle);
                }
                float front=bierZ-bounds.extents.z-.39f;
                Candle(false,0,front-.09f,31,.94f);
                foreach(int side in new[]{-1,1}){
                    var guardian=Instantiate(Resources.Load<GameObject>("Undercroft/Lamplighter"),stage,false).transform;
                    guardian.SetLocalPositionAndRotation(new(side*3.05f,.028f,8.12f),Quaternion.Euler(0,180+side*21,0));
                    guardian.localScale=Vector3.Scale(guardian.localScale,new Vector3(side,1,1))*4.16f;
                    foreach(var mesh in guardian.GetComponentsInChildren<MeshRenderer>())mesh.sharedMaterial=stone;
                    SetLayer(guardian);
                    Lamp(new(side*2.26f,2.98f,7.78f),Honey,5,3);
                    for(int i=0;i<7;i++)
                        Candle(i%2==0,side*(i==0?1.36f:1.5f+.13f*(i%2)),bierZ-1.23f+.41f*i,
                            side*(18+53*i),i==0?1.02f:.86f+.12f*(i%3));
                    Candle(false,side*.36f,front,side*57,.76f);
                    Candle(false,side*.71f,front+.045f,side*102,.96f);
                    Candle(false,side*.95f,front-.13f,side*22,.72f);
                    var glow=Lamp(new(side*1.05f,.83f,bierZ-1.23f),Honey,1.2f,3.2f);
                    atmosphere+=_=>glow.intensity=1.2f*(.94f+.045f*Sin(13*clock+side)+.055f*Cos(27*clock+side));
                    Lamp(new(side*3,2.6f,.65f),Honey,7,6);
                    Lamp(new(side*2,4.2f,6),Honey,8,7);
                }
                // The past nave is baked relative to the centre of the last pew bay.
                var anchor=new GameObject("Chapel crossing").transform;
                anchor.SetParent(naveRoot,false);
                anchor.localPosition=new(3,0,60);
                var motor=visitor.GetComponent<FirstPersonController>();
                var view=motor.cam.GetComponent<Camera>();
                BorrowView(view,anchor);
                MorningLight(new Vector3(0,.36f+bounds.size.y,bierZ));
                startAt=anchor.InverseTransformPoint(view.transform.position);
                startFocus=startAt+anchor.InverseTransformDirection(view.transform.forward);
                lens.fieldOfView=standingFov;
                threshold.SetFloat("_Present",1);
                entryDuration=.1f;
                directing=true;
                Vector3 altarFocus=new(0,1.12f,bierZ);
                Scene(.45f,null,()=>Sound("NaveToll",.62f));
                // Float from the bell into the crossing, keeping the rows in view as they change.
                Vector3 crossing=new(0,1.83f,-6.05f),rose=new(0,3.1f,4);
                DriftTo(crossing,rose,59,2.55f);
                Scene(4.5f,null,()=>Sound("Moss/VeilGather",.24f),t=>ThroughList(stage,altarFocus,t/4.5f));
                Scene(.7f);
                DriftTo(new(0,1.64f,1.12f),new(0,2.56f,bierZ),62,3.55f);
                Scene(.65f,null,null,t=>threshold.SetFloat("_Black",SmoothStep(0,1,t/.65f)));
                Film("Brothers","The Brothers spoke for the dead when no family came. They never answered the voice below.");
                Scene(1.3f,null,null,t=>threshold.SetFloat("_Black",1-SmoothStep(0,1,t/1.3f)));
                DriftTo(crossing,rose,59,3.55f);
                Scene(4.7f,null,()=>{
                    Sound("Moss/VeilDepart",.22f);
                    threshold.SetFloat("_Cold",1);
                    threshold.SetFloat("_Live",1);
                },t=>{
                    CentreOn(altarFocus);
                    threshold.SetFloat("_Bleed",Max(.0001f,1-t/4.7f));
                    if(t>=4.7f)lens.enabled=false;
                });
                // Ease down to eye height in place. Commit the same landing on a skip.
                Vector3 eye=new(0,startAt.y,crossing.z);
                Vector3 brothers=new(0,1.12f,4);
                DriftTo(eye,brothers,standingFov,1.35f);
                returnToAisle=()=>{
                    if(!motor || !anchor || !Campaign.Active || Campaign.Run!=run)return;
                    var controller=motor.GetComponent<CharacterController>();
                    var p=anchor.TransformPoint(eye);
                    p.y=motor.transform.position.y;
                    bool active=controller.enabled;
                    controller.enabled=false;
                    motor.transform.SetPositionAndRotation(p,anchor.rotation);
                    controller.enabled=active;
                    float down=DeltaAngle(0,Quaternion.LookRotation(brothers-eye).eulerAngles.x);
                    motor.FaceOpening(down);
                    standing=new Pose(standing.position,Quaternion.Euler(down,0,0));
                    Physics.SyncTransforms();
                };
                return;
            }
            var parent=stage;
            Transform Root(string name,int slot)
            {
                stage=New(name,parent);
                stage.localPosition=Vector3.right*(slot*64);
                return stage;
            }
            void Enter(Transform room,Vector3 eye,Vector3 target,float limit,string label)
            {
                void Place()
                {
                    var prev=lens.transform.parent;
                    room.gameObject.SetActive(true);
                    lens.transform.SetParent(room,false);
                    if(prev!=parent)prev.gameObject.SetActive(false);
                    walk=new Rect(-3.48f,-3.28f,6.96f,limit+3.28f);
                    Look(eye,target);Pose();
                }
                if(beats.Count==0){
                    startAt=eye;startFocus=target;Place();
                    Scene(2.35f,label);
                }else{
                    room.gameObject.SetActive(false);
                    Scene(3.3f,null,null,t=>{
                        threshold.SetFloat("_Black",SmoothStep(0,1,InverseLerp(0,1.34f,t))*(1-SmoothStep(0,1,InverseLerp(1.79f,3.3f,t))));
                        if(t>=1.5f && lens.transform.parent!=room){Place();caption.text=label;}
                    });
                }
            }
            if(funeralDepth is 0 or 10)
            {
                var ruin=Root("The princess’s playroom",0);
                var oldHorse=Playroom(false);
                var past=Root("Before bedtime",1);
                var newHorse=Playroom(true);
                past.gameObject.SetActive(false);
                var horse=new Vector3(-.89f,.61f,1.4f);
                var chair=new Vector3(.97f,.77f,1.93f);
                Enter(ruin,new(0,1.52f,-2.74f),new(0,1.13f,2),.82f,"The Forsaken Abbey   ·   The Princess’s Playroom");
                float swing=-1;
                atmosphere+=dt=>{
                    if(swing<0)return;
                    swing+=dt;
                    float angle=10*Sin(swing*3.27f)*Exp(-swing*.32f);
                    oldHorse.localRotation=newHorse.localRotation=Quaternion.Euler(0,-44,0)*Quaternion.AngleAxis(angle,Vector3.right);
                };
                Act("Rock the horse",horse,null,2.45f);
                Scene(1.82f,"Wood creaks.",()=>{swing=0;Sound("WorldFoley/OakHinge1",.22f,-.24f,1.36f);});
                Scene(4.85f,null,()=>Sound("Moss/VeilGather",.29f),t=>ChangeRoom(past,horse,t/4.85f,false));
                Scene(2.3f,"A child laughs in the next room.",()=>Sound("PlayroomLaugh",.54f,.28f));
                Say("Father","Come along, little one. It’s getting late.",3.56f,"Bedtime",-.42f);
                Say("Daughter","One more minute, Father?",2.67f,"JustAMinute",.27f);
                Act("Examine the little chair",chair,null,2.42f);
                Vector3 from=default;
                Quaternion gaze=default;
                Scene(1.75f,null,()=>{
                    directing=true;from=lens.transform.localPosition;gaze=lens.transform.localRotation;
                },t=>{
                    float u=SmoothStep(0,1,t/1.75f);
                    var eye=Vector3.Lerp(from,new(.48f,1.09f,.24f),u);
                    Look(eye,eye+Quaternion.Slerp(gaze,Quaternion.LookRotation(chair-eye),u)*Vector3.forward);
                    Pose();
                });
                Film("KingsGriefWhisper","Years after his daughter died, the King heard her through a Chapel pipe. He answered and stayed for years.");
                Scene(1.23f,null,()=>swing=0);
                Scene(5.35f,null,null,t=>ChangeRoom(ruin,chair,t/5.35f,true));
                Scene(3.24f,null,()=>{directing=false;swing=4;bed.volume=0;});
                Act("Leave the playroom",horse,null,5);
            }
            if(funeralDepth is 0 or 11)
            {
                var oratory=Root("Private oratory",2);
                Room(true,false);
                Prop("FuneralBier",new(0,0,3.4f));
                foreach(int side in new[]{-1,1}){
                    At("Guard",side*2.1f,0,2.93f,180);
                    Taper(new(side*.87f,0,1.93f),2.42f,true);
                    Taper(new(side*1.16f,0,2.08f),1.92f);
                }
                var lectern=new Vector3(0,.95f,1.68f);
                Box(wood,lectern-Vector3.up*.06f,new(1,.12f,.69f));
                Disc(iron,new(0,.444f,1.68f),.132f,.89f);
                Disc(brass,new(0,.04f,1.68f),.39f,.08f);
                var order=Sheet(lectern+Vector3.up*.009f,4);
                Type("BY ROYAL SEAL",new(0,.004f,.159f),.35f,Russet,order);
                Type("Call each prisoner",new(0,.004f,.065f),.35f,Sepia,order,true,FontStyle.Italic);
                Type("by their full name.",new(0,.004f,.014f),.35f,Sepia,order,true,FontStyle.Italic);
                Disc(red,new(0,.016f,-.126f),.057f,.024f,order);
                Enter(oratory,new(0,1.57f,-1.49f),lectern,1.03f,"The Hollow Chapel   ·   The royal oratory");
                Act("Inspect the royal order",lectern);
                Film("ReversedRite","The court forced living prisoners to answer their names. Each stolen voice let the King hear his daughter again.");
                Act("Leave the order on the lectern",lectern,"The seal is broken. The order remains.",4);
            }
            if(funeralDepth is 0 or 12)
            {
                var crypt=Root("Beneath the altar",3);
                Room(false,false);
                var roll=BurialRoll();
                Enter(crypt,new(-.22f,1.57f,-1.48f),new(0,1.1f,2.44f),2.11f,"The Black Sanctum   ·   Beneath the altar");
                Act("Trace the pipes",new(0,1,2.65f),"Iron pipes run from the altar to the prison cells.");
                Scene(3.14f,"One branch is marked XVII. A burial roll lies beside it.",()=>Sound("ChannelChapel",.27f));
                Act("Read the burial roll",roll.localPosition,"Cell XVII   ·   No name entered.");
                Say("Eleanor","Everyone deserves a name.",3.74f,"ChannelEleanor",.22f);
                Act("Unfold Eleanor’s note",roll.localPosition);
                Scene(5.6f,"Cell XVII. No name entered. Where can I find the clerk who signed this?   — Eleanor");
                Scene(4.45f,"Transfer slip   ·   Matthias Grey, Cell XVII. You recognise the clerk’s hand.");
                Act("Restore Matthias’s name",roll.localPosition);
                Scene(4.5f,"Matthias Grey",()=>{roll.Find("Restored name").gameObject.SetActive(true);Sound("RuskWrite",.6f);});
            }
            stage=parent;
        }

        Transform Playroom(bool living)
        {
            Room(false,false);
            foreach(var light in stage.GetComponentsInChildren<Light>()){
                light.intensity*=living?1.18f:.4f;
                if(!living)light.color=Ice;
            }
            var teal=Pigment(living?"24515b":"292f35");
            var rug=Pigment(living?"842535":"483134");
            var border=living?brass:wood;
            Box(rug,new(0,.012f,.84f),new(4.28f,.02f,4.72f));
            foreach(int s in new[]{-1,1}){
                Box(border,new(2*s,.025f,.84f),new(.035f,.003f,4.54f));
                Box(border,new(0,.025f,.84f+s*2.19f),new(4.1f,.003f,.035f));
                for(int i=0;i<10;i++)Box(border,new(1.89f*s,.026f,-1+i*.41f),new(.09f,.004f,.09f)).localRotation=Quaternion.Euler(0,45,0);
            }
            for(int i=-2;i<=2;i++){
                float x=i*1.48f;
                Box(teal,new(x,1.49f,4.24f),new(1.47f,2.98f,.07f));
                Box(wood,new(x,.44f,4.16f),new(1.48f,.88f,.1f));
                Box(border,new(x,.9f,4.08f),new(1.48f,.045f,.085f));
                Box(border,new(x-.72f,1.52f,4.16f),new(.034f,2.92f,.04f));
            }
            var frame=New("Father and daughter");
            frame.localPosition=new(0,1.87f,4.07f);
            frame.localRotation=Quaternion.Euler(0,0,living?0:-6);
            Box(wood,Vector3.zero,new(1.18f,1.71f,.093f),frame);
            Box(border,new(0,0,-.053f),new(1.12f,1.65f,.022f),frame);
            var paint=Own(new Material(Shader.Find("Dungeon/ToonLit")));
            paint.SetTexture("_BaseMap",Resources.Load<Texture2D>("Memories/Family"));
            paint.SetFloat("_OutlineWidth",0);
            paint.SetColor("_SpecColor",Color.black);
            Shape(PrimitiveType.Quad,paint,new(0,0,-.069f),new(1.04f,1.56f,1),frame);
            Lamp(new(-.63f,2.24f,2.72f),living?Honey:Ice,living?4.1f:1.7f,3.7f);
            Pipe(new(2.29f,1.47f,3.41f));
            var seat=Prop("CeremonialChair",new(.97f,.026f,1.93f),198);
            var toy=Prop("RockingHorse",new(-.89f,.026f,1.4f),-44);
            var house=New("Dollhouse");
            house.localPosition=new(-1.68f,.03f,3.04f);
            Box(wood,new(0,.44f,0),new(1.09f,.88f,.49f),house);
            foreach(int s in new[]{-1,1}){
                Box(rug,new(.28f*s,1.06f,0),new(.78f,.075f,.63f),house).localRotation=Quaternion.Euler(0,0,-36*s);
                foreach(float y in new[]{.28f,.66f})Box(living?ivory:iron,new(.29f*s,y,-.251f),new(.15f,.21f,.02f),house);
            }
            Box(teal,new(0,.21f,-.258f),new(.18f,.41f,.02f),house);
            for(int j=0;j<7;j++)Box(j%2==0?teal:rug,new(-.09f+.135f*j,.101f,.98f+.16f*Sin(j*4)),Vector3.one*.15f).localRotation=Quaternion.Euler(0,j*32,0);
            if(!living){
                Detail(stage,"Rubble",-1.4f,0,2.6f,20,.66f);
                Detail(stage,"Rubble",1.65f,0,2.73f,88,.57f);
                Detail(stage,"CornerWeb",-3.94f,2.78f,3.81f,180,.93f);
            }else{
                Taper(new(1.68f,.03f,2.46f),1.68f,true);
                Lamp(new(-2.12f,2.44f,.54f),Honey,4.6f,6);
            }
            return toy;
        }

        Transform BurialRoll()
        {
            var rack=At("Table",3.45f,0,1.23f,90,.72f);
            var bounds=rack.GetComponentInChildren<MeshRenderer>().bounds;
            foreach(var part in rack.GetComponentsInChildren<MeshRenderer>())bounds.Encapsulate(part.bounds);
            float top=bounds.max.y-stage.position.y;
            for(int i=0;i<6;i++)Taper(new(3.61f,top,.68f+i*.22f),.8f+.19f*(i%3));
            var roll=Sheet(new(3.18f,top+.027f,1.23f),0);
            Type("BURIAL ROLL",new(0,.004f,.162f),.34f,Russet,roll);
            Type("Prisoner     XVII",new(0,.004f,.058f),.35f,Sepia,roll,true,FontStyle.Italic);
            Type("Name",new(-.128f,.004f,-.063f),.096f,Sepia,roll);
            Box(wine,new(.065f,.003f,-.102f),new(.26f,.001f,.002f),roll);
            var name=Type("Matthias Grey",new(.065f,.006f,-.063f),.249f,Sepia,roll,true,FontStyle.Italic);
            name.name="Restored name";name.gameObject.SetActive(false);
            roll.localRotation=Quaternion.Euler(0,90,0);
            var fittings=New("The King's conduits");
            for(int i=-1;i<=1;i++)
            {
                float x=i*.31f;
                var joint=new Vector3(x,.67f,2.84f);
                Rod(iron,joint,new(x,.67f,3.75f),.103f,fittings);
                Rod(iron,joint,new(x,.29f,2.84f),.103f,fittings);
                Orb(iron,joint,Vector3.one*.212f,fittings);
                foreach(float z in new[]{2.95f,3.38f})
                    Rod(brass,new(x,.67f,z),new(x,.67f,z+.056f),.124f,fittings);
            }
            for(int i=-1;i<=1;i++){
                Rod(iron,new(.31f*i,.67f,3.75f),new(.31f*i,3,3.75f),.103f,fittings);
                Disc(brass,new(.31f*i,1.78f,3.75f),.131f,.076f,fittings);
            }
            Lamp(new(0,1.73f,2.02f),Ice,2,3);
            return roll;
        }
    }
}
