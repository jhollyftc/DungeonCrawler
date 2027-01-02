using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Rigid sections in Kobold_Dungeon mesh space. Bake into each joint's
    // rest frame so a spawn in mid-animation still fits the same armour.
    public static class FieldForge
    {
        static readonly Dictionary<string,Mesh> shapes=new();
        static Material iron;
        sealed class Smith
        {
            readonly List<Vector3> v=new();
            readonly List<Vector2> uv=new();
            readonly List<int> triangles=new();

            // y, half width, half depth. Each band has its own bevel and UV seam.
            public void Turn(Vector3 centre,Quaternion rotation,int tile,params Vector3[] rings)
            {
                const int n=16;
                int start=v.Count;
                for(int j=0;j<rings.Length;j++)
                for(int k=0;k<=n;k++)
                {
                    float a=k*2*Mathf.PI/n;
                    var r=rings[j];
                    v.Add(centre+rotation*new Vector3(Mathf.Sin(a)*r.y,r.x,Mathf.Cos(a)*r.z));
                    uv.Add(new Vector2(.5f+.25f*(tile%2)+.012f+.225f*k/n,
                        .5f*(tile/2)+.025f+.45f*j/(rings.Length-1)));
                    if(j==0 || k==0)continue;
                    int i=start+j*(n+1)+k;
                    triangles.AddRange(new[]{i-n-2,i-n-1,i,i-n-2,i,i-1});
                }
            }
            public Mesh Bake(string name,Matrix4x4 matrix)
            {
                var mesh=new Mesh{name=name};
                for(int i=0;i<v.Count;i++)v[i]=matrix.MultiplyPoint3x4(v[i]);
                mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();mesh.RecalculateTangents();
                return shapes[name]=mesh;
            }
        }
        static readonly int[] joints={0,2,3,5,6,10,11,15,18};
        internal static bool Equip(KoboldBodyLanguage rig,bool heavy)
        {
            var skin=rig.skin;
            var mat=Resources.Load<Material>("Kobold/BlackIron");
            if(!mat || !skin || skin.bones.Length<22)return false;
            var bone=skin.bones;
            // Legacy plates were fitted to the previous body.
            if(bone.Length<62)foreach(int i in joints)
            {
                if(!heavy && (i==6 || i==11 || i==15 || i==18))continue;
                var plate=Resources.Load<Mesh>("Kobold/Plate"+i);
                if(!plate)continue;
                var piece=new GameObject(plate.name,typeof(MeshFilter),typeof(MeshRenderer));
                piece.layer=skin.gameObject.layer;
                piece.transform.SetParent(bone[i],false);
                piece.GetComponent<MeshFilter>().sharedMesh=plate;
                piece.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
            // The fitted prefab has its origin at the grip and its tip along local +Y.
            var spear=Resources.Load<GameObject>("Kobold/KoboldSpear");
            if(spear)rig.pike=Object.Instantiate(spear,bone[12],false).transform;
            return true;
        }

        public static bool Reforge(Transform actor,bool maul)
        {
            if(!iron)iron=Resources.Load<Material>("GoblinIron/Forged");
            if(!iron)return false;
            foreach(var r in actor.GetComponentsInChildren<MeshRenderer>(true)){
                if(r.name!="Sword" || !r.transform.parent.name.EndsWith("RightHand"))continue;
                string id=maul?"Watch hammer":"Flanged mace";
                if(!shapes.TryGetValue(id,out var mesh)||!mesh){
                    var s=new Smith();
                    var q=Quaternion.Euler(-90,0,0);
                    void Band(int tile,params Vector3[] rings)=>s.Turn(Vector3.zero,q,tile,rings);
                    Band(2,new(-.14f,.003f,.003f),new(-.12f,.027f,.027f),new(.73f,.025f,.025f));
                    foreach(float y in new[]{-.11f,.12f,.53f,.74f})
                        s.Turn(q*Vector3.up*y,q,1,new(-.032f,.025f,.025f),new(0,.055f,.055f),new(.032f,.025f,.025f));
                    if(maul){
                        var h=Quaternion.Euler(0,0,90);
                        s.Turn(Vector3.back*.64f,h,0,new(-.2f,0,0),new(-.18f,.105f,.1f),new(-.12f,.105f,.1f),
                            new(-.083f,.075f,.075f),new(.103f,.08f,.08f),new(.23f,.012f,.012f));
                    }else{
                        Band(0,new(.51f,.03f,.03f),new(.59f,.103f,.103f),new(.72f,.108f,.108f),new(.86f,.001f,.001f));
                        for(int i=0;i<6;i++){
                            var rot=q*Quaternion.Euler(0,i*60,0);
                            s.Turn(rot*new Vector3(0,.65f,.09f),rot,3,new(-.13f,0,0),new(-.014f,.023f,.06f),new(.07f,.023f,.055f),new(.13f,0,0));
                        }
                    }
                    mesh=s.Bake(id,Matrix4x4.Scale(Vector3.one*.01f));
                }
                r.GetComponent<MeshFilter>().sharedMesh=mesh;r.sharedMaterial=iron;
                return true;
            }
            return false;
        }
    }
}
