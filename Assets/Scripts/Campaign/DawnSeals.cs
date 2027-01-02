using UnityEngine;

namespace DungeonGen
{
    // Stable bit positions in GearLedger. These are unrelated to the Warden's armour.
    internal sealed class DawnSeals : MonoBehaviour
    {
        internal const int Tree=1, Moon=2, Flame=4, Key=8, Sun=16, Minor=15, All=31;
        internal static int Id(string name)=>name switch{"Tree"=>Tree,"Moon"=>Moon,"Flame"=>Flame,"Key"=>Key,"Sun"=>Sun,_=>0};
        internal static string Title(int bit)=>bit switch{Tree=>"Tree",Moon=>"Moon",Flame=>"Flame",Key=>"Warden",Sun=>"Sun",_=>"Dawn"};
        internal static int Count(int set)
        {
            int n=0;for(int i=set&All;i!=0;i&=i-1)n++;
            return n;
        }
        internal static bool Valid(GearLedger g)
        {
            if(g==null || (g.recoveredSeals&~All)!=0 || (g.placedSeals&~g.recoveredSeals)!=0 ||
                (g.placedSeals&Sun)!=0 && g.placedSeals!=All)return false;
            if(Campaign.GateDemo)return ((g.recoveredSeals&Sun)==0 || (g.placedSeals&Minor)==Minor)
                && ((g.recoveredSeals&Key)==0 || g.wardenSlain);
            if((g.completedDepths>>Campaign.Summit)!=0)return false;
            int earned=0;
            foreach(var d in DepthAtlas.Current.depths)
                if((g.completedDepths&d.ProgressBit)!=0)
                {
                    if(!d.campaignReady && d.reward!=DepthAtlas.Seal.None)return false;
                    earned|=(int)d.reward;
                }
            return earned==g.recoveredSeals && g.wardenSlain==((earned&Key)!=0) &&
                ((g.placedSeals&Sun)==0 || g.completedDepths==GearLedger.AllDepths);
        }
        internal static bool Open=>Gear?.placedSeals==All && Valid(Gear);


        static GearLedger Gear=>Campaign.Run?.gear;
        internal static int Next
        {
            get
            {
                if(Gear==null)return 0;
                int ready=Gear.recoveredSeals&~Gear.placedSeals;
                if(!Campaign.GateDemo && (Gear.completedDepths!=GearLedger.AllDepths || Gear.placedSeals!=Minor))
                    ready&=Minor;
                return ready&-ready;
            }
        }
        internal static string Prompt=>Next==0?"Inspect the empty sockets":"Place the "+Title(Next)+" seal";
        internal static string Clue
        {
            get
            {
                if(Gear==null)return "Bind your spirit first.";
                if(Next!=0)return "Carry the "+Title(Next)+" seal to the Gate of Dawn.";
                if(!Campaign.GateDemo)
                {
                    if(Open)return "The way to dawn stands open.";
                    foreach(var d in DepthAtlas.Current.depths)
                        if(d.reward!=DepthAtlas.Seal.None && (Gear.recoveredSeals&(int)d.reward)==0)
                            return d.campaignReady && DepthAtlas.Current.Playable(d.id)
                                ? $"Defeat the {d.guardian} on Depth {d.id}."
                                : "The remaining seals await future encounters. Explore through Depth 20.";
                    return "Finish the descent before placing the Sun seal.";
                }
                return (All&~Gear.placedSeals) switch
                {
                    0=>"The way to dawn stands open.",
                    int n when (n&Moon)!=0=>"Moon seal   ·   Well of Souls on Depth 2",
                    int n when (n&Flame)!=0=>"Flame seal   ·   Brass mark in the final hall of Depth 2",
                    int n when (n&Tree)!=0=>"Tree seal   ·   Well of Souls on Depth 3",
                    int n when (n&Key)!=0=>Gear.wardenSlain?"Warden seal   ·   Brass mark in the final hall of Depth 3":"Warden seal   ·   Defeat the Warden on Depth 3",
                    _=>"Sun seal   ·   Return to the soulbinding shrine"
                };
            }
        }
        internal static string Journal=>Gear==null?"":Count(Gear.placedSeals)+"/5 placed   ·   "+
            (Next==0 ? Clue : Count(Gear.recoveredSeals&~Gear.placedSeals)+" held   ·   "+Title(Next)+" seal ready");

        internal int bit;
        Transform piece;
        Vector3 basePosition;
        Material brass;
        internal static void Offer(int bit,Transform parent,Vector3 at,Vector3 face)
        {
            if(!Campaign.GateDemo || Gear==null || (Gear.recoveredSeals&bit)!=0 || bit==Sun && Gear.placedSeals!=Minor ||
                bit==Key && !Gear.wardenSlain)return;
            var root=new GameObject(Title(bit)+" seal");
            root.transform.SetParent(parent,true);
            root.transform.SetPositionAndRotation(at,Quaternion.LookRotation(-face));
            root.layer=LayerMask.NameToLayer("Props");
            var reward=root.AddComponent<DawnSeals>();
            reward.bit=bit;
            var act=root.AddComponent<CampaignAction>();
            act.kind=CampaignAction.Kind.Seal;
            act.label="Take the "+Title(bit)+" seal";
            var hit=root.AddComponent<SphereCollider>();
            hit.radius=bit==Sun?.39f:.31f;
            hit.isTrigger=true;
            var medals=Instantiate(Resources.Load<GameObject>("Undercroft/Seals"),root.transform,false);
            reward.brass=new Material(Resources.Load<Shader>("Undercroft/Relief"));
            reward.brass.SetTexture("_BaseMap",Resources.Load<Texture2D>("Undercroft/Seals"));
            reward.brass.SetFloat("_Awake",.56f);
            foreach(var r in medals.GetComponentsInChildren<MeshRenderer>())
            {
                if(Id(r.name)!=bit){r.enabled=false;continue;}
                reward.piece=r.transform;
                r.sharedMaterial=reward.brass;
                r.transform.localPosition=Vector3.zero;
                r.transform.localScale*=bit==Sun?.65f:.45f;
                if(bit!=Sun)
                {
                    // The small reliefs have a blank reverse. They can be
                    // approached from any side of the brass mark.
                    var piece=r.transform;
                    var reverse=Instantiate(piece,piece.parent,false);
                    reverse.localRotation=Quaternion.AngleAxis(180,Vector3.up)*piece.localRotation;
                    piece.localPosition=Vector3.forward*.034f;
                    reverse.localPosition=-piece.localPosition;
                }
            }
            var glow=root.AddComponent<Light>();
            glow.color=new Color(.26f,1,.84f);
            glow.intensity=1.9f;glow.range=2.16f;
            reward.basePosition=medals.transform.localPosition;
        }

        void Update()
        {
            if(!piece)return;
            float t=Time.time+bit;
            piece.parent.localPosition=basePosition+Vector3.up*(.053f*Mathf.Sin(t*1.81f));
            piece.parent.localRotation=Quaternion.Euler(8,Mathf.Sin(t)*26,0);
        }

        internal void Collect(CampaignPlayer player)
        {
            var run=Campaign.Run;
            if(!Campaign.GateDemo || !player || !player.HandsFree || !Campaign.Active || Time.timeScale<=0 ||
               Gear==null || (Gear.recoveredSeals&bit)!=0 ||
               (bit==Sun ? run.stage!=Campaign.Stage.Sanctuary || Gear.placedSeals!=Minor :
                run.stage!=Campaign.Stage.Expedition || run.depth<2))return;
            Gear.recoveredSeals|=bit;
            if(!Valid(Gear) || !Campaign.Save()){Gear.recoveredSeals&=~bit;return;}
            Sound(transform.position,"Undercroft/Seat",.49f,1.24f);
            BindingShrine.Scatter(transform.parent,transform.position,new Color(.15f,1,.68f));
            PlayerMessage.Show(Title(bit)+" seal recovered   ·   "+Count(Gear.recoveredSeals)+"/5   ·   Bound to your spirit");
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void OnDestroy(){if(brass)Destroy(brass);}
        internal static void Sound(Vector3 at,string path,float gain,float pitch)
        {
            var clip=Resources.Load<AudioClip>(path);
            if(!clip)return;
            var source=new GameObject("Sanctuary resonance").AddComponent<AudioSource>();
            source.transform.position=at;
            source.spatialBlend=1;
            source.minDistance=3.3f;source.maxDistance=15;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.pitch=pitch;source.volume=gain;
            AudioBus.Route(source,null);
            source.clip=clip;source.Play();
            Destroy(source.gameObject,clip.length/pitch+.4f);
        }
    }
}
