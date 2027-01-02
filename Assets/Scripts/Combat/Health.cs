using System;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// Hit points for anything — the player root and every NPC carry one. Combat
    /// systems only ever talk to IDamageable, so what OWNS the health never
    /// matters to an attacker. Reactions (knockback, stagger, death topple, a
    /// damage vignette) subscribe to the events rather than living here: Health
    /// stays a number with edges, and each body decides how it suffers.
    /// </summary>
    [DisallowMultipleComponent]
    public class Health : MonoBehaviour, IDamageable
    {
        [Tooltip("Maximum hit points.")]
        public float max = 30f;
        [Tooltip("Log every hit with amount, source, and remaining HP. Leave on while combat is being proven out.")]
        public bool debugDamage = true;
        [System.NonSerialized] internal bool fragile;
        [System.NonSerialized] internal bool damageLocked;

        /// <summary>After damage is applied. Fires on every hit, including the killing one (before OnDied).</summary>
        public event Action<DamageInfo> OnDamaged;
        /// <summary>Once, when HP reaches 0.</summary>
        public event Action<DamageInfo> OnDied;

        public float Current { get; private set; }
        internal CreatureWear Wear { get; set; }
        internal bool WearTarget()=>Wear || TryGetComponent<NpcBrain>(out _) || TryGetComponent<DungeonRat>(out _) ||
            TryGetComponent<StoneToad>(out _) || TryGetComponent<ChestMimic>(out _);
        internal bool Injured(CreatureWear.Zone zone)=>Wear && Health01<.8f && Wear.Has(zone);
        internal float Strain => Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,.11f,Health01));
        internal float RecoveryFactor => 1+Strain*((Injured(CreatureWear.Zone.RightArm)?.10f:0)
            +(Injured(CreatureWear.Zone.Head)?.055f:0)+(Injured(CreatureWear.Zone.Torso)?.035f:0));
        internal float LastDamage { get; private set; }
        public float Health01 => max > 0f ? Current / max : 0f;
        // Ease into visible strain before the AI's usual 35% retreat decision.
        // Animation drivers blend this out during attacks and on healing.
        public float WoundSeverity => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.45f, .10f, Health01));
        public bool IsDead { get; private set; }
        // Standing in several overlapping fires still incurs only one burn tick.
        internal float NextBurnTime { get; set; }
        public Transform Transform => transform;

        /// <summary>
        /// What the last blow's defences did to it — for feedback (a block spark, a parry
        /// flash, a UI tell) and, via its surface override, for the ATTACKER's impact VFX.
        /// Logic lives in the mitigators, not here. Read it immediately after TakeDamage:
        /// OnHitLanded fires after TakeDamage returns, so an attacker's effects component
        /// sees the result of its own blow.
        /// </summary>
        public Mitigation LastMitigation { get; private set; }
        public DamageOutcome LastOutcome => LastMitigation.outcome;

        private Animator animator;
        IDamageMitigator[] mitigators;

        void Awake()
        {
            Current = max;
            CoopSession.Created(this);

            // Cached, not fetched per hit — TakeDamage runs on every arrow, swing and barrel
            // in a crowd. Sorted so a parry resolves before flat armour reduction; a
            // mitigator added at runtime must call RefreshMitigators.
            RefreshMitigators();

            animator = GetComponent<Animator>();
            if (animator != null)
            {
                animator.SetFloat("Health", Current);
            }            
        }

        public void TakeDamage(in DamageInfo info) => ApplyDamage(info,false);

        // A burn or poison pulse changes health without retriggering weapon
        // impacts, interrupting attacks, or pushing a rat back every tick.
        internal void TakePeriodicDamage(in DamageInfo info) => ApplyDamage(info,true);

        bool vitality;
        internal void SetVitality(bool active)
        {
            if(active==vitality)return;
            vitality=active;
            max+=active?25:-25;
            if(Current>max)SyncLife(max);
        }

        internal void ScaleForPair(){if(fragile)return;max*=1.35f;Current*=1.35f;}
        // Loading a body must not replay a hit, death callbacks or rewards.
        internal void RestoreDead()
        {
            Current=0;
            IsDead=true;
        }
        internal void SyncLife(float value)
        {
            if(IsDead)return;
            if(value>=max && Current<max && Wear)Wear.Restore();
            Current=Mathf.Clamp(value,0,max);
        }
        internal void Recover(){SyncLife(max*.45f);}
        internal void Replicate(float value,DamageInfo blow,DamageOutcome outcome,bool periodic,Vector3 site)
        {
            if(IsDead)return;
            LastDamage=Mathf.Max(0,blow.amount);
            SyncLife(value);
            blow.point=transform.position+transform.rotation*site;
            LastMitigation=outcome==DamageOutcome.None?Mitigation.None:Mitigation.Of(outcome,SurfaceType.Metal);
            RecordWear(blow,periodic,site);
            if(periodic && Current>0)return;
            SurfaceImpact.ReportDamage(this,blow);
            OnDamaged?.Invoke(blow);
            if(Current<=0){IsDead=true;OnDied?.Invoke(blow);}
            if(animator)animator.SetFloat("Health",Current);
        }

        void RecordWear(DamageInfo blow,bool periodic,Vector3 site)
        {
            if(LastOutcome==DamageOutcome.Parried || (blow.amount<=0 && LastOutcome==DamageOutcome.None))return;
            if(Current<=0 && (periodic || LastOutcome!=DamageOutcome.None || !TryGetComponent<GoblinBodyLanguage>(out _)))return;
            var wear=CreatureWear.Ensure(this);
            if(!wear)return;
            wear.enabled=true;
            wear.Record(blow,periodic,LastOutcome,site);
        }

        void ApplyDamage(in DamageInfo info,bool periodic)
        {
            if (IsDead || damageLocked || CoopSession.Route(this,info,periodic)) return;
            if (Campaign.Active && TryGetComponent<CampaignPlayer>(out var player) && player.Sheltered) return;

            // Let the victim's own defences alter the blow FIRST — a raised shield, a parry,
            // future armour. Consulted here rather than in each attacker so blocking works
            // against melee, arrows, thrown props and the environment alike, and no damage
            // source ever learns that guarding exists (see IDamageMitigator).
            //
            // `info` is an `in` parameter, so it is copied once here and the copy is what
            // mitigators edit and what everything downstream sees — OnDamaged listeners
            // (NpcCombatAudio's grunt volume, NpcHitReactions' knockback, NpcFace's shock)
            // must react to the blow that ACTUALLY landed, not the one that was thrown.
            DamageInfo blow = info;
            if(Campaign.Active && TryGetComponent<CampaignPlayer>(out _))
            {
                float resolve=SoulProgress.Value(AttributePath.Resolve);
                blow.poiseDamage*=1-.24f*resolve;
                if(Health01<.33f && SoulProgress.Memory(StoryBeat.WetInk))blow.poiseDamage*=.85f;
                if(blow.type==DamageType.Venom)blow.amount*=(1-.25f*resolve)*(CampaignInventory.Has(this,GearBook.Censer)?.75f:1);
            }
            DepthCombat.Resolve(this,ref blow,periodic);
            var leech=Alchemy.Modify(this,ref blow,periodic);
            Mitigation result = Mitigation.None;
            if (mitigators != null)
            {
                for (int i = 0; i < mitigators.Length; i++)
                {
                    Mitigation m = mitigators[i].Mitigate(ref blow);
                    // Keep the STRONGEST outcome: a parry outranks a block for feedback
                    // purposes even if a later mitigator only blocked. The surface override
                    // rides along with whichever one won, since that's the thing the blow
                    // actually struck.
                    if (m.outcome > result.outcome) result = m;
                }
            }
            LastMitigation = result;

            LastDamage = fragile && blow.amount > 0 ? Current : Mathf.Min(Current,Mathf.Max(0f,blow.amount));
            Current -= LastDamage;
            if(leech && LastDamage>0 && result.outcome==DamageOutcome.None)leech.Siphon(LastDamage);
            var site=Quaternion.Inverse(transform.rotation)*(blow.point-transform.position);
            RecordWear(blow,periodic,site);
            bool cooperativePlayer=CoopSession.Outcome(this,blow,periodic,site);

            if (debugDamage)
                Debug.Log($"[Health] {name} took {blow.amount:0.#} {blow.type} damage " +
                          $"from {(blow.instigator != null ? blow.instigator.name : "the world")}" +
                          $"{(LastOutcome != DamageOutcome.None ? $" [{LastOutcome}, was {info.amount:0.#}]" : "")} — {Current:0.#}/{max:0.#} HP.", this);

            if (!periodic || Current<=0)
            {
                SurfaceImpact.ReportDamage(this, blow);
                OnDamaged?.Invoke(blow);
            }

            if (Current <= 0f && !cooperativePlayer)
            {
                IsDead = true;
                OnDied?.Invoke(blow);   // the blow that actually killed, post-mitigation
            }
            if (animator != null)
            {
                animator.SetFloat("Health", Current);
            }
        }

        /// <summary>
        /// Re-scan for IDamageMitigator components. Call after adding or removing one at
        /// runtime (equipping a shield that arrives as a component rather than a toggle).
        /// </summary>
        public void RefreshMitigators()
        {
            mitigators = GetComponents<IDamageMitigator>();
            if (mitigators.Length > 1)
                System.Array.Sort(mitigators, (a, b) => a.MitigationOrder.CompareTo(b.MitigationOrder));
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            SyncLife(Current + Mathf.Max(0f, amount));
        }
    }
}
