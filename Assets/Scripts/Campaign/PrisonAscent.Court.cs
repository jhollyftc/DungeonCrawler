using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class PrisonAscent
    {
        WardenGate grille;
        RuskMantle remains;
        CampaignAction keyLoot,bladeLoot;
        Renderer droppedBlade;
        internal CampaignAction KeysAction=>keyLoot;
        internal CampaignAction SwordAction=>bladeLoot;
        internal const string KeysPrompt="Take Rusk’s keys";
        internal const string SwordPrompt="Take Rusk’s Greatsword";
        bool NeedsKeys=>SearchPending && plan.Office!=null && !run.gear.OfficeKey;

        void PrepareCourt()
        {
            if(run.depth!=DepthAtlas.WardenDepth)return;
            var port=plan.Office;
            grille=port?.room.Gate;
            if(run.Guarded)Summon();
            else if(run.gear.ruskFallen)RestoreRusk();
            if(!grille)return;

            // Derive old saves from the player's position. A saved sealed
            // encounter also survives a safe-spawn fallback outside the room.
            bool inside=grille.Inside(transform.position);
            bool done=run.Saw(StoryBeat.WetInk);
            run.courtSealed=!done && (inside || run.memory?.courtSealed==true);
            if(run.courtSealed && !inside)
            {
                var controller=GetComponent<CharacterController>();
                controller.enabled=false;
                transform.SetPositionAndRotation(port.room.transform.TransformPoint(0,.99f,OfficePort.Threshold+1.4f),port.rotation);
                controller.enabled=true;
                Physics.SyncTransforms();
            }
            grille.Set(done,run.courtSealed,true);
            if(run.Guarded)StandWatch(!run.courtSealed);
            if(!done && !run.courtSealed)
                grille.Control.OnPulled+=WarnOnEntry;
        }

        void WarnOnEntry()=>PlayerMessage.Show("The gate will fall behind you. Find the Warden’s register to leave.");

        void StandWatch(bool waiting)
        {
            // Keep the guard visible before entry without letting either side
            // land shots through the bars or pull him out into the passage.
            Warden.damageLocked=waiting;
            Warden.GetComponent<NpcBrain>().enabled=!waiting;
            senses.enabled=!waiting;
            if(!waiting)senses.ForceAlert(transform.position,1);
        }

        void UpdateCourt()
        {
            if(grille)
            {
                if(run.Saw(StoryBeat.WetInk))
                {
                    if(!grille.IsOpen)
                    {
                        grille.Set(true,false);
                        PlayerMessage.Show("The portcullis rises.");
                    }
                    run.courtSealed=false;
                }
                else if(!run.courtSealed && grille.Clear && grille.Inside(transform.position))
                {
                    run.courtSealed=true;
                    grille.Set(false,true);
                    travel.SealCourt();
                    if(run.Guarded)StandWatch(false);
                    travel.Checkpoint();
                }
            }
            if(!remains || (!keyLoot && !bladeLoot))return;
            // Trigger colliders live outside the ragdoll. Settling its rigid
            // bodies must never disable the player's loot targets.
            if(keyLoot)keyLoot.transform.position=remains.Hips.position+Vector3.up*.12f;
            if(bladeLoot && droppedBlade)
                bladeLoot.transform.position=droppedBlade.bounds.center+Vector3.up*.09f;
        }

        void RestoreRusk()
        {
            var room=plan.Office?.room;
            var spot=room?room.transform.TransformPoint(0,0,OfficePort.CourtZ+1.65f):center;
            var turn=room?room.transform.rotation*Quaternion.Euler(0,180,0):Quaternion.LookRotation(facing);
            if(run.memory is {wardenFallen:true} saved &&
                (saved.wardenPosition-spot).sqrMagnitude<225 && (!grille || grille.Inside(saved.wardenPosition)))
            {
                spot=saved.wardenPosition;
                turn=Quaternion.Euler(0,saved.wardenYaw,0);
            }
            var body=Instantiate(Resources.Load<GameObject>("WardenRusk"),spot,turn);
            body.name="Warden Rusk";
            Warden=body.GetComponent<Health>();
            body.GetComponent<RuskMantle>().RestoreRemains(run.gear.ruskKeysTaken,run.gear.ruskSwordTaken);
            OfferLoot();
        }

        void OfferLoot()
        {
            remains=Warden.GetComponent<RuskMantle>();
            CampaignAction Offer(string label,float radius)
            {
                var go=new GameObject(label){layer=LayerMask.NameToLayer("Props")};
                go.transform.SetParent(remains.transform,false);
                go.transform.position=remains.Hips.position;
                var hit=go.AddComponent<SphereCollider>();
                hit.radius=radius;
                hit.isTrigger=true;
                var action=go.AddComponent<CampaignAction>();
                action.kind=CampaignAction.Kind.WardenLoot;
                action.label=label;
                return action;
            }
            if(!run.gear.ruskKeysTaken)keyLoot=Offer(KeysPrompt,.43f);
            if(!run.gear.ruskSwordTaken)
            {
                bladeLoot=Offer(SwordPrompt,.31f);
                droppedBlade=remains.Sword.GetComponent<Renderer>();
            }
        }

        internal void LootWarden(CampaignAction action)
        {
            if(!action || !action.gameObject.activeSelf || !Campaign.Active || Campaign.Run!=run ||
                !remains || !Warden.IsDead || player.IsDead || FloorTransition.Active || Hitstop.Paused ||
                (action.transform.position-transform.position).sqrMagnitude>2.8f*2.8f)return;
            var bag=GetComponent<CampaignInventory>();
            if(!bag.ReadyForRecall)return;
            string message;
            if(action==keyLoot && !run.gear.ruskKeysTaken)
            {
                run.gear.ruskKeysTaken=true;
                remains.HideKeys();
                keyLoot=null;
                message="Rusk’s keys";
                if(SearchPending)Notice(message,Objective,Trail,5);
            }
            else if(action==bladeLoot && !run.gear.ruskSwordTaken)
            {
                var blade=Possession.New(RuskBlade.Key);
                if(!blade.Weapon)return;
                var items=bag.Items;
                string destination;
                // Bind the unique blade as soon as it is claimed. Death and
                // banking then use the same insurance as other bound equipment.
                var home=run.gear.home;
                if((!items.spare.Empty && items.Full) || (!home.spare.Empty && home.Full))
                {
                    run.gear.stored.Add(blade);
                    destination="Sent to your stash";
                }
                else
                {
                    if(home.spare.Empty)home.spare=blade;
                    else home.pack.Add(blade);
                    if(items.spare.Empty){items.spare=blade;destination="4 to swap";}
                    else {items.pack.Add(blade);destination="I to equip";}
                }
                run.gear.ruskSwordTaken=true;
                remains.HideSword();
                bladeLoot=null;
                message=blade.Label+"   ·   "+destination;
            }
            else return;
            action.gameObject.SetActive(false);
            WorldCue.Latch.Play(action.transform.position,.54f,.9f);
            PlayerMessage.Show(message);
            if(!travel.Checkpoint())PlayerMessage.Show("Could not save the Warden’s loot.");
        }
    }
}
