using UnityEngine;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class DungeonEffects
    {
        // The prison uses individual kit pieces, outside the instanced tile batches.
        // Register them after the wing has been turned to meet this seed's entrance.
        internal void PrisonDetails(CampaignWing wing)
        {
            var root=wing.transform;
            if(stone!=null && heights?.Length==128*128)
            {
                foreach(var tile in wing.prisonFloors)
                {
                    var filter=tile.GetComponentInChildren<MeshFilter>();
                    if(!filter || filter.sharedMesh!=stone.flags)continue;
                    var m=filter.transform.localToWorldMatrix;
                    if(floors.Count==0)gridOrigin=filter.transform.position;
                    floors[TileKey(filter.transform.position)]=m;
                }
                void Colony(float x,float z)
                {
                    var origin=root.TransformPoint(x,0,z);
                    if(Floor(ref origin))SeedRoaches(origin,Vector3Int.RoundToInt(origin*10));
                }
                Colony(0,0);
                Colony(3,6);
                Colony(6,12);
                Colony(3,18);
                Colony(9,24);
                Colony(15,27);
                Colony(-6,42);
                Colony(3,54);
            }
            // Each pipe has a different water submesh. Place the splash rings
            // just above that surface, with a slight offset under its iron vent.
            for(int i=0;i<wing.drainPipes.Count;i++)
            {
                float phase=.8f+1.37f*i;
                foreach(var filter in wing.drainPipes[i].GetComponentsInChildren<MeshFilter>())
                {
                    var source=filter.sharedMesh;
                    if(!source || !filter.TryGetComponent<MeshRenderer>(out var renderer))continue;
                    var materials=renderer.sharedMaterials;
                    for(int sub=0;sub<Min(materials.Length,source.subMeshCount);sub++)
                    {
                        if(!materials[sub] || materials[sub].name!="Water_Material")continue;
                        Vector3 surface=filter.transform.TransformPoint(source.GetSubMesh(sub).bounds.center);
                        surface+=root.TransformDirection(new Vector3(.088f*Sin(phase),.012f,.12f*Cos(phase)));
                        sites.Add(new Site{kind=Kind.Drip,p=surface,phase=phase});
                        break;
                    }
                }
            }
            wing.prisonFloors.Clear();
            wing.drainPipes.Clear();
        }

        CampaignWing draughtSource;
        float gustAt;
        internal void GrateDraught(CampaignWing wing)
        {
            draughtSource=wing;
            gustAt=Time.time;
        }

        void DrawDraught(float now)
        {
            if(!draughtSource)return;
            float age=now-gustAt;
            if(age>4.6f){draughtSource=null;return;}
            var root=draughtSource.transform;
            var vent=root.TransformPoint(7.54f,1.12f,36);
            if((eye-vent).sqrMagnitude>25)return;
            Vector3 outflow=root.right, lateral=root.forward;
            // Cool air sinks as it spills through the bars. Two uneven pulses
            // shear sideways at floor level, carrying grit out of the tunnel.
            for(int j=0;j<56;j++)
            {
                bool mist=j<15;
                float seed=j*2.4f;
                float birth=Repeat(j*.47f,1.03f)+(j%3==1?1.28f:0);
                float head=(age-birth)/(1.56f+.32f*Cos(seed));
                if(head<=0 || head>=1.29f)continue;
                int count=mist?9:1;
                for(int k=0;k<count;k++)
                {
                    // Sample the same eddy at successively earlier ages. The tail
                    // stays attached to its own path as the head turns and thins.
                    float t=head-k*.035f;
                    if(t<=0 || t>=1)continue;
                    float curl=8.7f*t+seed;
                    float drift=Sin(seed)*(.36f+.34f*t)+.13f*Sin(curl);
                    float lift=.32f*Cos(seed*2.2f);
                    float reach=t*(1.34f+.34f*Sin(seed*4))*(1.51f-.51f*t);
                    var p=vent+outflow*reach+lateral*drift+
                        Y*(lift*(1-.55f*t)-.61f*t+.113f*Cos(curl));
                    float a=Sin(PI*Sqrt(t))*Clamp01(((eye-p).magnitude-.32f)*2.2f);
                    if(a<=0)continue;
                    if(mist)
                    {
                        float r=(.098f+.132f*t)*(.85f+.28f*Sin(seed*3+curl));
                        var x=right*r;
                        var y=up*(r*.81f);
                        float density=Sin(PI*(k+.5f)/count);
                        Quad(p-x-y,p-x+y,p+x+y,p+x-y,new Color(.36f,.53f,.56f,a*density*.163f),1,-8);
                        continue;
                    }
                    float flash=.5f+.5f*Sin(15*t+seed);
                    var tail=outflow*.037f+lateral*(.016f*Sin(seed))+Y*(.02f*Cos(8*t+seed)-.006f);
                    Line(p-tail,p,.0017f,new Color(.64f,.69f,.58f,a*.54f),.26f);
                    Glow(p,.006f+.006f*flash,new Color(.92f,.85f,.59f,a*flash*.76f));
                }
            }
        }
    }
}
