using UnityEngine;

namespace DungeonGen
{
    // Only present on released equipment. Contacts, rather than the death
    // timer, determine the position, timing and strength of the clatter.
    public sealed class DroppedGearImpact : MonoBehaviour
    {
        [System.Serializable]
        public class Bank
        {
            public SurfaceLibrary surfaces;
            public AudioClip[] blades, heavy, shields;
        }

        SurfaceLibrary surfaces;
        AudioClip[] clips;
        float gain, nextImpact;
        int played;

        public void Configure(Bank bank, string item)
        {
            surfaces = bank.surfaces;
            bool shield = item == "Shield";
            clips = shield ? bank.shields : item == "Sword" ? bank.blades : bank.heavy;
            gain = shield ? .59f : .67f;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (played >= 2 || Time.time < nextImpact || collision.contactCount == 0 ||
                !surfaces || clips == null || clips.Length == 0) return;
            if (collision.collider.GetComponentInParent<Health>()) return;

            ContactPoint contact = collision.GetContact(0);
            // A blade landing across a shield can be rotating rapidly even
            // when the centre of mass is barely moving. Include the impulse.
            float speed = Mathf.Max(Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)),
                collision.impulse.magnitude / contact.thisCollider.attachedRigidbody.mass);
            if (collision.collider.GetComponentInParent<DroppedGearImpact>() &&
                (played != 0 || contact.normal.y < .25f)) return;
            if (speed < (played == 0 ? .7f : 1.6f) || AudioCull.TooFar(contact.point, 21)) return;
            float volume = gain * Mathf.Lerp(.32f, 1f, Mathf.InverseLerp(.7f, 4.7f, speed));
            if (played > 0) volume *= .32f;
            played++;
            nextImpact = Time.time + .17f;
            var spatial = surfaces.impactSpatial;
            spatial.minDistance = 2.25f;
            OneShotAudioPool.Play(clips[Random.Range(0, clips.Length)], contact.point + contact.normal * .08f,
                volume, Random.Range(.93f, 1.06f), surfaces.impactMixerGroup, spatial);
        }
    }
}
