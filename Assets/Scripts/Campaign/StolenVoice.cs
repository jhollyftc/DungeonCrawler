using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // One socket per eligible landing. Its location and voice are independent
    // of loot, encounter rolls and how often the dungeon has been loaded.
    internal sealed class StolenVoice : MonoBehaviour, IInteractable
    {
        internal const string RootName="The Stolen Voices";
        const float Reach=14;
        internal bool Closed {get;private set;}
        internal bool Speaking=>voice && voice.isPlaying;
        public string Prompt=>Closed?null:"Close speaking pipe";
        Transform hinge;
        SphereCollider lidTarget;
        AudioSource voice,ring,clank;
        AmbientDirector ambience;
        Health player;
        Camera view;
        AdaEncounter ada;
        Dictionary<Vector3Int,int> steps;
        DungeonVisualizer dungeon;
        System.Random timing;
        float angle=160,next,nextRepeat,quiet;
        string words;
        bool first=true,answered;
        internal static bool Eligible(int seed,int depth)
        {
            if(depth<4 || depth>=20)return false;
            return depth==7 || new System.Random(unchecked(seed*397 ^ depth*7919)).Next(100)<30;
        }

        internal static void Place(DungeonVisualizer vis)
        {
            var gen=vis.Generator;
            int depth=vis.config.depth;
            if(!Eligible(vis.seed,depth))return;
            var start=gen.Ascent?.cell ?? gen.Rooms.Find(r=>r.Type==RoomType.Start)?.InteriorFloorCell;
            var end=gen.Descent?.cell ?? gen.Rooms.Find(r=>r.Type==RoomType.Exit)?.InteriorFloorCell;
            if(!start.HasValue || !end.HasValue)return;
            var from=gen.OpenDistancesFrom(start.Value);
            var to=gen.OpenDistancesFrom(end.Value);
            int mask=LayerMask.GetMask("Default","Props","Doors","DoorBarred","Destructible");
            int best=int.MaxValue;
            Vector3 floor=default,face=default;
            Vector3Int tile=default;
            var directions=new[]{Vector3Int.forward,Vector3Int.back,Vector3Int.left,Vector3Int.right};
            var rng=new System.Random(unchecked(vis.seed ^ depth*47381));
            int target=depth==7?8:rng.Next(6,25);
            Physics.SyncTransforms();
            foreach(var pair in from)
            {
                var c=pair.Key;
                if(gen.Grid[c]!=CellType.Hallway && gen.Grid[c]!=CellType.Room ||
                    !to.TryGetValue(c,out int remaining))continue;
                int cost=(pair.Value+remaining)*(depth==7?1000:2)+Mathf.Abs(pair.Value-target);
                if(cost>=best || gen.NearStair(c,1) || gen.IsCrawlwayMouth(c) ||
                    !gen.NeedsSlabBetween(c+Vector3Int.down,c) || gen.Gates.Exists(g=>g.Cell==c) ||
                    gen.Doors.Exists(d=>d.HallwayCell==c))continue;
                var center=vis.transform.position+((Vector3)c+new Vector3(.5f,0,.5f))*vis.cellSize;
                foreach(var dir in directions)
                {
                    if(!AnsweringKnock.ClearWall(vis,c,center,dir,mask,out var mount))continue;
                    // Reserve the open leaf, the bell and room to stand in front.
                    var foot=mount-(Vector3)dir*.43f;
                    if(Physics.CheckBox(foot-(Vector3)dir*.54f+Vector3.up*.94f,
                        new Vector3(.90f,.87f,.88f),Quaternion.LookRotation(dir),mask,QueryTriggerInteraction.Collide))continue;
                    floor=foot;face=dir;tile=c;best=cost;
                    break;
                }
            }
            if(best==int.MaxValue)
            {
                if(depth==7)Debug.LogWarning("No clear speaking pipe socket on "+vis.seed);
                return;
            }
            var root=new GameObject(RootName){layer=LayerMask.NameToLayer("Props")};
            root.transform.SetParent(vis.transform,false);
            root.transform.SetPositionAndRotation(floor,Quaternion.LookRotation(-face));
            var pipe=root.AddComponent<StolenVoice>();
            pipe.dungeon=vis;
            pipe.timing=rng;
            pipe.steps=gen.OpenDistancesFrom(tile);
            pipe.Fit(depth);
        }

        internal static Transform FitBrass(Transform mount)
        {
            var metal=Resources.Load<Material>("Memories/SpeakingBrass");
            void Casting(string name,Transform parent,Vector3 at,Quaternion rotation)
            {
                var part=Instantiate(Resources.Load<GameObject>("Memories/"+name),parent,false);
                part.transform.SetLocalPositionAndRotation(at,rotation);
                foreach(var mesh in part.GetComponentsInChildren<MeshRenderer>())mesh.sharedMaterial=metal;
            }
            Casting("SpeakingPipe",mount,Vector3.zero,Quaternion.Euler(0,180,0));
            // Machined lip at .585 m, cover's inner face at -.021 m.
            var lip=new GameObject("Bell").transform;
            lip.SetParent(mount,false);
            lip.localPosition=new(0,1.34f,.606f);
            var hinge=new GameObject("Hinge").transform;
            hinge.SetParent(lip,false);
            hinge.localPosition=new(.286f,0,.016f);
            Casting("PipeCover",hinge,-hinge.localPosition,Quaternion.Euler(0,180,0));
            return hinge;
        }

        void Fit(int depth)
        {
            hinge=FitBrass(transform);
            var stem=gameObject.AddComponent<CapsuleCollider>();
            stem.center=Vector3.up*.79f;
            stem.height=1.58f;
            stem.radius=.2f;
            var bell=gameObject.AddComponent<BoxCollider>();
            bell.center=new(0,1.34f,.35f);
            bell.size=new(.54f,.54f,.54f);
            if(depth<7){Seal();return;}
            hinge.localRotation=Quaternion.Euler(0,angle,0);
            // The open leaf accepts E without a moving solid pushing the player.
            lidTarget=gameObject.AddComponent<SphereCollider>();
            lidTarget.isTrigger=true;
            lidTarget.center=transform.InverseTransformPoint(hinge.TransformPoint(-hinge.localPosition));
            lidTarget.radius=.26f;
            ambience=FindAnyObjectByType<AmbientDirector>();
            ada=dungeon.GetComponentInChildren<AdaEncounter>();
            AudioSource Source(string clip,float volume)
            {
                var s=new GameObject(clip).AddComponent<AudioSource>();
                s.transform.SetParent(hinge.parent,false);
                s.transform.localPosition=Vector3.forward*.09f;
                s.playOnAwake=false;
                s.clip=Resources.Load<AudioClip>(clip);
                s.volume=volume;
                s.dopplerLevel=0;
                s.spatialBlend=.91f;
                s.minDistance=2.5f;
                s.maxDistance=Reach;
                s.rolloffMode=AudioRolloffMode.Linear;
                s.priority=AudioPriority.PlayerAction;
                AudioBus.Route(s,null);
                AudioOcclusion.RegisterFilterOnly(s);
                return s;
            }
            var line=depth<10?0:timing.Next(1,depth<15?3:5);
            (string path,string text)=line switch {
                1=>("Playtest/Cells/15","Remember me."),
                2=>("Playtest/Cells/01","I can still hear them screaming."),
                3=>("Playtest/Cells/03","I have forgotten my own name."),
                4=>("Playtest/Cells/16","No one is coming."),
                _=>("Memories/Matthias","Please… could I have some water?")
            };
            words=text;
            voice=Source(path,.86f);
            if(line==0)ring=Source("Memories/MatthiasRoom",.21f);
            clank=Source("WorldFoley/LockedGate2",.46f);
            clank.pitch=1.2f;
        }

        void OnDestroy()
        {
            if(voice)AudioOcclusion.Unregister(voice);
            if(ring)AudioOcclusion.Unregister(ring);
            if(clank)AudioOcclusion.Unregister(clank);
        }
        void Silence()
        {
            if(voice)voice.Stop();
            if(ring)ring.Stop();
        }
        internal void Seal()
        {
            Silence();
            Closed=true;
            if(lidTarget)lidTarget.enabled=false;
            angle=0;
            hinge.localRotation=Quaternion.identity;
        }
        public void Interact(Transform actor)
        {
            if(Closed || !actor || Hitstop.Paused || FloorTransition.Active ||
                Vector3.Distance(actor.position,voice.transform.position)>5)return;
            Silence();
            Closed=true;
            lidTarget.enabled=false;
        }
        void Update()
        {
            if(Closed)
            {
                if(angle==0)return;
                angle=Mathf.MoveTowards(angle,0,Time.deltaTime*325);
                hinge.localRotation=Quaternion.Euler(0,angle,0);
                if(angle==0)clank.Play();
                return;
            }
            if(!view || !player)
            {
                view=Camera.main;
                player=view?view.GetComponentInParent<Health>():null;
            }
            if(!player || player.IsDead || FieldHUD.Hidden || DepthCrossing.Streaming ||
                PrisonReading.Speaking || MemorySession.Playing || (ada && ada.Speaking) ||
                (ambience && ambience.InCombat) || Time.timeScale<=0)
            {
                if(Speaking || (ring && ring.isPlaying))Silence();
                quiet=Time.time+2;
                return;
            }
            if(Time.time<quiet)return;
            var eye=view.transform;
            var v=eye.InverseTransformPoint(voice.transform.position);
            var here=Vector3Int.FloorToInt((eye.position-dungeon.transform.position)/dungeon.cellSize);
            if(v.magnitude>=Reach || !steps.TryGetValue(here,out int distance) || distance>6)
            {
                if(Speaking)Silence();
                return;
            }
            if(Speaking)
            {
                string dir=v.z<-Mathf.Abs(v.x)?" behind you":Mathf.Abs(v.x)>.7f*Mathf.Abs(v.z)?
                    (v.x>0?" to your right":" to your left"):"";
                string line=ring?(voice.time<2.14f?"Please…":voice.time<3.15f?"[shallow breath]":"Could I have some water?"):words;
                FieldHUD.Caption("A voice"+dir+"   ·   "+line,1,true);
                return;
            }
            // One close comparison after following the distant plea. Walking
            // back and forth across the radius never restarts the recording.
            bool compare=!first && !answered && v.magnitude<3.2f && Time.time>=next;
            if(!first && !compare && Time.time<nextRepeat)return;
            if(!first)answered=true;
            first=false;
            voice.time=ring ? .14f : 0;
            voice.Play();
            if(ring){ring.time=.14f;ring.Play();}
            next=Time.time+voice.clip.length+3;
            nextRepeat=Time.time+voice.clip.length+timing.Next(25,46);
        }
    }
}
