using UnityEngine;

namespace DungeonGen
{
    // Only selected sacs allocate a deformable mesh. Both egg FBXs
    // stand on local Z, with the sac in submesh zero and optional web in one.
    public sealed class SpiderEggMotion : MonoBehaviour
    {
        PlayerRoomTracker tracker;
        AmbientDirector ambience;
        AudioClip stir;
        MeshFilter filter;
        Mesh shell;
        Vector3[] rest, displaced, swell, kick, lean;
        float started, readyAt;
        bool playing, latched;
        int visit;
        const float Duration = 1.34f;

        internal static void Attach(GameObject egg)
        {
            var f = egg.GetComponent<MeshFilter>();
            if (!f || !f.sharedMesh || !f.sharedMesh.isReadable) return;
            var motion = egg.AddComponent<SpiderEggMotion>();
            motion.tracker = egg.GetComponentInParent<PlayerRoomTracker>();
            motion.filter = f;
            motion.stir = Resources.Load<AudioClip>("Burrow/EggStir");
            motion.ambience = egg.GetComponentInParent<AmbientDirector>();
            if (!motion.ambience) motion.ambience = FindFirstObjectByType<AmbientDirector>();
        }

        void Prepare()
        {
            shell = filter.mesh;
            shell.MarkDynamic();
            rest = shell.vertices;
            displaced = (Vector3[])rest.Clone();
            swell = new Vector3[rest.Length];
            kick = new Vector3[rest.Length];
            lean = new Vector3[rest.Length];
            var vertices = shell.GetTriangles(0);
            var bounds = new Bounds(rest[vertices[0]],Vector3.zero);
            foreach (int i in vertices) bounds.Encapsulate(rest[i]);
            float height = bounds.size.z;
            var axis = new Vector3(.83f,.56f,0);
            var cross = new Vector3(-axis.y,axis.x,0);
            var shellOnly = new bool[rest.Length];
            foreach (int i in vertices) shellOnly[i]=true;
            for (int s=1;s<shell.subMeshCount;s++)
                foreach (int i in shell.GetTriangles(s)) shellOnly[i]=false;
            for (int i=0;i<rest.Length;i++)
            {
                if (!shellOnly[i]) continue;
                var p = rest[i]-bounds.center;
                float z = (rest[i].z-bounds.min.z)/height;
                float weight = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.72f,z));
                Vector3 radial = new Vector3(p.x,p.y,0);
                // A lump pushes out on one flank, then the top flexes in recoil.
                var offset = p/height - axis*.32f-Vector3.forward*.13f;
                float lump = Mathf.Exp(-offset.sqrMagnitude*15f);
                swell[i] = weight*(radial*.086f-Vector3.forward*(height*.052f*z));
                kick[i] = weight*(axis*(height*(.045f+.104f*lump))+Vector3.forward*(height*.036f*lump));
                lean[i] = cross*(weight*height*.073f);
            }
        }

        static float Pulse(float time,float center,float halfWidth) =>
            Mathf.SmoothStep(1,0,Mathf.Abs(time-center)/halfWidth);

        void Update()
        {
            if (!playing)
            {
                if (!tracker || !tracker.player) return;
                Vector3 middle = transform.position+Vector3.up*.49f;
                Vector3 from = tracker.player.position;
                float distance = (from-middle).sqrMagnitude;
                if (distance>4.2f*4.2f) latched=false;
                if (latched || distance>2.35f*2.35f || Time.time<readyAt) return;
                // Ignore solid walls and floors. Bars deliberately allow a scare.
                if (Physics.Linecast(from,middle,1,QueryTriggerInteraction.Ignore)) return;
                if (!shell) Prepare();
                latched=playing=true;
                started=Time.time;
                readyAt=started+18;
                visit++;
                // The two rustles are timed to the shell pulses in one short clip.
                var spatial = AudioSpatial.Default;
                spatial.minDistance = .65f;
                spatial.maxDistance = 3.9f;
                spatial.rolloff = AudioRolloffMode.Linear;
                float gain = .078f * (ambience ? ambience.oneShotVolume : 1f);
                OneShotAudioPool.Play(stir, middle, gain, visit%2==0 ? .97f : 1f,
                    ambience ? ambience.oneShotGroup : null, spatial);
            }

            float t=Time.time-started;
            if (t>=Duration)
            {
                shell.vertices=rest;
                playing=false;
                return;
            }
            float first=Pulse(t,.31f,.17f), second=Pulse(t,.72f,.11f);
            float push=first-.39f*Pulse(t,.47f,.105f)+second*.86f-.28f*Pulse(t,.84f,.09f);
            float flex=.74f*first+second-.32f*Pulse(t,.95f,.14f);
            float recoil=(visit%2==0 ? -1 : 1)*(.43f*first+Pulse(t,.83f,.51f)*Mathf.Sin(30*t));
            for (int i=0;i<rest.Length;i++)
                displaced[i]=rest[i]+kick[i]*push+swell[i]*flex+lean[i]*recoil;
            shell.vertices=displaced;
        }

        void OnDestroy()
        {
            if (shell) Destroy(shell);
        }
    }
}
