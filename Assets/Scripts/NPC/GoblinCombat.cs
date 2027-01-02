using UnityEngine;

namespace DungeonGen
{
    // One scaled clock drives the pose, sound and damage. No Animator event
    // is needed, so even an off-camera goblin can finish its attack.
    internal sealed class GoblinCombat
    {
        internal enum Move { None, Overhead, Sweep, Jab, Feint, Dodge }
        internal struct Pose
        {
            public float amount, drop, pitch, twist, roll, armLag;
            public Vector3 wrist, shaft, offHand, shift, step;
            public Vector3 leftStep;
            public float headPitch, headRoll, headYaw;

            public Pose(float down, float forward, float yaw, float lean, Vector3 grip, Vector3 direction, Vector3 free)
            {
                headYaw = headPitch = headRoll = armLag = 0f; leftStep = shift = step = Vector3.zero;
                amount = 1f; drop = down; pitch = forward; twist = yaw; roll = lean;
                wrist = grip; shaft = direction.normalized; offHand = free;
            }
        }

        readonly MeleeAttack melee;
        readonly NpcMeleeAudio audio;
        float start, impact, release, finish, nextFeint, nextDodge, dodgeSide, cancelledAt;
        Pose interrupted;
        bool hit, resolved, sounded, desperate;
        Move last;
        public Move Current { get; private set; }
        public bool Active => Current != Move.None;
        public bool CanFeint => !Active && Time.time >= nextFeint;
        public float ImpactDelay => impact;
        internal bool Slipping => Current == Move.Dodge && Time.time-start >= .065f && Time.time-start < .32f;
        public bool Committed => Active && Current != Move.Dodge && Time.time - start >= release;
        public bool Missed => resolved && !hit;
        public Pose CurrentPose { get; private set; }

        public GoblinCombat(MeleeAttack attack, NpcMeleeAudio sound)
        {
            melee = attack;
            audio = sound;
        }

        public void Subscribe()
        {
            melee.OnHitLanded += Connected;
            melee.OnEnvironmentHit += HitWall;
            melee.OnSwingCancelled += Cancelled;
        }

        public void Unsubscribe()
        {
            Interrupt();
            melee.OnHitLanded -= Connected;
            melee.OnEnvironmentHit -= HitWall;
            melee.OnSwingCancelled -= Cancelled;
        }

        void Connected(IDamageable victim, DamageInfo info) => hit = true;
        void HitWall(Vector3 point, Vector3 normal, Collider obstacle) => hit = true;
        void Reset() { Current = Move.None; CurrentPose = default; }

        void Cancelled()
        {
            if (!Active) return;
            interrupted = CurrentPose;
            cancelledAt = Time.time;
            Current = Move.None;
        }

        public void Interrupt()
        {
            if (melee.PoseDriven) melee.CancelSwing();
            interrupted = default;
            Reset();
        }

        public Move Choose(bool wounded, bool close, float feintChance)
        {
            if (!wounded && !close && Time.time >= nextFeint && Random.value < feintChance)
                return Move.Feint;
            float roll = Random.value;
            Move choice = roll < (wounded ? 0.62f : close ? 0.45f : 0.2f)
                ? Move.Jab : roll < 0.77f ? Move.Sweep : Move.Overhead;
            if (choice == last && !wounded)
                choice = choice == Move.Sweep ? Move.Overhead : Move.Sweep;
            return choice;
        }

        public bool CanDodge => !Active && Time.time >= nextDodge && melee.CanAttack;
        public bool Begin(Move move, bool wounded, float side = 1f)
        {
            if (CoopSession.Predicting || Active || !melee.CanAttack || move == Move.None) return false;
            CoopSession.Strike(melee,(int)move,wounded,side);
            Current = move;
            if(move==Move.Dodge)
            {
                var skid=Resources.Load<AudioClip>("WorldFoley/Skid"+Random.Range(1,4));
                OneShotAudioPool.Play(skid,melee.transform.position+Vector3.up*.12f,.48f,1.18f,null,AudioSpatial.Default);
            }
            interrupted = default;
            start = Time.time;
            dodgeSide = Mathf.Sign(side);
            desperate = wounded;
            hit = resolved = sounded = false;
            if (move == Move.Dodge || move == Move.Feint)
            {
                release = 0.22f;
                finish = move == Move.Dodge ? 0.56f : 0.54f;
                if (move == Move.Dodge) nextDodge = start + 4.5f;
                else nextFeint = start + 6f;
                return true;
            }
            float tempo = wounded ? 0.84f : 1f;
            // Keep the anticipation readable even when wounded. Only accelerate the release and recovery.
            impact = move == Move.Overhead ? 0.76f : move == Move.Sweep ? 0.64f : 0.56f;
            float extra=melee.TryGetComponent<DepthCombat>(out var training)?training.weaponBonus:0;
            impact+=extra;
            release = impact - (move == Move.Overhead ? 0.24f : move == Move.Sweep ? 0.21f : 0.14f) * tempo;
            finish = impact + extra + (move == Move.Jab ? 0.38f : 0.63f) * tempo;
            if (!melee.BeginAttack(true)) { Reset(); return false; }
            last = move;
            return true;
        }

        public void Tick()
        {
            if (!Active)
            {
                if (interrupted.amount > 0f)
                {
                    Pose recoil = interrupted;
                    float fade = 1f - Ease(0,0.2f,Time.time - cancelledAt);
                    recoil.amount *= fade;
                    recoil.armLag *= fade;
                    recoil.step *= fade;
                    CurrentPose = recoil;
                    if (recoil.amount <= 0f) interrupted = default;
                }
                return;
            }
            if (melee.Suppressed || !melee.isActiveAndEnabled) { Interrupt(); return; }
            float t = Time.time - start;
            bool strike = Current != Move.Dodge && Current != Move.Feint;
            if (strike && !resolved)
            {
                if (!sounded && t >= impact - 0.105f)
                {
                    sounded = true;
                    if (audio != null) audio.PoseWhoosh();
                }
                if (t >= impact)
                {
                    resolved = true;
                    melee.PoseImpact();
                    if (!Active) return; // A block or parry can cancel inside the sweep.
                    if (!hit) finish += Current == Move.Jab ? 0.13f : 0.29f;
                }
            }
            if (t >= finish) { Reset(); return; }
            CurrentPose = Sample(t);
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a,b,t));
        static Vector3 V(float x, float y, float z) => new Vector3(x,y,z);

        Pose Sample(float t)
        {
            if (Current == Move.Dodge)
            {
                var duck = new Pose(0.09f, 29, -12*dodgeSide, -23*dodgeSide,
                    V(0.25f,0.035f,0.17f), V(0.6f,0.8f,0.2f), V(-0.17f,0.03f,0.27f));
                duck.amount = Ease(0,0.15f,t) * (1f - Ease(0.28f,finish,t));
                return duck;
            }
            if (Current == Move.Feint)
            {
                var fake = new Pose(-0.025f,-16,26,-8,V(0.29f,0.225f,0.07f),
                    V(-0.12f,0.94f,-0.48f),V(-0.19f,0.1f,0.25f));
                fake.amount = 0.83f * Ease(0,release,t) * (1f - Ease(0.26f,finish,t));
                return fake;
            }

            // Work in seconds relative to contact. Lead with the weight shift,
            // then the shoulder, then the hand. Carry each arc through contact.
            float tempo = desperate ? 0.84f : 1f;
            float u = (t - impact) / tempo;
            float recovery = (finish - impact) / tempo;
            bool jab = Current == Move.Jab;
            // Briefly resist contact locally. Damage, AI and the rest of the
            // scene keep their clocks. An empty swing carries straight through.
            float hold = jab ? 0.034f : Current == Move.Sweep ? 0.05f : 0.067f;
            if (resolved && hit)
            {
                recovery -= hold;
                u = Mathf.Max(0f, u - hold);
            }
            float plant = Ease(jab ? -0.18f : -0.27f, -0.053f, u)
                        * (1f - Ease(recovery * 0.42f, recovery, u));
            float drive = Ease(jab ? -0.123f : -0.18f, 0.04f, u);
            float miss = Missed ? Ease(0,0.18f,u) : 0;
            float settle = Ease(0, 0.085f, u) * (1 - Ease(0.09f, 0.22f, u));
            float recover = Ease(jab ? 0.10f : 0.16f, recovery, u);
            // The hand accelerates after the step. Ease back into motion
            // after contact so the follow-through doesn't start with a pop.
            float swing = u * (jab ? 1.55f : 1.94f);
            if (resolved && hit) swing = 1.15f * u * u / (u + 0.024f);
            float coil = Ease(-0.33f,-0.15f,u) * (1 - drive);
            Vector3 counter = V(-0.31f,-0.115f,-0.10f);
            Pose p;
            if (Current == Move.Sweep)
            {
                // Turn through a broad, level arc and unwind below the chin.
                float turn = Ease(-0.23f,0.155f,swing);
                float arc = Mathf.Lerp(115,-82,Ease(-0.21f,0.175f,swing)) * Mathf.Deg2Rad;
                float hand = Mathf.Lerp(110,-20,turn) * Mathf.Deg2Rad;
                float low = Ease(-0.04f,0.14f,swing);
                p = new Pose(0.088f - 0.047f*drive + 0.036f*coil, 12+3*turn, 65+13*coil-122*drive, -14+28*turn,
                    V(0.34f*Mathf.Sin(hand), -0.068f-0.092f*low, 0.34f*Mathf.Cos(hand)),
                    V(Mathf.Sin(arc),0.025f-0.255f*low,Mathf.Cos(arc)),
                    Vector3.Lerp(V(-0.14f,-0.12f,0.26f),counter,drive));
                p.shift = V(0.081f-0.185f*drive,0,0.085f*drive);
            }
            else if (jab)
            {
                // Spring from a low crouch, punch upward and snap the elbow back.
                float thrust = Ease(-0.145f,0.015f,swing) * (1-Ease(0.064f,0.28f,swing));
                p = new Pose(0.137f-0.126f*drive, 28-23*drive, 28-57*drive, 16-29*drive,
                    Vector3.Lerp(V(0.275f,-0.154f,-0.019f), V(0.12f,0.095f,0.31f),thrust),
                    Vector3.Lerp(V(0.56f,0.12f,0.8f),V(0.09f,0.52f,0.86f),thrust),
                    Vector3.Lerp(V(-0.18f,-0.02f,0.22f),counter,thrust));
                p.shift = V(-0.04f,0,-0.04f+0.195f*drive);
            }
            else
            {
                // Reach up, hesitate, then fold over the planted foot.
                float arc = Mathf.Lerp(130,-20,Ease(-0.24f,0.061f,swing)) * Mathf.Deg2Rad;
                float hand = Ease(-0.25f,0.115f,swing);
                float down = Ease(-0.09f,0.096f,swing);
                float gather = Ease(0,0.16f,t) * (1 - Ease(0.16f,0.42f,t));
                p = new Pose(-0.036f+0.104f*drive+0.135f*gather,-26+60*drive+42*gather-8*coil,27-46*drive,-10+17*drive,
                    V(0.279f-0.224f*hand,0.236f-0.174f*hand-0.085f*down,0.05f+0.29f*hand),
                    V(-0.15f,Mathf.Sin(arc),Mathf.Cos(arc)),
                    Vector3.Lerp(V(-0.2f,0.135f,0.22f),counter,drive));
                p.shift = V(-0.06f+0.12f*drive,0,-0.075f+0.19f*drive);
            }
            p.pitch += miss*8f + settle*4f;
            p.drop += settle * (jab ? 0.013f : 0.031f);
            p.roll += miss*9f;
            p.step = V(0.068f*plant,0.085f*Mathf.Sin(Mathf.PI*plant), (jab ? 0.265f : 0.225f)*plant);
            p.amount = Ease(0, release * (jab ? 0.62f : 0.73f), t) * (1 - recover);
            p.armLag = (1 - recover) * recover * (jab ? 0.38f : 0.76f);
            return p;
        }
    }
}
