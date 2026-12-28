using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class GearPanel
    {
        bool showStock;
        void Plate(Ingredient kind,float x,float y,int size)
        {
            Badge(kind switch {
                Ingredient.Iron=>PilgrimIcon.Iron,
                Ingredient.Coal=>PilgrimIcon.Charcoal,
                Ingredient.Steel=>PilgrimIcon.Steel,
                Ingredient.Stone=>PilgrimIcon.Whetstone,
                Ingredient.Ember=>PilgrimIcon.Ember,
                Ingredient.Frost=>PilgrimIcon.Frost,
                Ingredient.Blood=>PilgrimIcon.Bloodstone,
                Ingredient.Ward=>PilgrimIcon.Guardian,
                Ingredient.Ash=>PilgrimIcon.Ash,
                Ingredient.Dust=>PilgrimIcon.SilverDust,
                Ingredient.Essence=>PilgrimIcon.Essence,
                Ingredient.Venom=>PilgrimIcon.Venom,
                Ingredient.Sapphire=>PilgrimIcon.Sapphire,
                Ingredient.Glowcap=>PilgrimIcon.Glowcap,
                Ingredient.Hardwood=>PilgrimIcon.Hardwood,
                Ingredient.Sinew=>PilgrimIcon.Sinew,
                _=>throw new System.ArgumentOutOfRangeException(nameof(kind))
            },x,y,size);
        }

        Ingredient focusMaterial;
        int recipeIndex;
        string findRecipe;
        void OpenStock()
        {
            showStock=true;
            replaceTonic=false;
            confirm=false;
            Redraw();
        }

        void StockButton()
        {
            Button("Materials",1101,44,229,48,OpenStock);
            Badge(PilgrimIcon.Ingots,1111,46,42);
            long carried=items.pouch.Total;
            Centre(carried>0?"Materials  ·  "+carried:"Materials",1154,44,174,48,22,Gold,true);
        }

        void Materials()
        {
            Badge(PilgrimIcon.Ingots,76,30,70);
            Type("Materials",164,23,383,82,48,Ivory,true);
            Type("Stored   "+ledger.stock.Total,531,39,259,57,24,Sea,true,TextAnchor.MiddleRight);
            Type("Carried   "+items.pouch.Total,796,39,259,57,24,Gold,true,TextAnchor.MiddleRight);
            Command("Back",1101,44,229,()=>{showStock=false;Redraw();},true);
            Command("Close   [Esc]",1352,44,180,bag.Close);

            for(int side=0;side<2;side++)
            {
                int x=66+478*side;
                Frame(x,121,460,681);
                Type(side==0?"Raw materials":"Reagents",x+23,138,247,54,27,Ivory,true);
                Centre("Stored",x+274,144,84,43,19,Sea);
                Centre("Carried",x+358,144,84,43,19,Gold);
                Rule(x+22,202,416);
                for(int i=0;i<8;i++)
                {
                    var kind=i==7?(side==0?Ingredient.Hardwood:Ingredient.Sinew):
                        i==6?(side==0?Ingredient.Sapphire:Ingredient.Glowcap):(Ingredient)(i+side*6);
                    int y=213+72*i;
                    bool active=kind==focusMaterial;
                    int stored=ledger.stock[kind],carried=items.pouch[kind];
                    Button("Inspect "+kind,x+17,y,426,66,()=>{
                        focusMaterial=kind;
                        recipeIndex=0;
                        Redraw();
                    },false,active);
                    if(active)Box(x+17,y,5,66,Gold);
                    Plate(kind,x+27,y+5,56);
                    Type(Recipes.Name(kind),x+94,y,184,66,23,!active && stored==0 && carried==0?Muted:Ivory,true);
                    Box(x+358,y+17,1.5f,39,Line);
                    void Quantity(int n,int column,Color c)
                    {
                        Centre(n==0?"—":n.ToString(),x+274+84*column,y,84,66,n>99999?16:25,n==0?C(133,148,148):c,true);
                    }
                    Quantity(stored,0,Sea);
                    Quantity(carried,1,Gold);
                }
            }
            MaterialDetails();
            Box(66,816,1467,61,C(4,10,13,219));
            Centre(bag.Home?"Select a material to see its uses. The workbench and forge draw from Sanctuary storage.":
                "Only stored materials are safe. Walk back to Sanctuary or use your recall gem to secure what you carry.",
                85,819,1430,52,22,Gold);
        }

        // Read the actual costs so the field guide stays in sync with the stations.
        void MaterialDetails()
        {
            Frame(1022,121,511,681);
            Plate(focusMaterial,1052,147,85);
            Type(Recipes.Name(focusMaterial),1158,143,343,49,32,Ivory,true);
            Type("Stored   "+ledger.stock[focusMaterial],1158,193,167,36,20,Sea);
            Type("Carried   "+items.pouch[focusMaterial],1331,193,174,36,20,Gold);
            Type(Recipes.Source(focusMaterial),1054,245,448,73,23,Ivory);
            Rule(1054,333,446);

            var uses=new System.Collections.Generic.List<(string name,Portion[] cost,string station,bool locked)>();
            void Add(string name,Portion[] cost,string station,bool locked=false)
            {
                if(System.Array.Exists(cost,p=>p.kind==focusMaterial))
                    uses.Add((name,cost,station,locked));
            }
            if(Campaign.Run.Bound)
            {
                if(!ledger.reinforced)Add("Iron hinges",CampaignInventory.Hinges,"Stash");
                foreach(var formula in Alchemy.Book)if(formula.Known)Add(formula.name,formula.mix.cost,"Alchemy",!ledger.mill);
            }
            foreach(var p in Recipes.Bench)
                Add(p.Name+(p.product.count>1?" × "+p.product.count:""),p.cost,"Workbench",p.precision && !ledger.orra);
            foreach(var job in Bowcraft.Jobs)Add(job.title,job.cost,"Bowcraft");
            Add("Temper",Recipes.Cost(SmithJob.Temper,0),"Forge",!Campaign.Run.smith);
            Add("Masterwork",Recipes.Cost(SmithJob.Temper,1),"Forge",!Campaign.Run.smith);
            for(var job=SmithJob.Cinder;job<=SmithJob.Reprisal;job++)
                Add(Treatment(job),Recipes.Cost(job,0),"Altar",!ledger.enchanting);
            foreach(var key in new[]{"Briarheart","Winterbell","Sunspire","Stormcall"})
            {
                var staff=GearBook.Lookup(key);
                if(!staff)continue;
                Add("Bind "+key,Recipes.StaffCost(staff,0),"Altar",!ledger.enchanting);
                Add("Attune "+key,Recipes.StaffCost(staff,1),"Altar",!ledger.enchanting);
            }
            if(findRecipe!=null)
            {
                recipeIndex=uses.FindIndex(r=>r.name==findRecipe);
                findRecipe=null;
            }
            if(uses.Count==0)return;
            recipeIndex=Mathf.Clamp(recipeIndex,0,uses.Count-1);
            var use=uses[recipeIndex];
            Type("Used in",1054,353,180,46,27,Ivory,true);
            int count=uses.Count;
            if(count>1)
            {
                Command("<",1290,352,52,()=>{recipeIndex=(recipeIndex+count-1)%count;Redraw();});
                Command(">",1448,352,52,()=>{recipeIndex=(recipeIndex+1)%count;Redraw();});
            }
            Centre((recipeIndex+1)+" / "+count,1343,352,104,48,21,Muted);
            Type(use.name,1054,412,300,50,28,Gold,true);
            Type(use.station,1354,414,146,48,20,Muted,false,TextAnchor.MiddleRight);
            Type("Ingredient",1054,470,212,36,19,Muted);
            Type("Stored / needed",1278,470,222,36,19,Muted,false,TextAnchor.MiddleRight);
            for(int i=0;i<use.cost.Length;i++)
            {
                var part=use.cost[i];
                int stock=ledger.stock[part.kind],y=511+i*56;
                Plate(part.kind,1050,y+2,48);
                Type(part.Name,1110,y,218,52,21,part.kind==focusMaterial?Gold:Ivory);
                Type(stock+"  /  "+part.count,1328,y,172,52,22,stock>=part.count?Sea:Copper,
                    false,TextAnchor.MiddleRight);
            }
            Rule(1054,695,446);
            // Carried ingredients help plan the trip, but only the stored ones can be spent.
            string status;
            Color color=Gold;
            if(use.locked)
                status=use.station switch {
                    "Altar"=>"Restore the enchanting altar to use this recipe.",
                    "Forge"=>"Restore the forge to use this recipe.",
                    "Alchemy"=>"Fit the mortar at the alchemy table.",
                    _=>"Restore the scales to unlock this recipe." };
            else if(ledger.stock.Has(use.cost))
            {
                status="All ingredients in storage.";
                color=Sea;
            }
            else
            {
                string missing="";
                foreach(var p in use.cost)
                {
                    int needed=p.count-ledger.stock[p.kind];
                    if(needed>items.pouch[p.kind])
                        missing+=(missing.Length>0?", ":"")+new Portion(p.kind,needed-items.pouch[p.kind]);
                }
                status=missing.Length==0?"Return to Sanctuary to secure the remaining ingredients.":"Still needed   ·   "+missing;
                if(missing.Length>0)color=Copper;
            }
            Centre(status,1050,705,455,77,21,color);
        }
    }
}
