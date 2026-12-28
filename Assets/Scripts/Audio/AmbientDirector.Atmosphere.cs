using UnityEngine;

namespace DungeonGen
{
    public partial class AmbientDirector
    {
        [Header("Atmospheric detail")]
        [Range(0,1)] public float distantVolume = .68f;
        [Range(0,1)] public float spectralVolume = .4f;
        Room currentRoom;
        AudioClip previous;
        float nextCave;
        float airGain=1, roomGain=1, scatterGain=1, quietUntil, nextDistant, listenAt, combatUntil;
        internal bool DistantPlaying => choices!=null && Time.time<distantUntil;
        System.Random choices;
        DungeonGenerator level;
        readonly Collider[] nearby = new Collider[48];
        int enemyMask;

        // Several spaces deliberately share one profile. Give those vaulted
        // interiors their own air without changing their reverb or floor sounds.
        AudioClip RoomAir(AudioSpace space)
        {
            var room=space.Kind==SpaceKind.Room ? space.Room : null;
            var profile=space.Profile;
            roomGain=space.Kind==SpaceKind.Prison ? .53f : 1;
            if (!profile) return null;
            var authored=profile.ambientRoomLayer;
            if (room==null) return authored;
            if (authored && authored.name!="Bed_Shrine") return authored;
            switch (room.Type)
            {
                case RoomType.ThroneRoom:
                    roomGain=.55f;
                    return Resources.Load<AudioClip>("DungeonAtmosphere/Throne");
                case RoomType.Exit:
                    roomGain=.57f;
                    return Resources.Load<AudioClip>("DungeonAtmosphere/Exit");
                case RoomType.Shrine:
                case RoomType.Reliquary:
                    roomGain=.44f;
                    return Resources.Load<AudioClip>("DungeonAtmosphere/Crypt");
                default: return authored;
            }
        }

        internal void ReserveSighting(float duration)
        {
            quietUntil=Mathf.Max(quietUntil,Time.time+duration+1.2f);
            nextDistant=Mathf.Max(nextDistant,quietUntil+4);
        }

        void TickAtmosphere(AudioSpace space,float dt)
        {
            if (!tracker || !tracker.HasPlayer || vis.Generator==null) return;
            float now=Time.time;
            if (level!=vis.Generator)
            {
                level=vis.Generator;
                choices=new System.Random(level.DecorSalt(64219));
                nextDistant=now+12+(float)choices.NextDouble()*9;
                ResetDisturbances(now);
                nextCave=now+9;
                enemyMask=LayerMask.GetMask("NPC");
            }
            var ear=tracker.player.position+Vector3.up*.7f;
            if (now>=listenAt)
            {
                listenAt=now+.35f;
                score.BeginScan();
                int n=Physics.OverlapSphereNonAlloc(ear,10,nearby,enemyMask,QueryTriggerInteraction.Collide);
                for(int i=0;i<n;i++)
                {
                    var brain=nearby[i].GetComponentInParent<NpcBrain>();
                    if (!brain || !brain.isActiveAndEnabled || !brain.IsAlerted) continue;
                    combatUntil=now+3.5f;
                    quietUntil=Mathf.Max(quietUntil,combatUntil);
                    score.Observe(brain,tracker.player);
                }
            }
            // Direct hits and attack cues can arrive without an alerted brain
            // (network replicas, ranged attacks, environmental blasts).
            float hold=Mathf.Max(warningEnd,impactEnd);
            if (now<hold)
            {
                combatUntil=Mathf.Max(combatUntil,hold+1.15f);
                quietUntil=Mathf.Max(quietUntil,combatUntil);
            }
            UpdateDisturbance(now,dt);
            float target=now<combatUntil ? .52f : now<quietUntil ? .71f : .91f;
            airGain=Mathf.MoveTowards(airGain,target,dt*(target<airGain ? 1.6f : .32f));
            scatterGain=space.Kind==SpaceKind.Alcove ? .46f : space.Kind==SpaceKind.Prison ? .62f :
                currentRoom?.Type is RoomType.Shrine or RoomType.Reliquary ? .54f : .82f;
            if (level.Cavern!=null && level.Cavern.Contains(ear-vis.transform.position))
            {
                if (now>=quietUntil && now>=nextCave && !ShadeLight.Active && !score.UnderThreat &&
                    distantVolume>0 && oneShotVolume>0 && Time.timeScale>0)
                {
                    nextCave=now+3;
                    if (LimestoneGrotto.Echo(this,ear,choices,out float seconds))
                    {
                        quietUntil=distantUntil=now+seconds;
                        nextCave=now+seconds+choices.Next(11,24);
                        nextDistant=Mathf.Max(nextDistant,quietUntil+6);
                    }
                }
                return;
            }
            if (now<nextDistant || now<quietUntil || distantVolume<=0 || !space.Valid || Time.timeScale<=0 || oneShotVolume<=0) return;
            nextDistant=now+3;
            if (currentRoom?.Type is RoomType.Merchant or RoomType.Start || space.Kind==SpaceKind.Crawlway) return;
            if (TryDisturbance(ear,space))
            {
                quietUntil=distantUntil;
                nextDistant=now+28+(float)choices.NextDouble()*24;
                nextOneShot=Mathf.Max(nextOneShot,3);
            }
        }

        // Grinding comes from behind a nearby wall. Steps need a connected
        // stretch of visible paving, outside the player's immediate reach.
        bool TryPassage(Vector3 ear,bool behindWall)
        {
            var grid=level.Grid;
            int start=choices.Next(4);
            for(int i=0;i<(behindWall ? 12 : 4);i++)
            {
                var dir=((i+start)%4) switch {
                    0=>Vector3Int.left, 1=>Vector3Int.forward, 2=>Vector3Int.right, _=>Vector3Int.back };
                // Check diagonals at junctions and the far side of a gallery.
                var offset=i<4 ? dir : i<8 ? dir+new Vector3Int(-dir.z,0,dir.x) : dir*2;
                var cell=tracker.CurrentCell+offset;
                if (!grid.InBounds(cell)) continue;
                Vector3 point;
                if (behindWall)
                {
                    if (grid[cell]!=CellType.Empty || level.IsCrawlwayCell(cell)) continue;
                    point=CellCentre(cell)+Vector3.up*1.25f;
                    if ((point-ear).sqrMagnitude<4 || AudioOcclusion.Sample(point)<.5f) continue;
                }
                else
                {
                    if (grid[cell]!=CellType.Hallway && grid[cell]!=CellType.Room) continue;
                    cell+=dir;
                    if (!grid.InBounds(cell) || (grid[cell]!=CellType.Hallway && grid[cell]!=CellType.Room)) continue;
                    if (level.PitAt(cell)!=null || level.PitAt(cell-dir)!=null) continue;
                    point=CellCentre(cell)+Vector3.up*.16f;
                    if ((point-ear).sqrMagnitude<16 || !Audible(point)) continue;
                    if (AudioCull.Listener && Vector3.Dot(AudioCull.Listener.transform.forward,(point-ear).normalized)>.6f) continue;
                }
                if (behindWall) return BeginSound(Disturbance.Stone,point,point);
                var near=Vector3.Lerp(point,CellCentre(cell-dir)+Vector3.up*.16f,.57f);
                return BeginSound(Disturbance.Steps,point,near);
            }
            return false;
        }
    }
}
