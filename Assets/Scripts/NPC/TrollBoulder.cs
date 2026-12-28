using UnityEngine;

namespace DungeonGen
{
    public sealed partial class OgreBodyLanguage
    {
        TrollBoulder boulder;
        Transform quarry;
        Vector3 pickup, aimPoint;
        float ThrowTime => cancelling ? cancelledAt : AttackAge;

        internal bool BeginHurl(Transform target)
        {
            var site=transform.position+transform.forward*.68f;
            if(!Physics.Raycast(site+Vector3.up*.75f,Vector3.down,out var hit,1.35f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                hit.normal.y<.68f || Mathf.Abs(hit.point.y-transform.position.y)>.16f ||
                !hit.collider.GetComponentInParent<LimestoneGrotto>())return false;
            var cave=hit.collider.GetComponentInParent<LimestoneGrotto>();
            pickup=hit.point+Vector3.up*.235f;
            quarry=target;
            aimPoint=target.position;
            boulder=TrollBoulder.Create(gameObject,cave,pickup);
            if(TryAttack(Attack.Hurl))return true;
            DropBoulder();
            return false;
        }

        void DropBoulder()
        {
            if(boulder)Destroy(boulder.gameObject);
            boulder=null;
            quarry=null;
        }

        const float SetGrip=.72f, BreakFree=.94f;
        Vector3 stoneCenter, releasePoint, launchVelocity;
        Quaternion stoneRotation;
        Vector3 leftClavicle, rightClavicle;
        float grip;

        // Evaluate once after the trunk pose. Project the shared grip into the reach
        // of both arms, so neither elbow can pull its palm away from the load.
        float ShoulderLift(float t) => 4+35*Hold(t,2.11f,2.32f,2.53f,2.84f);
        float ShoulderDrive(float t) => 32*Hold(t,.18f,.62f,1.12f,1.55f)
            +33*Hold(t,2.28f,2.48f,2.57f,2.91f);

        void PrepareLift()
        {
            float t=ThrowTime;
            grip=Hold(t,.33f,SetGrip,ContactTime+.01f,ContactTime+.19f)*attackWeight;
            float pull=Ease(BreakFree,1.48f,t);
            float clean=Ease(1.48f,2.16f,t);
            float pitch=48-55*pull-76*clean+22*Ease(2.22f,2.445f,t)+89*Ease(ContactTime+.04f,2.81f,t);
            stoneRotation=basis*Quaternion.Euler(pitch,0,0);
            Vector3 local=transform.InverseTransformPoint(pickup);
            local=Vector3.Lerp(local,new Vector3(0,1.01f,.59f),pull);
            local.y-=.106f*Hold(t,1.07f,1.28f,1.38f,1.54f);
            local.z+=.076f*Hold(t,1.08f,1.27f,1.4f,1.58f);
            local.y-=.052f*Hold(t,1.33f,1.52f,1.57f,1.78f);
            local=Vector3.Lerp(local,new Vector3(0,2.39f,-.18f),clean);
            // Carry the stone out past the long muzzle before lifting it over the brow.
            local.z+=.56f*Mathf.Sin(Mathf.PI*clean);
            local.y+=.11f*Hold(t,1.74f,1.95f,2.025f,2.2f);
            stoneCenter=transform.TransformPoint(local);
            // Finish the two-handed push on the same tangent used by the projectile.
            const float driveTime=.13f;
            stoneCenter+=transform.forward*(.23f*Ease(2.2f,ContactTime-driveTime,t));
            float age=t-ContactTime;
            if(age>=-driveTime)
            {
                releasePoint=transform.TransformPoint(new Vector3(0,2.325f,.55f));
                launchVelocity=TrollBoulder.Trajectory(releasePoint,aimPoint);
                float u=Mathf.Clamp01(1+age/driveTime);
                float drop=Ease(.12f,.71f,u);
                stoneCenter=Vector3.Lerp(stoneCenter,releasePoint,u*u*(3-2*u))
                    +Vector3.up*((releasePoint.y-stoneCenter.y)*(drop-u*u*(3-2*u)))
                    -launchVelocity*(driveTime*u*u*(1-u));
                if(age>0)
                {
                    stoneCenter+=launchVelocity*(.018f*(1-Mathf.Exp(-age/.018f)));
                    stoneCenter=Vector3.Lerp(stoneCenter,transform.TransformPoint(new Vector3(0,.91f,1.38f)),
                        Ease(.024f,.325f,age));
                }
            }
            // Clear the brow before driving forward, returning to the release tangent.
            stoneCenter+=Vector3.up*(.07f*Hold(t,2.19f,2.36f,2.432f,ContactTime-.019f));
            // Set the clavicles before measuring reach. While the rock is grounded,
            // settle the body onto the grip. Once free, let both arms guide it.
            float protract=ShoulderDrive(t);
            // The shoulder girdle slides up the ribs during the overhead push.
            var shrug=basis*new Vector3(0,.075f,.068f)*(Hold(t,2.16f,2.36f,2.535f,2.8f)*attackWeight);
            bones[4].position+=shrug;
            bones[9].position+=shrug;
            for(int i=0;i<2;i++)bones[4+i*5].localRotation=Quaternion.Euler(0,(1-2*i)*protract,(2*i-1)*ShoulderLift(t));
            float settle=0;
            for(int i=0;i<2;i++){
                int arm=5+i*5;
                Vector3 anchor=stoneCenter+stoneRotation*new Vector3(i==0?-.302f:.302f,0,-.14f);
                Vector3 delta=anchor-bones[arm].position;
                float reach=bones[arm+1].localPosition.magnitude+bones[arm+2].localPosition.magnitude-.009f;
                float airborne=Ease(BreakFree,1.17f,t);
                var correction=Vector3.ClampMagnitude(delta,reach)-delta;
                stoneCenter+=correction*airborne;
                settle=Mathf.Max(settle,correction.y*(1-airborne));
            }
            bones[0].position-=Vector3.up*(Mathf.Min(.115f,settle*1.1f)*Hold(t,.54f,.67f,1.15f,1.3f)*attackWeight);
        }

        void HurlTorso()
        {
            float t=ThrowTime;
            float dig=Hold(t,.03f,.66f,.95f,1.56f);
            float lap=Hold(t,1.03f,1.46f,1.58f,1.94f);
            float arch=Hold(t,1.58f,2.09f,2.18f,2.58f);
            float cast=Ease(2.355f,2.8f,t);
            float pitch=106*dig+24*lap-18*arch+54*cast-13*Ease(2.72f,3.05f,t);
            float depth=Mathf.Clamp(.18f-(pickup.y-transform.position.y-.22f),.09f,.31f);
            var delta=new Vector3(.045f*lap-.067f*cast,-depth*dig-.188f*lap-.145f*cast,
                -.095f*dig-.092f*lap-.045f*arch+.16f*cast);
            bones[0].localPosition=Vector3.Lerp(bones[0].localPosition,pelvis+delta,attackWeight);
            BlendLocal(0,0,7*arch-15*cast,0);
            BlendLocal(1,pitch*.63f,-5*arch+9*cast,3*lap);
            BlendLocal(2,pitch*.37f,-2*arch+6*cast,-3*lap);
            BlendLocal(3,-pitch*.61f+9*dig+9*Hold(t,2.24f,2.41f,2.5f,2.76f),0,0);
        }

        void HurlArm(int arm,int side)
        {
            float t=ThrowTime;
            float spread=.302f+.14f*(1-grip)+.23f*Ease(ContactTime,ContactTime+.16f,t);
            BlendLocal(arm,0,-side*ShoulderDrive(t),side*ShoulderLift(t));
            var target=stoneCenter+stoneRotation*new Vector3(side*spread,0,-.14f);
            float reach=Hold(t,.045f,.57f,ContactTime+.12f,3.37f);
            float brace=Hold(t,.82f,1.5f,2.1f,2.48f);
            Reach(arm,target,new Vector3(side*.79f,-.19f-.94f*brace,-.86f),reach*attackWeight);
        }

        void Reach(int arm,Vector3 target,Vector3 pole,float amount)
        {
            var a=bones[arm+1].localRotation;
            var b=bones[arm+2].localRotation;
            Solve(arm+1,target,pole);
            bones[arm+1].localRotation=Quaternion.Slerp(a,bones[arm+1].localRotation,amount);
            bones[arm+2].localRotation=Quaternion.Slerp(b,bones[arm+2].localRotation,amount);
        }

        // Preserve the IK endpoints. The leather cuff follows a portion of the
        // hand's roll and the shoulder cap bridges the clavicle and upper arm.
        void SupportArm(int i)
        {
            int arm=4+5*i, helper=30+3*i;
            var upper=bones[arm+1];
            var fore=bones[arm+2];
            var wrist=bones[arm+3];
            var cap=bones[helper];
            cap.rotation=Quaternion.Slerp(bones[arm].rotation,upper.rotation,.5f);
            bones[helper+1].rotation=Quaternion.Slerp(upper.rotation,fore.rotation,.5f);
            var cuff=bones[helper+2];
            cuff.rotation=Quaternion.Slerp(fore.rotation,wrist.rotation,.51f);
            Vector3 offset=wrist.localPosition*.14f;
            cuff.position=wrist.position-fore.rotation*offset+cuff.rotation*offset;
        }

        void TrollHand(int arm,int side,float breath)
        {
            int i=side>0?1:0;
            var wrist=bones[arm+3];
            Vector3 fore=(wrist.position-bones[arm+2].position).normalized;
            Vector3 along=new Vector3(.5f*side,-.5f,.707107f);
            Vector3 span=new Vector3(.57f*side,.8f,.162f);
            Quaternion bind=bones.Length>=30?Quaternion.LookRotation(Vector3.right*side,Vector3.forward):Quaternion.LookRotation(along,span);
            var dir=Vector3.Slerp(fore,-transform.up,.21f*(1-attackWeight));
            Vector3 thumb=Vector3.Cross(dir,transform.right);
            thumb+=transform.up*(.25f+.52f*Mathf.Abs(Vector3.Dot(dir,transform.right)));
            var frame=Quaternion.LookRotation(dir,thumb);
            if(bones.Length==36)
            {
                // Transport the palm with the forearm instead of rebuilding roll from
                // world up. The bounded thumb bias cannot flip when the arm goes vertical.
                var lower=bones[arm+2].rotation;
                var natural=Quaternion.FromToRotation(lower*(Vector3.right*side),dir)*lower*bind;
                float twist=Vector3.Dot(dir,Vector3.Cross(natural*Vector3.up,thumb.normalized));
                frame=Quaternion.AngleAxis(43*twist,dir)*natural;
            }
            bool lifting=CurrentAttack==Attack.Hurl;
            float wrap=lifting?grip:0;
            if(lifting)frame=Quaternion.Slerp(frame,stoneRotation,wrap);
            wrist.rotation=frame*Quaternion.Inverse(bind);
            bones[arm+4].localRotation=Quaternion.identity;
            float fist=.48f+.045f*breath+.13f*run;
            if(Attacking)fist=Mathf.Lerp(fist,lifting?0:side>0?1f:.83f,attackWeight);
            skin.SetBlendShapeWeight(9+i,100*fist*(1-wrap));
            skin.SetBlendShapeWeight(11+i,100*wrap);
        }

        // Match the three poses used for the skinned-space deformation solve.
        // Fade with the interrupted attack so no bulge survives a stagger or death.
        void CorrectLift()
        {
            if(bones.Length!=36 || skin.sharedMesh.blendShapeCount<16)return;
            float t=ThrowTime;
            float weight=CurrentAttack==Attack.Hurl && !Falling ? 100f*attackWeight : 0;
            float over=Ease(2.15f,2.375f,t);
            float push=Ease(2.375f,2.5f,t);
            skin.SetBlendShapeWeight(13,weight*Ease(1.79f,2.15f,t)*(1-over));
            skin.SetBlendShapeWeight(14,weight*over*(1-push));
            skin.SetBlendShapeWeight(15,weight*push*(1-Ease(2.5f,2.74f,t)));
        }

        void UpdateBoulder()
        {
            if(!boulder)return;
            if(cancelling || CurrentAttack!=Attack.Hurl || !quarry || Incapacitated){DropBoulder();return;}
            if(ThrowTime<2.04f)
            {
                var aim=transform.InverseTransformPoint(quarry.position);
                if(aim.z>2.8f && Mathf.Abs(aim.x)<aim.z*.32f)aimPoint=quarry.position;
            }
            boulder.transform.rotation=stoneRotation;
            if(ThrowTime<BreakFree)return;
            if(ThrowTime<ContactTime){boulder.Lift(stoneCenter);return;}
            boulder.Lift(releasePoint);
            boulder.Launch(launchVelocity,ThrowTime-ContactTime);
            boulder=null;
            quarry=null;
        }
    }

    // A swept projectile stays independent of the thrower's death or stagger.
    public sealed class TrollBoulder : MonoBehaviour
    {
        GameObject owner;
        Mesh stone;
        DungeonEffects effects;
        bool lifted, flying;
        Vector3 velocity;
        const float Gravity=13;
        internal static TrollBoulder Create(GameObject source,LimestoneGrotto cave,Vector3 point)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name="Torn limestone";
            var collider=go.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            go.transform.SetParent(cave.transform,true);
            go.transform.position=point;
            go.transform.localScale=new Vector3(.54f,.54f,.54f);
            var rock=go.AddComponent<TrollBoulder>();
            rock.owner=source;
            rock.effects=cave.GetComponentInParent<DungeonVisualizer>()?.GetComponentInChildren<DungeonEffects>();
            go.GetComponent<MeshRenderer>().sharedMaterial=cave.GetComponent<MeshRenderer>().sharedMaterial;
            rock.stone=go.GetComponent<MeshFilter>().mesh;
            var vertices=rock.stone.vertices;
            for(int i=0;i<vertices.Length;i++){
                var p=vertices[i];
                // Preserve both grip faces while breaking up the exposed silhouette.
                float rough=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.12f,Mathf.Abs(p.x)));
                p*=1+(.028f+.125f*rough)*Mathf.Sin(p.x*11+p.z*7)*Mathf.Cos(p.y*14);
                p.z=Mathf.Clamp(p.z,-.455f,.465f);
                p.y=Mathf.Clamp(p.y,-.445f,.46f);
                vertices[i]=p;
            }
            rock.stone.vertices=vertices;
            rock.stone.RecalculateNormals();
            rock.stone.RecalculateBounds();
            return rock;
        }

        void OnDestroy(){if(stone)Destroy(stone);}

        void Crack(bool impact)
        {
            if(effects)effects.Scree(transform.position-Vector3.up*.18f,impact);
            var sound=owner ? owner.GetComponent<CreatureAudio>() : null;
            AudioClip crack = sound ? (impact ? sound.stoneImpact : sound.stoneBreak) : null;
            if (!crack) crack = Resources.Load<AudioClip>("Feedback/Collapse");
            OneShotAudioPool.Play(crack,transform.position,
                impact?.71f:.48f,impact?1.04f:.96f,sound ? sound.combatBus : null,AudioSpatial.Default);
        }

        internal void Lift(Vector3 point)
        {
            if(!lifted){lifted=true;Crack(false);}
            transform.position=point;
        }

        internal static Vector3 Trajectory(Vector3 origin,Vector3 target)
        {
            var delta=target-origin;
            float duration=Mathf.Clamp(delta.magnitude/11,.42f,1.18f);
            return delta/duration+Vector3.up*(Gravity*.5f*duration);
        }

        internal void Launch(Vector3 initialVelocity,float elapsed)
        {
            velocity=initialVelocity;
            flying=true;
            owner.GetComponent<CreatureAudio>()?.Swing();
            Destroy(gameObject,3);
            Advance(elapsed);
        }

        void Update()
        {
            if(flying)Advance(Time.deltaTime);
        }

        void Advance(float dt)
        {
            var step=velocity*dt-Vector3.up*(Gravity*.5f*dt*dt);
            velocity.y-=Gravity*dt;
            if(step.sqrMagnitude<1e-10f)return;
            if(Physics.SphereCast(transform.position,.225f,step.normalized,out var hit,step.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                transform.position+=step.normalized*hit.distance;
                var victim=hit.collider.GetComponentInParent<Health>();
                if(victim && victim.gameObject!=owner)
                    victim.TakeDamage(new DamageInfo{amount=24,point=hit.point,direction=step.normalized,
                        instigator=owner,type=DamageType.Projectile,impulse=5,poiseDamage=32});
                Crack(true);
                Destroy(gameObject);
                return;
            }
            transform.position+=step;
            transform.Rotate(450*dt,120*dt,0,Space.World);
        }
    }
}
