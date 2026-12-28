using UnityEngine;

namespace DungeonGen
{
    // The imported bow is a single welded mesh. Skin a private instance so
    // weapons lying in the dungeon keep their original, unflexed shape.
    [DefaultExecutionOrder(600)]
    public sealed class MoonstringRig : MonoBehaviour
    {
        static readonly Vector3 Pull = new Vector3(1,-1,0).normalized;
        static readonly Vector3 Hinge = Vector3.Cross(Vector3.forward,Pull);
        readonly Transform[] bones=new Transform[6];
        PlayerMelee owner;
        SkinnedMeshRenderer limbs;
        MaterialPropertyBlock tint;
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        Mesh skin;
        float draw, releasedAt=-5;
        public Vector3 Nock => bones[5].position;
        public Vector3 Rest => transform.TransformPoint(-Pull*.028f + Hinge*.038f);
        public Vector3 StringEnd(bool upper) => bones[upper?1:3].TransformPoint(
            Pull*.102f+Vector3.forward*(upper?.118f:-.118f));

        internal void Align(ViewmodelSway socket)
        {
            var local=Quaternion.Inverse(socket.RestRotation);
            // Match the original bow's clockwise cant. Mesh Z follows the limbs.
            transform.localRotation=local*Quaternion.Euler(0,0,-35)*
                Quaternion.LookRotation(Vector3.up,Vector3.back) *
                Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward,Pull));
            transform.localPosition=local*(new Vector3(.17f,-.245f,.62f)-socket.RestPosition);

        }

        internal void Bind(PlayerMelee player,ViewmodelSway socket)
        {
            owner=player;
            if(socket)Align(socket);
            var source=GetComponent<MeshRenderer>();
            skin=Instantiate(GetComponent<MeshFilter>().sharedMesh);
            skin.name="Moonstring drawn";
            var bind=new Matrix4x4[bones.Length];
            bones[0]=transform;
            bind[0]=Matrix4x4.identity;
            void Bone(int i,string label,Transform parent,Vector3 origin)
            {
                var bone=bones[i]=new GameObject(label).transform;
                bone.SetParent(parent,false);
                bone.position=transform.TransformPoint(origin);
                bind[i]=bone.worldToLocalMatrix*transform.localToWorldMatrix;
            }
            for(int side=0;side<2;side++)
            {
                int k=1+side*2;
                var axis=side==0?Vector3.forward:Vector3.back;
                Bone(k,side==0?"Upper limb":"Lower limb",transform,axis*.093f);
                Bone(k+1,"Recurve",bones[k],axis*.275f);
            }
            Bone(5,"Nock",transform,Pull*.106f);
            var vertices=skin.vertices;
            var weights=new BoneWeight[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                var v=vertices[i];
                float z=Mathf.Abs(v.z);
                int k=v.z>0?1:3;
                int from=0,to=k;
                float u=Mathf.InverseLerp(.066f,.14f,z);
                if (z<.211f && Vector3.Dot(v,Pull)>.071f)
                {
                    from=5;
                    u=z/.211f;
                }
                else if (z>.208f)
                {
                    from=k;
                    to=k+1;
                    u=Mathf.InverseLerp(.208f,.343f,z);
                }
                weights[i]=new BoneWeight{boneIndex0=from,boneIndex1=to,weight0=1-u,weight1=u};
            }
            skin.bindposes=bind;
            skin.boneWeights=weights;
            var child=new GameObject("Moonstring limbs"){layer=gameObject.layer};
            child.transform.SetParent(transform,false);
            limbs=child.AddComponent<SkinnedMeshRenderer>();
            limbs.sharedMesh=skin;
            limbs.sharedMaterials=source.sharedMaterials;
            limbs.shadowCastingMode=source.shadowCastingMode;
            limbs.rootBone=transform;
            limbs.bones=bones;
            limbs.localBounds=new Bounds(Vector3.zero,Vector3.one*1.35f);
            tint=new MaterialPropertyBlock();
            tint.SetTexture("_EmissionMap",source.sharedMaterial.GetTexture("_BaseMap"));
            source.enabled=false;
        }

        internal float RemoteDraw;
        void LateUpdate()
        {
            float target=owner?owner.StringDraw:RemoteDraw;
            if (target<=0 && draw>.8f && (!owner || owner.IsSwinging)) releasedAt=Time.time;
            float age=Time.time-releasedAt;
            draw=target>0 ? target : Mathf.MoveTowards(draw,0,Time.deltaTime*(age<.12f?28:6));
            float ring=age<.32f ? Mathf.Sin(age*82)*Mathf.Exp(-age*16) : 0;
            Pose(draw,ring);
        }

        internal void Pose(float draw,float ring)
        {
            float flex=draw-.16f*ring;
            tint.SetColor(Emission,new Color(.84f,.75f,.63f)+new Color(.65f,2.3f,3.8f)*draw);
            limbs.SetPropertyBlock(tint);
            for(int k=1;k<=3;k+=2)
            {
                float sign=k==1?1:-1;
                bones[k].localRotation=Quaternion.AngleAxis(sign*17*flex,Hinge);
                bones[k+1].localRotation=Quaternion.AngleAxis(sign*10*flex,Hinge);
            }
            bones[5].localPosition=Pull*(.106f+.244f*draw-.04f*ring);
        }

        void OnDisable() { draw=0; releasedAt=-5; }
        void OnDestroy() { if(skin) Destroy(skin); }
    }
}
