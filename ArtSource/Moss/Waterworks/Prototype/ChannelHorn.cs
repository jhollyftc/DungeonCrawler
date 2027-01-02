using UnityEngine;

namespace DungeonGen
{
    // Both dates share the Tripo casting and the dungeon's outlined brass.
    internal static class ChannelHorn
    {
        internal static void Make(Transform room, float x, bool restored)
        {
            var body = Object.Instantiate(Resources.Load<GameObject>("Memories/SpeakingPipe"), room, false);
            body.name = "Speaking brass";
            // The fitted bell sits .561 m forward of the flange at ear height.
            body.transform.localPosition = new(x, 0, .261f);
            body.transform.localRotation = Quaternion.Euler(0, 10 * Mathf.Sign(x), 0);
            var metal = Resources.Load<Material>("Memories/SpeakingBrass");
            var finish = new MaterialPropertyBlock();
            finish.SetColor("_BaseColor", restored ? Color.white : new Color(.81f,.86f,.84f));
            foreach (var plate in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                plate.sharedMaterial = metal;
                plate.SetPropertyBlock(finish);
            }
        }
    }
}
