using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Only player kills become evidence. The ragdoll can travel several metres
    // from the disabled agent, so use its actual chest for sight and approach.
    internal sealed class GoblinRemains : MonoBehaviour
    {
        internal static readonly List<GoblinRemains> Unreported = new();
        internal NpcBrain Examiner;
        internal float ReadyAt;
        internal Transform Chest { get; private set; }
        internal Vector3 Point => Chest ? Chest.position : transform.position + Vector3.up*.18f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBodies() => Unreported.Clear();

        void Awake()
        {
            var rig = GetComponentInChildren<Animator>();
            if (rig && rig.isHuman)
                Chest = rig.GetBoneTransform(HumanBodyBones.Chest) ?? rig.GetBoneTransform(HumanBodyBones.Hips);
            ReadyAt = Time.time + 1.65f;
            Unreported.Add(this);
        }

        void OnDisable() => Unreported.Remove(this);

        internal IEnumerator Retire()
        {
            Unreported.Remove(this);
            float deadline = Time.time + 12;
            while (Examiner && Examiner.isActiveAndEnabled && Time.time < deadline) yield return null;
            enabled = false;
        }
    }
}
