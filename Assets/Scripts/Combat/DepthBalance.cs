using System;
using UnityEngine;

namespace DungeonGen
{
    internal enum FindSource { Common, Elite, Boss, Chest, Armoury, Cache, Wild }
    internal enum Cut { Plain, Swift, Crushing, Keen, Balanced, Long, Piercing, Guarded }
    internal enum Family { Goblin, Kobold, Skeleton, Slime, Beast, Captain, Boss }

    // All curves take absolute dungeon depth. Never use the current player's floor
    // when rolling a second map in the background.
    internal readonly struct DepthBalance
    {
        internal static bool Enabled => !CoopSession.Live && (!Campaign.Active ||
            !(Campaign.Run.legacyCombat || Campaign.Run.legacyLoot || Campaign.Run.legacyPopulation || Campaign.Run.legacyArmoury));
        internal readonly int d;
        internal DepthBalance(int floor)=>d=Mathf.Clamp(floor,1,20);
        internal float T=>(d-1)/19f;
        internal float Chance(FindSource source)=>source switch {
            FindSource.Common=>.045f+.035f*T, FindSource.Elite=>.19f+.11f*T,
            FindSource.Chest=>.25f+.17f*T, FindSource.Armoury=>.65f+.12f*T,
            FindSource.Wild=>.12f+.08f*T, _=>1f };
        internal int Fine=>2+d;
        internal int Weighted=>9+d/2;
        internal int Light=>12+d/2;
        internal Workmanship Grade(int n)=>n<Fine?Workmanship.Fine:n<Fine+Weighted?Workmanship.Weighted:
            n<Fine+Weighted+Light?Workmanship.Lightened:Workmanship.Standard;
        internal static int Unlock(Cut cut)=>cut switch{
            Cut.Swift=>2,Cut.Crushing=>3,Cut.Keen=>4,Cut.Balanced=>5,Cut.Long=>7,
            Cut.Piercing=>8,Cut.Guarded=>11,_=>1};
        internal bool Allows(Cut c,WeaponDefinition w,Workmanship g)
        {
            if(c==Cut.Plain)return true;
            if(d<Unlock(c)||g==Workmanship.Standard)return false;
            if(c==Cut.Keen)return true;
            if(!w.Forgeable)return false;
            return c switch {
                Cut.Long=>!w.TwoHanded && w.form!=WeaponDefinition.Form.Knife,
                Cut.Crushing=>g!=Workmanship.Lightened,
                Cut.Swift or Cut.Balanced=>g!=Workmanship.Weighted,
                Cut.Guarded=>g==Workmanship.Fine && w.form==WeaponDefinition.Form.Greatsword,
                Cut.Piercing=>w.power!=WeaponDefinition.Power.Pierce,_=>false};
        }
        internal WeaponRoll Roll(WeaponDefinition w,System.Random rng)
        {
            var g=Grade(rng.Next(100));
            Cut pick=Cut.Plain;
            int count=0;
            if(g==Workmanship.Fine || rng.NextDouble()<.32+.38*T)
                for(Cut c=Cut.Swift;c<=Cut.Guarded;c++)
                    if(Allows(c,w,g) && rng.Next(++count)==0)pick=c;
            return new WeaponRoll{depth=d,quality=rng.Next(101),grade=g,cut=pick};
        }
        internal void Dress(WeaponPickup p,int seed)
        {
            if(!p || !p.weapon || p.weapon.name==Craftsmanship.LostBlade || p.weapon.name==RuskBlade.Key)return;
            p.roll=Roll(p.weapon,new System.Random(seed));
            p.Dress(p.weapon.Forgeable?p.roll.grade:Workmanship.Standard);
        }
        internal float Life(Family f)=>1+T*(f switch{
            Family.Goblin=>.28f,Family.Kobold=>.51f,Family.Beast=>.38f,Family.Slime=>.58f,
            Family.Captain=>.64f,Family.Boss=>.52f,_=>.48f});
        internal float Force(Family f)=>1+T*(f switch{
            Family.Beast=>.32f,Family.Captain or Family.Boss=>.24f,Family.Kobold=>.46f,_=>.39f});
        internal float Resist(Family f)=>T*(f switch{
            Family.Captain=>.12f,Family.Boss=>.10f,Family.Skeleton=>.075f,Family.Slime=>.06f,_=>0f});
        internal float Pace(Family f)=>1+T*(f is Family.Beast or Family.Kobold?.105f:.055f);
        internal float Reaction=>.165f-.092f*T;
        internal float Read(bool repeat)=>.29f+.33f*T+(repeat && d>=7?Mathf.Min(.14f,.035f*(d-6)):0);
        internal float Reserve=>48+32*T;
        internal float Regen=>8+5*T;
        internal float Counter=>.07f+.35f*T;
        internal float Rest=>1.65f-.65f*T;
        internal static int Weight(WeaponDefinition w,bool heavy)=>!w?0:w.form switch {
            WeaponDefinition.Form.Spear=>heavy?-4:-2,
            WeaponDefinition.Form.Greatsword=>heavy?11:6,
            WeaponDefinition.Form.Halberd=>heavy?8:5,
            WeaponDefinition.Form.Rapier=>heavy?-5:-4,
            WeaponDefinition.Form.Flail=>heavy?5:3,
            _=>w.name=="Pilgrim"?(heavy?-3:-2):0};
        internal float Taken(Family f,float pierce)=>1-Resist(f)*(1-pierce);
        internal float Hit(Family f,float amount,float draw,float max)=>Mathf.Min(max*.48f,amount*Force(f)*(draw<Crit?1.15f:1));
        internal float Crit=>d<7?0:.005f*(d-6);
    }

    [Serializable]
    internal struct WeaponRoll
    {
        public int depth,quality;
        public Workmanship grade;
        public Cut cut;
        internal bool Valid=>depth is >=0 and <=20 && quality is >=0 and <=100 &&
            (uint)grade<=3 && (uint)cut<=7 && depth>=DepthBalance.Unlock(cut) ||
            depth==0 && quality==0 && grade==0 && cut==0;
        internal float Strength=>depth==0?0:.65f+.35f*quality/100f;
        internal float Power=>depth==0?1:1+.019f*(depth-1)+.0014f*(quality-50)+
            (grade switch{Workmanship.Fine=>.085f,Workmanship.Weighted=>.06f,Workmanship.Lightened=>-.015f,_=>0});
        internal float Crit=>depth==0?0:.022f+.002f*depth+(cut==Cut.Keen?.06f*Strength:0);
        internal float Spike=>1.3f+.005f*depth;
        internal float Speed=>1+(cut==Cut.Swift?.09f*Strength:0);
        internal float Reach=>cut==Cut.Long?.105f*Strength:0;
        internal float Stagger=>1+(cut==Cut.Crushing?.16f*Strength:0);
        internal float Pierce=>cut==Cut.Piercing?.38f*Strength:0;
        internal float Guard=>cut==Cut.Guarded?.22f*Strength:0;
        internal int Saving=>cut==Cut.Balanced?Mathf.RoundToInt(2*Strength):0;
        internal float Strike(float spread,float crit,float bonus=0)=>(depth==0?1:.96f+.08f*spread)*(crit<Crit+bonus?Spike:1);
        static readonly string[] names={"Vigil","Black Vesper","Hush","Bellwether","Pale Witness","Night Tithe",
            "Grave Salt","Ashen Vow","Dawnless","Last Rites","Stillwater","Hollow Mercy","Mourner","Quietus",
            "Kingsfall","Iron Psalm","Cold Comfort","Red Wake","Ashfall","Gallows End","Undertow","Requiem","Writ of Ash"};
        internal string Title(WeaponDefinition w)
        {
            if(depth==0 || grade!=Workmanship.Fine)return w.Label;
            int index=depth*31+quality*7+(int)cut*11;
            foreach(char c in w.name)index=(index*31+c)%names.Length;
            return names[index]+" · "+w.Label;
        }
        internal bool Fits(WeaponDefinition w,Workmanship make)=>Valid && (depth==0 ||
            w && make==(w.Forgeable?grade:Workmanship.Standard) && new DepthBalance(depth).Allows(cut,w,grade));
        internal string Detail=>cut switch{
            Cut.Swift=>$"+{(Speed-1)*100:0.#}% speed",
            Cut.Crushing=>$"+{(Stagger-1)*100:0.#}% stagger",
            Cut.Long=>$"+{Reach:0.##}m reach",
            Cut.Piercing=>$"{Pierce*100:0.#}% penetration",
            Cut.Balanced=>$"Up to -{Saving} stamina",
            Cut.Guarded=>$"-{Guard*100:0.#}% block cost",
            _=>$"{Spike:0.00}x crit"};
        internal string Description=>depth==0?"":$"D{depth} {grade} {cut}  {Power:0.00}x  {Crit*100:0.#}% crit";
    }
}
