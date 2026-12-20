using UnityEngine;
using UnityEngine.UI;

namespace DungeonGen
{
    // A single untextured HUD mesh. No raycaster, no post-processing dependency.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlayerVitals : Graphic
    {
        Health hp;
        PotionBelt belt;
        int potions;
        float recovery;
        CameraKick kick;
        AudioSource sound;
        AudioClip thump, heartbeat;
        float health, trail, strength, flash, nextBeat, pulse, nextPunch;
        float hitTime = -10;
        Vector3 attacker;
        Vector2 bearing;
        Transform view;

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
            if (!isActiveAndEnabled || hit.amount <= 0 || hp.max <= 0) return;
            float loss = hit.amount / hp.max;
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
        }

        Vector2 Direction()
        {
            var right = Vector3.ProjectOnPlane(view.right,Vector3.up).normalized;
            return new Vector2(Vector3.Dot(right,attacker),Vector3.Dot(Vector3.Cross(right,Vector3.up),attacker));
        }

        void LateUpdate()
        {
            if (!hp || !view) return;
            float age = Time.time - hitTime;
            float value = Mathf.Clamp01(hp.Health01);
            int stock = belt ? belt.Count : 0;
            float glow = belt ? Mathf.Clamp01(1-(Time.time-belt.LastDrink)/.72f) : 0;
            if (stock == potions && recovery == 0 && glow == 0 &&
                value == health && trail == value && age > .85f && pulse == 0 && flash == 0 &&
                (value > .3f || hp.IsDead)) return;
            recovery = glow;
            potions = stock;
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

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (!hp) return;
            Rect r = rectTransform.rect;
            float scale = Mathf.Min(Mathf.Clamp(r.height/900f,.8f,2.4f),r.width/300f);
            float light = flash + pulse*.25f;
            if (light > 0) Warning(v,r,light);

            // Match the stamina bar's 218 unit track. Dark bronze bevel,
            // ten divisions, a trailing gold sliver and a faceted heart.
            float x = r.center.x-109*scale, y = r.yMin + r.height*.104f + 21*scale;
            var dark = new Color(.065f,.031f,.022f);
            var bronze = new Color(.49f,.29f,.135f);
            var gold = new Color(.96f,.77f,.45f);
            Vector2 P(float u,float h) => new Vector2(x+u*scale, y+h*scale);
            void Strip(float left,float right,float lo,float hi,Color a,Color b)
            {
                if (right>left) Quad(v,P(left,lo),P(right,lo),P(right,hi),P(left,hi),a,b);
            }
            void Diamond(float cx,float radius,Color low,Color high)
            {
                Quad(v,P(cx-radius,0),P(cx,-radius),P(cx+radius,0),P(cx,radius),low,high);
            }
            Strip(-5,223,-10,10,dark,dark);
            Strip(-4,222,-9,9,bronze,gold);
            Strip(-3,221,-7,7,dark,new Color(.16f,.057f,.038f));
            Strip(0,218*trail,-5,5,new Color(.9f,.32f,.06f),new Color(1,.91f,.58f));
            float end = 218*health;
            Strip(0,end,-5,5,new Color(.42f,.025f,.033f),
                Color.Lerp(new Color(.94f,.11f,.07f),new Color(1,.67f,.29f),light));
            Strip(0,end,3.6f,5,new Color(1,.43f,.24f),new Color(1,.72f,.46f));
            if (recovery > 0)
                Strip(0,end,-5,5,new Color(.96f,.44f,.08f,recovery*.54f),new Color(1,.95f,.54f,recovery));
            for(int i=1;i<10;i++)
            {
                float tick = i*21.8f;
                Strip(tick-.65f,tick+.65f,-5,5,new Color(0,0,0,.54f),new Color(0,0,0,.54f));
            }
            Diamond(222,10,dark,dark);
            Diamond(222,8,bronze,gold);
            Diamond(222,5,dark,bronze);
            if (belt)
            {
                // Three glass silhouettes and an engraved H beside the track.
                float start = 248;
                Strip(start-10,start+10,-10,10,dark,dark);
                Strip(start-9,start+9,-9,9,bronze,gold);
                Strip(start-8,start+8,-8,8,dark,dark);
                Strip(start-4,start-2,-5,5,gold,gold);
                Strip(start+2,start+4,-5,5,gold,gold);
                Strip(start-2,start+2,-1,1,gold,gold);
                for (int i=0;i<PotionBelt.Capacity;i++)
                {
                    float u=start+22+i*17;
                    var rim = i<potions ? gold : bronze;
                    Strip(u-4,u+4,1,11,dark,dark);
                    Strip(u-3,u+3,4,10,bronze,rim);
                    Strip(u-7,u+7,-9,5,dark,dark);
                    Strip(u-6,u+6,-8,4,bronze,rim);
                    Strip(u-5,u+5,-7,3,dark,dark);
                    if (i>=potions) continue;
                    Strip(u-5,u+5,-7,1,new Color(.55f,.018f,.025f),new Color(1,.13f,.08f));
                    Strip(u-4,u-2,-3,2,gold,gold);
                }
            }
            Diamond(-7,19,dark,dark);
            Diamond(-7,17,bronze,gold);
            Diamond(-7,14,dark,new Color(.26f,.105f,.04f));
            var gem = Color.Lerp(new Color(.96f,.12f,.07f),gold,light);
            var ruby = new Color(.51f,.025f,.025f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector2 H(float u,float h) => P(-7+u*sign*(1+.11f*light),h*(1+.11f*light));
                Quad(v,H(0,-8),H(8,1),H(8,4),H(0,4),ruby,gem);
                Quad(v,H(0,4),H(8,4),H(6,7),H(3,7),gem,new Color(1,.6f,.33f));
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
