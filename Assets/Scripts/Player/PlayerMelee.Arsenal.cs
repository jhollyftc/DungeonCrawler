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
        internal WeaponDefinition Equipped { get; private set; }
        internal Transform Grip { get; private set; }
        internal MoonstringRig BowRig { get; private set; }
        internal float StringDraw => charging ? Focus :
            swinging && !sweepDone ? Mathf.Clamp01(t/active.windupEnd) : 0;
        internal float Focus => charging ? Mathf.Clamp01(chargeT / heavySwing.windupEnd) : 0;
        internal bool RangedSwing => Equipped && (Equipped.form == Form.SpiritBow ||
            (Equipped.form == Form.Staff && activeIsHeavy));

        // The double axe's cutting edges are +/- mesh Y. Roll the nearer
        // edge into the tangent traced by the centre of the head at contact.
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
            BowRig = null;
            deposits = Vector3.zero;
            bladeRenderer = null;
            comboIndex = 0;
            Equipped = item.form == Form.Original ? null : item;
            if (!Equipped || baseCombo.Count < 3) return;

            var form = item.form;
            if (Grip)
            {
                float flip=item.name is "RedTithe" or "BarbedOath" or "BoneOath" or "Adderfang" or "Gutthorn" or "BoneHarvester" ? 180 : 0;
                Grip.localRotation = Quaternion.AngleAxis(flip+(form switch
                {
                    Form.SpiritBow => 0,
                    Form.Staff => 64,
                    Form.Maul => -14,
                    Form.Axe => 48,
                    _ => 34
                }), Vector3.forward);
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
                    Form.Staff => (i+1)%3,
                    _ => i
                };
                var swing = baseCombo[slot].Copy();
                Configure(swing, false);
                if (i == 2 && form != Form.SpiritBow)
                {
                    swing.damage += 2;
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
                lightCombo.Add(swing);
            }
            heavySwing = baseHeavy.Copy();
            Configure(heavySwing, true);
            if (item.Casts) Aim(heavySwing,true);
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

            void Configure(SwingDefinition s, bool heavy)
            {
                s.damage = heavy ? item.heavyDamage : item.damage;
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
                s.windupEnd = heavy ? .45f : .37f;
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
            return Equipped.power switch
            {
                Power.Execution => victim.Health01 <= 1f/3 ? Equipped.bonus : 0,
                Power.Pierce => active.slashPosition.z - active.windupPosition.z > .58f ? Equipped.bonus : 0,
                Power.Bloom or Power.Rupture => 0, // delivered after contact
                Power.Flame when !activeIsHeavy && Creature(victim) => 0, // reserved for ignition
                _ => Equipped.bonus
            };
        }
    }
}
