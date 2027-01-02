using UnityEngine;

namespace DungeonGen
{
    // Bits are part of the campaign record. Append new lessons without changing
    // old values. Regular interaction prompts remain available after a lesson.
    internal enum Lesson
    {
        None=0, Hand=1, Lock=2, Lever=4, Blade=8, Attack=16, Block=32,
        Pull=64, Drop=128, Crawl=256, Push=512, Cover=1024, Vines=2048,
        Health=4096, Mana=8192, Carry=16384, Recall=32768, Well=65536, Bind=131072,
        Atlas=262144, Pack=524288
    }

    public partial class PlayerInteractor
    {
        FirstPersonController walker;
        Health life;
        SoulTravel travel;
        CrawlwayGrate grip;
        Lesson gripKind, activeLesson;
        int localMemory;
        string heading, button, verb;
        float offeredAt, seen, lastOffer;
        PlayerLockpicking picking;
        Carryable lifted;
        float heldAt;
        bool grateInHand;
        Vector3 entrance;
        bool justOpened;
        float openedAt;

        internal bool Learned(Lesson which)
        {
            int bits=Campaign.Active?Campaign.Run.learnedControls:localMemory;
            return (bits & (int)which)!=0;
        }

        internal void LearnedNow(Lesson which)
        {
            if(Campaign.Active)Campaign.Run.learnedControls|=(int)which;
            else localMemory|=(int)which;
            if(activeLesson==which)activeLesson=Lesson.None;
        }

        internal void Teach(Lesson which,string title,string keyName,string action)
        {
            if(Learned(which))return;
            lastOffer=Time.time;
            if(activeLesson==which)return;
            activeLesson=which;
            heading=title;
            button=keyName;
            verb=action;
            seen=0;
            offeredAt=Time.time;
        }

        internal static string KeyName(KeyCode k)=>k switch
        {
            KeyCode.E=>"E",
            KeyCode.LeftControl or KeyCode.RightControl=>"Ctrl",
            KeyCode.LeftShift or KeyCode.RightShift=>"Shift",
            KeyCode.Mouse0=>"LMB", KeyCode.Mouse1=>"RMB", KeyCode.Mouse2=>"MMB",
            _=>k.ToString()
        };

        Lesson Direction(CrawlwayGrate g)=>g.mode==CrawlwayGrate.GrateMode.FloorCover?Lesson.Cover:
            g.PullSide(transform)?Lesson.Pull:Lesson.Push;

        float reminderUntil;
        Lesson reminder;
        internal void RecallLesson()=>Remind(Lesson.Recall);
        internal void Remind(Lesson lesson)
        {
            if(Learned(lesson))return;
            reminder=lesson;
            reminderUntil=Time.time+12;
        }

        void LateUpdate()
        {
            CheckLessons();
            DrawAction();
        }

        void CheckLessons()
        {
            if(Hitstop.Paused || CoopSession.Down || FloorTransition.Active || Time.timeScale<=0)return;
            if(!walker)walker=GetComponentInParent<FirstPersonController>();
            if(!picking && Input.GetKeyDown(key))picking=GetComponentInParent<PlayerLockpicking>();
            if(!life)life=GetComponentInParent<Health>();
            if(!travel && Campaign.Active && Campaign.Run.Bound)travel=GetComponentInParent<SoulTravel>();
            if(!grip && current is CrawlwayGrate target && target && target.IsGripped)
            {
                grip=target;
                gripKind=Direction(grip);
                entrance=grip.transform.position;
            }
            // Continue displaying the grip even when the camera moves off the bars.
            if(grip && !grip.IsGripped)
            {
                if(grip.IsOpen)
                {
                    LearnedNow(gripKind);
                    justOpened=gripKind==Lesson.Pull;
                    grateInHand=justOpened && carry && carry.IsCarrying;
                    openedAt=Time.time;
                }
                grip=null;
            }
            if(carry && carry.IsCarrying)
            {
                if(lifted!=carry.Held)
                {
                    heldAt=Time.time;
                    lifted=carry.Held;
                }
            }
            else
            {
                if(lifted)LearnedNow(grateInHand?Lesson.Drop:Lesson.Carry);
                grateInHand=false;
                lifted=null;
                if(justOpened && walker)
                {
                    if(walker.IsCrouching)
                    {
                        LearnedNow(Lesson.Crawl);
                        justOpened=false;
                    }
                    else if(Time.time-openedAt>20 || (transform.position-entrance).sqrMagnitude>30)justOpened=false;
                    else Teach(Lesson.Crawl,"Crawlway",KeyName(walker.crouchKey),"Hold to crouch and enter");
                }
            }
            if(Time.time<reminderUntil && !Busy && !justOpened && !Learned(reminder) &&
                (activeLesson==Lesson.None || activeLesson==reminder))
            {
                if(reminder==Lesson.Recall)
                {
                    if(Campaign.Active && Campaign.Run.stage==Campaign.Stage.Expedition && Campaign.Run.charge>=100)
                        Teach(reminder,"Recall gem","R","Hold on clear ground to return");
                }
                else if(reminder==Lesson.Pack)
                    Teach(reminder,"Inventory","I","Inspect and equip your finds");
                else if(reminder==Lesson.Atlas)
                    Teach(reminder,"Dungeon map","Tab","View explored floors and add markers");
                else if(reminder==Lesson.Health)
                    Teach(reminder,"Health potion","H","Drink when wounded");
                else if(reminder==Lesson.Mana)
                    Teach(reminder,"Mana potion","J","Drink to restore mana");
            }
            if(activeLesson==Lesson.None)return;
            if(Time.time-lastOffer>.18f){activeLesson=Lesson.None;return;}
            if(!Busy && !(picking && picking.isActiveAndEnabled) && !PrisonReading.Speaking && (!HasTarget || PreferLesson) && !grip && !(travel && travel.Channeling))
            {
                seen+=Time.deltaTime;
                if(seen>=Mathf.Max(6.5f,FieldHUD.ReadingTime(verb)))LearnedNow(activeLesson);
            }
        }

        // A discarded grate can still sit directly under the crosshair.
        bool PreferLesson=>activeLesson==Lesson.Recall && current is SoulWell && Campaign.Active && !Campaign.Run.CanCharge ||
            activeLesson==Lesson.Crawl &&
            (current is CrawlwayGrate { IsOpen:true } || current is Carryable item && item.displayName=="Grate");
        bool HasTarget=>current!=null && (current is not Component c || c && c.gameObject.activeInHierarchy);
        bool Busy=>carry && carry.HandsBusy;

        void Grate(CrawlwayGrate g)
        {
            if(g.watch && !g.watch.SafeToPull)
            {
                FieldHUD.Action(KeyName(key),"Clear the guardroom first");
                return;
            }
            var direction=Direction(g);
            bool pull=direction==Lesson.Pull,cover=direction==Lesson.Cover,holding=g.IsGripped;
            string lesson=Learned(direction)?null:cover?"Lift the cover":pull?"Pull the grate loose":"Push the grate out";
            string motion=cover?"Look up":pull?"Step back":"Move forward";
            FieldHUD.Action(KeyName(key),holding?motion:cover?"Hold and look up":pull?"Hold and pull back":"Hold and push forward",
                lesson,cover?null:pull?"S":"W",holding,holding?g.Strain01:-1);
        }

        void DrawAction()
        {
            if(FieldHUD.Hidden || life && life.IsDead || picking && picking.isActiveAndEnabled)return;
            if(PrisonReading.Speaking && (!HasTarget || current is PrisonReading { IsReading:true }))return;
            if(travel && travel.DrawTravel(!Busy && !HasTarget && !grip))return;
            if(grip && grip.IsGripped){Grate(grip);return;}
            if(Busy)
            {
                if(carry.IsCarrying && !carry.IsWindingUp && Time.time-heldAt<7)
                {
                    if(grateInHand)FieldHUD.Action(KeyName(carry.dropKey),"Drop the grate",Learned(Lesson.Drop)?null:"Turn aside to clear the opening");
                    else if(!Learned(Lesson.Carry))FieldHUD.Action(KeyName(carry.dropKey),"Drop",KeyName((KeyCode)((int)KeyCode.Mouse0+carry.throwMouseButton))+" to throw");
                }
                return;
            }
            if(HasTarget && !PreferLesson)
            {
                if(current is CampaignAction {kind:CampaignAction.Kind.Bind} && Campaign.Run.Bound)
                {
                    FieldHUD.Action(KeyName(key),current.Prompt,"Improve a permanent attribute");
                    return;
                }
                if(current is CampaignAction {kind:CampaignAction.Kind.Gate} && !Campaign.Run.Bound)
                {
                    FieldHUD.Caption("Bind at the shrine to inspect the sockets",1,false,y:.67f);
                    return;
                }
                if(current is SoulWell && travel && travel.JustCharged)return;
                if(current is SoulWell && Campaign.Active && !Campaign.Run.CanCharge)
                {
                    FieldHUD.Caption(current.Prompt,1,false,y:.67f);
                    return;
                }
                if(current is CrawlwayGrate g && !g.IsOpen && g.requireStrain){Grate(g);return;}
                string tip=current switch
                {
                    CampaignAction {kind:CampaignAction.Kind.Bone} when !Learned(Lesson.Hand)=>"A makeshift pick",
                    CampaignAction {kind:CampaignAction.Kind.Arm} when !Learned(Lesson.Blade)=>"Your first weapon",
                    CampaignAction {kind:CampaignAction.Kind.Bind} when !Campaign.Run.Bound && !Learned(Lesson.Bind)=>"Return here after death",
                    Lever when !Learned(Lesson.Lever)=>"Gate mechanism",
                    SoulWell when Campaign.Active && Campaign.Run.CanCharge && !Learned(Lesson.Well)=>"Recharge the recall gem",
                    _=>null
                };
                FieldHUD.Action(KeyName(key),current.Prompt,tip);
                return;
            }
            if(activeLesson!=Lesson.None)
                FieldHUD.Action(button,verb,heading,opacity:Mathf.SmoothStep(0,1,(Time.time-offeredAt)*6));
        }
    }
}
