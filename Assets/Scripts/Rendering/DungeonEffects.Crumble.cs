using UnityEngine;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        float distanceLeft=78,rumbleAt,quietUntil;
        Vector3 previousStep,fallSite;
        CameraKick tremor;
        FirstPersonController walker;
        AudioClip collapse;
        internal void Scree(Vector3 point,bool impact)
        {
            Spray(Matter.CeilingDust,point+Y*.07f,point.y,Vector3.zero,impact?22:7,impact?1.65f:.68f,0);
            Spray(Matter.Rubble,point+Y*.12f,point.y,Vector3.zero,impact?26:9,impact?1.5f:.72f,0);
        }

        internal void FaultWarning(Vector3 p,float age,bool shelf)
        {
            if(shelf){
                if(age>1.32f)return;
                for(int i=0;i<6;i++){
                    var dir=Radial(i*2.39f+.42f);
                    var across=Vector3.Cross(dir,Y);
                    var a=p+Y*.029f;
                    for(int j=1;j<=5;j++){
                        float u=Mathf.Clamp01(age*6-j*.73f-.21f*i);
                        if(u<=0)break;
                        var next=p+Y*.028f+dir*(j*(.184f+.041f*Mathf.Sin(i*5.3f)))+
                            across*(.089f*Mathf.Sin(j*2.42f+i*5));
                        var b=Vector3.Lerp(a,next,u);
                        float w=.034f-.004f*j;
                        Line(a,b,w,new Color(.012f,.008f,.006f,.95f));
                        Line(a+across*w,b+across*w,w*.38f,new Color(.59f,.39f,.21f,.7f));
                        if(j==3)Line(a,a+(dir+across)*(.24f*u),w,new Color(.021f,.015f,.01f,.94f),.08f);
                        a=b;
                    }
                }
                return;
            }
            float size=.36f+.48f*Mathf.Clamp01(age);
            var x=Vector3.right*size;
            var z=Vector3.forward*size;
            var center=p+Y*.055f;
            Quad(center-x-z,center-x+z,center+x+z,center+x-z,new Color(.005f,.011f,.017f,.86f),1);
            for(int i=0;i<22;i++){
                var dir=Radial(i*2.4f);
                float t=Mathf.Repeat(age*1.4f+i*.387f,1);
                var chip=p+dir*(.41f+.31f*Mathf.Sin(i*3.7f))+Y*(3.8f*(1-t*t));
                StoneChunk(chip,.025f+.026f*Mathf.Repeat(.61f*i,1),t*8,i*.91f,1);
                if(t>.86f)Glow(chip,.15f,new Color(.36f,.27f,.18f,.23f));
            }
        }

        internal void BitterCloud(Vector3 p,float age,float duration)
        {
            float burst=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.56f));
            float fade=Mathf.Clamp01((duration-age)*1.6f);
            for(int i=0;i<76;i++){
                float s=i*2.4f;
                float h=Mathf.Repeat(i*.367f+age*.27f,1);
                var dir=Radial(s+age*.36f);
                float radius=(.33f+1.58f*burst)*Mathf.Sqrt(Mathf.Repeat(i*.71f+.4f,1));
                var center=p+dir*radius+Y*(h*(.74f+burst*.88f)-.1f);
                float alpha=fade*Mathf.Sin(h*Mathf.PI);
                Glow(center,.018f+.024f*h,new Color(.78f,1.35f,.08f,.86f*alpha));
                if(i%3==0)Glow(center,.24f+.69f*burst,new Color(.37f,.57f,.038f,.185f*alpha));
            }
        }
        void Crumbling(Camera cam,float now)
        {
            if(rumbleAt>0 && now>=rumbleAt)
            {
                rumbleAt=0;
                if((eye-fallSite).sqrMagnitude<49)
                {
                    if(!tremor)tremor=cam.GetComponentInParent<CameraKick>()??cam.GetComponentInChildren<CameraKick>();
                    if(tremor)tremor.Kick(new Vector3(.89f,.24f,-.51f),Vector3.down*.013f);
                }
            }
            if(!walker)walker=cam.GetComponentInParent<FirstPersonController>();
            if(!walker)return;
            var position=walker.transform.position;
            float step=Vector3.ProjectOnPlane(position-previousStep,Y).magnitude;
            previousStep=position;
            if(!walker.IsGrounded || walker.IntendedSpeed<.15f)return;
            if(now<quietUntil || step>.65f || step<.001f)return;
            distanceLeft-=step;
            if(distanceLeft>0)return;
            if(!TryCrumble(cam,now)){distanceLeft=6;return;}
            distanceLeft=104+Sample()*127;
            quietUntil=now+45;
        }
        // A tumbling broken prism with a chipped shoulder and five distinct faces.
        void StoneChunk(Vector3 p,float radius,float angle,float seed,float fade)
        {
            var basis=Quaternion.Euler(angle*57,seed*90+angle*24,seed*52);
            var a=basis*Vector3.right*radius;
            var b=basis*Vector3.forward*(radius*(.68f+.23f*Mathf.Sin(seed*9)));
            var h=basis*Y*(radius*(.44f+.22f*Mathf.Cos(seed*4)));
            Vector3 Rim(int i)=>i switch{
                0=>a-b*.53f,1=>a*.46f+b,2=>-a*.62f+b*.85f,
                3=>-a-b*.51f,_=>a*.08f-b
            };
            var stone=new Color(.127f,.116f,.107f,fade);
            void Face(Vector3 v,Vector3 w,Vector3 x,Vector3 y){
                var n=Vector3.Cross(w-v,x-v).normalized;
                float light=.51f+.41f*Mathf.Abs(n.y)+.16f*Mathf.Sin(seed*5);
                var tint=stone*light;tint.a=fade;
                Quad(v,w,x,y,tint);
            }
            groundLit=true;
            for(int i=0;i<5;i++){
                var u=Rim(i);var v=Rim((i+1)%5);
                Face(p+u-h,p+v-h,p+v*.76f+h,p+u*.76f+h);
            }
            for(int i=-1;i<=1;i+=2){
                var c=p+h*i;float s=i==1?.76f:1;
                Face(c+Rim(0)*s,c+Rim(1)*s,c+Rim(2)*s,c+Rim(3)*s);
                Face(c+Rim(0)*s,c+Rim(3)*s,c+Rim(4)*s,c+Rim(4)*s);
            }
            groundLit=false;
        }

        bool TryCrumble(Camera cam,float now)
        {
            Vector3 front=Vector3.ProjectOnPlane(cam.transform.forward,Y).normalized;
            if(front.sqrMagnitude<.8f)return false;
            for(int i=0;i<5;i++)
            {
                var p=eye+front*(2.35f+Sample()*1.8f)+right*(Sample()-.5f)*1.6f;
                const int cover=(1<<0)|(1<<7)|(1<<10);
                if(Physics.Linecast(eye,p,cover,QueryTriggerInteraction.Ignore) ||
                    !Physics.Raycast(p,Y,out var roof,6,1,QueryTriggerInteraction.Ignore) ||
                    roof.normal.y>-.8f || roof.distance<.8f ||
                    !Physics.Raycast(p,-Y,out var floor,2.45f,1,QueryTriggerInteraction.Ignore) ||
                    floor.normal.y<.85f || Physics.Linecast(eye,roof.point-Y*.15f,cover,QueryTriggerInteraction.Ignore))continue;
                var start=roof.point-Y*.08f;
                float height=start.y-floor.point.y;
                fallSite=floor.point;
                rumbleAt=now+Mathf.Sqrt(height/4.905f)+.12f;
                if(!collapse)collapse=Resources.Load<AudioClip>("Feedback/Collapse");
                OneShotAudioPool.Play(collapse,p,.67f,.94f+Sample()*.12f,null,AudioSpatial.Default);
                Spray(Matter.CeilingDust,start-Y*.09f,start.y,Vector3.zero,10,1.38f,0);
                Spray(Matter.CeilingDust,floor.point+Y*.028f,floor.point.y,Vector3.zero,21,1.84f,rumbleAt-now);
                for(int j=0;j<37;j++)
                {
                    float speed=Sample()*1.1f;
                    float flight=(Mathf.Sqrt(speed*speed+19.62f*height)-speed)/9.81f;
                    var dir=Radial(Sample()*6.28f);
                    fragments[cursor]=new Fragment{kind=Matter.Rubble,origin=start+dir*Sample()*.32f,
                        floor=floor.point.y+.022f,velocity=dir*Sample()*.48f-Y*speed,
                        born=now+Sample()*.39f,lifetime=flight+1.18f,size=j<6?.075f+Sample()*.05f:.015f+Sample()*.035f,
                        spin=Sample()*6.28f,bounce=flight};
                    cursor=(cursor+1)%fragments.Length;
                }
                return true;
            }
            return false;
        }
    }
}
