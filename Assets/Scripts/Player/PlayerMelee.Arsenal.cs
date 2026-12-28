using System.Collections.Generic;
using UnityEngine;
using Form = DungeonGen.WeaponDefinition.Form;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public partial class PlayerMelee
    {
        List<SwingDefinition> baseCombo;
        SwingDefinition baseHeavy;
        internal float StandardHeavyDamage => (baseHeavy ?? heavySwing).damage;
        internal WeaponDefinition Equipped { get; private set; }
        internal Transform Grip { get; private set; }
        internal MoonstringRig BowRig { get; private set; }
        SiegeRig siege;
        float windlass;
        const float FullWindup=.45f;
        internal float MoonDraw(WeaponDefinition w)=>(baseHeavy??heavySwing).duration*w.tempo*FullWindup;
        float DrawFactor=>Equipped && Equipped.form==Form.SpiritBow?
            Bowcraft.Timing(Equipped,HeldWork().rank):1;

        void TickCrossbow()
        {
            bool busy=carry && (carry.IsCarrying || carry.Drinking || carry.PickingLock);
            float step=busy || windlass<=0?0:Time.deltaTime/Bowcraft.Timing(Equipped,HeldWork().rank);
            windlass=Mathf.Max(0,windlass-step);
            bool aim=!busy && Input.GetMouseButton(1) && Cursor.lockState==CursorLockMode.Locked;
            siege.Pose(swordSway,windlass,aim,fov,step);
            if(controller)controller.RequestMoveScale(aim?.56f:windlass>0?.68f:Equipped.moveSpeedMultiplier);
            if(!busy && !suppressLightUntilRelease && Input.GetMouseButtonDown(lightMouseButton) && CanSwing())
                FireCrossbow();
            carriedLastFrame=busy;
            if(busy)suppressLightUntilRelease=Input.GetMouseButton(lightMouseButton);
        }

        bool FireCrossbow()
        {
            if(!siege || windlass>0 || !TryGetComponent<PlayerBow>(out var launcher) ||
                !launcher.FireBolt(Equipped,melee.aimSource,siege.Braced))return false;
            windlass=SiegeRig.Reload;
            siege.Release();
            cameraKick?.Kick(new Vector3(-3.8f,.4f,-1.1f),Vector3.back*.041f);
            return true;
        }
        internal float StringDraw => charging ? Focus :
            swinging && !sweepDone ? Mathf.Clamp01(t/active.windupEnd) : 0;
        internal float Focus => charging ? Mathf.Clamp01(chargeT / heavySwing.windupEnd) : 0;
        internal bool RangedSwing => Equipped && (Equipped.form == Form.SpiritBow ||
            (Equipped.form == Form.Staff && activeIsHeavy));

        // Measure the blade in camera space. The large weapons share a socket
        // with the prison sword, but need a more forward, less upright carry.
        Quaternion restingGrip;
        float edgeRoll,gripRoll;
        bool TurnsEdge => Equipped && (Equipped.TwoHanded || Equipped.form is Form.Sabre or Form.BeardedAxe
            || Equipped.name==Craftsmanship.LostBlade);

        void SetLongGrip(Form form)
        {
            bool bill=form==Form.Halberd;
            var aim=bill?new Vector3(.18f,.64f,.75f):new Vector3(.14f,.76f,.64f);
            var socket=swordSway.RestRotation;
            if(socket==default)socket=swordSway.transform.localRotation;
            // Roll around the haft, leaving the point and hand in place.
            // The hook's edge turns down 82 degrees. The sword shows its inward face.
            Grip.localRotation=Quaternion.Inverse(socket)*Quaternion.LookRotation(-aim,Vector3.left)*Quaternion.Euler(0,0,bill?-58:213);
            Grip.localPosition=Quaternion.Inverse(socket)*new Vector3(-.052f,.036f,0);
        }

        // Angle the handle clear of the vertical chain. Return to the
        // authored striking grip as the windup takes over.
        Vector3 carryPosition,strikePosition;
        Quaternion strikeRotation;
        ViewmodelCollision chainCollision;
        void PoseFlail(float amount)
        {
            Grip.localPosition=Vector3.Lerp(carryPosition,strikePosition,amount);
            Grip.localRotation=Quaternion.Slerp(restingGrip,strikeRotation,amount);
            if(chainCollision)chainCollision.ExtendedTip=Grip.localPosition+Grip.localRotation*Vector3.back*.32f;
        }

        void RollGrip(float amount)
        {
            if(Chain){PoseFlail(amount);return;}
            if(!Grip || !TurnsEdge)return;
            // Roll during the gather, hold the selected edge through contact,
            // then let the grip unwind with the recovery, including a miss.
            float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.84f,amount));
            gripRoll=Mathf.MoveTowardsAngle(gripRoll,edgeRoll*turn,Time.deltaTime*1850);
            Grip.localRotation=restingGrip*Quaternion.AngleAxis(gripRoll,Vector3.forward);
        }

        // Use the motion of the striking part, not the movement of the hilt.
        // The convex edge of both sabres is on -Y. The axe blades are on +Y.
        float EdgeAtContact(SwingDefinition s,bool heavy)
        {
            var form=Equipped.form;
            if(form==Form.Halberd && !heavy && s==lightCombo[0])return 0;
            var socket=swordSway.RestRotation;
            var rest=socket*restingGrip;
            float length=form switch {Form.Sabre=>.59f,Form.BeardedAxe=>.43f,_=>.86f};
            var point=socket*Grip.localPosition+rest*Vector3.back*length;
            Vector3 Tip(float u)
            {
                s.ComputePose(u,out var pos,out var angles,out _);
                return pos+Quaternion.Euler(angles)*point;
            }
            float t0=s.impactT;
            s.ComputePose(t0,out _,out var e,out _);
            var tangent=Quaternion.Inverse(Quaternion.Euler(e)*rest)*(Tip(t0+.01f)-Tip(t0-.01f));
            float roll=Mathf.Atan2(-tangent.x,tangent.y)*Mathf.Rad2Deg;
            if(form is Form.Greatsword or Form.Cut)return Mathf.Repeat(roll+90,180)-90;
            bool reverse=form==Form.Sabre || (form==Form.Halberd && heavy);
            return Mathf.DeltaAngle(0,roll+(reverse?180:0));
        }

        // Author point work in camera space. Converting back through the
        // socket also accounts for haft and basket offsets at every key.
        void AimGrip(Vector3 hand,Vector3 axis,out Vector3 position,out Vector3 angles)
        {
            // PlayerWeaponSlots permits a stats-only weapon with no viewmodel.
            if(!Grip || !swordSway){position=angles=Vector3.zero;return;}
            var rest=swordSway.RestRotation;
            var turn=Quaternion.FromToRotation(rest*restingGrip*Vector3.back,axis);
            position=hand-swordSway.RestPosition-turn*(rest*Grip.localPosition);
            var e=turn.eulerAngles;
            angles=new Vector3(Mathf.DeltaAngle(0,e.x),Mathf.DeltaAngle(0,e.y),Mathf.DeltaAngle(0,e.z));
        }

        void DrivePoint(SwingDefinition s,Vector3 axis,float extension,float gather,float follow)
        {
            // Put the point on the reticle before extending. Travel along
            // the line of the shaft all the way through the damage frame.
            axis.Normalize();
            float length=Grip && Grip.TryGetComponent<MeshFilter>(out var model) && model.sharedMesh
                ? -model.sharedMesh.bounds.min.z : 0;
            var hand=Vector3.forward*extension-Vector3.ProjectOnPlane(axis,Vector3.forward)*length;
            AimGrip(hand,axis,out var contact,out var turn);
            s.windupPosition=contact-axis*gather;
            s.slashPosition=contact+axis*follow;
            s.windupEuler=s.slashEuler=turn;
            s.pointFirst=true;
            s.arcReach=0;
            s.PassThrough(contact,turn);
        }

        bool Hooking => swinging && activeIsHeavy && Equipped && Equipped.form==Form.Halberd;
        internal void CatchWithBill(Health foe,ref DamageInfo hit)
        {
            // Standard damage resolution still checks guards, invulnerability
            // and poise. Pull through locomotion so terrain and bodies stop it.
            if(!Hooking || !foe.TryGetComponent<NpcLocomotion>(out _))return;
            hit.hooked=true;
            var toward=Vector3.ProjectOnPlane(transform.position-foe.transform.position,Vector3.up);
            hit.direction=toward.normalized;
            hit.impulse=Mathf.Clamp((toward.magnitude-1.02f)*9,0,11);
            if(foe.TryGetComponent<OgreBodyLanguage>(out _))hit.impulse*=.25f;
        }

        // Original double axe.
        void AlignAxe()
        {
            if(!Grip || !swordSway || !Equipped || Equipped.form!=Form.Axe)return;
            float roll=48;
            if(swinging && active!=null){
                var rest=swordSway.RestRotation;
                Vector3 Head(float phase){
                    active.ComputePose(phase,out var p,out var e,out _);
                    return p+Quaternion.Euler(e)*rest*(Vector3.back*.56f);
                }
                float hit=active.impactT;
                active.ComputePose(hit,out _,out var angles,out _);
                var local=Quaternion.Inverse(Quaternion.Euler(angles)*rest)*(Head(hit+.015f)-Head(hit-.015f));
                float desired=Mathf.Atan2(-local.x,local.y)*Mathf.Rad2Deg;
                float blend=Mathf.SmoothStep(0,1,t/active.windupEnd)*Mathf.SmoothStep(1,0,Mathf.InverseLerp(active.slashEnd,1,t));
                if(retracting)blend*=Mathf.SmoothStep(1,0,retractProgress);
                roll+=blend*(Mathf.Repeat(desired-roll+90,180)-90);
            }
            Grip.localRotation=Quaternion.AngleAxis(roll,Vector3.forward);
        }

        internal void Arm(WeaponDefinition item, GameObject model)
        {
            baseCombo ??= lightCombo;
            baseHeavy ??= heavySwing;
            lightCombo = baseCombo;
            heavySwing = baseHeavy;
            Grip = model ? model.transform : null;
            Chain = model ? model.GetComponent<FlailRig>() : null;
            riposteUntil=0;
            riposting=false;
            siege = model ? model.GetComponent<SiegeRig>() : null;
            BowRig = null;
            deposits = Vector3.zero;
            bladeRenderer = null;
            comboIndex = 0;
            Equipped = item.form == Form.Original ? null : item;
            var collision=swordSway?swordSway.GetComponent<ViewmodelCollision>():null;
            if(collision)collision.ExtendedTip=null;
            if (!Equipped || baseCombo.Count < 3) return;

            var form = item.form;
            if(siege)
            {
                siege.Pose(swordSway,windlass,false,fov);
                if(collision)collision.ExtendedTip=Grip.localPosition+Grip.localRotation*Vector3.forward*.58f;
                return;
            }
            if (Grip)
            {
                float flip=item.name is "RedTithe" or "BarbedOath" or "BoneOath" or "Adderfang" or "Gutthorn" or "BoneHarvester" ? 180 : 0;
                Grip.localRotation = Quaternion.AngleAxis(flip+(form switch
                {
                    Form.SpiritBow => 0,
                    Form.Staff => 64,
                    Form.Maul => -14,
                    Form.Axe => 48,
                    Form.BeardedAxe => 148,
                    _ => 34
                }), Vector3.forward);
                if(form==Form.BeardedAxe && swordSway)
                {
                    // With the edge down, cant the haft inward so the beard
                    // remains visible beside the handle in first person.
                    var socket=swordSway.RestRotation;
                    Grip.localRotation=Quaternion.Inverse(socket)*Quaternion.Euler(0,-39,0)*socket*Grip.localRotation;
                    Grip.localPosition=Quaternion.Inverse(socket)*new Vector3(.036f,.087f,-.025f);
                }
                if(form==Form.Sabre)
                {
                    // Keep the point of the curved Tripo blade inside the view.
                    var bounds=Grip.GetComponent<MeshFilter>().sharedMesh.bounds;
                    float bend=Mathf.Atan2(bounds.max.y,-bounds.min.z)*Mathf.Rad2Deg;
                    Grip.localRotation*=Quaternion.Euler(-.84f*bend,0,0);
                    if(collision)collision.ExtendedTip=Grip.localPosition+Grip.localRotation*new Vector3(0,bounds.max.y,bounds.min.z);
                }
                if((form is Form.Spear or Form.Rapier) && swordSway)
                {
                    // Keep a visible length of shaft, with the point already
                    // threatening the target instead of resting like a sword.
                    bool spear=form==Form.Spear;
                    var inv=Quaternion.Inverse(swordSway.RestRotation);
                    var axis=spear?new Vector3(.135f,.59f,.80f):new Vector3(.15f,.56f,.81f);
                    Grip.localRotation=inv*Quaternion.LookRotation(-axis,Vector3.left);
                    Grip.localPosition=inv*(spear?new Vector3(-.045f,.10f,-.055f):new Vector3(-.033f,.14f,.013f));
                    var length=-Grip.GetComponent<MeshFilter>().sharedMesh.bounds.min.z;
                    if(collision)collision.ExtendedTip=Grip.localPosition+Grip.localRotation*Vector3.back*length;
                }
                if(Chain && swordSway)
                {
                    var inv=Quaternion.Inverse(swordSway.RestRotation);
                    carryPosition=inv*new Vector3(.084f,.34f,.025f);
                    restingGrip=inv*Quaternion.LookRotation(-new Vector3(-.505f,.79f,.35f),Vector3.left);
                    strikePosition=inv*new Vector3(-.074f,.251f,-.114f);
                    strikeRotation=inv*Quaternion.LookRotation(-new Vector3(.176f,.95f,.32f),Vector3.left);
                    chainCollision=collision;
                    PoseFlail(0);
                }
                if(item.TwoHanded && swordSway)SetLongGrip(form);
                if(item.TwoHanded && collision)
                    collision.ExtendedTip=Grip.localPosition+Grip.localRotation*Vector3.forward*Grip.GetComponent<MeshFilter>().sharedMesh.bounds.min.z;
                restingGrip=Grip.localRotation;
                edgeRoll=gripRoll=0;
                if (form == Form.SpiritBow && swordSway)
                {
                    BowRig=model.GetComponent<MoonstringRig>();
                    if(!BowRig){
                        BowRig=model.AddComponent<MoonstringRig>();
                        BowRig.Bind(this,swordSway);
                    }else BowRig.Align(swordSway);
                }
            }
            bool blunt = form == Form.Axe || form == Form.Maul || form == Form.Staff;
            lightCombo = new List<SwingDefinition>(3);
            for (int i=0; i<3; i++)
            {
                int slot = form switch
                {
                    Form.Thrust or Form.Knife => (i+1)%3,
                    Form.Hook => 2-i,
                    Form.Axe or Form.Maul => i == 1 ? 2 : 0,
                    Form.Greatsword => i==1?2:0,
                    Form.Halberd => i==0?1:0,
                    Form.Staff => (i+1)%3,
                    _ => i
                };
                var swing = baseCombo[slot].Copy();
                Configure(swing, false);
                if (i == 2 && form != Form.SpiritBow)
                {
                    swing.damage += item.ComboBonus;
                    swing.poiseDamage *= 1.25f;
                }
                if (form == Form.Knife)
                {
                    swing.windupPosition *= .75f;
                    swing.slashPosition *= .82f;
                    swing.arcReach += .09f;
                }
                if (blunt && slot == 0)
                {
                    swing.windupPosition = new Vector3(.16f,.39f,-.11f);
                    swing.windupEuler = new Vector3(-55,38,22);
                    swing.slashPosition = new Vector3(-.58f,.16f,.20f);
                    swing.slashEuler = new Vector3(39,-94,-57);
                }
                if (blunt && i == 2 && form != Form.Staff)
                {
                    swing.windupPosition = new Vector3(-.19f,.63f,-.08f);
                    swing.windupEuler = new Vector3(-61,13,5);
                    swing.slashPosition = new Vector3(-.38f,-.09f,.32f);
                    swing.slashEuler = new Vector3(77,-21,-10);
                }
                if (form == Form.Maul)
                {
                    // Drive the flat face through contact on both diagonals and
                    // the overhead finisher. The sword's return cut rolls 110 degrees.
                    swing.windupEuler = i switch
                    {
                        0 => new Vector3(-42,38,18),
                        1 => new Vector3(-21,-65,-17),
                        _ => new Vector3(-57,13,5)
                    };
                    swing.slashEuler = i switch
                    {
                        0 => new Vector3(89,-53,-4),
                        1 => new Vector3(98,46,27),
                        _ => new Vector3(100,-35,4)
                    };
                }
                if (form == Form.SpiritBow) Aim(swing,false);
                if (form == Form.Spear) Thrust(swing,i);
                if (form == Form.Sabre) Cut(swing,i);
                if (item.name==Craftsmanship.LostBlade) OathStroke(swing,i);
                if (item.TwoHanded) LongStroke(swing,i);
                if (form is Form.Flail or Form.Rapier or Form.BeardedAxe) WorkshopStroke(swing,form,i);
                lightCombo.Add(swing);
            }
            heavySwing = baseHeavy.Copy();
            Configure(heavySwing, true);
            if (item.Casts) Aim(heavySwing,true);
            else if (form == Form.Spear) Thrust(heavySwing,3);
            else if (form == Form.Sabre) Cut(heavySwing,3);
            else if (item.name==Craftsmanship.LostBlade) OathStroke(heavySwing,3);
            else if (item.TwoHanded) LongStroke(heavySwing,3);
            else if (form is Form.Flail or Form.Rapier or Form.BeardedAxe) WorkshopStroke(heavySwing,form,3);
            else if (form == Form.Knife || form == Form.Thrust)
            {
                heavySwing.windupPosition = new Vector3(.07f,.21f,-.31f);
                heavySwing.windupEuler = new Vector3(43,53,75);
                heavySwing.slashPosition = new Vector3(-.24f,.46f,.57f);
                heavySwing.slashEuler = new Vector3(32,18,82);
            }
            else if (form == Form.Hook || form == Form.Axe)
            {
                heavySwing.windupPosition = new Vector3(.12f,.63f,-.16f);
                heavySwing.windupEuler = new Vector3(-66,55,38);
                heavySwing.slashPosition = new Vector3(-.71f,.05f,.27f);
                heavySwing.slashEuler = new Vector3(63,-80,-65);
            }

            void LongStroke(SwingDefinition s,int index)
            {
                bool bill=form==Form.Halberd;
                bool heavy=index==3;
                s.windupEnd=heavy?.41f:.25f;
                s.impactT=heavy?.57f:.41f;
                s.slashEnd=heavy?.72f:.60f;
                s.contactArc=.55f;
                s.cooldown=heavy?.15f:.08f;
                s.arcReach=heavy?.18f:.12f;
                s.hitRetractTime+=.06f;
                if(!bill)
                {
                    s.duration=heavy?1.43f:index==2?1.04f:index==1?.89f:.94f;
                    s.windupEnd=heavy?.43f:.32f;
                    s.impactT=heavy?.61f:.50f;
                    s.slashEnd=heavy?.77f:.71f;
                    s.localHitstop=heavy?.155f:.108f;
                    s.hitRetractTime=heavy?.42f:index==2?.35f:.29f;
                    s.recoilDistance=heavy?.065f:.047f;
                    s.swingKickEuler=new Vector3(heavy?-1.45f:-.82f,0,index==1?-1.4f:1.4f);
                }
                if(bill && index==0)
                {
                    // A level point is the safest way to open down a passage.
                    s.duration*=.93f;
                    DrivePoint(s,new(-.235f,.165f,1),1.12f,.62f,.13f);
                }
                else if(bill && heavy)
                {
                    // Pass the spike beside the shoulder, reach over and draw back.
                    s.windupPosition=new(.11f,.42f,-.13f);
                    s.windupEuler=new(4,30,6);
                    s.slashPosition=new(-.23f,-.04f,-.23f);
                    s.slashEuler=new(48,-52,-13);
                    s.contactArc=.62f;
                    s.impactT=.618f;
                    s.slashEnd=.81f;
                    s.sweepRadius=.147f;
                    s.PassThrough(new(.061f,.175f,.39f),new(22,-33,2));
                }
                else if(index==2)
                {
                    s.windupPosition=new(-.06f,.58f,-.09f);
                    s.windupEuler=new(-36,8,7);
                    s.slashPosition=new(-.21f,-.13f,.20f);
                    s.slashEuler=new(76,-27,-12);
                    if(bill)s.duration*=1.12f;
                    s.PassThrough(new(-.075f,.035f,.20f),new(bill?17:24,-24,0));
                }
                else
                {
                    bool returnCut=index==1 && !bill;
                    s.windupPosition=returnCut?new(-.74f,.16f,.02f):new(.085f,heavy?.24f:.36f,-.025f);
                    s.windupEuler=returnCut?new(45,-69,-23):new(heavy?21:5,heavy?71:56,20);
                    s.slashPosition=returnCut?new(.19f,.48f,.18f):new(-.83f,heavy?.26f:.09f,.23f);
                    s.slashEuler=returnCut?new(18,62,36):new(heavy?35:69,heavy?-99:-82,-32);
                    if(returnCut)s.PassThrough(new(-.64f,.12f,.18f),new(29,19,0));
                    else s.PassThrough(new(.04f,.115f,.17f),new(bill?19:25,-38,0));
                    if(bill)s.range-=.22f;
                    else s.cleaveHalfAngle=heavy?48:34;
                }
            }

            void Thrust(SwingDefinition s,int index)
            {
                bool heavy=index==3;
                s.contactArc=.70f;
                s.duration=item.tempo*(heavy?.81f:index==2?.53f:.448f);
                s.windupEnd=heavy?.38f:.22f;
                s.impactT=heavy?.54f:.39f;
                s.slashEnd=heavy?.64f:.54f;
                s.cooldown=heavy?.09f:.028f;
                s.hitRetractTime=(heavy?.247f:index==2?.215f:.175f)*item.tempo;
                s.localHitstop=heavy?.088f:.049f;
                s.range=heavy?item.range+.13f:item.range;
                var axis=index switch {0=>new Vector3(-.22f,.14f,1),1=>new Vector3(-.26f,-.06f,1),
                    2=>new Vector3(-.12f,.23f,1),_=>new Vector3(-.14f,.105f,1)};
                DrivePoint(s,axis,heavy?1.14f:index==2?1.06f:.97f,heavy?.74f:index==2?.50f:.415f,heavy?.13f:.105f);
                s.hitKickEuler=new Vector3(heavy?2.6f:1.28f,0,index==1?.65f:-.52f);
            }
            void Cut(SwingDefinition s,int index)
            {
                // Descending forehand, rising return, then a drawing cut
                // that pulls the curved edge across and back to the body.
                bool back=index==1,finish=index==2,heavy=index==3;
                s.windupEnd=heavy?.37f:.26f;
                s.impactT=heavy?.55f:.44f;
                s.slashEnd=heavy?.73f:.65f;
                s.contactArc=.53f;
                s.windupPosition=back?new(-.59f,.11f,.07f):new(.09f,heavy?.56f:finish?.21f:.38f,-.06f);
                s.windupEuler=back?new(48,-64,-12):new(heavy?-32:finish?23:-7,49,16);
                s.slashPosition=back?new(.12f,.49f,.14f):new(-.63f,finish?.29f:.035f,finish?-.08f:.14f);
                s.slashEuler=back?new(0,58,15):new(heavy?89:finish?40:65,heavy?-45:-64,-21);
                AimGrip(back?new(-.255f,-.21f,.777f):new(.245f,-.18f,.815f),
                    back?new(.428f,.35f,1):new(-.41f,.30f,1),out var p,out var e);
                s.PassThrough(p,e);
                s.hitRetractTime=heavy?.29f:finish?.235f:.18f;
                s.localHitstop=heavy?.104f:.064f;
            }

            void Configure(SwingDefinition s, bool heavy)
            {
                s.damage = heavy ? item.HeavyDamage : item.LightDamage;
                s.range = item.range;
                s.sweepRadius = item.sweepRadius;
                s.poiseDamage = item.poiseDamage * (heavy ? 3.6f : 1);
                s.knockback = item.knockback * (heavy ? 1.7f : 1);
                s.duration *= item.tempo;
                s.hitRetractTime *= item.tempo;
                s.localHitstop *= Mathf.Lerp(1, item.tempo, .6f);
                s.hitKickEuler *= Mathf.Clamp(item.tempo,.8f,1.28f);
                s.name = item.Label + " " + s.name;
            }
            void Aim(SwingDefinition s, bool heavy)
            {
                bool bow = form == Form.SpiritBow;
                s.windupEnd = heavy ? FullWindup : .37f;
                s.impactT = heavy ? .56f : .52f;
                s.slashEnd = .7f;
                s.windupPosition = bow ? new Vector3(-.11f,.16f,.088f) : new Vector3(-.084f,-.025f,.095f);
                s.windupEuler = bow ? new Vector3(-2,2,10) : new Vector3(5,-8,2);
                s.slashPosition = bow ? new Vector3(-.11f,.13f,.04f) : new Vector3(-.24f,.20f,.3f);
                s.slashEuler = bow ? new Vector3(-6,-6,6) : new Vector3(39,-16,10);
                s.arcReach = bow ? 0 : .11f;
            }
        }

        internal float Bonus(Health victim)
        {
            if (!Equipped || !swinging || !victim || victim.IsDead) return 0;
            if (riposting && !bashing && Equipped.form==Form.Rapier) return 9;
            return Equipped.power switch
            {
                Power.Execution => victim.Health01 <= 1f/3 ? Equipped.bonus : 0,
                Power.Pierce => (Equipped.form==Form.Spear ? activeIsHeavy :
                    active.slashPosition.z-active.windupPosition.z>.58f) ? Equipped.bonus : 0,
                Power.Bloom or Power.Rupture => 0, // delivered after contact
                Power.Flame when !activeIsHeavy && Creature(victim) => 0, // reserved for ignition
                _ => Equipped.bonus
            };
        }
    }
}
