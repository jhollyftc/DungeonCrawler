using UnityEngine;
using UnityEditor;
using System.Linq;
using System.IO;
using DungeonGen;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using UnityEngine.AI;
// Copy to Assets/Editor to regenerate the prefab from the Blender export.
public static class StonehideImporter
{
    const string dir = "Assets/Art/Characters/CavernTroll/";
    static GameObject Base() => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Ogre/Ogre_Dungeon.prefab"));
    [MenuItem("Tools/Forgotten/Rebuild Stonehide")]
    public static void Bake()
    {
        var go = Base();
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rig = go.GetComponent<OgreBodyLanguage>();
            rig.cavernTroll = true; rig.tempo = .88f;
            var skin = rig.skin; var bones = skin.bones;
            using var data = new BinaryReader(File.OpenRead("Tools/CavernTroll/Stonehide.bytes"));
            int N = data.ReadInt32(), count = data.ReadInt32();
            float F() => data.ReadSingle();
            Vector3 Read() => new Vector3(F(), F(), F());
            float S(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>();
            var weights = new List<BoneWeight>(); var body = new List<int>(); var eye = new List<int>(); var mouth = new List<int>();
            var shapes = new[] { "JawOpen", "BrowUpLeft", "BrowUpRight", "Scowl", "Blink", "CheekLift", "LipCurl", "Grin", "Sneer", "Fist.L", "Fist.R", "Stone.L", "Stone.R", "Half.L", "Half.R" };
            var morph = shapes.Select(_ => new List<Vector3>()).ToArray();
            BoneWeight Pair(int a, int b, float t) => new BoneWeight { boneIndex0 = t > .5f ? b : a, boneIndex1 = t > .5f ? a : b, weight0 = Max(t, 1 - t), weight1 = Min(t, 1 - t) };
            void Add(Vector3 p, Vector3 n, Vector2 tex, BoneWeight weight)
            {
                vs.Add(p); ns.Add(n); uv.Add(tex); weights.Add(weight); foreach (var m in morph) m.Add(Vector3.zero);
            }

            // Fit the T-pose to the combat rig while retaining the separate cloth skin.
            Vector3 Fit(Vector3 p)
            {
                float a = Abs(p.x), s = Sign(p.x);
                float limb = S(.096f, .185f, a) * S(.396f, .458f, p.y);
                float z = p.z * 3.24f + .154f - .17f * (1 - S(.074f, .175f, p.y)) - .14f * S(.355f, .525f, p.y);
                float hand = S(.307f, .357f, a);
                float x = a < .26f ? .646f + (a - .26f) * 2.43f : .646f + (a - .26f) * 3.2061856f;
                float armZ = -.033f + (p.z + .061f) * 2.62f + .115f * S(.26f, .357f, a);
                float fullness = 1 + .12f * S(.145f, .218f, a) * (1 - S(.263f, .328f, a));
                armZ += (p.z + .061f) * 2.62f * (fullness - 1);
                var arm = new Vector3(s * x, 1.54f + (p.y - .486f) * 2.9f * fullness, armZ);
                arm = Vector3.Lerp(arm, new Vector3(s * (.957f + (a - .357f) * 2.38f), 1.548f + (p.y - .486f) * 2.38f, .103f + (p.z + .052f) * 2.38f), hand);
                return Vector3.Lerp(new Vector3(p.x * 3.16f, p.y * 3.24f, z), arm, limb);
            }
            for (int i = 0; i < N; i++)
            {
                var raw = Read(); var normal = Read(); var tex = new Vector2(F(), F());
                var w = new BoneWeight { boneIndex0 = (int)F(), boneIndex1 = (int)F(), boneIndex2 = (int)F(), boneIndex3 = (int)F(), weight0 = F(), weight1 = F(), weight2 = F(), weight3 = F() };
                var point = Fit(raw);
                Add(point, normal, tex, w);
                for (int k = 0; k < shapes.Length; k++)
                {
                    var delta = Read();
                    // Bent fingertips can descend below the T-pose arm mask. Keep them in
                    // the wrist's local scale instead of reclassifying them as torso vertices.
                    morph[k][i] = k >= 9 ? delta * 2.38f : Fit(raw + delta) - point;
                }
            }
            for (int i = 0; i < count; i++) body.Add(data.ReadUInt16());
            System.Array.Resize(ref bones, 36);
            for (int side = 0; side < 2; side++)
            {
                int shin = 15 + 3 * side;
                float sign = side == 0 ? -1 : 1;
                bones[6 + 5 * side].position = new Vector3(.646f * sign, 1.54f, -.033f);
                bones[7 + 5 * side].position = new Vector3(.957f * sign, 1.548f, .103f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[6 + 5 * side]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[7 + 5 * side]);
                var foot = bones[shin + 1].position;
                bones[shin].position = new Vector3(.278f * sign, .567f, .05f);
                bones[shin + 1].position = foot;
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[shin]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[shin + 1]);
                var hip = new GameObject(side == 0 ? "Hip.L" : "Hip.R").transform;
                hip.SetParent(bones[shin - 1], false); bones[24 + side] = hip;
                var cap = new GameObject(side == 0 ? "Knee.L" : "Knee.R").transform;
                cap.SetParent(bones[shin], false); bones[22 + side] = cap;
            }

            for (int i = 0; i < 4; i++)
            {
                var panel = new GameObject(new[] { "Leather.L", "Leather.R", "Apron", "Back flap" }[i]).transform;
                panel.SetParent(bones[0], false);
                panel.position = Fit(i < 2 ? new Vector3((i * 2 - 1) * .068f, .297f, -.045f) : new Vector3(0, .32f, i == 2 ? .042f : -.126f));
                bones[26 + i] = panel;
            }
            for (int side = 0; side < 2; side++)
            {
                for (int j = 0; j < 3; j++)
                {
                    var joint = new GameObject(new[] { "Deltoid", "Elbow", "Cuff" }[j] + (side == 0 ? ".L" : ".R")).transform;
                    joint.SetParent(bones[5 + 5 * side + j], false);
                    bones[30 + 3 * side + j] = joint;
                }
            }
            skin.bones = bones;
            Vector3 Open(Vector3 p) => Quaternion.Euler(24, 0, 0) * (p - Fit(new Vector3(0, .55f, .035f))) + Fit(new Vector3(0, .55f, .035f)) - p;
            void Globe(Vector3 center, Vector3 radii, int bone, List<int> faces, float gape)
            {
                int start = vs.Count; const int rings = 16, steps = 28;
                for (int v = 0; v <= rings; v++) for (int u = 0; u < steps; u++)
                    {
                        float r = PI * v / rings, t = 2 * PI * u / steps;
                        var unit = new Vector3(Sin(r) * Cos(t), Sin(r) * Sin(t), Cos(r)); var d = Vector3.Scale(unit, radii);
                        var point = center + d; var normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                        Add(point, normal, new Vector2(.5f + unit.x * .49f, .5f + unit.y * .49f), Pair(bone, bone, 0));
                        if (bone >= 20) morph[4][vs.Count - 1] = new Vector3(0, -d.y * .93f, -.039f);
                        else morph[0][vs.Count - 1] = Open(point) * gape;
                        if (v == rings) continue;
                        int a = start + v * steps + u, b = start + v * steps + (u + 1) % steps;
                        if (v > 0) faces.AddRange(new[] { a, a + steps, b });
                        if (v < rings - 1) faces.AddRange(new[] { b, a + steps, b + steps });
                    }
            }
            for (int side = 0; side < 2; side++)
            {
                var center = Fit(new Vector3(side == 0 ? -.018f : .018f, .589f, .078f));
                bones[20 + side].position = center;
                Globe(center, new Vector3(.027f, .022f, .026f), 20 + side, eye, 0);
            }
            Globe(Fit(new Vector3(0, .535f, .076f)), new Vector3(.053f, .016f, .047f), 3, mouth, .81f);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(dir + "Stonehide.asset");
            if (!mesh) { mesh = new Mesh { name = "Stonehide" }; AssetDatabase.CreateAsset(mesh, dir + "Stonehide.asset"); }
            mesh.ClearBlendShapes(); mesh.Clear(false); mesh.subMeshCount = 3;
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0, uv); mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * skin.localToWorldMatrix).ToArray();
            mesh.SetTriangles(body, 0); mesh.SetTriangles(eye, 1); mesh.SetTriangles(mouth, 2); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            // Transport normals with the hand and arm correctives, welding UV copies only for this calculation.
            Vector3[] LimbNormals(Vector3[] delta)
            {
                var sums = new Dictionary<Vector3, Vector3>();
                for (int i = 0; i < body.Count; i += 3)
                {
                    int a = body[i], b = body[i + 1], c = body[i + 2];
                    if (vs[a].y < 1.12f) continue;
                    Vector3 p = vs[a] + delta[a];
                    Vector3 n = Vector3.Cross(vs[b] + delta[b] - p, vs[c] + delta[c] - p);
                    for (int k = 0; k < 3; k++)
                    {
                        var key = vs[body[i + k]];
                        sums.TryGetValue(key, out var prior);
                        sums[key] = prior + n;
                    }
                }
                return vs.Select(p => sums.TryGetValue(p, out var n) ? n.normalized : Vector3.zero).ToArray();
            }
            var rest = LimbNormals(new Vector3[vs.Count]);
            void Frame(string label, Vector3[] delta, float weight, bool transport)
            {
                Vector3[] dn = null, dt = null;
                if (transport)
                {
                    dn = new Vector3[vs.Count]; dt = new Vector3[vs.Count];
                    var tangents = mesh.tangents;
                    var moved = LimbNormals(delta);
                    for (int j = 0; j < dn.Length; j++)
                    {
                        if (delta[j].sqrMagnitude < 1e-12f || rest[j].sqrMagnitude < .5f || moved[j].sqrMagnitude < .5f) continue;
                        var rotate = Quaternion.FromToRotation(rest[j], moved[j]);
                        dn[j] = rotate * ns[j] - ns[j];
                        Vector3 tangent = tangents[j];
                        dt[j] = rotate * tangent - tangent;
                    }
                }
                mesh.AddBlendShapeFrame(label, weight, delta, dn, dt);
            }
            for (int i = 0; i < 13; i++)
            {
                if (i == 9 || i == 10) Frame(shapes[i], morph[i + 4].ToArray(), 50, true);
                Frame(shapes[i], morph[i].ToArray(), 100, i >= 9);
            }
            var poses = new[] { "Raise", "Overhead", "Release" };
            var lifts = poses.Select(_ => new Vector3[vs.Count]).ToArray();
            using (var reader = new BinaryReader(File.OpenRead("Tools/CavernTroll/LiftShapes.bytes")))
            {
                for (int i = 0; i < N; i++) foreach (var lift in lifts)
                        lift[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            }
            for (int j = 0; j < poses.Length; j++) Frame(poses[j], lifts[j], 100, true);
            T Save<T>(T obj, string file) where T : UnityEngine.Object
            {
                string path = dir + file; var existing = AssetDatabase.LoadAssetAtPath<T>(path);
                if (existing) { EditorUtility.CopySerialized(obj, existing); EditorUtility.SetDirty(existing); return existing; }
                AssetDatabase.CreateAsset(obj, path); return obj;
            }
            Texture2D Tex(string suffix)
            {
                string path = dir + "Stonehide_" + suffix + ".png"; var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = suffix == "Relief" ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.sRGBTexture = suffix == "Hide"; imp.maxTextureSize = suffix == "Surface" ? 1024 : 2048; imp.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var mat = new Material(skin.sharedMaterials[0]) { name = "TrollHide" };
            mat.SetTexture("_BaseMap", Tex("Hide")); mat.SetTexture("_BumpMap", Tex("Relief")); mat.SetTexture("_MaskMap", Tex("Surface"));
            mat.SetColor("_BaseColor", new Color(.94f, 1, .91f, 1)); mat.SetFloat("_BumpScale", .68f);
            var iris = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Models/Materials/Goblin_Eyes.mat")) { name = "DeepAmber" };
            iris.SetFloat("_RimThreshold", .30f); iris.SetColor("_EmissionColor", new Color(.085f, .035f, .004f));
            var tongue = new Material(mat) { name = "TrollTongue" }; tongue.SetTexture("_BaseMap", null); tongue.SetTexture("_BumpMap", null); tongue.SetTexture("_MaskMap", null); tongue.SetColor("_BaseColor", new Color(.31f, .028f, .036f)); tongue.SetFloat("_OutlineWidth", 0);
            EditorUtility.SetDirty(mesh); skin.sharedMesh = mesh; skin.sharedMaterials = new[] { Save(mat, "TrollHide.mat"), Save(iris, "DeepAmber.mat"), Save(tongue, "TrollTongue.mat") };
            var encounter = go.GetComponent<OgreEncounter>(); var gait = go.GetComponent<OgreLocomotion>(); var hp = go.GetComponent<Health>(); var step = go.GetComponent<OgreFootfall>();
            hp.max = 215; encounter.hookDamage = 19; encounter.slamDamage = 32; encounter.stompDamage = 23;
            var voice=go.GetComponent<CreatureAudio>();
            AudioClip[] Clips(params string[] names)=>names.Select(name=>AssetDatabase.LoadAssetAtPath<AudioClip>(dir+"Audio/"+name+".wav") ?? throw new FileNotFoundException(name)).ToArray();
            step.cameraImpulse=.26f;step.vibrationRadius=6.5f;step.volume=.68f;
            step.steps=Clips("Stride0","Stride1","Stride2","Stride3","Stride4");
            voice.steps=step.steps;voice.idle=Clips("Idle");voice.alert=Clips("Alert");voice.taunt=Clips("Idle","Throw");
            voice.attack=Clips("Attack","Heave");voice.heave=Clips("Throw");voice.hurt=Clips("Hurt");voice.stagger=Clips("Hurt");
            voice.death=Clips("Death");voice.slam=Clips("Slam");voice.stomp=Clips("Stomp");voice.fall=Clips("Fall");
            voice.stoneBreak=Clips("Rock")[0];voice.voiceLevel=.58f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(voice);
            gait.patrolSpeed = .92f; gait.pursuitSpeed = 2.38f; gait.acceleration = 3.05f;
            var cc = go.GetComponent<CharacterController>(); cc.radius = .47f; var nav = go.GetComponent<NavMeshAgent>(); nav.radius = .48f;
            go.name = "CavernTroll";
            foreach (var o in new UnityEngine.Object[] { skin, bones[20], bones[21], encounter, gait, hp, step, cc, nav, rig }) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
            PrefabUtility.SaveAsPrefabAsset(go, "Assets/Resources/CavernTroll.prefab");
            Debug.Log("BAKED " + mesh.vertexCount + " " + mesh.bounds + " " + mesh.blendShapeCount);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(go); }
    }

}
