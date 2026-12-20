using DungeonGen;
using UnityEngine;

public sealed partial class KoboldBodyLanguage
{
    public enum Collapse { Backward, Side, Forward }
    public Collapse FallStyle { get; private set; }
    public bool Falling { get; private set; }
    public bool Settled { get; private set; }
    public const float FallDuration = 1.95f;
    double fallStart;
    Quaternion[] startPose, startTail;
    Vector3 startHips;
    Vector3[] fallFeet;
    float fallSide, startBlink, startCurl, startBrow, rush;
    bool airborne, fallHeard;
    Quaternion basis;

    void BeginFall(DamageInfo hit)
    {
        if (Falling) return;
        Falling = true;
        fallHeard = false;
        fallStart = Time.timeAsDouble;
        Vector3 push = transform.InverseTransformDirection(hit.direction);
        rush = run;
        airborne = Bite && age > ContactTime + Takeoff && age < ContactTime + Landing;
        FallStyle = airborne || run > .52f || hit.DownwardStrike > .6f ? Collapse.Forward :
            Mathf.Abs(push.x) > Mathf.Abs(push.z) + .05f ? Collapse.Side :
            push.z > .1f ? Collapse.Forward : Collapse.Backward;
        fallSide = push.x < 0 ? -1 : 1;
        startHips = bones[0].localPosition;
        fallFeet = new[] {transform.InverseTransformPoint(bones[16].position)/height,
            transform.InverseTransformPoint(bones[19].position)/height};
        startPose = new Quaternion[bones.Length];
        startTail = new Quaternion[tail.Length];
        Quaternion inv = Quaternion.Inverse(transform.rotation);
        for (int i = 0; i < bones.Length; i++) startPose[i] = inv * bones[i].rotation;
        for (int i = 0; i < tail.Length; i++) startTail[i] = inv * tail[i].rotation;
        startBlink = skin.GetBlendShapeWeight(0);
        startBrow = skin.GetBlendShapeWeight(1);
        startCurl = skin.GetBlendShapeWeight(2);
        ClearReactions(hit);
        skin.localBounds = new Bounds(Vector3.zero, Vector3.one * height * 2);
    }

    void FallBone(int i, Quaternion pose, float amount)
    {
        bones[i].rotation = basis * Quaternion.Slerp(startPose[i], pose, amount);
    }

    void FallLocal(int i, Quaternion pose, float amount)
    {
        bones[i].rotation = Quaternion.Slerp(basis * startPose[i], bones[i].parent.rotation * pose, amount);
    }

    void AdvanceFall()
    {
        if (Settled) return;
        basis = transform.rotation;
        float t = (float)(Time.timeAsDouble - fallStart);
        bool prone = FallStyle == Collapse.Forward;
        bool lateral = FallStyle == Collapse.Side;
        float speed = airborne ? 1.42f : 1 + .26f * rush;
        float u = t * speed;
        float shock = Beat(u, 0, .135f, .155f, .426f);
        float buckle = Ease(.135f, .55f, u);
        float catchBreath = Beat(u, .53f, .67f, .71f, .94f);
        float tip = Ease(prone ? .53f : .42f, prone ? 1.02f : .91f, u);
        float contact = prone ? 1.02f : .91f;
        if (!fallHeard && u >= contact)
        {
            fallHeard = true;
            SoundCue?.Invoke(Sound.Fall);
        }
        float bounce = Beat(u, contact, contact + .078f, contact + .09f, contact + .235f);
        float rest = Ease(contact, contact + .48f, u);
        float blend = Ease(0, airborne ? .34f : .24f, u);
        float s = fallSide;

        float y = prone ? .399f - .175f*buckle - .109f*tip + .011f*Beat(u,.53f,.68f,.76f,.98f) :
            .398f - .207f*buckle - .062f*tip;
        float z = prone ? -.056f + .103f*buckle + .133f*tip + (airborne ? .20f : .06f*rush) :
            -.06f - (lateral ? .091f : .173f)*buckle - .052f*tip;
        float x = s * ((lateral ? .218f : .046f)*buckle + .031f*shock);
        y += .012f * bounce + .008f * catchBreath;
        bones[0].localPosition = Vector3.Lerp(startHips, new Vector3(x,y,z)*height, blend);

        float pitch = prone ? 22 + 16*shock + 23*buckle - 12*catchBreath + 38.2f*tip + 1.25f*rest - 3*bounce :
            11 - 34*shock - 12*buckle + 7*catchBreath - 91.8f*tip + 4*bounce;
        float hip = prone ? 8 + 15*buckle + 60*tip : -54*buckle - 27*tip;
        float turn = s * (24*shock + (lateral ? 36 : 8)*buckle + (lateral ? 22 : -5)*tip);
        float lean = s * ((lateral ? -32 : -10)*shock - 12*buckle + 9*tip);
        FallBone(0, Quaternion.Euler(hip, turn*.42f, lean*.25f), blend);
        FallBone(1, Quaternion.Euler(Mathf.Lerp(hip,pitch,.58f), turn*.75f, lean*.5f), blend);
        FallBone(2, Quaternion.Euler(pitch, turn, lean), blend);
        FallLocal(3, Quaternion.Euler(-18*shock + 16*buckle - (prone ? 24 : 6)*tip + 6*bounce,
            s*(12*shock + (prone ? 77 : 39)*tip), -s*(9*buckle+6*rest)), Ease(0,.18f,u));

        for (int i = 0; i < 2; ++i)
        {
            int sign = i*2-1;
            float lead = sign*s;
            float drop = Ease(.12f+.04f*lead,.55f,u);
            int leg = 14 + 3*i;
            float thigh = 7*drop + (95+lead*4)*tip + 75*tip*(1-tip);
            float spread = sign * ((prone ? 11 : 19)*drop + lead*8*tip);
            if (!prone)
            {
                float roll = -24*drop - (45+lead*9)*tip;
                float soleY = .1f - .032f*Ease(0,25,-roll) - .022f*tip
                    + .005f*Beat(u,.22f,.33f,.47f,.55f);
                float slide = Ease(.17f, .77f+.06f*lead, u);
                Vector3 goal = new Vector3(sign*(.124f+.066f*slide) + (lateral ? s*.06f*slide : 0),
                    soleY + (.013f+.011f*lead)*Beat(u,.27f,.46f,.49f,.74f),
                    -.092f + (.112f+.034f*lead)*slide);
                Vector3 ankle = Vector3.Lerp(fallFeet[i],goal,blend);
                Vector3 pole = new Vector3(sign*(.28f+.32f*drop),1.9f*drop,1);
                PlantLeg(leg,sign,transform.TransformPoint(ankle*height),pole);
                FallBone(leg+2,Quaternion.Euler(roll,sign*24*drop,0),blend);
            }
            else
            {
                FallBone(leg, Quaternion.Euler(thigh, turn*.39f, spread), blend);
                float footPitch = 74*drop + (68+lead*5)*tip;
                float rad = footPitch*Mathf.Deg2Rad;
                float sole = Mathf.Max(.055f, .096f*Mathf.Cos(rad)+.227f*Mathf.Sin(rad)+.004f*(1-drop));
                float kneeY = transform.InverseTransformPoint(bones[leg+1].position).y/height;
                float targetY = sole + .009f*tip + .009f*bounce + .023f*tip*(1-tip)
                    + .002f*Beat(u,.86f,.94f,.955f,1.01f) + .002f*Beat(u,.12f,.16f,.21f,.25f);
                float angle = Mathf.Acos(Mathf.Clamp((kneeY-targetY)/.214f,-1,1))*Mathf.Rad2Deg;
                float shin = angle-33.4f;
                FallBone(leg+1, Quaternion.Euler(shin, turn*.37f+sign*8*drop, 0), blend);
                FallBone(leg+2, Quaternion.Euler(footPitch,turn*.37f+sign*13*drop,0), blend);
                if (airborne && u < .34f)
                {
                    var foot = bones[leg+2];
                    Vector3 at = transform.InverseTransformPoint(foot.position)/height;
                    Vector3 forward = transform.InverseTransformDirection(foot.forward);
                    Vector3 up = transform.InverseTransformDirection(foot.up);
                    float support = Mathf.Max(.100f*up.y - .161f*forward.y,.096f*up.y - .227f*forward.y) + .001f;
                    if (at.y < support)
                    {
                        var rotation = foot.rotation;
                        at.y = support;
                        PlantLeg(leg,sign,transform.TransformPoint(at*height));
                        foot.rotation = rotation;
                    }
                }
            }
            bones[26+i].rotation=Quaternion.Slerp(bones[leg].rotation,bones[leg+1].rotation,.5f);

            int a=4+i*5;
            float reach = Beat(u,.22f,.54f,.71f,1.03f);
            float arm = Ease(.42f+.08f*lead,contact+.06f*lead,u);
            FallLocal(a,Quaternion.Euler(0,-sign*7,0),blend);
            float heading = (prone ? 49 : -23)*reach + (prone ? 9+lead*23 : -10+lead*34)*arm;
            if (airborne && lead < 0) heading -= 47 * arm;
            float upper = -58+45*shock+39*arm+12*reach+4*bounce;
            float fore = -14-31*reach+11*arm+6*bounce - (prone ? 8*arm : 0);
            FallBone(a+1,Quaternion.Euler(0,turn-sign*heading,0)*Quaternion.AngleAxis(sign*upper, Vector3.forward),blend);
            float elbowHeight = transform.InverseTransformPoint(bones[a+2].position).y / height;
            fore = Mathf.Max(fore, Mathf.Clamp(((prone ? .065f : .089f + .006f*reach)-elbowHeight)*229, -50, 32));
            FallBone(a+2,Quaternion.Euler(0,turn-sign*(84-37*shock-25*arm+lead*18*arm),0)
                * Quaternion.AngleAxis(sign*fore,Vector3.forward)
                * Quaternion.AngleAxis(-44+36*arm,Vector3.right),blend);
            FallLocal(a+3,Quaternion.Euler(0,sign*12*arm,sign*(-14+14*arm)),blend);
            FallLocal(a+4,Quaternion.Euler(0,0,-sign*(24-20*shock-17*arm+12*rest)),blend);
            FallLocal(20+i,Quaternion.Euler(0,sign*(22*shock+18*tip),sign*(-24*shock-19*buckle+10*bounce)),blend);
            FallLocal(24+i,Quaternion.identity,blend);
        }
        FallLocal(22,Quaternion.Euler(6+19*shock+6*buckle-5*rest,0,0),blend);
        FallLocal(23,Quaternion.identity,blend);
        skin.SetBlendShapeWeight(0,Mathf.Lerp(startBlink,100*Mathf.Max(shock,Ease(.55f,.97f,u)),blend));
        skin.SetBlendShapeWeight(1,Mathf.Lerp(startBrow,75*shock,blend));
        skin.SetBlendShapeWeight(2,Mathf.Lerp(startCurl,55*shock,blend));
        FallTail(t,u,shock,buckle,tip);
        if(t>=FallDuration)
        {
            Settled=true;
            startPose=startTail=null;
            fallFeet=null;
        }
    }

    void FallTail(float t,float u,float shock,float buckle,float tip)
    {
        for(int i=0;i<tail.Length;i++)
        {
            float f=i/(float)(tail.Length-1);
            float curl=Beat(t,.45f+.22f*f,.84f+.19f*f,.92f+.2f*f,1.55f+.28f*f);
            float yaw=-fallSide*(19*shock+52*buckle+40*f*tip+27*curl);
            // Route the tail around the outside of the legs as the hips roll.
            if (FallStyle != Collapse.Forward) yaw -= fallSide * 24 * tip;
            else yaw -= fallSide * (airborne ? 34 : 13) * tip;
            float y=transform.InverseTransformPoint(tail[i].position).y/height;
            float floor=.050f*(1-f)+.006f;
            float pitch=Mathf.Clamp((floor-y)*750,-62,26)+17*shock+12*curl;
            if(FallStyle==Collapse.Forward)
            {
                float arc = Mathf.Lerp(1, 0, Ease(0,.66f,f));
                pitch = Mathf.Lerp(pitch, (48 - 159*f)*tip + 8*curl, arc*tip);
                yaw *= 1-.14f*tip;
            }
            tail[i].rotation=basis*Quaternion.Slerp(startTail[i],Quaternion.Euler(pitch,yaw,0),Ease(0,.26f+.06f*f,u));
        }
    }
}
