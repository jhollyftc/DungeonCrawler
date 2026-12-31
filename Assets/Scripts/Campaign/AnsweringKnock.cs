using UnityEngine;

namespace DungeonGen
{
    // One short conversation, with the same progress whether the player finds the
    // cells or the last safe opportunity on the road. Nothing here owns a lock.
    internal sealed partial class AnsweringKnock : MonoBehaviour
    {
        internal enum Part { Away, Beckon, Intro, Call, Wait, Reply, Thanks, Counting, Transfer, Promise, Rest, Warden, Book, Request }
        Part part;
        Campaign.Record run;
        PrisonAscent ascent;
        Health health;
        SoulTravel travel;
        CampaignInventory bag;
        AmbientDirector ambience;
        Transform eye;
        Camera view;
        MossEcho echo;
        AudioSource sound;
        float began,quietUntil;
        float watching, nextBeckon, beckonUntil, secondTap;
        bool callAgain,looking;
        DungeonVisualizer dungeon;
        System.Collections.Generic.Dictionary<Vector3Int,int> cellSteps;
        AudioSource voice;
        float spokenUntil;
        bool Speaking=>Time.time<spokenUntil || voice.isPlaying;
        // Two knocks half a second apart, then let the second impact decay.
        const float AfterTap=.30f;
        const float AfterPair=.50f+AfterTap;
        const float LookSeconds=1.1f;
        string caption;
        bool continueRoute;
        Lever lever;
        int taps;
        int depth;
        Vector3 mark;
        Site active,cell,road,brass;
        readonly System.Collections.Generic.List<Site> approaches=new();
        CampaignAction ink;
        float nextScratch;
        internal CampaignAction Invitation=>invitation;
        CampaignAction invitation;

        sealed class Site
        {
            internal Vector3 tom,call,reply,forward;
            internal bool plaques;
            internal Vector3 Hall=>call-forward*.52f;
        }

        bool Near(Site site,float radius)
        {
            var d=eye.position-site.Hall;
            return Mathf.Abs(d.y)<1.75f && d.sqrMagnitude<radius*radius &&
                Vector3.Dot(d,site.forward)<1.14f &&
                echo.ClearLine(eye.position,site.Hall,false);
        }

        // Hearing follows the existing floor plan around corners and along
        // stairs. A wall with an unrelated corridor behind it is not a shortcut.
        bool WithinEarshot(bool leaving)
        {
            int reach=leaving?7:5;
            float size=dungeon.cellSize;
            if((eye.position-cell.Hall).sqrMagnitude>reach*reach*size*size)return false;
            var here=Vector3Int.FloorToInt((eye.position-dungeon.transform.position)/size);
            return cellSteps.TryGetValue(here,out int steps) && steps<=reach;
        }

        internal static AnsweringKnock Place(PrisonAscent owner,DungeonVisualizer vis,Vector3 exit,Vector3 direction)
        {
            var root=new GameObject("The Answering Knock");
            root.transform.SetParent(vis.transform,false);
            var a=root.AddComponent<AnsweringKnock>();
            a.ascent=owner;
            a.run=Campaign.Run;
            a.depth=a.run.depth;
            a.health=owner.GetComponent<Health>();
            a.travel=owner.GetComponent<SoulTravel>();
            a.bag=owner.GetComponent<CampaignInventory>();
            a.eye=owner.GetComponent<FirstPersonController>().cam;
            a.view=a.eye.GetComponent<Camera>();
            if(!a.view)a.view=Camera.main;
            a.ambience=FindAnyObjectByType<AmbientDirector>();
            a.health.OnDamaged+=a.Hurt;
            // Only the apparition turns to fit the arch. Floor actions must stay
            // in world space when a cell faces away from the Warden’s room.
            a.echo=new GameObject("Tom at the wall").AddComponent<MossEcho>();
            a.echo.transform.SetParent(root.transform,false);
            a.echo.Prepare(a.ambience?a.ambience.oneShotGroup:null);
            a.sound=new GameObject("Knocks through the wall").AddComponent<AudioSource>();
            a.sound.transform.SetParent(root.transform,false);
            a.sound.playOnAwake=false;
            a.sound.spatialBlend=.82f;
            a.sound.minDistance=3;
            a.sound.maxDistance=12;
            a.sound.priority=AudioPriority.PlayerAction;
            AudioBus.Route(a.sound,null);
            a.voice=new GameObject("Tom’s voice").AddComponent<AudioSource>();
            a.voice.transform.SetParent(root.transform,false);
            a.voice.playOnAwake=false;
            a.voice.dopplerLevel=0;
            a.voice.spatialBlend=.73f;
            a.voice.minDistance=3;
            a.voice.maxDistance=14;
            a.voice.priority=AudioPriority.PlayerAction;
            AudioBus.Route(a.voice,null);
            a.Locate(vis,exit,direction);
            a.Furnish(vis,exit,direction);
            return a;
        }

        CampaignAction Target(string title,Vector3 at,Vector3 size,Vector3 forward)
        {
            var go=new GameObject(title){layer=LayerMask.NameToLayer("Props")};
            go.transform.SetParent(transform,false);
            go.transform.SetPositionAndRotation(at,Quaternion.LookRotation(forward));
            var hit=go.AddComponent<BoxCollider>();
            hit.size=size;
            hit.isTrigger=true;
            var action=go.AddComponent<CampaignAction>();
            action.kind=CampaignAction.Kind.Story;
            action.label=title;
            go.SetActive(false);
            return action;
        }

        void Locate(DungeonVisualizer vis,Vector3 exit,Vector3 direction)
        {
            var plan=vis.Generator;
            var prison=MossStory.Cell(plan,depth,out _,vis);
            if(prison!=null)
            {
                dungeon=vis;
                cellSteps=plan.OpenDistancesFrom(prison.HallCell);
                Vector3 face=MossStory.Face(vis,prison),f=prison.Direction;
                var right=Vector3.Cross(Vector3.up,f);
                // The two children may have neighbouring cells, but both rows
                // belong to the same upright, visible from Tom's doorway.
                var jamb=face-f*.39f-right*.94f;
                cell=new Site {
                    forward=f,tom=face+f*.34f+right*.094f,
                    call=jamb+Vector3.up*1.36f,
                    reply=jamb+Vector3.up*1.08f
                };
            }
            mark=exit;
            var side=Vector3.Cross(Vector3.up,direction);
            brass=new Site {forward=direction,tom=exit+direction*.79f+side*.68f,
                call=exit+Vector3.up*1.12f+direction*.62f,reply=exit+Vector3.up*.93f+direction*.62f};
            road=brass;
            if(depth==1 && plan.Road!=null)
            {
                road=new Site {forward=direction,tom=exit+direction*.48f+side*.82f,
                    call=exit+side*1.08f+Vector3.up*1.22f};
            }
            if(depth==2 && plan.Descent!=null)
            {
                // Furnish anchors this site to the register and its two plaques.
                road=new Site {forward=plan.Descent.rotation*Vector3.forward,plaques=true};
            }
            if(depth==3)
            {
                // Let Tom appear on the approach to the last room.
                foreach(var door in plan.Doors)
                {
                    if(plan.Rooms[door.RoomIndex].Type!=RoomType.Exit)continue;
                    var p=vis.transform.position+((Vector3)door.HallwayCell+new Vector3(.5f,0,.5f))*vis.cellSize;
                    Vector3 f=door.Direction;
                    approaches.Add(new Site {forward=f,tom=p+f*.6f+Vector3.Cross(Vector3.up,f)*.64f,
                        call=p+Vector3.up*1.14f});
                }
                // Reserve the capped landing for Wet Ink. Never stack a second
                // action on an active travel mark when the campaign is extended.
                if(!DepthAtlas.Current.Playable(4) && !Campaign.GateDemo)
                    ink=Target("Search the register for Ada Moss",exit+Vector3.up*.10f,new Vector3(1.66f,.20f,1.66f),direction);
            }
            invitation=Target(depth==3?"I’ll keep looking for Ada":"Tap three times",exit,new Vector3(.64f,.76f,.25f),direction);
        }

        void OnDestroy()
        {
            if(health)health.OnDamaged-=Hurt;
            if(finish)Destroy(finish);
        }
        void Hurt(DamageInfo hit)
        {
            if(health.LastDamage<=0)return;
            quietUntil=Time.time+2.5f;
            StopAct();
            Leave();
        }

        bool Active=>Campaign.Active && Campaign.Run==run && run.stage==Campaign.Stage.Expedition &&
            run.depth==depth && ascent && ascent.enabled && health && !health.IsDead &&
            !FloorTransition.Active && !DepthCrossing.Streaming && !travel.Channeling;
        Site Station=>DepthCrossing.Unavailable?brass:road;
        bool Threatened=>!continueRoute && ambience && ambience.InCombat;

        void Leave()
        {
            secondTap=0;
            spokenUntil=0;
            if(voice && voice.clip){voice.Stop();voice.clip=null;}
            if(sound && sound.isPlaying)sound.Stop();
            if(invitation)invitation.gameObject.SetActive(false);
            lever=null;
            active=null;
            continueRoute=false;
            part=Part.Away;
            caption=null;
        }

        bool Remember(StoryBeat fact)
        {
            if(MossStory.Record(run,fact))return true;
            Leave();
            return false;
        }

        void Speak(string cue,float delay=0)
        {
            voice.Stop();
            spokenUntil=0;
            voice.clip=Resources.Load<AudioClip>("Moss/Tom/"+cue);
            if(!voice.clip)return;
            voice.transform.position=active.tom+Vector3.up*1.42f;
            // Carry the two searching calls down the passage. The close
            // conversation keeps its original mix and placement.
            bool searching=part==Part.Beckon;
            voice.spatialBlend=searching?.9f:.73f;
            voice.minDistance=searching?5:3;
            voice.maxDistance=searching?23:14;
            voice.rolloffMode=searching?AudioRolloffMode.Linear:AudioRolloffMode.Logarithmic;
            // Keep the caption and gesture through the full take, even when
            // playback is muted. Missing takes retain the reading times below.
            spokenUntil=Time.time+delay+voice.clip.length+.10f;
            voice.PlayDelayed(delay);
        }

        void Begin(Part next,string words=null)
        {
            part=next;
            if(words!=null && words.StartsWith("Tom"))
                Speak(next.ToString(),next==Part.Call || next==Part.Transfer ? AfterPair : 0);
            began=Time.time;
            taps=0;
            caption=words;
            invitation.gameObject.SetActive(false);
        }

        void Approach(Site site)
        {
            active=site;
            echo.Show(site.tom,site.call,site.reply,site.forward,depth,site.plaques);
            watching=0;
            looking=callAgain=false;
            nextBeckon=Time.time+.18f;
            beckonUntil=secondTap=0;
            Begin(Part.Beckon);
        }

        void CallForAda(bool longer)
        {
            Speak(longer?"AdaAgain":"Ada",longer?0:AfterTap);
            beckonUntil=Mathf.Max(Time.time+(longer?2.8f:1.55f),spokenUntil);
            // A short direction at the instant of the call also works in mono.
            var relative=eye.InverseTransformPoint(active.tom+Vector3.up*1.42f);
            string direction=relative.z<-Mathf.Abs(relative.x)?" behind you":
                Mathf.Abs(relative.x)>.7f*Mathf.Abs(relative.z)?(relative.x>0?" to your right":" to your left"):"";
            caption=(run.Saw(StoryBeat.MetTom)?"Tom":"A boy")+direction+
                (longer?"   ·   Ada! Can you hear me?":"   ·   Ada?\nKnock   ·   Knock");
            callAgain=!longer;
            nextBeckon=beckonUntil+(longer?5.5f:1.55f);
        }

        void Beckon()
        {
            if(secondTap>0 && Time.time>=secondTap)
            {
                secondTap=0;
                echo.Knock(false,1);
                sound.PlayOneShot(MossStory.Tap(1),.61f);
                CallForAda(false);
            }
            // Let someone at a nearby junction find him through the bars.
            // A distant sighting or a series of glances cannot start dialogue.
            looking=!Threatened && (eye.position-active.Hall).sqrMagnitude<81 && echo.InView(view);
            if(!looking)
            {
                watching=0;
                if(secondTap<=0 && !Speaking && Time.time>=nextBeckon)
                {
                    if(callAgain){CallForAda(true);return;}
                    secondTap=Time.time+.50f;
                    beckonUntil=secondTap;
                    caption="Knock";
                    sound.transform.position=active.call;
                    sound.PlayOneShot(MossStory.Tap(0),.72f);
                    echo.Knock(false,0);
                }
                return;
            }
            if(!echo.Revealed)return;
            watching+=Mathf.Min(.1f,Time.deltaTime);
            if(watching<LookSeconds || secondTap>0 || Speaking)return;
            AmbientDirector.Withdraw(active.Hall,1.5f);
            if(!run.Saw(StoryBeat.MetTom))
                Begin(Part.Intro,"Tom   ·   Have you seen my sister? Ada. She’s eight. I’m Tom.");
            else Continue();
        }

        void Continue()
        {
            if(depth==2 && !run.Saw(StoryBeat.Answer))
                Begin(Part.Call,"Tom   ·   Two means “Are you there?” Three means “I’m here.”");
            else if(depth==3 && !run.Saw(StoryBeat.Transfer))
                Begin(Part.Transfer,"Tom   ·   They moved me. Ada’s still back there. How will she hear me now?");
            else if(depth==3 && !run.Saw(StoryBeat.Promise))Offer();
            else if(depth==1)Begin(Part.Rest,"Tom   ·   She knocks on the wall when she’s scared.");
            else Begin(Part.Rest);
        }

        void Offer()
        {
            Begin(Part.Wait);
            // The first unearned route has its own one-input answer. At an
            // old landing the separate invitation never takes over the lever.
            if(active!=cell && depth==2 && run.OwesAnswer(3))return;
            var p=depth==2?active.reply:active.call;
            invitation.transform.SetPositionAndRotation(p-active.forward*.10f,Quaternion.LookRotation(active.forward));
            invitation.gameObject.SetActive(true);
        }

        internal void Use(CampaignAction action)
        {
            if(!Active || FieldHUD.Hidden || !bag.ReadyForRecall || Time.time<quietUntil || MemorySession.Playing)return;
            if(UseProp(action))return;
            if(action==ink && ink && ink.gameObject.activeSelf && (eye.position-mark).sqrMagnitude<30)
            {
                if(ambience && ambience.InCombat){PlayerMessage.Show("Wait until the fighting stops.");return;}
                Leave();
                if(MemorySession.OpenRegister(ascent.gameObject,false,view.WorldToViewportPoint(ink.transform.position)))ink.gameObject.SetActive(false);
                return;
            }
            if(action!=invitation || part!=Part.Wait || !invitation.gameObject.activeSelf ||
                (eye.position-action.transform.position).sqrMagnitude>27)return;
            if(depth==2)Begin(Part.Reply);
            else if(depth==3 && run.Saw(StoryBeat.Transfer) && Remember(StoryBeat.Promise))
                Begin(Part.Promise,"You   ·   I’ll keep looking for Ada.");
        }

        // Called only after the ordinary lever / mark has validated the route.
        // An impatient first press queues the answer behind any missing introduction.
        internal void AnswerAt(Lever handle)
        {
            if(!Active || !run.OwesAnswer(3) || continueRoute || FieldHUD.Hidden)return;
            if(Time.time<quietUntil)
            {
                PlayerMessage.Show("The knocking stops. Listen again when it’s quiet.");
                return;
            }
            var site=handle?road:brass;
            if(active!=site){Leave();Approach(site);}
            lever=handle;
            continueRoute=true;
            if(part==Part.Wait)Begin(Part.Reply);
        }

        bool Needed(bool exploring)=>depth switch
        {
            1=>!run.Saw(StoryBeat.MetTom),
            2=>!run.Saw(StoryBeat.Answer),
            3=>!run.Saw(StoryBeat.Transfer) || !run.Saw(StoryBeat.Promise) && (exploring || cell==null),
            _=>false
        };

        void Update()
        {
            if(!Active)
            {
                Leave();
                if(ink)ink.gameObject.SetActive(false);
                if(eye)echo.Render(eye.position,false);
                return;
            }
            if(FieldHUD.Hidden || MemorySession.Playing){watching=0;return;}
            if(ink)
            {
                ink.label=run.Saw(StoryBeat.WetInk)?"Replay Wet Ink":"Search the register for Ada Moss";
                ink.gameObject.SetActive(!run.Guarded);
            }
            if(desk && depth==3)desk.gameObject.SetActive(!run.Guarded);
            if(ink && ink.gameObject.activeSelf && !run.Saw(StoryBeat.WetInk) &&
                !Threatened && !PrisonReading.Speaking && part==Part.Away && !sound.isPlaying &&
                Time.time>=nextScratch && (eye.position-ink.transform.position).sqrMagnitude<49)
            {
                sound.transform.position=ink.transform.position;
                sound.PlayOneShot(Resources.Load<AudioClip>("Memories/Pen"),.28f);
                nextScratch=Time.time+23;
            }
            // An alerted guard on the adjoining flight should not silence
            // the search. Keep combat interruptions for the actual exchange.
            if(bag.Open || PrisonReading.Speaking || Time.time<quietUntil ||
                depth==3 && (Threatened || ascent.RuskSpeaking) ||
                Threatened && (act!=null || part!=Part.Away && part!=Part.Beckon))
            {
                StopAct();
                Leave();
                echo.Render(eye.position,false);
                return;
            }
            if(!PlayAct(act!=null && Input.GetKey(hold)))
            {
                if(active!=null)
                {
                    // A queued action must never pull a lever after the player walks away.
                    if(continueRoute)
                    {
                        var target=lever?lever.transform.position:mark;
                        if(!bag.ReadyForRecall || (eye.position-target).sqrMagnitude>26)Leave();
                    }
                    else if(active==cell)
                    {
                        // The wider exit range lets the call finish as the
                        // listener crosses the mouth of the side passage.
                        if(!WithinEarshot(true) && !Near(cell,6.4f))Leave();
                        else if(part==Part.Beckon && !looking && !Speaking && secondTap<=0 && Needed(false) &&
                            Near(Station,5.6f) && !Near(cell,4.9f))Leave();
                    }
                    else if(depth==1 && active==road)
                    {
                        // Carry the question into the quiet passage, never into the nave.
                        if((eye.position-active.Hall).sqrMagnitude>144)Leave();
                    }
                    else if(!Near(active,6.4f))Leave();
                }
                if(active==null)
                {
                    if(Needed(false) && (depth!=3 || run.Guarded))
                    {
                        foreach(var door in approaches)
                            if(Near(door,5.6f)){Approach(door);break;}
                        if(active==null && Near(Station,depth==1?9f:5.6f))Approach(Station);
                    }
                    if(active==null && cell!=null && Needed(true) &&
                        (WithinEarshot(false) || Near(cell,4.9f)))Approach(cell);
                }
            }
            Advance(Time.time-began);
            float age=Time.time-began;
            float gestureAge=part==Part.Call || part==Part.Transfer ? Mathf.Max(0,age-AfterPair) : age;
            echo.Render(eye.position,active!=null && (part!=Part.Rest || caption!=null && (age<4 || Speaking)),
                part,gestureAge,voice,looking);
        }

        void Tap(bool reply)
        {
            var p=reply?active.reply:active.call;
            sound.transform.position=p;
            sound.PlayOneShot(MossStory.Tap(taps+(reply?2:0)),taps==0?.79f:.69f);
            echo.Knock(reply,taps);
            taps++;
        }

        void Advance(float age)
        {
            switch(part)
            {
                case Part.Beckon:
                    Beckon();
                    break;
                case Part.Intro:
                    if(age>=4.25f && !Speaking && Remember(StoryBeat.MetTom))Continue();
                    break;
                case Part.Call:
                    if(taps<2 && age>=taps*.50f)Tap(false);
                    if(taps==2 && age>=3.6f && !Speaking)
                    {
                        if(continueRoute)Begin(Part.Reply);
                        else Offer();
                    }
                    break;
                case Part.Reply:
                    // Elias is a shadow. Only the marks and spatial taps answer Tom.
                    if(taps==3)
                    {
                        if(age<1.16f)break;
                        const string thanks="Tom   ·   That’s it. Now she knows she isn’t alone.";
                        if(continueRoute)PlayerMessage.Show(thanks);
                        Begin(Part.Thanks,continueRoute?null:thanks);
                        break;
                    }
                    if(age<.17f+taps*.39f)break;
                    Tap(true);
                    if(taps==3)Remember(StoryBeat.Answer);
                    break;
                case Part.Thanks:
                    if(continueRoute && age>=.44f)
                    {
                        continueRoute=false;
                        // Recheck player position, inventory and the prepared destination.
                        if(lever)lever.Interact(ascent.transform);
                        else ascent.UseFallback(false);
                    }
                    else if(age>3.8f && !Speaking)
                    {
                        if(active==cell && !run.Saw(StoryBeat.Counting))
                            Begin(Part.Counting,"Tom   ·   First to fall asleep loses. Sometimes I’d pretend, just so she’d win.");
                        else Begin(Part.Rest);
                    }
                    break;
                case Part.Counting:
                    if(age>=5 && !Speaking && Remember(StoryBeat.Counting))Begin(Part.Rest);
                    break;
                case Part.Transfer:
                    if(taps<2 && age>=taps*.50f)Tap(false);
                    if(age>=5 && !Speaking)Begin(Part.Warden,"Tom   ·   The Warden knows where everyone is.");
                    break;
                case Part.Warden:
                    if(age>=3.1f && !Speaking)Begin(Part.Book,"Tom   ·   He writes it all down in a big book.");
                    break;
                case Part.Book:
                    if(age>=3.8f && !Speaking)Begin(Part.Request,"Tom   ·   Could you look for her? Please?");
                    break;
                case Part.Request:
                    // A fight or a departure before the question leaves the whole exchange available.
                    if(age>=3.6f && !Speaking && Remember(StoryBeat.Transfer))Offer();
                    break;
                case Part.Promise:
                    if(age>=3)Begin(Part.Rest);
                    break;
            }
        }

        void LateUpdate()
        {
            if(!Active || FieldHUD.Hidden || bag.Open || PrisonReading.Speaking)return;
            if(act!=null){FieldHUD.Caption(act.caption,1,true);return;}
            var words=caption;
            if(part==Part.Beckon && Time.time>=beckonUntil)
            {
                // Give the call time to land. The floor mark can be approached
                // from behind the impression, where turning alone won't reveal him.
                if(!continueRoute || watching>0 || Time.time-began<2.5f)return;
                if(lever)words="Step back and look beside the lever.";
                else words=Vector3.Dot(active.tom-eye.position,active.forward)<.55f
                    ?"Look from the other side of the brass mark.":"Look up at the boy by the brass mark.";
            }
            if((part==Part.Call || part==Part.Transfer) && taps>0)
                words+=(taps==1?"\nKnock":"\nKnock   ·   Knock");
            if(part==Part.Reply && taps>0)
                words="You   ·   "+(taps==1?"Knock":taps==2?"Knock   ·   Knock":"Knock   ·   Knock   ·   Knock");
            if(part==Part.Thanks && Time.time-began<1.1f)words=(words==null?"You   ·   ":words+"\n")+"Knock   ·   Knock   ·   Knock";
            if(part==Part.Wait && depth==2 && active==cell && Time.time-began<4)
                words="Answer at the three marks below Tom’s two.";
            if(part==Part.Rest && Time.time-began>4 && !Speaking)return;
            if(words!=null)FieldHUD.Caption(words,1,true);
        }
    }
}
