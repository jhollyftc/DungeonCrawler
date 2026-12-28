using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // The etchings are projected onto uneven stone. Use the existing solid hit,
    // so the prompt cannot be selected through a closed gate.
    public sealed class PrisonReading : MonoBehaviour, IInteractable
    {
        static readonly List<PrisonReading> marks=new();
        static PrisonReading active;
        static AudioSource reader;
        static float until;
        int index;
        string caption;
        public string Prompt=>"Read inscription";
        internal bool IsReading=>active==this && Speaking;
        internal static bool Speaking=>active && Time.time<until;
        internal void Bind(int id,string words){index=id;caption=words;}
        void OnEnable()=>marks.Add(this);
        void OnDisable()
        {
            marks.Remove(this);
            if(active==this) StopReading();
        }
        static void StopReading()
        {
            if(reader)reader.Stop();
            active=null;
        }
        internal static PrisonReading At(Vector3 point)
        {
            foreach(var mark in marks)
            {
                if((point-mark.transform.position).sqrMagnitude>1.7f)continue;
                var p=mark.transform.InverseTransformPoint(point);
                if(Mathf.Abs(p.x)<.5f && Mathf.Abs(p.y)<.51f && Mathf.Abs(p.z)<.62f)return mark;
            }
            return null;
        }
        public void Interact(Transform interactor)
        {
            if(active==this && Speaking)return;
            StopReading();
            var clip=Resources.Load<AudioClip>(index<0?"Underkeep/Name":"Playtest/Cells/"+index.ToString("00"));
            if(!reader || reader.transform!=interactor)
                reader=interactor.GetComponent<PlayerFootsteps>() is PlayerFootsteps feet
                    ? feet.Voice() : interactor.gameObject.AddComponent<AudioSource>();
            active=this;
            until=Time.time+Mathf.Max(clip?clip.length:0,FieldHUD.ReadingTime(caption));
            if(index<0)interactor.GetComponent<CampaignPlayer>()?.Quiet();
            if(clip)reader.PlayOneShot(clip,index<0?.78f:.52f);
        }
        void LateUpdate()
        {
            if(active!=this)return;
            if(!Speaking || CoopSession.Down || FloorTransition.Active){StopReading();return;}
            if(!FieldHUD.Hidden)FieldHUD.Caption(caption,Mathf.Clamp01((until-Time.time)*3),true);
        }
    }
}
