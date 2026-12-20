using UnityEngine;

public sealed partial class KoboldBodyLanguage
{
    public enum Attack { None, Rake, Feint, Snap }
    public Attack CurrentAttack { get; private set; }
    public bool Attacking => CurrentAttack != Attack.None;
    public event System.Action<Attack> Contact;
    public float ContactTime => CurrentAttack switch
    {
        Attack.Rake => .56f, Attack.Feint => .81f, Attack.Snap => .70f, _ => 0
    };
    public float AttackDuration => CurrentAttack switch
    {
        Attack.Rake => 1.29f, Attack.Feint => 1.68f, Attack.Snap => 1.88f, _ => 0
    };

    // World-space samples are taken after both arms have finished posing.
    internal static event System.Action<Vector3, Vector3, Vector3, Vector3, float> ClawSweep;
    internal static event System.Action<Vector3, Vector3> JawSnap;
    Vector3 lastClaw, priorClaw;
    bool trackingClaw;

    void TraceClaw()
    {
        if (Bite || cancelling || ClawSweep == null) return;
        float t = age - ContactTime;
        if (t < -.21f || t > .23f) return;
        Transform fingers = bones[Low ? 8 : 13];
        float scale = height * transform.lossyScale.y;
        Vector3 tip = fingers.position + fingers.right * ((Low ? -.065f : .065f) * scale);
        if (trackingClaw && Time.deltaTime > 0)
        {
            float intensity = Beat(t, -.21f, -.08f, .06f, .23f);
            Vector3 spread = (transform.up + transform.right * (Low ? .78f : -.78f)) * (.030f * scale);
            ClawSweep(priorClaw, lastClaw, tip, spread, intensity);
        }
        priorClaw = trackingClaw ? lastClaw : tip;
        lastClaw = tip;
        trackingClaw = true;
    }

    double attackStart;
    bool contacted, cancelling;
    float cancelAge, age, weight, gather, thrust, follow, feint, recoil, strideOut;
    bool Bite => CurrentAttack == Attack.Snap;
    bool Low => CurrentAttack == Attack.Feint;

    public bool TryAttack(Attack move)
    {
        if (!isActiveAndEnabled || Locked || Attacking || (int)move < 1 || (int)move > (int)Attack.Snap)
            return false;
        trackingClaw = false;
        age = 0;
        attackStart = Time.timeAsDouble;
        CurrentAttack = move;
        contacted = cancelling = false;
        if (motor && motor.isActiveAndEnabled) motor.BrakeForAttack();
        return true;
    }

    public void CancelAttack()
    {
        if (!Attacking || cancelling) return;
        cancelling = true;
        // Suppress contact immediately, but let an airborne bite reach the ground.
        cancelAge = Bite && age >= ContactTime + Takeoff && age < ContactTime + Landing
            ? ContactTime + Landing : age;
    }

    void OnDisable()
    {
        UnbindReactions();
    }

    void AdvanceAttack()
    {
        if (!Attacking) return;
        float elapsed = (float)(Time.timeAsDouble - attackStart);
        float fade = cancelling ? 1 - Ease(0, .23f, elapsed - cancelAge) : 1;
        float previousAge = age;
        age = cancelling ? Mathf.Min(cancelAge, elapsed) : elapsed;
        if (fade <= 0 || (contacted && age >= AttackDuration))
        {
            CurrentAttack = Attack.None;
            weight = 0;
            return;
        }
        // Follow the pose clock even when a cancelled leap still has to land.
        float t = age - ContactTime;
        float prior = previousAge - ContactTime;
        if (!cancelling && prior < -.31f && t >= -.31f) SoundCue?.Invoke(Sound.Exertion);
        if (!cancelling && !Bite && prior < -.105f && t >= -.105f) SoundCue?.Invoke(Sound.Swipe);
        if (Bite && prior < Landing && t >= Landing) SoundCue?.Invoke(Sound.Land);
        weight = Beat(age, 0, .20f, AttackDuration - .39f, AttackDuration) * fade;
        feint = Low ? Beat(age, .06f, .24f, .28f, .53f) : 0;
        gather = Beat(t, Low ? -.51f : -.49f, -.23f, -.18f, .01f);
        thrust = Beat(t, Bite ? -.265f : -.18f, .012f, .074f, .49f);
        follow = Beat(t, -.025f, .148f, .208f, .51f);
        if (Bite) gather = Beat(t, -.55f, -.34f, -.32f, Takeoff);
        recoil = Beat(t, .08f, .215f, .24f, .57f);
        strideOut = Beat(t, -.25f, 0, .31f, .65f);
    }

    void CheckContact()
    {
        if (!Attacking || contacted || cancelling || age + .00001f < ContactTime) return;
        contacted = true;
        if (Bite)
        {
            SoundCue?.Invoke(Sound.Bite);
            JawSnap?.Invoke(bones[22].position + transform.forward * (.106f * height * transform.lossyScale.y),
                transform.forward);
        }
        Contact?.Invoke(CurrentAttack);
    }

    void Pose(int bone, float x, float y, float z)
    {
        var joint = bones[bone];
        joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(x,y,z), weight);
    }

    void AttackTorso()
    {
        float s = Low ? -1 : 1;
        float twist = Bite ? 7 * gather - 6 * thrust :
            s * (34 * gather - 28 * thrust - 19 * follow) - 18 * feint;
        float tilt = 23 + 8 * gather + 8 * feint + (Bite ? 32 : Low ? 15 : 9) * thrust
            + 12 * recoil - (Low ? 23 * follow : 0);
        float dip = .056f + .006f * Mathf.Sin(age * 12) + (Low ? .09f : .036f) * gather
            + .054f * recoil + (Low ? .04f * thrust - .062f * follow : 0);
        float forward = -.028f - .065f * gather + .048f * feint
            + .142f * thrust + .061f * strideOut - .035f * recoil;
        if (Bite)
        {
            float t = age - ContactTime;
            dip = .439f - LeapHeight(t);
            forward = -.028f - .055f * gather + .076f * Ease(-.33f, -.095f, t)
                + .178f * Ease(-.18f, .20f, t) - .254f * Ease(.20f, .81f, t);
        }
        var offset = new Vector3(s * (.048f * gather - .038f * follow) + .04f * feint, -dip, forward);
        bones[0].localPosition = Vector3.Lerp(bones[0].localPosition, hips + height * offset, weight);
        Pose(0, 4, twist * .24f, -4 * s * gather);
        Pose(1, tilt * .46f, twist * .34f, s * (9 * gather - 8 * follow));
        Pose(2, tilt * .54f - 4, twist * .42f, s * (6 * gather - 7 * thrust));
        Pose(3, -tilt + (Bite ? 15 * thrust - 13 * gather : 4 * recoil),
            -.82f * twist + 13 * feint, s * (-9 * gather + 11 * follow));
        float gape = Bite ? Beat(age, .21f, .53f, .605f, .705f) : .55f * thrust;
        Pose(22, 3 + 25 * gape + 6 * recoil, 0, 0);
        Pose(23, -5 * gape, 0, 0);
        for (int i = 0; i < 2; i++)
        {
            skin.SetBlendShapeWeight(i, Mathf.Lerp(skin.GetBlendShapeWeight(i),
                i == 0 ? 25 * gather + 19 * recoil : 15 + 68 * feint, weight));
            if (!gazeTarget) Pose(24+i, 0, -.16f * twist, 0);
        }
        skin.SetBlendShapeWeight(2, Mathf.Lerp(skin.GetBlendShapeWeight(2), 32 + 65 * gape, weight));
    }

    // Headings are measured from the outstretched bind arm toward the front.
    void Aim(int index, int sideSign, float heading, float elevation, float roll)
    {
        Quaternion target = transform.rotation * Quaternion.AngleAxis(-sideSign * heading, Vector3.up)
            * Quaternion.AngleAxis(sideSign * elevation, Vector3.forward)
            * Quaternion.AngleAxis(-roll, Vector3.right);
        bones[index].rotation = Quaternion.Slerp(bones[index].rotation, target, weight);
    }

    void AttackArm(int a, int s)
    {
        bool lead = !Bite && (Low ? s < 0 : s > 0);
        float reach = lead ? thrust : 0;
        Pose(s < 0 ? 20 : 21, 0, s * (22 + 24 * thrust), s * (15 * feint - 20 * gather - 14 * thrust + 14 * recoil));
        Pose(a, 0, -s * (7 + 18 * reach), s * (8 * gather - 5 * follow));
        if (lead)
        {
            float sweep = Beat(age - ContactTime, -.17f, .025f, .16f, .505f);
            float high = Low ? -24 * gather - 31 * thrust + 12 * follow : 63 * gather + 35 * thrust - 9 * follow;
            Aim(a+1, s, 28 - 44 * gather + 55 * sweep + (Low ? -12 : 24) * follow,
                -55 + high + 38 * sweep, 22);
            Aim(a+2, s, 92 - 55 * gather + 12 * sweep + (Low ? 7 : 23) * follow,
                -3 + (Low ? -39 * gather - 12 * thrust + 16 * follow : 34 * gather - 5 * thrust - 33 * follow), 50 + 24 * reach);
        }
        else
        {
            float back = thrust + .35f * follow;
            Aim(a+1, s, 27 - 62 * back + 38 * feint, -60 + 26 * back + 53 * feint, 15);
            Aim(a+2, s, 95 - (Bite ? 118 : 64) * back - 17 * feint, -22 - 14 * back + 46 * feint, 48);
        }
        Pose(a+3, 0, -s * (4 + 11 * follow), s * (-10 + 19 * gather));
        Pose(a+4, 0, 0, s * (-32 + 21 * reach - 19 * follow + 10 * feint));
    }

    // Times relative to the bite. Heights and distances are fractions of bind height.
    const float Takeoff = -.15f;
    const float Landing = .15f;

    static float LeapHeight(float t)
    {
        if (t < -.33f) return .383f - .105f * Ease(-.58f, -.33f, t);
        if (t < Takeoff)
        {
            float u = Mathf.InverseLerp(-.33f, Takeoff, t);
            // Match the launch velocity while the hips rise over the planted toes.
            return .278f + u * u * (.678f - .411f * u);
        }
        if (t < Landing)
        {
            float u = Mathf.InverseLerp(Takeoff, Landing, t);
            return .545f - .067f * u + .27f * u * (1 - u);
        }
        float settle = Mathf.InverseLerp(Landing, .31f, t);
        return .478f - .184f * settle * (1 + settle - settle * settle)
            + .089f * Ease(.31f, .72f, t);
    }

    float ToePitch(int i)
    {
        if (!Bite) return 0;
        float t = age - ContactTime;
        float roll = 18 * Ease(-.235f, -.13f, t);
        float extension = (i == 1 ? 9 : 22) * Ease(Takeoff, -.042f, t);
        return (roll + extension) * (1 - Ease(i == 1 ? -.06f : .012f, .215f, t));
    }

    Vector3 AttackStep(int i)
    {
        if (!Attacking) return Vector3.zero;
        bool lead = Low ? i == 0 : i == 1;
        if (!lead && !Bite) return Vector3.zero;
        float t = age - ContactTime;
        float start = Bite ? lead ? .52f : .29f : .31f;
        float end = Bite ? start + (lead ? .29f : .23f) : .65f;
        float reset = Beat(t, start, Mathf.Lerp(start, end, .46f), Mathf.Lerp(start, end, .54f), end);
        if (!Bite)
        {
            float step = Beat(t, -.25f, 0, start, end);
            float lift = Beat(t, -.25f, -.13f, -.105f, 0) + reset;
            return height * weight * new Vector3((i == 0 ? -1 : 1) * .025f * step, .072f * lift, .197f * step);
        }

        // Roll the heel up around the claw tips before releasing the foot.
        float pitch = ToePitch(i) * Mathf.Deg2Rad;
        // Use the sole and claw contact points from the bind mesh.
        float sin = Mathf.Sin(pitch), cos = Mathf.Cos(pitch);
        float pivot = .227f * (1 - cos) + .096f * sin;
        float heel = Mathf.Max(.1611f * sin + .1f * cos, .2271f * sin + .0959f * cos) - .1f;
        float flight = Mathf.InverseLerp(Takeoff, Landing, t);
        float advance = Beat(t, lead ? Takeoff : -.045f, Landing, start, end);
        float liftOff = flight * (1 - flight) * (lead ? .40f : .17f);
        return height * weight * new Vector3((lead ? .025f : -.025f) * advance,
            heel + liftOff + .065f * reset, pivot + (lead ? .274f : .118f) * advance);
    }
}
