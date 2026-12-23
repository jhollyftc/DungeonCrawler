using UnityEngine;
using UnityEditor;
using System.Linq;
using System.IO;
using DungeonGen;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using UnityEngine.AI;
// Optional authoring source for the original cavern_troll.glb only.
// To rebuild, copy this file to Assets/Editor, then use Tools/Forgotten/Rebuild cavern troll.
// Uses the imported textures in Art/Characters/CavernTroll. No runtime dependency.
public static class CavernTrollBaker
{
    const string dir = "Assets/Art/Characters/CavernTroll/";
    static GameObject Base() => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Ogre/Ogre_Dungeon.prefab"));
    // Apply Blender contour cuts after the source-index-dependent facial and grip work.
    static void HipLoops(Mesh mesh)
    {
        const int count = 30696;
        if (mesh.vertexCount != count || mesh.blendShapeCount != 13 || mesh.bindposes.Length != 26)
            throw new InvalidDataException("Expected the uncut Stonehide mesh");
        using var r = new BinaryReader(File.OpenRead("Tools/CavernTroll/HipLoops.bytes"));
        int added = r.ReadInt32(), changes = r.ReadInt32(), indices = r.ReadInt32();
        var points = mesh.vertices.ToList();
        var normals = mesh.normals.ToList();
        var tangents = mesh.tangents.ToList();
        var uv = mesh.uv.ToList();
        var skin = mesh.boneWeights.ToList();
        var eyes = mesh.GetTriangles(1);
        var mouth = mesh.GetTriangles(2);
        var bind = mesh.bindposes;
        var names = new string[mesh.blendShapeCount];
        var delta = new Vector3[names.Length][];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = mesh.GetBlendShapeName(i);
            delta[i] = new Vector3[count];
            mesh.GetBlendShapeFrameVertices(i, 0, delta[i], null, null);
            System.Array.Resize(ref delta[i], count + added);
        }
        for (int i = 0; i < added; i++)
        {
            int a = r.ReadInt32(), b = r.ReadInt32();
            float t = r.ReadSingle();
            points.Add(Vector3.Lerp(points[a], points[b], t));
            normals.Add(Vector3.Lerp(normals[a], normals[b], t).normalized);
            tangents.Add(Vector4.Lerp(tangents[a], tangents[b], t));
            uv.Add(Vector2.Lerp(uv[a], uv[b], t));
            var mix = new float[bind.Length];
            void AddWeights(BoneWeight w, float q)
            {
                mix[w.boneIndex0] += q * w.weight0;
                mix[w.boneIndex1] += q * w.weight1;
                mix[w.boneIndex2] += q * w.weight2;
                mix[w.boneIndex3] += q * w.weight3;
            }
            AddWeights(skin[a], 1 - t);
            AddWeights(skin[b], t);
            skin.Add(Pack(mix));
        }
        for (int i = 0; i < changes; i++)
        {
            int index = r.ReadInt32(), pelvis = r.ReadInt32(), thigh = r.ReadInt32(), hip = r.ReadInt32();
            var mix = new float[bind.Length];
            mix[pelvis] = r.ReadSingle();
            mix[thigh] = r.ReadSingle();
            mix[hip] = r.ReadSingle();
            skin[index] = Pack(mix);
        }
        static BoneWeight Pack(float[] w)
        {
            var j = Enumerable.Range(0, w.Length).OrderByDescending(k => w[k]).Take(4).ToArray();
            float total = j.Sum(k => w[k]);
            if (Abs(total - 1) > .0001f) throw new InvalidDataException("Invalid hip skin weights");
            return new BoneWeight
            {
                boneIndex0 = j[0],
                boneIndex1 = j[1],
                boneIndex2 = j[2],
                boneIndex3 = j[3],
                weight0 = w[j[0]] / total,
                weight1 = w[j[1]] / total,
                weight2 = w[j[2]] / total,
                weight3 = w[j[3]] / total
            };
        }
        var body = new int[indices];
        for (int i = 0; i < indices; i++) body[i] = r.ReadUInt16();
        mesh.ClearBlendShapes();
        mesh.Clear(false);
        mesh.subMeshCount = 3;
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv);
        mesh.boneWeights = skin.ToArray();
        mesh.bindposes = bind;
        mesh.SetTriangles(body, 0);
        mesh.SetTriangles(eyes, 1);
        mesh.SetTriangles(mouth, 2);
        for (int i = 0; i < names.Length; i++) mesh.AddBlendShapeFrame(names[i], 100, delta[i], null, null);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
    }
    [MenuItem("Tools/Forgotten/Rebuild cavern troll")]
    public static void Bake()
    {
        string pathToModel = EditorUtility.OpenFilePanel("Original cavern_troll.glb", "", "glb");
        if (string.IsNullOrEmpty(pathToModel)) return;
        // This skin and the facial masks depend on the exact source topology and UV layout.
        var source = File.ReadAllBytes(pathToModel);
        if (source.Length != 1800776 || System.BitConverter.ToUInt32(source, 0) != 0x46546C67 || System.BitConverter.ToUInt32(source, 12) != 2040 || !System.Text.Encoding.UTF8.GetString(source, 20, 2040).Contains("cavern_troll_basecolor"))
            throw new System.InvalidDataException("Expected the original cavern_troll.glb");
        var input = new byte[1234596];
        System.Buffer.BlockCopy(source, 2068, input, 0, input.Length);
        var go = Base();
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rig = go.GetComponent<OgreBodyLanguage>();
            rig.cavernTroll = true; rig.tempo = .88f;
            var skin = rig.skin; var bones = skin.bones;

            const int N = 29268;
            float F(int i) => System.BitConverter.ToSingle(input, i * 4);
            float S(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));
            float G(float x, float y, float w, float h) => Exp(-x * x / (w * w) - y * y / (h * h));
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>();
            var weights = new List<BoneWeight>(); var body = new List<int>(); var eye = new List<int>(); var mouth = new List<int>();
            var shapes = new[] { "JawOpen", "BrowUpLeft", "BrowUpRight", "Scowl", "Blink", "CheekLift", "LipCurl", "Grin", "Sneer", "Fist.L", "Fist.R", "Stone.L", "Stone.R" };
            var morph = shapes.Select(_ => new List<Vector3>()).ToArray();
            BoneWeight Pair(int a, int b, float t) => new BoneWeight { boneIndex0 = t > .5f ? b : a, boneIndex1 = t > .5f ? a : b, weight0 = Max(t, 1 - t), weight1 = Min(t, 1 - t) };
            void Add(Vector3 p, Vector3 n, Vector2 tex, BoneWeight weight)
            {
                vs.Add(p); ns.Add(n); uv.Add(tex); weights.Add(weight); foreach (var m in morph) m.Add(Vector3.zero);
            }
            Vector3 Head(float x, float y, float z) => new Vector3(-2.1f * (x - .0048f), y * 2.1f, z * 2.1f - .056f);
            Vector3 pivot = Head(.005f, .864f, .105f);
            Vector3 Open(Vector3 p) => pivot + Quaternion.Euler(29, 0, 0) * (p - pivot) - Vector3.up * .008f - p;
            for (int i = 0; i < N; i++)
            {
                float raw = F(i * 3), y = F(i * 3 + 1), z = F(i * 3 + 2), x = -raw, a = Abs(x), s = Sign(x);
                float X = x * 2.02f, Y = y < .25f ? y * 2.4f : y < .46f ? .60f + (y - .25f) * 1.69f : .955f + (y - .46f) * 2.12f;
                float Z = z * 2.08f - .018f;
                int leg = x < 0 ? 14 : 17, arm = x < 0 ? 4 : 9;
                BoneWeight w;
                float h = S(.748f, .838f, y) * S(.003f, .086f, z) * (1 - S(.111f, .163f, a));
                if (y > .91f) h = Max(h, S(.91f, .982f, y) * (1 - S(.09f, .167f, a)));
                if (y > .78f && a < .065f) h = Max(h, S(.76f, .795f, y) * S(.06f, .116f, z));
                // Keep the belt and flanks on the spine. Follow the negative space under the arms.
                float shoulder = S(.118f, .215f, a) * S(.66f, .758f, y);
                float slope = Max(shoulder, S(.175f, .205f, a) * S(.625f, .69f, y));
                if (a > .27f) slope = 1;
                if (slope > 0 && h < .05f)
                {
                    float upper = InverseLerp(.175f, .289f, a), lower = InverseLerp(.289f, .387f, a), palm = InverseLerp(.387f, .5f, a);
                    float cy = .794f - .064f * upper - .068f * lower - .052f * palm;
                    X = Lerp(X, s * (.345f + .301f * upper + .328f * lower + .272f * palm), slope);
                    Y = Lerp(Y, 1.616f - .076f * upper - .044f * lower - .019f * palm + (y - cy) * 2.03f, slope);
                    Z += slope * (-.025f + .042f * lower + .035f * palm);
                    float collar = S(.12f, .172f, a) * Max(S(.668f, .75f, y), S(.17f, .202f, a));
                    w = a < .17f ? Pair(2, arm, collar) : a < .236f ? Pair(arm, arm + 1, S(.17f, .234f, a)) :
                    a < .335f ? Pair(arm + 1, arm + 2, S(.257f, .320f, a)) : a < .41f ? Pair(arm + 2, arm + 3, S(.355f, .403f, a)) :
                    Pair(arm + 3, arm + 4, S(.414f, .455f, a));
                }
                else if (y < .49f)
                {
                    float f = S(.07f, .255f, y) * (1 - S(.25f, .49f, y));
                    // Align calf mass with the shin instead of letting it hang behind the hinge.
                    Z += .106f * f - .025f * (1 - S(.08f, .25f, y));
                    Z += (.09f * S(.045f, .14f, y) + .045f * S(.14f, .225f, y)) * (1 - S(.255f, .394f, y)) * S(.038f, .087f, a);
                    // Round out the lower calf and ease into the ankle at the foot pivot.
                    float calf = G(y - .155f, 0, .051f, 1) * S(.05f, .092f, a);
                    Z += (Z + .068f) * .144f * calf;
                    X += (X - s * .282f) * .105f * calf;
                    X -= s * .034f * S(0, .09f, a) * S(.22f, .41f, y) * (1 - S(.41f, .50f, y));
                    float quad = G(y - .337f, 0, .061f, 1) * S(.042f, .084f, a);
                    X += s * quad * (.02f + .16f * (Abs(X) - .245f));
                    Z += quad * (-.042f + .1f * (Z - .05f));
                    if (y < .171f && a > .063f) w = Pair(leg + 2, leg + 1, S(.05f, .117f, y));
                    else if (y < .304f && a > .065f) w = Pair(leg + 1, leg, S(.19f, .256f, y));
                    else w = Pair(0, leg, (1 - S(.365f, .48f, y)) * S(.009f, .094f, a));
                }
                else if (y < .59f) w = Pair(0, 1, S(.49f, .59f, y));
                else if (y < .69f) w = Pair(1, 2, S(.59f, .69f, y));
                else w = Pair(2, 3, h);
                var p = Vector3.Lerp(new Vector3(X, Y, Z), Head(raw, y, z), h);
                float dx = Abs(raw - .0048f);
                float socket = G(dx - .028f, y - .917f, .015f, .009f) * S(.103f, .13f, z);
                p.z -= socket * .008f;
                int k = (N + i) * 3; var n = new Vector3(-F(k), F(k + 1), F(k + 2));
                Add(p, n, new Vector2(F(6 * N + i * 2), 1 - F(6 * N + i * 2 + 1)), w);
                if (h < .1f || z < .059f) continue;
                float mask = S(.078f, .124f, z) * (1 - S(.04f, .064f, dx)) * S(.773f, .81f, y);
                float chin = (1 - S(.843f, .86f, y));
                if (z > .143f && dx < .025f) chin = 1 - S(.849f, .854f, y);
                float tusk = S(.020f, .028f, dx) * (1 - S(.875f, .88f, y)) * S(.132f, .149f, z);
                morph[0][i] = Open(p) * Max(chin, tusk) * mask;
                float brow = G(dx - .026f, y - .94f, .029f, .018f) * S(.108f, .144f, z);
                morph[x < 0 ? 1 : 2][i] = Vector3.up * .021f * brow;
                morph[3][i] = new Vector3(-s * .009f, -.014f, .004f) * brow;
                morph[4][i] = Vector3.up * (.917f - y) * 1.64f * G(dx - .027f, y - .917f, .016f, .019f) * S(.108f, .13f, z);
                morph[5][i] = Vector3.up * .009f * G(dx - .035f, y - .899f, .019f, .021f) * mask;
                morph[6][i] = Vector3.up * .01f * G(dx, y - .86f, .024f, .009f) * mask;
                morph[7][i] = new Vector3(s * .008f, .009f, 0) * G(dx - .04f, y - .845f, .02f, .018f) * mask;
                morph[8][i] = new Vector3(0, .011f, -.006f) * G(dx, y - .884f, .023f, .026f) * mask;
            }
            for (int j = N * 32; j < input.Length; j += 6) { body.Add(System.BitConverter.ToUInt16(input, j)); body.Add(System.BitConverter.ToUInt16(input, j + 4)); body.Add(System.BitConverter.ToUInt16(input, j + 2)); }
            // Feather across welded neighbors so that a UV split cannot open when twisting.
            var unique = new Dictionary<Vector3, int>(); int[] remap = new int[N];
            var links = new HashSet<int>[N]; var values = new float[N, 20];
            for (int i = 0; i < N; i++)
            {
                if (!unique.TryGetValue(vs[i], out int j))
                {
                    j = unique[vs[i]] = i; links[j] = new HashSet<int>();
                    var w = weights[i]; values[i, w.boneIndex0] = w.weight0; values[i, w.boneIndex1] += w.weight1;
                }
                remap[i] = j;
            }
            for (int i = 0; i < body.Count; i++)
            {
                int a = remap[body[i]], b = remap[body[i % 3 == 2 ? i - 2 : i + 1]];
                links[a].Add(b); links[b].Add(a);
            }
            for (int k = 0; k < 6; k++)
            {
                var next = new float[N, 20];
                foreach (int i in unique.Values)
                {
                    float blend = vs[i].y > 1.35f ? .7f : .44f;
                    for (int b = 0; b < 20; b++)
                    {
                        float sum = 0; foreach (int j in links[i]) sum += values[j, b];
                        next[i, b] = links[i].Count > 0 ? Lerp(values[i, b], sum / links[i].Count, blend) : values[i, b];
                    }
                }
                values = next;
            }
            for (int k = 0; k < N; k++)
            {
                int i = remap[k];
                var ids = Enumerable.Range(0, 20).OrderByDescending(b => values[i, b]).Take(4).ToArray();
                float sum = ids.Sum(b => values[i, b]);
                weights[k] = new BoneWeight
                {
                    boneIndex0 = ids[0],
                    boneIndex1 = ids[1],
                    boneIndex2 = ids[2],
                    boneIndex3 = ids[3],
                    weight0 = values[i, ids[0]] / sum,
                    weight1 = values[i, ids[1]] / sum,
                    weight2 = values[i, ids[2]] / sum,
                    weight3 = values[i, ids[3]] / sum
                };
            }
            // Preserve kneecap volume through deep crouches. Center the support on the real hinge.
            System.Array.Resize(ref bones, 26);
            for (int side = 0; side < 2; side++)
            {
                int shin = 15 + 3 * side;
                float sign = side == 0 ? -1 : 1;
                bones[6 + 5 * side].position = new Vector3(.646f * sign, 1.54f, -.033f);
                bones[7 + 5 * side].position = new Vector3(.957f * sign, 1.548f, .103f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[6 + 5 * side]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[7 + 5 * side]);
                var foot = bones[shin + 1].position;
                bones[shin].position = new Vector3(.278f * sign, .54f, .055f);
                bones[shin + 1].position = foot;
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[shin]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bones[shin + 1]);
                var hip = new GameObject(side == 0 ? "Hip.L" : "Hip.R").transform;
                hip.SetParent(bones[shin - 1], false); bones[24 + side] = hip;
                var cap = new GameObject(side == 0 ? "Knee.L" : "Knee.R").transform;
                cap.SetParent(bones[shin], false); bones[22 + side] = cap;
            }
            skin.bones = bones;
            for (int i = 0; i < N; i++)
            {
                var p = vs[i]; int side = p.x < 0 ? 0 : 1, shin = 15 + side * 3;
                float y = F(i * 3 + 1), x = Abs(F(i * 3)), z = F(i * 3 + 2);
                if (y > .153f && y < .49f && x > .025f)
                {
                    float front = S(-.09f, .048f, z);
                    float cap = 1 - S(.012f, .095f, Abs(p.y - .54f));
                    cap *= Lerp(.42f, .98f, front);
                    cap *= S(.045f, .085f, x);
                    int helper = 22 + side;
                    if (y > .32f)
                    {
                        helper = 24 + side;
                        cap = .93f * (1 - S(.014f, .119f, Abs(p.y - .906f))) * S(.025f, .089f, x);
                    }
                    if (cap <= 0) continue;
                    var old = weights[i];
                    float rem = (1 - cap) / (old.weight0 + old.weight1 + old.weight2);
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = helper,
                        boneIndex1 = old.boneIndex0,
                        boneIndex2 = old.boneIndex1,
                        boneIndex3 = old.boneIndex2,
                        weight0 = cap,
                        weight1 = rem * old.weight0,
                        weight2 = rem * old.weight1,
                        weight3 = rem * old.weight2
                    };
                }
                if (x > .319f && y > .51f)
                {
                    int palm = 7 + 5 * side;
                    float sign = side == 0 ? -1 : 1;
                    Vector3 axis = new Vector3(.5f * sign, -.5f, .707107f).normalized;
                    Vector3 normal = sign * Vector3.Cross(axis, new Vector3(.57f * sign, .80f, .162f)).normalized;
                    Vector3 span = sign * Vector3.Cross(normal, axis);
                    Vector3 d = p - bones[palm].position;
                    float u = Vector3.Dot(d, axis), v = Vector3.Dot(d, span), w = Vector3.Dot(d, normal);
                    float hand = S(-.105f, .034f, u) * S(.317f, .375f, x);
                    weights[i] = Pair(palm - 1, palm, hand);
                    // Wrap the pad around the stone, keeping the thumb opposed to the fingers.
                    float thumb = S(.145f, .21f, v) * S(-.04f, .045f, w);
                    float pad = S(.006f, .122f, u);
                    float across = v * (1 - .22f * pad) - .038f * thumb;
                    float along = u * (1 - .11f * pad);
                    float radius = Sqrt(Max(.011f, .266f * .266f - (along - .14f) * (along - .14f) - across * across));
                    float depth = .302f - radius - .047f + Clamp(w + .048f - .074f * thumb, -.068f, .035f) * .80f;
                    morph[11 + side][i] = hand * ((along - u) * axis + (across - v) * span + (depth - w) * normal) * S(-.03f, .09f, u);
                    // Bend progressively down the digit, preserving the knuckle silhouette.
                    float bend = Clamp01((u - .116f) / .218f);
                    float theta = bend * 3.26f;
                    float r = .066f - Clamp(w + .051f, -.045f, .041f);
                    float a = .116f + r * Sin(theta);
                    float b = .016f - r * Cos(theta);
                    var folded = axis * (a - u) + normal * (b - w) - span * v * .19f * bend;
                    morph[9 + side][i] = hand * Vector3.Lerp(folded * S(.08f, .13f, u), -.102f * span + .024f * normal, thumb);
                }
            }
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
                var center = Head(side == 0 ? .032f : -.0226f, .917f, .1285f);
                bones[20 + side].position = center;
                Globe(center, new Vector3(.032f, .0255f, .029f), 20 + side, eye, 0);
            }
            Globe(Head(.005f, .846f, .129f), new Vector3(.053f, .016f, .047f), 3, mouth, .81f);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(dir + "Stonehide.asset");
            if (!mesh) { mesh = new Mesh { name = "Stonehide" }; AssetDatabase.CreateAsset(mesh, dir + "Stonehide.asset"); }
            mesh.ClearBlendShapes(); mesh.Clear(false); mesh.subMeshCount = 3;
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0, uv); mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * skin.localToWorldMatrix).ToArray();
            mesh.SetTriangles(body, 0); mesh.SetTriangles(eye, 1); mesh.SetTriangles(mouth, 2); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            for (int i = 0; i < shapes.Length; i++) mesh.AddBlendShapeFrame(shapes[i], 100, morph[i].ToArray(), null, null);
            HipLoops(mesh);
            T Save<T>(T obj, string file) where T : UnityEngine.Object
            {
                string path = dir + file; var existing = AssetDatabase.LoadAssetAtPath<T>(path);
                if (existing) { EditorUtility.CopySerialized(obj, existing); EditorUtility.SetDirty(existing); return existing; }
                AssetDatabase.CreateAsset(obj, path); return obj;
            }
            Texture2D Tex(string suffix)
            {
                string path = dir + "cavern_troll_" + suffix + ".jpg"; var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = suffix == "normal" ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.sRGBTexture = suffix == "basecolor"; imp.maxTextureSize = suffix == "basecolor" ? 2048 : 1024; imp.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var mat = new Material(skin.sharedMaterials[0]) { name = "TrollHide" };
            mat.SetTexture("_BaseMap", Tex("basecolor")); mat.SetTexture("_BumpMap", Tex("normal")); mat.SetTexture("_MaskMap", Tex("rm"));
            mat.SetColor("_BaseColor", new Color(.94f, 1, .91f, 1)); mat.SetFloat("_BumpScale", .68f);
            var iris = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Models/Materials/Goblin_Eyes.mat")) { name = "DeepAmber" };
            iris.SetFloat("_RimThreshold", .30f); iris.SetColor("_EmissionColor", new Color(.04f, .018f, .002f));
            var tongue = new Material(mat) { name = "TrollTongue" }; tongue.SetTexture("_BaseMap", null); tongue.SetTexture("_BumpMap", null); tongue.SetTexture("_MaskMap", null); tongue.SetColor("_BaseColor", new Color(.31f, .028f, .036f)); tongue.SetFloat("_OutlineWidth", 0);
            EditorUtility.SetDirty(mesh); skin.sharedMesh = mesh; skin.sharedMaterials = new[] { Save(mat, "TrollHide.mat"), Save(iris, "DeepAmber.mat"), Save(tongue, "TrollTongue.mat") };
            var encounter = go.GetComponent<OgreEncounter>(); var gait = go.GetComponent<OgreLocomotion>(); var hp = go.GetComponent<Health>(); var step = go.GetComponent<OgreFootfall>();
            hp.max = 215; encounter.hookDamage = 19; encounter.slamDamage = 32; encounter.stompDamage = 23; step.cameraImpulse = .135f;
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



