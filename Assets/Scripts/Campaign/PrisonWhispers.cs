using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class CampaignPlayer
    {
        bool boneVoice,weaponVoice,shieldVoice,drainVoice,draughtVoice;
        float barsAt=-1,fallenAt=-1,clearedAt=-1,quietUntil,armedAt=-10,arrivalAt=-1;
        AudioSource breath;
        string words;
        float began,ends;
        PlayerInteractor guide;

        internal void Quiet()
        {
            if(breath)breath.Stop();
            ends=0;
            quietUntil=Time.time+1;
        }

        bool Whisper(ref bool heard,string key,string phrase)
        {
            if(heard || PrisonReading.Speaking || Time.time<quietUntil)return false;
            heard=true;
            if(!breath)breath=GetComponent<PlayerFootsteps>().Voice();
            AudioClip line=Resources.Load<AudioClip>("Underkeep/"+key);
            if(line)breath.PlayOneShot(line,.78f);
            words=phrase;
            began=Time.time;
            ends=began+Mathf.Max(3.4f+phrase.Length*.047f,line?line.length+.55f:0);
            quietUntil=ends+.5f;
            return true;
        }

        void WhisperCaption()
        {
            if(Time.time>=ends || PrisonReading.Speaking || FieldHUD.Hidden)return;
            float fade=Mathf.Clamp01(Mathf.Min(Time.time-began,ends-Time.time)*3);
            FieldHUD.Caption(words,fade,true);
        }

        internal void ChargedWell()
        {
            Whisper(ref Campaign.Run.heardWell,"WellLight","The gem… it's drawing light from the water.");
        }

        void ListenInSanctuary(Vector3 p)
        {
            var run=Campaign.Run;
            if(!run.heardStillness && run.arrived && !run.Bound && p.z>48 && p.x<10)
            {
                if(arrivalAt<0)arrivalAt=Time.time;
                if(Time.time-arrivalAt>2.75f)
                    Whisper(ref run.heardStillness,"Stillness","It's quiet here.");
            }
            if((!run.arrived && !run.Bound) || run.sawGate || p.z<69.5f || Mathf.Abs(p.x-15)>3.8f || p.z>78)return;
            Vector3 door=wing.transform.TransformPoint(15,5,77.23f);
            if(Vector3.Dot(motor.cam.forward,(door-motor.cam.position).normalized)<.4f)return;
            if(DawnSeals.Open)run.sawGate=true;
            else if(!Whisper(ref run.sawGate,"SealedWay","This must be the way out… but it's sealed shut."))return;
            Campaign.Save();
            PlayerMessage.Show(run.Bound ? DawnSeals.Clue : "Five empty sockets   ·   Bind at the shrine");
        }

        void Opening(Vector3 p)
        {
            if(!guide)return;
            string use=PlayerInteractor.KeyName(guide.key);
            if(Campaign.Run.stage==Campaign.Stage.Cell)
            {
                if(elapsed>6)Whisper(ref boneVoice,"Bone","That bone… might fit the lock.");
                if(elapsed>8)guide.Teach(Lesson.Hand,"The prisoner’s hand",use,"Take a finger bone");
                return;
            }
            if(Campaign.Run.stage==Campaign.Stage.Pick)
            {
                if(elapsed>2.8f)guide.Teach(Lesson.Lock,"Face the cell door",use,"Pick the lock with the bone");
                return;
            }
            if(!wing.grille.IsOpen)
            {
                if(p.z>11 && Mathf.Abs(p.x-3)<1.5f)
                    guide.Teach(Lesson.Lever,"Raise the portcullis",use,"Pull the lever beside the gate");
                return;
            }
            if(barsAt<0)
            {
                barsAt=Time.time;
                guide.LearnedNow(Lesson.Lever);
            }
            wing.ListenForSteps(p);
            if(Campaign.Prisoner)
            {
                if(Time.time-barsAt>1.07f)Whisper(ref weaponVoice,"Weapon","I need to find a weapon.");
                if(p.z>22 || Time.time-barsAt>12)guide.Teach(Lesson.Blade,"The blade in the skull",use,"Pull the dagger free");
                return;
            }
            if(!wing.lookout || wing.lookout.IsDead)
            {
                if(fallenAt<0)fallenAt=Time.time;
                if(p.z<30 && Time.time-fallenAt>.7f && GetComponent<CampaignInventory>().Items.missingShield)
                    Whisper(ref shieldVoice,"Shield","His shield!");
            }
            else if(Time.time-armedAt<14)
                guide.Teach(Lesson.Attack,"Hold MMB for a heavy strike","LMB","Attack with the dagger");
            if(p.z>22 && p.z<40 && !GetComponent<CampaignInventory>().Items.missingShield &&
                (!wing.SafeToPull || p.z<30))
                guide.Teach(Lesson.Block,"Block just before impact to parry","RMB","Hold to block");
            if(p.z<29)return;
            if(wing.drain && !wing.drain.IsOpen)
            {
                if(!wing.SafeToPull)return;
                if(clearedAt<0)clearedAt=Time.time;
                if(!drainVoice && Time.time-clearedAt>.75f && (new Vector2(p.x-7.63f,p.z-36)).sqrMagnitude<7.84f)
                {
                    Whisper(ref drainVoice,"Grate","A draught… behind that grate.");
                    if(drainVoice && wing.prisonEffects)wing.prisonEffects.GrateDraught(wing);
                }
                if(p.x<10.8f && Mathf.Abs(p.z-36)<1.9f)
                    guide.Teach(Lesson.Pull,"Face the grate",use,"Hold and step backwards");
                return;
            }
            if(p.x>6 && p.x<10 && Mathf.Abs(p.z-36)<1.7f && !motor.IsCrouching)
                guide.Teach(Lesson.Crawl,"Crawlway",PlayerInteractor.KeyName(motor.crouchKey),"Hold to crouch and enter");
            if(wing.outlet && !wing.outlet.IsOpen && p.x<-.6f && p.z<31.55f)
                guide.Teach(Lesson.Push,"Face the exit grate",use,"Hold and move forward");
            if(p.z>55.6f && p.x>5 && p.x<8.8f && !guide.Learned(Lesson.Vines) && wing.GetComponentInChildren<VineBarrier>())
                guide.Teach(Lesson.Vines,"Aim at each vine","LMB","Cut a path through");
            if(wing.medicine && p.x<-.65f && p.z>31.64f && p.z<40)
                Whisper(ref draughtVoice,"Draught","A healing draught.");
        }
    }
}
