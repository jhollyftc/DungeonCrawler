using UnityEngine;

namespace DungeonGen
{
    // The skeleton keeps ownership of every body for walk-through and sinking.
    // Only the constraints go away. The spine and pelvis stay together.
    [DisallowMultipleComponent]
    public sealed class SkeletonBreakup : MonoBehaviour
    {
        public SkinnedMeshRenderer body;
        public Mesh separatedSkin;
        public CharacterJoint[] seams;
        bool released;
        internal static readonly System.Collections.Generic.List<SkeletonBreakup> Fallen=new();
        internal bool Conjured;
        internal ShrineNecromancer Claim;
        internal Transform Pelvis { get; private set; }
        internal float SettledAt { get; private set; }

        void Awake()
        {
            if(!body || !body.sharedMesh)return;
            CreatureWear.Prepare(body.sharedMesh);
            if(body.sharedMesh.name=="Skeleton_Wrists")CreatureWear.Prepare(separatedSkin);
        }

        internal void RememberDeath(GameObject killer)
        {
            if(Conjured || !body || !killer || !killer.GetComponentInParent<FirstPersonController>() ||
               TryGetComponent<ShrineNecromancer>(out _))return;
            foreach(var bone in body.bones)
                if(bone && bone.name=="mixamorig:Hips"){Pelvis=bone;break;}
            if(Pelvis && !Fallen.Contains(this))Fallen.Add(this);
        }

        internal void Forget()
        {
            Fallen.Remove(this);
            Claim=null;
        }

        void OnDisable()=>Forget();

        internal void Release(Vector3 hit, Vector3 impulse)
        {
            SettledAt=Time.time+.72f;
            if (released || !body || !separatedSkin || seams == null || seams.Length == 0) return;
            released = true;
            body.sharedMesh = TryGetComponent<CreatureWear>(out var wear)?wear.FallenSkin(separatedSkin):separatedSkin;
            // Detached limbs can now roll beyond the original animation bounds.
            body.updateWhenOffscreen = true;
            if (TryGetComponent<SkeletonFingers>(out var fingers) && fingers.hands)
                fingers.hands.updateWhenOffscreen = true;

            int count = Mathf.Min(seams.Length, Random.Range(1, 4) + (Random.value < .25f ? 1 : 0));
            for (int i = 0; i < count; i++)
            {
                int pick = Random.Range(i, seams.Length);
                (seams[i], seams[pick]) = (seams[pick], seams[i]);
                var joint = seams[i];
                if (!joint || !joint.TryGetComponent<Rigidbody>(out var part)) continue;
                Destroy(joint);
                // Remove parent motion, retaining the hand/foot and any distal joints.
                part.transform.SetParent(transform, true);
                // A loose upper arm is narrow enough to cross a floor in
                // one physics step, especially after a joint releases under load.
                part.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                part.maxDepenetrationVelocity = 1.6f;
                part.maxLinearVelocity = 5f;
                part.linearDamping = .45f;
                part.angularDamping = .75f;
                var away = Vector3.ProjectOnPlane(part.worldCenterOfMass - transform.position, Vector3.up);
                var radial = Vector3.ProjectOnPlane(part.worldCenterOfMass - hit, Vector3.up);
                var drift = (.8f * away.normalized + .4f * radial.normalized +
                    .35f * impulse.normalized + Random.insideUnitSphere * .3f).normalized;
                part.linearVelocity = Vector3.ClampMagnitude(part.linearVelocity, 1.6f)
                    + drift * Random.Range(1.1f, 1.95f) + Vector3.up * .55f;
                part.angularVelocity += Random.onUnitSphere * Random.Range(3f, 6f);
            }
        }
    }
}
