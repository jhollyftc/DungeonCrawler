using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        enum Matter { Bone, Gel, Dust, Splinter, Stone, Rubble, CeilingDust, Spark, Silt, Spirit }
        struct Fragment
        {
            public Matter kind;
            public Color tint;
            public Vector3 origin, velocity;
            public float born, lifetime, size, floor, spin, bounce;
        }

        // Oldest-first recycling also bounds the cost of simultaneous kills.
        readonly Fragment[] fragments = new Fragment[384];
        int cursor;
        uint stream = 0x749ab219;
        float Sample()
        {
            stream ^= stream << 13;
            stream ^= stream >> 17;
            stream ^= stream << 5;
            return (stream & 65535) / 65535f;
        }

        // Slimes squash below the capsule and stretch away from its centre.
        // Sample the current skin only on contact. Reuse one buffer across all slimes.
        Mesh gelPose;
        readonly System.Collections.Generic.List<Vector3> gelVertices = new();
        Vector3 GelContact(Health victim, Vector3 point)
        {
            var skin=victim.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh) return victim.transform.position+Y*.25f;
            if (!gelPose) gelPose=new Mesh { name="Slime impact sample" };
            skin.BakeMesh(gelPose, false);
            gelPose.GetVertices(gelVertices);
            // These baked offsets are already in metres. Applying the FBX
            // transform's scale again would magnify the offsets by 220.
            var matrix=Matrix4x4.TRS(skin.transform.position,skin.transform.rotation,Vector3.one);
            // The melee sweep returns the capsule cap for high swings. Bias
            // those misses toward the near face so recoil doesn't leave a
            // floating burst as the crown squashes down.
            var feet=victim.transform.position;
            float height=.447f*victim.transform.lossyScale.y;
            if (point.y>feet.y+height)
                point.y=feet.y+height*.68f;
            var nearest=victim.transform.position+Y*.25f;
            float best=float.PositiveInfinity;
            foreach (var vertex in gelVertices)
            {
                var world=matrix.MultiplyPoint3x4(vertex);
                float distance=(world-point).sqrMagnitude;
                if (distance>=best) continue;
                nearest=world;
                best=distance;
            }
            return nearest;
        }

        void Wound(Health victim, DamageInfo hit)
        {
            var feet = victim.transform.position;
            bool dead = victim.Current <= 0;
            bool gel = victim.TryGetComponent<SlimeBodyLanguage>(out _);
            Color tint = gel && victim.TryGetComponent<SlimeCombat>(out var slime) ? slime.Tint : default;
            if (gel && dead) Spill(feet,tint,victim.transform.lossyScale.y);
            if ((feet-eye).sqrMagnitude>196) return;
            if (victim.TryGetComponent<SpiderHunt>(out _))
            {
                if (victim.LastOutcome == DamageOutcome.None)
                    SpiderBleed(victim,hit,dead);
                return;
            }
            bool ogre = victim.TryGetComponent<OgreBodyLanguage>(out _);
            bool bone = victim.TryGetComponent<SkeletonBodyLanguage>(out _) ||
                        Surface.Of(victim.transform) == SurfaceType.Bone;
            var point = hit.point;
            if ((point-feet).sqrMagnitude>12 || point.y<feet.y+.04f)
                point = feet + Y*(gel ? .31f : ogre ? 1.53f : .84f);
            var cut = hit.direction.normalized;
            if (cut.sqrMagnitude<.01f) cut = victim.transform.forward;
            // Cross cuts carry the spray sideways. A thrust throws some back
            // toward the entry wound, even when the victim continues forward.
            if (victim.LastOutcome == DamageOutcome.None)
            {
                float force = Clamp(.72f + hit.amount*.013f,.77f,1.32f);
                if (gel) point=GelContact(victim,point);
                if (hit.type==DamageType.Melee && hit.instigator &&
                    hit.instigator.TryGetComponent<PlayerMelee>(out var attacker) &&
                    attacker.IsSwinging && attacker.HeavyBlade && !attacker.RangedSwing)
                {
                    // The sweep reports the capsule point nearest the camera. Let the
                    // impact follow the descending blade onto the breastplate.
                    var contact=point+Vector3.ClampMagnitude(cut*.24f,.24f);
                    contact.y=Max(feet.y+.1f,contact.y);
                    Pressure(contact,.79f,false);
                    Spray(Matter.Silt,feet,feet.y,cut,7,.74f,.04f);
                    if(victim.TryGetComponent<SkeletonGuard>(out _))MetalSpray(contact,cut,feet.y,1.08f);
                }
                if (bone || gel)
                    Spray(gel ? Matter.Gel : Matter.Bone,point,feet.y,cut,dead ? 29 : bone ? 12 : 19,force,0,tint);
                else
                {
                    var kind = victim.TryGetComponent<GoblinBodyLanguage>(out _) ? BloodKind.Goblin : BloodKind.Red;
                    Bleed(point,feet,cut,force*(ogre ? 1.18f : 1),dead,hit.type,kind);
                    OpenWound(victim,point,cut,hit,dead,kind);
                }
            }
            if (!dead) return;
            if (gel)
            {
                // Peel away with the blade, then splash as the body flattens.
                Spray(Matter.Gel,Vector3.Lerp(point,feet,.28f),feet.y,cut,16,1.13f,.13f,tint);
                Spray(Matter.Gel,feet+Y*.17f,feet.y,Vector3.zero,22,1.32f,.34f,tint);
                // A lower second surge flattens into a skirt of gel around the impact.
                for (int i=0;i<9;i++)
                {
                    var side=Radial((i+Sample()*.45f)*2*PI/9);
                    Spray(Matter.Gel,feet+side*.24f+Y*.045f,feet.y,side,2,.46f,.42f,tint);
                }
            }
            else if (bone)
            {
                Spray(Matter.Bone,point+cut*.11f,feet.y,cut,9,1.18f,.095f);
                Spray(Matter.Bone,feet+Y*.64f,feet.y,Vector3.zero,18,1.1f,.29f);
            }
        }

        void SplatterGel(Vector3 point, Vector3 normal, Color tint)
        {
            var p=point+normal*.045f;
            float y=Physics.Raycast(p+Y*.05f,Vector3.down,out var floor,3f,1,QueryTriggerInteraction.Ignore)
                ? floor.point.y : p.y-3;
            Spray(Matter.Gel,p,y,normal*.65f,18,1.17f,0,tint);
            Spray(Matter.Gel,p,y,Vector3.zero,7,.66f,.04f,tint);
        }

        void OgreStrike(Vector3 point,float strength,float spread)
        {
            GroundBurst(point,Min(1.6f,strength+spread),0);
        }

        void GroundBurst(Vector3 point,float force,float delay)
        {
            if (force<.25f || (point-eye).sqrMagnitude>144) return;
            Spray(Matter.Stone,point+Y*.032f,point.y,Vector3.zero,RoundToInt(7*force),.62f*force,delay);
            Spray(Matter.Dust,point,point.y,Vector3.zero,RoundToInt(17*force),force,delay);
            Spray(Matter.Dust,point,point.y,Vector3.zero,RoundToInt(8*force),.58f*force,delay+.085f);
        }

        void Spray(Matter kind, Vector3 point, float floor, Vector3 direction, int count, float strength, float delay, Color tint=default, bool trail=false)
        {
            if ((point-eye).sqrMagnitude>196) return;
            bool dust = kind == Matter.Silt || kind == Matter.Dust || kind == Matter.CeilingDust;
            bool radial = direction.sqrMagnitude<.01f;
            for(int i=0;i<count;i++)
            {
                float size = Sample();
                var side = Radial(Sample()*2*PI);
                var fan = radial ? side : side*.56f + direction*(i%3==0 ? -.81f : 1.03f);
                var velocity = fan*(.51f+1.32f*Sample())+Y*(.45f+1.76f*Sample());
                if (dust) velocity = side*(.23f+Sample())+Y*(.16f+.37f*Sample())+direction*.66f;
                velocity *= strength;
                float height = Max(0,point.y-floor);
                fragments[cursor] = new Fragment {
                    kind=kind, tint=tint, origin=dust ? point+side*(strength*.18f) : point,
                    floor=floor+.018f, velocity=velocity,
                    born=Time.time+delay+Sample()*(dust ? .14f : .034f),
                    lifetime=trail ? 2.35f+Sample()*1.6f : dust ? .39f+Sample()*.44f : .4f+Sample()*.49f,
                    size=trail ? .017f+size*.018f : strength*(.009f+size*size*.024f), spin=Sample()*6.28f,
                    bounce=(velocity.y+Sqrt(velocity.y*velocity.y+19.62f*height))/9.81f
                };
                cursor=(cursor+1)%fragments.Length;
            }
        }

        void DrawBursts(float now)
        {
            DrawBlood(now);
            foreach (var f in fragments)
            {
                float t = now-f.born;
                if (t<0 || t>=f.lifetime) continue;
                float age = t/f.lifetime;
                float fade = 1-SmoothStep(0,1,InverseLerp(.6f,1,age));
                var p = f.origin+f.velocity*t;
                if (f.kind == Matter.Silt || f.kind == Matter.Dust || f.kind == Matter.CeilingDust)
                {
                    // A low fan loses speed quickly while the finer suspended dust rolls up.
                    p=f.origin+f.velocity*((1-Exp(-4*t))*.34f);
                    float r=(.082f+f.size*8)*(.43f+age);
                    float opacity=Min(1,t*21)*(1-age)*InverseLerp(.05f,.65f,(p-eye).sqrMagnitude);
                    var a=right*r*1.33f;
                    var b=up*r*(.38f+.62f*age);
                    p+=Y*(.029f+age*age*.095f);
                    if(f.kind==Matter.Silt)
                    {
                        b*=1.72f;
                        Quad(p-a-b,p-a+b,p+a+b,p+a-b,new Color(.224f,.18f,.133f,.33f*opacity),1,-8);
                        continue;
                    }
                    groundLit=f.kind != Matter.CeilingDust;
                    var dustColor=groundLit ? new Color(.33f,.266f,.19f,.54f*opacity)
                                            : new Color(.155f,.14f,.12f,.16f*opacity);
                    Quad(p-a-b,p-a+b,p+a+b,p+a-b,dustColor,1);
                    groundLit=false;
                    continue;
                }
                var v = f.velocity-Y*(9.81f*t);
                p.y -= 4.905f*t*t;
                bool hard = f.kind!=Matter.Gel;
                if (t>f.bounce)
                {
                    float since=t-f.bounce;
                    p -= f.velocity*(since*(hard ? .71f : 1));
                    p.y=f.floor;
                    if (hard) p.y+=Max(0,since*((9.81f*f.bounce-f.velocity.y)*.31f-4.905f*since));
                    else
                    {
                        // Brief wet contact on the ground, then drain away.
                        float width = f.size*(1.3f+Min(1,since*12));
                        var a=Radial(f.spin)*width;
                        var b=Vector3.Cross(Y,a)*.61f;
                        Color stain=f.tint.a>0 ? f.tint*.36f : new Color(.27f,.35f,.016f);
                        stain.a=fade;
                        Quad(p-a-b,p+a-b,p+a+b,p-a+b,stain,.85f);
                        continue;
                    }
                }
                // Prevent a drop crossing the lens from filling the reticle.
                float proximity = InverseLerp(.09f,.65f,(p-eye).sqrMagnitude);
                if (proximity<=0) continue;
                fade*=proximity;
                if(f.kind==Matter.Spirit)
                {
                    p=f.origin+f.velocity*t*.54f+up*(.11f*Sin(age*4));
                    var hue=new Color(.24f,.79f,1.44f,fade*.48f);
                    Glow(p,.049f*fade,hue);
                    Line(p,p-f.velocity*.071f,.006f*fade,hue,0);
                    continue;
                }
                if(f.kind==Matter.Spark)
                {
                    float heat=Max(0,1-2*age);
                    if(heat>0)
                    {
                        var tint=f.tint.a>0?f.tint*1.42f:new Color(3.4f,1.17f+.94f*heat,.23f);
                        tint.a=.94f*heat*fade;
                        Line(p,p-v*.03f,.005f*heat,tint,.1f);
                        Glow(p,.042f*heat,tint);
                    }
                    continue;
                }
                if (hard)
                {
                    float angle=f.spin+Min(t,f.bounce+.19f)*(9+f.spin*3);
                    var axis=(right*Cos(angle)+up*Sin(angle))*f.size*2.09f;
                    var edge=(up*Cos(angle)-right*Sin(angle))*f.size*.54f;
                    bool bone = f.kind==Matter.Bone;
                    if(f.kind==Matter.Rubble){
                        StoneChunk(p,f.size,angle,f.spin,fade);
                        continue;
                    }
                    if (f.kind==Matter.Stone)
                    {
                        var tip=axis*.54f;
                        var bevel=edge*1.32f;
                        groundLit=true;
                        Quad(p-tip,p+bevel,p+tip,p+tip*.32f-bevel*.47f,new Color(.34f,.31f,.27f,fade));
                        Quad(p-tip,p+tip*.32f-bevel*.47f,p+tip,p-bevel,new Color(.095f,.088f,.082f,fade));
                        groundLit=false;
                        continue;
                    }
                    if (bone)
                    {
                        // Broad broken planes with a darker, porous cut edge.
                        groundLit=true;
                        var tip=axis*(.38f+.28f*Abs(Sin(f.spin)));
                        var rim=edge*1.6f;
                        Color ivory=Color.Lerp(new Color(.19f,.141f,.088f,fade),new Color(.33f,.265f,.184f,fade),Abs(Cos(f.spin)));
                        Quad(p-tip,p-tip*.36f+rim,p+tip,p+tip*.4f-rim*.52f,ivory);
                        Quad(p-tip,p+tip*.4f-rim*.52f,p+tip*.26f-rim,p-tip*.78f-rim*.59f,new Color(.073f,.049f,.031f,fade));
                        groundLit=false;
                        continue;
                    }
                    Color face=new Color(.36f,.16f,.054f,fade);
                    Quad(p-axis,p+edge,p+axis,p+axis*.3f-edge*.16f,face);
                    face.r*=.48f; face.g*=.42f; face.b*=.37f;
                    Quad(p-axis,p+axis*.3f-edge*.16f,p+axis,p-edge,face);
                }
                else
                {
                    var radius=f.size*1.28f*Lerp(.5f,1,proximity);
                    Color liquid=f.tint.a>0 ? f.tint*.34f : new Color(.23f,.33f,.006f);
                    liquid.a=.97f*fade;
                    Line(p,p-Vector3.ClampMagnitude(v,3.2f)*.022f,radius,liquid,.09f);
                    // A closed silhouette keeps the viscous beads round
                    // even against the darkest walls.
                    var a=right*(radius*.88f);
                    var b=up*radius;
                    Quad(p-a,p-a*.71f+b*.71f,p+a*.71f+b*.71f,p+a,liquid);
                    Quad(p-a,p-a*.71f-b*.71f,p+a*.71f-b*.71f,p+a,liquid);
                    Quad(p-a*.71f+b*.71f,p+b,p+b,p+a*.71f+b*.71f,liquid);
                    Quad(p-a*.71f-b*.71f,p-b,p-b,p+a*.71f-b*.71f,liquid);
                    Color glow=f.tint.a>0 ? f.tint*.56f : new Color(.46f,.59f,.04f);
                    Color shine=f.tint.a>0 ? Color.Lerp(glow,Color.white,.55f) : new Color(.81f,.86f,.17f);
                    glow.a=fade*.7f;
                    shine.a=fade;
                    Glow(p,radius*.95f,glow);
                    Glow(p+up*radius*.36f-right*radius*.22f,radius*.53f,shine);
                }
            }
        }

        // Sample in camera space so looking around never draws a slash.
        struct BladeFrame
        {
            public Vector3 tip, heel;
            public float time;
        }
        readonly BladeFrame[] samples = new BladeFrame[48];
        int sampleCount;
        Mesh trailMesh;
        MeshRenderer ribbon;
        PlayerMelee melee;
        MeshFilter weapon;
        Vector3 localTip, localHeel;

        Renderer shield;
        float shieldUntil;

        Vector3 ShieldPoint()
        {
            // Local bounds follow the guard pose even when the camera pitches.
            // Project the upper rim onto a plane beyond the shield. The
            // viewmodel depth buffer then hides the centre of the burst.
            var t=shield.transform;
            var bounds=shield.localBounds;
            var center=t.TransformPoint(bounds.center);
            var e=bounds.extents;
            var forward=Vector3.Cross(right,up);
            float depth=Vector3.Dot(center-eye,forward);
            Vector3 rim=Vector3.zero;
            for (int i=0;i<3;i++)
            {
                var axis=t.TransformVector((i==0 ? Vector3.right : i==1 ? Y : Vector3.forward)*e[i]);
                depth+=Abs(Vector3.Dot(axis,forward));
                if (Abs(Vector3.Dot(axis,up))>Vector3.Dot(rim,up))
                    rim=axis*Sign(Vector3.Dot(axis,up));
            }
            var ray=center+rim*.99f+right*.037f-eye;
            return eye+ray*((depth+.012f)/Max(.01f,Vector3.Dot(ray,forward)));
        }

        bool BindShield(PlayerMelee player)
        {
            if (!player.shieldSway) return false;
            shield = player.shieldSway.GetComponentInChildren<MeshRenderer>();
            if (!shield) return false;
            shieldUntil = Time.time + .43f;
            return true;
        }

        void Viewmodel(Camera cam, float now)
        {
            if (ribbon) ribbon.enabled = false;
            if (!melee) melee=cam.GetComponentInParent<PlayerMelee>();
            bool thrust=melee && melee.isActiveAndEnabled && now-melee.BashLaunchTime<.45f;
            if(thrust && (!shield || !shield.gameObject.activeInHierarchy))BindShield(melee);
            bool guarding=(thrust || now<shieldUntil) && shield && shield.gameObject.activeInHierarchy;
            bool cutting=melee && melee.isActiveAndEnabled && melee.IsSwinging && melee.swordSway;
            bool enchanted=melee && melee.isActiveAndEnabled && melee.Equipped && melee.Grip &&
                melee.Grip.gameObject.activeInHierarchy && Luminous(melee.Equipped.power);
            if (!cutting) sampleCount=0;
            float wet=0;
            var blade=melee && melee.isActiveAndEnabled ? melee.WetBlade(out wet) : null;
            if (!guarding && !cutting && !enchanted && !blade && !hasDrips) return;
            if (!ribbon)
            {
                var child = new GameObject("Sword afterimage");
                child.transform.SetParent(transform,true);
                trailMesh=new Mesh { name="Blade sweep" };
                trailMesh.MarkDynamic();
                child.AddComponent<MeshFilter>().sharedMesh=trailMesh;
                ribbon=child.AddComponent<MeshRenderer>();
                ribbon.sharedMaterial=material;
                ribbon.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                ribbon.receiveShadows=false;
                ribbon.enabled=false;
            }
            if (guarding)
            {
                ribbon.gameObject.layer=shield.gameObject.layer;
                DrawHits(now,true);
                if(thrust)DrawBash(now);
            }
            if (cutting && !melee.RangedSwing) Blade(cam,now);
            if (enchanted) DrawFocus(now);
            if (blade || hasDrips) DrawBladeDrips(blade,wet,now);
            if (vertices.Count==0) return;
            trailMesh.Clear();
            trailMesh.SetVertices(vertices); trailMesh.SetColors(colors); trailMesh.SetUVs(0,uv);
            trailMesh.SetTriangles(indices,0);
            ribbon.enabled=true;
            vertices.Clear(); indices.Clear(); colors.Clear(); uv.Clear();
        }

        void DrawBash(float now)
        {
            float force=melee.QuickPush?.42f:.62f+.38f*melee.BashPower;
            float t=Clamp01((now-melee.BashLaunchTime)/(.13f+.16f*force));
            if(t>=1)return;
            var rim=ShieldPoint();
            float scale=Clamp((rim-eye).magnitude,.23f,.82f);
            // Two broken sheets of air shear sideways along the moving rim.
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<16;i++)
            {
                float u=i/16f;
                float sweep=u*.59f+t*.56f;
                float fade=Sin(PI*u)*Sin(PI*t)*force;
                float spread=side*(sweep+.032f*Sin(i*.9f+t*6+side));
                var p=rim+scale*(right*spread*.59f+up*(.04f+.14f*t-.38f*sweep*sweep));
                var a=(right*side-up*sweep)*(.097f*scale);
                var b=up*(scale*(.033f+.026f*Sin(i*.72f+side+t*5)));
                Quad(p-a-b,p-a+b,p+a+b,p+a-b,new Color(.56f,.54f,.48f,.16f*fade),1);
            }
        }

        void Blade(Camera cam,float now)
        {
            var chain=melee.Chain;
            if (!chain && (!weapon || !weapon.gameObject.activeInHierarchy || (melee.Grip && weapon.transform!=melee.Grip)))
            {
                weapon=melee.Grip ? melee.Grip.GetComponentInChildren<MeshFilter>() :
                    melee.swordSway.GetComponentInChildren<MeshFilter>();
                sampleCount=0;
                if (!weapon || !weapon.sharedMesh) return;
                var bounds=weapon.sharedMesh.bounds;
                var e=bounds.extents;
                var axis = e.z>=Max(e.x,e.y) ? Vector3.forward*e.z :
                    e.x>=e.y ? Vector3.right*e.x : Vector3.up*e.y;
                if (Vector3.Dot(axis,bounds.center)<0) axis=-axis;
                localTip=bounds.center+axis*.97f;
                localHeel=bounds.center+axis*.03f;
                if(melee.Equipped && melee.Equipped.form==WeaponDefinition.Form.Sabre)
                {
                    localTip.y=bounds.max.y;
                    localHeel.y=0;
                }
            }
            var moving=chain ? chain.Head : weapon.transform;
            if(!moving)return;
            ribbon.gameObject.layer=moving.gameObject.layer;
            var view=cam.transform;
            float lifetime=melee.HeavyBlade ? .102f : .074f;
            var edge=melee.Equipped ? melee.Equipped.Element : WeaponDefinition.Edge.None;
            if(edge!=WeaponDefinition.Edge.None) lifetime=melee.HeavyBlade?.245f:.188f;
            int keep=0;
            for(int j=0;j<sampleCount;j++)
                if(now-samples[j].time<lifetime) samples[keep++]=samples[j];
            sampleCount=keep;
            if(melee.BladeMoving && Time.deltaTime>0)
            {
                var map=view.worldToLocalMatrix*moving.localToWorldMatrix;
                if (sampleCount==samples.Length)
                {
                    System.Array.Copy(samples,1,samples,0,--sampleCount);
                }
                samples[sampleCount++]=new BladeFrame {tip=map.MultiplyPoint3x4(chain ? Vector3.back*.14f : localTip),
                    heel=map.MultiplyPoint3x4(chain ? Vector3.forward*.02f : localHeel),time=now};
            }
            for(int j=1;j<sampleCount;j++)
            {
                var a=samples[j-1];
                var b=samples[j];
                if(edge!=WeaponDefinition.Edge.None)
                {
                    ElementSweep(view,a,b,now,lifetime,edge);
                    continue;
                }
                var ta=view.TransformPoint(a.tip);
                var tb=view.TransformPoint(b.tip);
                float opacity=Clamp01(1-(now-a.time)/lifetime)*Clamp01((ta-tb).magnitude/Max(.001f,(b.time-a.time)*6));
                if (opacity<.02f || a.tip.z<.03f || b.tip.z<.03f) continue;
                var ha=view.TransformPoint(a.heel);
                var hb=view.TransformPoint(b.heel);
                for(int k=0;k<5;k++)
                {
                    float band=k*.2f;
                    Quad(Vector3.Lerp(ha,ta,band),Vector3.Lerp(hb,tb,band),
                        Vector3.Lerp(hb,tb,band+.2f),Vector3.Lerp(ha,ta,band+.2f),
                        new Color(.45f,.39f,.26f,opacity*(.01f+.11f*band*band)));
                }
                Line(ta,tb,.0021f,new Color(1.25f,.96f,.51f,opacity*.57f));
            }
        }
    }
}
