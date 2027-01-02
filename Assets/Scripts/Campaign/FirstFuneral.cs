using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed class FirstFuneral : MonoBehaviour
    {
        Health hero;
        AudioSource bellSound;
        Transform bell;
        readonly List<Transform> webs=new();
        readonly List<Health> brothers=new();
        int spiders;
        float nextName;
        bool listening,awake,cleansing;
        Material cloth;
        // The player can retreat behind the trigger as far as the collapsed entrance.
        bool crossedThreshold;
        internal bool Hunting=>crossedThreshold && !introducing && hero && !hero.IsDead;
        bool entered;
        internal static string Hint=>!Campaign.Run.naveCleared?"Clear the nave":!Campaign.Run.bellHeard?
            "Ring the bell on the second left pillar":"Silence the three Brothers";
        sealed class Toll : MonoBehaviour,IInteractable
        {
            internal FirstFuneral owner;
            public string Prompt=>Campaign.Run.bellHeard?"The bell is silent":owner.introducing?"Listen to the boy":Hint;
            public void Interact(Transform actor)=>owner.Interact(actor);
        }
        bool introducing;
        internal static FirstFuneral Prepare(CampaignWing wing,GameObject player)
        {
            var root=new GameObject("First funeral"){layer=LayerMask.NameToLayer("Props")};
            root.transform.SetParent(wing.transform,false);
            var encounter=root.AddComponent<FirstFuneral>();
            encounter.hero=player.GetComponent<Health>();
            encounter.SetUp(root);
            return encounter;
        }
        void SetUp(GameObject root)
        {
            var bell=Instantiate(Resources.Load<GameObject>("Memories/FuneralBell"),root.transform,false);
            bell.transform.localScale*=.60f;
            this.bell=new GameObject("Funeral bell pivot").transform;
            this.bell.SetParent(root.transform,false);
            bell.transform.SetParent(this.bell,false);
            bell.transform.localPosition=Vector3.down*.143f;
            var mount=new Vector3(-.04f,0,55.22f);
            this.bell.SetLocalPositionAndRotation(mount+1.887f*Vector3.up,Quaternion.Euler(0,180,0));
            // A closed shackle in the YZ plane threads the hook along its X tangent.
            var shackle=this.bell.gameObject.AddComponent<MeshFilter>();
            shackle.sharedMesh=Loop();
            this.bell.gameObject.AddComponent<MeshRenderer>().sharedMaterial=bell.GetComponent<MeshRenderer>().sharedMaterial;
            var crane=Resources.Load<CampaignKit>("CampaignKit")["CraneHearth"];
            var hook=Instantiate(crane.transform.Find("HearthCrane"),transform,false);
            hook.localRotation=Quaternion.Euler(0,90,0)*hook.localRotation;
            hook.localScale*=.76f;
            hook.localPosition=mount+new Vector3(-.398f,1.74f,0);
            // Seat the crane wall plate into the twisted west pier at (-1.5,55.5).
            var socket=GameObject.CreatePrimitive(PrimitiveType.Cube);
            socket.name="Bell bracket shoe";
            socket.transform.SetParent(transform,false);
            socket.transform.localPosition=mount+new Vector3(-.98f,1.947f,0);
            socket.transform.localScale=new(.28f,.39f,.21f);
            socket.GetComponent<Collider>().enabled=false;
            socket.GetComponent<MeshRenderer>().sharedMaterial=hook.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var target=new GameObject("Funeral bell"){layer=root.layer};
            target.transform.SetParent(transform,false);
            target.AddComponent<Toll>().owner=this;
            var hit=target.AddComponent<BoxCollider>();
            hit.center=mount+Vector3.up*1.5f;hit.size=new(.51f,.64f,.51f);
            void Lamp(Vector3 position,Color tint,float intensity){
                var lamp=new GameObject("Votive light").AddComponent<Light>();
                lamp.transform.SetParent(transform,false);
                lamp.transform.localPosition=position;
                lamp.range=5.3f;lamp.color=tint;lamp.intensity=intensity;
            }
            Lamp(mount+new Vector3(.82f,2.28f,-1.18f),new(1,.56f,.26f),4.3f);
            Lamp(new(4.19f,2.68f,59.63f),new(.47f,.73f,1),4.5f);
            bellSound=bell.AddComponent<AudioSource>();
            bellSound.ignoreListenerPause=true;
            bellSound.spatialBlend=.28f;
            var details=Resources.Load<GameObject>("Memories/OfficeDetails").transform;
            foreach(float x in new[]{-.85f,6.85f})
                foreach(float z in new[]{50f,55f,59f}){
                    var web=Instantiate(details.Find("CornerWeb"),transform,false);
                    web.SetLocalPositionAndRotation(new(x,1.07f,z),Quaternion.Euler(0,x<3?0:180,0));
                    web.localScale*=1.35f;
                    webs.Add(web);
                }
            FurnishNave();
            if(Campaign.Run.brothersDefeated)return;
            if(!Campaign.Run.naveCleared){
                Spider(2.68f,53);
                Spider(3.32f,57);
                Spider(3.47f,51,true);
                Spider(2.56f,55.4f,true);
            }
            var altar=transform.InverseTransformPoint(GetComponentInParent<CampaignWing>().ShrinePoint(new Vector3(0,0,-2.89f)));
            Lamp(altar+new Vector3(.25f,1.96f,.17f),new(.85f,.68f,.47f),2.9f);
            for(int i=0;i<3;i++)Brother(i,altar);
        }
        IEnumerator MissedTom()
        {
            introducing=true;
            yield return new WaitForSeconds(.8f);
            var source=hero.gameObject.AddComponent<AudioSource>();
            foreach(var line in new[]{"Intro","Rest"}){
                source.clip=Resources.Load<AudioClip>("Moss/Tom/"+line);
                source.Play();
                PlayerMessage.Show(line=="Intro"?"Tom   ·   Have you seen my sister? Ada. She’s eight. I’m Tom.":
                    "Tom   ·   She knocks on the wall when she’s scared.");
                yield return new WaitForSeconds(source.clip.length+.35f);
                if(!hero || hero.IsDead)yield break;
            }
            Destroy(source);
            MossStory.Record(Campaign.Run,StoryBeat.MetTom);
            introducing=false;
        }
        Mesh link;
        Mesh Loop()
        {
            const int around=32,tube=8;
            var vertices=new Vector3[around*tube];
            var indices=new int[vertices.Length*6];
            for(int i=0;i<around;i++)for(int j=0;j<tube;j++){
                float angle=2*PI*i/around,cross=2*PI*j/tube;
                float r=.074f+.012f*Cos(cross);
                int k=i*tube+j,n=(k+tube)%vertices.Length,b=i*tube+(j+1)%tube,c=(b+tube)%vertices.Length;
                vertices[k]=new(.012f*Sin(cross),r*Cos(angle)-.064f,r*Sin(angle));
                int t=k*6;
                indices[t]=indices[t+3]=k;indices[t+1]=n;indices[t+2]=indices[t+4]=c;indices[t+5]=b;
            }
            link=new Mesh{name="Bronze suspension ring",vertices=vertices,triangles=indices};
            link.RecalculateNormals();
            return link;
        }
        void OnDestroy(){if(cloth)Destroy(cloth);if(link)Destroy(link);}
        public void Interact(Transform actor)
        {
            if(!hero || hero.IsDead || introducing || listening || Campaign.Run.bellHeard || actor.root!=hero.transform.root)return;
            if(!Campaign.Run.naveCleared){PlayerMessage.Show(Hint);return;}
            if(!MemorySession.Funeral(hero.gameObject,transform))return;
            listening=true;
            StartCoroutine(Return());
        }
        IEnumerator Return()
        {
            var rest=bell.localRotation;
            for(float t=0;MemorySession.Playing;t+=Time.unscaledDeltaTime){
                bell.localRotation=rest*Quaternion.Euler(21*Sin(t*5)*Exp(-t),0,0);
                yield return null;
            }
            bell.localRotation=rest;
            Campaign.Run.bellHeard=true;
            Campaign.Save();
            PlayerMessage.Show("From beneath the altar   ·   Brother?");
            bellSound.pitch=.88f;
            bellSound.PlayOneShot(Resources.Load<AudioClip>("Memories/BrotherBelow"),.68f);
            yield return new WaitForSeconds(2.6f);
            listening=false;
        }
        void Update()
        {
            if(!Campaign.Active || !hero || hero.IsDead || listening || awake || !Campaign.Run.arrived)return;
            if(!crossedThreshold && transform.InverseTransformPoint(hero.transform.position).z>48)crossedThreshold=true;
            if(!entered){
                entered=true;
                if(!Campaign.Run.Saw(StoryBeat.MetTom) && !Campaign.Run.bellHeard)StartCoroutine(MissedTom());
            }
            if(Campaign.Run.bellHeard && !Campaign.Run.brothersDefeated && transform.InverseTransformPoint(hero.transform.position).z>52){
                awake=true;
                StartCoroutine(AnswerBell());
                StartCoroutine(Possession());
                foreach(var hp in brothers)hp.damageLocked=false;
            }
        }
        IEnumerator AnswerBell()
        {
            var rest=bell.localRotation;
            bellSound.pitch=.84f;
            bellSound.PlayOneShot(Resources.Load<AudioClip>("Memories/NaveToll"),.72f);
            for(float t=0;t<3;t+=Time.deltaTime){
                bell.localRotation=rest*Quaternion.Euler(26*Sin(t*5)*Exp(-1.25f*t),0,0);
                yield return null;
            }
            bell.localRotation=rest;
        }
        IEnumerator Possession()
        {
            var lamps=new List<(Light lamp,Color color)>();
            foreach(var lamp in GetComponentInParent<CampaignWing>().GetComponentsInChildren<Light>())
                if(Vector3.Distance(lamp.transform.position,bell.position)<19)lamps.Add((lamp,lamp.color));
            var wisps=new DungeonHaunt[brothers.Count];
            for(int i=0;i<wisps.Length;i++)wisps[i]=DungeonHaunt.Summon(transform);
            // The bell is deliberately pitched down. Keep the impacts on the animation clock.
            var rush=brothers[1].gameObject.AddComponent<AudioSource>();
            rush.spatialBlend=.48f;
            rush.minDistance=4;
            rush.dopplerLevel=0;
            rush.PlayOneShot(Resources.Load<AudioClip>("Memories/Possession"),.87f);
            try{
                for(float t=0;t<3.7f && hero && !hero.IsDead;t+=Time.deltaTime){
                    float dark=SmoothStep(0,1,t/.81f)*(1-SmoothStep(0,1,(t-2.49f)/1.21f));
                    foreach(var pair in lamps)if(pair.lamp)pair.lamp.color=pair.color*(1-.93f*dark);
                    for(int i=0;i<wisps.Length;i++){
                        float age=t-i*.16f;
                        if(!wisps[i] || age<0)continue;
                        if(!brothers[i] || brothers[i].IsDead || age>=DungeonHaunt.Settle){
                            Destroy(wisps[i].gameObject);
                            continue;
                        }
                        wisps[i].Possess(brothers[i].transform,age,1,i);
                    }
                    yield return null;
                }
            }finally{
                foreach(var pair in lamps)if(pair.lamp)pair.lamp.color=pair.color;
                foreach(var wisp in wisps)if(wisp)Destroy(wisp.gameObject);
            }
        }
        Health Enemy(string title,Vector3 p,float height,float radius,float life)
        {
            var go=new GameObject(title){layer=LayerMask.NameToLayer("NPC")};
            go.SetActive(false);
            go.transform.SetParent(transform,false);
            go.transform.SetLocalPositionAndRotation(p,Quaternion.Euler(0,180,0));
            go.AddComponent<FactionMember>().faction=Faction.Dungeon;
            var hit=go.AddComponent<CapsuleCollider>();
            hit.radius=radius;hit.height=height;hit.center=Vector3.up*(height/2);
            var hp=go.AddComponent<Health>();
            hp.max=life;
            hp.OnDied+=_=>hit.enabled=false;
            go.SetActive(true);
            return hp;
        }
        void Strike(Health source,float amount)
        {
            var delta=hero.transform.position-source.transform.position;
            hero.TakeDamage(new DamageInfo{type=DamageType.Melee,amount=amount,point=hero.transform.position+Vector3.up,
                direction=delta.normalized,instigator=source.gameObject,poiseDamage=amount,impulse=.75f});
        }
        void FurnishNave()
        {
            // A belt holds three. Leave a fourth dose for a badly wounded arrival.
            if(!Campaign.Run.collapsed){
                var flask=Resources.Load<GameObject>("CombatProps/HealingFlask");
                foreach(var shelf in GetComponentInParent<CampaignWing>().potionShelves)
                foreach(float offset in new[]{-.29f,.29f}){
                    var bottle=Instantiate(flask,transform,false);
                    bottle.transform.localPosition=shelf+Vector3.forward*offset;
                }
            }
            var sac=Resources.Load<GameObject>("Memories/NaveEgg");
            foreach(var p in new Vector3[]{
                new(1.47f,0,49.35f),new(4.77f,0,49.57f),new(4.85f,0,53.7f),new(-.67f,0,56.8f),
                new(6.69f,0,58.6f),new(1.26f,0,58.36f),new(4.77f,0,60.1f),
                new(-1.96f,0,61.1f),new(7.83f,0,51.7f)}){
                var egg=Instantiate(sac,transform,false);
                egg.transform.localRotation=Quaternion.Euler(0,p.z*83,0);
                var mesh=egg.GetComponentInChildren<MeshFilter>();
                var bounds=mesh.sharedMesh.GetSubMesh(0).bounds;
                float height=Abs(mesh.transform.localScale.z)*bounds.size.z;
                egg.transform.localScale*= (.81f+.12f*Sin(p.z*3))/height;
                var foot=mesh.transform.TransformPoint(bounds.center-Vector3.forward*bounds.extents.z);
                egg.transform.position+=transform.TransformPoint(p)-foot;
                SpiderEgg.Attach(mesh.gameObject,default,false);
                webs.Add(egg.transform);
            }
        }

        void Spider(float x,float z,bool hang=false)
        {
            var hp=DungeonRat.ChapelSpider(this,new Vector3(x,0,z),hang,++spiders);
            hp.OnDied+=_=>{
                if(--spiders!=0)return;
                Campaign.Run.naveCleared=true;Campaign.Save();
                PlayerMessage.Show(Hint);
            };
        }

        void Brother(int i,Vector3 altar)
        {
            var station=altar+new Vector3((i-1)*1.51f,0,i==1?-.98f:0);
            var hp=Enemy("Brother "+(i+1),station,1.78f,.33f,20);
            hp.transform.localRotation=Quaternion.LookRotation(altar-station);
            hp.damageLocked=true;
            brothers.Add(hp);
            // Keep the authored joint chain, without shrine AI or loot.
            var source=Resources.Load<GameObject>("ShrineSkeleton").transform;
            var bones=new Dictionary<Transform,Transform>();
            var rig=new Dictionary<string,Transform>();
            void Map(Transform from,Transform t){
                bones[from]=t;
                if(from.name.StartsWith("mixamorig:"))rig[from.name.Substring(10)]=t;
                for(int j=0;j<from.childCount;j++)Map(from.GetChild(j),t.GetChild(j));
            }
            Transform Copy(Transform from,Transform parent){
                if(from.name=="mixamorig:Hips"){
                    var hips=Instantiate(from,parent,false);
                    hips.name=from.name;
                    Map(from,hips);
                    return hips;
                }
                var t=new GameObject(from.name).transform;
                t.SetParent(parent,false);
                t.SetLocalPositionAndRotation(from.localPosition,from.localRotation);
                t.localScale=from.localScale;
                bones[from]=t;
                if(t.name.StartsWith("mixamorig:"))rig[t.name.Substring(10)]=t;
                foreach(Transform child in from)Copy(child,t);
                return t;
            }
            var body=Copy(source,hp.transform);
            body.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            foreach(var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                if(!skin.enabled || !skin.sharedMesh)continue;
                var copy=bones[skin.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh=skin.sharedMesh;
                if(!cloth){
                    cloth=new Material(skin.sharedMaterial);
                    cloth.SetColor("_HabitDye",new Color(.34f,.69f,1.48f,1));
                }
                copy.sharedMaterial=cloth;
                copy.bones=System.Array.ConvertAll(skin.bones,b=>b?bones[b]:null);
                if(skin.rootBone)copy.rootBone=bones[skin.rootBone];
                copy.updateWhenOffscreen=true;
            }
            body.localScale*=1.6f/hp.transform.InverseTransformPoint(rig["Head"].position).y;
            var parts=body.GetComponentsInChildren<Rigidbody>();
            foreach(var part in parts){
                part.isKinematic=true;
                part.detectCollisions=false;
                part.solverIterations=16;
                part.solverVelocityIterations=5;
            }
            var original=source.GetComponent<Animator>();
            var animator=body.gameObject.AddComponent<Animator>();
            animator.avatar=original.avatar;
            animator.applyRootMotion=false;
            animator.runtimeAnimatorController=original.runtimeAnimatorController;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            animator.speed=0;
            animator.Update(0);
            var pose=body.gameObject.AddComponent<BrotherPose>();
            pose.rig=rig;
            hp.OnDied+=hit=>{
                pose.Silence();
                var chest=rig["Spine2"].position;
                StartCoroutine(Expel(chest,hit.direction,i));
                pose.enabled=false;
                animator.enabled=false;
                StartCoroutine(Fall(parts,hit));
                if(brothers.Exists(b=>b && !b.IsDead))return;
                Campaign.Run.brothersDefeated=true;Campaign.Save();
                PlayerMessage.Show("Bind at the altar");
            };
            StartCoroutine(Watch(hp,body,rig,i,animator,pose));
        }
        // Descend in three lanes before spreading out between casts.
        float Advance(Transform actor,int index,float age,bool casting)
        {
            var p=actor.localPosition;
            var target=transform.InverseTransformPoint(hero.transform.position);
            var delta=target-p;delta.y=0;
            if(delta.sqrMagnitude>.01f)
                actor.localRotation=Quaternion.RotateTowards(actor.localRotation,Quaternion.LookRotation(delta),Time.deltaTime*172);
            if(casting)return 0;
            float lane=index-1;
            var dest=target;
            if(p.z>62.12f){
                dest=new(3+lane*1.51f,0,61.96f);
            }else{
                // Seek a firing position, then sidestep between chants.
                dest.x=3+lane*1.29f+.56f*Sin(age*1.24f+index*2);
                dest.z=Clamp(target.z+3.3f+.83f*index,49.12f,62.1f);
                if(target.z>60)dest.z=60.7f+.92f*Cos(age+index*2);
                if(p.z<60 || dest.z<60)dest.x=3+lane*.57f;
                if(p.z>=60 && dest.z<60 && Abs(p.x-3)>.61f)dest.z=60.17f;
            }
            dest.y=p.y;
            var next=Vector3.MoveTowards(p,dest,Time.deltaTime*1.28f);
            foreach(var other in brothers){
                if(!other || other.IsDead || other.transform==actor)continue;
                var away=next-other.transform.localPosition;away.y=0;
                if(away.magnitude<.71f)next+=away.normalized*(.71f-away.magnitude);
            }
            if((next-target).sqrMagnitude<.68f*.68f){
                var away=next-target;away.y=0;
                next+=away.normalized*(.68f-away.magnitude);
            }
            // Keep separation from pushing the pair off the narrow top course.
            if(next.z>62.85f)next.x=Clamp(next.x,1.47f,4.53f);
            if(next.z<60)next.x=Clamp(next.x,2.4f,3.6f);
            if(index==1)next.z=Min(next.z,63.03f);
            else if(next.z>63.03f)next.x=3+lane*1.51f;
            next.y=.18f*(InverseLerp(62.45f,62.69f,next.z)+InverseLerp(62.8f,63.04f,next.z));
            actor.localPosition=next;
            return (next-p).magnitude;
        }

        IEnumerator Expel(Vector3 chest,Vector3 blow,int index)
        {
            var spirit=DungeonHaunt.Summon(transform);
            spirit.name="Expelled spirit";
            var spatial=AudioSpatial.Default;
            spatial.minDistance=3.2f;
            OneShotAudioPool.Play(Resources.Load<AudioClip>("Memories/BrotherRelease"),chest,.79f,.94f+.06f*index,null,spatial);
            for(float t=0;t<1.36f;t+=Time.deltaTime){
                spirit.Burst(chest,blow.normalized,t,index);
                yield return null;
            }
            Destroy(spirit.gameObject);
        }

        sealed class BrotherPose : MonoBehaviour
        {
            internal Dictionary<string,Transform> rig;
            internal float rise,phase;
            internal AudioSource caller,chant;
            internal string caption;
            internal void Silence(){
                caller.Stop();
                chant.Stop();
                PlayerMessage.Withdraw(caption);
            }
            SkeletonBodyLanguage.Impact impact;
            float struck=-10;
            internal bool Staggered=>Time.time-struck<(impact.heavy?.26f:.16f);
            internal void React(DamageInfo hit){
                impact.Set(transform,hit,1);
                struck=Time.time;
            }
            internal readonly List<(Transform joint,Quaternion kneel)> folded=new();
            void LateUpdate()
            {
                if(rise<1)foreach(var pair in folded)
                    pair.joint.localRotation=Quaternion.Slerp(pair.kneel,pair.joint.localRotation,rise);
                if(phase>0)SkeletonBodyLanguage.CastPose(transform.rotation,
                    SmoothStep(0,1,phase*5)*SmoothStep(0,1,(1.22f-phase)*5),phase,true,
                    rig["Spine2"],rig["Head"],rig["LeftArm"],rig["LeftForeArm"],rig["LeftHand"],
                    rig["RightArm"],rig["RightForeArm"],rig["RightHand"]);
                if(Time.time-struck<1)impact.Apply(Time.time-struck,transform.rotation,1,
                    rig["Spine"],rig["Spine2"],rig["Head"],rig["LeftArm"],rig["RightArm"],
                    rig["RightForeArm"],rig["RightHand"],rig["LeftHand"]);
            }
        }

        IEnumerator Watch(Health hp,Transform body,Dictionary<string,Transform> rig,int index,Animator animator,BrotherPose pose)
        {
            void Aim(string joint,string end,Vector3 dir){
                var t=rig[joint];
                t.rotation=Quaternion.FromToRotation(rig[end].position-t.position,body.TransformDirection(dir))*t.rotation;
                pose.folded.Add((t,t.localRotation));
            }
            var caller=pose.caller=rig["Head"].gameObject.AddComponent<AudioSource>();
            pose.caption="Brother   ·   "+names[index]+"…";
            caller.priority=AudioPriority.NearbyWarning;caller.dopplerLevel=0;
            caller.spatialBlend=.6f;caller.minDistance=5;caller.pitch=.93f+.06f*index;
            caller.clip=Resources.Load<AudioClip>("Memories/NaveName"+index);
            var chant=pose.chant=rig["Head"].gameObject.AddComponent<AudioSource>();
            chant.clip=Resources.Load<AudioClip>("DeathRites/Chant"+new[]{"Wake","Raise","Hunger"}[index]);
            chant.spatialBlend=1;chant.minDistance=3;chant.maxDistance=16;chant.rolloffMode=AudioRolloffMode.Linear;
            chant.volume=.24f;chant.dopplerLevel=0;chant.priority=AudioPriority.NearbyWarning;
            AudioBus.Assign(chant,Resources.Load<GameObject>("ShrineSkeleton").GetComponent<CreatureAudio>()?.combatBus);
            float elapsed=0,cast=4.93f+index*3.35f,release=0;
            bool chanting=false,risen=false;
            hp.OnDamaged+=hit=>{
                if(!awake || hp.LastDamage<=0 || hp.Current<=0)return;
                pose.React(hit);
                if(chanting){pose.Silence();chanting=false;}
                release=0;
                cast=Max(cast,elapsed+2.25f);
            };
            var head=rig["Head"];
            pose.folded.Add((head,head.localRotation*Quaternion.Euler(39,0,0)));
            var shape=hp.GetComponent<CapsuleCollider>();
            var thigh=rig["LeftUpLeg"];
            float kneel=hp.transform.InverseTransformPoint(thigh.position).y-
                Vector3.Distance(thigh.position,rig["LeftLeg"].position)*.85f-.11f;
            foreach(var side in sides){
                float sign=side=="Left"?-1:1;
                Aim(side+"UpLeg",side+"Leg",new(.1f*sign,-.85f,.51f));
                Aim(side+"Leg",side+"Foot",new(0,0,-1));
                Aim(side+"Arm",side+"ForeArm",new(.15f*sign,-.86f,.5f));
                Aim(side+"ForeArm",side+"Hand",new(-.57f*sign,.74f,.39f));
            }
            while(hero && !hero.IsDead && hp && !hp.IsDead){
                if(awake)elapsed+=Time.deltaTime;
                float age=elapsed-index*.16f;
                if(awake && !risen && age>=DungeonHaunt.Entry){
                    risen=true;
                    chant.PlayOneShot(Resources.Load<AudioClip>("DeathRites/ChantWake"),index==0?1.1f:.5f);
                }
                float rise=DungeonHaunt.Rise(age);
                float lift=DungeonHaunt.Lift(age);
                if(!chanting && elapsed>=cast-1.87f && Time.time>=nextName &&
                    Vector3.Distance(hero.transform.position,hp.transform.position)<12){
                    nextName=Time.time+3.25f;
                    chanting=true;cast=elapsed+1.87f;
                    chant.Play();
                    caller.Play();
                    PlayerMessage.Show(pose.caption);
                }
                animator.speed=rise;
                pose.rise=rise;
                pose.phase=chanting?Clamp01(1-(cast-elapsed)/1.87f):release>0?1+elapsed-release:0;
                if(pose.phase>1.22f)release=pose.phase=0;
                var before=hp.transform.position;
                if(age>=DungeonHaunt.Settle && !pose.Staggered)Advance(hp.transform,index,elapsed,chanting);
                var velocity=hp.transform.InverseTransformDirection(hp.transform.position-before)/Max(.001f,Time.deltaTime);
                velocity.y=0;
                float speed=Min(1.4f,velocity.magnitude);
                var direction=Vector3.ClampMagnitude(velocity/.25f,1);
                animator.SetFloat("Speed",speed,.12f,Time.deltaTime);
                animator.SetFloat("MotionSpeed",speed>.15f?speed:1);
                animator.SetFloat("VelocityX",direction.x,.12f,Time.deltaTime);
                animator.SetFloat("VelocityZ",direction.z,.12f,Time.deltaTime);
                body.localPosition=Vector3.up*(lift-(1-rise)*kneel);
                shape.height=1.78f-(1-rise)*(kneel+.13f);
                shape.center=Vector3.up*(shape.height*.5f+lift);
                if(chanting && elapsed>=cast){
                    chanting=false;release=elapsed;cast=elapsed+10.05f;
                    StartCoroutine(Wisp(hp));
                }
                yield return null;
            }
        }

        IEnumerator Fall(Rigidbody[] parts,DamageInfo hit)
        {
            // Hand off the last visible pose to the mage's original ragdoll.
            Physics.SyncTransforms();
            var player=hero.GetComponent<CharacterController>();
            var push=Vector3.ProjectOnPlane(hit.direction,Vector3.up).normalized*Clamp(hit.impulse,.55f,2);
            foreach(var part in parts){
                part.detectCollisions=true;
                part.isKinematic=false;
                part.useGravity=true;
                part.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                part.maxDepenetrationVelocity=1.8f;
                part.linearVelocity=push;
                if(player && part.TryGetComponent<Collider>(out var c))Physics.IgnoreCollision(player,c);
            }
            yield return new WaitForSeconds(4);
            foreach(var part in parts){
                part.collisionDetectionMode=CollisionDetectionMode.Discrete;
                part.isKinematic=true;
                part.detectCollisions=false;
            }
        }
        static readonly string[] sides={"Left","Right"};
        static readonly string[] names={"Joan Reed","William Ash","Agnes Vale"};
        IEnumerator Wisp(Health source)
        {
            var soul=Enemy("Hollow voice",source.transform.localPosition+Vector3.up*1.24f,.49f,.24f,1);
            var effect=DungeonHaunt.Summon(transform);
            soul.OnDied+=_=>{if(effect)Destroy(effect.gameObject);};
            var voice=soul.gameObject.AddComponent<AudioSource>();
            voice.spatialBlend=1;voice.minDistance=3;
            voice.PlayOneShot(Resources.Load<AudioClip>("Moss/VeilGather"),.45f);
            for(float t=0;t<6 && hero && !hero.IsDead && soul && !soul.IsDead && !Campaign.Run.brothersDefeated;t+=Time.deltaTime){
                var target=hero.transform.position+Vector3.up*.89f;
                var old=soul.transform.position;
                var next=Vector3.MoveTowards(old,target,Time.deltaTime*2.35f);
                soul.transform.position=next;
                effect.Follow(next+Vector3.up*.21f,(target-old).normalized,t);
                if((target-next).sqrMagnitude<.46f){Strike(soul,9);break;}
                yield return null;
            }
            if(effect)Destroy(effect.gameObject);
            if(soul)Destroy(soul.gameObject);
        }
        internal void Cleanse()
        {
            if(cleansing)return;
            cleansing=true;
            StartCoroutine(Wash());
        }
        IEnumerator Wash()
        {
            var sizes=webs.ConvertAll(web=>web.localScale);
            var altar=transform.InverseTransformPoint(GetComponentInParent<CampaignWing>().Altar);
            altar.y=0;
            var wash=DungeonHaunt.Summon(transform);
            wash.name="Absolution";
            var fallen=new List<Vector3>();
            var remains=new List<Health>();
            foreach(var brother in brothers){
                if(!brother || !brother.IsDead)continue;
                var hips=System.Array.Find(brother.GetComponentsInChildren<Rigidbody>(),b=>b.name.EndsWith("Hips"));
                fallen.Add(hips?hips.position:brother.transform.position);
                remains.Add(brother);
            }
            var dawn=new GameObject("Cleansing wave").AddComponent<Light>();
            dawn.transform.SetParent(transform,false);
            dawn.range=10;dawn.color=new(.5f,.88f,1);
            OneShotAudioPool.Play(Resources.Load<AudioClip>("Moss/VeilDepart"),transform.TransformPoint(altar+Vector3.up),.72f,.89f,null,AudioSpatial.Default);
            for(float t=0;t<2.9f;t+=Time.deltaTime){
                float radius=Max(0,(t-.26f)*10);
                dawn.transform.localPosition=altar+new Vector3(0,2,-radius);
                dawn.intensity=34*Sin(t*PI/2.9f);
                wash.Absolution(transform,altar,t,radius,fallen);
                for(int i=0;i<webs.Count;i++){
                    if(!webs[i])continue;
                    float distance=Vector3.Distance(altar,webs[i].localPosition);
                    webs[i].localScale=sizes[i]*(1-SmoothStep(0,1,(radius-distance)/3));
                }
                for(int i=0;i<remains.Count;i++){
                    if(!remains[i])continue;
                    if(radius>Vector3.Distance(altar,transform.InverseTransformPoint(fallen[i]))+3.7f)
                        Destroy(remains[i].gameObject);
                }
                yield return null;
            }
            foreach(var body in remains)if(body)Destroy(body.gameObject);
            Destroy(wash.gameObject);
            Destroy(dawn.gameObject);
            foreach(var web in webs)if(web)Destroy(web.gameObject);
        }
    }
}

