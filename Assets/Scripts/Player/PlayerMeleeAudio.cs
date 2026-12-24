using UnityEngine;

namespace DungeonGen
{
    /// <summary>
    /// The player's own melee SOUND — the WHOOSH of the swing/thrust through air, played
    /// at the launch of each attack (PlayerMelee.OnAttackSwung). Its own component
    /// subscribed to the event, same split as NpcCombatAudio riding Health: PlayerMelee
    /// stays about motion, audio is a listener.
    ///
    /// Spell charging and release are local. Contacts use the world audio pool.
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

        [Header("Mix")]
        [Range(0f, 1f)][SerializeField] private float volume = 0.9f;
        [Tooltip("Random pitch spread on every whoosh.")]
        [SerializeField] private Vector2 pitchRange = new Vector2(0.94f, 1.06f);

        PlayerMelee melee;
        int lastLight = -1, lastHeavy = -1, lastBash = -1;
        AudioClip shove,ram;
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
            session.Include(shove,ram);
            foreach(var pair in edgeSounds)session.Include(pair.swing,pair.hit);
            foreach(var spell in new[]{storm,flame,frost,bloom,spirit})
                if(spell!=null)session.Include(spell.cast,spell.hit);
        }
        void Awake()
        {
            melee = GetComponent<PlayerMelee>();
            for(int i=1;i<edgeSounds.Length;i++)
            {
                string path="Feedback/Edges/"+(WeaponDefinition.Edge)i;
                edgeSounds[i]=(Resources.Load<AudioClip>(path+"Swing"), Resources.Load<AudioClip>(path+"Hit"));
            }
            shove=Resources.Load<AudioClip>("Feedback/Shove");
            ram=Resources.Load<AudioClip>("Feedback/Ram");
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
        }

        void OnEnable()
        {
            melee.OnAttackSwung += HandleSwung;
            melee.SpellContact += Contact;
            melee.ElementContact += EdgeHit;
        }

        void OnDisable()
        {
            melee.OnAttackSwung -= HandleSwung;
            melee.SpellContact -= Contact;
            melee.ElementContact -= EdgeHit;
            hum.Stop();
            hum.volume=0;
        }

        void LateUpdate()
        {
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

        void Contact(Vector3 point,bool echo)
        {
            var sound=Spell;
            if (sound==null) return;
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
                    var launch=melee.QuickPush?shove:ram;
                    if(launch)
                    {
                        source.pitch=Random.Range(.96f,1.04f);
                        CoopSession.PlayLocal(source,launch,volume*(melee.QuickPush?.69f:.85f));
                        break;
                    }
                    if (Has(bashWhoosh)) PlayOneShot(bashWhoosh, ref lastBash);
                    else if (Has(heavyWhoosh)) PlayOneShot(heavyWhoosh, ref lastHeavy);
                    else PlayOneShot(lightWhoosh, ref lastLight);
                    break;
            }
        }

        static bool Has(AudioClip[] clips) => clips != null && clips.Length > 0;

        void PlayOneShot(AudioClip[] clips, ref int lastIndex)
        {
            if (source == null || !Has(clips)) return;

            int i = 0;
            if (clips.Length > 1)
            {
                do { i = Random.Range(0, clips.Length); }
                while (i == lastIndex);
            }
            lastIndex = i;
            if (clips[i] == null) return;

            source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            CoopSession.PlayLocal(source,clips[i], volume);
        }
    }
}
