using UnityEngine;

namespace DungeonGen
{
    internal static partial class Alchemy
    {
        internal static bool ResistPoison(Component victim)=>Active(victim,Tonic.Purity) || Use(victim,Tonic.Clearvein);

        // Process the actual delivery before guard and poise. Only a confirmed hit can
        // pay back health, and an ongoing ailment never counts as another weapon hit.
        internal static CampaignInventory Modify(Health victim,ref DamageInfo hit,bool periodic)
        {
            if(!Campaign.Active || Campaign.Run.stage!=Campaign.Stage.Expedition)return null;
            var kind=Campaign.Run.tonic;
            if(kind==Tonic.None)return null;
            bool strike=hit.type is DamageType.Melee or DamageType.Projectile;
            if(victim.TryGetComponent<CampaignPlayer>(out _))
            {
                switch(kind)
                {
                    case Tonic.Ironhide:
                        hit.amount=Mathf.Max(0,hit.amount-(strike?2:0))*.75f;
                        break;
                    case Tonic.Stoneblood:
                        hit.poiseDamage*=.35f;
                        hit.impulse*=.35f;
                        break;
                    case Tonic.Emberguard when hit.type==DamageType.Burn || hit.element==WeaponDefinition.Power.Flame:
                        hit.amount*=.3f;
                        break;
                    case Tonic.Purity:
                        if(hit.type==DamageType.Venom)hit.amount=0;
                        else if(hit.affliction is Affliction.Disease or Affliction.Curse)hit.amount*=.25f;
                        break;
                }
                return null;
            }
            if(periodic || !strike || !hit.instigator ||
                !hit.instigator.TryGetComponent<CampaignInventory>(out var source) || !PlayerMelee.Creature(victim))return null;
            switch(kind)
            {
                case Tonic.Berserker when hit.type==DamageType.Melee: hit.amount*=1.30f;break;
                case Tonic.Deadeye when hit.type==DamageType.Projectile && !hit.spell: hit.amount*=1.35f;break;
                case Tonic.Arcane when hit.spell: hit.amount*=1.30f;break;
                case Tonic.Bloodthorn: return source;
            }
            return null;
        }
    }

    internal sealed partial class CampaignInventory
    {
        float nextSiphon;
        internal void Siphon(float damage)
        {
            if(Time.time<nextSiphon)return;
            nextSiphon=Time.time+.5f;
            GetComponent<Health>().Heal(Mathf.Min(3,damage));
        }
    }
}
