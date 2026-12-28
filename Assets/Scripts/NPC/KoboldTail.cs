using UnityEngine;

public sealed partial class KoboldBodyLanguage
{
    [SerializeField] Transform[] tail;
    bool tailReady;
    float tailSweep, tailLift, tailBend;

    void AnimateTail(float attention, float alert, float duck, float coil)
    {
        if (tail == null || tail.Length == 0) return;
        float dt = Time.deltaTime;
        float idle = (1 - walk) * (1 - weight);
        float counter = weight * (Low ? -1 : 1) * (26 * gather - 38 * thrust - 12 * follow);
        float balance = weight * (17 * gather + 23 * thrust + 6 * recoil);
        float caution = idle * alert + search;
        float flick = idle * (Beat(clock % 14, .86f, 1.14f, 1.23f, 1.81f)
                             - Beat(clock % 14, 5.35f, 5.6f, 5.68f, 6.29f));
        // Counterbalance turns and let the tip follow a few frames later.
        tailSweep = Mathf.Lerp(tailSweep, .9f * twistHit + counter - 22 * side * attention * idle - 37 * turn
            - 15 * drag + 12 * side * flick, 1 - Mathf.Exp(-11 * dt));
        tailLift = Mathf.Lerp(tailLift, 18 * snap + 15 * tuck + balance + 19 * run + 11 * caution + 21 * idle * coil
            + 7 * reverse - 5 * idle * duck + 8 * stopping, 1 - Mathf.Exp(-10 * dt));
        tailBend = Mathf.Lerp(tailBend, 5 * compression + 7 * idle * duck - 4 * run,
            1 - Mathf.Exp(-13 * dt));
        for (int i = 0; i < tail.Length; ++i)
        {
            float u = (float)i / (tail.Length - 1);
            float wave = Mathf.Sin(motionTime * 1.94f - u * 3.6f);
            float yaw = (.6f + u) * (wave * (4.9f - 2.6f * run) + 5 * flick) * (1-.75f*strain)
                + (i == 0 ? .46f : .14f) * tailSweep;
            float pitch = i == 0 ? -23 + tailLift : i == 1 ? -14 + .36f * tailLift :
                3 + 8 * u - .17f * tailLift + tailBend * .5f + 2 * Mathf.Sin(motionTime * 2.6f - u * 4);
            float drag=strain*(health && health.Injured(DungeonGen.CreatureWear.Zone.Tail)?1.28f:1);
            pitch+=drag*(i==0?12:i==1?4:-2);
            Quaternion desired = Quaternion.Euler(pitch, yaw*(1-.32f*drag), 0);
            tail[i].localRotation = !tailReady ? desired : Quaternion.Slerp(tail[i].localRotation, desired,
                1 - Mathf.Exp(-dt * Mathf.Lerp(26, 10, u)));
        }
        tailReady = true;
    }
}


