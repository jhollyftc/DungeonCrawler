using System.Collections;
using UnityEngine;
using Power = DungeonGen.WeaponDefinition.Power;
using Form = DungeonGen.WeaponDefinition.Form;

namespace DungeonGen
{
    public partial class PlayerMelee
    {
        internal static event System.Action<Power,Vector3,Vector3,float,WeaponDefinition.Edge> ArcaneBurst;
        internal static event System.Action<Power,Vector3> StaffImpact;
        internal event System.Action<Vector3,bool> SpellContact;
        internal event System.Action<Vector3> ElementContact;
        int spellMask;
        int SpellMask => spellMask != 0 ? spellMask :
            (spellMask = LayerMask.GetMask("Default","NPC","Doors","Props","Destructible","DoorBarred"));
        readonly Collider[] nearby = new Collider[64];
        readonly System.Collections.Generic.HashSet<Health> struck = new();
        int lastProc = -1;
        Smithwork forged;
        bool paidBlood;
        internal Smithwork HeldWork()=>Campaign.Active && TryGetComponent<CampaignInventory>(out var bag)
            ? bag.HeldMark() : TryGetComponent<PlayerWeaponSlots>(out var slots)?(Equipped && Equipped.BowSlot?slots.fieldBow:slots.fieldMark):default;

        // Only confirmed creature hits trigger a rune. One life payment per
        // attack, including sweeps and Moonstring's three-projectile volley.
        void RuneHit(Health victim,Vector3 point)
        {
            if(forged.rune==Inscription.None || !Creature(victim) || victim.LastDamage<=0 ||
                victim.LastOutcome!=DamageOutcome.None)return;
            Power power;
            WeaponDefinition.Edge edge;
            switch(forged.rune)
            {
                case Inscription.Cinder: power=Power.Flame;edge=WeaponDefinition.Edge.Ember;break;
                case Inscription.Rime: power=Power.Frost;edge=WeaponDefinition.Edge.Rime;break;
                case Inscription.Bloodbond:
                    if(paidBlood || !mana || mana.Current<6 || !TryGetComponent<Health>(out var hp) ||
                        hp.IsDead || hp.Current>=hp.max || !mana.Spend(6,spell:false))return;
                    paidBlood=true;
                    RestoreLife(Mathf.Min(4,victim.LastDamage));
                    power=Power.Siphon;edge=WeaponDefinition.Edge.Tithe;break;
                default:return;
            }
            CreatureElements.Apply(victim,power,edge,point,gameObject,activeIsHeavy,victim.LastDamage,
                power==Power.Flame?3:0,power==Power.Siphon);
            ArcaneBurst?.Invoke(power,point,point,0,edge);
        }

        internal static bool Creature(Health h) => h && (h.TryGetComponent<NpcBrain>(out _) || h.TryGetComponent<DungeonRat>(out _) || h.TryGetComponent<StoneToad>(out _) || h.TryGetComponent<ChestMimic>(out _) || h.TryGetComponent<ShadowSpirit>(out _));

        void EnchantHit(Health victim, DamageInfo blow)
        {
            if (!Creature(victim) || victim.LastDamage<=0) return;
            var power = Equipped.power;
            if (power == Power.None) return;
            if (power == Power.Rally && !activeIsHeavy && active == lightCombo[2] && lastProc != SwingNumber)
            {
                lastProc = SwingNumber;
                stamina.RewardParry();
            }
            var p = blow.point;
            if (activeIsHeavy && power == Power.Rupture && Equipped.form != Form.Maul)
                WoundLater(victim, p, power, Equipped.bonus);
            bool drain=power==Power.Siphon && activeIsHeavy && lastProc!=SwingNumber &&
                RestoreLife(Mathf.Min(4,victim.LastDamage));
            CreatureElements.Apply(victim,power,Equipped.Element,p,gameObject,activeIsHeavy,
                victim.LastDamage,Equipped.bonus,drain);
            if (power is Power.Execution or Power.Pierce or Power.Rally) return;
            if (power == Power.Rupture && !activeIsHeavy) return;
            bool hammer = Equipped.form==Form.Maul;
            Vector3 burst = p;
            if (hammer && Physics.Raycast(p+Vector3.up*.1f,Vector3.down,out var floor,3,1,QueryTriggerInteraction.Ignore))
                burst = floor.point + Vector3.up*.05f;
            ArcaneBurst?.Invoke(power,burst,burst,hammer ? 2.35f : 0,Equipped.Element);
            if (lastProc == SwingNumber) return;
            lastProc = SwingNumber;
            bool wet=LimestoneGrotto.Element(power,p,LimestoneGrotto.Feet(victim.transform),gameObject,victim);
            if (Equipped.Element!=WeaponDefinition.Edge.None) ElementContact?.Invoke(p);
            if (wet && power==Power.Storm)return;
            if ((power == Power.Storm && !Equipped.Casts) || (Equipped.form == Form.Maul && activeIsHeavy))
            {
                struck.Clear();
                struck.Add(victim);
                Spread(p, power == Power.Storm ? 3.6f : 2.35f, Equipped.bonus, power == Power.Storm ? 1 : 6);
            }
        }

        bool RestoreLife(float amount)
        {
            if (amount<=0 || !TryGetComponent<Health>(out var hp)) return false;
            float before=hp.Current;
            hp.Heal(amount);
            return hp.Current>before;
        }

        void WoundLater(Health h, Vector3 p, Power power, float damage)
        {
            if (!h.IsDead && h.isActiveAndEnabled)
                h.StartCoroutine(Afterburn(h,p-h.transform.position,power,damage,gameObject,Equipped.Element));
        }

        static IEnumerator Afterburn(Health h, Vector3 offset, Power power, float damage, GameObject source, WeaponDefinition.Edge edge)
        {
            yield return new WaitForSeconds(.72f);
            if (!h || h.IsDead || !source) yield break;
            var point=h.transform.position+offset;
            h.TakeDamage(new DamageInfo { amount=damage, point=point, direction=Vector3.down,
                type=DamageType.Environment, instigator=source });
            ArcaneBurst?.Invoke(power,point,point,0,edge);
        }

        float healingLeft;
        internal static void ReplaySpell(Power power,Vector3 start,Vector3 end,float radius,WeaponDefinition.Edge edge)
            =>ArcaneBurst?.Invoke(power,start,end,radius,edge);
        void CastWeapon()
        {
            healingLeft=8;
            var eye = melee.aimSource ? melee.aimSource : transform;
            var start = eye.position + eye.forward*.66f + eye.right*.21f - eye.up*.055f;
            struck.Clear();
            bool bow = Equipped.form == Form.SpiritBow;
            if (!bow) NoiseBus.Emit(start,.93f,transform,Faction.Player,NoiseKind.Combat);
            bool impactPlayed=false;
            Bolt(eye.forward);
            if (bow && activeIsHeavy)
            {
                Bolt(Quaternion.AngleAxis(-9,eye.up)*eye.forward);
                Bolt(Quaternion.AngleAxis(9,eye.up)*eye.forward);
            }
            cameraKick?.Kick(new Vector3(-1.6f,0,.5f),Vector3.back*.014f);
            OnImpact?.Invoke(struck.Count>0);

            void Bolt(Vector3 dir)
            {
                float reach = bow ? Equipped.range : 14f;
                bool contact = Physics.Raycast(eye.position,dir,out var hit,reach,SpellMask,QueryTriggerInteraction.Ignore);
                var point=contact ? hit.point+hit.normal*.04f : eye.position+dir*reach;
                var power = Equipped.power;
                var surface=point;
                bool water=!bow && LimestoneGrotto.RiverHit(power,eye.position,contact?hit.point:point,out surface);
                if(water)point=surface;
                var target=water || !contact?null:hit.collider.GetComponentInParent<Health>();
                // A wading creature can intercept the bolt above the river. Send
                // the surge through its feet and keep the direct hit separate.
                bool conducted=!bow && LimestoneGrotto.Element(power,eye.position,point,gameObject,Creature(target)?target:null);
                float radius = bow || power == Power.Storm ? 0 : power == Power.Frost ? 3.3f : 2.65f;
                ArcaneBurst?.Invoke(power,start,point,(contact || water) ? radius : 0,WeaponDefinition.Edge.None);
                if (!contact && !water) return;
                if (!bow) StaffImpact?.Invoke(power,point);
                // One full impact per volley, even if only a side arrow connects.
                if (!impactPlayed) SpellContact?.Invoke(point,false);
                impactPlayed=true;
                if(water && power==Power.Storm)return;
                if(target && target.TryGetComponent<SpiderEgg>(out _)){
                    target.TakeDamage(new DamageInfo{roll=forged.roll,amount=active.damage*forged.Multiplier+Equipped.bonus,point=point,
                        direction=dir,type=DamageType.Projectile,spell=!bow,instigator=gameObject});
                    return;
                }
                if (Creature(target) && !target.IsDead && struck.Add(target))
                    Strike(target,point,dir,active.damage*forged.Multiplier+Equipped.bonus);
                if (bow || (conducted && power==Power.Storm)) return;
                if (power == Power.Storm)
                {
                    for(int i=0;i<3;i++)
                    {
                        var next=Spread(point,4.1f,active.damage*forged.Multiplier*(.84f-.18f*i),1);
                        if (!next) break;
                        point=next.GetComponent<Collider>() is Collider c ? c.bounds.center : next.transform.position;
                        if (i==0) SpellContact?.Invoke(point,true);
                    }
                }
                else Spread(point,radius,active.damage*forged.Multiplier*.72f,8);
            }
        }

        // One victim per hop for lightning. Area spells use the same occlusion
        // test, so walls, pillars and closed doors protect creatures behind them.
        Health Spread(Vector3 origin, float radius, float damage, int limit)
        {
            int count=Physics.OverlapSphereNonAlloc(origin,radius,nearby,SpellMask,QueryTriggerInteraction.Ignore);
            Health result=null;
            float closest=float.MaxValue;
            Vector3 chosen=origin;
            bool single=limit==1;
            for (int i=0;i<count;i++)
            {
                var col=nearby[i];
                var h=col.GetComponentInParent<Health>();
                if (!Creature(h) || h.IsDead || struck.Contains(h)) continue;
                var point=col.bounds.center;
                if (Physics.Linecast(origin,point,out var wall,SpellMask & ~(1<<LayerMask.NameToLayer("NPC")),
                    QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<Health>()!=h) continue;
                if (single)
                {
                    float d=(point-origin).sqrMagnitude;
                    if (d<closest) { closest=d; result=h; chosen=point; }
                    continue;
                }
                Apply(h,point);
                if (--limit==0) break;
            }
            if (result) Apply(result,chosen);
            return result;

            void Apply(Health h, Vector3 p)
            {
                struck.Add(h);
                ArcaneBurst?.Invoke(Equipped.power,origin,p,0,WeaponDefinition.Edge.None);
                Strike(h,p,(p-origin).normalized,damage);
            }
        }

        void Strike(Health h,Vector3 point,Vector3 dir,float damage)
        {
            h.TakeDamage(new DamageInfo { roll=forged.roll,amount=damage,point=point,direction=dir,type=DamageType.Projectile,spell=Equipped.form==Form.Staff,element=Equipped.Element==WeaponDefinition.Edge.Thorn?Power.None:Equipped.power,
                instigator=gameObject,impulse=Equipped.knockback*.7f,poiseDamage=Equipped.poiseDamage*.8f*forged.Poise });
            if (h.LastOutcome != DamageOutcome.None || h.LastDamage<=0) return;
            if(RangedSwing)RuneHit(h,point);
            bool drain=false;
            if (Equipped.power==Power.Bloom && healingLeft>0)
            {
                float heal=Mathf.Min(healingLeft,Mathf.Min(3,h.LastDamage));
                drain=RestoreLife(heal);
                healingLeft-=heal;
            }
            CreatureElements.Apply(h,Equipped.power,Equipped.Element,point,gameObject,activeIsHeavy,
                h.LastDamage,Equipped.power==Power.Flame?3:0,drain);
        }
    }
}
