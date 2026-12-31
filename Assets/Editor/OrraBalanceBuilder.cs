using UnityEditor;
using UnityEngine;

// The GLB is one continuous casting, even where the rings pass through
// the hooks. Skin just the joints so there are no exposed cut surfaces.
public static class OrraBalanceBuilder
{
    public static void Bake()
    {
        const string key="OrraBalance", path="Assets/Art/RoomKit/"+key;
        RoomKitBuilder.Dress(key,.0015f);
        var root=new GameObject(key);
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx"));
        try
        {
            var source=model.GetComponentInChildren<MeshFilter>();
            var bounds=source.GetComponent<Renderer>().bounds;
            float size=bounds.size.y;
            if(Mathf.Abs(size-1.29f)>.001f || Mathf.Abs(bounds.min.y)>.001f ||
               Mathf.Abs(bounds.size.x-.882f)>.002f)
                throw new System.InvalidOperationException("Unexpected balance axes or scale "+bounds);
            Transform Joint(string name,Transform parent,float x,float y)
            {
                var joint=new GameObject(name).transform;
                joint.SetParent(parent,false);
                joint.position=new Vector3(x,y,0)*size;
                return joint;
            }
            var beam=Joint("Beam",root.transform,0,.877f);
            Transform[] bones={root.transform,beam,Joint("Left pan",beam,-.231f,.862f),
                Joint("Right pan",beam,.231f,.862f)};
            Joint("Wax seat",root.transform,0,.534f).localPosition+=Vector3.forward*.19f;
            var skin=new GameObject("Brass and oak").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(root.transform,false);
            skin.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            skin.transform.localScale=source.transform.lossyScale;
            var mesh=Object.Instantiate(source.sharedMesh);
            mesh.name=key;
            var vertices=mesh.vertices;
            var weights=new BoneWeight[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                Vector3 p=skin.transform.TransformPoint(vertices[i])/size;
                float x=Mathf.Abs(p.x);
                bool pan=p.y>.58f && p.y<.874f && x>(p.y>.80f?.205f:.10f);
                float w=p.y<.58f?1:pan?Mathf.InverseLerp(.874f,.847f,p.y):
                    (1-Mathf.InverseLerp(.025f,.043f,x))*
                    Mathf.InverseLerp(.019f,.037f,Mathf.Abs(p.y-.877f));
                int other=pan?(p.x<0?2:3):0;
                weights[i]=new BoneWeight{boneIndex0=w>.5f?other:1,boneIndex1=w>.5f?1:other,
                    weight0=Mathf.Max(w,1-w),weight1=Mathf.Min(w,1-w)};
            }
            mesh.boneWeights=weights;
            mesh.bindposes=System.Array.ConvertAll(bones,b=>b.worldToLocalMatrix*skin.localToWorldMatrix);
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path+".asset");
            if(saved){EditorUtility.CopySerialized(mesh,saved); Object.DestroyImmediate(mesh);}
            else{saved=mesh; AssetDatabase.CreateAsset(saved,path+".asset");}
            AssetDatabase.SaveAssetIfDirty(saved);
            skin.sharedMesh=saved;
            skin.bones=bones;
            skin.rootBone=root.transform;
            skin.localBounds=bounds;
            skin.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Moss/"+key+".prefab"))
                throw new System.InvalidOperationException(key);
            Debug.Log("Orra's balance "+bounds+" "+saved.vertexCount+" vertices");
        }
        finally { Object.DestroyImmediate(model); Object.DestroyImmediate(root); }
    }
}
