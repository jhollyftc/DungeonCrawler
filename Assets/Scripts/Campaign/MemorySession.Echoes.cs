using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    internal sealed partial class MemorySession
    {
        void Names(Transform paper,float x,string heading)
        {
            Type(heading,new(x,.004f,.168f),.31f,Russet,paper);
            Type("Thomas Moss, 13",new(x,.004f,.074f),.298f,Sepia,paper,true,FontStyle.Italic);
            Type("Ada Moss, 8",new(x,.004f,-.017f),.233f,Sepia,paper,true,FontStyle.Italic);
            Type("No bodies received",new(x,.004f,-.14f),.28f,Russet,paper);
        }
        Transform Sheet(Vector3 at,float tilt)
        {
            var paper=New("Orders on the oak board");
            paper.localPosition=at;
            paper.localRotation=Quaternion.Euler(-tilt,0,0);
            Box(leather,new(0,-.029f,0),new(.516f,.04f,.622f),paper);
            Box(ivory,new(0,-.005f,0),new(.472f,.01f,.574f),paper);
            foreach(var z in new[]{.226f,-.223f})
                Box(wine,new(0,.001f,z),new(.408f,.001f,.002f),paper);
            return paper;
        }
        void Portrait(string name,float x,float y=1.13f)=>At(name,x,y,4.32f,180);
        Transform Rose(float y)
        {
            var material=Own(new Material(Resources.Load<Material>("Undercroft/RoseWindow")));
            material.SetFloat("_Mending",1);
            return Relic("Undercroft/SanctuaryRose",new(0,y,4.04f),2.84f,180,material);
        }
        MossEcho Child(Vector3 pos,Vector3 mark)
        {
            var echo=New("Ada Moss").gameObject.AddComponent<MossEcho>();
            echo.Prepare(null,true);
            echo.Show(stage.TransformPoint(pos),stage.TransformPoint(mark),stage.TransformPoint(mark),Vector3.forward,4,false);
            SetLayer(echo.transform);
            foreach(var l in echo.GetComponentsInChildren<Light>())l.cullingMask=1<<StageLayer;
            atmosphere+=dt=>{
                echo.rehearsalDelta=dt;
                echo.Render(lens.transform.position,childVisible,AnsweringKnock.Part.Away,age,voice,true);
            };
            return echo;
        }
        bool childVisible;
        // Brass trunk with a flared mouth. The lit throat shows which pipe
        // owns a sound and when a name can be taken.
        Transform Pipe(Vector3 p,float top=2.64f)
        {
            float x=p.x,y=p.y,z=p.z+.4f;
            Rod(brass,new(x,y,z),new(x,top,z),.074f);
            Rod(brass,new(x,top,z),new(x,top,4.42f),.074f);
            Rod(brass,new(x,y,z),p,.077f);
            foreach(float h in new[]{y,top})
                Orb(brass,new(x,h,z),Vector3.one*.188f);
            for(int j=0;j<7;j++)
            {
                var a=p+Vector3.forward*(.032f*j);
                Rod(j==1?iron:brass,a,a+Vector3.forward*.033f,.084f+.0036f*(6-j)*(6-j));
            }
            Rod(iron,p,p-Vector3.forward*.009f,.195f);
            var open=Rod(cold,p-Vector3.forward*.01f,p-Vector3.forward*.012f,.124f);
            for(int i=-2;i<=2;i++)
                Rod(brass,p+new Vector3(.048f*i,-.14f,-.016f),p+new Vector3(.048f*i,.14f,-.016f),.009f);
            open.gameObject.SetActive(false);
            return open;
        }
    }
}
