using UnityEngine;

namespace DungeonGen
{
    // Shared across weapon swaps. Recovery is measured from commitment,
    // not from rejected clicks, so holding attack cannot lock out regeneration.
    [DisallowMultipleComponent]
    public sealed class MeleeStamina : MonoBehaviour
    {
        public const float Light=18, Heavy=34, Bash=38, Shove=24;
        public float Current { get; private set; } = 100;
        public bool Exhausted { get; private set; }
        float resume, alpha, trail=100, lastSpend, warning;
        Health hp;

        void Awake() => hp=GetComponent<Health>();

        internal bool Ready(float cost)
        {
            if (!Exhausted && Current>=cost) return true;
            warning=Time.time+.18f;
            return false;
        }

        internal bool Spend(float cost)
        {
            if (!Ready(cost)) return false;
            Drain(cost);
            return true;
        }

        internal void Drain(float cost)
        {
            Current=Mathf.Max(0,Current-cost);
            Exhausted |= Current < Light;
            lastSpend=Time.time;
            resume=lastSpend+(Exhausted ? .94f : .64f);
        }

        internal void RewardParry(float extra=0)
        {
            Current=Mathf.Min(100,Current+Light+extra+(CampaignInventory.Has(this,GearBook.Thorn)?8:0));
            Exhausted=false;
            resume=Time.time;
            warning=0;
        }

        void Update()
        {
            if (Time.time>=resume) Current=Mathf.MoveTowards(Current,100,(Alchemy.Active(this,Tonic.Endurance)?45:30)*Time.deltaTime);
            if (Current>=40) Exhausted=false;
            if (Time.time-lastSpend>.18f) trail=Mathf.MoveTowards(trail,Current,92*Time.deltaTime);
            trail=Mathf.Max(Current,trail);
            alpha=Mathf.MoveTowards(alpha,Current<100 ? 1 : 0,Time.deltaTime*(Current<100 ? 12 : 2));
        }

        internal bool InVitals { get; set; }
        internal float Trail => trail;
        internal bool Warning => Time.time < warning;
        void OnGUI()
        {
            if (Hitstop.Paused) return;
            if (InVitals || Event.current.type!=EventType.Repaint || alpha<=0) return;
            Color old=GUI.color;
            Draw(Screen.width,Screen.height,DrawRect);
            GUI.color=old;
        }

        static void DrawRect(Rect area,Color tint)
        {
            GUI.color=tint;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
        }

        internal void Draw(int width,int height,System.Action<Rect,Color> rect)
        {
            if ((alpha<=0 && !InVitals) || (hp && hp.IsDead)) return;
            float scale=Mathf.Min(Mathf.Clamp(height/900f,.8f,2.4f),width/355f);
            float w=Mathf.Round(218*scale), h=Mathf.Round(7*scale);
            float x=Mathf.Round(42*scale), y=Mathf.Round(49*scale);
            void Bar(float left,float top,float length,float thickness,Color c)
            {
                c.a*=InVitals ? 1 : alpha;
                rect(new Rect(left,top,length,thickness),c);
            }
            Bar(x-4,y-3,w+8,h+6,new Color(.045f,.027f,.015f,.88f));
            Bar(x-2,y-2,w+4,h+4,new Color(.63f,.47f,.27f));
            Bar(x-1,y-1,w+2,h+2,new Color(.08f,.065f,.046f));
            Bar(x,y,w*trail*.01f,h,new Color(.72f,.39f,.13f));
            var fill=Exhausted ? new Color(.85f,.28f,.1f) : new Color(.39f,.72f,.52f);
            if (Time.time<warning) fill=Color.Lerp(fill,new Color(1,.66f,.27f),.57f);
            Bar(x,y,w*Current*.01f,h,fill);
            Bar(x,y,w*Current*.01f,1,new Color(1,.97f,.76f,.7f));
            for(int i=1;i<=5;i++)Bar(x+Mathf.Round(w*i*Light*.01f),y,1,h,new Color(.05f,.04f,.02f,.75f));
        }
    }
}
