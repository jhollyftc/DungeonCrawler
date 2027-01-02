using UnityEngine;

namespace DungeonGen
{
    // Roll once per spawn, independently of loot, AI and population order.
    // Only ordinary population members enter here. Authored story actors
    // (the Brothers, Rusk and the prisoner) retain their own appearance.
    [DisallowMultipleComponent]
    internal sealed class CreatureProfile : MonoBehaviour
    {
        internal static System.Random Rolls(Transform mob,DungeonVisualizer world,int depth)
        {
            var p=Vector3Int.RoundToInt(world.transform.InverseTransformPoint(mob.position)*10);
            int key=unchecked(world.seed*397 ^ depth*486187739 ^ p.x*73856093 ^ p.y*19349663 ^ p.z*83492791);
            return new System.Random(key);
        }

        static readonly Color[] Bone={
            new(1.05f,.88f,.64f),new(.81f,.94f,1.06f),new(.77f,.75f,.62f),
            new(1.06f,1.02f,.91f),new(.96f,.72f,.54f),new(.83f,.92f,.73f)};
        static readonly Color[] Plate={
            new(.68f,.86f,1.2f),new(1.22f,.78f,.52f),new(.74f,.73f,.8f),
            new(.64f,.96f,.84f),new(1.18f,1.02f,.72f)};
        static readonly Color[] Embers={
            new(.35f,.89f,1),new(.45f,1,.69f),new(.75f,.59f,1),new(.64f,.79f,1)};
        static readonly Color[] Scales={
            new(1.23f,.77f,.51f),new(.77f,1.16f,.88f),new(.66f,.88f,1.19f),
            new(1.12f,.96f,.67f),new(.8f,.63f,.69f),new(1.12f,1.09f,1)};
        static readonly Color[] Iris={
            new(1,.56f,.11f),new(.42f,.97f,.39f),new(.2f,.84f,1),new(1,.87f,.42f)};
        static readonly Color[] Gel={
            new(.58f,1.12f,.79f),new(1.19f,.82f,.48f),new(.67f,1.04f,1.47f),
            new(1.07f,1.12f,.64f),new(.72f,.82f,1.32f),new(.76f,.95f,.42f)};

        internal float Size {get;private set;}
        internal Color Tint {get;private set;}

        internal static void Apply(Transform mob,DungeonVisualizer world,int depth)
        {
            if(mob.TryGetComponent<GoblinFace>(out _)){GoblinProfile.Apply(mob,world,depth);return;}
            if(mob.TryGetComponent<CreatureProfile>(out _))return;
            bool skeleton=mob.TryGetComponent<SkeletonBodyLanguage>(out _);
            bool jelly=mob.TryGetComponent<SlimeBodyLanguage>(out _);
            if(!mob.TryGetComponent<KoboldBodyLanguage>(out var kobold) && !skeleton && !jelly)return;

            var profile=mob.gameObject.AddComponent<CreatureProfile>();
            var rng=Rolls(mob,world,depth);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            Color Pick(Color[] colors)=>colors[rng.Next(colors.Length)];
            var rig=mob.Find("Armature");
            var bones=mob.GetComponentsInChildren<Transform>(true);
            void Shape(string name,Vector3 scale)
            {
                var part=System.Array.Find(bones,t=>t.name==name);
                if(part)part.localScale=Vector3.Scale(part.localScale,scale);
            }
            var properties=new MaterialPropertyBlock();
            if(kobold)
            {
                profile.Size=Range(.93f,1.1f);
                kobold.FitStature(profile.Size);
                float ear=Range(.77f,1.26f);
                foreach(var side in new[]{"LeftEar","RightEar"})
                    Shape(side,Vector3.one*(ear+Range(-.089f,.089f)));
                Shape("Head",new(Range(.92f,1.11f),Range(.94f,1.08f),Range(.88f,1.15f)));
                Shape("Jaw",new(Range(.91f,1.11f),Range(.88f,1.15f),Range(.94f,1.06f)));
                Shape("Tail0",Vector3.one*Range(.84f,1.13f));
                profile.Tint=Pick(Scales);
                if(kobold.skin && kobold.skin.sharedMaterials.Length>1){
                    kobold.skin.GetPropertyBlock(properties,1);
                    properties.SetColor("_IrisTint",Pick(Iris));
                    kobold.skin.SetPropertyBlock(properties,1);
                }
            }
            else if(skeleton)
            {
                profile.Size=Range(.945f,1.085f);
                if(rig)rig.localScale*=profile.Size;
                Shape("mixamorig:Head",new(Range(.91f,1.13f),Range(.94f,1.09f),Range(.94f,1.08f)));
                Shape("chin",new(Range(.92f,1.09f),Range(.86f,1.16f),Range(.94f,1.08f)));
                if(mob.TryGetComponent<SkeletonEyes>(out var eyes))eyes.Hue=Pick(Embers);
                profile.Tint=Pick(Bone);
            }
            else
            {
                profile.Size=Range(.9f,1.12f);
                float width=Range(.89f,1.14f);
                // FBX up can be local Z. Preserve the floor pivot and let
                // the existing pooling animation compose over this rest scale.
                if(rig){
                    var axis=rig.InverseTransformDirection(Vector3.up);
                    var shape=Vector3.one*width+Vector3.Scale(axis,axis)*(1/width-width);
                    rig.localScale=Vector3.Scale(rig.localScale,shape)*profile.Size;
                }
                profile.Tint=Pick(Gel);
            }
            Color plate=Pick(Plate);
            foreach(var mesh in mob.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mat=mesh.sharedMaterial;
                if(!mat || !mat.HasProperty("_BaseColor"))continue;
                mesh.GetPropertyBlock(properties);
                if(kobold && mesh==kobold.skin)
                {
                    // The skin and dark leather share one atlas. Tail skin
                    // is a separate mesh and can take the full dye.
                    properties.SetColor("_KoboldSkinTint",profile.Tint);
                }
                else if(skeleton && (mat.name.StartsWith("ArmoredSkeleton") || mat.name.StartsWith("ShrineSkeleton")))
                {
                    properties.SetColor("_BoneTint",profile.Tint);
                    properties.SetColor("_KitTint",plate);
                }
                else
                {
                    properties.SetColor("_BaseColor",mat.GetColor("_BaseColor")*profile.Tint);
                    if(jelly && mat.HasProperty("_EmissionColor"))
                        properties.SetColor("_EmissionColor",mat.GetColor("_EmissionColor")*profile.Tint);
                }
                mesh.SetPropertyBlock(properties);
            }
        }
    }
}
