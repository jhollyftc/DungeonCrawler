using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        Material window, seal, stone;
        static readonly Color Patina = new Color(.31f,.77f,.83f);
        static readonly Color Gold = new Color(1,.57f,.21f);

        void Cathedral(DungeonVisualizer dungeon)
        {
            layout=Application.isPlaying?Resources.Load<SanctuaryLayout>("SanctuaryLayout"):null;
            bool bound=Campaign.Run?.Bound??true;
            window = new Material(Resources.Load<Material>("Undercroft/RoseWindow"));
            PrepareNave();
            seal = new Material(Resources.Load<Shader>("SanctuaryGlass"));
            seal.SetFloat("_Seal",1);
            seal.SetFloat("_Lit",bound?1:0);
            stone = new Material(Resources.Load<Shader>("SanctuaryStone"));
            var pierFinish=Finish("Piers");
            var keeper=Finish("Lamplighter");
            // Arcade.py builds both spans at full scale. Each transverse arch carries
            // the two imposts shared with the adjoining aisle arches.
            const float spring = 5.81f, halfSpan = 4.5f, bay = 6, firstPier = 49.5f;
            var archFinish=Finish("Arcade");
            for(int j=0;j<4;j++)
                Artwork("HighRib",new Vector3(3,spring,firstPier+j*bay),j%2*180,1,archFinish);
            // Eight bays, a high nave under crossing ribs, narrow side aisles.
            Block("Cathedral pavement",new Vector3(3,-.11f,58.5f),new Vector3(15,.22f,24));
            Block("Roof",new Vector3(3,12.1f,58.5f),new Vector3(15,.2f,24));
            for (int i=-2;i<=2;i++)
            for (int j=0;j<8;j++)
            {
                var p = new Vector3(3+i*3,0,48+j*3);
                var floor=Place(kit.floorPrefabs[0],p+kit.floorOffset+kit.globalVisualOffset);
                if(pavement)Trace(floor,pavement);
                Place(kit.ceilingPrefabs[0],p+Vector3.up*12+kit.ceilingOffset+kit.globalVisualOffset);
            }

            for (int side=-1;side<=1;side+=2)
            {
                float x = 3+side*7.5f;
                float face = -90*side;
                PassageMasonry.Post(transform,art,x,Threshold,courses:4);
                PassageMasonry.Post(transform,art,x,70.5f,courses:4);
                for (int j=0;j<8;j++)
                for (int h=0;h<4;h++)
                {
                    float z = 48+3*j;
                    if (h==0 && (z==63 || (side==-1 && z==54))) continue;
                    string piece = "Wall_Basic_P";
                    if (h==0 && j%2==0 && !(side==1 && j==2)) piece = j==4?"Wall_Shrine_Generic_P":"Wall_Candles_04_P";
                    if (h==1 && j%2==1)
                    {
                        string motif = j==3?"Priest":j==5?"Knight":"Dragon";
                        piece = "Wall_StainedGlass_"+motif;
                        dungeon.windowSites.Add((transform.position+new Vector3(x-.39f*side,4.5f,z),Vector3.left*side,motif));
                        SkyLight(Lamp(new Vector3(x-.91f*side,4.3f,z),j==3?Gold:Patina,4.2f,7));
                    }
                    var tile=Put(piece,x,h*3+1.5f,z,face);
                    if(pavement && h==1 && j%2==1)Glaze(tile);
                    if (h==0) Block("Aisle",new Vector3(x,1.5f,z),new Vector3(.34f,3,3));
                }
                float end = side==1?70.5f:Threshold;
                for (int i=-2;i<=2;i++)
                for (int h=0;h<4;h++)
                {
                    if (side==-1 && i==0 && h==0) continue;
                    string wall = h==0 ? "Wall_Candles_02_P" : "Wall_Basic_P";
                    if(Mathf.Abs(i)==2 && h==1)HangBanner(3+i*3,end,side==1?180:0,true);
                    if(pavement && side==1 && i==0 && h==0)
                    {
                        Refuge();
                        continue;
                    }
                    var course=Put(wall,3+i*3,h*3+1.5f,end,side==1?180:0);
                    if(mural && side==-1 && Mathf.Abs(i)<2 && (h==1 || h==2))Trace(course,mural);
                    if (h==0) Block("Apse",new Vector3(3+i*3,1.5f,end),new Vector3(3,3,.36f));
                }
                float axis = 3+side*halfSpan;
                for (int j=0;j<4;j++)
                {
                    float z = firstPier+j*bay;
                    int variant=j+(side==1?1:0);
                    Artwork(variant%2==0?"Briar":"Tendril",new Vector3(axis,.005f,z),0,5.97f,pierFinish);
                    Block("Arcade",new Vector3(axis,3,z),new Vector3(1.57f,6,1.62f));
                    if(j<3)Artwork("AisleRib",new Vector3(axis,spring,z+bay*.5f),90*side,1,archFinish);
                    if(j==1 || j==3)SkyLight(Lamp(new Vector3(axis-side*1.64f,7.52f,z-.71f),j==1?Gold:Patina,3.5f,7.3f));
                    var ivy=Put("Ivy_Vines_02",x-.19f*side,3.84f,z-1.5f,face);
                    Furnish($"Ivy/{(side<0?"West":"East")} wall {j+1}",ivy.transform,optional:true);
                    if (j!=3 && !(j==0 && side==-1)) continue;
                    var heap=Put("Rubble_02",axis+side*.92f,.01f,z-.23f,j*57);
                    Furnish($"Ruins/{(side<0?"West":"East")} pier {j+1}",heap.transform,optional:true);
                }
                var statue=Artwork("Lamplighter",new Vector3(3+side*3.05f,.028f,68.12f),180+side*21,4.16f,keeper);
                if(side<0)statue.localScale=Vector3.Scale(statue.localScale,new Vector3(-1,1,1));
                Block("Watchman",new Vector3(3+side*3.05f,2,68.12f),new Vector3(1.68f,4.1f,1.5f));
                Lamp(new Vector3(3+side*2.16f,2.76f,67.26f),Gold,3.28f,5.5f);
                var wick=Lamp(new Vector3(3+side*2.26f,2.98f,67.78f),Gold,1.02f,1.54f);
                wick.gameObject.AddComponent<TorchFlicker>().SetBaseIntensity(wick.intensity);
                Lamp(new Vector3(3+side*3.37f,3.9f,69.08f),Patina,6,8);
                Furnish(side<0?"Shrine/West watchman":"Shrine/East watchman",statue,optional:true);
            }

            Put("Archway_magical_P",3,1.5f,Threshold,180);
            for(int i=-1;i<=1;i+=2)
                Block("Jamb",new Vector3(3+i*1.23f,1.5f,Threshold),new Vector3(.54f,3,.67f));
            ward = Block("Sanctuary threshold",new Vector3(3,1.5f,Threshold),new Vector3(3,3,.7f));
            Lamp(new Vector3(3,1.7f,45.45f),Patina,3.2f,5);
            Lamp(new Vector3(3,2.4f,49),Patina,3.7f,8);
            for (int j=0;j<2;j++)
            {
                float z = 52.5f+6*j;
                var pendant=Put("Chandelier_02",3,7.07f,z,j*36);
                SkyLight(Lamp(new Vector3(3,5.02f,z),Gold,4.1f,7.7f));
                Furnish($"Lighting/Chandelier {j+1}",pendant.transform,optional:true);
            }
            var masonry=Finish("AbbeySpring");
            var dry=Artwork("AbbeySpring",new Vector3(-4.26f,.025f,63),90,1,masonry).gameObject;
            dry.GetComponent<MeshRenderer>().sharedMaterials=new[]{masonry,art["Fountain_Wall_P"].GetComponent<MeshRenderer>().sharedMaterials[1]};
            if(Application.isPlaying)FountainFlow.Install(dry,91,false,true);
            var spout=Target("Cathedral spring",new Vector3(-3.52f,.91f,63),new Vector3(1.48f,1.82f,1.76f),
                CampaignAction.Kind.Fixture);
            Socket(spout,RepairPart.Wheel,new Vector3(-3.806f,.952f,63.587f),90,.96f,dry.GetComponent<FountainFlow>());
            Lamp(new Vector3(-2.94f,1.82f,63),Patina,2,5);
            Furnish("Furnishings/Dry spring",dry.transform);
            var rose=Artwork("SanctuaryRose",new Vector3(3,7.14f,69.36f),180,6.99f,window);
            rose.name="Rose of the forgotten";
            dungeon.windowSites.Add((transform.position+new Vector3(3,7.1f,69.08f),Vector3.back,"Dragon"));
            SkyLight(Lamp(new Vector3(3,7.2f,68.55f),Patina,11,10));
            BuildVault();

            ChapelRooms();
            Ruins();
            // The chest is part of the refuge, outside the generated treasure
            // population. It has a real moving lid but never rolls a mimic or loot.
            var box=Place(art.strongbox,new Vector3(.12f,.04f,59.44f),0,true);
            box.name="Sanctuary stash";
            box.transform.rotation=Quaternion.AngleAxis(112,Vector3.up)*box.transform.rotation;
            box.transform.localScale*=1.55f;
            var hinge=box.GetComponent<ChestHinge>();
            hinge.Stash=true;
            hinge.treasure=false;
            if(Application.isPlaying)
            {
                cacheBands=Artwork("CacheBands",box.transform.localPosition,112,1.55f,Inlay).gameObject;
                cacheBands.SetActive(Campaign.Run?.gear?.reinforced==true);
            }
            Lamp(new Vector3(.94f,1.49f,58.86f),Gold,1.89f,3.6f);
            Furnish("Furnishings/Storage chest",box.transform);
            var shrineMaterial=Finish("Reliquary");
            var body=Artwork("Reliquary",new Vector3(3,.025f,ShrineZ),180,3.26f,shrineMaterial);
            Target("Shrine of binding",new Vector3(3,1.54f,ShrineZ-.05f),new Vector3(2.28f,3.08f,1.14f),CampaignAction.Kind.Bind);
            // The shrine mount carries the stone, the two walkable courses and the
            // altar as one assembly. The layout raises its origin to the upper landing.
            if(Application.isPlaying)
            {
                Place(Resources.Load<GameObject>("Memories/Chancel"),new Vector3(3,0,ShrineZ));
                Block("Lower course",new Vector3(3,-.27f,ShrineZ-.92f),new Vector3(4.32f,.18f,7.2f));
                Block("Chancel landing",new Vector3(3,-.09f,ShrineZ-.92f),new Vector3(3.6f,.18f,6.4f));
                Target("Funeral altar",new Vector3(3,.638f,ShrineZ-2.89f),new Vector3(2.12f,1.276f,1.10f),CampaignAction.Kind.Bind);
            }
            // The circular plinth at the foot of the sculpture is solid.
            var disc=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name="Shrine steps";
            disc.transform.SetParent(transform,false);
            disc.transform.localPosition=new Vector3(3,.34f,ShrineZ);
            disc.transform.localScale=new Vector3(3.07f,.34f,3.07f);
            disc.GetComponent<MeshRenderer>().enabled=false;
            disc.GetComponent<CapsuleCollider>().enabled=false;
            var hit=disc.AddComponent<MeshCollider>();
            hit.sharedMesh=disc.GetComponent<MeshFilter>().sharedMesh;
            disc.AddComponent<CampaignAction>().kind=CampaignAction.Kind.Bind;
            shrine=body.gameObject.AddComponent<BindingShrine>();
            if(Application.isPlaying){
                shrine.Build(shrineMaterial,bound);
                BindingShrine.Orbit(transform,new Vector3(3,.16f,63.9f));
            }
            warmth=Lamp(new Vector3(3,1.73f,ShrineZ-1.18f),Patina,bound?4:1.35f,6.25f);
            shrineMount=Furnish("Shrine/Binding stone",body,new Vector3(3,0,ShrineZ));
            Lamp(new Vector3(3,2.4f,61.77f),Patina,2.34f,6);

            Put("Archway_Stone_Doorway_P",10.5f,1.5f,63,90);
            wayUp=Lamp(new Vector3(11.8f,2.28f,63),Patina,2.3f,4.8f);
            wayUp.enabled=bound;
            if(layout)layout.AddProps(transform);
            if(pavement)DressNave();
        }

        void Disc(string label,Vector3 at,float size,Quaternion rotation,Material surface)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            disc.name = label;
            disc.transform.SetParent(transform,false);
            disc.transform.localPosition = at;
            disc.transform.localRotation = rotation;
            disc.transform.localScale = Vector3.one*size;
            disc.GetComponent<Collider>().enabled = false;
            var renderer = disc.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
