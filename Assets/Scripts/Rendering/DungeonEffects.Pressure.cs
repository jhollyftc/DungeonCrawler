using UnityEngine;
using static UnityEngine.Mathf;
using Power = DungeonGen.WeaponDefinition.Power;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        struct Plume
        {
            public Vector3 center;
            public float time, force, seed;
            public bool floor;
        }

        readonly Plume[] plumes=new Plume[12];
        int plumeHead;
        float lastShieldWave=-100;

        void Pressure(Vector3 p,float force,bool ground)
        {
            if((p-eye).sqrMagnitude>225)return;
            AddWave(p,WaveKind.Pressure,.17f+.15f*force,force*(ground?1.72f:1.09f),.024f*force);
            plumes[plumeHead]=new Plume{center=p,time=Time.time,force=force,seed=Sample()*19,floor=ground};
            plumeHead=(plumeHead+1)%plumes.Length;
        }

        void ShieldContact(PlayerMelee player,Transform target,Vector3 p,Vector3 dir)
        {
            if(!target || (p-eye).sqrMagnitude>100)return;
            var feet=target.position;
            bool tap=player.QuickPush;
            float force=tap?.58f:.84f+.48f*player.BashPower;
            bool gel=target.TryGetComponent<SlimeBodyLanguage>(out _);
            bool shade=target.TryGetComponent<ShadowSpirit>(out var spirit);
            bool bone=target.TryGetComponent<SkeletonBodyLanguage>(out _);
            bool metal=target.TryGetComponent<SkeletonGuard>(out _) || Surface.Of(target)==SurfaceType.Metal;
            if(gel && target.TryGetComponent<Health>(out var life))p=GelContact(life,p);
            if(shade)
            {
                if(tap)spirit.Disturb(p,dir);
                return;
            }
            if(player.BashLaunchTime!=lastShieldWave)
            {
                lastShieldWave=player.BashLaunchTime;
                Pressure(p,force,false);
            }
            // Charged attacks also run Wound for blood, gel and broken bones.
            if(metal)MetalSpray(p,dir,feet.y,force);
            if(tap && bone)Spray(Matter.Bone,p,feet.y,dir,4,.61f,0);
            if(tap && gel && target.TryGetComponent<SlimeCombat>(out var slime))
                Spray(Matter.Gel,p,feet.y,dir,8,.76f,0,slime.Tint);
            if(!gel)
            {
                Spray(Matter.Silt,p,feet.y,dir,5,.63f*force,0);
                if(Surface.Of(target)==SurfaceType.Wood)Spray(Matter.Splinter,p,feet.y,dir,7,force,0);
            }
            if(Physics.Raycast(feet+Y*.23f,-Y,out var ground,1.55f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                && !ground.transform.IsChildOf(target))
            {
                var start=ground.point+Y*.025f;
                Spray(Matter.Silt,start,start.y,dir,RoundToInt(12*force),force,.02f);
                Spray(Matter.Stone,start,start.y,dir,RoundToInt(5*force),force*.63f,.03f);
            }
        }

        void ShedMatter(CreatureWear.Hide kind,Vector3 point,float floor,Vector3 direction,Color tint,float force)
        {
            if((point-eye).sqrMagnitude>225)return;
            if(kind==CreatureWear.Hide.Gel || kind==CreatureWear.Hide.Vine)
            {
                bool sap=kind==CreatureWear.Hide.Vine;
                Spray(Matter.Gel,point,floor,direction,sap?9:3,sap?.72f:.4f,0,tint,true);
                if(!sap && tint.a>0 && force<-.64f)
                    Spray(Matter.Spark,point,floor,direction,2,.26f,0,tint);
                return;
            }
            if(kind==CreatureWear.Hide.Arcane && force<0)
            {
                Spray(Matter.Spirit,point,floor,direction,4,.62f,0);
                return;
            }
            bool wood=kind==CreatureWear.Hide.Wood || kind==CreatureWear.Hide.Shield;
            Spray(wood?Matter.Splinter:kind==CreatureWear.Hide.Shell?Matter.Rubble:Matter.Bone,
                point,floor,direction,kind==CreatureWear.Hide.Shield?21:7,.71f+.46f*force,0);
            if(kind==CreatureWear.Hide.Plate)MetalSpray(point,direction,floor,.71f);
        }

        void MetalSpray(Vector3 point,Vector3 direction,float floor,float force)
        {
            var facing=(eye-point).normalized;
            var origin=point+facing*.105f;
            int count=RoundToInt(16*force);
            Spray(Matter.Spark,origin,floor,direction,count,force,0);
            for(int i=1;i<=count;i++)
            {
                ref var fleck=ref fragments[(cursor+fragments.Length-i)%fragments.Length];
                float across=(i%2==0?1:-1)*(.9f+Sample()*2.9f);
                fleck.velocity=force*(right*across+Y*(Sample()*3.4f-1.5f)+direction*.76f+facing*.92f);
                fleck.bounce=(fleck.velocity.y+Sqrt(fleck.velocity.y*fleck.velocity.y+19.62f*Max(0,origin.y-floor)))/9.81f;
            }
        }

        void SlamImpact(Vector3 point,float force)=>Pressure(point+Y*.06f,force,true);

        void SpellWake(Power power,Vector3 point)
        {
            if(!Physics.Raycast(point+Y*.12f,-Y,out var hit,2.4f,Physics.DefaultRaycastLayers & ~(1<<LayerMask.NameToLayer("NPC")),QueryTriggerInteraction.Ignore)
                || hit.normal.y<.6f || hit.collider.GetComponentInParent<Health>())return;
            float powerScale=power==Power.Flame?1.16f:power==Power.Storm?1f:.83f;
            var p=hit.point+Y*.045f;
            for(int i=0;i<7;i++)
            {
                var d=Radial((i+Sample()*.42f)*PI*2/7);
                bool inward=power==Power.Bloom;
                var start=p+d*(inward?.72f:.24f);
                Spray(Matter.Silt,start,p.y,inward?-d:d,2,powerScale,Sample()*.11f);
                if(power!=Power.Frost)Spray(Matter.Stone,start,p.y,inward?-d:d,1,powerScale*.6f,.05f);
            }
        }

        void DrawPressure(float now)
        {
            foreach(var plume in plumes)
            {
                float t=(now-plume.time)/(plume.floor?.58f:.31f);
                if(plume.force<=0 || t<0 || t>=1)continue;
                float radius=plume.force*(plume.floor?1.62f:.72f)*(1-Pow(1-t,3));
                float alpha=Min(1,t*12)*(1-t)*(1-t);
                for(int i=0;i<34;i++)
                {
                    float a=i*2.39996f+plume.seed;
                    float noise=Sin(11*a+plume.seed);
                    float density=Clamp01(.4f+.63f*Sin(3*a+plume.seed)+.43f*Cos(5*a+t));
                    if(density<.06f)continue;
                    var radial=plume.floor?Radial(a):right*Cos(a)+up*Sin(a);
                    var p=plume.center+radial*radius*(.76f+.26f*noise)+Y*t*(.18f+.08f*noise);
                    var tangent=plume.floor?Vector3.Cross(Y,radial):up*Cos(a)-right*Sin(a);
                    float size=(.08f+radius*.27f)*(.89f+.32f*Sin(17*a));
                    var b=up*(size*(.32f+t*.48f));
                    var w=tangent*size;
                    Quad(p-w-b,p-w+b,p+w+b,p+w-b,new Color(.42f,.34f,.24f,alpha*density*(.27f+.12f*noise)),1,-8);
                }
            }
        }
    }
}
