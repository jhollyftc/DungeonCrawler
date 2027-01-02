using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        internal Transform BowBench {get;private set;}
        void Ruins()
        {
            BuildEnchantingAltar();
            // Mount the die on the balance pivot, in the same group as the desk.
            var writingDesk=Put("StudyDesk_Prefab",-1.52f,.045f,57.98f,92);
            writingDesk.transform.localScale*=.9f;
            var scales=Target("Assayer’s scales",new Vector3(-1.52f,.76f,57.98f),new Vector3(1.09f,1.48f,2.11f),CampaignAction.Kind.Fixture);
            var basePoint=new Vector3(-1.4f,.963f,58.68f);
            var balance=Artwork("Balance",basePoint,94,.79f,Inlay);
            Socket(scales,RepairPart.Signet,basePoint+Quaternion.Euler(0,94,0)*new Vector3(0,.482f,.052f),
                94,.46f,balance:balance.GetComponentInChildren<MeshFilter>());
            Lamp(new Vector3(-.88f,1.68f,57.77f),Gold,1.92f,4.4f);
            Put("Candle_Single_03",-1.35f,.98f,57.27f);
            Furnish("Workshops/Assayer’s desk",writingDesk.transform);
            var tableFinishes=art["AlchemyTable"].GetComponent<MeshRenderer>().sharedMaterials;
            var bench=Artwork("ApothecaryDesk",new Vector3(-3.39f,.045f,52.55f),90,.88f,tableFinishes[0]);
            bench.GetComponentInChildren<MeshRenderer>().sharedMaterials=tableFinishes;
            var tableAction=Target("Alchemy table",new Vector3(-3.39f,.81f,52.55f),new Vector3(1.43f,1.62f,2.57f),
                CampaignAction.Kind.Fixture);
            Socket(tableAction,RepairPart.Mortar,new Vector3(-3.284f,1.157f,52.75f),85,1.08f);
            Lamp(new Vector3(-2.28f,2.08f,52.52f),Patina,2.49f,4.97f);
            Furnish("Workshops/Alchemy table",bench);
            // The layout moves these assemblies into the west workshops. Keep
            // the forge effects in the furnace group and the hammer with the anvil.
            var iron=new Vector3(6.14f,.035f,52.31f);
            var metalwork=Artwork("Iron",iron,-74,1.13f,Finish("Iron"));
            var anvil=Target("Forge",iron+Vector3.up*.56f,new Vector3(1,1.12f,1.13f),CampaignAction.Kind.Fixture);
            Socket(anvil,RepairPart.Hammer,iron+Quaternion.Euler(0,-74,0)*new Vector3(-.2f,1.065f,0),-74,.82f);
            anvil.transform.localRotation=Quaternion.Euler(0,16,0);
            Smithy=anvil.gameObject.AddComponent<ForgeStation>();
            Furnish("Workshops/Anvil",metalwork);

            var kiln=new Vector3(8.97f,.044f,52.38f);
            var masonry=Finish("Kiln");
            var furnace=Artwork("Kiln",kiln,-90,3.19f,masonry);
            Block("Furnace",kiln+Vector3.up*1.29f,new Vector3(2.13f,2.58f,3.10f));
            var bed=kiln+new Vector3(-.235f,.69f,.488f);
            if(Application.isPlaying)
                Smithy.SetHearth(transform,Lamp(bed+new Vector3(-.47f,.35f,0),new Color(1,.39f,.09f),0,4.55f),bed,masonry);
            Lamp(new Vector3(7.13f,2.53f,52.06f),Patina,1.85f,4.9f);
            Furnish("Workshops/Forge",furnace);

            var table=new Vector3(5.96f,.035f,47.58f);
            // Keep the work surface close to the writing desk and the reach box inside the bench.
            const float width = 1.62f;
            BowBench=Artwork("Bench",table,0,width,Finish("Bench"));
            Target("Smith’s workbench",table+Vector3.up*.44f*width,
                new Vector3(.99f,.88f,.66f)*width,CampaignAction.Kind.Bench);
            Lamp(new Vector3(5.74f,2.18f,49.24f),Gold,2.31f,4.35f);
            Furnish("Workshops/Smith’s workbench",BowBench);
            var vat=new Vector3(5.6f,.034f,54.32f);
            var basin=Artwork("Quench",vat,0,1.85f,Finish("Quench"));
            Block("Quench trough",vat+Vector3.up*.405f,new Vector3(1.85f,.81f,.91f));
            Furnish("Workshops/Quench trough",basin);
            Smithy.SetTools(furnace,metalwork,basin);
            Lamp(new Vector3(8.19f,2.55f,57.42f),Gold,2.32f,4.7f);
            Debris();
            Understory();
        }

        void Understory()
        {
            var leaf=Finish("Garden");
            var rng=new System.Random(778);
            string[] species={"Sedge","Grass","Bracken","Shoot","Sprig"};
            int plantIndex=0;
            void Plant(string kind,Vector3 at,float yaw,float size)
            {
                var t=Artwork(kind,at,yaw,size,leaf);
                // Sprig was authored as a hanging spray. Root the narrow end in the joints.
                if(kind=="Sprig")t.localRotation*=Quaternion.Euler(0,0,180);
                var r=t.GetComponentInChildren<MeshRenderer>();
                t.position+=Vector3.up*(transform.position.y-r.bounds.min.y-size*(kind=="Shoot"?.075f:.037f));
                Furnish($"Garden/{kind} {++plantIndex:00}",t,new Vector3(at.x,0,at.z),true);
            }
            float Roll()=>(float)rng.NextDouble();
            for(int s=-1;s<=1;s+=2)
            {
                for(int i=0;i<4;i++)
                {
                    float x=3+4.5f*s,z=49.5f+6*i;
                    if(s==1 && (i==2 || i==1))continue;
                    Plant("Bracken",new Vector3(x-s*.72f,.012f,z-.78f),145+s*21,1.28f);
                    for(int j=0;j<4;j++)
                    {
                        float u=Roll()*1.6f-.8f;
                        Plant(species[rng.Next(species.Length)],new Vector3(x-s*(.83f+Roll()*.6f),.02f,z+u),Roll()*360,.45f+Roll()*.57f);
                    }
                    var curtain=Artwork("Ivy",new Vector3(x,5.61f,z-.91f),172,2.1f,leaf);
                    Furnish($"Ivy/{(s<0?"West":"East")} pillar {i+1}",curtain,optional:true);
                }
                for(int j=0;j<5;j++)
                    Plant(j==2?"Bracken":species[j],new Vector3(3+s*(1.41f+Roll()*.78f),.01f,64.75f+.85f*j),166+s*25,1.14f);
                // Run the denser growth around the wall feet, away from the nave and workshops.
                foreach(float z in new[]{54.8f,60.15f,66.8f,69.05f})
                {
                    float x=3+s*6.48f;
                    Plant("Bracken",new Vector3(x,0,z),Roll()*360,1.28f);
                    for(int j=0;j<4;j++){
                        float a=j*1.57f+Roll()*.65f;
                        var at=new Vector3(x+.46f*Mathf.Cos(a),0,z+.64f*Mathf.Sin(a));
                        Plant(species[rng.Next(5)],at,Roll()*360,.48f+.51f*Roll());
                    }
                }
            }
        }

        void Debris()
        {
            var pier=Put("Pillar_Broken_P",-.46f,.05f,50.77f,24);
            pier.transform.localScale*=.65f;
            Furnish("Ruins/Fallen column",pier.transform,optional:true);
            var west=Put("Rubble_02",-.15f,.02f,51.54f,140).transform;
            west.localScale*=.79f;
            Furnish("Ruins/West rubble",west,optional:true);
            var east=Put("Rubble_02",9.89f,.036f,56.41f,21).transform;
            east.localScale*=.64f;
            Furnish("Ruins/East rubble",east,optional:true);
            Furnish("Ivy/Rose window left",Put("Ivy_Vines_01",1.44f,9.47f,68.93f,180).transform,optional:true);
            Furnish("Ivy/Rose window right",Put("Ivy_Vines_02",5.49f,8.56f,68.95f,180).transform,optional:true);
        }
    }
}
