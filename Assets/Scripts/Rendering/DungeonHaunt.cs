using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    // A single travelling effect for the whole level. No actors, colliders,
    // damage, AI noise events or changes to a door's lock state.
    internal sealed partial class DungeonHaunt : MonoBehaviour
    {
        enum Kind { Wisp, Shade, Seal }
        sealed class Site
        {
            public Kind kind;
            public Vector3 center, across, outward;
            public PhysicsDoor leaf;
            public Quaternion closed;
            public bool crimson;
            public float revisit;
        }

        readonly List<Site> sites = new();
        readonly Collider[] contacts = new Collider[48];
        System.Random random;
        FogSettings settings;
        AmbientDirector ambience;
        AudioSource voice, hum;
        UnityEngine.Audio.AudioMixerGroup passGroup;
        AudioClip veil, wisp, passing, sigil, skull;
        Site current;
        internal bool Playing => current!=null;
        PlayerLoadout loadout;
        Vector3 lastEye;
        bool seen;
        int solid, npc;
        float retry, nextCheck, started, duration, phase, fade;
        bool retreat;
        float Roll() => (float)random.NextDouble();
        static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        internal void Build(DungeonVisualizer dungeon)
        {
            settings = dungeon.fog;
            ambience = dungeon.GetComponent<AmbientDirector>();
            if (ambience)
            {
                veil=Resources.Load<AudioClip>("DungeonAtmosphere/Veil");
                wisp=Resources.Load<AudioClip>("DungeonAtmosphere/Wisp");
                passing=Resources.Load<AudioClip>("DungeonAtmosphere/Passing");
                sigil=Resources.Load<AudioClip>("DungeonAtmosphere/Sigil");
                skull=Resources.Load<AudioClip>("DungeonAtmosphere/Skull");
            }
            var gen = dungeon.Generator;
            random = new System.Random(gen.DecorSalt(73157));
            solid = LayerMask.GetMask("Default","Doors","Props","DoorBarred","Destructible");
            npc = LayerMask.GetMask("NPC");
            var grid = gen.Grid;
            float size = dungeon.cellSize;
            Vector3 Floor(Vector3Int c) => dungeon.transform.position + (c+new Vector3(.5f,0,.5f))*size;
            bool Hall(Vector3Int c) => grid.InBounds(c) && grid[c]==CellType.Hallway;

            foreach (var marker in dungeon.GetComponentsInChildren<DungeonDoorMarker>())
            {
                bool red = marker.name.StartsWith("EvilDoor_",System.StringComparison.Ordinal);
                if (!red && !marker.name.StartsWith("MagicalDoor_",System.StringComparison.Ordinal)) continue;
                var leaf = marker.GetComponentInChildren<PhysicsDoor>();
                if (!leaf) continue;
                Vector3 normal = -marker.direction;
                var center = Floor(marker.hallwayCell)-normal*(size*.5f-(red ? .48f : .34f));
                sites.Add(new Site { kind=Kind.Seal, leaf=leaf, closed=leaf.transform.rotation,
                    center=center+Vector3.up*(red ? 1.65f : 1.28f), outward=normal, crimson=red,
                    across=Vector3.Cross(Vector3.up,normal) });
            }

            foreach (var room in gen.Rooms)
            {
                if (room.Type is RoomType.Merchant or RoomType.Start or RoomType.Kitchen or RoomType.Pantry) continue;
                var b = room.Bounds;
                for (int x=b.xMin;x<b.xMax;x++)
                for (int z=b.zMin;z<b.zMax;z++)
                {
                    var c = new Vector3Int(x,b.yMin,z);
                    if (!room.Contains(c) || room.Holes.Contains(c)) continue;
                    float chance = room.Type is RoomType.Shrine or RoomType.ThroneRoom or RoomType.Reliquary ? .48f : .16f;
                    if (Roll()<chance) sites.Add(new Site { kind=Kind.Wisp, center=Floor(c)+Vector3.up*.72f });
                }
            }
            // Only cross an actual side passage. A right-angle bend receives
            // a wisp instead, so the shadow never heads into a blank wall.
            for (int y=0;y<grid.Height;y++)
            for (int z=0;z<grid.Depth;z++)
            for (int x=0;x<grid.Width;x++)
            {
                var c = new Vector3Int(x,y,z);
                if (!Hall(c)) continue;
                bool l=Hall(c+Vector3Int.left), r=Hall(c+Vector3Int.right);
                bool f=Hall(c+Vector3Int.forward), b=Hall(c+Vector3Int.back);
                if (!(l||r) || !(f||b)) continue;
                if (l && r || f && b)
                    sites.Add(new Site { kind=Kind.Shade, center=Floor(c)+Vector3.up*.86f,
                        across=l && r ? Vector3.right : Vector3.forward });
                else if (Roll()<.5f)
                    sites.Add(new Site { kind=Kind.Wisp, center=Floor(c)+Vector3.up*.68f });
            }
            retry=Time.time+4;
        }

        bool Threat(Vector3 eye)
        {
            int n = Physics.OverlapSphereNonAlloc(eye,10,contacts,npc,QueryTriggerInteraction.Collide);
            for (int i=0;i<n;i++)
            {
                var brain = contacts[i].GetComponentInParent<NpcBrain>();
                if (brain && brain.isActiveAndEnabled && brain.IsAlerted) return true;
                if (contacts[i].TryGetComponent<ShadowSpirit>(out _)) return true;
            }
            return false;
        }

        bool Closed(Site s) => s.leaf && Quaternion.Angle(s.closed,s.leaf.transform.rotation)<6;

        Site Choose(Camera cam)
        {
            var eye=cam.transform.position;
            Site best=null;
            float score=0;
            if (seen && (eye-lastEye).sqrMagnitude<9) return null;
            foreach (var s in sites)
            {
                if (Time.time<s.revisit) continue;
                var delta=s.center-eye;
                float d=delta.sqrMagnitude;
                bool seal=s.kind==Kind.Seal;
                if (d<(seal ? 4 : 14) || d>(seal ? 58 : 115) || Mathf.Abs(delta.y)>2.1f) continue;
                Vector3 dir=delta.normalized;
                float alignment=Vector3.Dot(dir,cam.transform.forward);
                if (alignment<.78f) continue;
                if (seal && (!Closed(s) || Vector3.Dot(s.outward,dir)>-.55f)) continue;
                if (s.kind==Kind.Shade && Mathf.Abs(Vector3.Dot(dir,s.across))>.58f) continue;
                float value = alignment+Roll()*.29f+(seal ? 1 : s.kind==Kind.Shade ? .17f : 0);
                if (value<=score || Physics.Linecast(eye,s.center,solid,QueryTriggerInteraction.Ignore)) continue;
                if (!seal)
                {
                    Vector3 side=s.kind==Kind.Shade ? s.across*1.62f : Vector3.ProjectOnPlane(cam.transform.right,Vector3.up).normalized*1.05f;
                    if (Physics.CheckCapsule(s.center-side,s.center+side,.24f,solid,QueryTriggerInteraction.Ignore)) continue;
                    s.across=side.normalized;
                }
                score=value;
                best=s;
            }
            return best;
        }

        void Begin(Site s,Vector3 eye)
        {
            current=s;
            seen=true;
            lastEye=eye;
            started=Time.time;
            if (s.kind==Kind.Shade) AmbientDirector.Withdraw(s.center,.84f);
            s.revisit=started+105;
            phase=Roll()*6.28f;
            if (s.kind!=Kind.Seal && Roll()<.5f) s.across=-s.across;
            duration=s.kind switch { Kind.Shade=>1.94f, Kind.Wisp=>4.85f, _=>3.8f };
            fade=1;
            retreat=false;
            if (!mesh) CreateEffect();
            if (voice && ambience && ambience.isActiveAndEnabled && ambience.spectralVolume>0)
            {
                voice.clip=s.kind switch { Kind.Shade=>passing, Kind.Wisp=>wisp, _=>s.crimson ? skull : sigil };
                if (!voice.clip) return;
                // Keep the crossing itself audible while Withdraw hushes the surroundings.
                AudioBus.Assign(voice,s.kind==Kind.Shade && passGroup ? passGroup : ambience.oneShotGroup);
                voice.transform.position=s.center;
                voice.pitch=Mathf.Clamp(voice.clip.length/duration,.94f,1.12f);
                AudioOcclusion.Manager.Begin(voice,0,AudioOcclusion.Sample(s.center));
                ambience.ReserveSighting(duration);
                voice.Play();
                if (s.kind==Kind.Seal && veil)
                {
                    hum.clip=veil;
                    hum.pitch=.82f;
                    AudioOcclusion.Manager.Begin(hum,0,AudioOcclusion.Sample(s.center));
                    hum.Play();
                }
            }
        }

        void LateUpdate()
        {
            if (settings==null || settings.hauntStrength<=0) { Stop(); return; }
            if (current==null && Time.time<retry) return;
            var cam=Camera.main;
            if (!cam) { Stop(); return; }
            var eye=cam.transform.position;
            if (Time.time>=nextCheck)
            {
                nextCheck=Time.time+.24f;
                if (!loadout) loadout=cam.GetComponentInParent<PlayerLoadout>();
                var melee=loadout ? loadout.melee : null;
                if ((melee && melee.isActiveAndEnabled && (melee.IsSwinging || melee.IsBashing || melee.IsCharging)) || Threat(eye))
                {
                    retry=Time.time+5;
                    retreat=true;
                }
                else if (current==null && (!ambience || !ambience.DistantPlaying))
                {
                    var site=Choose(cam);
                    if (site==null) retry=Time.time+.52f;
                    else Begin(site,eye);
                }
            }
            if (current==null) return;
            float t=(Time.time-started)/duration;
            if (current.kind==Kind.Seal && !Closed(current)) retreat=true;
            if (retreat) fade=Mathf.MoveTowards(fade,0,Time.deltaTime*4);
            if (t>=1 || fade<=0) { Stop(); return; }
            float distance=Vector3.Distance(eye,current.center);
            float near=current.kind==Kind.Seal ? .72f : 1.55f;
            float strength=settings.hauntStrength*fade*Ease(near,near+1,distance)*(1-Ease(11,16,distance));
            Draw(cam,t,strength*Ease(0,.17f,t)*(1-Ease(.73f,1,t)));
            if (voice && (voice.isPlaying || (hum && hum.isPlaying)) && ambience)
            {
                float envelope=Ease(0,.05f,t)*(1-Ease(.86f,1,t))*fade;
                float trim=current.crimson ? .64f : 1f;
                if (current.kind==Kind.Seal)
                {
                    float approach=1-Ease(1.2f,9,distance);
                    hum.pitch=Mathf.Lerp(.78f,1.14f,approach);
                    AudioOcclusion.SetBaseVolume(hum,ambience.spectralVolume*ambience.oneShotVolume*envelope*(.28f+.71f*approach));
                    trim*=.62f+.52f*approach;
                }
                AudioOcclusion.SetBaseVolume(voice,ambience.spectralVolume*ambience.oneShotVolume*envelope*trim);
            }
        }

        void Stop()
        {
            if (current==null) return;
            current=null;
            retry=Time.time+15+Roll()*17;
            if (display) display.enabled=false;
            if (glow) glow.enabled=false;
            if (voice) voice.Stop();
            if (hum) hum.Stop();
        }

        void OnDisable() => Stop();
        void OnDestroy()
        {
            if (voice) AudioOcclusion.Unregister(voice);
            if (hum) AudioOcclusion.Unregister(hum);
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }

        Mesh mesh;
        MeshRenderer display;
        Material material;
        Light glow;
        readonly List<Vector3> vertices=new(768);
        readonly List<Color> colors=new(768);
        readonly List<Vector2> coords=new(768);
        readonly List<int> triangles=new(1152);

        Vector3 shadeX,shadeY;
        System.Action<Vector3,float,float,float> shadeTrace;
        internal static void Silhouette(Vector3 shoulder,Vector3 side,Vector3 up,float phase,float time,float amount,
            System.Action<Vector3,float,float,float> trace)
        {
            trace(shoulder+side*.07f+up*.285f,.205f,.25f,.86f*amount);
            trace(shoulder,.48f,.31f,.66f*amount);
            for(int j=0;j<36;j++)
            {
                float u=j/36f;
                var p=shoulder-up*(1.22f*u)-side*(.47f*u+.055f*Mathf.Sin(phase+u*7+time*4));
                float r=.37f+.085f*u;
                trace(p,r,.24f,.27f*(1-u*.65f)*amount);
                p-=side*(.14f+.63f*u*(.5f+.5f*Mathf.Sin(j*.47f+time)));
                trace(p,.39f,.17f,.115f*amount*(1-u));
            }
        }

        void CreateEffect()
        {
            shadeTrace=(p,w,h,a)=>Trace(p,shadeX*w,shadeY*h,Color.black,0,a);
            var go=new GameObject("Spectral traces");
            go.transform.SetParent(transform,true);
            mesh=new Mesh {name="Spectral traces"};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            display=go.AddComponent<MeshRenderer>();
            material=new Material(Resources.Load<Shader>("SpectralTrace"));
            display.sharedMaterial=material;
            display.shadowCastingMode=ShadowCastingMode.Off;
            display.receiveShadows=false;
            display.allowOcclusionWhenDynamic=false;
            display.lightProbeUsage=LightProbeUsage.Off;
            display.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            var lamp=new GameObject("Spectral reflection");
            lamp.transform.SetParent(transform,false);
            glow=lamp.AddComponent<Light>();
            PlayerExposure.Register(glow);
            glow.type=LightType.Point;
            glow.shadows=LightShadows.None;
            glow.range=1.85f;
            glow.cullingMask=solid;
            glow.enabled=false;
            if (ambience)
            {
                var sound=new GameObject("Spectral voice");
                sound.transform.SetParent(transform,false);
                voice=sound.AddComponent<AudioSource>();
                voice.playOnAwake=false;
                voice.dopplerLevel=0;
                voice.priority=155;
                var spatial=AudioSpatial.Default;
                spatial.rolloff=AudioRolloffMode.Linear;
                spatial.minDistance=2;
                spatial.maxDistance=14;
                spatial.spread=38;
                spatial.ApplyTo(voice);
                AudioBus.Route(voice,ambience.oneShotGroup);
                if(ambience.oneShotGroup)
                {
                    var groups=ambience.oneShotGroup.audioMixer.FindMatchingGroups("Voice");
                    if(groups.Length>0)passGroup=groups[0];
                }
                AudioOcclusion.Register(voice,0);
                hum=sound.AddComponent<AudioSource>();
                hum.playOnAwake=false;
                hum.dopplerLevel=0;
                hum.priority=172;
                spatial.ApplyTo(hum);
                AudioBus.Route(hum,ambience.oneShotGroup);
                AudioOcclusion.Register(hum,0);
            }
        }

        // RGB is emitted light. Alpha independently absorbs the background.
        void Trace(Vector3 p,Vector3 x,Vector3 y,Color c,float light,float absorb=0)
        {
            int n=vertices.Count;
            vertices.Add(p-x-y); vertices.Add(p+x-y);
            vertices.Add(p-x+y); vertices.Add(p+x+y);
            coords.Add(new Vector2(-1,-1)); coords.Add(new Vector2(1,-1));
            coords.Add(new Vector2(-1,1)); coords.Add(new Vector2(1,1));
            c*=light;
            c.a=absorb;
            for(int j=0;j<4;j++) colors.Add(c);
            triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            triangles.Add(n+2); triangles.Add(n+1); triangles.Add(n+3);
        }

        // A summoned echo shares the hallway renderer, but its combat actor
        // supplies the flight path. Keep the mesh at world origin like Draw.
        internal static DungeonHaunt Summon(Transform parent)
        {
            var fx=new GameObject("Blood wisp").AddComponent<DungeonHaunt>();
            fx.transform.SetParent(parent,true);
            fx.enabled=false;
            fx.solid=LayerMask.GetMask("Default","Doors","Props","DoorBarred","Destructible");
            fx.CreateEffect();
            fx.duration=1;
            fx.phase=Time.time;
            fx.current=new Site{kind=Kind.Wisp,crimson=true};
            return fx;
        }

        internal void Follow(Vector3 head,Vector3 direction,float age)
        {
            var cam=Camera.main;
            if(!cam)return;
            current.center=head;
            current.across=direction;
            Draw(cam,age,Ease(0,.15f,age));
        }

        void Draw(Camera cam,float t,float amount)
        {
            vertices.Clear(); colors.Clear(); coords.Clear(); triangles.Clear();
            Vector3 x=cam.transform.right, y=cam.transform.up;
            Vector3 center=current.center, side=current.across, up=Vector3.up;
            float time=t*duration;
            glow.enabled=current.kind!=Kind.Shade && amount>.01f;
            if (current.kind==Kind.Wisp)
            {
                bool hostile=current.crimson;
                Color ice=hostile?new Color(1,.025f,.012f):new Color(.15f,.81f,1);
                Vector3 Curl(float u)
                {
                    float a=phase+u*9;
                    if(hostile){
                        float lag=t-u;
                        return center-side*(2.35f*Mathf.Min(lag,t))
                            +lag*(up*Mathf.Sin(a)+Vector3.Cross(side,up)*Mathf.Cos(a));
                    }
                    return center+side*(u*2.1f-1.05f)+up*(.19f*Mathf.Sin(a)+.36f*u*u)
                        +Vector3.Cross(side,up)*(.32f*Mathf.Cos(a*.85f));
                }
                Vector3 head=Curl(t);
                if (voice)
                {
                    voice.transform.position=head;
                    float speed=(head-Curl(t-.015f)).magnitude/(duration*.015f);
                    voice.pitch=.84f+.28f*Ease(.4f,.78f,speed);
                }
                glow.transform.position=head;
                glow.color=hostile?ice:new Color(.27f,.86f,1);
                glow.intensity=amount*(.63f+.14f*Mathf.Sin(time*6));
                Trace(head,x*.55f,y*.49f,ice,.068f*amount);
                Trace(head,x*.15f,y*.18f,ice,.45f*amount);
                Trace(head,x*.047f,y*.075f,Color.white,1.8f*amount);
                for(int j=0;j<52;j++)
                {
                    float u=j/52f;
                    float angle=phase+u*10-time*3.8f;
                    float r=.062f*(1-u)+.015f;
                    var p=Curl(t-u*.33f);
                    Trace(p,x*(.09f+u*.2f),y*(.1f+u*.18f),ice,.014f*amount*(1-u));
                    var thread=p+(.024f+.088f*u)*(up*Mathf.Sin(angle)+x*Mathf.Cos(angle*.73f));
                    Trace(thread,x*r,y*r,ice,.125f*amount*(1-u));
                    Trace(p+up*(.065f*Mathf.Cos(angle*1.4f))+side*.04f,x*(r*.64f),y*(r*.64f),
                        hostile?new Color(1,.105f,.035f):new Color(.38f,.5f,1),.093f*amount*(1-u));
                    if (j%3==0)
                    {
                        var spark=thread+up*(.33f*u*Mathf.Sin(j+time))+side*(.12f*Mathf.Sin(j*7));
                        Trace(spark,x*.014f,y*.021f,ice,.78f*(1-u)*amount);
                    }
                }
            }
            else if (current.kind==Kind.Seal && current.crimson)
            {
                // The upper skull on EvilDoor sits behind the front of its hinges.
                var normal=current.outward;
                Vector3 skull=center+up*.241f-normal*.226f;
                Color ember=new Color(1,.057f,.022f);
                float pulse=Ease(.12f,.52f,t)*(1-Ease(.56f,.77f,t));
                glow.transform.position=skull+normal*.56f;
                glow.color=new Color(1,.19f,.22f);
                glow.intensity=amount*(.16f+.69f*pulse);
                for (int i=-1;i<=1;i+=2)
                {
                    float heat=amount*pulse*(.83f+.17f*Mathf.Sin(13*time+i));
                    Vector3 socket=skull+side*(i*.058f);
                    Trace(socket,x*.126f,y*.105f,ember,.29f*heat);
                    Trace(socket,x*.041f,y*.035f,ember,1.72f*heat);
                    Trace(socket,x*.012f,y*.015f,new Color(1,.57f,.3f),1.3f*heat);
                    for(int j=0;j<24;j++)
                    {
                        float u=Mathf.Repeat(j*.38197f+time*(.37f+.1f*Mathf.Sin(j*7)),1);
                        float curl=Mathf.Sin(j*1.3f+time*3+u*6);
                        var p=socket+up*(u*(.37f+.14f*Mathf.Cos(j)))
                            +side*(u*(.15f*curl+i*.18f))+normal*(.061f+u*.3f);
                        float f=amount*Mathf.Sin(u*3.14f)*(.25f+.68f*pulse);
                        Trace(p,x*.078f,y*.11f,ember,.042f*f);
                        Trace(p,x*.009f,y*.018f,ember,1.5f*f);
                    }
                }
            }
            else if (current.kind==Kind.Seal)
            {
                Color tint=new Color(.56f,.21f,1);
                var normal=current.outward;
                float pulse=Ease(.19f,.53f,t)*(1-Ease(.53f,.85f,t));
                glow.transform.position=center+normal*.38f;
                glow.color=new Color(.77f,.4f,1);
                glow.intensity=amount*(.19f+.78f*pulse);
                Trace(center,x*.66f,y*.66f,tint,amount*(.065f+.095f*pulse));
                Trace(center,x*.12f,y*.12f,tint,.68f*amount*pulse);
                for(int j=0;j<54;j++)
                {
                    float u=Mathf.Repeat(t*1.45f+j*.618034f,1);
                    float angle=phase+j*2.4f+.42f*Mathf.Sin(j*3.3f)+time*.7f+u*1.6f;
                    var radial=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    float r=.07f+.62f*(1-u)*(1-pulse*.36f);
                    var p=center+radial*r+normal*(.14f*Mathf.Sin(u*3.14f));
                    float f=amount*Mathf.Sin(u*3.14f)*(.42f+.48f*pulse);
                    Trace(p,x*.09f,y*.09f,tint,f*.086f);
                    Trace(p,x*.015f,y*.024f,tint,f*1.9f);
                }
            }
            else
            {
                // Cross the opening in a single sweep. The hem trails the
                // shoulders and shreds into separate curls of soot.
                float travel=(t-.5f)*3.95f;
                var shoulder=center+side*travel+up*(.32f+.048f*Mathf.Sin(t*9));
                if (voice) voice.transform.position=shoulder;
                shadeX=x;shadeY=y;
                Silhouette(shoulder,side,up,phase,time,amount,shadeTrace);
            }
            Present(amount);
        }

        // A wave of light passes through the nave, leaving rising sparks in its wake.
        internal void Absolution(Transform nave,Vector3 altar,float t,float radius,List<Vector3> fallen)
        {
            var cam=Camera.main;
            if(!cam)return;
            vertices.Clear();colors.Clear();coords.Clear();triangles.Clear();
            var x=cam.transform.right;
            var y=cam.transform.up;
            var up=Vector3.up;
            var gold=new Color(1,.61f,.19f);
            var dawn=new Color(.42f,.93f,1);
            float flash=Ease(0,.38f,t)*(1-Ease(.41f,1.54f,t));
            float power=Ease(0,.34f,t)*(1-Ease(2.32f,2.9f,t));
            glow.enabled=true;
            glow.transform.position=nave.TransformPoint(altar+up*2-Vector3.forward);
            glow.color=gold;
            glow.range=10;
            glow.intensity=flash*37;
            var sun=nave.TransformPoint(altar+up*2.1f);
            Trace(sun,x*3,y*3,gold,flash*.72f);
            Trace(sun,x*1.15f,y*1.15f,Color.white,flash*1.45f);
            for(int i=0;i<480;i++){
                float a=i*(2*Mathf.PI/480);
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var p=altar+radial*radius;
                if(Mathf.Abs(p.x-3)>7.5f || p.z>70.5f || p.z<46.5f)continue;
                float ripple=.16f*Mathf.Sin(6*a-t*7);
                var foot=nave.TransformPoint(p+up*(.48f+ripple));
                float width=.085f+.015f*radius;
                float f=power*Mathf.Min(1,radius*.27f);
                Trace(foot,x*width,y*.16f,gold,f*1.2f);
                Trace(foot+up*.87f,x*(width*1.8f),y*2.1f,dawn,.089f*f);
            }
            void Motes(Vector3 p,float u,float a,float spread)
            {
                float f=Mathf.Sin(Mathf.PI*u);
                var pos=p+new Vector3(Mathf.Cos(a+u*2)*spread,3.6f*u,Mathf.Sin(a+u*2)*spread);
                Trace(pos,x*.15f,y*.24f,gold,.15f*f);
                Trace(pos,x*.023f,y*.058f,Color.Lerp(gold,Color.white,u),f*2.6f);
            }
            for(int i=0;i<600;i++){
                float a=i*2.4f;
                float r=18*Mathf.Repeat(i*.3917f,1);
                float u=(radius-r)/8;
                if(u<=0 || u>=1)continue;
                var p=altar+new Vector3(Mathf.Sin(a)*r,.21f,Mathf.Cos(a)*r);
                if(Mathf.Abs(p.x-3)<7.45f && p.z<70.4f)Motes(nave.TransformPoint(p),u,a,.29f);
            }
            foreach(var p in fallen){
                float age=(radius-Vector3.Distance(altar,nave.InverseTransformPoint(p)))/10;
                if(age<0 || age>1.5f)continue;
                Trace(p,x*1.95f,y*1.3f,gold,Ease(0,.35f,age)*(1-Ease(.42f,.91f,age)));
                for(int i=0;i<95;i++){
                    float u=age-i*.005f;
                    if(u>0 && u<1)Motes(p,u,i*2.4f,.11f+.009f*i);
                }
            }
            Present(power);
        }

        void Present(float amount)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,coords);
            mesh.SetTriangles(triangles,0);
            display.enabled=amount>.001f;
        }
    }
}
