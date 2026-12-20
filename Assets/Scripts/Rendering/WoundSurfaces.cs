using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonGen
{
    // Sparse skin samples for locating impacts without keeping readable meshes
    // in the build. Each sample follows the two strongest bone influences.
    [PreferBinarySerialization]
    public sealed class WoundSurfaces : ScriptableObject
    {
        [Serializable]
        public struct Sample
        {
            public int primary, secondary;
            public Vector3 a, b, normal;
            public float blend;
        }

        [Serializable]
        public struct Skin
        {
            public Mesh mesh;
            public Sample[] points;
        }
        public Skin[] skins;

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Dungeon/Rebuild wound surfaces")]
        public static void Bake()
        {
            var paths = new[] { "Goblin/Goblin_Expressions", "Kobold/Kobold_Skin", "Ogre/Ogre_Expressions" };
            var result = new List<Skin>();
            foreach (var path in paths)
            {
                var mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Characters/"+path+".asset");
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var weights = mesh.boneWeights;
                var bind = mesh.bindposes;
                if (weights.Length != mesh.vertexCount || normals.Length != mesh.vertexCount || vertices.Length==0)
                    throw new InvalidOperationException("Missing skin data for "+path);
                float spacing = mesh.bounds.size.y / 52;
                var cells = new HashSet<Vector3Int>();
                var points = new List<Sample>();
                for (int i=0;i<vertices.Length;i++)
                {
                    var p=vertices[i];
                    if (!cells.Add(Vector3Int.RoundToInt(p/spacing))) continue;
                    var w=weights[i];
                    int j=w.boneIndex0, k=w.weight1>0 ? w.boneIndex1 : j;
                    if (w.weight0<=0) continue;
                    points.Add(new Sample {
                        primary=j, secondary=k, blend=w.weight1/(w.weight0+w.weight1),
                        a=bind[j].MultiplyPoint3x4(p), b=bind[k].MultiplyPoint3x4(p),
                        normal=bind[j].MultiplyVector(normals[i]).normalized
                    });
                }
                result.Add(new Skin {mesh=mesh,points=points.ToArray()});
                Debug.Log("Wound samples "+mesh.name+" "+points.Count);
            }
            const string dest="Assets/Art/VFX/WoundSurfaces.asset";
            var data=UnityEditor.AssetDatabase.LoadAssetAtPath<WoundSurfaces>(dest);
            if (!data)
            {
                data=CreateInstance<WoundSurfaces>();
                UnityEditor.AssetDatabase.CreateAsset(data,dest);
            }
            data.skins=result.ToArray();
            UnityEditor.EditorUtility.SetDirty(data);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(data);
            var style=UnityEditor.AssetDatabase.LoadAssetAtPath<RoomStyle>("Assets/_Settings/RoomStyle.asset");
            style.woundSurfaces=data;
            UnityEditor.EditorUtility.SetDirty(style);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(style);
        }
#endif
    }
}