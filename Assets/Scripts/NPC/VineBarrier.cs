using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DungeonGen
{
    // The original FBX curls back at its tip. Steer its backbone along a
    // growing curve, retaining the bind twist and the hooked end.
    public sealed class VineBarrier : MonoBehaviour
    {
        public GameObject strand,ivyA,ivyB;
        [Range(0,1)] public float prizeChance=.12f;
        public AudioClip[] strains,coils,cracks,splits,wither;
        public UnityEngine.Audio.AudioMixerGroup effects;
        readonly System.Random soundRandom=new();
        int lastStrain=-1,lastCoil=-1,lastCrack=-1,lastSplit=-1;
        float nextStrain;
        PlayerRoomTracker tracker;
        BoxCollider gate;
        NavMeshObstacle obstacle;
        float width,clock,attackAt,nextAttack;
        bool attacking,spent;
        Vector3 aim;
        int lead;
        int severed;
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
            // A thorn wall placed after population must not bisect a moving patrol.
            if(DungeonPopulation.CampaignEncounters)
                foreach(Transform mob in root)
                {
                    if(!mob.TryGetComponent<NpcBrain>(out var brain) ||
                       brain.post?.Station!=DungeonPopulation.Watch.Roam)continue;
                    Vector3Int Cell(Vector3 point)=>Vector3Int.FloorToInt(
                        (point-vis.transform.position+Vector3.up*.25f)/vis.cellSize);
                    void Reserve(Vector3 a,Vector3 b)
                    {
                        for(int i=0;i<=3;i++)exclude.Add(Cell(Vector3.Lerp(a,b,i/3f)));
                    }
                    Reserve(brain.post.Home,brain.post.Bend??brain.post.End);
                    if(brain.post.Bend.HasValue)Reserve(brain.post.Bend.Value,brain.post.End);
                }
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
                var plan=vis.GetComponent<DungeonPopulation>().vineWalls;
                vine.Init(tracker,w,rng,plan.overrideDefaults?plan.Size:0);
                plan.placed++;
                placed.Add(p);
            }
            Debug.Log($"[Thorns] {placed.Count} living barriers");
        }

        sealed class Cane
        {
            public Transform root;
            public Transform[] chain;
            public Quaternion[] basis;
            public float height,side,depth,phase,slope,tempo,span,turn;
            public Vector3[] points;
            public VinePrize prize;
            public int bit;
            public SkinnedMeshRenderer skin;
        }
        internal static void PrisonThorns(Transform parent,PlayerRoomTracker player)
        {
            var vine=Instantiate(Resources.Load<VineBarrier>("ThornGate"),parent.TransformPoint(9,0,57),
                parent.rotation*Quaternion.Euler(0,90,0),parent);
            // Teach cutting before the first live ambush.
            vine.prizeChance=0;
            vine.Init(player,2.76f,new System.Random(932),3);
            vine.nextAttack=float.PositiveInfinity;
        }

        void Init(PlayerRoomTracker player,float span,System.Random rng,int size)
        {
            tracker=player;width=span;
            nextStrain=1.5f+(float)soundRandom.NextDouble()*2;
            gameObject.layer=LayerMask.NameToLayer("Props");
            cover=LayerMask.GetMask("Default","Doors","DoorBarred","Props","Destructible");
            gate=gameObject.AddComponent<BoxCollider>();
            gate.center=Vector3.up*1.32f;gate.size=new Vector3(width,2.64f,.48f);
            obstacle=gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape=NavMeshObstacleShape.Box;
            obstacle.center=gate.center;obstacle.size=gate.size;obstacle.carving=true;
            int count=size>0?size:rng.Next(3,5);
            int wall=rng.Next(2)==0?-1:1;
            bool both=rng.Next(2)==0;
            int prize=rng.NextDouble()<prizeChance?(count<3?count-1:rng.Next(1,count-1)):-1;
            GrowWall(wall,rng.Next(2)==0?ivyA:ivyB);
            if(both)GrowWall(-wall,rng.Next(2)==0?ivyA:ivyB);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            int stagger=rng.Next(2)==0?1:-1;
            for(int i=0;i<count;i++)
            {
                var m=Instantiate(strand,transform,false);
                if(m.TryGetComponent<Animator>(out var animator))animator.enabled=false;
                var skin=m.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones=new List<Transform>(skin.bones);
                bones.RemoveAll(t=>!t.name.StartsWith("Bone",System.StringComparison.Ordinal));
                bones.Sort((x,y)=>string.CompareOrdinal(x.name,y.name));
                var cane=new Cane{root=m.transform,skin=skin,chain=bones.ToArray(),basis=new Quaternion[bones.Count],
                    points=new Vector3[bones.Count],
                    side=both && i%2==1?-wall:wall,
                    height=Mathf.Lerp(.47f,2.14f,count==1?.5f:(float)i/(count-1))+Range(-.06f,.06f),
                    depth=stagger*(both?(i<2?-.35f:.35f):(i%2==0?-.38f:.38f))+Range(-.09f,.09f),
                    turn=i<count/2?1:-1,
                    tempo=Range(.64f,1.02f),span=Range(.57f,.77f),
                    slope=Range(-.11f,.11f),phase=Range(0,Mathf.PI*2)};
                if(i==prize)cane.prize=VinePrize.Grow(transform,rng);
                m.transform.localScale=Vector3.one*(width*Range(.73f,.84f));
                for(int j=0;j<bones.Count-1;j++)
                {
                    var f=bones[j+1].position-bones[j].position;
                    cane.basis[j]=Quaternion.Inverse(Quaternion.LookRotation(f,transform.up))*bones[j].rotation;
                }
                skin.localBounds=new Bounds(skin.localBounds.center,Vector3.one*skin.localBounds.size.magnitude*2.45f);
                cane.bit=1<<i;
                canes.Add(cane);
                Pose(cane,0,0);
            }
        }

        // The last seven links form an independently rolling hook. Lay out the
        // long reach first so the curl and whatever it grips move as one.
        void Pose(Cane c,float recoil,float lash)
        {
            Vector3 inward=Vector3.left*c.side;
            Vector3 origin=new(c.side*(width*.5f+.055f),c.height,c.depth);
            float phase=clock*c.tempo+c.phase;
            float breathe=Mathf.Sin(phase);
            float probe=Mathf.Sin(phase*.64f+c.phase);
            float span=width*(c.span+.072f*breathe-.19f*recoil);
            float lift=c.slope+.21f*Mathf.Sin(phase-.8f);
            if(!c.prize)lift+=c.turn*.13f;
            float drift=.39f*probe+.12f*Mathf.Sin(phase*1.44f)+recoil*.26f*Mathf.Sign(aim.z);
            float roll=c.prize ? (c.prize.Weapon ? .79f:Mathf.PI*.5f)+.09f*breathe :
                .48f*Mathf.Sin(phase*.83f)+.25f*probe;
            var bend=(Vector3.up*Mathf.Cos(roll)+Vector3.forward*Mathf.Sin(roll))*c.turn;
            float radius=c.prize?(c.prize.Weapon ? .115f:.173f):.165f+.038f*probe;
            float sweep=c.prize?5.94f:4.3f+1.22f*Mathf.Sin(phase-1.1f);
            lift-=Mathf.Min(.25f,.09f*severed)*(1-lash);
            var hook=origin+inward*span+new Vector3(0,lift,drift);
            var center=hook+bend*radius;
            var shaft=Vector3.Cross(inward,bend);
            if(c.prize)
            {
                if(shaft.y<0)shaft=-shaft;
                if(c.prize.Weapon)shaft=(shaft-inward*(.51f+.1f*probe)).normalized;
                var rot=c.prize.Weapon?Quaternion.LookRotation(-shaft,Vector3.Cross(shaft,inward)):
                    Quaternion.FromToRotation(Vector3.up,shaft);
                c.prize.Place(center,rot);
            }
            var chain=c.chain;
            int start=chain.Length-8;
            c.root.localPosition=origin;
            for(int i=0;i<chain.Length;i++)
            {
                float t=(float)i/(chain.Length-1);
                Vector3 point;
                if(i<=start)
                {
                    float u=(float)i/start;
                    float envelope=4*u*(1-u);
                    float wave=Mathf.Sin(phase*1.3f-u*5.4f);
                    point=Vector3.Lerp(origin,hook,u)+envelope*new Vector3(0,.158f*wave,
                        .148f*Mathf.Sin(phase-u*4.2f));
                }
                else
                {
                    float f=(float)(i-start)/7;
                    float angle=f*sweep;
                    float r=radius*(1-(c.prize?0:.41f)*f);
                    point=center+r*(inward*Mathf.Sin(angle)-bend*Mathf.Cos(angle));
                }
                var strike=Vector3.Lerp(origin,aim,t)+Vector3.up*(.43f*Mathf.Sin(t*Mathf.PI));
                c.points[i]=Vector3.Lerp(point,strike,lash);
            }
            // Transport the frame along the spine. A fixed world-up frame
            // would flip the mesh twice around each tight loop.
            var up=Vector3.up;
            var previous=inward;
            Quaternion rotation=Quaternion.identity;
            for(int i=0;i<chain.Length;i++)
            {
                if(i+1<chain.Length)
                {
                    var tangent=(c.points[i+1]-c.points[i]).normalized;
                    if(tangent.sqrMagnitude>.5f)
                    {
                        up=Quaternion.FromToRotation(previous,tangent)*up;
                        previous=tangent;
                        rotation=transform.rotation*Quaternion.LookRotation(tangent,up)*c.basis[i];
                    }
                }
                chain[i].SetPositionAndRotation(transform.TransformPoint(c.points[i]),rotation);
            }
        }

        void GrowWall(int side,GameObject model)
        {
            if(!model)return;
            var pos=transform.TransformPoint(side*(width*.5f+.045f),.015f,0);
            // Scale in wall space, retaining the FBX axis conversion and units.
            var roots=new GameObject("Thorn roots").transform;
            roots.SetParent(transform.parent,false);
            roots.SetPositionAndRotation(pos,Quaternion.LookRotation(-side*transform.right));
            float scale=model==ivyA ? .83f : .94f;
            roots.localScale=new Vector3(scale,scale,.79f);
            var ivy=Instantiate(model,roots,false);
            foreach(var col in ivy.GetComponentsInChildren<Collider>())col.enabled=false;
        }

        void Play(AudioClip[] bank,ref int last,Vector3 point,float gain)
        {
            if(bank==null || bank.Length==0)return;
            int index=soundRandom.Next(bank.Length);
            if(index==last)index=(index+1)%bank.Length;
            last=index;
            float pitch=.91f+.14f*(float)soundRandom.NextDouble();
            OneShotAudioPool.Play(bank[index],point,gain,pitch,effects,AudioSpatial.Default);
        }

        float nextSqueeze;
        void Strain(float distanceSquared)
        {
            if(distanceSquared>42)return;
            if(clock>=nextSqueeze)
            {
                foreach(var cane in canes)
                {
                    if(!cane.prize || Mathf.Sin(clock*cane.tempo+cane.phase)<.87f)continue;
                    OneShotAudioPool.Play(Resources.Load<AudioClip>("DungeonAtmosphere/Squeeze"),
                        cane.prize.transform.position,.21f,cane.prize.Weapon?.91f:1.12f,effects,AudioSpatial.Default);
                    nextSqueeze=clock+9+(float)soundRandom.NextDouble()*7;
                    nextStrain=clock+4;
                    return;
                }
            }
            if(clock<nextStrain)return;
            // Creak from the root of a strand extending towards full reach.
            foreach(var cane in canes)
            {
                float phase=clock*cane.tempo+cane.phase;
                if(Mathf.Cos(phase)<.2f || Mathf.Sin(phase)<.42f)continue;
                Play(strains,ref lastStrain,cane.chain[2].position,.14f);
                nextStrain=clock+6+(float)soundRandom.NextDouble()*6;
                return;
            }
        }
        internal int CutMask {get;private set;}
        internal void RestoreCuts(int mask)
        {
            for(int i=canes.Count-1;i>=0;--i)
            {
                var c=canes[i];
                if((mask & c.bit)==0)continue;
                if(c.prize)Destroy(c.prize.gameObject);
                Destroy(c.root.gameObject);
                canes.RemoveAt(i);
                severed++;
            }
            CutMask=mask;
            if(canes.Count==0){gate.enabled=obstacle.enabled=false;enabled=false;}
            else lead=0;
        }

        internal int Remaining=>canes.Count;
        static readonly List<VineBarrier> active = new();
        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        // The flat blocker prevents passage. Its face is a poor hit target for
        // moving tendrils, particularly when a downward swing meets the floor.
        internal static bool TryCut(Vector3 eye, Vector3 aim, float reach, float sweep, Vector3 blow)
        {
            if (active.Count == 0) return false;
            const float shoulderDrop = .53f;
            float radius = Mathf.Clamp(sweep + .09f, .24f, .4f);
            float best = radius * radius;
            VineBarrier selected = null;
            Vector3 point = default;
            int mask = LayerMask.GetMask("Default","NPC","Props","Doors","DoorBarred","Destructible");
            foreach (var vine in active)
            {
                if (!vine.gate || !vine.gate.enabled || vine.gate.bounds.SqrDistance(eye) > (reach+1)*(reach+1))
                    continue;
                foreach (var cane in vine.canes)
                {
                    var bones = cane.chain;
                    for (int j = 3; j < bones.Length - 3; j++)
                    {
                        Vector3 p = bones[j].position;
                        Vector3 delta = p - eye;
                        float along = Vector3.Dot(delta, aim);
                        if (along < .05f) continue;
                        float miss = (delta - aim * along).sqrMagnitude;
                        if (miss >= best) continue;
                        // A low slash pivots from the arm, not the camera.
                        if (delta.y < 0f) delta.y = Mathf.Min(0f, delta.y + shoulderDrop);
                        if (delta.sqrMagnitude > (reach+.18f)*(reach+.18f)) continue;
                        if (Physics.Linecast(eye, p, out var block, mask, QueryTriggerInteraction.Ignore)
                            && block.collider != vine.gate) continue;
                        best = miss;
                        selected = vine;
                        point = p;
                    }
                }
            }
            if (selected) return selected.Chop(point, blow);
            // Retain broad slashes into the barrier between two stems.
            return Physics.Raycast(eye, aim, out var hit, reach, mask, QueryTriggerInteraction.Ignore)
                && hit.collider.TryGetComponent<VineBarrier>(out var barrier)
                && barrier.Chop(hit.point, blow);
        }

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
            CutMask|=c.bit;
            joint=Mathf.Clamp(joint,5,c.chain.Length-8);
            if(c.prize)c.prize.Release(transform,CoopSession.Closest(transform.position,tracker.player));
            var cut=c.chain[joint].position;
            Vector3 across=(c.chain[joint+1].position-c.chain[joint-1].position).normalized;
            var plane=new Plane((across+Vector3.up*.18f).normalized,cut);
            VineCut.Split(c.skin,plane,c.chain,joint,transform.position.y,blow,transform.parent,tracker.player);
            c.root.gameObject.SetActive(false);
            Destroy(c.root.gameObject);
            canes.RemoveAt(selected);
            severed++;
            CreatureWear.Sap(cut,transform.position.y,across);
            foreach(var cane in canes)
            {
                var props=new MaterialPropertyBlock();
                cane.skin.GetPropertyBlock(props);
                props.SetVector("_Wear",new Vector4(7,Mathf.Min(.86f,.33f*severed),0,0));
                cane.skin.SetPropertyBlock(props);
            }
            Play(canes.Count==0?wither:splits,ref lastSplit,cut,.56f);
            nextStrain=clock+4;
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
            var origin=transform.TransformPoint(new Vector3(0,1.16f,Mathf.Sign(p.z)*.29f));
            bool Clear()=>!Physics.Linecast(origin,player.position,cover,QueryTriggerInteraction.Ignore);
            if(!attacking && now>nextAttack && Mathf.Abs(p.z)<2.62f &&
                Mathf.Abs(p.x)<width*.5f && p.y>0 && p.y<2.45f && CreatureSight.Clear(origin,player.position,cover))
            {
                attacking=true;spent=false;attackAt=now;
                lead=(lead+1)%canes.Count;
                if(canes[lead].prize && canes.Count>1)lead=(lead+1)%canes.Count;
                if(canes[lead].prize){attacking=false;nextAttack=now+.9f;}
                if(attacking)
                {
                    aim=p;
                    AmbientDirector.Telegraph(transform.position);
                    Play(coils,ref lastCoil,canes[lead].chain[6].position,.36f);
                    nextStrain=clock+4;
                }
            }
            if(!attacking)Strain(p.sqrMagnitude);
            if(attacking)
            {
                float t=now-attackAt;
                if(t<.39f)aim=p;
                wind=Mathf.SmoothStep(0,1,t/.51f)*(1-Mathf.SmoothStep(0,1,(t-.51f)/.16f));
                reach=Mathf.SmoothStep(0,1,(t-.51f)/.16f)*(1-Mathf.SmoothStep(0,1,(t-.69f)/.45f));
                if(!spent && t>=.665f)
                {
                    spent=true;
                    Play(cracks,ref lastCrack,transform.TransformPoint(aim),.43f);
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
