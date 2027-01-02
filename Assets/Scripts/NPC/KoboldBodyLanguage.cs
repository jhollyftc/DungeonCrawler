using UnityEngine;

/// <summary>Lookout and locomotion poses for the Kobold_Character rig.</summary>
public sealed partial class KoboldBodyLanguage : MonoBehaviour
{
    internal enum Sound { Step, Exertion, Swipe, Bite, Land, Evade, Fall }
    internal event System.Action<Sound> SoundCue;
    public SkinnedMeshRenderer skin;
    Transform[] bones;
    Vector3 hips;
    readonly Vector3[] anchors = new Vector3[2];
    float clock;
    float height;
    float side;
    float injury, strain, pant;
    internal bool underCover;
    float crouch;

    void Awake()
    {
        if (!skin || (bones = skin.bones).Length < 28)
        {
            enabled = false;
            return;
        }
        hips = bones[0].localPosition;
        height = hips.y / .439f;
        for (int i = 0; i < 2; i++)
            anchors[i] = transform.InverseTransformPoint(bones[16 + i * 3].position);
        clock = Random.Range(0f, 14f);
        side = Random.value > .5f ? 1 : -1;
    }

    // Keep procedural feet and the pelvis in the same proportion. The
    // controller, navigation radius and combat distances stay at prefab scale.
    internal void FitStature(float factor)
    {
        if (bones == null || bones.Length < 28) return;
        hips *= factor;
        height *= factor;
        bones[0].localPosition = hips;
        bones[0].localScale *= factor;
        for (int i = 0; i < anchors.Length; ++i) anchors[i] *= factor;
        ResetFeet();
    }

    public void Restart()
    {
        clock = 0;
        gazeBlend = 0;
        gazeAngles = Vector2.zero;
        side = 1;
    }

    static float Ease(float a, float b, float t) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    static float Beat(float t, float start, float peak, float release, float end) =>
        Ease(start, peak, t) - Ease(release, end, t);

    void LateUpdate()
    {
        if (Falling) { AdvanceFall(); return; }
        AdvanceFeet(Time.deltaTime);
        AdvanceAttack();
        AdvanceReactions();
        injury = Mathf.MoveTowards(injury, health ? Mathf.Lerp(health.Strain,health.WoundSeverity,.31f) : 0, Time.deltaTime * 3);
        strain = injury * (1 - weight) * (1 - Mathf.Clamp01(reaction));
        float effort = motionTime * 7.1f + side;
        pant = .5f + .5f * Mathf.Sin(effort + .42f * Mathf.Sin(.56f * effort));
        if (walk > .995f || weight > .995f) clock = 0;
        else if (!Attacking && reaction == 0) clock += Time.deltaTime * (1 - walk);
        float t = clock % 14f;
        float look = Beat(t, 1.14f, 1.45f, 2.35f, 2.78f);
        float peek = Beat(t, 2.46f, 2.88f, 4.09f, 4.86f);
        float lean = Beat(t, 2.7f, 3.5f, 4.14f, 5.08f);
        float duck = Beat(t, 5.48f, 5.78f, 6.04f, 6.61f);
        float watch = Beat(t, 5.61f, 5.96f, 7.95f, 8.53f);
        float signal = Beat(t, 6.16f, 6.72f, 7.79f, 8.42f) * (1-injury);
        float back = Beat(t, 9.24f, 9.76f, 10.85f, 11.42f);
        float turn = Beat(t, 9.42f, 10.1f, 10.9f, 11.76f);
        float coil = Beat(t, 11.49f, 12.02f, 12.69f, 13.81f);
        float breath = Mathf.Sin(clock * 3.18f) * (1 - .8f * watch);
        float sway = Mathf.Sin(clock * 1.63f);
        float focus = side * (look - peek + watch - back);
        float twist = side * (9 * look - 20 * lean + 14 * watch - 39 * turn);

        bones[0].localPosition = hips + height * new Vector3(
            .012f * sway + side * (.023f * watch - .034f * lean),
            -.028f + .006f * breath - .063f * duck - .072f * coil + .019f * turn,
            -.018f - .038f * duck - .031f * coil + .019f * lean);
        bones[0].localRotation = Quaternion.Euler(3, twist * .23f, -2 * sway);
        bones[1].localRotation = Quaternion.Euler(6 + 11 * coil + 7 * lean, twist * .32f, -3 * focus);
        bones[2].localRotation = Quaternion.Euler(5 - 3 * breath + 12 * duck + 8 * lean - 9 * turn,
            twist * .45f, 4 * side * lean + 2 * sway);
        bones[3].localRotation = Quaternion.Euler(-17 + 2 * breath - 13 * lean - 13 * coil + 13 * duck
            + 8 * turn + 9 * Beat(t, 3.44f, 3.7f, 3.84f, 4.21f),
            side * (41 * look - 31 * peek + 29 * watch - 58 * back) + 4 * sway,
            side * (-13 * look + 16 * peek + 9 * watch - 10 * back));

        if (walk > 0) MoveTorso();
        float injurySide=health && health.Wear ? Mathf.Sign(health.Wear.Side) : side;
        float limp = strain * walk * Mathf.Max(0, injurySide * load);
        float fold = strain * (.73f + .27f * pant) + .45f * limp;
        bones[0].localPosition += height * new Vector3(.024f*injurySide*strain, -.043f*fold, -.014f*strain);
        bones[1].localRotation *= Quaternion.Euler(11*fold, 0, -injurySide*9*fold);
        bones[2].localRotation *= Quaternion.Euler(9*fold, 5*side*strain, -side*5*limp);
        bones[3].localRotation *= Quaternion.Euler(-10*fold, -5*side*strain, 6*side*strain);
        AnimateFace(t, breath, lean, duck, watch, coil);
        if (Attacking) AttackTorso();
        if (reaction > 0) ReactTorso();
        if (Attacking || reaction > 0 || strain > 0) LimitLegReach();
        crouch=Mathf.MoveTowards(crouch,underCover ? 1 : 0,Time.deltaTime*(underCover ? 5.8f : 3.4f));
        if (crouch>0)
        {
            float bend=Mathf.SmoothStep(0,1,crouch);
            var root=bones[0].localPosition;
            root.y=Mathf.Lerp(root.y,Mathf.Min(root.y,hips.y-height*.13f),bend);
            root.z-=height*.045f*bend;
            bones[0].localPosition=root;
            bones[1].localRotation*=Quaternion.Euler(18*bend,0,0);
            bones[2].localRotation*=Quaternion.Euler(9*bend,0,0);
            bones[3].localRotation*=Quaternion.Euler(-19*bend,0,0);
        }
        TrackFace();

        for (int i = 0; i < 2; i++)
        {
            int s = i * 2 - 1;
            float flick = Beat(t, .77f, .91f, 1.08f, 1.42f) + Beat(t, 5.34f, 5.5f, 5.68f, 6.2f)
                + Beat(t, 8.95f, 9.09f, 9.27f, 9.61f);
            bones[20 + i].localRotation = Quaternion.Euler(0, s * (24 * coil - 16 * watch),
                s * (3 * breath + 16 * watch - 19 * duck - 16 * coil + 11 * s * focus
                + (s == side ? 31 : 14) * flick * (1-strain) - strain*(s==side ? 34 : 19)));

            int a = 4 + i * 5;
            float raise = s == -side ? signal : 0;
            float drift = Mathf.Sin(clock * 2.2f + s);
            bones[a].localRotation = Quaternion.Euler(0, -s * (8 + 9 * coil), s * (3 * breath + 9 * raise));
            bones[a+1].localRotation = Quaternion.Euler(-18 * (1 - raise), s * (9 - 45 * raise),
                s * (-67 + 4 * drift + 42 * raise + 13 * duck + 12 * coil));
            // Orient the forearms in chest space so shoulder motion cannot flip the wrists.
            bones[a+2].rotation = bones[2].rotation
                * Quaternion.AngleAxis(-13 + 6 * s + 4 * drift - 74 * raise - 5 * watch + 12 * coil + 6 * duck, Vector3.right)
                * Quaternion.AngleAxis(-s * (95 + 4 * lean - 22 * raise - 8 * coil), Vector3.up)
                // The authored thumbs both point along +Z. Roll before mirroring the heading.
                * Quaternion.AngleAxis(-52 + 47 * raise, Vector3.right);
            bones[a+3].localRotation = Quaternion.Euler(0, -s * (7 + 7 * raise), s * (-14 + 26 * raise + 4 * drift));
            bones[a+4].localRotation = Quaternion.Euler(0, 0, s * (-32 + 34 * raise - 7 * breath + 12 * coil));
            if (walk > 0) SwingArm(a, s);
            if (Attacking) AttackArm(a, s);
            if (reaction > 0) ReactArm(a, s);
            PlantLeg(14 + i * 3, s, transform.TransformPoint(Ankle(i)));
            bones[16 + i * 3].rotation = Quaternion.Slerp(transform.rotation, feet[i].rotation,
                Mathf.Min(1, walk * 3)) * Quaternion.Euler(feet[i].pitch + weight * ToePitch(i), 0, 0);
            // The knee cap follows the bisector, preserving volume on deep flexion.
            bones[26+i].rotation = Quaternion.Slerp(bones[14+i*3].rotation, bones[15+i*3].rotation, .5f);
        }
        AnimateTail(look - peek - back, watch, duck, coil);
        if(bones.Length>=62)
        {
            SampleHem(pike && Attacking && CurrentAttack==Attack.Rake ? weight : 0);
            if(pike)ScoutThrust();
            else {ScoutFingers(-1,0);ScoutFingers(1,0);}
        }
        else if(pike)SpearGrip();
        if (Attacking) TraceClaw();
        CheckContact();
    }

    [Tooltip("Optional world target for the eyes. Leave empty for lookout glances.")]
    public Transform gazeTarget;

    float gazeBlend;
    Vector2 gazeAngles;

    // Aim from the neck pivot so the eyes moving with the head don't feed
    // back into the next pose. Keep the roll authored for each attack.
    void TrackFace()
    {
        Transform head = bones[3];
        float dt = Time.deltaTime;
        if (gazeTarget)
        {
            Vector3 local = transform.InverseTransformDirection(gazeTarget.position - head.position);
            float yaw = Mathf.Atan2(local.x, Mathf.Max(.05f, local.z)) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            var desired = new Vector2(Mathf.Clamp(yaw, -55, 55), Mathf.Clamp(pitch + 4, -22, 57));
            gazeAngles = Vector2.Lerp(gazeAngles, desired, 1 - Mathf.Exp(-17 * dt));
        }
        gazeBlend = Mathf.MoveTowards(gazeBlend, gazeTarget ? 1 : 0, dt * (gazeTarget ? 5 : 3));
        if (gazeBlend <= 0) return;

        Vector3 aim = transform.rotation * Quaternion.Euler(-gazeAngles.y, gazeAngles.x, 0) * Vector3.forward;
        Quaternion aligned = Quaternion.FromToRotation(head.forward, aim) * head.rotation;
        float blend = Mathf.SmoothStep(0, 1, gazeBlend) * (1 - reaction) * .96f;
        head.rotation = Quaternion.Slerp(head.rotation, aligned, blend);
        if (!gazeTarget) return;
        for (int i = 24; i <= 25; i++)
        {
            Transform eye = bones[i];
            Vector3 local = head.InverseTransformDirection(gazeTarget.position - eye.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(.001f, local.z)) * Mathf.Rad2Deg, -22, 22);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -13, 13);
            eye.localRotation = Quaternion.RotateTowards(eye.localRotation, Quaternion.Euler(pitch, yaw, 0), 290 * dt);
        }
    }

    void AnimateFace(float t, float breath, float lean, float duck, float watch, float coil)
    {
        // Short glances precede the larger head turns, then recenter.
        float scan = Beat(t, .83f, .98f, 1.21f, 1.63f)
                   - Beat(t, 2.16f, 2.32f, 2.58f, 3.04f)
                   + Beat(t, 5.27f, 5.43f, 5.73f, 6.19f)
                   - Beat(t, 8.93f, 9.1f, 9.5f, 10.12f)
                   + Beat(t, 10.64f, 10.82f, 11.17f, 11.72f);
        float down = Beat(t, 3.27f, 3.44f, 3.72f, 4.15f);
        float blink = Beat(t, .38f, .46f, .51f, .66f)
                    + Beat(t, 4.64f, 4.72f, 4.78f, 4.94f)
                    + Beat(t, 8.26f, 8.34f, 8.38f, 8.52f)
                    + Beat(t, 13.32f, 13.42f, 13.48f, 13.66f);
        float movingBlink = Beat(motionTime % 3.19f, 2.39f, 2.46f, 2.50f, 2.63f);
        blink = Mathf.Lerp(blink, movingBlink, walk);
        for (int i = 24; !gazeTarget && i <= 25; i++)
        {
            Transform eye = bones[i];
            float yaw = side * (22 * scan - 10 * down + 6 * watch);
            float pitch = 12 * down - 8 * duck - 5 * coil;
            yaw = Mathf.Lerp(yaw, turn * 17 + (6 + 6 * search) * Mathf.Sin(motionTime * 2.65f + .6f), walk);
            pitch = Mathf.Lerp(pitch, 5 * search - 4 * run, walk);
            eye.localRotation = Quaternion.RotateTowards(eye.localRotation, Quaternion.Euler(pitch, yaw, 0), 290 * Time.deltaTime);
        }

        float hiss = Beat(t, 11.62f, 12.19f, 12.51f, 13.34f);
        float gasp = Beat(t, 5.46f, 5.73f, 5.9f, 6.48f);
        float inhale = Beat(t, 2.87f, 3.35f, 3.66f, 4.48f);
        float opening = (1.6f + 1.4f * breath) * (1 - watch) + 8 * inhale + 13 * gasp + 21 * hiss;
        opening = Mathf.Lerp(opening, 2 + 9 * run + 5 * reverse + (1 + 3 * run) * Mathf.Sin(7 * motionTime), walk);
        hiss *= 1 - walk;
        gasp *= 1 - walk;
        inhale *= 1 - walk;
        lean = Mathf.Lerp(lean, search + .5f * run, walk);
        bones[22].localRotation = Quaternion.Euler(opening, 0, 0);
        bones[23].localRotation = Quaternion.Euler(-hiss * (5 + 2 * Mathf.Sin(clock * 12)) - 3 * gasp, 0, 0);
        skin.SetBlendShapeWeight(0, 100 * Mathf.Max(blink, .32f * lean + .23f * coil + strain*.27f));
        skin.SetBlendShapeWeight(1, 100 * (.35f + .52f * Mathf.Abs(scan) + .62f * duck - .33f * coil));
        skin.SetBlendShapeWeight(2, 100 * Mathf.Max(hiss + .29f * inhale + .4f * gasp, strain*(.19f+.31f*pant)));
    }

    void PlantLeg(int index, int sign, Vector3 target, Vector3? pole = null)
    {
        var thigh = bones[index];
        var shin = bones[index + 1];
        var foot = bones[index + 2];
        Vector3 axis = target - thigh.position;
        float distance = axis.magnitude;
        axis.Normalize();
        float upper = Vector3.Distance(thigh.position, shin.position);
        float lower = Vector3.Distance(shin.position, foot.position);
        float along = (upper * upper - lower * lower + distance * distance) / (2 * distance);
        Vector3 bend = Vector3.ProjectOnPlane(pole.HasValue ? transform.TransformDirection(pole.Value) : transform.forward + sign * .28f * transform.right, axis).normalized;
        Vector3 knee = axis * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        thigh.rotation = transform.rotation;
        thigh.rotation = Quaternion.FromToRotation(shin.position - thigh.position, knee) * thigh.rotation;
        shin.rotation = transform.rotation;
        shin.rotation = Quaternion.FromToRotation(foot.position - shin.position, target - shin.position) * shin.rotation;
        foot.rotation = transform.rotation;
    }
}
