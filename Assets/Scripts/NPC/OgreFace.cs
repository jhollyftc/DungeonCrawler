using UnityEngine;

namespace DungeonGen
{
    // Action expressions fade over the existing idle, which keeps running underneath.
    [DefaultExecutionOrder(40), DisallowMultipleComponent, RequireComponent(typeof(OgreBodyLanguage))]
    public sealed class OgreFace : MonoBehaviour
    {
        public enum Expression { Idle, Bored, Suspicious, Angry, Roar, Amused, Confused, Hurt }
        [Range(0,1)] public float intensity = 1;
        OgreBodyLanguage body;
        SkinnedMeshRenderer skin;
        Expression action;
        float start, duration;
        int jaw, left, right, scowl, blink, cheeks, lip, grin, sneer;

        void Awake()
        {
            body = GetComponent<OgreBodyLanguage>();
            skin = body.skin;
            if (!skin || !skin.sharedMesh) { enabled = false; return; }
            int Index(string key) => skin.sharedMesh.GetBlendShapeIndex(key);
            jaw=Index("JawOpen"); left=Index("BrowUpLeft"); right=Index("BrowUpRight");
            scowl=Index("Scowl"); blink=Index("Blink"); cheeks=Index("CheekLift");
            lip=Index("LipCurl"); grin=Index("Grin"); sneer=Index("Sneer");
            if ((jaw|left|right|scowl|blink|cheeks|lip|grin|sneer)<0) enabled=false;
        }

        void OnDisable()
        {
            action=Expression.Idle;
            if (!skin || !skin.sharedMesh || (jaw|left|right|scowl|blink|cheeks|lip|grin|sneer)<0) return;
            for (int i=0;i<skin.sharedMesh.blendShapeCount;i++) skin.SetBlendShapeWeight(i,0);
        }

        public void Play(Expression expression, float seconds=1.6f)
        {
            action=expression;
            start=Time.time;
            duration=Mathf.Max(0.1f,seconds);
        }

        static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Beat(float t,float a,float b,float c,float d) => Ease(a,b,t)*(1-Ease(c,d,t));

        void LateUpdate()
        {
            if (!skin.isVisible && !skin.updateWhenOffscreen) return;
            float t=body.IdleTime;
            float watch=Beat(t,.38f,.85f,1.65f,2.3f);
            float scratch=Beat(t,3.75f,4.34f,5.95f,6.8f);
            float stretch=Beat(t,7.51f,8.5f,9.21f,10.21f);
            float stomp=Beat(t,11.09f,11.78f,12.29f,13.16f);
            float shut=Beat(t,1.87f,1.95f,1.98f,2.1f)+Beat(t,6.18f,6.26f,6.31f,6.45f)+Beat(t,10.25f,10.34f,10.38f,10.5f);
            float j=.021f+.020f*Mathf.Sin(4*Mathf.PI*t/7)+.08f*scratch+.44f*stretch+.11f*stomp;
            float l=.56f*watch, r=.24f*scratch, f=.64f*stomp, b=.24f*scratch+.68f*stretch;
            float c=.35f*stretch, u=.46f*stomp, g=0, s=.46f*scratch;
            float gait=body.Moving;
            if (gait>0)
            {
                float chase=body.Pursuit, scan=body.Investigating, guard=body.Retreating;
                j=Mathf.Lerp(j,.05f+.11f*guard+.19f*chase+.047f*Mathf.Sin(Time.time*7),gait);
                l=Mathf.Lerp(l,.74f*scan+.34f*guard,gait);
                r=Mathf.Lerp(r,.16f*scan,gait);
                f=Mathf.Lerp(f,.18f+.78f*chase+.37f*guard,gait);
                b=Mathf.Lerp(b,.13f*scan,gait);
                c=Mathf.Lerp(c,.44f*chase,gait);
                u=Mathf.Lerp(u,.68f*chase+.31f*guard,gait);
                s*=1-gait;
                shut=Mathf.Max(shut,gait*Beat(Mathf.Repeat(Time.time,3.4f),1.2f,1.29f,1.32f,1.42f));
            }
            float attack=body.CombatExpression(out float roar);
            j=Mathf.Lerp(j,roar,attack);
            f=Mathf.Lerp(f,1,attack);
            u=Mathf.Lerp(u,.9f,attack);
            c=Mathf.Lerp(c,.58f,attack);
            b*=1-attack; shut*=1-attack;
            if (action!=Expression.Idle && Time.time-start<duration)
            {
                float a=(Time.time-start)/duration;
                float w=Beat(a,0,.19f,.71f,1);
                float pulse=.5f-.5f*Mathf.Cos(6*Mathf.PI*a);
                float Move(float from,float to) => Mathf.Lerp(from,to,w);
                float open=0,upL=0,upR=0,furrow=0,squint=0,lift=0,curl=0,smile=0,twist=0;
                switch(action)
                {
                    case Expression.Bored: open=.14f+.05f*pulse; squint=.43f; break;
                    case Expression.Suspicious: upL=1; squint=.12f; twist=.38f; break;
                    case Expression.Angry: open=.14f; furrow=1; lift=.54f; curl=.97f; break;
                    case Expression.Roar: open=Ease(.06f,.31f,a)*(1-.05f*pulse); furrow=.82f; curl=.74f; lift=.36f; break;
                    case Expression.Amused: open=.21f+.21f*pulse; smile=.92f; lift=.55f; squint=.23f; upR=.44f; break;
                    case Expression.Confused: upL=.48f; upR=1; open=.39f; twist=.85f; break;
                    case Expression.Hurt: open=.29f-.23f*a; squint=.97f; lift=.81f; curl=.84f; furrow=.5f; break;
                }
                j=Move(j,open);l=Move(l,upL);r=Move(r,upR);f=Move(f,furrow);b=Move(b,squint);
                c=Move(c,lift);u=Move(u,curl);g=Move(g,smile);s=Move(s,twist);shut*=1-w;
            }
            body.ReactionFace(out float pain,out float squeeze,out float anger);
            if(pain>0 || anger>0)
            {
                j=Mathf.Lerp(j,.48f,pain);
                shut=Mathf.Max(shut,squeeze);
                f=Mathf.Max(f,Mathf.Max(pain,anger));
                c=Mathf.Max(c,.88f*pain);
                u=Mathf.Max(u,.94f*Mathf.Max(pain,anger));
                g*=1-pain;
            }
            if(body.Falling)
            {
                float age=body.FallAge;
                float weight=Ease(0,.12f,age);
                float strain=Beat(age,0,.15f,.53f,1.44f);
                float breath=Beat(age,.55f,.89f,1.03f,1.52f);
                j=Mathf.Lerp(j,.17f+.52f*strain+.16f*breath,weight);
                f=Mathf.Lerp(f,.87f*strain,weight);
                u=Mathf.Lerp(u,.69f*strain,weight);
                c=Mathf.Lerp(c,.53f*strain,weight);
                l*=1-weight; r*=1-weight; g*=1-weight; s*=1-weight; b*=1-weight;
                shut=Mathf.Lerp(shut,Mathf.Max(Beat(age,0,.092f,.32f,.61f),Ease(.94f,1.22f,age)),weight);
            }
            void Set(int index,float amount) => skin.SetBlendShapeWeight(index,100*intensity*Mathf.Clamp01(amount));
            Set(jaw,j);Set(left,l);Set(right,r);Set(scowl,f);Set(blink,Mathf.Max(shut,b));
            Set(cheeks,c);Set(lip,u);Set(grin,g);Set(sneer,s);
        }
    }
}
