using UnityEngine;

namespace DungeonGen
{
    // Attached once to a generated combatant. Decorative remains, summons and
    // training actors never opt in. Spawn randomness is separate from live combat.
    internal sealed class DepthCombat : MonoBehaviour
    {
        internal DepthBalance rules;
        internal Family family;
        internal float weaponBonus, plating;
        internal bool splitting, innate;
        internal string carried;
        internal string kit="ordinary";
        static WeaponDefinition[] arsenal;
        internal static float Frequency(int depth,int start,float ceiling) =>
            depth<start ? 0 : Mathf.Lerp(.14f,ceiling,Mathf.InverseLerp(start,20,depth));

        void Outfit(System.Random rng)
        {
            if(TryGetComponent<SkeletonGuard>(out _))
                foreach(var mesh in GetComponentsInChildren<MeshRenderer>(true))
                    if(mesh.name=="Sword" && mesh.transform.parent.name.EndsWith("RightHand"))
                        carried="WatchSword";
            int d=rules.d;
            double roll=rng.NextDouble();
            if(family==Family.Kobold && roll<Frequency(d,5,.58f))
            {
                bool heavy=d>=12 && rng.NextDouble()<.55;
                var rig=GetComponent<KoboldBodyLanguage>();
                if(!FieldForge.Equip(rig,heavy))return;
                plating=heavy?.16f:.10f;
                if(!rig.pike)
                {
                    kit=heavy?"veteran armor":"scout armor";
                    return;
                }
                GetComponent<NpcBrain>().engageDistance=1.57f;
                carried="Burrowthorn";
                kit=heavy?"veteran spear":"scout spear";
            }
            else if(family==Family.Goblin && roll<Frequency(d,6,.44f))
            {
                var selector=GetComponentInChildren<RandomMeshSelector>(true);
                if(!selector || selector.meshObjects==null)return;
                var candidates=System.Array.FindAll(selector.meshObjects,o=>o &&
                    (o.name.ToLowerInvariant().Contains("hammer") || o.name.ToLowerInvariant().Contains("mace") ||
                     o.name.ToLowerInvariant().Contains("sword")));
                if(candidates.Length==0)return;
                var blade=candidates[rng.Next(candidates.Length)];
                selector.preferred=System.Array.IndexOf(selector.meshObjects,blade);
                selector.RandomizeMesh();
                blade.transform.localScale*=1.12f;
                var renderer=blade.GetComponent<MeshRenderer>();
                var accent=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(accent);
                accent.SetColor("_BaseColor",new Color(.72f,.86f,1f));
                renderer.SetPropertyBlock(accent);
                kit="tempered "+blade.name;
                weaponBonus=blade.name.ToLowerInvariant().Contains("sword")?.06f:.10f;
            }
            else if(TryGetComponent<SkeletonGuard>(out _) && roll<Frequency(d,8,.42f))
            {
                bool hammer=rng.Next(2)==0;
                if(!FieldForge.Reforge(transform,hammer))return;
                carried=hammer?"WatchHammer":"WatchMace";
                kit=hammer?"watch hammer":"flanged mace";
                weaponBonus=hammer?.11f:.07f;
            }
            else if(family==Family.Slime && roll<Frequency(d,6,.50f) && TryGetComponent<SlimeCombat>(out var gel))
            {
                if(d>=10 && rng.Next(2)==0){splitting=true;kit="split slam";return;}
                arsenal??=System.Array.FindAll(Resources.LoadAll<WeaponDefinition>("Arsenal"),
                    w=>w.power==WeaponDefinition.Power.Flame || w.power==WeaponDefinition.Power.Frost);
                if(arsenal.Length==0)return;
                var item=arsenal[rng.Next(arsenal.Length)];
                gel.Infuse(item);
                if(gel.Infusion){innate=true;kit="gel "+item.power;}
            }
        }
        float energy,last,next,decision,expires;
        bool light,repeat;
        int seed;
        bool prize;
        static float flankAt;
        static Transform flankTarget;
        internal static void Install(Transform mob,int depth,bool boss=false)
        {
            if(mob.TryGetComponent<DepthCombat>(out _) || !mob.TryGetComponent<Health>(out var hp) ||
               hp.fragile || hp.max<=1)return;
            var state=mob.gameObject.AddComponent<DepthCombat>();
            var b=state.rules=new DepthBalance(depth);
            state.energy=b.Reserve;
            var guard=mob.GetComponent<GoblinBodyLanguage>();
            var f=state.family=boss?Family.Boss:guard?Family.Goblin:
                mob.TryGetComponent<KoboldBodyLanguage>(out _)?Family.Kobold:
                mob.TryGetComponent<SlimeBodyLanguage>(out _)?Family.Slime:
                mob.TryGetComponent<SkeletonGuard>(out _) || hp.max>50?Family.Captain:
                mob.TryGetComponent<SkeletonBodyLanguage>(out _)?Family.Skeleton:Family.Beast;
            hp.max=Mathf.Round(hp.max*b.Life(f));
            hp.SyncLife(hp.max);
            if(guard)
            {
                guard.shieldChance=.23f+.31f*b.T;
                guard.parryChance=.17f+.20f*b.T;
                guard.dodgeChance=.24f+.20f*b.T;
                guard.feintChance=.06f+.22f*b.T;
            }
            if(mob.TryGetComponent<NpcBrain>(out var brain))brain.reactionTime=new Vector2(.24f,.44f)*(1-.42f*b.T);
            if(mob.TryGetComponent<NpcPerception>(out var eyes))
            {
                eyes.viewRadius*=1+.12f*b.T;
                eyes.sightGainPerSecond*=.91f+.28f*b.T;
            }
            if(mob.TryGetComponent<DungeonRat>(out var rat))rat.depthPace=b.Pace(f);
            if(mob.TryGetComponent<NpcLocomotion>(out var motion))motion.depthPace=b.Pace(f);
            if(mob.TryGetComponent<MeleeAttack>(out var swing))swing.depthPace=b.Pace(f);
            if(mob.TryGetComponent<Poise>(out var stance))
            {
                stance.regenPerSecond*=1+.15f*b.T;
                stance.breakResistance+=.22f*b.T;
            }
            var world=mob.GetComponentInParent<DungeonVisualizer>();
            if(world && !boss)state.Outfit(new System.Random(CreatureProfile.Rolls(mob,world,depth).Next()^0x213c));
            if(Campaign.Active && (world || boss))
            {
                int reward=boss?6:f==Family.Captain?2:CreatureProfile.Rolls(mob,world,depth).Next(100)<36?1:0;
                if(reward>0)hp.OnDied+=hit=>SoulProgress.Reward(state,hit,b.d,reward);
            }
            if(!world || boss || f==Family.Slime)return;
            var rng=CreatureProfile.Rolls(mob,world,depth);
            state.seed=rng.Next()^0x4b52;
            state.prize=rng.NextDouble()<b.Chance(f==Family.Captain?FindSource.Elite:FindSource.Common);
            // Goblins and sword guards release their existing hand mesh on death.
            if(!guard && (state.carried==null || f==Family.Kobold))hp.OnDied+=state.Spill;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool PrizeForTest {get=>prize;set=>prize=value;}
#endif
        internal bool Drop(GameObject item,WeaponDefinition w)
        {
            if(!prize)return false;
            prize=false;
            var pickup=item.AddComponent<WeaponPickup>();
            pickup.weapon=w;
            rules.Dress(pickup,seed);
            return true;
        }
        void Spill(DamageInfo blow)
        {
            if(!prize || !blow.instigator || !blow.instigator.GetComponentInParent<PlayerWeaponSlots>())return;
            prize=false;
            var w=carried!=null?GearBook.Lookup(carried):CampaignArsenal.FindInWild(transform,seed);
            if(!w || !w.worldPrefab)return;
            var pickup=Instantiate(w.worldPrefab,transform.position+Vector3.up*.48f,Quaternion.identity);
            if(carried=="Burrowthorn" && TryGetComponent<KoboldBodyLanguage>(out var rig) && rig.pike)
                rig.pike.gameObject.SetActive(false);
            rules.Dress(pickup.GetComponent<WeaponPickup>(),seed);
        }
        internal static void Resolve(Health target,ref DamageInfo hit,bool periodic)
        {
            if(periodic || hit.amount<=0 || hit.type is not (DamageType.Melee or DamageType.Projectile))return;
            if(target.TryGetComponent<DepthCombat>(out var foe))
            {
                float dex=0;
                if(Campaign.Active && hit.instigator && hit.instigator.GetComponentInParent<CampaignPlayer>())
                {
                    if(hit.spell)hit.amount*=1+.2f*SoulProgress.Value(AttributePath.Spirit);
                    else
                    {
                        dex=SoulProgress.Value(AttributePath.Dexterity);
                        if(hit.type==DamageType.Projectile)hit.amount*=1+.15f*dex;
                    }
                }
                if(hit.roll.depth>0 || dex>0)hit.amount*=hit.roll.Strike(Random.value,Random.value,.05f*dex);
                if(!hit.spell)hit.amount*=foe.rules.Taken(foe.family,hit.roll.Pierce)*(1-foe.plating*(1-hit.roll.Pierce));
                hit.poiseDamage*=1-.14f*foe.rules.T;
            }
            else if(hit.instigator && target.TryGetComponent<PlayerWeaponSlots>(out _) &&
                hit.instigator.GetComponentInParent<DepthCombat>() is DepthCombat source)
            {
                if(hit.type==DamageType.Melee)hit.amount*=1+source.weaponBonus;
                hit.amount=source.rules.Hit(source.family,hit.amount,source.rules.Crit>0?Random.value:1,target.max);
            }
        }

        bool Pay(float now,float cost)
        {
            energy=Mathf.Min(rules.Reserve,energy+(now-last)*rules.Regen);
            last=now;
            if(energy<cost)return false;
            energy-=cost;
            return true;
        }
        internal float Recovery()=>Pay(Time.time,12)?0:.52f;
        internal bool Brace()=>Pay(Time.time,14);
        internal bool Respond(bool observed,bool windup,ref bool quick,ref bool repeated)
        {
            float now=Time.time;
            if(observed && now>=next && expires<now)
            {
                light=quick;
                repeat=repeated && rules.d>=7;
                decision=now+rules.Reaction;
                expires=decision+.12f;
            }
            if(!windup){expires=0;return false;}
            if(now<decision || now>expires || expires==0)return false;
            expires=0;
            quick=light;
            repeated=repeat;
            next=now+rules.Rest;
            return Random.value<rules.Read(repeat) && Pay(now,21);
        }
        internal float AttackDelay(Transform target,bool opening)
        {
            float now=Time.time;
            float pause=0;
            if(rules.d>=11 && opening && Random.value<rules.Counter)pause-=.14f;
            if(rules.d>=15)
            {
                if(flankTarget==target && now<flankAt)pause+=.32f;
                flankTarget=target;
                flankAt=now+.31f;
            }
            return pause;
        }
    }
}
