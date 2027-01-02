using System.Collections;
using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// How an NPC SUFFERS: knockback + stagger on damage, topple + cleanup on
    /// death. Subscribes to Health's events — Health stays a number with edges,
    /// and this component owns the body's response, the same split as
    /// IPushable/IDamageable everywhere else.
    ///
    /// Getting hit also alerts the victim (ForceAlert toward the attacker): a
    /// goblin sniped by a thrown barrel from behind snaps around and investigates
    /// the thrower's position rather than serenely wandering on.
    ///
    /// Death without a death animation (none rigged yet): AI/agent/capsule off, a
    /// short topple of the visual, then destroy. When a death clip exists, this is
    /// where NpcAnimatorDriver gets its Die trigger instead of the topple.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(NpcLocomotion))]
    [DisallowMultipleComponent]
    public class NpcHitReactions : MonoBehaviour
    {
        public DroppedGearImpact.Bank droppedGear;
        [Header("Stagger")]
        [Tooltip("Short interruption from a thrown object. Weapon attacks stagger through poise instead.")]
        public float staggerDuration = 0.4f;
        [Tooltip("Movement multiplier while staggered.")]
        [Range(0f, 1f)] public float staggerSpeedMultiplier = 0.15f;
        [Tooltip("Extra stagger seconds per m/s of knockback, so a barrel to the chest keeps a goblin reeling longer than a graze. The shove itself is momentum-derived (see ThrownDamage), so this rides real physics.")]
        public float staggerPerImpulse = 0.08f;

        [Header("Poise break (major stagger)")]
        [Tooltip("Seconds of MAJOR stagger when poise breaks — a real opening, longer than a normal hit's reel. This is what a heavy (or a few lights) earns you.")]
        public float poiseBreakStagger = 1.1f;
        [Tooltip("Extra bone-flinch multiplier on a poise break, so the break reads as a bigger reaction than a chip hit.")]
        public float poiseBreakFlinchScale = 1.6f;

        [Header("Thrown hits (physical reaction)")]
        [Tooltip("Fraction of a THROWN hit's shove redirected upward — knocks the victim slightly off its feet so the hit reads as a body blow, not an ice-slide. The pop follows a real ballistic arc via NpcLocomotion.")]
        [Range(0f, 1f)] public float thrownVerticalPop = 0.35f;

        [Header("Alert on hit")]
        [Tooltip("Being hit slams awareness to this value, pointed at the attacker — you can't barrel a goblin and stay unsuspected.")]
        [Range(0f, 1f)] public float awarenessOnHit = 1f;

        [Header("Reaction routing")]
        [Tooltip("ON: living hits use the blended RAGDOLL (NpcRagdollReaction) — the tuning-heavy one. OFF (default): living hits use the directional spring FLINCH (NpcFlinch), and the ragdoll is used only for DEATH. Lets you shelve ragdoll REACTIONS while keeping ragdoll DEATH.")]
        public bool useRagdollForReactions = false;
        [Tooltip("ON (default): a hit also shoves the CAPSULE backward (NpcLocomotion.AddImpulse — the whole-body slide, and now correctly drives the Animator's speed-blend stumble too). Turn OFF to isolate the BONE flinch (NpcFlinch) for tuning: the capsule slide is a separate, unrelated system from the bone spring — NpcFlinch.impulseScale has zero effect on it, so with capsule knockback on it's easy to mistake 'the whole goblin sliding backward' for 'the flinch reacting' while actually tuning a spring that's barely moving at all. Flip off while dialing in NpcFlinch profiles, flip back on for real gameplay feel.")]
        public bool applyCapsuleKnockback = true;

        [Header("Death")]
        [Tooltip("Seconds the corpse topples before despawn (fallback path — only when the controller has no Die state).")]
        public float toppleTime = 0.5f;
        [Tooltip("Seconds the corpse lies there before it starts sinking away.")]
        public float corpseLinger = 8f;
        [Tooltip("Seconds the corpse takes to sink into the floor. The despawn a player never catches happening beats one they watch pop.")]
        public float sinkTime = 2.5f;
        [Tooltip("How far down (m) it sinks before being destroyed. Deeper than the model is tall.")]
        public float sinkDepth = 1.8f;

        Health health;
        NpcLocomotion body;
        NpcPerception senses;
        MeleeAttack melee;
        NpcBrain brain;
        NpcAnimatorDriver animDriver;
        NpcBoneReaction boneReaction;
        NpcFlinch flinch;
        NpcRagdollReaction ragdoll;
        GoblinBodyLanguage goblin;
        SkeletonBodyLanguage skeleton;
        Poise poise;
        Coroutine stagger;

        void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<NpcLocomotion>();
            senses = GetComponent<NpcPerception>();
            melee = GetComponent<MeleeAttack>();
            brain = GetComponent<NpcBrain>();
            animDriver = GetComponent<NpcAnimatorDriver>();
            boneReaction = GetComponent<NpcBoneReaction>();
            flinch = GetComponent<NpcFlinch>();
            ragdoll = GetComponent<NpcRagdollReaction>();
            goblin = GetComponent<GoblinBodyLanguage>();
            skeleton = GetComponent<SkeletonBodyLanguage>();
            poise = GetComponent<Poise>();
            if (!poise && (goblin || skeleton))
            {
                poise = gameObject.AddComponent<Poise>();
                poise.breakResistance = poiseBreakStagger + 1.15f;
            }
        }

        // Directional flinch preferred; plain spring is the fallback if no NpcFlinch.
        void Flinch(Vector3 point, Vector3 impulse)
        {
            if (flinch != null) flinch.ApplyHit(point, impulse);
            else boneReaction?.ApplyHit(point, impulse);
        }

        void OnEnable()
        {
            health.OnDamaged += HandleDamaged;
            health.OnDied += HandleDied;
            if (poise != null) poise.OnPoiseBreak += HandlePoiseBreak;
        }

        void OnDisable()
        {
            if (poise != null) poise.OnPoiseBreak -= HandlePoiseBreak;
            health.OnDamaged -= HandleDamaged;
            health.OnDied -= HandleDied;
        }

        void HandleDamaged(DamageInfo info)
        {
            if (health.IsDead) return;
            if (senses != null && info.instigator != null)
                senses.ForceAlert(info.instigator.transform.position, awarenessOnHit);
            if (health.LastOutcome == DamageOutcome.Blocked || health.LastOutcome == DamageOutcome.Parried)
            {
                if (skeleton && skeleton.CanReact && stagger == null) skeleton.React(info, false);
                return;
            }
            if (info.amount <= 0) return;
            // Poise can break before this listener runs. A hook still moves a
            // staggered foe, once, even if the flinch animation is suppressed.
            if(info.hooked && applyCapsuleKnockback)body.AddImpulse(info.direction*info.impulse);
            if (stagger != null) return;
            // A flinch should read without sliding the attacker out of reach
            // or overwriting an attack that is already in motion.
            bool trading = melee && melee.IsSwinging;
            bool light = info.type == DamageType.Melee && info.poiseDamage < 38;

            // Living hits: the directional spring FLINCH by default; the blended
            // ragdoll only if opted in (useRagdollForReactions) and enabled. A
            // ragdoll reaction that returns false (too light) falls through to the
            // flinch path below.
            bool ragdolled = useRagdollForReactions && ragdoll != null && ragdoll.isActiveAndEnabled
                             && ragdoll.ReactToHit(info.point, info.direction * info.impulse);

            if (!ragdolled)
            {
                if (applyCapsuleKnockback && !info.hooked)
                {
                    // Capsule knockback through the locomotion capability so it composes
                    // with pathing. Thrown hits redirect part of the shove UPWARD onto a
                    // ballistic arc — a body blow, not an ice-slide.
                    Vector3 flat = new Vector3(info.direction.x, 0f, info.direction.z).normalized;
                    float pop = info.type == DamageType.Thrown ? thrownVerticalPop : 0f;
                    float scale = light ? (trading ? .09f : .28f) : 1f;
                    body.AddImpulse(flat * info.impulse * (1f - pop)*scale + Vector3.up * info.impulse * pop);
                }

                if (trading && light) Flinch(info.point, info.direction * (info.impulse*.24f));
                else if (goblin != null && goblin.CanReact)
                {
                    if (health.Current > 0) goblin.React(info, false, false);
                }
                else if (skeleton && skeleton.CanReact)
                {
                    if (health.Current > 0) skeleton.React(info, false);
                }
                else Flinch(info.point, info.direction * info.impulse);

                if ((!poise || info.type == DamageType.Thrown) && (!poise || !poise.Resisting))
                    stagger = StartCoroutine(Stagger(Mathf.Min(.55f,staggerDuration + info.impulse * staggerPerImpulse)));
            }

        }

        /// <summary>
        /// Poise emptied: the MAJOR reaction — a long stagger (a real opening) and a
        /// bigger flinch than a chip hit. This is the tier that separates a heavy
        /// (one-hit break) or a light flurry from ordinary trading. Regardless of
        /// which reaction path the chip hits took, a break always reads as a beat.
        /// </summary>
        void HandlePoiseBreak(DamageInfo info)
        {
            if (health.IsDead) return;

            if (goblin != null && goblin.CanReact) goblin.React(info, true, false);
            else if (skeleton && skeleton.CanReact) skeleton.React(info, true);
            else Flinch(info.point, info.direction * (info.impulse * poiseBreakFlinchScale));

            if (stagger != null) StopCoroutine(stagger);
            stagger = StartCoroutine(Stagger(poiseBreakStagger));
        }

        IEnumerator Stagger(float duration)
        {
            body.SpeedMultiplier = staggerSpeedMultiplier;
            if (melee != null)
            {
                melee.Suppressed = true;
                if (melee.IsSwinging) melee.CancelSwing();
            }
            yield return new WaitForSeconds(duration);
            body.SpeedMultiplier = 1f;
            if (melee != null) melee.Suppressed = false;
            stagger = null;
        }

        void HandleDied(DamageInfo info)
        {
            if (stagger != null) StopCoroutine(stagger);

            // Brain off, senses off, body inert. The agent must go before the
            // controller or it keeps steering a corpse.
            if (brain != null) brain.enabled = false;
            if (senses != null) senses.enabled = false;
            if (melee != null) melee.Suppressed = true;
            if (body.Agent != null) body.Agent.enabled = false;
            body.enabled = false;
            if (body.Controller != null) body.Controller.enabled = false;
            DropEquipment(info);
            if (goblin && !CoopSession.Guest && info.instigator &&
                (FactionMember.Of(info.instigator.transform) == Faction.Player ||
                 info.instigator.GetComponentInParent<FirstPersonController>()))
                gameObject.AddComponent<GoblinRemains>();
            if(TryGetComponent<SkeletonBreakup>(out var remains))remains.RememberDeath(info.instigator);

            // MUST disable before ragdoll.Die() takes the bones over: NpcFlinch's
            // LateUpdate keeps forcibly overwriting bone.localRotation on a timer
            // (its own spring settling), completely independent of Health/death — if
            // still active (mid-decay from a recent hit, or a new one right on the
            // killing blow) it fights the ragdoll's physics for the SAME bones every
            // frame once they go non-kinematic. Each overwrite teleports a jointed
            // Rigidbody, and PhysX slams it back with a violent CharacterJoint
            // correction — limbs flying everywhere. Animation and physics must never
            // drive the same bone at once (see NpcRagdollReaction's own doc) — this
            // was invisible while the flinch bug meant it never actually rotated
            // anything; now that it reliably kicks bones, it has to be shut off here.
            if (flinch != null) flinch.enabled = false;
            if (boneReaction != null) boneReaction.enabled = false;

            // Full ragdoll death (physical + directional) if the goblin has one —
            // the killing blow throws it, and NpcRagdollReaction owns linger + sink
            // + destroy. Otherwise the death animation, then the code topple as a
            // last resort.
            // Full ragdoll death if the goblin has one AND the component is enabled
            // (a dormant/disabled ragdoll can't run its despawn coroutine — using it
            // anyway left the body half-ragdolled and stuck).
            if (ragdoll != null && ragdoll.isActiveAndEnabled && ragdoll.HasRagdoll)
            {
                Vector3 impulse = info.direction * (info.impulse + 3f);
                // A brittle skeleton breaks at contact, even mid-swing. The
                // full-body collapse is for enemies that stay in one piece.
                if (!(remains && remains.Brittle) && !useRagdollForReactions &&
                    ((goblin && goblin.CanReact) || (skeleton && skeleton.CanReact)))
                    StartCoroutine(Collapse(info, impulse));
                else ragdoll.Die(info.point, impulse);
                return;
            }

            bool animated = animDriver != null && animDriver.TriggerDeath();
            Flinch(info.point, info.direction * (info.impulse * 1.5f));
            StartCoroutine(animated ? Despawn() : ToppleAndDespawn(info));
        }

        bool gearReleased;
        internal void RestoreDisarmed()
        {
            gearReleased=true;
            if(TryGetComponent<PatrolGuard>(out var guard) && guard.Shield)
            {
                guard.Shield.gameObject.SetActive(false);
                guard.LoseShield();
            }
            if(!TryGetComponent<RandomMeshSelector>(out var selector) || selector.meshObjects==null)return;
            selector.enabled=false;
            foreach(var item in selector.meshObjects)
                if(item && item.TryGetComponent<MeshRenderer>(out var mesh))mesh.enabled=false;
        }

        internal void DropEquipment(DamageInfo blow)
        {
            if (gearReleased) return;
            gearReleased=true;
            // Goblin variants are nested inside the mace socket. Release only
            // the selected mesh, never the whole hierarchy of alternatives.
            if (goblin && TryGetComponent<RandomMeshSelector>(out var selector) && selector.meshObjects != null)
            {
                if(goblin.Defense && goblin.Defense.Shield)Release(goblin.Defense.Shield,blow);
                foreach (var item in selector.meshObjects)
                    if (item && item.TryGetComponent<MeshRenderer>(out var mesh) && mesh.enabled)
                        Release(mesh, blow);
                return;
            }

            if (!TryGetComponent<SkeletonGuard>(out _)) return;
            foreach (var mesh in GetComponentsInChildren<MeshRenderer>())
                if (mesh.enabled && mesh.transform.parent &&
                    mesh.transform.parent.name.EndsWith("Hand", System.StringComparison.Ordinal))
                    Release(mesh, blow);
        }

        internal void Release(MeshRenderer mesh, DamageInfo blow)
        {
            var item = mesh.gameObject;
            if (!item.activeInHierarchy) return;
            var grip = item.transform;
            var hand = grip.parent;
            while (hand.parent && !hand.name.EndsWith("Hand", System.StringComparison.Ordinal))
                hand = hand.parent;
            float side = hand.name.EndsWith("LeftHand", System.StringComparison.Ordinal) ? -1 : 1;
            Vector3 palm = grip.InverseTransformPoint(hand.position);
            grip.SetParent(null, true);
            item.layer = LayerMask.NameToLayer("Props");

            // Keep the original mesh pivot and FBX scale. Use a slightly
            // inset box with enough thickness for a blade to settle reliably.
            var box = item.AddComponent<BoxCollider>();
            var bounds = mesh.localBounds;
            box.center = bounds.center;
            var size = bounds.size * .94f;
            for (int axis = 0; axis < 3; axis++)
                size[axis] = Mathf.Max(size[axis], .038f / Mathf.Abs(grip.lossyScale[axis]));
            box.excludeLayers = LayerMask.GetMask("NPC", "Player", "Projectile");
            Vector3 massCenter = bounds.center;
            // A single head-width box would leave the handle hovering.
            if (mesh.name == "mace_spiked" || mesh.name == "Hammer")
            {
                int axis = size.x > size.y ? 0 : 1;
                if (size.z > size[axis]) axis = 2;
                var center = bounds.center;
                float sign = Mathf.Sign(center[axis] - palm[axis]);
                if (mesh.name == "mace_spiked")
                {
                    var head = item.AddComponent<SphereCollider>();
                    head.radius = .46f * Mathf.Max(size[(axis+1)%3], size[(axis+2)%3]);
                    center[axis] += sign * (.5f * size[axis] - head.radius);
                    head.center = center;
                    head.excludeLayers = box.excludeLayers;
                }
                else
                {
                    var head = item.AddComponent<BoxCollider>();
                    var headSize = size;
                    headSize[axis] *= .18f;
                    center[axis] += sign * size[axis] * .41f;
                    head.center = center;
                    head.size = headSize;
                    head.excludeLayers = box.excludeLayers;
                }
                massCenter = Vector3.Lerp(bounds.center, center, .52f);
                for (int i = 0; i < 3; i++)
                    if (i != axis) size[i] = .06f / Mathf.Abs(grip.lossyScale[i]);
            }
            box.size = size;
            var rb = item.AddComponent<Rigidbody>();
            rb.centerOfMass = Vector3.Scale(massCenter, grip.lossyScale);
            rb.mass = mesh.name == "Shield" ? 3.5f : 1.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.maxDepenetrationVelocity = 2;
            rb.angularDamping = .65f;
            rb.linearVelocity = transform.right * (side * .72f) + Vector3.up * .32f
                + blow.direction.normalized * Mathf.Clamp(blow.impulse * .09f, .2f, 1.5f);
            rb.angularVelocity = (transform.forward * side + transform.right * .6f) * (5f / rb.mass);
            if(TryGetComponent<RuskMantle>(out var warden))warden.KeepGear(rb);
            else if(!goblin && mesh.name=="Sword" && TryGetComponent<DepthCombat>(out var soldier) &&
                soldier.carried!=null && blow.instigator && blow.instigator.GetComponentInParent<PlayerWeaponSlots>() &&
                GearBook.Lookup(soldier.carried) is WeaponDefinition carried && soldier.Drop(item,carried))
            {
                // The released weapon itself is the pickup. Keep its existing physics.
            }
            else if(goblin && Campaign.Active && mesh.name=="Shield")item.AddComponent<GaolerShield>();
            else if(goblin && (Campaign.Active || DepthBalance.Enabled) && GearBook.Lookup(mesh.name switch {
                "Sword"=>"GoblinSword", "mace_spiked"=>"GoblinMace","Hammer"=>"GoblinHammer",_=>null }) is WeaponDefinition weapon)
                {
                if(!TryGetComponent<DepthCombat>(out var training))item.AddComponent<WeaponPickup>().weapon=weapon;
                else if(!training.Drop(item,weapon))item.AddComponent<DebrisCleanup>().lifetime=corpseLinger+sinkTime;
            }
            else item.AddComponent<DebrisCleanup>().lifetime = corpseLinger + sinkTime;
            if (droppedGear != null && droppedGear.surfaces)
                item.AddComponent<DroppedGearImpact>().Configure(droppedGear, mesh.name);
        }

        IEnumerator Collapse(DamageInfo info, Vector3 impulse)
        {
            bool bones = skeleton && skeleton.CanReact;
            float lead = bones ? skeleton.BeginCollapse(info) : goblin.React(info, true, true);
            yield return new WaitForSeconds(lead);
            if (bones && skeleton) skeleton.ReleaseToPhysics();
            else if (goblin != null) goblin.ReleaseToPhysics();
            if (ragdoll != null && ragdoll.isActiveAndEnabled) ragdoll.Die(info.point, impulse, fromCollapse: true);
            else yield return ToppleAndDespawn(info);
        }

        IEnumerator Despawn()
        {
            // The Die state plays itself out; we just clean up afterwards.
            yield return new WaitForSeconds(corpseLinger);
            yield return SinkAway();
        }

        /// <summary>
        /// Ease the corpse down through the floor, then destroy it. The animator
        /// must stop first or it keeps re-planting the bones at floor height every
        /// frame and the body never moves. Physical presence is already gone (the
        /// capsule was disabled at death), so nothing can stand on or collide with
        /// the sinking body.
        /// </summary>
        IEnumerator SinkAway()
        {
            if (TryGetComponent<GoblinRemains>(out var remains)) yield return remains.Retire();
            var anim = GetComponentInChildren<Animator>();
            if (anim != null) anim.enabled = false;

            Vector3 from = transform.position;
            Vector3 to = from + Vector3.down * sinkDepth;
            float t = 0f;
            while (t < sinkTime)
            {
                t += Time.deltaTime;
                // Ease-in: barely moving at first (unnoticeable start), gone by the end.
                float k = t / sinkTime;
                transform.position = Vector3.Lerp(from, to, k * k);
                yield return null;
            }
            Destroy(gameObject);
        }

        IEnumerator ToppleAndDespawn(DamageInfo info)
        {
            // No death clip: fall away from the blow.
            Vector3 axis = Vector3.Cross(Vector3.up, info.direction.sqrMagnitude > 0.01f ? info.direction : transform.forward);
            Quaternion from = transform.rotation;
            Quaternion to = Quaternion.AngleAxis(90f, axis.sqrMagnitude > 0.01f ? axis.normalized : transform.right) * from;

            float t = 0f;
            while (t < toppleTime)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / toppleTime);
                transform.rotation = Quaternion.Slerp(from, to, k);
                yield return null;
            }

            yield return new WaitForSeconds(corpseLinger);
            yield return SinkAway();
        }
    }
}
