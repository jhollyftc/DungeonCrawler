#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Random=System.Random;

namespace DungeonGen
{
    internal sealed partial class DepthReviewProbe
    {
        static void RequireBalance(bool ok,string text)
        {
            if(!ok)throw new InvalidOperationException(text);
        }
        // Neutral first swing without hit-stop, animation cancellation or combo bonuses.
        static float Cycle(WeaponDefinition w,bool heavy)
        {
            if(w.form==WeaponDefinition.Form.Crossbow)return SiegeRig.Reload;
            if(w.form==WeaponDefinition.Form.Greatsword)return heavy?1.43f:.94f;
            if(w.form==WeaponDefinition.Form.Rapier)return w.tempo*(heavy?.81f:.448f);
            return (heavy?1:.6f)*w.tempo;
        }
        static IEnumerator BalanceReview()
        {
            Application.runInBackground=true;
            var rng=new Random(42719);
            float Sample()=>(float)rng.NextDouble();
            string dir=Path.Combine(Root,"Balance");
            Directory.CreateDirectory(dir);
            CheckEconomy(dir);
            StreamWriter Table(string name,string header)
            {
                var result=File.CreateText(Path.Combine(dir,name+".csv"));
                result.WriteLine(header);
                return result;
            }
            using var loot=Table("Loot","Depth,Source,ChancePct,StandardPct,LightenedPct,WeightedPct,FinePct,Attempts,Drops,Standard,Lightened,Weighted,Fine,UpgradesPct");
            using var weapons=Table("Weapons","Depth,Weapon,Form,Power,Move,RollMin,MeanRoll,RollMax,NormalHitMin,NormalHitMax,MeanWithCrit,CycleSeconds,BurstDPS,Stamina,DamagePerStamina,Mana,Reach,Poise,CritPct,CritFactor,Eligible");
            using var ai=Table("Creatures","Depth,Family,BaseHP,HP,MitigationPct,EHP,BaseHit,Hit,HitsSurvived,Pace,CritPct,ReactionSec,ReadPct,RepeatPct,Reserve,Regen,Rest,CounterPct,SightScale,StatusDuration,PoiseReceived");
            using var results=Table("Encounters","Depth,Family,Weapon,Loadout,Trials,Hits,Seconds,Incoming,SurvivePct,DefendedPct,StaminaWaitSeconds,DamagePerLanded");
            var catalog=Resources.LoadAll<WeaponDefinition>("Arsenal").Concat(Resources.LoadAll<WeaponDefinition>("Armoury"))
                .Where(w=>CampaignArsenal.Debut(w)>0 && w.name!=Craftsmanship.LostBlade && w.worldPrefab)
                .OrderBy(w=>w.name,StringComparer.Ordinal).ToArray();
            Check(catalog.Length>=25,"balance catalogue "+catalog.Length);
            bool spearAvailable=Resources.Load<GameObject>("Kobold/KoboldSpear");
            int attempts=0,duels=0,saves=0;
            var dummy=new GameObject("Balance health probe");
            var hp=dummy.AddComponent<Health>();hp.debugDamage=false;
            var defender=dummy.AddComponent<DepthCombat>();defender.family=Family.Captain;
            var ledger=new GearLedger();
            var families=new (Family id,int life,int attack)[]{
                (Family.Goblin,30,5),(Family.Kobold,30,6),(Family.Skeleton,18,16),(Family.Slime,24,6),
                (Family.Beast,18,7),(Family.Captain,65,12),(Family.Boss,118,18)};
            for(int d=1;d<=20;d++)
            {
                var b=defender.rules=new DepthBalance(d);
                var names=catalog.Where(w=>CampaignArsenal.Debut(w)<=d).ToArray();
                var sample=names.First(w=>w.Forgeable);
                foreach(FindSource src in Enum.GetValues(typeof(FindSource)))
                {
                    int[] count=new int[4];
                    int drops=0,up=0;
                    const int n=30000;
                    attempts+=n;
                    for(int i=0;i<n;i++)
                    {
                        if(Sample()>=b.Chance(src))continue;
                        var roll=b.Roll(sample,rng);
                        RequireBalance(roll.Valid && b.Allows(roll.cut,sample,roll.grade),"invalid roll");
                        count[(int)roll.grade]++;
                        drops++;
                        if(roll.Power>1.03f*(1+.019f*Mathf.Max(0,d-3)))up++;
                    }
                    var probs=new[]{100-b.Light-b.Weighted-b.Fine,b.Light,b.Weighted,b.Fine};
                    RequireBalance(probs.Sum()==100 && probs.Min()>0 && Math.Abs(drops/(float)n-b.Chance(src))<.013,"source rate "+d);
                    for(int i=0;i<4;i++)RequireBalance(Math.Abs(count[i]/(float)drops-probs[i]*.01f)<.06,"grade "+d);
                    loot.WriteLine(FormattableString.Invariant($"{d},{src},{b.Chance(src)*100:F2},{string.Join(",",probs)},{n},{drops},{string.Join(",",count)},{100f*up/drops:F2}"));
                }
                foreach(var w in names)
                {
                    var allowed=string.Join("|",Enum.GetValues(typeof(Cut)).Cast<Cut>().Where(c=>b.Allows(c,w,Workmanship.Fine)));
                    var generated=b.Roll(w,rng);
                    var item=new Possession{id="test",key=w.name,make=w.Forgeable?generated.grade:0,roll=generated};
                    var restored=JsonUtility.FromJson<Possession>(JsonUtility.ToJson(item));
                    var mark=ledger.Mark(restored);
                    RequireBalance(restored.ValidMake && restored.Weapon==w && generated.Equals(mark.roll) && mark.make==item.make,"round trip "+w.name);
                    var loose=new ExpeditionMemory.Loose{kind=w.name,make=item.make,roll=item.roll,identity=item.id};
                    var loaded=JsonUtility.FromJson<ExpeditionMemory.Loose>(JsonUtility.ToJson(loose));
                    RequireBalance(generated.Equals(loaded.roll) && loaded.identity==item.id,"dropped copy");
                    var seed=new Random(777);
                    RequireBalance(b.Roll(w,seed).Equals(b.Roll(w,new Random(777))),"repeatable");
                    foreach(Workmanship g in Enum.GetValues(typeof(Workmanship)))
                    foreach(Cut cut in Enum.GetValues(typeof(Cut)))
                    {
                        if(!b.Allows(cut,w,g))continue;
                        var best=new WeaponRoll{depth=d,quality=100,cut=cut,grade=g};
                        var forge=new Smithwork{roll=best,rank=2,make=w.Forgeable?g:0};
                        RequireBalance(forge.Multiplier<2 && forge.Cost(false,w)>=8 && forge.Cost(true,w)>=22 &&
                            best.Crit<=.13f && best.Strike(1,0)<1.46f && best.Pierce<.4f,"stacking caps "+w.name);
                    }
                    saves++;
                    hp.max=1000;hp.SyncLife(1000);
                    hp.TakeDamage(new DamageInfo{type=DamageType.Melee,amount=10*mark.Multiplier,roll=mark.roll});
                    float expected=10*mark.Multiplier*b.Taken(Family.Captain,mark.roll.Pierce);
                    RequireBalance(hp.LastDamage>=expected*.959f && hp.LastDamage<=expected*1.041f*mark.roll.Spike,"Health damage pipeline");
                    foreach(bool heavy in new[]{false,true})
                    {
                        var r=new WeaponRoll{depth=d,quality=50};
                        float raw=heavy?w.HeavyDamage:w.LightDamage;
                        float extra=w.Casts && (w.BowSlot || heavy)?w.bonus:0;
                        float min=raw*new WeaponRoll{depth=d,grade=Workmanship.Lightened}.Power+extra;
                        float max=raw*new WeaponRoll{depth=d,quality=100,grade=Workmanship.Fine}.Power+extra;
                        float mean=raw*(r.Power+(.085f*b.Fine+.06f*b.Weighted-.015f*b.Light)/100)+extra;
                        float cycle=Cycle(w,heavy);
                        float critMean=mean*(1+r.Crit*(r.Spike-1));
                        float cost=w.BowSlot || w.ManaCost(heavy)>0?0:new Smithwork{roll=r}.Cost(heavy,w);
                        RequireBalance(min>0 && min<=mean && mean<=max && cycle>0 && max<=raw*1.53f+extra,"bounds "+w.name);
                        weapons.WriteLine(FormattableString.Invariant($"{d},{w.name},{w.form},{w.power},{(heavy?"Heavy":"Light")},{min:F2},{mean:F2},{max:F2},{min*.96:F2},{max*1.04:F2},{critMean:F2},{cycle:F3},{critMean/cycle:F2},{cost},{(cost==0?0:critMean/cost):F3},{w.ManaCost(heavy)},{w.range},{w.poiseDamage*(heavy?3.6f:1):F2},{100*r.Crit:F2},{r.Spike:F3},{allowed}"));
                    }
                }
                foreach(var (f,life,attack) in families)
                {
                    float health=Mathf.Round(life*b.Life(f));
                    float taken=b.Taken(f,0)*(f==Family.Goblin?GoblinArmor.Physical(GoblinArmor.Tier(d),0):1);
                    float hit=b.Hit(f,attack,1,100);
                    RequireBalance(taken>=.64f && hit<30 && b.Read(true)<.8f && b.Reaction>.07f,"cap");
                    ai.WriteLine(FormattableString.Invariant($"{d},{f},{life},{health},{100*(1-taken):F2},{health/taken:F2},{attack},{hit:F2},{Mathf.CeilToInt(100/hit)-1},{b.Pace(f):F3},{100*b.Crit:F2},{b.Reaction:F3},{100*b.Read(false):F2},{100*b.Read(true):F2},{b.Reserve:F1},{b.Regen:F1},{b.Rest:F2},{100*b.Counter:F2},{1+.12*b.T:F3},{1-.22*b.T:F3},{1-.14*b.T:F3}"));
                    foreach(var w in names.Where(x=>x.name is "Pilgrim" or "Greatsword" or "Exile" or "BeardedAxe" or "Chapel" or "Watchspike" or "Siege"))
                    foreach(string kit in new[]{"Poor","Typical","Strong","Exceptional"})
                    {
                        const int trials=80;
                        double time=0,hits=0,harm=0,wait=0,damage=0;
                        int wins=0,blocks=0,swings=0;
                        for(int i=0;i<trials;i++)
                        {
                            duels++;
                            var r=kit=="Typical"?b.Roll(w,rng):new WeaponRoll{
                                depth=kit=="Poor"?Math.Max(1,d-3):d,quality=kit=="Poor"?10:kit=="Strong"?80:100,
                                grade=kit=="Exceptional"?Workmanship.Fine:Workmanship.Standard,
                                cut=kit=="Exceptional" && d>=4?Cut.Keen:0};
                            var craft=new Smithwork{roll=r,make=w.Forgeable?r.grade:0};
                            float t=0,ready=0,stamina=100,lifeLeft=health,nextHit=.85f,loss=0,lockout=0;
                            bool exhausted=false;
                            float factor=b.Taken(f,r.Pierce)*(f==Family.Goblin?GoblinArmor.Physical(GoblinArmor.Tier(d),r.Pierce):1);
                            // Use the spawn odds, including the longer openings on improved weapons.
                            float extra=0,bonus=0;
                            if(f==Family.Kobold && Sample()<DepthCombat.Frequency(d,5,.58f))
                            {
                                factor*=1-(d>=12 && Sample()<.55f?.16f:.10f)*(1-r.Pierce);
                                if(spearAvailable){extra=.36f;bonus=.10f;}
                            }
                            if(f==Family.Goblin && Sample()<DepthCombat.Frequency(d,6,.44f))
                                extra=2*(bonus=Sample()<.33f?.06f:.10f);
                            if(f==Family.Captain && Sample()<DepthCombat.Frequency(d,8,.42f))
                                extra=2*(bonus=Sample()<.5f?.07f:.11f);
                            if(f==Family.Slime && Sample()<DepthCombat.Frequency(d,6,.50f))
                            {
                                if(d>=10 && Sample()<.5f)extra=.21f;
                                else bonus=2f/attack;
                            }
                            nextHit+=extra*.5f;
                            int turn=0;
                            while(lifeLeft>0 && t<90)
                            {
                                bool heavy=turn++%3==2;
                                float cost=w.BowSlot?0:craft.Cost(heavy,w);
                                float cycle=Cycle(w,heavy)/r.Speed;
                                if(stamina<cost || exhausted)
                                {
                                    float goal=exhausted?Mathf.Max(MeleeStamina.RecoverAt,cost):cost;
                                    float delay=lockout+(goal-stamina)/MeleeStamina.Refill;
                                    wait+=delay;t+=delay;stamina=goal;
                                }
                                stamina-=cost;
                                exhausted=stamina<MeleeStamina.Light;
                                float recovery=MeleeStamina.ResumeAfter(exhausted);
                                lockout=Mathf.Max(0,recovery-cycle);
                                stamina=Mathf.Min(100,stamina+MeleeStamina.Refill*Mathf.Max(0,cycle-recovery));
                                exhausted&=stamina<MeleeStamina.RecoverAt;
                                t+=cycle;swings++;
                                while(nextHit<t)
                                {
                                    if(Sample()<(w.BowSlot?.40f:.54f))loss+=b.Hit(f,attack*(1+bonus),Sample(),100);
                                    nextHit+=(1.45f+extra+Sample()*.65f)/b.Pace(f);
                                }
                                if(f is Family.Goblin or Family.Kobold or Family.Captain or Family.Boss &&
                                   t>=ready && !heavy && Sample()<b.Read(turn>1)*.53f)
                                {blocks++;ready=t+b.Rest;continue;}
                                float thrust=heavy && w.form==WeaponDefinition.Form.Spear?w.bonus:0;
                                float dealt=((heavy?w.HeavyDamage:w.LightDamage)*craft.Multiplier+thrust)*r.Strike(Sample(),Sample())*factor;
                                damage+=dealt;lifeLeft-=dealt;hits++;
                                RequireBalance(stamina>=-.01f,"overspend");
                            }
                            RequireBalance(lifeLeft<=0,"timeout");
                            if(loss<100)wins++;
                            harm+=loss;time+=t;
                        }
                        results.WriteLine(FormattableString.Invariant($"{d},{f},{w.name},{kit},{trials},{hits/trials:F2},{time/trials:F2},{harm/trials:F2},{100f*wins/trials:F2},{100f*blocks/swings:F2},{wait/trials:F2},{damage/hits:F2}"));
                    }
                }
                
            }
            Destroy(dummy);
            Check(default(WeaponRoll).Valid && !new WeaponRoll{depth=21}.Valid,"legacy and invalid rolls");
            Check(true,$"balance {attempts} source trials, {duels} fights, {saves} saves and Health probes");
            yield break;
        }
    }
}
#endif
