using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    // Dynamic gauges and combat feedback share one mesh. No raycaster, no post-processing dependency.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlayerVitals : Graphic
    {
        Health hp;
        SpiderAffliction spider;
        int doses;
        float silk;
        PotionBelt belt;
        float recovery;
        CameraKick kick;
        AudioSource sound;
        AudioClip thump, heartbeat;
        AudioClip brace,knuckle;
        MeleeStamina stamina;
        PlayerMana mana;
        float lastMana=-1, manaWarning, manaGlow;
        PlayerMelee weapon;
        float ring, charge=-1, lastStamina=-1;
        bool deflected;
        float health, trail, strength, flash, nextBeat, pulse, nextPunch;
        float hitTime = -10;
        Vector3 attacker;
        Vector2 bearing;
        Transform view;
        PlayerExposure exposure;
        int aperture=-1, ripple;

        public static void Attach(Health owner, Transform camera)
        {
            var root = new GameObject("Player HUD", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(owner.transform, false);
            var overlay = root.GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 5;
            var hud = new GameObject("Vital signs", typeof(RectTransform), typeof(CanvasRenderer), typeof(PlayerVitals))
                .GetComponent<PlayerVitals>();
            root.layer = hud.gameObject.layer = LayerMask.NameToLayer("UI");
            hud.transform.SetParent(root.transform, false);
            hud.rectTransform.anchorMin = Vector2.zero;
            hud.rectTransform.anchorMax = Vector2.one;
            hud.rectTransform.offsetMin = hud.rectTransform.offsetMax = Vector2.zero;
            hud.raycastTarget = false;
            hud.view = camera ? camera : owner.transform;
            hud.hp = owner;
            hud.exposure=owner.GetComponent<PlayerExposure>();
            hud.weapon=owner.GetComponent<PlayerMelee>();
            hud.spider=SpiderAffliction.For(owner);
            hud.stamina=owner.GetComponent<MeleeStamina>();
            hud.mana=owner.GetComponent<PlayerMana>();
            if(hud.stamina)hud.stamina.InVitals=true;
            hud.brace=Resources.Load<AudioClip>("Feedback/Brace");
            hud.knuckle=Resources.Load<AudioClip>("Feedback/Knuckle");
            hud.belt = owner.GetComponent<PotionBelt>();
            hud.kick = owner.GetComponentInChildren<CameraKick>(true);
            hud.health = hud.trail = owner.Health01;
            hud.sound = hud.gameObject.AddComponent<AudioSource>();
            hud.sound.playOnAwake = false;
            hud.sound.spatialBlend = 0;
            hud.sound.priority = 45;
            if (owner.TryGetComponent<PlayerMeleeAudio>(out var audio))
                AudioBus.Route(hud.sound, audio.CombatGroup);
            hud.thump = Pressure(false);
            hud.heartbeat = Pressure(true);
            hud.BuildBadges();
            hud.RefreshBadges();
            owner.OnDamaged += hud.Hurt;
        }

        // Short downward pitch sweep with a soft attack. The second, quieter
        // beat only plays when wounded. Both are generated once per player.
        static AudioClip Pressure(bool heart)
        {
            const int rate = 24000;
            var data = new float[heart ? 9600 : 6000];
            for (int beat = 0; beat < (heart ? 2 : 1); beat++)
            {
                int first = beat * 3700;
                float pitch = heart ? 49 + beat * 15 : 58;
                for (int i = first; i < data.Length; i++)
                {
                    float t = (i - first) / (float)rate;
                    float phase = 2 * Mathf.PI * (pitch*t + (heart ? .6f : 2.1f)*(1-Mathf.Exp(-46*t)));
                    float envelope = Mathf.Min(1,t*500)*Mathf.Exp(-t*(heart ? 32 : 24));
                    data[i] += envelope * (beat == 0 ? .76f : .42f) * (Mathf.Sin(phase)+.32f*Mathf.Sin(phase*1.98f));
                }
            }
            var clip = AudioClip.Create(heart ? "Heartbeat" : "Body impact",data.Length,1,rate,false);
            clip.SetData(data,0);
            return clip;
        }

        void Hurt(DamageInfo hit)
        {
            if (!isActiveAndEnabled || hp.max <= 0) return;
            bool bones=hit.instigator && hit.instigator.GetComponentInParent<SkeletonBodyLanguage>();
            if(hit.instigator && hit.type==DamageType.Melee &&
                hit.instigator.GetComponentInParent<OgreBodyLanguage>() is OgreBodyLanguage brute)
                brute.HookContact(hp.transform.position);
            if(hp.LastOutcome==DamageOutcome.Blocked || hp.LastOutcome==DamageOutcome.Parried)
            {
                deflected=hp.LastOutcome==DamageOutcome.Parried;
                ring=1;
                if(kick)kick.Kick(new Vector3(.85f,.45f,-1.25f),Vector3.back*.018f);
                if(brace && bones && !(hp.TryGetComponent<PlayerMeleeAudio>(out var combat) && combat.PlayedGuard))
                    sound.PlayOneShot(brace,deflected?.32f:.55f);
                SetVerticesDirty();
                return;
            }
            if(hit.amount<=0)return;
            float loss = hit.amount / hp.max;
            if (loss>=.12f) AmbientDirector.Heavy(hp.transform.position);
            float force = Mathf.Sqrt(Mathf.Clamp01(loss / .18f));
            strength = Mathf.Max(flash, force);
            hitTime = Time.time;
            trail = Mathf.Max(trail, Mathf.Min(1, hp.Health01+loss));
            attacker = hit.instigator && hit.instigator != hp.gameObject ?
                hit.instigator.transform.position - hp.transform.position : -hit.direction;
            attacker.y = 0;
            attacker.Normalize();
            bearing = Direction();
            // Coalesce simultaneous impacts and rapid environmental damage.
            if (Time.time < nextPunch) return;
            nextPunch = Time.time + .14f;
            if (kick) kick.Kick(new Vector3(-2.8f*bearing.y-.9f, -2.3f*bearing.x, 2.9f*bearing.x)*force,
                new Vector3(-bearing.x*.02f,.008f,-bearing.y*.034f)*force);
            sound.PlayOneShot(thump,.74f*force);
            if(knuckle && (bones || hit.type==DamageType.Melee))
                sound.PlayOneShot(knuckle,bones ? .72f : .31f*force);
            if(kick && hit.type==DamageType.Melee)kick.Shake(1.45f*force);
        }

        Vector2 Direction()
        {
            var right = Vector3.ProjectOnPlane(view.right,Vector3.up).normalized;
            return new Vector2(Vector3.Dot(right,attacker),Vector3.Dot(Vector3.Cross(right,Vector3.up),attacker));
        }

        // The six illustrated badges share one texture. Lay them out only when
        // the viewport changes, and update text only when quantities change.
        RectTransform badges, heart;
        readonly Text[] shortcuts=new Text[3];
        readonly Text[] amounts=new Text[3];
        readonly int[] shown={-1,-1,-1};
        float badgeScale;

        static float ScaleFor(Rect area) =>
            Mathf.Min(Mathf.Clamp(area.height/875f,.91f,2.4f),area.width/372f);

        RawImage tonicIcon;
        Text tonicCount;
        int shownTime=-1;
        void BuildBadges()
        {
            RectTransform Child(Transform parent,string label,float x,float y,float w,float h)
            {
                var go=new GameObject(label,typeof(RectTransform));
                go.layer=gameObject.layer;
                var tr=(RectTransform)go.transform;
                tr.SetParent(parent,false);
                tr.anchorMin=tr.anchorMax=tr.pivot=Vector2.up;
                tr.anchoredPosition=new Vector2(x,-y);
                tr.sizeDelta=new Vector2(w,h);
                return tr;
            }
            badges=Child(transform,"Insignia",0,0,365,102);
            void Icon(PilgrimIcon id,float x,float y,float size)
            {
                var img=Child(badges,id.ToString(),x-size/2,y-size/2,size,size).gameObject.AddComponent<RawImage>();
                if(id==PilgrimIcon.Heart)
                {
                    heart=img.rectTransform;
                    heart.pivot=Vector2.one*.5f;
                    heart.anchoredPosition=new Vector2(x,-y);
                }
                img.raycastTarget=false;
                img.texture=PilgrimArt.Atlas;
                img.uvRect=PilgrimArt.Region(id);
            }
            for(int i=0;i<3;i++)
            {
                if(i==1 && !stamina || i==2 && !mana)continue;
                Icon((PilgrimIcon)i,34,30+i*26,i==0?34:28);
            }
            if(!belt)return;
            tonicIcon=Child(badges,"Tonic",298,96,26,26).gameObject.AddComponent<RawImage>();
            tonicIcon.raycastTarget=false;
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text Label(string value,float x,float y,int size,Color c)
            {
                var t=Child(badges,"Belt "+value,x,y-12,22,24).gameObject.AddComponent<Text>();
                t.rectTransform.pivot=Vector2.one*.5f;
                t.rectTransform.anchoredPosition=new Vector2(x+11,-y);
                t.font=font;
                t.alignment=TextAnchor.MiddleCenter;
                t.raycastTarget=false;
                t.fontStyle=FontStyle.Bold;
                t.fontSize=size;
                t.text=value;
                t.color=c;
                return t;
            }
            tonicCount=Label("",324,109,17,new Color32(164,239,215,255));
            for(int i=0;i<3;i++)
                Icon(i==0?PilgrimIcon.HealthPotion:i==1?PilgrimIcon.Pick:PilgrimIcon.ManaPotion,311,30+i*26,24);
            for(int i=0;i<3;i++)
            {
                shortcuts[i]=Label(i==0?"H":i==1?"E":"J",276,30+i*26,14,new Color32(255,216,149,255));
                amounts[i]=Label("",324,30+i*26,17,Color.white);
            }
        }

        void RefreshBadges()
        {
            float s=ScaleFor(rectTransform.rect);
            if(s!=badgeScale)
            {
                badges.localScale=Vector3.one*s;
                badgeScale=s;
                // Render text at native pixel size even on a high-DPI display.
                void Fit(Text t,int size)
                {
                    if(!t || s<=0)return;
                    t.fontSize=Mathf.RoundToInt(size*s);
                    t.rectTransform.sizeDelta=new Vector2(22,24)*s;
                    t.rectTransform.localScale=Vector3.one/s;
                }
                for(int i=0;i<3;i++)
                {
                    Fit(shortcuts[i],15);
                    Fit(amounts[i],18);
                }
                Fit(tonicCount,17);
                tonicCount.rectTransform.sizeDelta=new Vector2(64,24)*s;
                tonicCount.alignment=TextAnchor.MiddleLeft;
                tonicCount.rectTransform.anchoredPosition=new Vector2(359,-109);
            }
            if(!belt)return;
            var active=Campaign.Active?Alchemy.Find(Campaign.Run.tonic):null;
            tonicCount.enabled=tonicIcon.enabled=active!=null;
            if(active!=null)
            {
                tonicIcon.texture=PilgrimArt.Sheet(active.icon);
                tonicIcon.uvRect=PilgrimArt.Region(active.icon);
                int remaining=active.Timed?Mathf.CeilToInt(Campaign.Run.tonicSeconds):-Campaign.Run.doses;
                if(shownTime!=remaining || tonicCount.text=="")
                {
                    shownTime=remaining;
                    tonicCount.text=Alchemy.Remaining(Campaign.Run);
                }
            }
            for(int i=0;i<3;i++)
            {
                int count=i==0?belt.Count:i==1?belt.Lockpicks:belt.ManaCount;
                if(shown[i]==count)continue;
                shown[i]=count;
                amounts[i].text=count.ToString();
                amounts[i].color=count>0?new Color32(255,243,215,255):new Color32(181,169,153,255);
            }
        }

        bool ambush;
        void LateUpdate()
        {
            if(badges)RefreshBadges();
            if (Hitstop.Paused) return;
            if (!hp || !view) return;
            int opening=exposure && exposure.Low && !hp.IsDead ? Mathf.RoundToInt(exposure.Exposure*24) : -1;
            int waves=opening<0 ? 0 : Mathf.CeilToInt(Mathf.Sqrt(exposure.Noise)*3);
            bool ambushFlash=exposure && Time.time<exposure.AmbushUntil;
            if(opening!=aperture || waves!=ripple || ambush!=ambushFlash)
            {
                ambush=ambushFlash;
                aperture=opening;
                ripple=waves;
                SetVerticesDirty();
            }
            if(spider && (silk!=spider.Web || doses!=spider.Doses)){
                silk=spider.Web;
                doses=spider.Doses;
                SetVerticesDirty();
            }
            float fill=weapon?weapon.ChargeMeter:-1;
            if (mana && (lastMana!=mana.Current || manaWarning!=mana.Warning || manaGlow!=mana.Restored))
            {
                lastMana=mana.Current;
                manaWarning=mana.Warning;
                manaGlow=mana.Restored;
                SetVerticesDirty();
            }
            if(ring>0 || charge!=fill || (stamina && (stamina.Current!=lastStamina || stamina.Current<100)))
            {
                ring=Mathf.Max(0,ring-Time.unscaledDeltaTime*3.3f);
                charge=fill;
                if(stamina)lastStamina=stamina.Current;
                SetVerticesDirty();
            }
            float age = Time.time - hitTime;
            float value = Mathf.Clamp01(hp.Health01);
            float glow = belt ? Mathf.Clamp01(1-(Time.time-belt.LastDrink)/.72f) : 0;
            if (recovery == 0 && glow == 0 &&
                value == health && trail == value && age > .85f && pulse == 0 && flash == 0 &&
                (value > .3f || hp.IsDead)) return;
            recovery = glow;
            health = value;
            if (age > .23f) trail = Mathf.MoveTowards(trail,value,Time.deltaTime*.46f);
            trail = Mathf.Max(trail,value);
            flash = strength * Mathf.Pow(Mathf.Clamp01(1-age/.64f),2);
            bearing = Direction();
            pulse = Mathf.MoveTowards(pulse,0,Time.deltaTime*2.8f);
            if (value > .3f) pulse = 0;
            if (!hp.IsDead && value <= .3f && Time.time >= nextBeat && Time.timeScale > 0)
            {
                float danger = 1-value/.3f;
                nextBeat = Time.time + Mathf.Lerp(.97f,.54f,danger);
                pulse = .42f + .58f*danger;
                sound.PlayOneShot(heartbeat,.16f+.25f*danger);
            }
            heart.localScale=Vector3.one*(1+Mathf.Max(pulse,flash)*.12f);
            SetVerticesDirty();
        }

        protected override void OnDestroy()
        {
            if (hp) hp.OnDamaged -= Hurt;
            if (thump) Destroy(thump);
            if (heartbeat) Destroy(heartbeat);
            base.OnDestroy();
        }

        static void Quad(VertexHelper v, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            Color bottom, Color top)
        {
            int n = v.currentVertCount;
            v.AddVert(a,bottom,Vector2.zero); v.AddVert(b,bottom,Vector2.zero);
            v.AddVert(c,top,Vector2.zero); v.AddVert(d,top,Vector2.zero);
            v.AddTriangle(n,n+1,n+2); v.AddTriangle(n+2,n+3,n);
        }

        // The eye measures exposure, never enemy count or direction.
        void DrawExposure(VertexHelper v, Vector2 center,float scale)
        {
            float t=aperture/24f;
            float height=2.6f+9.4f*t;
            Color ink=new Color(.04f,.025f,.018f,.91f);
            Color rim=Color.Lerp(new Color(.45f,.59f,.61f),new Color(1,.77f,.34f),t);
            Vector2 P(float x,float y)=>center+new Vector2(x,y)*scale;
            void Segment(Vector2 a,Vector2 b,float width,Color color)
            {
                var d=Vector2.Perpendicular(b-a).normalized*width*scale;
                Quad(v,a-d,b-d,b+d,a+d,color,color);
            }
            for(int i=-10;i<10;i++)
            {
                float a=i*.1f,b=(i+1)*.1f;
                float u=(1-a*a)*height,w=(1-b*b)*height;
                Quad(v,P(22*a,-u),P(22*b,-w),P(22*b,w),P(22*a,u),ink,ink);
                for(int side=-1;side<=1;side+=2)
                {
                    var start=P(a*22,side*u);var end=P(b*22,side*w);
                    Segment(start,end,2.4f,ink);Segment(start,end,1,rim);
                }
            }
            if(ambush)
            {
                Segment(P(-10,-14),P(10,14),3,ink);
                Segment(P(-10,-14),P(10,14),1.6f,new Color(1,.48f,.18f));
            }
            float iris=height*.76f;
            Quad(v,P(-iris*.78f,0),P(0,-iris),P(iris*.78f,0),P(0,iris),rim,rim);
            if(iris>3)Segment(P(0,-iris*.55f),P(0,iris*.55f),1,ink);
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<ripple;i++)
            {
                float x=side*(28+6*i),h=4+3*i;
                for(int k=-1;k<=1;k+=2)
                {
                    var a=P(x,k*h);var b=P(x+side*2,0);
                    Segment(a,b,2,ink);Segment(a,b,.9f,new Color(.96f,.75f,.43f));
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (!hp) return;
            Rect r = rectTransform.rect;
            float scale = ScaleFor(r);
            float light = flash + pulse*.25f;
            if (light > 0) Warning(v,r,light);
            if(aperture>=0) DrawExposure(v,new Vector2(r.center.x,r.yMin+62*scale),scale);

            float x = r.xMin+47*scale, y = r.yMax-30*scale;
            var dark = new Color(.065f,.031f,.022f);
            var bronze = new Color(.49f,.29f,.135f);
            var gold = new Color(.96f,.77f,.45f);
            if(charge>=0 || ring>0)
            {
                // A segmented shield rim below the reticle fills from the centre.
                Vector2 Rim(float t,float radius)=>r.center+new Vector2(Mathf.Sin(t),-Mathf.Cos(t))*radius*scale;
                for(int i=-36;i<36;i++)
                {
                    float a=i*.021f,b=a+.021f;
                    if(charge>=0)
                    {
                        Quad(v,Rim(a,58),Rim(b,58),Rim(b,51),Rim(a,51),dark,bronze);
                        if(Mathf.Abs(i+.5f)<=charge*36 && i%9!=0)
                            Quad(v,Rim(a,56.5f),Rim(b,56.5f),Rim(b,52.5f),Rim(a,52.5f),
                                charge>=.999f?Color.white:gold,gold);
                    }
                    if(ring>0)
                    {
                        var c=deflected?new Color(.55f,.94f,1,ring):new Color(1,.78f,.37f,ring);
                        float edge=45+(1-ring)*24;
                        Quad(v,Rim(a,edge),Rim(b,edge),Rim(b,edge-6*ring),Rim(a,edge-6*ring),c,new Color(c.r,c.g,c.b,0));
                    }
                }
            }
            // Same inlaid channel for each resource. Only the stamina ticks
            // measure attack cost. Health and mana mark quarters.
            Vector2 P(float u,float h) => new Vector2(x+u*scale, y+h*scale);
            void Strip(float left,float right,float lo,float hi,Color a,Color b)
            {
                if(right>left)Quad(v,P(left,lo),P(right,lo),P(right,hi),P(left,hi),a,b);
            }
            void Track(int row,float amount,float after,Color low,Color high,Color edge)
            {
                float mid=-26*row, h=row==0?6:4.6f;
                float stop=218*Mathf.Clamp01(amount);
                void Band(float end,float a,float b,Color bottom,Color top) =>
                    Strip(0,end,mid+a,mid+b,bottom,top);
                void Frame(float pad,float point,Color bottom,Color top)
                {
                    float q=h+pad;
                    Strip(-11,218,mid-q,mid+q,bottom,top);
                    Quad(v,P(218,mid-q),P(218+point,mid),P(218+point,mid),P(218,mid+q),bottom,top);
                }
                Frame(4,h+4,dark,dark);
                Frame(2.6f,h+2.6f,bronze,edge);
                Frame(1,h+1,dark,new Color(.13f,.11f,.1f));
                float radius=row==0?15:12;
                void Socket(float a,Color bottom,Color top) =>
                    Quad(v,P(-13-a,mid),P(-13,mid-a),P(-13+a,mid),P(-13,mid+a),bottom,top);
                Socket(radius+1.6f,dark,dark);
                Socket(radius,bronze,edge);
                Socket(radius-1.5f,dark,dark);
                if(after>amount)Band(218*after,-h,h,new Color(.72f,.28f,.06f),gold);
                Band(stop,-h,h,low,high);
                Band(stop,h-1.55f,h,Color.Lerp(high,Color.white,.18f),Color.Lerp(high,Color.white,.61f));
                if(stop>1 && stop<217)
                    Strip(stop-1,stop,mid-h,mid+h,high,Color.white);
                float step=row==1?MeleeStamina.Light*.01f:.25f;
                for(float fraction=step;fraction<.999f;fraction+=step)
                {
                    float tick=fraction*218;
                    Strip(tick-.9f,tick+.9f,mid-h,mid-h*.08f,dark,dark);
                    Strip(tick-.7f,tick+.7f,mid-h,mid-h+1.5f,bronze,edge);
                }
            }
            Track(0,health,trail,doses>0?new Color(.16f,.26f,.04f):new Color(.49f,.026f,.046f),
                doses>0?new Color(.62f,.78f,.12f):Color.Lerp(new Color(.96f,.13f,.09f),gold,Mathf.Max(light,recovery)),gold);
            if(stamina)
            {
                Color top=stamina.Exhausted?new Color(1,.39f,.11f):new Color(.44f,.88f,.31f);
                Track(1,stamina.Current*.01f,stamina.Trail*.01f,
                    stamina.Exhausted?new Color(.55f,.15f,.025f):new Color(.08f,.49f,.17f),
                    stamina.Warning?gold:top,stamina.Warning?Color.white:gold);
            }
            if(mana)
                Track(2,mana.Current/PlayerMana.Capacity,0,new Color(.055f,.29f,.83f),
                    Color.Lerp(new Color(.18f,.68f,1),Color.white,manaGlow),
                    Color.Lerp(gold,new Color(1,.29f,.07f),manaWarning));
            if(belt)
            {
                var iron=new Color(.03f,.045f,.06f,.93f);
                Strip(229,301,-65,13,iron,iron);
                for(int row=0;row<3;row++)
                {
                    float mid=-26*row;
                    Strip(230,249,mid-9.5f,mid+9.5f,bronze,gold);
                    Strip(231,248,mid-8.5f,mid+8.5f,dark,dark);
                }
            }
            for(int i=0;i<doses;i++)
            {
                float u=12+i*13;
                Quad(v,P(u-5,16),P(u,11),P(u+5,16),P(u,21),dark,dark);
                Quad(v,P(u-4,16),P(u,12),P(u+4,16),P(u,20),
                    new Color(.33f,.52f,.04f),new Color(.8f,.99f,.31f));
            }
            if(silk>0)
            {
                var c=new Color(.86f,.91f,.96f,.62f*Mathf.Clamp01(silk*4));
                void Strand(Vector2 a,Vector2 b){
                    var n=Vector2.Perpendicular(b-a).normalized*scale*.84f;
                    Quad(v,a+n,a-n,b-n,b+n,c,c);
                }
                for(int side=-1;side<=1;side+=2){
                    Vector2 corner=new(side<0?r.xMin:r.xMax,r.yMin);
                    Vector2 Ray(int i)=>new Vector2(-side*Mathf.Cos(.26f*i),Mathf.Sin(.26f*i))*scale;
                    for(int i=1;i<=6;i++){
                        Strand(corner,corner+Ray(i)*(120+17*(i%3)));
                        for(int j=1;j<=4;j++){
                            var a=corner+Ray(i-1)*(j*30);
                            var b=corner+Ray(i)*(j*30);
                            var mid=(a+b)*.46f+corner*.08f;
                            Strand(a,mid);Strand(mid,b);
                        }
                    }
                }
            }
        }

        void Warning(VertexHelper v, Rect rect, float light)
        {
            Vector2 center = rect.center;
            const int slices=64;
            for (int i=0;i<slices;i++)
            {
                float angle = i*(2*Mathf.PI/slices);
                Vector2 dir = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 d = new Vector2(dir.x*rect.width,dir.y*rect.height);
                float side = Mathf.Max(0,Vector2.Dot(dir,bearing));
                var edge = new Color(.79f,.027f,.012f,Mathf.Clamp01(light*(.52f+.85f*side)));
                int n=v.currentVertCount;
                v.AddVert(center+d*.253f,new Color(.27f,0,0,0),Vector2.zero);
                v.AddVert(center+d*.48f,new Color(.56f,.012f,.006f,edge.a*.55f),Vector2.zero);
                v.AddVert(center+d*.72f,edge,Vector2.zero);
                if (i>0) Join(n-3,n);
                if (i==slices-1) Join(n,0);
            }
            void Join(int a,int b)
            {
                for(int j=0;j<2;j++)
                {
                    v.AddTriangle(a+j,b+j,b+j+1);
                    v.AddTriangle(a+j,b+j+1,a+j+1);
                }
            }
            if (flash<=0 || bearing.sqrMagnitude<.5f) return;
            float radius = rect.height*(.205f+.035f*(1-flash));
            float facing = Mathf.Atan2(bearing.y,bearing.x);
            for(int i=0;i<=32;i++)
            {
                float t = (i-16)/16f, a = facing+t*.65f;
                Vector2 d = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                float taper = 1-t*t;
                float alpha = Mathf.Clamp01(flash*4)*taper;
                int n=v.currentVertCount;
                v.AddVert(center+d*radius,new Color(1,.14f,.03f,alpha),Vector2.zero);
                v.AddVert(center+d*(radius+rect.height*.011f*taper),new Color(1,.69f,.35f,alpha),Vector2.zero);
                v.AddVert(center+d*(radius+rect.height*.038f*taper),new Color(.75f,0,0,0),Vector2.zero);
                if(i>0) Join(n-3,n);
            }
        }
    }
}
