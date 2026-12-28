using UnityEngine;
using Form = DungeonGen.WeaponDefinition.Form;

namespace DungeonGen
{
    /// <summary>
    /// The player's own melee SOUND — the WHOOSH of the swing/thrust through air, played
    /// at the launch of each attack (PlayerMelee.OnAttackSwung). Its own component
    /// subscribed to the event, same split as NpcCombatAudio riding Health: PlayerMelee
    /// stays about motion, audio is a listener.
    ///
    /// Spell charging and release are local. Contacts use the world audio pool.
    /// </summary>
    [RequireComponent(typeof(PlayerMelee))]
    [DisallowMultipleComponent]
    public class PlayerMeleeAudio : MonoBehaviour
    {
        [Header("Source (auto-added 2D if empty)")]
        [Tooltip("Whoosh source. Left empty, a 2D source is added at Awake (first-person = your own arm, not a world position).")]
        [SerializeField] private AudioSource source;
        [Tooltip("Mixer group this component's audio routes to. Set it HERE rather than on the AudioSource: the source is created at RUNTIME when the prefab has none, and an Output assigned in the inspector would cover only the authored case. Empty = straight to Master, i.e. today's behaviour.")]
        [SerializeField] private UnityEngine.Audio.AudioMixerGroup mixerGroup;
        internal UnityEngine.Audio.AudioMixerGroup CombatGroup => mixerGroup;

        [Header("Whoosh clips (per attack kind)")]
        [Tooltip("Light-swing whooshes. Several = free variation.")]
        [SerializeField] private AudioClip[] lightWhoosh;
        [Tooltip("Heavy-swing whooshes — heavier, slower. Falls back to light if empty.")]
        [SerializeField] private AudioClip[] heavyWhoosh;
        [Tooltip("Shield-bash whooshes (the thrust). Falls back to heavy, then light, if empty.")]
        [SerializeField] private AudioClip[] bashWhoosh;
        [Header("Weapon accents")]
        [SerializeField] AudioClip[] steelWhistle,airCut,massSweep,chainTug;
        AudioSource accent;
        int lastWhistle=-1,lastAir=-1,lastSweep=-1,lastTug=-1;

        [Header("Mix")]
        [Range(0f, 1f)][SerializeField] private float volume = 0.9f;
        [Tooltip("Random pitch spread on every whoosh.")]
        [SerializeField] private Vector2 pitchRange = new Vector2(0.94f, 1.06f);

        PlayerMelee melee;
        int lastLight = -1, lastHeavy = -1, lastBash = -1;
        AudioClip shove,ram,snap,rush,strap;
        bool braced, bashConnected;
        PlayerGuard guard;
        SurfaceLibrary impacts;
        AudioSource shield;
        int lastBlock=-1,lastParry=-1,lastBreak=-1,brokenFrame=-1,guardFrame=-1;
        internal bool PlayedGuard => guardFrame==Time.frameCount;

        // Direct damage from vines and shades can bypass MeleeHitEffects.
        void Defend(AudioClip[] clips,ref int last,float gain,float pitch=1)
        {
            if(!Has(clips))return;
            int i=Pick(clips.Length,last);
            if(!clips[i])return;
            last=i;
            guardFrame=Time.frameCount;
            shield.pitch=pitch*Random.Range(.95f,1.045f);
            CoopSession.PlayLocal(shield,clips[i],gain);
        }

        void Block(Vector3 direction,float absorbed)
        {
            // Poise breaks synchronously inside Mitigate before OnBlocked.
            if(guard.SwordGuard && brokenFrame!=Time.frameCount && Has(impacts.parryClips))
            {
                Defend(impacts.parryClips,ref lastParry,impacts.parryVolume*.37f,.78f);
                return;
            }
            if(brokenFrame!=Time.frameCount)
                Defend(impacts.blockClips,ref lastBlock,impacts.blockVolume*Mathf.Lerp(.34f,.51f,Mathf.Clamp01(absorbed/18)));
        }

        void Parry(Vector3 direction,GameObject attacker) =>
            Defend(impacts.parryClips,ref lastParry,impacts.parryVolume*.46f);

        void BreakGuard()
        {
            if(!Has(impacts.breakClips))return;
            brokenFrame=Time.frameCount;
            Defend(impacts.breakClips,ref lastBreak,.59f);
        }

        static int Pick(int count,int previous)
        {
            if(count<=1)return 0;
            if(previous<0 || previous>=count)return Random.Range(0,count);
            int n=Random.Range(0,count-1);
            return n>=previous?n+1:n;
        }
        sealed class SpellSound
        {
            public readonly AudioClip charge, cast, hit;
            public SpellSound(string name)
            {
                var path="Feedback/Spells/"+name;
                charge=Resources.Load<AudioClip>(path+"Charge");
                cast=Resources.Load<AudioClip>(path+"Cast");
                hit=Resources.Load<AudioClip>(path+"Hit");
            }
        }

        SpellSound storm, flame, frost, bloom, spirit;
        AudioSource hum;
        readonly (AudioClip swing, AudioClip hit)[] edgeSounds =
            new (AudioClip,AudioClip)[(int)WeaponDefinition.Edge.Thorn+1];
        SpellSound Spell
        {
            get
            {
                var weapon=melee.Equipped;
                if (!weapon || !weapon.Casts) return null;
                if (weapon.form==WeaponDefinition.Form.SpiritBow) return spirit;
                return weapon.power switch
                {
                    WeaponDefinition.Power.Flame => flame,
                    WeaponDefinition.Power.Storm => storm,
                    WeaponDefinition.Power.Frost => frost,
                    _ => bloom
                };
            }
        }

        internal void IncludeSounds(CoopSession session)
        {
            session.Include(lightWhoosh);session.Include(heavyWhoosh);session.Include(bashWhoosh);
            session.Include(steelWhistle);session.Include(airCut);session.Include(massSweep);session.Include(chainTug);
            session.Include(shove,ram,snap,rush,strap);
            if(impacts)
            {
                session.Include(impacts.blockClips);
                session.Include(impacts.parryClips);
                session.Include(impacts.breakClips);
            }
            foreach(var pair in edgeSounds)session.Include(pair.swing,pair.hit);
            foreach(var spell in new[]{storm,flame,frost,bloom,spirit})
                if(spell!=null)session.Include(spell.cast,spell.hit);
        }
        void Awake()
        {
            melee = GetComponent<PlayerMelee>();
            guard=GetComponent<PlayerGuard>();
            if(guard && TryGetComponent<MeleeHitEffects>(out var hits) && hits.surfaceLibrary)
            {
                impacts=hits.surfaceLibrary;
                shield=gameObject.AddComponent<AudioSource>();
                shield.playOnAwake=false;
                shield.spatialBlend=0;
                AudioBus.Route(shield,impacts.guardMixerGroup ? impacts.guardMixerGroup : mixerGroup);
            }
            for(int i=1;i<edgeSounds.Length;i++)
            {
                string path="Feedback/Edges/"+(WeaponDefinition.Edge)i;
                edgeSounds[i]=(Resources.Load<AudioClip>(path+"Swing"), Resources.Load<AudioClip>(path+"Hit"));
            }
            shove=Resources.Load<AudioClip>("Feedback/Shove");
            ram=Resources.Load<AudioClip>("Feedback/Ram");
            snap=Resources.Load<AudioClip>("Feedback/ShieldSnap");
            rush=Resources.Load<AudioClip>("Feedback/ShieldRush");
            strap=Resources.Load<AudioClip>("Feedback/ShieldStrap");
            storm=new SpellSound("Stormcall");
            flame=new SpellSound("Sunspire");
            frost=new SpellSound("Winterbell");
            bloom=new SpellSound("Briarheart");
            spirit=new SpellSound("Moonstring");
            hum=gameObject.AddComponent<AudioSource>();
            hum.playOnAwake=false;
            hum.loop=true;
            hum.spatialBlend=0;
            hum.volume=0;
            AudioBus.Route(hum,mixerGroup);
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 0f;   // 2D — it's the player's own weapon
            }
            source.playOnAwake = false;
            // AND STOP IT. playOnAwake only governs a FUTURE start - it cannot undo one already
            // underway, and the engine acts on the authored flag before this runs. A source set to
            // play on awake with NO CLIP enters a playing state that never completes, so it reports
            // isPlaying forever while making no sound: silent, invisible, and holding a voice slot.
            // Measured: 186 phantom voices against a real-voice budget of 32.
            source.Stop();
            AudioBus.Route(source, mixerGroup);
            accent=gameObject.AddComponent<AudioSource>();
            accent.playOnAwake=false;
            accent.spatialBlend=0;
            AudioBus.Route(accent,mixerGroup);
        }

        void OnEnable()
        {
            if(guard && impacts)
            {
                guard.OnBlocked+=Block;
                guard.OnParried+=Parry;
                guard.OnGuardBroken+=BreakGuard;
            }
            melee.OnAttackSwung += HandleSwung;
            melee.OnImpact += BashContact;
            melee.SpellContact += Contact;
            melee.ElementContact += EdgeHit;
        }

        void OnDisable()
        {
            if(guard && impacts)
            {
                guard.OnBlocked-=Block;
                guard.OnParried-=Parry;
                guard.OnGuardBroken-=BreakGuard;
            }
            melee.OnAttackSwung -= HandleSwung;
            melee.OnImpact -= BashContact;
            braced=false;
            melee.SpellContact -= Contact;
            melee.ElementContact -= EdgeHit;
            hum.Stop();
            hum.volume=0;
        }

        void LateUpdate()
        {
            bool loading=melee.isActiveAndEnabled && melee.ChargeMeter>=0;
            if(loading && !braced && strap)
            {
                source.pitch=Random.Range(.94f,1.04f);
                CoopSession.PlayLocal(source,strap,volume*.42f);
            }
            braced=loading;
            var sound=melee.isActiveAndEnabled && melee.IsCharging ? Spell : null;
            float focus=sound!=null ? melee.Focus : 0;
            if (focus>0 && sound.charge && (!hum.isPlaying || hum.clip!=sound.charge))
            {
                hum.clip=sound.charge;
                hum.volume=0;
                hum.Play();
            }
            if (!hum.isPlaying) return;
            float target=focus>0 ? volume*(.09f+.32f*focus) : 0;
            hum.volume=Mathf.MoveTowards(hum.volume,target,Time.deltaTime*4);
            if (focus>0) hum.pitch=.86f+.17f*focus;
            if (hum.volume<=0) hum.Stop();
        }

        // The sweep can catch several targets across successive frames.
        void BashContact(bool hit)
        {
            if(!hit || !melee.IsBashing || bashConnected)return;
            bashConnected=true;
            var clip=melee.QuickPush?shove:ram;
            if(!clip)return;
            var output=shield?shield:source;
            output.pitch=Random.Range(.98f,1.04f)*(melee.QuickPush?1.06f:Mathf.Lerp(1.07f,.91f,melee.BashPower));
            CoopSession.PlayLocal(output,clip,volume*(melee.QuickPush?.56f:.49f+.21f*melee.BashPower));
        }

        void Contact(Vector3 point,bool echo)
        {
            var sound=Spell;
            if (sound==null) return;
            if (!echo) AmbientDirector.Heavy(point);
            var spatial=AudioSpatial.Default;
            spatial.minDistance=2.85f;
            spatial.maxDistance=22f;
            spatial.spread=48f;
            CoopSession.Cue(echo?sound.cast:sound.hit,volume*(echo?.3f:.94f),echo?1.32f:1,point);
            OneShotAudioPool.Play(echo?sound.cast:sound.hit,point,volume*(echo?.3f:.94f),
                Random.Range(.96f,1.03f)*(echo?1.32f:1),mixerGroup,spatial);
        }

        void EdgeHit(Vector3 point)
        {
            if (melee.HeavyBlade) AmbientDirector.Heavy(point);
            var hit=edgeSounds[(int)melee.Equipped.Element].hit;
            CoopSession.Cue(hit,volume*(melee.HeavyBlade?.66f:.48f),1,point);
            OneShotAudioPool.Play(hit,point,volume*(melee.HeavyBlade?.66f:.48f),
                Random.Range(.94f,1.07f),mixerGroup,AudioSpatial.Default);
        }

        void HandleSwung(PlayerMelee.AttackKind kind)
        {
            if (kind != PlayerMelee.AttackKind.Bash && melee.RangedSwing && Spell?.cast)
            {
                source.pitch=Random.Range(.95f,1.04f);
                CoopSession.PlayLocal(source,Spell.cast,volume*.64f);
                return;
            }
            if (kind!=PlayerMelee.AttackKind.Bash && melee.Equipped)
            {
                if(PlayWorkshopSwing(kind==PlayerMelee.AttackKind.Heavy))return;
                var edge=edgeSounds[(int)melee.Equipped.Element].swing;
                if (edge)
                {
                    bool heavy=kind==PlayerMelee.AttackKind.Heavy;
                    source.pitch=Random.Range(.96f,1.06f)*(heavy?.86f:1);
                    CoopSession.PlayLocal(source,edge,volume*(heavy?.76f:.58f));
                    // Keep the steel underneath the elemental sound.
                    var swishes=heavy && Has(heavyWhoosh)?heavyWhoosh:lightWhoosh;
                    if (Has(swishes) && swishes[Random.Range(0,swishes.Length)] is AudioClip steel)
                        CoopSession.PlayLocal(source,steel,volume*.58f);
                    return;
                }
            }
            switch (kind)
            {
                case PlayerMelee.AttackKind.Light:
                    PlayOneShot(lightWhoosh, ref lastLight);
                    break;
                case PlayerMelee.AttackKind.Heavy:
                    // Heavy → heavy clips, but a missing set still makes a sound.
                    if (Has(heavyWhoosh)) PlayOneShot(heavyWhoosh, ref lastHeavy);
                    else PlayOneShot(lightWhoosh, ref lastLight);
                    break;
                case PlayerMelee.AttackKind.Bash:
                    bashConnected=false;
                    var launch=melee.QuickPush?snap:rush;
                    if(launch)
                    {
                        source.pitch=Random.Range(.96f,1.04f)*(melee.QuickPush?1:1.14f-.22f*melee.BashPower);
                        CoopSession.PlayLocal(source,launch,volume*(melee.QuickPush?.55f:.65f+.19f*melee.BashPower));
                        break;
                    }
                    if (Has(bashWhoosh)) PlayOneShot(bashWhoosh, ref lastBash);
                    else if (Has(heavyWhoosh)) PlayOneShot(heavyWhoosh, ref lastHeavy);
                    else PlayOneShot(lightWhoosh, ref lastLight);
                    break;
            }
        }

        // Separate sources keep the close steel transient independent of the
        // lower air movement. Impact sounds still come from the struck surface.
        bool PlayWorkshopSwing(bool heavy)
        {
            var w=melee.Equipped;
            var form=w.form;
            if(!Has(airCut) || !Has(massSweep) || !Has(steelWhistle) || !Has(lightWhoosh))return false;
            bool thrust=form==Form.Spear || (form==Form.Halberd && melee.ComboStroke==0);
            bool oath=w.name==Craftsmanship.LostBlade;
            if(!oath && form is not (Form.Spear or Form.Halberd or Form.Greatsword or Form.Sabre
                or Form.Rapier or Form.BeardedAxe or Form.Flail)) return false;
            float pitch=Random.Range(.96f,1.04f)*(heavy?.88f:1);
            void Layer(AudioSource channel,AudioClip[] pool,ref int last,float speed,float gain)
            {
                last=Pick(pool.Length,last);
                channel.pitch=pitch*speed;
                CoopSession.PlayLocal(channel,pool[last],volume*gain);
            }
            if(thrust || form==Form.Rapier || (oath && melee.ComboStroke==2))
            {
                Layer(source,airCut,ref lastAir,form==Form.Rapier?1.52f:1.34f/w.tempo,heavy?.76f:.62f);
                if(form==Form.Rapier)Layer(accent,steelWhistle,ref lastWhistle,1.43f,.083f);
                else Layer(accent,lightWhoosh,ref lastLight,1.28f,heavy?.47f:.29f);
            }
            else if(form==Form.Sabre || oath)
            {
                Layer(source,lightWhoosh,ref lastLight,oath?.94f:1.17f,heavy?.72f:.57f);
                Layer(accent,steelWhistle,ref lastWhistle,oath?.78f:1.12f,oath?.057f:.093f);
            }
            else if(form is Form.Greatsword or Form.Halberd or Form.BeardedAxe)
            {
                bool sword=form==Form.Greatsword;
                Layer(source,massSweep,ref lastSweep,sword?.84f:form==Form.Halberd?1.04f:1.31f,sword?.79f:.53f);
                if(sword && Has(heavyWhoosh))Layer(accent,heavyWhoosh,ref lastHeavy,.94f,heavy?.7f:.51f);
                else Layer(accent,airCut,ref lastAir,form==Form.Halberd?.84f:1.03f,.63f);
            }
            else if(form==Form.Flail && Has(chainTug))
            {
                Layer(source,airCut,ref lastAir,.85f,.72f);
                Layer(accent,chainTug,ref lastTug,1.06f,heavy?.33f:.24f);
            }
            else return false;
            var element=edgeSounds[(int)w.Element].swing;
            if(element)CoopSession.PlayLocal(source,element,volume*(heavy?.46f:.32f));
            return true;
        }

        static bool Has(AudioClip[] clips) => clips != null && clips.Length > 0;

        void PlayOneShot(AudioClip[] clips, ref int lastIndex)
        {
            if (source == null || !Has(clips)) return;

            // Two takes per stroke on the standard three-stroke combo.
            int stroke=clips==lightWhoosh ? melee.ComboStroke : -1;
            int i=stroke>=0 && stroke<3 && clips.Length==6
                ? stroke*2+Pick(2,lastIndex-stroke*2) : Pick(clips.Length,lastIndex);
            lastIndex = i;
            if (clips[i] == null) return;

            source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            if(melee && melee.Equipped)source.pitch*=melee.Equipped.form switch
            {
                WeaponDefinition.Form.Rapier=>1.14f,
                WeaponDefinition.Form.BeardedAxe=>.93f,
                WeaponDefinition.Form.Flail=>.79f,
                _=>1
            };
            if(melee.Equipped && melee.Equipped.TwoHanded)
                source.pitch*=melee.Equipped.form==WeaponDefinition.Form.Greatsword?.81f:.91f;
            CoopSession.PlayLocal(source,clips[i],volume*(clips==lightWhoosh ? .76f : .89f));
        }
    }
}
