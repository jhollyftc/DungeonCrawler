using UnityEngine;

namespace DungeonGen
{
    // Spawn rolls are independent of population, loot and Unity's animation RNG.
    [DisallowMultipleComponent]
    internal sealed class GoblinProfile : MonoBehaviour
    {
        static readonly Color[] Skin={
            new(.72f,1.06f,.84f),new(1.11f,.91f,.69f),new(.97f,1.03f,.61f),
            new(.75f,.86f,1.07f),new(.91f,.81f,.76f),new(1.07f,1.08f,.94f)};
        static readonly Color[] Iron={
            new(.81f,.93f,1.12f),new(1.14f,.87f,.69f),new(.89f,.99f,.82f),
            new(.77f,.78f,.84f),new(1.05f,.99f,.9f)};
        static readonly Color[] Eyes={
            new(1.13f,.83f,.37f),new(.55f,.92f,.48f),new(.49f,.81f,.98f),
            new(1,.53f,.18f),new(.89f,.83f,.57f)};
        internal const float MinSize=.95f,MaxSize=1.15f,FeatureStrength=1.55f;
        internal float Size {get;private set;}
        internal Color Metal {get;private set;}
        internal static void Apply(Transform mob,DungeonVisualizer world,int depth)
        {
            if(!mob.TryGetComponent<GoblinFace>(out var face) || !face.skin || mob.TryGetComponent<GoblinProfile>(out _))return;
            var rng=CreatureProfile.Rolls(mob,world,depth);
            float Roll(float min,float max)=>Mathf.Lerp(min,max,(float)rng.NextDouble());
            var profile=mob.gameObject.AddComponent<GoblinProfile>();
            var skin=face.skin;
            // Scale the entire skeleton at its floor pivot, including the held
            // weapon and skinned plates. Leave the agent and controller at 1:1.
            var rig=mob.Find("Armature");
            profile.Size=rig?Roll(MinSize,MaxSize):1;
            if(rig)rig.localScale*=profile.Size;
            void Shape(string name,float weight){
                int slot=skin.sharedMesh.GetBlendShapeIndex("Profile"+name);
                if(slot>=0)skin.SetBlendShapeWeight(slot,weight*FeatureStrength);
            }
            float ears=Roll(-65,67);
            Shape("EarL",ears+Roll(-31,31));
            Shape("EarR",ears+Roll(-31,31));
            Shape("TuskL",Roll(-78,94));
            Shape("TuskR",Roll(-78,94));
            Shape("Nose",Roll(-95,90));
            Shape("Chin",Roll(-93,89));
            var block=new MaterialPropertyBlock();
            void Tint(Renderer renderer,int slot,Color color){
                var mat=renderer.sharedMaterials[slot];
                renderer.GetPropertyBlock(block,slot);
                block.SetColor("_BaseColor",mat.GetColor("_BaseColor")*color);
                renderer.SetPropertyBlock(block,slot);
            }
            // Slot zero also contains the original tunic, leather, metal and teeth.
            skin.GetPropertyBlock(block,0);
            block.SetColor("_GoblinSkinTint",Skin[rng.Next(Skin.Length)]);
            skin.SetPropertyBlock(block,0);
            profile.Metal=Iron[rng.Next(Iron.Length)];
            var plates=skin.transform.Find("Riveted armor");
            if(plates)Tint(plates.GetComponent<Renderer>(),0,profile.Metal);
            skin.GetPropertyBlock(block,1);
            block.SetColor("_IrisTint",Eyes[rng.Next(Eyes.Length)]);
            skin.SetPropertyBlock(block,1);
        }
    }
}

