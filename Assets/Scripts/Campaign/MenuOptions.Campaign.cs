using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    internal sealed partial class MenuOptions
    {
        RectTransform campaign,preview,memories;
        Button rehearse,chapel;
        Text location, heading;
        Button resumeStory, beginStory, practice;
        bool replacing;

        internal void SetupCampaign(MainMenuController menu)
        {
            campaign = Panel(home.parent, "Campaign", Debug.isDebugBuild ? 728 : 556);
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
                if(rehearse)rehearse.gameObject.SetActive(false);
                if(chapel)chapel.gameObject.SetActive(false);
                beginStory.GetComponent<Text>().text = "REPLACE SAVE";
            });
            SetupPreview(menu);
            if(Debug.isDebugBuild)
            {
                SetupMemories(menu);
                chapel=Action(campaign,"TEST CHAPEL",0,-230,470,()=>
                {
                    if(!Campaign.RehearseChapel())return;
                    campaign.gameObject.SetActive(false);
                    menu.OnPlayPressed();
                });
            }
            Rule(campaign, rehearse?-272:-166);
            Action(campaign, "B A C K", 0, rehearse?-315:-219, 310, Back);
        }

        void SetupMemories(MainMenuController menu)
        {
            int index=0;
            memories=Panel(home.parent,"Test memories",716);
            Label(memories,"TEST MEMORIES",0,264,565,38,ivory);
            Label(memories,"Story spoilers    ·    No campaign progress",0,213,570,22,gold);
            Rule(memories,173);
            var count=Label(memories,"",0,116,360,23,jade);
            var title=Label(memories,"",0,53,587,34,ivory);
            var place=Label(memories,"",0,-3,569,23,gold);
            var enterOffice=Action(memories,"WALK TO THE OFFICE",0,-179,550,()=>
            {
                if(!Campaign.RehearseOffice())return;
                memories.gameObject.SetActive(false);
                menu.OnPlayPressed();
            });
            var fight=Action(memories,"FACE WARDEN RUSK",0,-237,550,()=>
            {
                if(!Campaign.RehearseOffice(true))return;
                memories.gameObject.SetActive(false);
                menu.OnPlayPressed();
            });
            void Show(int step)
            {
                var all=MemorySession.Chapters;
                index=(index+step+all.Length)%all.Length;
                count.text=$"MEMORY   {index+1:00}   /   {all.Length:00}";
                enterOffice.gameObject.SetActive(index==0);
                fight.gameObject.SetActive(index==0);
                title.text=all[index].title;
                place.text=all[index].place;
            }
            Action(memories,"‹",-209,117,104,()=>Show(-1)).GetComponent<Text>().fontSize=52;
            Action(memories,"›",209,117,104,()=>Show(1)).GetComponent<Text>().fontSize=52;
            Label(memories,"WASD   Move     ·     Mouse   Look     ·     E   Interact",0,-69,600,21,jade);
            var play=Action(memories,"ENTER MEMORY",0,-121,494,()=>
                MemorySession.Preview(index,menu,memories));
            Rule(memories,-276);
            Action(memories,"B A C K",0,-311,310,Back);
            rehearse=Action(campaign,"TEST MEMORIES",0,-187,470,()=>
            {
                campaign.gameObject.SetActive(false);
                memories.gameObject.SetActive(true);
                Show(0);
                play.Select();
            });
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
            box.raycastTarget=true;
            var entry=box.gameObject.AddComponent<InputField>();
            entry.targetGraphic=box;
            entry.textComponent=Label(box.transform,"",0,0,195,25,ivory);
            entry.selectionColor=new Color32(83,196,182,105);
            entry.customCaretColor=true;
            entry.caretColor=ivory;
            entry.caretWidth=2;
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
                chapter.text=atlas.For(d).title+(depth==4?"   ·   Shift+F2 to visit Ada":depth==7?"   ·   Shift+F2 to visit pipe":atlas.Playable(depth)?"":"   ·   Preview");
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
            float firstRow=saved==null?0:-36;
            beginStory.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,rehearse?firstRow:(saved==null?9:-44));
            practice.gameObject.SetActive(true);
            if(rehearse)
            {
                chapel.gameObject.SetActive(true);
                chapel.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,firstRow-198);
                rehearse.gameObject.SetActive(true);
                rehearse.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,firstRow-132);
            }
            practice.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, rehearse ? firstRow-66 : (saved == null ? -85 : -118));
            (saved == null ? beginStory : resumeStory).Select();
        }
    }
}
