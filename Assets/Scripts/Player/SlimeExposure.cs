using UnityEngine;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    // Multiple slimes refresh each effect on the player instead of stacking slows.
    [DefaultExecutionOrder(-80)]
    public sealed class SlimeExposure : MonoBehaviour
    {
        struct Dose
        {
            public int left;
            float damage, interval, next;
            GameObject source;

            public void Refresh(float amount,int ticks,float seconds,GameObject owner)
            {
                if (left == 0) next = Time.time + seconds;
                interval = seconds;
                damage = amount/ticks;
                left = ticks;
                source = owner;
            }

            public void Tick(Health hp,DamageType type,Power element)
            {
                if (left == 0 || Time.time < next) return;
                left--;
                next += interval;
                hp.TakePeriodicDamage(new DamageInfo { amount=damage, type=type, element=element,
                    direction=Vector3.down, point=hp.transform.position, instigator=source });
            }
        }

        Health hp;
        FirstPersonController motor;
        float frostUntil, thornUntil;
        Dose fire, venom;

        internal static void Apply(Health victim,WeaponDefinition weapon,float bonus,GameObject source)
        {
            if (weapon.power == Power.Storm)
            {
                if (victim.TryGetComponent<MeleeStamina>(out var stamina)) stamina.Drain(12);
                return;
            }
            if (!victim.TryGetComponent<SlimeExposure>(out var state))
                state = victim.gameObject.AddComponent<SlimeExposure>();
            state.hp = victim;
            state.motor = victim.GetComponent<FirstPersonController>();
            state.enabled = true;
            switch (weapon.power)
            {
                case Power.Frost: state.frostUntil = Time.time+1.6f; break;
                case Power.Flame: state.fire.Refresh(bonus,3,.5f,source); break;
                case Power.Bloom when weapon.Element == WeaponDefinition.Edge.Thorn:
                    state.thornUntil = Time.time+.85f; break;
                case Power.Bloom:
                    if(!Alchemy.ResistPoison(victim))state.venom.Refresh(bonus,4,.75f,source);
                    break;
            }
        }

        void Update()
        {
            if (!hp || hp.IsDead) { enabled=false; return; }
            float slow = Mathf.Max(.32f*Mathf.Clamp01((frostUntil-Time.time)*2.5f),
                                   .45f*Mathf.Clamp01((thornUntil-Time.time)*4));
            if (motor && slow>0) motor.RequestMoveScale(1-slow);
            fire.Tick(hp,DamageType.Burn,Power.Flame);
            venom.Tick(hp,DamageType.Venom,Power.Bloom);
            if (slow<=0 && fire.left==0 && venom.left==0) enabled=false;
        }
    }
}
