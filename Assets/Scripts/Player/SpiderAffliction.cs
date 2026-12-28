using UnityEngine;

namespace DungeonGen
{
    public sealed class SpiderAffliction : MonoBehaviour
    {
        Health victim;
        FirstPersonController motor;
        GameObject source;
        bool fromSpores;
        float webEnd,webReady,tick;
        int doses;
        internal float Web=>Mathf.Clamp01((webEnd-Time.time)/1.55f);
        internal int Doses=>doses;
        internal static SpiderAffliction For(Health hp)
        {
            if(!hp.TryGetComponent<SpiderAffliction>(out var status))
                status=hp.gameObject.AddComponent<SpiderAffliction>();
            status.victim=hp;
            status.motor=hp.GetComponent<FirstPersonController>();
            return status;
        }
        internal void Snare()
        {
            if(Time.time<webReady)return;
            webEnd=Time.time+1.55f;
            webReady=webEnd+2;
        }
        internal void Poison(GameObject attacker,bool spores=false)
        {
            if(Alchemy.ResistPoison(this))return;
            if(doses==0)tick=Time.time+1;
            doses=4;
            source=attacker;
            fromSpores=spores;
        }
        void Update()
        {
            if(!victim || victim.IsDead){doses=0;webEnd=0;return;}
            // A reroll replaces the cave but retains the player. Spider venom
            // still runs its full course after the attacking spider dies.
            if(fromSpores && (!source || !source.activeInHierarchy))doses=0;
            if(Web>0 && motor)motor.RequestMoveScale(1-.53f*Mathf.SmoothStep(0,1,Web*3));
            if(doses>0 && Time.time>=tick){
                doses--;
                tick+=1;
                victim.TakePeriodicDamage(new DamageInfo{amount=1.5f,type=DamageType.Venom,
                    point=transform.position,direction=Vector3.down,instigator=source});
            }
        }
    }
}
