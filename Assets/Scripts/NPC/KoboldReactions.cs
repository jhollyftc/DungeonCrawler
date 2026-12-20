using DungeonGen;
using UnityEngine;

public sealed partial class KoboldBodyLanguage
{
    struct HitPose
    {
        public double time;
        public Vector3 push;
        public float high, strength, twist, compression;
    }

    readonly HitPose[] hits = new HitPose[3];
    int nextHit;
    Health health;
    Poise poise;
    HitPose stagger;
    double evadeStart;
    float evadeSide, reaction, snap, tuck, cover, wince, pitchBack, twistHit, tiltHit;
    Vector3 displacement, brace;
    int braceLeg;
    bool canStep;
    public bool Staggered { get; private set; }
    public bool Evading { get; private set; }
    internal bool Slipping => Evading && Time.timeAsDouble-evadeStart >= .065 && Time.timeAsDouble-evadeStart < .34;
    public bool Locked => Staggered || Evading || (health && health.IsDead);

    void BindReactions()
    {
        health = GetComponent<Health>();
        poise = GetComponent<Poise>();
        if (health)
        {
            health.OnDamaged += OnHit;
            health.OnDied += BeginFall;
            if (health.IsDead) BeginFall(default);
        }
        if (poise) poise.OnPoiseBreak += LoseBalance;
    }

    void UnbindReactions()
    {
        if (health)
        {
            health.OnDamaged -= OnHit;
            health.OnDied -= BeginFall;
        }
        if (poise) poise.OnPoiseBreak -= LoseBalance;
        ClearReactions(default);
    }

    void ClearReactions(DamageInfo hit)
    {
        System.Array.Clear(hits, 0, hits.Length);
        Staggered = Evading = false;
        CurrentAttack = Attack.None;
        weight = reaction = 0;
        brace = Vector3.zero;
    }

    HitPose ReadImpact(DamageInfo hit)
    {
        Vector3 push = transform.InverseTransformDirection(hit.direction);
        push.y = 0;
        push = push.sqrMagnitude < .001f ? Vector3.back : push.normalized;
        Vector3 point = hit.point == Vector3.zero ? Vector3.up * .64f :
            transform.InverseTransformPoint(hit.point) / height;
        return new HitPose
        {
            time = Time.timeAsDouble, push = push, compression = hit.DownwardStrike,
            high = Ease(.50f, .81f, point.y),
            strength = Mathf.Clamp(.48f + hit.impulse * .085f + hit.poiseDamage * .009f, .48f, 1),
            twist = Mathf.Clamp(point.x * 6 - push.x * .48f, -1, 1)
        };
    }

    void OnHit(DamageInfo hit)
    {
        if (hit.amount <= 0 || health.Current <= 0 || (Staggered && stagger.time == Time.timeAsDouble)) return;
        hits[nextHit] = ReadImpact(hit);
        nextHit = (nextHit + 1) % hits.Length;
    }

    void LoseBalance(DamageInfo hit)
    {
        if (Staggered || (health && health.Current <= 0)) return;
        stagger = ReadImpact(hit);
        // A breaking hit can arrive on either side of Health.OnDamaged.
        for (int i = 0; i < hits.Length; i++)
            if (hits[i].time == stagger.time) hits[i] = default;
        canStep = walk < .05f && swing < 0 && !Evading && (!Attacking || strideOut < .01f);
        if (!Evading) braceLeg = stagger.push.x > 0 ? 1 : 0;
        Staggered = true;
        CancelAttack();
    }

    // Visual sidestep only. Damage still goes through Health during this move.
    public bool TryEvade(float localSide)
    {
        if (!isActiveAndEnabled || Locked || Attacking || walk > .05f || swing >= 0) return false;
        evadeSide = localSide < 0 ? -1 : 1;
        evadeStart = Time.timeAsDouble;
        braceLeg = evadeSide < 0 ? 0 : 1;
        Evading = true;
        SoundCue?.Invoke(Sound.Evade);
        return true;
    }

    void AdvanceReactions()
    {
        reaction = snap = tuck = cover = wince = pitchBack = twistHit = tiltHit = 0;
        displacement = brace = Vector3.zero;
        double now = Time.timeAsDouble;
        foreach (var hit in hits)
        {
            float t = (float)(now - hit.time);
            if (hit.strength == 0 || t > .58f) continue;
            float kick = hit.strength * Beat(t, 0, .088f, .105f, .39f);
            float curl = hit.strength * Beat(t, .075f, .18f, .235f, .58f);
            snap += kick;
            tuck += curl * (1 - .67f * hit.high) + .54f * hit.compression * kick;
            cover += .65f * curl;
            wince += Beat(t, 0, .055f, .115f, .25f);
            pitchBack += (hit.high * 27 - 9 - 14 * hit.compression) * kick;
            twistHit += hit.twist * (32 * kick - 9 * curl);
            tiltHit -= hit.push.x * 19 * kick;
            displacement += hit.push * (.057f * kick);
        }

        if (Evading)
        {
            float t = (float)(now - evadeStart);
            float slip = Beat(t, 0, .225f, .31f, .68f);
            float step = Beat(t, 0, .19f, .39f, .73f);
            float lift = Beat(t, 0, .09f, .105f, .19f) + Beat(t, .39f, .54f, .56f, .73f);
            brace = new Vector3(evadeSide * .132f * step, .062f * lift, -.071f * step);
            displacement += new Vector3(evadeSide * .122f, 0, -.066f) * slip;
            cover += Beat(t, 0, .14f, .4f, .78f);
            tuck += .87f * slip;
            tiltHit -= evadeSide * 22 * slip;
            twistHit += evadeSide * 30 * slip;
            Evading = t < .78f;
        }

        if (Staggered)
        {
            float t = (float)(now - stagger.time);
            float impact = Beat(t, 0, .13f, .17f, .425f);
            float buckle = Beat(t, .11f, .39f, .54f, 1.06f);
            snap += impact;
            tuck += buckle;
            wince += Beat(t, 0, .05f, .18f, .29f) + .48f * buckle;
            cover += Beat(t, .24f, .53f, .86f, 1.24f);
            pitchBack += (19 + 16 * stagger.high) * impact;
            twistHit += stagger.twist * (39 * impact - 19 * buckle);
            tiltHit -= stagger.push.x * (22 * impact + 9 * buckle);
            displacement += stagger.push * ((canStep ? .13f : .068f) * impact + .048f * buckle);
            if (canStep)
            {
                float step = Beat(t, .02f, .245f, .67f, 1.04f);
                float lift = Beat(t, .02f, .125f, .14f, .245f) + Beat(t, .67f, .84f, .87f, 1.04f);
                brace = .17f * step * stagger.push + Vector3.up * (.077f * lift);
            }
            Staggered = t < 1.24f;
        }
        snap = Mathf.Clamp01(snap);
        tuck = Mathf.Clamp01(tuck);
        cover = Mathf.Clamp01(cover);
        reaction = Mathf.Max(snap, Mathf.Max(tuck, cover));
        displacement = Vector3.ClampMagnitude(displacement, .14f);
        if (reaction > 0 && (Staggered || Evading)) reaction = Ease(0, .8f, reaction);
    }

    void ReactTorso()
    {
        float bend = Mathf.Clamp(32 * tuck - pitchBack, -36, 40);
        float twist = Mathf.Clamp(twistHit, -43, 43);
        float tilt = Mathf.Clamp(tiltHit, -26, 26);
        bones[0].localPosition += height * (displacement - Vector3.up * (.105f * tuck + .017f * cover));
        bones[0].localRotation *= Quaternion.Euler(0, twist * .18f, tilt * .22f);
        bones[1].localRotation *= Quaternion.Euler(.52f * bend, .34f * twist, .39f * tilt);
        bones[2].localRotation *= Quaternion.Euler(.48f * bend, .48f * twist, .39f * tilt);
        bones[3].localRotation *= Quaternion.Euler(-12 * snap + 10 * tuck - 14 * cover,
            .45f * twist * snap - .72f * twist * cover, tilt * (.5f * snap - .68f * cover));
        bones[22].localRotation = Quaternion.Slerp(bones[22].localRotation,
            Quaternion.Euler(5 + 21 * snap + 6 * tuck, 0, 0), reaction);
        skin.SetBlendShapeWeight(0, Mathf.Max(skin.GetBlendShapeWeight(0), 100 * Mathf.Clamp01(wince)));
        skin.SetBlendShapeWeight(1, Mathf.Lerp(skin.GetBlendShapeWeight(1), 85 * snap, reaction));
        skin.SetBlendShapeWeight(2, Mathf.Lerp(skin.GetBlendShapeWeight(2), 72 * snap + 21 * tuck, reaction));
    }

    void ReactArm(int a, int s)
    {
        float shield = cover * (s == braceLeg * 2 - 1 ? .68f : 1);
        float spread = snap * (1 - .52f * tuck);
        bones[s < 0 ? 20 : 21].localRotation *= Quaternion.Euler(0, s * 38 * reaction, -s * 28 * (snap + tuck));
        float armWeight = reaction * (Attacking && !cancelling ? 1 - weight : 1);
        Quaternion upper = Quaternion.Euler(-18 + 38 * spread - 31 * shield, s * 7,
            s * (-68 + 39 * spread + 20 * shield));
        bones[a+1].localRotation = Quaternion.Slerp(bones[a+1].localRotation, upper, armWeight);
        Quaternion fore = Quaternion.AngleAxis(-15 - 35 * shield + 28 * spread + 20 * tuck, Vector3.right)
            * Quaternion.AngleAxis(-s * (94 - 42 * spread - 36 * shield - 9 * cover * tuck), Vector3.up)
            * Quaternion.AngleAxis(-46 + 21 * shield, Vector3.right);
        bones[a+2].rotation = Quaternion.Slerp(bones[a+2].rotation, Quaternion.Slerp(bones[2].rotation, transform.rotation, cover) * fore, armWeight);
        bones[a+3].localRotation = Quaternion.Slerp(bones[a+3].localRotation,
            Quaternion.Euler(0, -s * 7, s * (-12 + 22 * spread)), armWeight);
        bones[a+4].localRotation = Quaternion.Slerp(bones[a+4].localRotation,
            Quaternion.Euler(0, 0, s * (-27 + 26 * spread - 13 * tuck)), armWeight);
    }
}
