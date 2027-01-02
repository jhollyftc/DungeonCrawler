using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    [DefaultExecutionOrder(180)]
    internal sealed partial class CampaignPlayer : MonoBehaviour
    {
        CampaignWing wing;
        internal Transform BowBench=>wing?wing.BowBench:null;
        Health hp;
        CampaignInventory inventory;
        PotionBelt belt;
        Vector3 landing;
        FirstPersonController motor;
        CharacterController body;
        float elapsed;
        bool busy, entered, informed, stairHint;

        internal void Setup(CampaignWing lower, Vector3 upper)
        {
            wing = lower;
            body=GetComponent<CharacterController>();
            if(wing)wing.AllowPassage(body);
            landing = upper;
            motor = GetComponent<FirstPersonController>();
            guide=GetComponentInChildren<PlayerInteractor>();
            hp = GetComponent<Health>();
            if (!TryGetComponent(out belt)) belt = gameObject.AddComponent<PotionBelt>();
            hp.OnDied += OnDeath;
            inventory = gameObject.AddComponent<CampaignInventory>();
            ApplySoul();
            hp.SetVitality(Campaign.Run.tonic==Tonic.Vitality);
            var run = Campaign.Run;
            gameObject.AddComponent<SoulTravel>().Setup(wing,landing);
            if (run.stage == Campaign.Stage.Expedition)
            {
                if(wing && run.Bound)wing.Ignite();
                run.carried.Apply(gameObject);
                inventory.Restore();
                hp.SyncLife(run.health);
                GetComponent<PlayerMana>().RestoreMana(run.mana);
                return;
            }
            if(run.arrived)
            {
                transform.rotation=wing.transform.rotation;
                motor.FaceOpening(0);
                run.secured.Apply(gameObject);
                inventory.Restore();
                hp.SyncLife(run.health);
                GetComponent<PlayerMana>().RestoreMana(run.mana);
            }
            else if (run.Bound)
            {
                transform.rotation=wing.transform.rotation;
                run.secured.Apply(gameObject);
                inventory.Restore();
                wing.Ignite();
                if(FloorTransition.RestoreBinding(wing,motor,body))StartCoroutine(AfterBinding());
                if(run.onFoot || run.linked){hp.SyncLife(run.health);GetComponent<PlayerMana>().RestoreMana(run.mana);}
            }
            else
            {
                belt.RestoreSupplies(0,0,0);
                GetComponent<PlayerLoadout>().SetPrisoner(true);
                transform.rotation = wing.transform.rotation*Quaternion.Euler(0,16,0);
                motor.FaceOpening(27);
            }
        }

        internal void EnterStreamedDepth(CampaignWing passage,Vector3 start)
        {
            wing=passage;
            landing=start;
            if(wing){wing.AllowPassage(body);wing.Ignite();}
        }

        internal bool Walkable => wing && wing.Connected;
        internal bool HandsFree => !DepthCrossing.Streaming && !busy && !hp.IsDead && !FloorTransition.Active;
        FirstFuneral funeral;
        internal bool InSanctuary => Campaign.Active && Campaign.Run.Bound && wing && wing.gameObject.activeInHierarchy && wing.Inside(transform.position);
        internal bool Sheltered => FloorTransition.Active || InSanctuary;

        void OnDestroy() { if (hp) hp.OnDied -= OnDeath; }

        void OnDeath(DamageInfo damage)
        {
            if (!Campaign.Active) return;
            int from = Campaign.Run.depth;
            StopAllCoroutines();
            busy = true;
            Campaign.Died();
            StartCoroutine(Return(from));
        }

        IEnumerator Return(int depth)
        {
            PlayerMessage.Show(Campaign.Run.Bound ? "Unsecured finds lost   ·   Returning to Sanctuary" : Campaign.Run.arrived ? "Returning to the Chapel" : "The cell calls you back");
            yield return new WaitForSecondsRealtime(1.25f);
            while (FloorTransition.Active) yield return null;
            FloorTransition.Begin(depth,1,Campaign.Run.seed,.7f);
        }

        void Update()
        {
            if (!Campaign.Active || hp.IsDead || FloorTransition.Active || Time.timeScale <= 0) return;
            var brew=Campaign.Run;
            if(brew.Bound && !brew.trial && FieldMaterials.Outside && !DepthCrossing.Streaming &&
                SoulProgress.Live is {} soul)
            {
                int grant=soul.Enter(brew.MapDepth);
                if(grant>0)PlayerMessage.Show($"New depth   ·   +{grant} secured soul fragments");
            }
            if(brew.tonicSeconds>0 && brew.stage==Campaign.Stage.Expedition && !InSanctuary &&
                !DepthCrossing.Streaming && !Hitstop.Paused && !inventory.Open)
            {
                brew.tonicSeconds=Mathf.Max(0,brew.tonicSeconds-Time.deltaTime);
                if(brew.tonicSeconds==0)
                {
                    PlayerMessage.Show(brew.tonic+" has faded");
                    brew.tonic=Tonic.None;
                    hp.SetVitality(false);
                }
            }
            if(!wing)return;
            elapsed += Time.deltaTime;
            var run = Campaign.Run;
            if(busy)return;
            var local=wing.transform.InverseTransformPoint(transform.position);
            if(run.trial && wing.destination)
            {
                var hall=wing.destination;
                // Dress the far end before the ward or the approach is visible.
                // Arrival still banks the kit and starts combat at the usual threshold.
                if(!funeral && !CoopSession.Live)funeral=FirstFuneral.Prepare(hall,gameObject);
                var approach=hall.transform.InverseTransformPoint(transform.position);
                if(Mathf.Abs(approach.x-3)<1.72f && Mathf.Abs(approach.y)<3 && Mathf.Abs(approach.z-46.5f)<5)
                {
                    hall.AllowPassage(body);
                    if(approach.z>48)
                    {
                        Campaign.ReachSanctuary(gameObject);
                        wing=hall;
                        local=approach;
                    }
                }
            }
            if(Mathf.Abs(local.x-19.5f)<4 || Mathf.Abs(local.z-46.5f)<4)wing.AllowPassage(body);
            if(run.Prison && !run.trial)Opening(local);
            if(!stairHint && run.Bound && !run.linked && run.stage==Campaign.Stage.Sanctuary &&
                local.x>20 && local.x<23 && local.z<59 && local.z>56)
            {
                stairHint=true;
                PlayerMessage.Show(run.LegacyWalk?"The Lower Cells":"Down to Depth 2   ·   The Gaolers’ Walk");
            }
            if(run.Prison && !run.trial && run.stage==Campaign.Stage.Escape && local.z>55.5f && local.x>16)
            {
                if(Campaign.Prisoner)return;
                GetComponent<SoulTravel>().StartTrial();
                if(!wing.Connected)wing.Transfer(body,landing);
                return;
            }
            if(run.arrived && !funeral && !CoopSession.Live)
                funeral=FirstFuneral.Prepare(wing,gameObject);
            if(run.arrived && !run.collapsed && local.z>48 && local.z<70 && local.x<10)
                wing.Collapse(motor);
            if(run.Bound && !run.linked && run.MapDepth<=2 && wing.Connected)
            {
                float border=run.LegacyWalk?19.5f:48;
                if(Mathf.Abs(local.z-(run.LegacyWalk?63:57))<1.65f && Mathf.Abs(local.x-border)<1.6f)
                {
                    var travel=GetComponent<SoulTravel>();
                    if(run.stage==Campaign.Stage.Sanctuary && local.x>border+.12f)
                    {
                        travel.WalkOut();
                        PlayerMessage.Show("Depth "+run.depth+"   ·   "+PrisonAscent.Name(run.depth));
                    }
                    else if(run.stage==Campaign.Stage.Expedition && local.x<border-.12f && travel.WalkHome())
                    {
                        PlayerMessage.Show("Sanctuary   ·   Finds secured");
                        entered=true;
                    }
                }
            }
            if(run.stage==Campaign.Stage.Expedition)return;
            ListenInSanctuary(local);
            if (!entered && Sheltered)
            {
                entered = true;
                if (run.Bound)
                {
                    PlayerMessage.Show(run.linked ? "Finds secured   ·   Return portal on the right" :
                        "Sanctuary   ·   Recall gem   " + run.charge + "%");
                    informed = true;
                }
                else PlayerMessage.Show("Sanctuary");
            }
        }

        internal void Use(CampaignAction action)
        {
            if (busy || (!wing && action.kind!=CampaignAction.Kind.Part) || hp.IsDead || !Campaign.Active || FloorTransition.Active || Time.timeScale <= 0) return;
            var run = Campaign.Run;
            switch (action.kind)
            {
                case CampaignAction.Kind.Part:
                    GetComponent<CampaignInventory>().Recover(action);
                    break;
                case CampaignAction.Kind.Fixture:
                    GetComponent<CampaignInventory>().UseFixture(action,wing.Smithy);
                    break;
                case CampaignAction.Kind.Gate:
                    wing.PlaceSeal(this);
                    break;
                case CampaignAction.Kind.Ruin:
                    PlayerMessage.Show(action.detail);
                    break;
                case CampaignAction.Kind.Bench:
                    if(!run.Bound)PlayerMessage.Show("Bind at the shrine to use the workbench");
                    else GetComponent<CampaignInventory>().Show(bench:true);
                    break;
                case CampaignAction.Kind.Bone:
                    if (run.stage != Campaign.Stage.Cell) return;
                    guide?.LearnedNow(Lesson.Hand);
                    run.stage = Campaign.Stage.Pick;
                    Campaign.Save();
                    action.gameObject.SetActive(false);
                    wing.FoundPick();
                    PlayerMessage.Show("Finger bone   ·   It might turn the lock");
                    Quiet();
                    elapsed = 1;
                    break;
                case CampaignAction.Kind.Arm:
                    if (run.stage != Campaign.Stage.Escape || !Campaign.Prisoner) return;
                    if(GetComponent<PlayerCarry>().HandsBusy){PlayerMessage.Show("Free your hands first");return;}
                    if(weaponVoice && Time.time<ends)Quiet();
                    guide?.LearnedNow(Lesson.Blade);
                    armedAt=Time.time;
                    Campaign.TakeKnife(gameObject);
                    wing.FreeBlade();
                    action.gameObject.SetActive(false);
                    PlayerMessage.Show("Prison dagger acquired");
                    break;
                case CampaignAction.Kind.Bind:
                    if (run.Bound) { if(!inventory.Show(shrine:true))Explain(); return; }
                    if (!run.arrived || run.stage != Campaign.Stage.Escape || !wing.Inside(transform.position)) return;
                    if(!run.brothersDefeated && !CoopSession.Live){PlayerMessage.Show(FirstFuneral.Hint);return;}
                    if(funeral)funeral.Cleanse();
                    guide?.LearnedNow(Lesson.Bind);
                    Campaign.Bind(gameObject);
                    wing.Ignite();
                    wing.shrine.Awaken();
                    StartCoroutine(Binding());
                    break;
                case CampaignAction.Kind.Stairs:
                    if(run.linked) { GetComponent<CampaignInventory>().Show(retire:true); return; }
                    if (!run.Bound) { PlayerMessage.Show("Bind at the shrine first"); return; }
                    if (!informed) { Explain(); return; }
                    GetComponent<CampaignInventory>().Show(routes:true);
                    break;
            }
        }

        void Explain()
        {
            informed = true;
            PlayerMessage.Show("Death brings you back here. Unsecured finds are lost.");
        }

        IEnumerator Binding()
        {
            busy = true;
            var gem = RecallJewel.Form(wing.Altar);
            PlayerMessage.Show("Bound to Sanctuary   ·   Offer 8 soul fragments at the altar");
            for (float t=0; t<3; t+=Time.deltaTime)
            {
                wing.Shine(Mathf.SmoothStep(0,1,t/1.35f));
                gem.Reveal(t, motor.cam.position + motor.cam.forward*.5f - Vector3.up*.21f);
                yield return null;
            }
            Destroy(gem.gameObject);
            // A fresh map is needed only once, when the shrine awakens. Keep
            // the walk from the last room through the collapse entirely live.
            if(wing.arrivalWing && FloorTransition.BindAt(wing,motor))yield break;
            yield return AfterBinding();
        }

        IEnumerator AfterBinding()
        {
            while(FloorTransition.Active)yield return null;
            PlayerMessage.Show("Recall gem received   ·   Fully charged");
            yield return new WaitForSeconds(2.45f);
            Explain();
            busy = false;
            yield return new WaitForSeconds(7);
            if (wing && Sheltered && !busy) PlayerMessage.Show("Stash on the left   ·   Follow the light through the right arch");
        }

        internal void Launch(int depth)
        {
            var r=Campaign.Run;
            if(!HandsFree || !Sheltered || !r.CanStart(depth))return;
            if(depth==2 && wing.Connected && !r.LegacyWalk){PlayerMessage.Show("Take the long stair through the ward");return;}
            int seed=r.onFoot ? r.Landing(depth)?.seed??DungeonExitPortal.DeriveSeed(r.seed,depth) : r.seed;
            if(!FloorTransition.Begin(1,depth,seed,.62f))return;
            Campaign.Depart(gameObject,depth,seed);
        }

        void LateUpdate()
        {
            if(Campaign.Active && hp && !hp.IsDead)WhisperCaption();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Campaign.Active || !wing || FloorTransition.Active) return;
            if (Campaign.Run.stage == Campaign.Stage.Cell && elapsed < 1.8f)
            {
                float lid = Screen.height*.52f*Mathf.SmoothStep(1,0,elapsed/1.8f);
                GUI.DrawTexture(new Rect(0,0,Screen.width,lid),Texture2D.blackTexture);
                GUI.DrawTexture(new Rect(0,Screen.height-lid,Screen.width,lid),Texture2D.blackTexture);
            }

        }
    }
}
