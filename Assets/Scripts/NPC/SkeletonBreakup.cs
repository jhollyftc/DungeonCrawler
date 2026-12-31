using UnityEngine;

namespace DungeonGen
{
    // The skeleton keeps ownership of every body for walk-through and sinking.
    // Only the constraints go away. The spine and pelvis stay together.
    [DisallowMultipleComponent]
    public sealed class SkeletonBreakup : MonoBehaviour, IDamageMitigator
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
        internal bool Brittle { get; private set; }
        Health life;

        // Even the lightest prison knife can prise loose a joint. Do not amplify
        // periodic damage, traps, friendly fire or the attacks of a summoned NPC.
        public Mitigation Mitigate(ref DamageInfo hit)
        {
            if(Brittle && hit.type==DamageType.Melee && hit.amount>0 &&
                hit.instigator && hit.instigator.GetComponentInParent<FirstPersonController>())
                hit.amount=Mathf.Max(hit.amount,Mathf.Ceil(life.max/3f));
            return Mitigation.None;
        }

        void Awake()
        {
            if(!body || !body.sharedMesh)return;
            Brittle=body.sharedMesh.name=="Skeleton_Wrists" && !GetComponent<SkeletonGuard>() && !GetComponent<ShrineNecromancer>();
            if(Brittle)
            {
                life=GetComponent<Health>();
                CreatureWear.PrepareBones(this);
                return;
            }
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

        // A central blow can drop the pelvis upright like a stool. Tip the
        // torso as one piece, with the same spin on each linked spine body.
        void TipTorso(Vector3 impulse)
        {
            var away=Vector3.ProjectOnPlane(impulse,Vector3.up);
            if(away.sqrMagnitude<.001f)away=-transform.forward;
            var spin=Vector3.Cross(Vector3.up,away.normalized)*2.85f;
            var pivot=transform.position+Vector3.up*1.25f;
            foreach(var bone in body.bones)
            {
                if(!bone || bone.name is not ("mixamorig:Hips" or "mixamorig:Spine" or
                    "mixamorig:Spine1" or "mixamorig:Spine2"))continue;
                if(!bone.TryGetComponent<Rigidbody>(out var part) || part.isKinematic)continue;
                part.angularVelocity+=spin;
                part.linearVelocity+=Vector3.Cross(spin,part.worldCenterOfMass-pivot);
            }
        }

        internal void Release(Vector3 hit, Vector3 impulse)
        {
            SettledAt=Time.time+.72f;
            if (released || !body || !separatedSkin || seams == null || seams.Length == 0) return;
            released = true;
            body.sharedMesh = TryGetComponent<CreatureWear>(out var wear)?wear.FallenSkin(separatedSkin):separatedSkin;
            if(Brittle)TipTorso(impulse);
            // Voiced death takes already contain this crash. For a missing jaw
            // or skull, follow the impact click with the dry collapse on release.
            if(Brittle && wear && wear.Voiceless && TryGetComponent<CreatureAudio>(out var sound))
                sound.Fall();
            // Detached limbs can now roll beyond the original animation bounds.
            body.updateWhenOffscreen = true;
            if (TryGetComponent<SkeletonFingers>(out var fingers) && fingers.hands)
                fingers.hands.updateWhenOffscreen = true;

            int count = Brittle ? seams.Length : Mathf.Min(seams.Length, Random.Range(1, 4) + (Random.value < .25f ? 1 : 0));
            for (int i = 0; i < count; i++)
            {
                int pick = Random.Range(i, seams.Length);
                (seams[i], seams[pick]) = (seams[pick], seams[i]);
                var joint = seams[i];
                if (!joint || !joint.TryGetComponent<Rigidbody>(out var part)) continue;
                Destroy(joint);
                // Remove parent motion, retaining the hand/foot and any distal joints.
                part.transform.SetParent(transform, true);
                if(Brittle && wear && wear.MissingJoint(part.name))
                {
                    // Keep the skin's transform references without invisible impacts.
                    part.detectCollisions=false;
                    part.isKinematic=true;
                    continue;
                }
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
                    + drift * Random.Range(1.1f, 1.95f)*(Brittle?1.48f:1) + Vector3.up * (Brittle?1.32f:.55f);
                part.angularVelocity += Random.onUnitSphere * Random.Range(3f, 6f)*(Brittle?1.65f:1);
            }
        }
    }
}
