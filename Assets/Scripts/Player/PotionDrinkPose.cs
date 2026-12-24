using UnityEngine;

namespace DungeonGen
{
    // Pivot the flask around its lip during the sip, in eye space.
    public sealed class PotionDrinkPose : MonoBehaviour
    {
        public Transform flask, stopper;
        public AudioClip pop;
        public AudioClip[] throws, breaks;
        public AudioClip clink;
        public const float Uncork = .52f, Swallow = .94f, Lowered = 1.67f;
        MeshRenderer glass;
        MaterialPropertyBlock liquid;
        internal bool IsMana { get; set; }

        void Awake()
        {
            glass = flask.GetComponent<MeshRenderer>();
            liquid = new MaterialPropertyBlock();
        }

        public void Pose(float t, CameraKick kick)
        {
            float S(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float draw = S(.07f,.42f);
            float twist = S(.4f,.52f);
            float popOut = S(Uncork,.61f);
            float tug = S(.41f,.52f)-S(.52f,.64f);
            float pull = S(.57f,.86f);
            float lift = S(.60f,.94f);
            float tip = S(.74f,1.07f);
            float swallow = S(.97f,1.05f)-S(1.05f,1.16f);
            float away = S(1.22f,1.54f);
            float dip = S(1.38f,1.55f);
            float flick = S(1.55f,1.75f);
            float near = lift-away;
            float tilt = tip-away;
            var rim = Vector3.Lerp(new Vector3(.24f,-.36f,.26f),new Vector3(.069f,.019f,.405f),draw);
            rim += new Vector3(-.014f,-.019f,.012f)*tug;
            rim += new Vector3(.013f,-.018f,0)*(popOut-lift);
            rim = Vector3.Lerp(rim,new Vector3(.006f,-.087f,.118f),near);
            rim += new Vector3(.023f,-.073f,-.11f)*dip + new Vector3(.23f,.16f,.24f)*flick;
            rim.y += .004f*swallow;
            var tiltRotation = Quaternion.Euler(0, -10*near, 0) *
                Quaternion.Euler(-16*(1-draw)+4*tug-66*near-68*tilt+7*swallow+14*away,
                    -9+12*draw-14*near, -23*(1-draw)+7*draw+3*tug+17*dip-62*flick);
            flask.localRotation = tiltRotation;
            flask.localPosition = rim-tiltRotation*(Vector3.up*.075f);
            liquid.SetFloat("_Drink",S(.96f,1.22f));
            liquid.SetFloat("_Mana",IsMana ? 1 : 0);
            glass.SetPropertyBlock(liquid);

            Vector3 cork = rim+tiltRotation*(Vector3.up*.010f);
            var turn = tiltRotation*Quaternion.Euler(0,-24*twist,0);
            cork += tiltRotation*new Vector3(-.019f,.067f,0)*popOut;
            var retreat = new Vector3(-.51f,-.41f,.31f);
            cork = Vector3.Lerp(cork,retreat,pull);
            turn = Quaternion.Slerp(turn,Quaternion.Euler(-24,12,42),pull);
            stopper.localPosition = cork;
            stopper.localRotation = turn;
            if (kick) kick.SetSustained(new Vector3(1.8f*(draw-lift)-5*near+1.8f*swallow,
                -.55f*tug,1.6f*near-.75f*tug));
        }

        public void Toss(ViewmodelCamera view, AudioSource sound, int index)
        {
            CoopSession.Toss(index);
            if (throws.Length > 0) CoopSession.PlayLocal(sound,throws[index % throws.Length], .25f);
            var impact = breaks.Length > 0 ? breaks[index % breaks.Length] : null;
            TossedFlask.Launch(flask, view, impact, clink, sound.outputAudioMixerGroup);
        }
    }
}
