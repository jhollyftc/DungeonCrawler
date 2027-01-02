using UnityEngine;

namespace DungeonGen
{
    // Projectile is APPENDED deliberately — existing values keep their serialized
    // indices, and only one place in the codebase branches on this at all
    // (NpcHitReactions' thrownVerticalPop).
    //
    // Arrows are NOT Thrown: that type redirects part of the shove UPWARD, which is
    // tuned for a hurled barrel where being lifted off your feet sells a body blow. An
    // arrow is a puncture, not a shove — reusing Thrown launched NPCs skyward when shot
    // from above (real bug).
    public enum DamageType { Melee, Thrown, Fall, Environment, Projectile, Venom, Burn }
    // Separate from delivery so a diseased bite still blocks like a melee strike.
    internal enum Affliction { None, Disease, Curse }

    /// <summary>
    /// Everything about one instance of harm. Passed by ref (in) — it's a struct
    /// so a hit allocates nothing.
    /// </summary>
    public struct DamageInfo
    {
        internal WeaponRoll roll;
        public float amount;
        internal bool openingStrike;
        internal bool hooked, spell;
        internal Affliction affliction;
        public WeaponDefinition.Power element; // Delivery (melee, etc.) still determines guard and reaction.
        public Vector3 point;        // world contact
        public Vector3 direction;    // normalized travel of the blow, including across the target
        // Horizontal knockback discards pitch. Keep the downward component
        // for the visual compression of an overhead, excluding glancing cuts.
        public readonly float DownwardStrike => type == DamageType.Melee
            ? Mathf.InverseLerp(.32f, .85f, -direction.y) : 0f;
        public GameObject instigator;// who caused it (may be null for environment)
        public DamageType type;
        public float impulse;        // knockback strength (m/s) — victims decide what it means
        public float poiseDamage;    // chips the victim's poise pool; enough at once = a poise break (major stagger)
    }

    /// <summary>
    /// Something that can be hurt. Health implements it for both the player and
    /// NPCs, so a goblin's sword and a thrown barrel damage either with no
    /// special-casing — same philosophy as IPushable: the attacker supplies the
    /// force, the victim decides what it means.
    /// </summary>
    public interface IDamageable
    {
        void TakeDamage(in DamageInfo info);
        bool IsDead { get; }
        Transform Transform { get; }
    }
}
