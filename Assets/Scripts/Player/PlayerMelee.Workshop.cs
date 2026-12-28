using UnityEngine;
using Form=DungeonGen.WeaponDefinition.Form;

namespace DungeonGen
{
    public partial class PlayerMelee
    {
        internal FlailRig Chain { get; private set; }
        float riposteUntil;
        bool riposting;

        // A flail catches the far side of a raised guard. The guard still
        // intercepts some force. A fully wound strike already breaks guard.
        internal static bool WrapsGuard(in DamageInfo hit)=>hit.type==DamageType.Melee && hit.instigator &&
            hit.instigator.TryGetComponent<PlayerMelee>(out var player) && player.Chain &&
            player.swinging && !player.bashing;

        internal FlailMotion ChainMotion(out float frame)
        {
            frame=0;
            if(!swinging || retracting || active?.flail==null || t<active.windupEnd || t>active.slashEnd)
                return null;
            frame=FlailMotion.Frame(active,t);
            return active.flail;
        }

        // Last Oath stays close to the shield. Cut from high guard, turn
        // the short edge back up, then drive the point through the opening.
        void OathStroke(SwingDefinition s,int index)
        {
            bool heavy=index==3,back=index==1;
            s.contactArc=.57f;
            s.windupEnd=heavy?.40f:.26f;
            s.impactT=heavy?.57f:.44f;
            s.slashEnd=heavy?.74f:.64f;
            if(index==2)
            {
                DrivePoint(s,new(-.15f,.17f,1),1,.445f,.12f);
                s.hitRetractTime=.24f;
                return;
            }
            s.windupPosition=back?new(-.53f,.09f,.05f):new(heavy?-.17f:.065f,heavy?.57f:.39f,-.09f);
            s.windupEuler=back?new(62,-56,-18):new(heavy?-46:-18,heavy?4:24,14);
            s.slashPosition=back?new(.1f,.38f,.17f):new(heavy?-.28f:-.49f,.04f,.26f);
            s.slashEuler=back?new(9,43,26):new(92,heavy?-22:-57,-14);
            AimGrip(new(.19f,-.18f,.83f),new(-.226f,.205f,1),out var pos,out var angles);
            s.PassThrough(pos,angles);
        }

        void WorkshopStroke(SwingDefinition s,Form form,int index)
        {
            bool heavy=index==3,back=index==1,finish=index==2;
            s.contactArc=.55f;
            s.arcReach=.068f;
            if(form==Form.Rapier)
            {
                // Two quick binds, then step in behind the point. Keep the
                // basket below the line of sight on the extended beat.
                s.windupEnd=heavy?.42f:.24f;
                s.impactT=heavy?.56f:.405f;
                s.slashEnd=heavy?.64f:.5f;
                s.duration=heavy?.84f:finish?.56f:.458f;
                s.cooldown=heavy?.085f:.025f;
                s.range+=heavy?.24f:finish?.09f:0;
                var axis=index switch {0=>new Vector3(-.19f,.09f,1),1=>new Vector3(-.105f,.21f,1),
                    2=>new Vector3(-.235f,-.035f,1),_=>new Vector3(-.13f,.12f,1)};
                DrivePoint(s,axis,heavy?1.175f:finish?1.06f:.97f,heavy?.59f:.32f,.088f);
                s.disengage=back?-9:finish?5:0;
                s.localHitstop=heavy?.082f:.044f;
                s.hitRetractTime=heavy?.26f:finish?.21f:.166f;
                return;
            }
            if(form==Form.Flail)
            {
                s.windupEnd=heavy?.4f:.29f;
                s.impactT=heavy?.63f:.54f;
                s.duration=heavy?1.28f:finish?.994f:.88f;
                s.cooldown=heavy?.17f:.078f;
                if(Chain && swordSway)FlailMotion.Bind(s,index,swordSway,strikePosition,strikeRotation);
                s.hitRetractTime=heavy?.39f:.274f;
                return;
            }
            // The beard is single-sided. Reset above the shoulder, then
            // rotate the edge into the actual direction of each chop.
            s.windupEnd=heavy?.41f:.28f;
            s.impactT=heavy?.59f:.465f;
            s.slashEnd=heavy?.735f:.641f;
            s.duration=heavy?1.06f:finish?.84f:.687f;
            s.windupPosition=back?new(-.49f,.23f,-.11f):new(.085f,finish||heavy?.48f:.27f,-.085f);
            s.windupEuler=back?new(-17,-47,-8):new(heavy?-46:-28,34,14);
            s.slashPosition=back?new(.12f,.13f,.22f):new(heavy||finish?-.28f:-.62f,-.04f,.27f);
            s.slashEuler=back?new(79,50,29):new(91,heavy||finish?-22:-64,-17);
            AimGrip(back?new(-.11f,-.12f,.875f):new(.145f,-.135f,.87f),
                back?new(.28f,.28f,1):new(-.31f,.29f,1),out var p,out var e);
            s.PassThrough(p,e);
            s.hitRetractTime=heavy?.32f:finish?.295f:.224f;
            if(finish)s.poiseDamage=60;
        }
    }
}
