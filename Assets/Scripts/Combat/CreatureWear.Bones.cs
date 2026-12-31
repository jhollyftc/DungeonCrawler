using UnityEngine;
using System.Collections.Generic;

namespace DungeonGen
{
    public sealed partial class CreatureWear
    {
        [System.Flags] enum Bone : byte { None=0, Jaw=1, Skull=2, Left=4, Right=8 }
        const Bone Head=Bone.Skull|Bone.Jaw;
        const Bone Arms=Bone.Left|Bone.Right;
        Bone lost;
        Anatomy anatomy;
        SkinnedMeshRenderer fingers;
        Mesh wholeHands;
        internal bool Headless=>(lost & Bone.Skull)!=0;
        internal bool Voiceless=>(lost & Head)!=0;
        internal bool MissingArm(bool right)=>(lost & (right?Bone.Right:Bone.Left))!=0;
        internal bool MissingJoint(string joint)=>joint switch {
            "mixamorig:Head"=>Headless,
            "mixamorig:LeftArm" or "mixamorig:LeftForeArm"=>MissingArm(false),
            "mixamorig:RightArm" or "mixamorig:RightForeArm"=>MissingArm(true),
            _=>false
        };

        // The two authored skins have identical triangle order and different
        // vertices. Classify on the living chin weights BEFORE ragdoll reweighting.
        // Retain vertex order and bind poses so all masks use the same live rig.
        sealed class Anatomy
        {
            readonly Bone[] groups;
            readonly Dictionary<(Mesh,Bone),Mesh> skins=new();
            readonly Dictionary<(Mesh,Bone),int[]> pieces=new();
            readonly int[] original;
            public Anatomy(SkinnedMeshRenderer skin,bool hands)
            {
                var mesh=skin.sharedMesh;
                var joints=skin.bones;
                var bones=mesh.boneWeights;
                original=mesh.triangles;
                var owners=new Bone[joints.Length];
                for(int i=0;i<owners.Length;i++)
                {
                    for(var t=joints[i];t && t!=skin.rootBone;t=t.parent)
                    {
                        owners[i]=t.name switch {
                            "mixamorig:LeftArm"=>Bone.Left, "mixamorig:RightArm"=>Bone.Right,
                            "Chin" or "mixamorig:Chin"=>Bone.Jaw, "mixamorig:Head"=>Bone.Skull, _=>Bone.None
                        };
                        if(owners[i]!=Bone.None)break;
                    }
                }
                Bone Region(int i)
                {
                    var w=bones[i];
                    // The mandible is shared equally with the skull at UV seams.
                    if(!hands && w.weight1>.2f && owners[w.boneIndex1]==Bone.Jaw)return Bone.Jaw;
                    return owners[w.boneIndex0];
                }
                groups=new Bone[original.Length/3];
                for(int i=0;i<groups.Length;i++)
                {
                    var a=Region(original[i*3]);
                    var b=Region(original[i*3+1]);
                    var c=Region(original[i*3+2]);
                    groups[i]=a==b || a==c?a:b;
                }
            }

            int[] Select(int[] indices,Bone mask,bool matching)
            {
                var faces=new List<int>();
                for(int i=0;i<groups.Length;i++)
                {
                    if(((groups[i]&mask)!=0)!=matching)continue;
                    faces.Add(indices[i*3]);faces.Add(indices[i*3+1]);faces.Add(indices[i*3+2]);
                }
                return faces.ToArray();
            }
            public int[] Piece(Bone mask,Mesh alternate=null)
            {
                if(pieces.TryGetValue((alternate,mask),out var tris))return tris;
                var indices=alternate?alternate.triangles:original;
                if(indices.Length!=original.Length)return System.Array.Empty<int>();
                return pieces[(alternate,mask)]=Select(indices,mask,true);
            }
            public Mesh Skin(Mesh source,Bone mask)
            {
                if(mask==0)return source;
                if(skins.TryGetValue((source,mask),out var result) && result)return result;
                var indices=source.triangles;
                if(indices.Length!=original.Length)return source;
                result=Instantiate(source);
                result.name=source.name+" without "+mask;
                result.SetTriangles(Select(indices,mask,false),0,false);
                return skins[(source,mask)]=result;
            }
            public void Clear(){foreach(var m in skins.Values)if(m)Destroy(m);}
        }

        static readonly Dictionary<Mesh,Anatomy> layouts=new();
        static void ResetBones()
        {
            foreach(var layout in layouts.Values)layout.Clear();
            layouts.Clear();
        }
        internal static void PrepareBones(SkeletonBreakup rig)
        {
            void PrepareSkin(SkinnedMeshRenderer skin,bool hands)
            {
                if(skin && skin.sharedMesh && skin.sharedMesh.isReadable && !layouts.ContainsKey(skin.sharedMesh))
                    layouts.Add(skin.sharedMesh,new Anatomy(skin,hands));
            }
            PrepareSkin(rig.body,false);
            if(rig.TryGetComponent<SkeletonFingers>(out var digits))PrepareSkin(digits.hands,true);
        }

        bool EnsureAnatomy(Mesh standing)
        {
            if(anatomy!=null)return true;
            if(!TryGetComponent<SkeletonBreakup>(out var rig) || !rig.Brittle)return false;
            brokenBody=rig.body;
            intact=standing?standing:brokenBody.sharedMesh;
            if(rig.TryGetComponent<SkeletonFingers>(out var digits) && digits.hands)
            {
                fingers=digits.hands;
                wholeHands=fingers.sharedMesh;
            }
            return layouts.TryGetValue(intact,out anatomy);
        }

        void Fracture(DamageInfo hit,Vector3 site)
        {
            var standing=TryGetComponent<SkeletonAmbush>(out var ambush)?ambush.Reassembling:null;
            if(!EnsureAnatomy(standing))return;
            var scattered=standing?GetComponent<SkeletonBreakup>().separatedSkin:null;

            // Direct high cuts lift off the skull. Glancing blows under the
            // chin take the jaw. Leave a striking arm for the last desperate swing.
            bool armGone=(lost&Arms)!=0;
            var side=site.x<0?Bone.Left:Bone.Right;
            Bone next;
            if(!Headless && site.y>size*.887f)next=Head;
            else if(!armGone && (Headless || Mathf.Abs(site.x)>size*.105f))next=side;
            else if(!Voiceless && (site.y>size*.733f || armGone))next=Bone.Jaw;
            else if(!armGone)next=side;
            else next=Head;
            next &= ~lost;
            if(next==Bone.None)return;
            bool arm=(next&Arms)!=0;
            bool close=!AudioCull.TooFar(transform,14);
            if(close)
            {
                var chip=Eject(anatomy.Piece(next,scattered),hit.direction,brokenBody);
                if(chip)
                {
                    chip.name="Lost "+next;
                    var rb=chip.GetComponent<Rigidbody>();
                    var outwards=Vector3.ProjectOnPlane(chip.transform.position-transform.position,Vector3.up);
                    rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                    rb.maxDepenetrationVelocity=2;
                    rb.linearVelocity=hit.direction.normalized*1.75f+outwards.normalized*1.24f+
                        Vector3.up*(arm?1.46f:2.32f);
                    rb.angularVelocity=transform.right*(arm?-7:9)+transform.forward*(site.x<0?-5:5);
                    if(arm && wholeHands && layouts.TryGetValue(wholeHands,out var digits))
                        Eject(digits.Piece(next),hit.direction,fingers,chip.transform);
                }
            }
            lost|=next;
            brokenBody.sharedMesh=anatomy.Skin(scattered?scattered:intact,lost);
            if(arm && wholeHands && layouts.TryGetValue(wholeHands,out var hands))
                fingers.sharedMesh=hands.Skin(wholeHands,lost&Arms);
            if(Headless && TryGetComponent<SkeletonEyes>(out var eyes) && eyes.embers)eyes.embers.enabled=false;
        }

        void RestoreBones()
        {
            if(lost==0)return;
            lost=Bone.None;
            if(fingers && wholeHands)fingers.sharedMesh=wholeHands;
        }
    }
}
