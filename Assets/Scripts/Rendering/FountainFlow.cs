using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DungeonGen
{
    // Dimensions in metres in the facing frame of Fountain_Wall_P.
    public sealed class FountainFlow : MonoBehaviour
    {
        internal enum State { Spring, Trickle, Silt, Dry, Enchanted }
        internal State Condition { get; private set; }
        Material pool, jet;
        GameObject water;
        AudioSource sound;
        static Mesh cascade;
        float phase, volume;
        float nextCheck;
        bool close;

        internal static void Install(GameObject go,int seed,bool entry,bool abbey=false)
        {
            var model=go.GetComponent<MeshRenderer>();
            if(!model || model.sharedMaterials.Length!=2)return;
            var shader=Resources.Load<Shader>("FountainWater");
            if(!shader)return;
            var flow=go.AddComponent<FountainFlow>();
            var mats=model.sharedMaterials;
            flow.pool=new Material(shader){name="Basin",renderQueue=2970};
            flow.pool.SetTexture("_BumpMap",mats[1].GetTexture("_BumpMap"));
            flow.jet=new Material(flow.pool){name="Cascade",renderQueue=2971};
            flow.jet.SetFloat("_Cascade",1);
            mats[1]=flow.pool;
            model.sharedMaterials=mats;
            flow.phase=seed%711*.13f;
            var t=go.transform;
            var child=flow.water=new GameObject("Falling water");
            child.transform.SetPositionAndRotation(t.position,Quaternion.LookRotation(-t.right,t.forward));
            child.transform.SetParent(t,true);
            if(abbey)
            {
                // Map the cascade's endpoints to the throat and surface of the Abbey basin.
                const float level=.427f, throatHeight=.98f, throatDepth=.229f, length=1.39f;
                float height=(throatHeight-level)/.476f;
                child.transform.localRotation=Quaternion.identity;
                child.transform.localScale=new Vector3(1,height,length);
                child.transform.localPosition=new Vector3(0,level-.502f*height,throatDepth-.48f*length);
                flow.pool.SetVector("_AbbeyBasin",new Vector4(child.transform.localPosition.z,length,0,0));
            }
            if(!cascade)cascade=BuildCascade();
            child.AddComponent<MeshFilter>().sharedMesh=cascade;
            var mr=child.AddComponent<MeshRenderer>();
            mr.sharedMaterial=flow.jet;
            mr.shadowCastingMode=ShadowCastingMode.Off;
            var emitter=new GameObject("Basin sound");
            emitter.transform.SetParent(child.transform,false);
            emitter.transform.localPosition=new Vector3(0,.72f,.87f);
            var source=flow.sound=emitter.AddComponent<AudioSource>();
            source.spatialBlend=1;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=.75f;
            source.maxDistance=6f;
            source.playOnAwake=false;
            source.loop=true;
            source.dopplerLevel=0;
            source.volume=0;
            source.priority=175;
            AudioOcclusion.Register(source,0);
            int roll=(seed%100+100)%100;
            flow.SetState(entry||roll<45?State.Spring:roll<69?State.Trickle:
                roll<86?State.Silt:roll<96?State.Dry:State.Enchanted);
        }

        internal void SetState(State state)
        {
            Condition=state;
            bool thin=state==State.Trickle;
            float rate=state switch{State.Silt=>.76f,State.Dry=>0,State.Trickle=>.42f,_=>1};
            Vector4 config=new(rate,phase,state==State.Silt?1:0,state==State.Enchanted?1:0);
            pool.SetVector("_Flow",config);
            jet.SetVector("_Flow",config);
            var props=new MaterialPropertyBlock();
            props.SetVector("_BasinFlow",config);
            GetComponent<MeshRenderer>().SetPropertyBlock(props,0);
            water.SetActive(rate>0);
            sound.Stop();
            sound.clip=rate==0?null:Resources.Load<AudioClip>(thin?"FountainTrickle":"FountainCurrent");
            sound.pitch=(state==State.Silt?.82f:1)+.045f*Mathf.Sin(phase);
            volume=thin?.049f:.072f;
            close=false;
            nextCheck=0;
        }

        void Update()
        {
            if(!sound.clip || Time.time<nextCheck)return;
            nextCheck=Time.time+.24f;
            var cam=Camera.main;
            float distance=cam?(cam.transform.position-sound.transform.position).sqrMagnitude:10000;
            bool audible=distance<(close?72:56);
            if(audible!=close){
                close=audible;
                if(close){sound.time=Mathf.Repeat(phase+Time.time,sound.clip.length);sound.Play();}
                else sound.Stop();
            }
            if(close){
                float gain=Condition==State.Trickle?.5f+.5f*Mathf.SmoothStep(0,1,
                    Mathf.InverseLerp(-.65f,.1f,Mathf.Sin(Time.time*1.35f+phase))):1;
                AudioOcclusion.SetBaseVolume(sound,gain*volume);
            }
        }

        void OnDestroy()
        {
            if(sound)AudioOcclusion.Unregister(sound);
            if(pool)Destroy(pool);
            if(jet)Destroy(jet);
        }

        // Static parameter mesh. The vertex shader advances the arc and each
        // ballistic droplet without a CPU particle simulation or per-frame uploads.
        static Mesh BuildCascade()
        {
            var pos=new List<Vector3>();
            var data=new List<Vector4>();
            var triangles=new List<int>();
            void Strip(int start,int rings,int sides){
                for(int i=0;i<rings;i++)for(int j=0;j<sides;j++){
                    int a=start+i*(sides+1)+j,b=a+sides+1;
                    triangles.Add(a);triangles.Add(b);triangles.Add(a+1);
                    triangles.Add(a+1);triangles.Add(b);triangles.Add(b+1);
                }
            }
            for(int i=0;i<=36;i++)for(int j=0;j<=14;j++){
                float a=j*Mathf.PI/7;
                pos.Add(new Vector3(Mathf.Cos(a),Mathf.Sin(a),0));
                data.Add(new Vector4(i/36f,j/14f,0,0));
            }
            Strip(0,36,14);
            var rng=new System.Random(951);
            float Roll()=>(float)rng.NextDouble();
            for(int n=0;n<54;n++){
                int start=pos.Count;
                Vector4 seed=new(Roll(),Roll(),n<38?1:2,Roll());
                for(int i=0;i<=4;i++)for(int j=0;j<=6;j++){
                    float a=j*Mathf.PI/3,b=i*Mathf.PI/4;
                    pos.Add(new Vector3(Mathf.Cos(a)*Mathf.Sin(b),Mathf.Cos(b),Mathf.Sin(a)*Mathf.Sin(b)));
                    data.Add(seed);
                }
                Strip(start,4,6);
            }
            var mesh=new Mesh{name="Spout and spray"};
            mesh.SetVertices(pos);mesh.SetUVs(0,data);mesh.SetTriangles(triangles,0);
            mesh.bounds=new Bounds(new Vector3(0,.8f,.85f),new Vector3(1.45f,1,1.45f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
