using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    internal sealed partial class CampaignWing
    {
        GameObject skull,jaw;
        // Sample the posed rig before and after moving a joint. This gives us the actual
        // skull and mandible, with their original UVs, even on non-readable imports.
        void SeparateRemains(SkinnedMeshRenderer skin,Mesh body,bool pinned)
        {
            var points=body.vertices;
            var joints=skin.bones;
            var head=System.Array.Find(joints,t=>t && t.name=="mixamorig:Head");
            var chin=System.Array.Find(joints,t=>t && (t.name=="Chin" || t.name.EndsWith("Jaw",System.StringComparison.OrdinalIgnoreCase)));
            Vector3[] Offset(Transform part)
            {
                if(!part)return points;
                var start=part.position;
                part.position+=Vector3.up;
                var shifted=new Mesh();
                skin.BakeMesh(shifted,false);
                part.position=start;
                var result=shifted.vertices;
                Destroy(shifted);
                return result;
            }
            var raised=Offset(head);
            var open=Offset(chin);
            var group=new int[points.Length];
            for(int i=0;i<group.Length;i++)
                group[i]=(points[i]-open[i]).sqrMagnitude>.1f?2:(points[i]-raised[i]).sqrMagnitude>.1f?1:0;
            var pieces=new List<int>[3,body.subMeshCount];
            for(int j=0;j<body.subMeshCount;j++)
            {
                for(int k=0;k<3;k++)pieces[k,j]=new();
                var triangles=body.GetTriangles(j);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    var part=pieces[group[a]==group[b]?group[a]:group[c],j];
                    part.Add(a);part.Add(b);part.Add(c);
                }
                body.SetTriangles(pieces[0,j],j);
            }

            GameObject Loose(int k,string label)
            {
                var vertices=new List<Vector3>();
                var normals=new List<Vector3>();
                var coords=new List<Vector2>();
                var uv=body.uv;
                var n=body.normals;
                var remap=new Dictionary<int,int>();
                for(int j=0;j<body.subMeshCount;j++)
                {
                    var indices=pieces[k,j];
                    for(int i=0;i<indices.Count;i++)
                    {
                        int v=indices[i];
                        if(!remap.TryGetValue(v,out int dest))
                        {
                            remap[v]=dest=vertices.Count;
                            vertices.Add(skin.transform.position+skin.transform.rotation*points[v]-transform.position);
                            normals.Add(skin.transform.TransformDirection(n[v]));
                            coords.Add(uv[v]);
                        }
                        indices[i]=dest;
                    }
                }
                if(vertices.Count==0)return null;
                Bounds b=new(vertices[0],Vector3.zero);
                foreach(var v in vertices)b.Encapsulate(v);
                for(int i=0;i<vertices.Count;i++)vertices[i]-=b.center;
                var mesh=new Mesh{name=label};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,coords);
                mesh.subMeshCount=body.subMeshCount;
                for(int j=0;j<body.subMeshCount;j++)mesh.SetTriangles(pieces[k,j],j);
                mesh.RecalculateTangents();
                remains.Add(mesh);
                var piece=new GameObject(label);
                piece.transform.SetParent(transform,false);
                piece.transform.localPosition=b.center;
                piece.AddComponent<MeshFilter>().sharedMesh=mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                return piece;
            }
            var crown=Loose(1,"Loosened skull");
            var mandible=Loose(2,"Loose jaw");
            if(!crown)return;
            if(!pinned || Campaign.Run.trial)
            {
                var p=crown.transform.localPosition;
                crown.transform.localPosition=new Vector3(p.x-.38f,.176f,p.z-.49f);
                crown.transform.Rotate(21,76,63);
                if(mandible)mandible.transform.localPosition=new Vector3(p.x+.1f,.062f,p.z-.44f);
                return;
            }

            skull=crown;jaw=mandible;
            Vector3 center=crown.transform.localPosition;
            Vector3 axis=new Vector3(.79f,.63f,-.04f).normalized;
            Vector3 hilt=center+axis*.331f;
            var grip=Block("Lodged dagger",hilt-axis*.09f,new Vector3(.26f,.26f,.4f));
            grip.transform.localRotation=Quaternion.LookRotation(axis);
            grip.layer=LayerMask.NameToLayer("Props");
            grip.GetComponent<BoxCollider>().isTrigger=true;
            grip.AddComponent<CampaignAction>().kind=CampaignAction.Kind.Arm;
            var blade=Instantiate(GearBook.Lookup("GaolKnife").viewmodelPrefab,grip.transform,false);
            blade.transform.localScale*=.69f;
            blade.transform.localPosition=Vector3.forward*.09f;
            foreach(var t in blade.GetComponentsInChildren<Transform>())t.gameObject.layer=0;
            Lamp(hilt+Vector3.right*.23f,new Color(.68f,.87f,1),1.14f,1.46f);
        }

        internal void FreeBlade()
        {
            WorldCue.Latch.Play(skull.transform.position,.36f,.82f);
            void Drop(GameObject piece,bool round)
            {
                if(!piece)return;
                piece.layer=LayerMask.NameToLayer("Props");
                var bounds=piece.GetComponent<MeshFilter>().sharedMesh.bounds;
                Collider shape;
                if(round)
                {
                    var sphere=piece.AddComponent<SphereCollider>();
                    sphere.radius=Mathf.Min(bounds.extents.y,bounds.extents.z)*.91f;
                    shape=sphere;
                }
                else shape=piece.AddComponent<BoxCollider>();
                shape.excludeLayers=LayerMask.GetMask("Player","NPC");
                var body=piece.AddComponent<Rigidbody>();
                body.mass=round?1.1f:.23f;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                body.angularDamping=round?.83f:2.5f;
                var impulse=transform.TransformDirection(round?new Vector3(.96f,.24f,1.19f):new Vector3(.54f,.04f,-.44f));
                body.linearVelocity=impulse;
                body.angularVelocity=Vector3.Cross(Vector3.up,impulse)*6;
                PropFoley.Attach(body,PropFoley.Kind.Bone);
            }
            Drop(skull,true);Drop(jaw,false);
        }
    }
}
