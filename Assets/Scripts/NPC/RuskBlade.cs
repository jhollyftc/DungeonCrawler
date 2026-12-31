using UnityEngine;

namespace DungeonGen
{
    internal static class RuskBlade
    {
        internal const string Key="RuskGreatsword";

        // Both meshes point down local -Z with their pivot at the palm.
        // Keep the guard's calibrated grip and the existing release hook,
        // but remove the old FBX units and Rusk's extra character scale.
        internal static void Fit(MeshRenderer sword)
        {
            var model=GearBook.Lookup(Key).worldPrefab;
            sword.GetComponent<MeshFilter>().sharedMesh=model.GetComponent<MeshFilter>().sharedMesh;
            sword.sharedMaterial=model.GetComponent<MeshRenderer>().sharedMaterial;
            var grip=sword.transform;
            grip.localScale/=Mathf.Abs(grip.lossyScale.z);
        }
    }
}
