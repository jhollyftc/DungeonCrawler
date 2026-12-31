using UnityEngine;

namespace DungeonGen
{
    internal sealed partial class AnsweringKnock
    {
        RegisterOffice office;
        CampaignAction cupAction,oakAction;
        internal const string UseKey="Unlock with Rusk’s key";
        bool heardDrop;

        void PlaceOffice(OfficePort port)
        {
            office=port.room;
            var room=office.transform;
            ink.transform.SetPositionAndRotation(room.TransformPoint(RegisterOffice.Page+Vector3.up*.065f),room.rotation);
            if(!run.Saw(StoryBeat.OfficeOpened) && !run.Saw(StoryBeat.WetInk))
            {
                office.OakPanel.Lock();
                oakAction=Target(UseKey,office.Keyway.position-room.forward*.06f-Vector3.up*.13f,
                    new(.9f,1.12f,.16f),room.forward);
                oakAction.label=KeyPrompt;
                oakAction.gameObject.SetActive(true);
            }
            var remains=Instantiate(Resources.Load<GameObject>("Moss/Merrit"),room,false).transform;
            remains.name="Cell XVII remains";
            remains.localPosition=RegisterOffice.Manacles;
            var cup=remains.Find("Cup");
            var end=remains.Find("Within reach").position;
            // Leave the free hand and cup clear on the left.
            var hit=remains.gameObject.AddComponent<BoxCollider>();
            hit.center=new(.07f,.46f,-.47f);
            hit.size=new(.93f,.92f,.85f);
            heardDrop=run.Saw(StoryBeat.WetInk);
            if(run.Saw(StoryBeat.Matthias)){cup.position=end;return;}
            OfferAct(StoryBeat.Matthias,"Slide the cup within reach",null,cup.position+Vector3.up*.14f,
                room.forward,cup,1.03f,.45f,end);
            cupAction=offers[offers.Count-1].target;
            cupAction.gameObject.SetActive(heardDrop);
        }

        string KeyPrompt=>run.Guarded?"Locked   ·   Warden Rusk holds the key":
            run.gear.OfficeKey?UseKey:"Locked   ·   Search Rusk’s body";

        void UnlockOffice()
        {
            if(!oakAction || !oakAction.gameObject.activeSelf || (eye.position-oakAction.transform.position).sqrMagnitude>10)return;
            if(!run.gear.OfficeKey){PlayerMessage.Show(KeyPrompt);return;}
            PlayerLockpicking.Begin(ascent.GetComponent<PotionBelt>(),office.OakPanel,
                office.Keyway.position,office.Keyway.forward,ReleaseOffice);
        }

        bool ReleaseOffice()
        {
            if(!this || !oakAction || !run.gear.OfficeKey || !MossStory.Record(run,StoryBeat.OfficeOpened))return false;
            oakAction.gameObject.SetActive(false);
            WorldCue.Latch.Play(office.Keyway.position,.85f);
            PlayerMessage.Show("Unlocked   ·   Push the door open");
            return true;
        }

        void UpdateOffice()
        {
            if(oakAction && oakAction.gameObject.activeSelf)oakAction.label=KeyPrompt;
            if(run.Guarded)return;
            if(!heardDrop && cupAction && run.Saw(StoryBeat.WetInk))
            {
                heardDrop=true;
                cupAction.gameObject.SetActive(true);
                var drip=cupAction.gameObject.AddComponent<AudioSource>();
                drip.spatialBlend=.86f;drip.minDistance=3.6f;drip.maxDistance=11;
                drip.playOnAwake=false;
                AudioBus.Route(drip,null);
                drip.PlayOneShot(Resources.Load<AudioClip>("Memories/OfficeDrop"),.7f);
            }
        }
    }
}
