using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace DungeonGen
{
    public sealed partial class LimestoneGrotto
    {
        Mesh spray;
        MeshRenderer sprayView;
        AudioClip surgeClip;
        internal float PoolHeight=>transform.TransformPoint(0,Level(PoolZ),PoolZ).y;
        internal bool PoolFrozen(Vector3 point)=>Frozen(transform.InverseTransformPoint(point));
        internal void WakePool(Vector3 point)
        {
            if(river)Ring(transform.InverseTransformPoint(point));
        }

        internal bool Splash(Vector3 feet,Vector3 heading,float strength=1)
        {
            Vector3 local=transform.InverseTransformPoint(feet);
            if(!river || !Wet(local) || Frozen(local))return false;
            if(!spray)BuildSpray();
            local.y=Level(local.z);
            var dir=transform.InverseTransformDirection(heading);
            river.SetVector("_Breach",new Vector4(local.x,local.y,local.z,Time.time));
            river.SetVector("_Jet",new Vector4(dir.x,dir.z,strength,1));
            Ring(local);
            spray.bounds=new Bounds(local,new Vector3(6,5,6));
            sprayView.enabled=true;
            CancelInvoke(nameof(FinishSpray));
            Invoke(nameof(FinishSpray),1.28f);
            if(surgeClip)OneShotAudioPool.Play(surgeClip,transform.TransformPoint(local),.63f*strength,
                Random.Range(.9f,1.07f),null,AudioSpatial.Default);
            return true;
        }
        void FinishSpray()
        {
            if(sprayView)sprayView.enabled=false;
            if(river)river.SetVector("_Jet",Vector4.zero);
        }

        // The broken crown, droplets and mist share the cave's water material
        // and one draw. Position and ballistic motion are evaluated on the GPU.
        void BuildSpray()
        {
            surgeClip=Resources.Load<AudioClip>("StoneToad/Breach");
            var uv=new List<Vector4>();
            var extra=new List<Vector4>();
            var tris=new List<int>();
            void Quad(int i,int stride){
                tris.Add(i);tris.Add(i+1);tris.Add(i+stride);
                tris.Add(i+1);tris.Add(i+stride+1);tris.Add(i+stride);
            }
            const int count=192;
            for(int j=0;j<=10;j++)
            for(int i=0;i<=count;i++){
                float angle=2*PI*i/count;
                float crest=.69f+.15f*Sin(7*angle)+.097f*Sin(13*angle+1)+.057f*Sin(29*angle);
                if(i<count && j<10)Quad(uv.Count,count+1);
                uv.Add(new Vector4(i/(float)count,j/10f,6,crest));
                extra.Add(new Vector4(Cos(angle),Sin(angle),Sin(angle*5),Cos(angle*11)));
            }
            var rng=new System.Random(1234);
            float R()=>(float)rng.NextDouble();
            for(int i=0;i<275;i++){
                float angle=2*PI*R();
                Vector4 attr=new Vector4(Cos(angle),Sin(angle),R(),R());
                float id=R();
                Quad(uv.Count,2);
                for(int corner=0;corner<4;corner++){
                    uv.Add(new Vector4(2*(corner%2)-1,2*(corner/2)-1,i<236?7:8,id));
                    extra.Add(attr);
                }
            }
            spray=new Mesh{name="Basin spray",vertices=new Vector3[uv.Count]};
            spray.SetUVs(0,uv);spray.SetUVs(1,extra);spray.SetTriangles(tris,0);
            var go=new GameObject("Basin spray");
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=spray;
            sprayView=go.AddComponent<MeshRenderer>();
            sprayView.sharedMaterial=river;
            sprayView.shadowCastingMode=ShadowCastingMode.Off;
            sprayView.sortingOrder=1;
        }
    }
}
