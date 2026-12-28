using UnityEngine;

namespace DungeonGen
{
    public partial class AmbientDirector
    {
        enum Disturbance { None, Steps, Stone, Chains, Knock, Breath, Draft, Bedrock, Undertow, Drag, Lament, Vigil, Cave }
        readonly int[] lastTake = new int[(int)Disturbance.Cave+1];
        readonly Collider[] doors = new Collider[32];
        AudioSource distant;
        PhysicsDoor knocking;
        Disturbance activeSound, previousSound;
        Vector3 origin, destination, lastEar;
        float stillSince, began, volumeNow, rareAt, lastScatter, distantUntil;
        float vigilAt;
        bool fading;
        int doorsMask;

        void ResetDisturbances(float now)
        {
            if (distant) distant.Stop();
            activeSound = previousSound = Disturbance.None;
            knocking = null;
            doorsMask = LayerMask.GetMask("Doors", "DoorBarred");
            lastEar = tracker.player.position;
            stillSince = now;
            lastScatter = now - 10;
            if (lamentAt == 0) lamentAt = now + choices.Next(240,541);
            rareAt = now + 48 + choices.Next(45);
            distantUntil = quietUntil = combatUntil = listenAt = 0;
        }

        void UpdateDisturbance(float now, float dt)
        {
            var player = tracker.player;
            if ((player.position-lastEar).sqrMagnitude > .012f)
            {
                stillSince = now;
                lastEar = player.position;
            }
            if (!distant || !distant.isPlaying) return;

            var ear = AudioCull.Listener;
            float age = now-began;
            if (activeSound == Disturbance.Knock && (!knocking || !knocking.SettledClosed))
                fading = true;
            if (activeSound is Disturbance.Steps or Disturbance.Breath or Disturbance.Drag)
            {
                float u = Mathf.SmoothStep(0,1,age / (distant.clip.length * .78f));
                distant.transform.position = Vector3.Lerp(origin,destination,u);
                if (ear && activeSound == Disturbance.Steps && age > .18f)
                {
                    var toward = distant.transform.position-ear.transform.position;
                    if (Vector3.Dot(ear.transform.forward,toward.normalized) > .82f) fading = true;
                }
            }
            if (now<combatUntil || score.UnderThreat || ShadeLight.Active || distantVolume<=0) fading = true;
            if (!fading) return;
            volumeNow = Mathf.MoveTowards(volumeNow,0,dt*2.1f);
            AudioOcclusion.SetBaseVolume(distant,volumeNow);
            if (volumeNow<=0) distant.Stop();
        }

        internal bool CaveSound(string cue,Vector3 point,out float seconds)
        {
            bool played=BeginSound(Disturbance.Cave,point,point,cue);
            seconds=played ? distantUntil-Time.time : 0;
            return played;
        }

        bool BeginSound(Disturbance kind, Vector3 point, Vector3 end,string caveCue=null)
        {
            int slot = (int)kind;
            int count = slot >= (int)Disturbance.Breath ? 2 : 3;
            int take = choices.Next(1,count+1);
            if (take == lastTake[slot]) take = take%count+1;
            string clipName = kind switch {
                Disturbance.Chains => "Irons"+take,
                Disturbance.Knock => "OtherSide"+take,
                Disturbance.Steps => take==3 ? "Unseen" : "LostSteps"+take,
                Disturbance.Stone => take==3 ? "BehindStone" : "Masonry"+take,
                Disturbance.Cave => caveCue,
                Disturbance.Breath => "Pall"+take,
                _ => kind.ToString()+take
            };
            var clip = Resources.Load<AudioClip>("DungeonAtmosphere/"+clipName);
            if (!clip) return false;
            if (!distant)
            {
                var t = new GameObject("Distant disturbance").transform;
                t.SetParent(transform,false);
                distant = t.gameObject.AddComponent<AudioSource>();
                distant.playOnAwake = false;
                distant.dopplerLevel = 0;
                distant.priority = 174;
                var spatial = AudioSpatial.Default;
                spatial.rolloff = AudioRolloffMode.Linear;
                spatial.minDistance = 2;
                spatial.maxDistance = 14;
                spatial.spread = 42;
                spatial.ApplyTo(distant);
                AudioBus.Route(distant,oneShotGroup);
                AudioOcclusion.Register(distant,0);
            }
            distant.maxDistance = kind is Disturbance.Drag or Disturbance.Lament or Disturbance.Cave ? 19 : 14;
            float trim = kind switch {
                Disturbance.Draft => .24f, Disturbance.Bedrock => .46f,
                Disturbance.Undertow => .29f, Disturbance.Drag => .58f,
                Disturbance.Lament => .47f, Disturbance.Vigil => .29f, Disturbance.Cave => .57f,
                Disturbance.Chains => .44f, Disturbance.Knock => .77f,
                Disturbance.Stone => .81f, Disturbance.Breath => .33f, _ => .41f
            };
            lastTake[slot] = take;
            activeSound = previousSound = kind;
            fading = false;
            began = Time.time;
            origin = point;
            destination = end;
            distant.transform.position = point;
            distant.clip = clip;
            distant.pitch = .9f + (float)choices.NextDouble()*.12f;
            volumeNow = oneShotVolume*distantVolume*trim;
            AudioOcclusion.Manager.Begin(distant,volumeNow,AudioOcclusion.Sample(point));
            distant.Play();
            distantUntil = began + clip.length/distant.pitch + .55f;
            if (debugOneShots) Debug.Log($"[Ambient] {clip.name} at {point}",this);
            return true;
        }

        bool TryDisturbance(Vector3 ear, AudioSpace space)
        {
            if (Time.time-lastScatter<4 || score.UnderThreat || ShadeLight.Active) return false;
            if (Time.time>=vigilAt && currentRoom?.Type is (RoomType.Shrine or RoomType.Reliquary))
            {
                var point=CellCentre(currentRoom.InteriorFloorCell)+Vector3.up*2.4f;
                if (BeginSound(Disturbance.Vigil,point,point))
                {
                    vigilAt=Time.time+choices.Next(98,170);
                    return true;
                }
            }
            if (TryLiving(ear)) return true;
            if (previousSound!=Disturbance.Chains && (space.Kind==SpaceKind.Prison || choices.Next(3)!=0)
                && TryChains(ear)) return true;
            if (previousSound!=Disturbance.Knock && choices.Next(2)==0 && TryKnock(ear)) return true;
            if (Time.time>=rareAt && previousSound!=Disturbance.Breath &&
                (Time.time-stillSince>2 || currentRoom?.Type is RoomType.Shrine or RoomType.Reliquary)
                && TryBreath(ear))
            {
                rareAt = Time.time + 105 + choices.Next(100);
                return true;
            }
            if (previousSound!=Disturbance.Steps && choices.Next(3)!=0 && TryPassage(ear,false)) return true;
            if (previousSound!=Disturbance.Stone && TryPassage(ear,true)) return true;
            return previousSound!=Disturbance.Steps && TryPassage(ear,false);
        }

        bool TryChains(Vector3 ear)
        {
            // Place the rattle just inside the bars. A point deep in a wide
            // cell can put solid masonry between the chain and the hallway.
            float best = 64;
            Vector3 point = default;
            bool found = false;
            foreach (var cell in level.Prisons)
            {
                if (cell.MouthCell.y!=tracker.CurrentCell.y) continue;
                var bars = Vector3.Lerp(CellCentre(cell.MouthCell),CellCentre(cell.HallCell),.48f)
                           + Vector3.up*1.1f;
                float d = (bars-ear).sqrMagnitude;
                if (d>=best || !Audible(bars)) continue;
                bool occupied = false;
                foreach (var c in cell.Cells)
                {
                    if (!Physics.CheckSphere(CellCentre(c)+Vector3.up*.74f,vis.cellSize*.6f,enemyMask,
                        QueryTriggerInteraction.Collide)) continue;
                    occupied = true;
                    break;
                }
                if (occupied) continue;
                found = true;
                point = bars;
                best = d;
            }
            return found && BeginSound(Disturbance.Chains,point,point);
        }

        bool TryKnock(Vector3 ear)
        {
            int n=Physics.OverlapSphereNonAlloc(ear,7,doors,doorsMask,QueryTriggerInteraction.Ignore);
            for (int i=0;i<n;i++)
            {
                var door=doors[i].GetComponentInParent<PhysicsDoor>();
                if (!door || door.Barred || !door.SettledClosed) continue;
                var center=doors[i].bounds.center;
                var dir=center-ear;
                if (Mathf.Abs(dir.y)>1.65f || dir.sqrMagnitude<4 ||
                    !Physics.Raycast(ear,dir,out var hit,dir.magnitude+.35f,doorsMask | 1,QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<PhysicsDoor>()!=door) continue;
                knocking=door;
                var point=hit.point-hit.normal*.95f;
                return BeginSound(Disturbance.Knock,point,point);
            }
            return false;
        }

        bool TryBreath(Vector3 ear)
        {
            if (!AudioCull.Listener) return false;
            var t=AudioCull.Listener.transform;
            var back=Vector3.ProjectOnPlane(-t.forward,Vector3.up).normalized*1.7f;
            var side=t.right*(choices.Next(2)==0 ? .96f : -.96f);
            if (back.sqrMagnitude<1 || !Audible(ear+back+side) || !Audible(ear+back-side)) return false;
            return BeginSound(Disturbance.Breath,ear+back+side,ear+back-side);
        }
    }
}
