using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // The original FBX curls back at its tip. Steer its backbone along a
    // growing curve, retaining the bind twist and the hooked end.
    public sealed class VineBarrier : MonoBehaviour
    {
        public GameObject strand;
        public AudioClip rustle,whip,shriek;
        PlayerRoomTracker tracker;
        BoxCollider gate;
        NavMeshObstacle obstacle;
        float width,clock,attackAt,nextAttack;
        bool attacking,spent;
        Vector3 aim;
        int lead;
        readonly List<Cane> canes=new();
        int cover;

        internal static void Populate(DungeonVisualizer vis,DungeonGenerator gen,Transform root,PlayerRoomTracker tracker,int count)
        {
            if(!tracker || count<=0)return;
            var prefab=Resources.Load<VineBarrier>("ThornGate");
            if(!prefab)return;
            var rng=new System.Random(gen.DecorSalt(42481));
            var grid=gen.Grid;
            var candidates=new List<Vector3Int>();
            var exclude=new HashSet<Vector3Int>();
            foreach(var d in gen.Doors)exclude.Add(d.HallwayCell);
            bool Hall(Vector3Int c)=>grid.InBounds(c) && grid[c]==CellType.Hallway &&
                !exclude.Contains(c) && !gen.IsCrawlwayCell(c) && !gen.IsChamberCell(c) &&
                !gen.IsAlcoveCell(c) && !gen.IsManholeOpening(c) && gen.RoomAt(c)==null && gen.Cavern?.Cell!=c;
            for(int i=0;i<grid.Length;i++)
                if(grid[i]==CellType.Hallway && Hall(grid.Position(i)))candidates.Add(grid.Position(i));
            var placed=new List<Vector3>();
            int solids=LayerMask.GetMask("Default","Props","DoorBarred","Doors","Destructible","NPC");
            while(placed.Count<count && candidates.Count>0)
            {
                int n=rng.Next(candidates.Count);
                var c=candidates[n];
                candidates[n]=candidates[^1];candidates.RemoveAt(candidates.Count-1);
                bool Straight(Vector3Int d)=>Hall(c+d)&&Hall(c-d);
                bool z=Straight(Vector3Int.forward);
                if(!z && !Straight(Vector3Int.right))continue;
                Vector3 p=vis.transform.position+new Vector3(c.x+.5f,c.y,c.z+.5f)*vis.cellSize;
                if(placed.Exists(q=>(q-p).sqrMagnitude<144))continue;
                var side=z?Vector3.right:Vector3.forward;
                bool Wall(Vector3 d,out RaycastHit hit)=>Physics.Raycast(p+Vector3.up*1.25f,d,out hit,vis.cellSize*.64f,1,QueryTriggerInteraction.Ignore)
                    && Vector3.Dot(hit.normal,-d)>.86f &&
                    Physics.Raycast(p+Vector3.up*.4f,d,hit.distance+.18f,1,QueryTriggerInteraction.Ignore) &&
                    Physics.Raycast(p+Vector3.up*2.18f,d,hit.distance+.18f,1,QueryTriggerInteraction.Ignore);
                if(!Wall(side,out var a)||!Wall(-side,out var b))continue;
                float w=a.distance+b.distance;
                if(w<1.85f || w>3.65f)continue;
                var rotation=Quaternion.LookRotation(Vector3.Cross(side,Vector3.up));
                p+=side*((a.distance-b.distance)*.5f);
                if(Physics.CheckBox(p+Vector3.up*1.27f,new Vector3(w*.5f-.17f,1.06f,.48f),rotation,solids,QueryTriggerInteraction.Ignore))continue;
                var vine=Instantiate(prefab,p,rotation,root);
                vine.Init(tracker,w,rng);
                placed.Add(p);
            }
            Debug.Log($"[Thorns] {placed.Count} living barriers");
        }

        sealed class Cane
        {
            public Transform root;
            public Transform[] chain;
            public Quaternion[] basis;
            public float height,side,depth,phase,slope;
            public SkinnedMeshRenderer skin;
        }
        void Init(PlayerRoomTracker player,float span,System.Random rng)
        {
            tracker=player;width=span;
            gameObject.layer=LayerMask.NameToLayer("Props");
            cover=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            gate=gameObject.AddComponent<BoxCollider>();
            gate.center=Vector3.up*1.32f;gate.size=new Vector3(width,2.64f,.48f);
            obstacle=gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape=NavMeshObstacleShape.Box;
            obstacle.center=gate.center;obstacle.size=gate.size;obstacle.carving=true;
            for(int i=0;i<4;i++)
            {
                var m=Instantiate(strand,transform,false);
                if(m.TryGetComponent<Animator>(out var animator))animator.enabled=false;
                var skin=m.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones=new List<Transform>(skin.bones);
                bones.RemoveAll(t=>!t.name.StartsWith("Bone",System.StringComparison.Ordinal));
                bones.Sort((x,y)=>string.CompareOrdinal(x.name,y.name));
                var cane=new Cane{root=m.transform,skin=skin,chain=bones.ToArray(),basis=new Quaternion[bones.Count],
                    side=i%2==0?1:-1,height=.46f+i*.52f,depth=(i%3-1)*.115f,
                    slope=(float)rng.NextDouble()*.72f-.36f,phase=(float)rng.NextDouble()*6.28f};
                m.transform.localScale=Vector3.one*(width*.88f);
                for(int j=0;j<bones.Count-1;j++)
                {
                    var f=bones[j+1].position-bones[j].position;
                    cane.basis[j]=Quaternion.Inverse(Quaternion.LookRotation(f,transform.up))*bones[j].rotation;
                }
                skin.localBounds=new Bounds(skin.localBounds.center,Vector3.one*skin.localBounds.size.magnitude*2.45f);
                canes.Add(cane);
                Pose(cane,0,0);
            }
        }

        void Pose(Cane c,float recoil,float lash)
        {
            float phase=clock*1.8f+c.phase;
            Vector3 basePoint=new(c.side*(width*.5f+.065f),c.height,c.depth);
            Vector3 Point(float t)
            {
                float curl=Mathf.Max(0,t-.84f);
                float cross=t*width*(.92f-.32f*recoil)-curl*curl*11;
                var p=basePoint+new Vector3(-c.side*cross,t*c.slope+Mathf.Sin(t*7+c.phase)*t*.28f+curl*2.8f,
                    t*.18f*Mathf.Sin(phase+t*5)+recoil*t*.35f*Mathf.Sign(aim.z));
                Vector3 arc=Vector3.Lerp(basePoint,aim,t)+Vector3.up*(.43f*Mathf.Sin(t*3.14f));
                return Vector3.Lerp(p,arc,lash);
            }
            c.root.localPosition=basePoint;
            var chain=c.chain;
            for(int i=0;i<chain.Length-1;i++)
            {
                float t=(float)i/(chain.Length-1);
                var from=Point(t);
                var to=Point((i+1f)/(chain.Length-1));
                chain[i].SetPositionAndRotation(transform.TransformPoint(from),
                    transform.rotation*Quaternion.LookRotation(to-from,Vector3.up)*c.basis[i]);
            }
            chain[^1].position=transform.TransformPoint(Point(1));
        }

        void Play(AudioClip clip,float level)=>OneShotAudioPool.Play(clip,transform.position+Vector3.up,level,1,null,AudioSpatial.Default);
        internal int Remaining=>canes.Count;
        internal bool Chop(Vector3 point,Vector3 blow)
        {
            if(canes.Count==0)return false;
            int selected=0,joint=0;
            float best=float.MaxValue;
            for(int i=0;i<canes.Count;i++)
            {
                var bones=canes[i].chain;
                for(int j=3;j<bones.Length-3;j++)
                {
                    float d=(point-bones[j].position).sqrMagnitude;
                    if(d>=best)continue;
                    best=d;selected=i;joint=j;
                }
            }
            if(CoopSession.Cut(this,point,blow,selected,joint))return true;
            return Sever(selected,joint,blow);
        }
        internal bool Sever(int selected,int joint,Vector3 blow)
        {
            if(selected<0 || selected>=canes.Count)return false;
            var c=canes[selected];
            joint=Mathf.Clamp(joint,1,c.chain.Length-2);
            var cut=c.chain[Mathf.Clamp(joint,5,c.chain.Length-7)].position;
            Vector3 across=(c.chain[joint+1].position-c.chain[joint-1].position).normalized;
            var plane=new Plane((across+Vector3.up*.18f).normalized,cut);
            VineCut.Split(c.skin,plane,c.chain,Mathf.Clamp(joint,5,c.chain.Length-7),transform.position.y,blow,transform.parent,tracker.player);
            c.root.gameObject.SetActive(false);
            Destroy(c.root.gameObject);
            canes.RemoveAt(selected);
            Play(canes.Count==0?shriek:whip,.48f);
            OneShotAudioPool.Play(Resources.Load<AudioClip>("Feedback/Sever"),cut,.64f,1, null,AudioSpatial.Default);
            if(canes.Count==0)
            {
                gate.enabled=false;
                obstacle.enabled=false;
                enabled=false;
                Destroy(gameObject);
            }
            else if(selected==lead && attacking)
            {
                attacking=false;nextAttack=Time.time+.8f;
            }
            else if(selected<lead)lead--;
            return true;
        }

        void Update()
        {
            if(!tracker || !tracker.player)return;
            var player=CoopSession.Closest(transform.position,tracker.player);
            var p=transform.InverseTransformPoint(player.position);
            if(!attacking && p.sqrMagnitude>144)return;
            float now=Time.time;
            clock+=Time.deltaTime;
            float reach=0,wind=0;
            bool Clear()=>!Physics.Linecast(transform.TransformPoint(new Vector3(0,1.16f,Mathf.Sign(p.z)*.29f)),
                player.position,cover,QueryTriggerInteraction.Ignore);
            if(!attacking && now>nextAttack && Mathf.Abs(p.z)<2.62f &&
                Mathf.Abs(p.x)<width*.5f && p.y>0 && p.y<2.45f && Clear())
            {
                attacking=true;spent=false;attackAt=now;
                lead=(lead+1)%canes.Count;
                aim=p;Play(rustle,.32f);
            }
            if(attacking)
            {
                float t=now-attackAt;
                if(t<.39f)aim=p;
                wind=Mathf.SmoothStep(0,1,t/.51f)*(1-Mathf.SmoothStep(0,1,(t-.51f)/.16f));
                reach=Mathf.SmoothStep(0,1,(t-.51f)/.16f)*(1-Mathf.SmoothStep(0,1,(t-.69f)/.45f));
                if(!spent && t>=.665f)
                {
                    spent=true;Play(whip,.52f);
                    if(!CoopSession.Guest && (aim-p).sqrMagnitude<.72f && Mathf.Sign(aim.z)==Mathf.Sign(p.z) && Clear() &&
                        player.TryGetComponent<Health>(out var hp) && !hp.IsDead)
                    {
                        var dir=transform.forward*Mathf.Sign(p.z);
                        hp.TakeDamage(new DamageInfo{amount=8,point=player.position-dir*.22f,instigator=gameObject,
                            direction=dir,impulse=2,poiseDamage=11,type=DamageType.Melee});
                        if(hp.LastOutcome==DamageOutcome.Parried)nextAttack=now+3;
                    }
                }
                if(t>1.14f){attacking=false;nextAttack=Mathf.Max(nextAttack,now+1.45f);}
            }
            for(int i=0;i<canes.Count;i++)
                Pose(canes[i],i==lead?wind:0,i==lead?reach:0);
        }
    }
}
