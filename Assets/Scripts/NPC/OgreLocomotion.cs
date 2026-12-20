using UnityEngine;

namespace DungeonGen
{
    // Drive is opt-in. An external controller can instead move the root and
    // the same foot planner will follow its actual displacement.
    [DisallowMultipleComponent, DefaultExecutionOrder(-35)]
    public sealed class OgreLocomotion : MonoBehaviour
    {
        public enum Mode { Idle, Patrol, Investigate, Pursue, Retreat }
        [Min(0)] public float patrolSpeed=1.07f, investigateSpeed=.72f, pursuitSpeed=2.68f, retreatSpeed=.98f;
        [Min(.1f)] public float acceleration=3.4f, braking=5.8f;
        [Min(1)] public float turnSpeed=124;
        public Mode Intent { get; private set; }

        Vector3 heading, velocity;
        bool driven;
        CharacterController controller;
        NpcBrain brain;
        OgreBodyLanguage rig;

        void Awake()
        {
            controller=GetComponent<CharacterController>();
            brain=GetComponent<NpcBrain>();
            rig=GetComponent<OgreBodyLanguage>();
            heading=transform.forward;
        }

        // Facing is toward the threat even when backing away.
        public void Drive(Mode mode, Vector3 facing)
        {
            driven=true;
            Intent=mode;
            facing.y=0;
            if (facing.sqrMagnitude>.0001f) heading=facing.normalized;
        }

        public void Stop() => Drive(Mode.Idle,transform.forward);

        internal void BrakeForAttack()
        {
            if (driven) Stop();
        }

        public void Release()
        {
            driven=false;
            Intent=Mode.Idle;
            velocity=Vector3.zero;
        }

        void OnDisable() => Release();

        void Update()
        {
            if (!driven)
            {
                if (brain && brain.isActiveAndEnabled)
                    Intent=brain.IsRepositioning ? Mode.Retreat : brain.IsAlerted ? Mode.Pursue :
                        brain.IsInvestigating ? Mode.Investigate : Mode.Patrol;
                return;
            }
            float dt=Time.deltaTime;
            bool locked=rig && rig.Incapacitated;
            if(!locked) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(heading),turnSpeed*dt);
            float speed=Intent switch
            {
                Mode.Patrol=>patrolSpeed, Mode.Investigate=>investigateSpeed,
                Mode.Pursue=>pursuitSpeed, Mode.Retreat=>-retreatSpeed, _=>0
            };
            float alignment=Mathf.Clamp01(Vector3.Dot(transform.forward,heading));
            Vector3 desired=locked ? Vector3.zero : transform.forward*(speed*alignment);
            velocity=Vector3.MoveTowards(velocity,desired,(desired.sqrMagnitude<velocity.sqrMagnitude ? braking : acceleration)*dt);
            if (controller && controller.enabled) controller.Move(velocity*dt);
            else transform.position+=velocity*dt;
        }
    }
}
