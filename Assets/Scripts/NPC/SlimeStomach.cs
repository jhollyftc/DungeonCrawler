using UnityEngine;

namespace DungeonGen
{
    // Keep the actual pickup in the gel. Its trigger stays off until it lands.
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    public sealed class SlimeStomach : MonoBehaviour
    {
        readonly Collider[] nearby = new Collider[32];
        Health health;
        Transform core;
        Transform loot;
        Collider[] colliders;
        MonoBehaviour pickup;
        Rigidbody body;
        Vector3 pivot;
        Quaternion presentation, rest;
        float shrink, clearance, releaseScale;
        CollisionDetectionMode previousDetection;
        bool debris, hardMeal;
        float nextRoll;
        Vector3 lastMealPosition;
        CreatureAudio foley;
        void RollLoot()
        {
            var p=transform.position;
            float delta=(p-lastMealPosition).sqrMagnitude;
            lastMealPosition=p;
            if (MealAge<1 || Time.time<nextRoll || Time.deltaTime<=0 || delta>1 ||
                (delta<Time.deltaTime*Time.deltaTime*.36f && !combat.Active) || AudioCull.TooFar(transform,10)) return;
            nextRoll=Time.time+2.3f+1.3f*(1+Mathf.Sin(Time.time+phase));
            OneShotAudioPool.Play(Resources.Load<AudioClip>("DungeonAtmosphere/Roll"),core.position,
                combat.Active?.24f:.14f,.86f+.14f*Mathf.Sin(phase+Time.time),foley ? foley.stepBus : null,AudioSpatial.Default);
        }
        SlimeCombat combat;
        internal float MealAge => loot && !dropping ? Time.time-swallowed : 10;
        internal Vector3 FoodDirection { get; private set; }
        static readonly string[] Relics = { "Rimefang", "Kilnbrand", "Sunspire", "Stormcall", "Winterbell", "Nightglass", "Briarheart" };
        Vector3 start, landing, size;
        Quaternion initial;
        float scanAt, swallowed, released, phase;
        bool dropping;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock properties;
        MeshRenderer litItem;
        MaterialPropertyBlock originalLight;
        static readonly int GelLoot = Shader.PropertyToID("_GelLoot");
        static readonly int GelTint = Shader.PropertyToID("_GelTint");

        void ShowLoot(Vector3 center, float clarity)
        {
            skin.GetPropertyBlock(properties);
            properties.SetVector(GelLoot,new Vector4(center.x,center.y,center.z,clarity));
            if (combat.Infusion)
            {
                var tint = combat.Tint;
                tint.a = Mathf.SmoothStep(0,1,(Time.time-swallowed-.36f)/.38f);
                properties.SetVector(GelTint,tint);
            }
            skin.SetPropertyBlock(properties);
        }

        void Awake()
        {
            health = GetComponent<Health>();
            combat = GetComponent<SlimeCombat>();
            health.OnDied += Release;
            core = transform.Find("Armature/Bone/Bone.Neck");
            // Follow the middle of the animated chain, not the navigation capsule.
            while (core.childCount > 0 && transform.InverseTransformPoint(core.position).y < .18f)
                core = core.GetChild(0);
        }

        void Start()
        {
            Vector3 p = transform.position;
            var random = new System.Random(Mathf.RoundToInt(p.x*107) ^ Mathf.RoundToInt(p.z*673));
            phase = (float)random.NextDouble()*6.28f;
            scanAt = Time.time + phase*.04f;
            if (health.IsDead || Campaign.Active && Campaign.Run.memory!=null) return;
            int roll = random.Next(100);
            if (roll >= 10) return;
            Stock(roll,random);
        }

        // Per hundred spawns: one enchanted weapon, six mundane finds and three supplies.
        void Stock(int roll,System.Random random)
        {
            GameObject prefab;
            if (roll == 0)
            {
                var def = CampaignArsenal.NewLoot || DepthBalance.Enabled ? CampaignArsenal.FindInWild(transform,random.Next()) :
                    Resources.Load<WeaponDefinition>("Arsenal/"+Relics[random.Next(Relics.Length)]);
                prefab = def ? def.worldPrefab : null;
            }
            else if (roll <= 6)
            {
                var props = GetComponent<SlimeBodyLanguage>().scavengedProps;
                if (props == null || props.Length == 0) return;
                prefab = props[random.Next(props.Length)];
            }
            else
            {
                var vis=GetComponentInParent<DungeonVisualizer>();
                bool pick=roll==7 || (roll==9 && vis && CampaignArsenal.LowerCells(vis.config.depth));
                prefab=Resources.Load<GameObject>(pick ? "CombatProps/Lockpick" :
                    roll==8 ? "CombatProps/HealingFlask" : "CombatProps/ManaFlask");
            }
            if (!prefab) return;
            var item = Instantiate(prefab,transform.position,prefab.transform.rotation);
            if(roll==0 && DepthBalance.Enabled && GetComponentInParent<DungeonVisualizer>() is DungeonVisualizer world)
                new DepthBalance(world.config.depth).Dress(item.GetComponent<WeaponPickup>(),random.Next());
            if (!item.GetComponentInChildren<Collider>())
            {
                // The existing shield is a bare mesh. Give it a physical world form.
                var mesh = item.GetComponent<MeshFilter>().sharedMesh;
                var box = item.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
                item.AddComponent<Rigidbody>().mass = 3.5f;
                item.AddComponent<Carryable>().displayName = "Shield";
            }
            item.layer = LayerMask.NameToLayer("Props");
            Take(item,true);
        }

        void OnDestroy()
        {
            if (health) health.OnDied -= Release;
        }

        void Forage()
        {
            scanAt = Time.time+.24f;
            if (combat.Active || combat.Staggered) return;
            Vector3 foot = transform.position;
            const int lootMask = (1<<10) | 1;
            int n = Physics.OverlapSphereNonAlloc(foot+Vector3.up*.16f,.78f,nearby,lootMask,QueryTriggerInteraction.Collide);
            for (int i=0;i<n;i++)
            {
                var c = nearby[i];
                var rb = c.attachedRigidbody;
                var item = rb ? rb.gameObject : c.gameObject;
                if (rb && (rb.isKinematic || rb.linearVelocity.sqrMagnitude > .16f)) continue;
                if (!item.TryGetComponent<HealingFlask>(out _) && !item.TryGetComponent<LockpickPickup>(out _) &&
                    !item.TryGetComponent<WeaponPickup>(out _) && !item.TryGetComponent<DroppedGearImpact>(out _)) continue;
                if (item.GetComponentInParent<TreasureChest>() || item.GetComponentInParent<SlimeStomach>() ||
                    item.GetComponentInParent<PlayerCarry>()) continue;
                if (item.GetComponent<IInteractable>() is MonoBehaviour action && !action.isActiveAndEnabled) continue;
                Vector3 point = c.bounds.center;
                Vector3 gap = point-foot;
                gap.y = 0;
                if (Mathf.Abs(c.bounds.min.y-foot.y)>.18f || gap.sqrMagnitude>.74f*.74f) continue;
                var from = foot+Vector3.up*.17f;
                if (Physics.Linecast(from,from+gap,out var hit,1|(1<<7)|(1<<13)|(1<<14),QueryTriggerInteraction.Ignore)
                    && hit.collider.gameObject!=item) continue;
                FoodDirection = transform.InverseTransformDirection(gap.normalized);
                Take(item,false);
                break;
            }
        }

        internal void RestoreMeal(GameObject item)
        {
            if(!loot)Take(item,true);
        }
        void Take(GameObject item,bool stocked)
        {
            loot = item.transform;
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            properties = new MaterialPropertyBlock();
            pickup = item.GetComponent<IInteractable>() as MonoBehaviour;
            hardMeal=pickup is LockpickPickup or WeaponPickup || item.GetComponent<DroppedGearImpact>() ||
                     item.GetComponent<DebrisCleanup>() || (stocked && item.GetComponent<Carryable>());
            lastMealPosition=transform.position;
            foley=GetComponent<CreatureAudio>();
            if (pickup) pickup.enabled = false;
            if (item.TryGetComponent<DebrisCleanup>(out var cleanup))
            {
                cleanup.StopAllCoroutines();
                Destroy(cleanup);
                debris = true;
            }
            if (item.TryGetComponent<PropPhysicsSleep>(out var sleep))
                sleep.warnIfHovering = false;
            body = item.GetComponent<Rigidbody>();
            if (body)
            {
                previousDetection = body.collisionDetectionMode;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            colliders = System.Array.FindAll(item.GetComponentsInChildren<Collider>(), c => c.enabled);
            foreach (var c in colliders) c.enabled = false;

            // Mesh bounds, not interaction triggers, determine the visual centre and fit.
            var renderers = item.GetComponentsInChildren<MeshRenderer>();
            var culler=item.GetComponentInParent<DungeonRendererCulling>();
            if(culler)foreach(var r in renderers)culler.UnpinLoot(r);
            Bounds bounds = default;
            bool first = true;
            foreach (var renderer in renderers)
            {
                var local = renderer.localBounds;
                var matrix = loot.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int i=0;i<8;i++)
                {
                    var corner = new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    var v = matrix.MultiplyPoint3x4(local.center+Vector3.Scale(local.extents,corner));
                    if (first) { bounds = new Bounds(v,Vector3.zero); first=false; }
                    else bounds.Encapsulate(v);
                }
            }
            pivot = bounds.center;
            var span = Vector3.Scale(bounds.size,loot.lossyScale);
            float length = Mathf.Max(span.x,Mathf.Max(span.y,span.z));
            bool blade = item.GetComponent<WeaponPickup>() || debris;
            // A small amount of reflected light keeps dark wood and iron readable
            // under the skin. Preserve the pickup's own material and overrides.
            if (!(pickup is HealingFlask) && renderers.Length == 1)
            {
                var r = renderers[0];
                var mat = r.sharedMaterial;
                if (mat && mat.HasProperty("_EmissionColor") && mat.HasProperty("_BaseMap") &&
                    mat.HasProperty("_EmissionMap") && mat.GetTexture("_BaseMap"))
                {
                    litItem = r;
                    originalLight = new MaterialPropertyBlock();
                    r.GetPropertyBlock(originalLight);
                    r.GetPropertyBlock(properties);
                    properties.SetTexture("_EmissionMap",mat.GetTexture("_BaseMap"));
                    properties.SetColor("_EmissionColor",mat.GetColor("_EmissionColor")+new Color(.47f,.53f,.25f,0));
                    r.SetPropertyBlock(properties);
                }
            }
            shrink = Mathf.Min(1,(blade ? .48f : .32f)/Mathf.Max(.001f,length));
            presentation = Quaternion.identity;
            rest = Quaternion.identity;
            clearance = 0;
            if (body || blade)
            {
                int thin = span.x < span.y ? 0 : 1;
                if (span.z < span[thin]) thin = 2;
                Vector3 axis = Vector3.zero;
                axis[thin] = 1;
                rest = Quaternion.FromToRotation(axis,Vector3.up);
                clearance = span[thin]*.5f+.035f;
                presentation = Quaternion.FromToRotation(axis,Vector3.forward);
                if (item.GetComponent<Carryable>() && length < .45f) presentation = loot.rotation;
            }
            start = loot.TransformPoint(pivot);
            initial = loot.rotation;
            loot.SetParent(transform,true);
            size = loot.localScale;
            swallowed = Time.time - (stocked ? 2 : 0);
            if (stocked && pickup is WeaponPickup weapon) combat.Infuse(weapon.weapon);
            if (stocked || AudioCull.TooFar(transform,15)) return;
            var voice = GetComponent<CreatureAudio>();
            var clip = Resources.Load<AudioClip>("SlimeGulp"+(1+(int)(phase*17)%3));
            OneShotAudioPool.Play(clip,core.position,.52f,.96f+.06f*Mathf.Sin(phase),
                voice ? voice.voiceBus : null,AudioSpatial.Default);
        }

        void Pose(Vector3 center,Quaternion rotation,float scale)
        {
            loot.localScale = size*scale;
            loot.rotation = rotation;
            loot.position = center-loot.TransformVector(pivot);
        }

        void Release(DamageInfo hit)
        {
            if (!loot) return;
            if (litItem) litItem.SetPropertyBlock(originalLight.isEmpty ? null : originalLight);
            dropping = true;
            released = Time.time;
            start = loot.TransformPoint(pivot);
            initial = loot.rotation;
            releaseScale = loot.localScale.x/size.x;
            if (!body) clearance = pivot.y*loot.lossyScale.y/releaseScale;
            // Prefer a clear spot beside the collapsing puddle.
            var origin = transform.position + Vector3.up*.35f;
            landing = transform.position + Vector3.up*(.012f+clearance);
            for (int i=0; i<=8; i++)
            {
                var end = origin;
                if (i<8) end += Quaternion.Euler(0,45*i,0)*transform.forward*.85f;
                if (i<8 && Physics.SphereCast(origin,.13f,end-origin,out _,.85f,1,QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(end,Vector3.down,out var floor,.92f,1,QueryTriggerInteraction.Ignore) ||
                    floor.normal.y<.75f) continue;
                landing = floor.point + Vector3.up*(.012f+clearance);
                break;
            }
        }

        void LateUpdate()
        {
            if (!loot && !health.IsDead && Time.time>=scanAt) Forage();
            if (!loot) return;
            if (dropping)
            {
                float t = Mathf.Clamp01((Time.time-released)/.57f);
                ShowLoot(start,Mathf.Max(0,1-4*t));
                Pose(Vector3.Lerp(start,landing,t)+Vector3.up*(1.45f*t*(1-t)),
                    Quaternion.Slerp(initial,rest,t),Mathf.Lerp(releaseScale,1,t));
                if (t<1) return;
                loot.SetParent(transform.parent,true);
                foreach (var c in colliders) if (c) c.enabled = true;
                if (pickup) pickup.enabled = true;
                if (body)
                {
                    if (loot.TryGetComponent<PropPhysicsSleep>(out var sleep)) sleep.Wake();
                    body.isKinematic = false;
                    body.collisionDetectionMode = previousDetection;
                    body.WakeUp();
                }
                if (debris) loot.gameObject.AddComponent<DebrisCleanup>();
                loot = null;
                enabled = false;
                return;
            }

            if (hardMeal && !health.IsDead) RollLoot();
            float a = Time.time*1.9f+phase;
            if (MealAge >= .36f && !combat.Infusion && pickup is WeaponPickup weapon)
                combat.Infuse(weapon.weapon);
            float u = Mathf.SmoothStep(0,1,(MealAge-.10f)/.44f);
            var tilt = transform.rotation*Quaternion.Euler(14*Mathf.Cos(a),0,37+16*Mathf.Sin(a))*presentation;
            var center = core.position + (1-.19f*combat.Wound)*(transform.rotation*new Vector3(.205f+.038f*Mathf.Sin(a),-.20f+.024f*Mathf.Cos(a*1.4f),.215f));
            center.y = Mathf.Max(transform.position.y+.20f,center.y);
            ShowLoot(center,u);
            Pose(Vector3.Lerp(start,center,u)+Vector3.up*(.35f*u*(1-u)),
                Quaternion.Slerp(initial,tilt,u),Mathf.Lerp(1,shrink*(1-.14f*combat.Wound),u));
        }
    }
}
