using System;
using UnityEngine;

namespace DungeonGen
{
    internal enum AttributePath { Vitality, Endurance, Strength, Dexterity, Spirit, Resolve }

    [Serializable]
    internal sealed class SoulProgress
    {
        public int[] ranks=new int[6], hunted=new int[21];
        public int fragments,atRisk,lost,landings;
        public bool bound,warden;
        internal const int Limit=34;
        internal static bool Memory(StoryBeat beat)=>Campaign.Active && Campaign.Run.Bound && Campaign.Run.Saw(beat);
        internal static int Meal=>Memory(StoryBeat.PlaceSet)?5:0;
        internal int Total=>ranks[0]+ranks[1]+ranks[2]+ranks[3]+ranks[4]+ranks[5];
        internal int Cost=>5+Total/3;
        internal static float Curve(int n)=>n*(29-n)/190f;
        internal float Gain(AttributePath path)=>Curve(ranks[(int)path]);
        internal static SoulProgress Live=>Campaign.Active?Campaign.Run.gear?.soul:null;
        internal static float Value(AttributePath path)=>Live?.Gain(path)??0;
        internal bool Valid=>ranks?.Length==6 && hunted?.Length==21 &&
            Array.TrueForAll(ranks,x=>x>=0 && x<=10) && Total<=Limit &&
            Array.TrueForAll(hunted,x=>x>=0 && x<=12) && fragments is >=0 and <=400 &&
            atRisk>=0 && atRisk<=fragments && lost is >=0 and <=400;
        internal int Enter(int d)
        {
            if(d<2 || d>20 || (landings&(1<<d))!=0)return 0;
            landings|=1<<d;
            int amount=d%5==0?8:5;
            fragments+=amount;
            return amount;
        }
        internal int Earn(int d,int amount,bool boss)
        {
            if(d<2 || d>20 || amount<=0)return 0;
            if(boss){if(warden)return 0;warden=true;}
            else {amount=Math.Min(12-hunted[d],amount);hunted[d]+=amount;}
            fragments+=amount;atRisk+=amount;
            return amount;
        }
        internal void Fall()
        {
            int n=(atRisk+1)/2;
            fragments-=n;lost+=n;atRisk=0;
        }
        internal bool Buy(int i)
        {
            if(i<0 || i>=6 || Total>=Limit || ranks[i]>=10 || fragments<Cost || atRisk>0)return false;
            fragments-=Cost;
            ranks[i]++;
            return true;
        }
        internal static void Reward(DepthCombat mob,DamageInfo hit,int depth,int amount)
        {
            var s=Live;
            if(s==null || !Campaign.Run.Bound || !FieldMaterials.Outside || Campaign.Run.trial || !mob || !hit.instigator ||
                !hit.instigator.GetComponentInParent<CampaignPlayer>())return;
            int n=s.Earn(depth,amount,mob.family==Family.Boss);
            if(n>0)
            {
                var user=hit.instigator.GetComponentInParent<CampaignPlayer>();
                user.StartCoroutine(Drift(mob.transform.position+Vector3.up*.72f,user.transform,n));
            }
        }
        static System.Collections.IEnumerator Drift(Vector3 start,Transform target,int n)
        {
            var orb=new GameObject("Soul fragment");
            var trail=orb.AddComponent<TrailRenderer>();
            var material=new Material(Resources.Load<Shader>("Undercroft/Filament"));
            trail.sharedMaterial=material;
            trail.time=.28f;trail.startWidth=.054f;trail.endWidth=0;
            trail.startColor=new Color(.46f,.86f,1);trail.endColor=Color.clear;
            orb.transform.position=start;
            try
            {
                for(float t=0;t<1 && target;t+=Time.deltaTime*1.2f)
                {
                    float a=t*10,r=.26f*Mathf.Sin(t*Mathf.PI);
                    orb.transform.position=Vector3.Lerp(start,target.position,t*t)+
                        new Vector3(Mathf.Sin(a)*r,r*2,Mathf.Cos(a)*r);
                    yield return null;
                }
                if(target && Live!=null && FieldMaterials.Outside && !target.GetComponent<Health>().IsDead)
                {
                    DawnSeals.Sound(target.position,"Undercroft/Vow",.12f,1.32f);
                    if(n<5)PlayerMessage.Show($"+{n} soul fragment{(n==1?"":"s")}   ·   {Live.fragments} held");
                }
            }
            finally{UnityEngine.Object.Destroy(orb);UnityEngine.Object.Destroy(material);}
        }
    }

    internal sealed partial class GearLedger
    {
        public SoulProgress soul=new();
    }

    internal sealed partial class CampaignInventory
    {
        internal bool Shrine {get;private set;}
        internal string Invest(int index)
        {
            if(!Shrine || !Open || !Home || !player.Sheltered)return "Return to the altar.";
            var s=Ledger.soul;
            int cost=s.Cost;
            if(!s.Buy(index))return "No rank available.";
            if(!Commit()){s.ranks[index]--;s.fragments+=cost;return "Could not save. Your fragments are safe.";}
            player.ApplySoul();
            Chime();
            return ((AttributePath)index)+"   ·   Rank "+s.ranks[index];
        }
    }

    internal sealed partial class CampaignPlayer
    {
        float soulHealth;
        internal void ApplySoul()
        {
            float next=Mathf.Round(40*SoulProgress.Value(AttributePath.Vitality));
            float delta=next-soulHealth;
            hp.max+=delta;soulHealth=next;
            if(delta!=0)hp.SyncLife(hp.Current+delta);
        }
    }

    internal sealed partial class GearPanel
    {
        int pendingRank=-1;
        static string Gains(int i,int rank)
        {
            float t=SoulProgress.Curve(rank);
            return i switch {
                0=>$"+{Mathf.Round(40*t)} health",
                1=>$"+{Mathf.Round(30*t)} stamina   +{15*t:0.#}% recovery",
                2=>$"+{20*t:0.#}% heavy damage   +{25*t:0.#}% stagger",
                3=>$"+{15*t:0.#}% light damage   +{10*t:0.#}% speed   +{5*t:0.#}% crit",
                4=>$"+{Mathf.Round(40*t)} mana   +{20*t:0.#}% spell damage",
                _=>$"−{20*t:0.#}% block cost   −{24*t:0.#}% poise loss   −{25*t:0.#}% venom"
            };
        }
        void ShrinePage()
        {
            var s=ledger.soul;
            Frame(160,40,1280,814);
            Centre("The binding altar",200,62,1200,66,43,Ivory,true);
            Centre($"{s.fragments} soul fragments   ·   {s.Total} / {SoulProgress.Limit} ranks   ·   Next offering  {s.Cost}",210,134,1180,40,25,Sea);
            for(int i=0;i<6;i++)
            {
                int at=i,n=s.ranks[i],y=199+87*i;
                Rule(212,y,1176);
                Type(((AttributePath)i).ToString(),218,y+9,251,38,25,Gold,true);
                for(int j=0;j<10;j++)Box(225+19*j,y+57,10,10,j<n?Sea:Line,45);
                Type(Gains(i,n),491,y+9,650,32,20,Ivory);
                if(n<10)Type("Next   "+Gains(i,n+1),491,y+42,650,30,18,Muted);
                if(n<10 && s.Total<SoulProgress.Limit && s.fragments>=s.Cost)
                    Command(pendingRank==i?"Confirm offering":"Offer "+s.Cost,1140,y+19,237,()=>{
                        if(pendingRank!=at){pendingRank=at;feedback="This rank is permanent. Choose again to confirm.";}
                        else {feedback=bag.Invest(at);pendingRank=-1;}
                        Redraw();
                    },pendingRank==i);
                else Centre(n==10?"Mastered":s.Total>=SoulProgress.Limit?"Complete":"Need "+(s.Cost-s.fragments),1130,y+19,249,46,21,Muted);
            }
            Rule(212,721,1176);
            string memories=(SoulProgress.Memory(StoryBeat.WetInk)?"Wet Ink   ·   Below 33% health, lose 15% less poise.   ":"")+
                (SoulProgress.Meal>0?"A Second Place   ·   Health potions restore 5 more HP.":"");
            if(memories!="")Type(memories,222,721,1115,28,17,Gold);
            Type(feedback??(s.lost>0?$"Recover {s.lost} lost fragments at a Well of Souls.":"Defeat foes and explore new depths. A death sends half your unbanked hunt fragments to a Well of Souls."),222,743,901,76,20,Sea);
            Command("Leave altar",1140,755,237,bag.Close);
        }
    }
}
