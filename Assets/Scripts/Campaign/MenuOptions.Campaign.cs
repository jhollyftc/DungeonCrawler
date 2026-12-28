using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    internal sealed partial class MenuOptions
    {
        RectTransform campaign,preview;
        Text location, heading;
        Button resumeStory, beginStory, practice;
        bool replacing;

        internal void SetupCampaign(MainMenuController menu)
        {
            campaign = Panel(home.parent, "Campaign", 556);
            heading = Label(campaign, "C A M P A I G N", 0, 211, 570, 39, ivory);
            Rule(campaign, 157);
            location = Label(campaign, "", 0, 102, 588, 23, jade);
            void StartGame(bool resume)
            {
                if (!Campaign.Begin(resume))
                {
                    location.text = "Could not open the campaign save";
                    return;
                }
                campaign.gameObject.SetActive(false);
                menu.OnPlayPressed();
            }
            resumeStory = Action(campaign, "CONTINUE", 0, 30, 470, () => StartGame(true));
            beginStory = Action(campaign, "NEW GAME", 0, -44, 470, () =>
            {
                if (replacing || Campaign.Load() == null) { StartGame(false); return; }
                replacing = true;
                heading.text = "NEW GAME";
                location.text = "Replace your saved campaign?";
                resumeStory.gameObject.SetActive(false);
                practice.gameObject.SetActive(false);
                beginStory.GetComponent<Text>().text = "REPLACE SAVE";
            });
            SetupPreview(menu);
            Rule(campaign, -166);
            Action(campaign, "B A C K", 0, -219, 310, Back);
        }

        void SetupPreview(MainMenuController menu)
        {
            int depth=2;
            preview=Panel(home.parent,"Test dungeon",658);
            Label(preview,"TEST DUNGEON",0,281,560,37,ivory);
            Label(preview,"F11   Next region     ·     PgUp / PgDn   Depth",0,241,586,22,jade);
            Rule(preview,216);
            var number=Label(preview,"Depth",0,164,285,33,ivory);
            var name=Label(preview,"Title",0,104,570,31,ivory);
            var chapter=Label(preview,"Chapter",0,61,570,23,gold);
            var regions=Label(preview,"Regions",0,-7,582,23,jade);
            Label(preview,"Seed",-206,-88,106,24,gold);
            var box=Tint(Rect(preview,"Seed value",-40,-88,206,52),new Color32(24,37,38,255));
            var entry=box.gameObject.AddComponent<InputField>();
            entry.targetGraphic=box;
            entry.textComponent=Label(box.transform,"",0,0,195,25,ivory);
            entry.contentType=InputField.ContentType.IntegerNumber;
            entry.characterLimit=11;
            entry.text=Random.Range(100000,999999).ToString();
            var enter=Action(preview,"ENTER DUNGEON",0,-174,490,()=>
            {
                if(!int.TryParse(entry.text,out int seed))return;
                Campaign.Leave();
                preview.gameObject.SetActive(false);
                menu.Launch(depth,seed);
            });
            void Refresh(int step)
            {
                depth=(depth-1+step+DepthAtlas.Finale)%DepthAtlas.Finale+1;
                var atlas=DepthAtlas.Current;
                var d=atlas.At(depth);
                number.text=$"Depth {depth:00}   /   {DepthAtlas.Finale}";
                name.text=d.title;
                chapter.text=atlas.For(d).title+(atlas.Playable(depth)?"":"   ·   Preview");
                enter.interactable=int.TryParse(entry.text,out int seed);
                if(!enter.interactable){regions.text="Enter a valid whole number for the seed";return;}
                var picks=DungeonGenerator.DrawRegions(d.count,d.regions.FindAll(r=>r.definition && r.weight>0 && r.minDepth<=depth),
                    new System.Random(seed ^ RegionField.SeedSalt));
                string row="";
                for(int i=0;i<picks.Count;i++)
                    row+=(i==0?"":i==2?"\n":"   ·   ")+picks[i].Definition.Label;
                regions.text=picks.Count==0?"Prison baseline   ·   No local regions":row;
            }
            entry.onValueChanged.AddListener(_=>Refresh(0));
            Action(preview,"−",-211,164,112,()=>Refresh(-1)).GetComponent<Text>().fontSize=40;
            Action(preview,"+",211,164,112,()=>Refresh(1)).GetComponent<Text>().fontSize=40;
            Action(preview,"REROLL",172,-88,202,()=>entry.text=Random.Range(100000,999999).ToString());
            Rule(preview,-221);
            Action(preview,"B A C K",0,-268,310,Back);
            practice=Action(campaign,"TEST DUNGEON",0,-118,470,()=>
            {
                campaign.gameObject.SetActive(false);
                preview.gameObject.SetActive(true);
                Refresh(0);
                enter.Select();
            });
        }

        internal void ShowCampaign()
        {
            var saved = Campaign.Load();
            home.gameObject.SetActive(false);
            campaign.gameObject.SetActive(true);
            replacing = false;
            heading.text = "C A M P A I G N";
            location.text = saved == null ? "The Forgotten Prison" : "Checkpoint   ·   " + saved.Place;
            beginStory.GetComponent<Text>().text = "NEW GAME";
            beginStory.interactable=!Campaign.LaterSave;
            if(Campaign.LaterSave)location.text="This save needs a later campaign build";
            resumeStory.gameObject.SetActive(saved != null);
            beginStory.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, saved == null ? 9 : -44);
            practice.gameObject.SetActive(true);
            practice.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, saved == null ? -85 : -118);
            (saved == null ? beginStory : resumeStory).Select();
        }
    }
}
