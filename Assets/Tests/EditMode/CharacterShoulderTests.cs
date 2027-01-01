// Shoulder and chest rig checks for every character body. The 28 older Mixamo files
// carry hang correctives. Every file keeps a Humanoid rest pose, normalized weights,
// and shoulder bones that stay with the chest.
using System.IO;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class CharacterShoulderTests
    {
        static readonly string[] Rerigged =
        {
            "Player/player-f-1", "Player/player-f-4", "Player/player-m-2", "Player/player-m-3",
            "Unc/unc",
            "Cops/cop-m-1", "Cops/cop-m-2",
            "Peds/ped-m-1", "Peds/ped-m-2", "Peds/ped-m-3", "Peds/ped-m-4", "Peds/ped-m-5",
            "Peds/ped-f-1", "Peds/ped-f-2", "Peds/ped-f-3", "Peds/ped-f-4", "Peds/ped-f-5",
            "Crews/blues-f-2", "Crews/blues-m-3", "Crews/golds-f-2", "Crews/golds-m-3", "Crews/reds-f-2", "Crews/reds-m-3",
            "Named/boss-bluehand", "Named/boss-goldline", "Named/boss-redkings", "Named/contact-fence",
        };

        static string[] CharacterFbx()
        {
            string root = Path.Combine(Application.dataPath, "Art/Models/Characters");
            return Directory.GetFiles(root, "*.fbx", SearchOption.AllDirectories)
                .Select(p => "Assets" + p.Substring(Application.dataPath.Length).Replace('\\', '/'))
                .OrderBy(p => p)
                .ToArray();
        }

        static Mesh BodyMesh(string path)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderByDescending(m => m.vertexCount).FirstOrDefault();
            Assert.IsNotNull(mesh, path + " mesh");
            return mesh;
        }

        /// <summary>How much of a body, looked at from its six sides, shows the back of a face first. The game draws faces from the
        /// front only, so that share of him is a hole.</summary>
        static float InsideOut(Mesh mesh)
        {
            const int N = 96;
            var v = mesh.vertices; var t = mesh.triangles; var lo = mesh.vertices[0]; var hi = lo;
            foreach (var p in v) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            int seen = 0, back = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                int a = (axis + 1) % 3, b = (axis + 2) % 3;
                float w = Mathf.Max(1e-6f, hi[a] - lo[a]) / N, h = Mathf.Max(1e-6f, hi[b] - lo[b]) / N;
                foreach (float side in new[] { 1f, -1f })
                {
                    var depth = new float[N * N]; var face = new sbyte[N * N];
                    for (int i = 0; i < depth.Length; i++) depth[i] = float.NegativeInfinity;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 p = v[t[i]], q = v[t[i + 1]], r = v[t[i + 2]];
                        float area = (q[a] - p[a]) * (r[b] - p[b]) - (q[b] - p[b]) * (r[a] - p[a]);
                        if (Mathf.Abs(area) < 1e-12f) continue;
                        sbyte front = (sbyte)(Vector3.Cross(q - p, r - p)[axis] * side > 0f ? 1 : -1);
                        int x0 = Mathf.Max(0, (int)((Mathf.Min(p[a], Mathf.Min(q[a], r[a])) - lo[a]) / w)), x1 = Mathf.Min(N - 1, (int)((Mathf.Max(p[a], Mathf.Max(q[a], r[a])) - lo[a]) / w));
                        int y0 = Mathf.Max(0, (int)((Mathf.Min(p[b], Mathf.Min(q[b], r[b])) - lo[b]) / h)), y1 = Mathf.Min(N - 1, (int)((Mathf.Max(p[b], Mathf.Max(q[b], r[b])) - lo[b]) / h));
                        for (int y = y0; y <= y1; y++)
                            for (int x = x0; x <= x1; x++)
                            {
                                float u = lo[a] + (x + 0.5f) * w, c = lo[b] + (y + 0.5f) * h;
                                float k1 = ((u - p[a]) * (r[b] - p[b]) - (c - p[b]) * (r[a] - p[a])) / area;
                                float k2 = ((q[a] - p[a]) * (c - p[b]) - (q[b] - p[b]) * (u - p[a])) / area;
                                if (k1 < 0f || k2 < 0f || k1 + k2 > 1f) continue;
                                float d = (p[axis] + k1 * (q[axis] - p[axis]) + k2 * (r[axis] - p[axis])) * side;
                                if (d > depth[y * N + x]) { depth[y * N + x] = d; face[y * N + x] = front; }
                            }
                    }
                    foreach (var f in face) { if (f != 0) seen++; if (f < 0) back++; }
                }
            }
            return seen == 0 ? 1f : back / (float)seen;
        }

        [Test]
        public void NoBodyIsInsideOut()
        {
            // phone, build ec143d1: the mechanic's skin was turned inward and the street showed through him (57%; every other body is under 2%)
            foreach (var path in CharacterFbx())
                Assert.Less(InsideOut(BodyMesh(path)), 0.08f, path + " shows the back of its skin");
        }

        [Test]
        public void CharacterImportKeepsHangShapes()
        {
            string rules = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Editor/ModelImportRules.cs"));
            StringAssert.Contains("m.importBlendShapes = IsCharacter(assetPath);", rules);
            StringAssert.Contains("GetVersion() => 10;", rules);
            string arms = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Editor/GameBuilder.cs"));
            StringAssert.Contains("CopyBlendShapes(src, mesh)", arms);
        }

        [Test]
        public void ReriggedBodiesCarryBoundedHangShapes()
        {
            Assert.AreEqual(27, Rerigged.Length, "all the older bodies but the player, who wears the closer fitting hoodie now");
            foreach (var slug in Rerigged)
            {
                string path = "Assets/Art/Models/Characters/" + slug + ".fbx";
                var mesh = BodyMesh(path);
                int left = mesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape);
                int right = mesh.GetBlendShapeIndex(ShoulderCorrective.RightShape);
                Assert.GreaterOrEqual(left, 0, slug + " missing " + ShoulderCorrective.LeftShape);
                Assert.GreaterOrEqual(right, 0, slug + " missing " + ShoulderCorrective.RightShape);
                AssertShape(mesh, left, slug + " left");
                AssertShape(mesh, right, slug + " right");
            }
        }

        static void AssertShape(Mesh mesh, int index, string label)
        {
            var deltaV = new Vector3[mesh.vertexCount];
            var deltaN = new Vector3[mesh.vertexCount];
            var deltaT = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(index, 0, deltaV, deltaN, deltaT);
            int moved = 0;
            float max = 0f;
            for (int i = 0; i < deltaV.Length; i++)
            {
                float d = deltaV[i].magnitude;
                if (d > 0.0004f) moved++;
                if (d > max) max = d;
            }
            Assert.Greater(moved, 200, label + " corrective moves the shoulder");
            Assert.Less(max, 0.050f, label + " corrective stays under 50 mm, max " + (max * 1000f).ToString("0.0"));
        }

        [Test]
        public void EveryCharacterKeepsHumanoidShouldersAndLevelArms()
        {
            var files = CharacterFbx();
            Assert.AreEqual(224, files.Length, "character roster");
            var misses = new System.Collections.Generic.List<string>();
            foreach (var path in files)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, path);
                var inst = Object.Instantiate(prefab);
                try
                {
                    var anim = inst.GetComponentInChildren<Animator>(true);
                    Assert.IsNotNull(anim, path);
                    Assert.IsTrue(anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman, path + " humanoid");
                    AssertBone(anim, HumanBodyBones.Spine, path);
                    var chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
                    Assert.IsNotNull(chest, path + " chest");
                    var leftArm = AssertBone(anim, HumanBodyBones.LeftUpperArm, path);
                    var leftElbow = AssertBone(anim, HumanBodyBones.LeftLowerArm, path);
                    var rightArm = AssertBone(anim, HumanBodyBones.RightUpperArm, path);
                    var rightElbow = AssertBone(anim, HumanBodyBones.RightLowerArm, path);
                    CheckRestArm(leftArm, leftElbow, path + " left", misses);
                    CheckRestArm(rightArm, rightElbow, path + " right", misses);

                    var leftShoulder = anim.GetBoneTransform(HumanBodyBones.LeftShoulder) ?? leftArm;
                    var rightShoulder = anim.GetBoneTransform(HumanBodyBones.RightShoulder) ?? rightArm;
                    Vector3 lateral = rightShoulder.position - leftShoulder.position;
                    lateral.y = 0f;
                    if (lateral.sqrMagnitude <= 1e-4f) misses.Add(path + " shoulders span the chest");
                    else
                    {
                        Vector3 forward = Vector3.Cross(lateral.normalized, Vector3.up).normalized;
                        float leftBack = Mathf.Abs(Vector3.Dot(chest.position - leftShoulder.position, forward));
                        float rightBack = Mathf.Abs(Vector3.Dot(chest.position - rightShoulder.position, forward));
                        // Measured rest setback tops out at 57 mm. 120 mm still catches a shoulder rolled behind the chest.
                        if (leftBack >= 0.12f) misses.Add(path + " left shoulder setback " + leftBack.ToString("0.000"));
                        if (rightBack >= 0.12f) misses.Add(path + " right shoulder setback " + rightBack.ToString("0.000"));
                    }
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
            Assert.IsEmpty(misses, string.Join("\n", misses));
        }

        [Test]
        public void EveryCharacterMeshHasNormalizedSkinWeights()
        {
            var misses = new System.Collections.Generic.List<string>();
            foreach (var path in CharacterFbx())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, path);
                var inst = Object.Instantiate(prefab);
                try
                {
                    var skin = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    Assert.IsNotNull(skin, path + " skin");
                    var mesh = skin.sharedMesh;
                    Assert.IsNotNull(mesh, path + " mesh");
                    var anim = inst.GetComponentInChildren<Animator>(true);
                    var leftArm = AssertBone(anim, HumanBodyBones.LeftUpperArm, path);
                    var rightArm = AssertBone(anim, HumanBodyBones.RightUpperArm, path);
                    var bonesPer = mesh.GetBonesPerVertex();
                    var weights = mesh.GetAllBoneWeights();
                    Assert.AreEqual(mesh.vertexCount, bonesPer.Length, path + " weight counts");
                    var verts = mesh.vertices;
                    var toWorld = skin.transform.localToWorldMatrix;
                    int cursor = 0;
                    int bad = 0;
                    int shoulderMixed = 0;
                    int shoulderVerts = 0;
                    for (int i = 0; i < bonesPer.Length; i++)
                    {
                        float sum = 0f;
                        int influences = bonesPer[i];
                        for (int k = 0; k < influences; k++) sum += weights[cursor + k].weight;
                        cursor += influences;
                        if (influences == 0 || sum < 0.98f || sum > 1.02f) bad++;
                        Vector3 world = toWorld.MultiplyPoint3x4(verts[i]);
                        // Hair and the crown sit in the old height band and are often one bone.
                        // The shoulder check uses the deltoid around each upper arm joint.
                        if ((world - leftArm.position).sqrMagnitude < 0.16f * 0.16f || (world - rightArm.position).sqrMagnitude < 0.16f * 0.16f)
                        {
                            shoulderVerts++;
                            if (influences >= 2) shoulderMixed++;
                        }
                    }
                    if (bad != 0) misses.Add(path + " has " + bad + " unweighted or non-normalized vertices");
                    if (shoulderVerts <= 80) misses.Add(path + " shoulder neighborhood " + shoulderVerts);
                    float ratio = shoulderVerts > 0 ? (float)shoulderMixed / shoulderVerts : 0f;
                    // Measured shoulder blend stays at or above 0.893. 0.70 leaves regression headroom.
                    if (ratio <= 0.70f) misses.Add(path + " shoulder blend " + ratio.ToString("0.000") + " (" + shoulderMixed + "/" + shoulderVerts + ")");
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
            Assert.IsEmpty(misses, string.Join("\n", misses));
        }

        [Test]
        public void Wave1BodiesAreInTheRoster()
        {
            var files = CharacterFbx();
            foreach (var slug in new[]
            {
                "Peds/barber-m-1", "Named/boss-chopshop", "Named/contact-bondsman", "Named/contact-harbor",
                "Peds/courier-m-1", "Peds/elder-m-1", "Peds/firefighter-f-1", "Peds/firefighter-m-1",
                "Peds/guard-m-1", "Peds/mech-f-1", "Crews/orange-rp-m-3", "Crews/locals-m-3",
            })
                CollectionAssert.Contains(files, "Assets/Art/Models/Characters/" + slug + ".fbx", slug);
        }

        [Test]
        public void Wave2BodiesAreInTheRoster()
        {
            var files = CharacterFbx();
            foreach (var slug in new[]
            {
                "Crews/blues-m-4", "Crews/golds-f-3", "Crews/reds-m-4",
                "Peds/office-m-1", "Peds/ped-artist-f-1", "Peds/ped-biker-m-1", "Peds/ped-business-m-2", "Peds/ped-commuter-m-1",
                "Peds/ped-elder-f-1", "Peds/ped-jogger-f-1", "Peds/ped-jogger-m-1", "Peds/ped-man-casual-1", "Peds/ped-nightlife-f-1",
                "Peds/ped-nightlife-m-1", "Peds/ped-skater-f-1", "Peds/ped-skater-m-1", "Peds/ped-tourist-m-1", "Peds/ped-woman-casual-1",
                "Peds/ped-woman-office-1", "Peds/worker-barista-f-1", "Peds/worker-chef-m-1", "Peds/worker-construction-m-1",
                "Peds/worker-dock-m-1", "Peds/worker-nurse-f-1", "Peds/worker-paramedic-f-1",
            })
                CollectionAssert.Contains(files, "Assets/Art/Models/Characters/" + slug + ".fbx", slug);
        }

        [Test]
        public void Wave3BodiesAreInTheRoster()
        {
            var files = CharacterFbx();
            foreach (var slug in new[]
            {
                "Crews/blues-f-3", "Crews/golds-m-4", "Crews/reds-f-3",
                "Peds/ped-elder-m-2", "Peds/ped-delivery-f-1", "Peds/ped-elder-f-2", "Peds/ped-gym-m-1", "Peds/ped-hiphop-m-1",
                "Peds/ped-mechanic-m-2", "Peds/ped-punk-f-1", "Peds/ped-shopper-f-1", "Peds/ped-streetwear-m-1",
                "Peds/ped-student-f-1", "Peds/ped-student-m-1", "Peds/ped-suit-f-1", "Peds/ped-teen-f-1", "Peds/ped-teen-m-1",
                "Peds/worker-janitor-m-1", "Peds/worker-postal-m-1", "Peds/worker-security-f-1", "Peds/worker-vendor-f-1",
                "Peds/worker-waitress-f-1", "Peds/worker-warehouse-m-1",
            })
                CollectionAssert.Contains(files, "Assets/Art/Models/Characters/" + slug + ".fbx", slug);
        }

        [Test]
        public void Wave4BodiesAreInTheRoster()
        {
            var files = CharacterFbx();
            foreach (var slug in new[]
            {
                "Crews/green-f-1", "Crews/green-f-2", "Crews/green-m-1", "Crews/green-m-2", "Crews/green-m-3",
                "Crews/purple-f-1", "Crews/purple-f-2", "Crews/purple-m-1", "Crews/purple-m-2", "Crews/purple-m-3",
                "Crews/teal-f-1", "Crews/teal-f-2", "Crews/teal-m-1", "Crews/teal-m-2", "Crews/teal-m-3",
                "Crews/locals-f-2", "Crews/locals-f-3", "Crews/locals-f-4", "Crews/locals-f-5", "Crews/locals-f-6", "Crews/locals-f-7",
                "Crews/locals-m-4", "Crews/locals-m-5", "Crews/locals-m-6", "Crews/locals-m-7", "Crews/locals-m-8",
            })
                CollectionAssert.Contains(files, "Assets/Art/Models/Characters/" + slug + ".fbx", slug);
        }

        [Test]
        public void Wave5BodiesAreInTheRoster()
        {
            var files = CharacterFbx();
            foreach (var slug in new[]
            {
                "blues-f-4", "blues-f-5", "blues-f-6", "blues-f-7", "blues-m-5", "blues-m-6",
                "blues-m-7", "blues-m-8", "blues-m-9", "golds-f-4", "golds-f-5", "golds-f-6",
                "golds-f-7", "golds-m-5", "golds-m-6", "golds-m-7", "golds-m-8", "golds-m-9",
                "green-f-3", "green-f-4", "green-f-5", "green-f-6", "green-f-7", "green-m-4",
                "green-m-5", "green-m-6", "green-m-7", "green-m-8", "orange-f-2", "orange-f-3",
                "orange-f-4", "orange-f-5", "orange-f-6", "orange-f-7", "orange-m-9", "orange-m-4",
                "orange-m-5", "orange-m-6", "orange-m-7", "orange-m-8", "purple-f-3", "purple-f-4",
                "purple-f-5", "purple-f-6", "purple-f-7", "purple-m-4", "purple-m-5", "purple-m-6",
                "purple-m-7", "purple-m-8", "reds-f-4", "reds-f-5", "reds-f-6", "reds-f-7",
                "reds-f-8", "reds-m-10", "reds-m-5", "reds-m-6", "reds-m-7", "reds-m-8",
                "reds-m-9", "teal-f-3", "teal-f-4", "teal-f-5", "teal-f-6", "teal-f-7",
                "teal-m-4", "teal-m-5", "teal-m-6", "teal-m-7", "teal-m-8"
            })
            {
                CollectionAssert.Contains(files, "Assets/Art/Models/Characters/Crews/" + slug + ".fbx", slug);
                var importer = AssetImporter.GetAtPath("Assets/Art/Models/Characters/Crews/" + slug + ".fbx") as ModelImporter;
                Assert.IsNotNull(importer, slug + " importer");
                Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, slug + " humanoid");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Characters/Crews/" + slug + ".fbx");
                Assert.IsNotNull(prefab, slug);
                int mixamo = prefab.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("mixamorig:"));
                Assert.AreEqual(52, mixamo, slug + " Mixamo bones");
                var anim = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsTrue(anim != null && anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman, slug + " avatar");
                foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.Head })
                {
                    var tr = anim.GetBoneTransform(bone);
                    Assert.IsNotNull(tr, slug + " " + bone);
                    StringAssert.StartsWith("mixamorig:", tr.name, slug + " " + bone);
                }
            }
        }

        [Test]
        public void ConvertPipelineHasNoShoulderHold()
        {
            string tools = Path.Combine(Application.dataPath, "../tools");
            string convert = File.ReadAllText(Path.Combine(tools, "convert_character.sh"));
            StringAssert.Contains("tools/tpose_fbx.py", convert);
            StringAssert.DoesNotContain("isolate_shoulder_weights", convert);
            Assert.IsFalse(File.Exists(Path.Combine(tools, "isolate_shoulder_weights.py")), "the shoulder hold step stays out of the tools");
            foreach (var tool in new[] { "tpose_fbx.py", "restore_shoulder_volume.py" })
                StringAssert.DoesNotContain("isolate_torso", File.ReadAllText(Path.Combine(tools, tool)), tool);
            StringAssert.DoesNotContain("identity hang shapes", File.ReadAllText(Path.Combine(tools, "shoulder_hang_shape.py")));
        }

        /// <summary>Hangs both upper arms down at the sides and skins every body there. The rear shoulder wrap has
        /// to travel with the arm: pinned to the spine it stays behind as a point on the upper back. The shoulder
        /// cap also may not spike rearward or outward, and the skin around the joint may not tear.</summary>
        [Test]
        public void HangingArmsKeepShouldersSmooth()
        {
            var files = CharacterFbx();
            Assert.AreEqual(224, files.Length, "character roster");
            var misses = new System.Collections.Generic.List<string>();
            foreach (var path in files)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, path);
                var inst = Object.Instantiate(prefab);
                try
                {
                    var anim = inst.GetComponentInChildren<Animator>(true);
                    var skin = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0).First();
                    var mesh = skin.sharedMesh;
                    var leftArm = AssertBone(anim, HumanBodyBones.LeftUpperArm, path);
                    var leftElbow = AssertBone(anim, HumanBodyBones.LeftLowerArm, path);
                    var rightArm = AssertBone(anim, HumanBodyBones.RightUpperArm, path);
                    var rightElbow = AssertBone(anim, HumanBodyBones.RightLowerArm, path);
                    var foot = AssertBone(anim, HumanBodyBones.LeftFoot, path);
                    var toes = AssertBone(anim, HumanBodyBones.LeftToes, path);

                    var rest = SkinToWorld(skin, 0f);
                    Vector3 la = leftArm.position, ra = rightArm.position;
                    Vector3 lateral = ra - la; lateral.y = 0f;
                    float half = lateral.magnitude * 0.5f;
                    lateral.Normalize();
                    Vector3 forward = Vector3.Cross(lateral, Vector3.up).normalized;
                    if (Vector3.Dot(forward, toes.position - foot.position) < 0f) forward = -forward;
                    float armLength = (leftElbow.position - la).magnitude;
                    Vector3 center = (la + ra) * 0.5f;

                    HangArm(leftArm, leftElbow, -lateral);
                    HangArm(rightArm, rightElbow, lateral);
                    var posed = SkinToWorld(skin, 1f);

                    // Unity splits vertices along UV seams; count each surface point once
                    var seen = new System.Collections.Generic.HashSet<Vector3Int>();
                    float wrapMove = 0f; int wrapCount = 0;
                    float torsoBack = float.MinValue, capBack = float.MinValue, capOut = 0f;
                    var rearMoves = new System.Collections.Generic.List<float>();
                    for (int i = 0; i < rest.Length; i++)
                    {
                        Vector3 r = rest[i] - center, q = posed[i] - center;
                        float rl = Mathf.Abs(Vector3.Dot(r, lateral)), rf = Vector3.Dot(r, forward), ru = r.y;
                        if (Mathf.Abs(ru) > 0.4f * armLength || rl > 1.5f * half) continue;
                        var key = Vector3Int.RoundToInt(rest[i] * (2000f / armLength));
                        if (!seen.Add(key)) continue;
                        float ql = Mathf.Abs(Vector3.Dot(q, lateral)), qf = Vector3.Dot(q, forward);
                        if (rl > 0.8f * half && rl < 1.3f * half && Mathf.Abs(ru) < 0.3f * armLength && rf < -0.03f * armLength)
                        {
                            wrapMove += (posed[i] - rest[i]).magnitude / armLength;
                            wrapCount++;
                        }
                        if (rl < 0.5f * half && Mathf.Abs(ru) < 0.3f * armLength) torsoBack = Mathf.Max(torsoBack, -rf);
                        if (rl > 0.7f * half && rl < 1.5f * half && Mathf.Abs(ru) < 0.4f * armLength)
                        {
                            capBack = Mathf.Max(capBack, -qf);
                            rearMoves.Add((rf - qf) / armLength);
                            if (q.y > 0f) capOut = Mathf.Max(capOut, (ql - half) / armLength);
                        }
                    }
                    if (wrapCount < 10 || rearMoves.Count == 0 || torsoBack == float.MinValue) { misses.Add(path + " no shoulder sample"); continue; }
                    wrapMove /= wrapCount;
                    rearMoves.Sort();
                    float rearMove = rearMoves[Mathf.Min(rearMoves.Count - 1, (int)(rearMoves.Count * 0.99f))];
                    float rear = (capBack - torsoBack) / armLength;
                    // Measured on the restored roster: wrap travel 0.067 and up (the PR 164 hold left it at 0.051 or less).
                    if (wrapMove <= 0.058f) misses.Add(path + " rear shoulder wrap stays pinned while the arm hangs " + wrapMove.ToString("0.000"));
                    // Measured tops: rear 0.096, rear move 0.156, outward 0.574 of the upper arm length.
                    if (rear >= 0.16f) misses.Add(path + " shoulder spikes behind the upper back " + rear.ToString("0.000"));
                    if (rearMove >= 0.24f) misses.Add(path + " shoulder skin moves rearward " + rearMove.ToString("0.000"));
                    if (capOut >= 0.70f) misses.Add(path + " shoulder spikes outward " + capOut.ToString("0.000"));

                    var tris = mesh.triangles;
                    var stretch = new System.Collections.Generic.List<float>();
                    float reach = 0.5f * armLength;
                    bool Near(int i) => (rest[i] - la).sqrMagnitude < reach * reach || (rest[i] - ra).sqrMagnitude < reach * reach;
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                        if (!Near(a) || !Near(b) || !Near(c)) continue;
                        AddStretch(stretch, rest, posed, a, b, armLength);
                        AddStretch(stretch, rest, posed, b, c, armLength);
                        AddStretch(stretch, rest, posed, c, a, armLength);
                    }
                    if (stretch.Count == 0) { misses.Add(path + " no shoulder edges"); continue; }
                    stretch.Sort();
                    float p99 = stretch[Mathf.Min(stretch.Count - 1, (int)(stretch.Count * 0.99f))];
                    // Measured top is 3.85 on cop-m-2. Past 4.5 the shoulder skin is tearing.
                    if (p99 >= 4.5f) misses.Add(path + " shoulder skin stretch " + p99.ToString("0.00"));
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
            Assert.IsEmpty(misses, string.Join("\n", misses));
        }

        static void HangArm(Transform arm, Transform elbow, Vector3 outward)
        {
            Vector3 current = (elbow.position - arm.position).normalized;
            Vector3 target = (outward * 0.2f + Vector3.down).normalized;
            arm.rotation = Quaternion.FromToRotation(current, target) * arm.rotation;
        }

        static void AddStretch(System.Collections.Generic.List<float> into, Vector3[] rest, Vector3[] posed, int a, int b, float armLength)
        {
            float before = (rest[a] - rest[b]).magnitude;
            if (before <= 0.01f * armLength) return;
            into.Add((posed[a] - posed[b]).magnitude / before);
        }

        /// <summary>Linear blend skinning into world space, with both hang shapes at the given weight.</summary>
        static Vector3[] SkinToWorld(SkinnedMeshRenderer skin, float hang)
        {
            var mesh = skin.sharedMesh;
            var verts = mesh.vertices;
            if (hang > 0f)
            {
                var dv = new Vector3[verts.Length];
                var dn = new Vector3[verts.Length];
                var dt = new Vector3[verts.Length];
                foreach (var shape in new[] { ShoulderCorrective.LeftShape, ShoulderCorrective.RightShape })
                {
                    int index = mesh.GetBlendShapeIndex(shape);
                    if (index < 0) continue;
                    mesh.GetBlendShapeFrameVertices(index, 0, dv, dn, dt);
                    for (int i = 0; i < verts.Length; i++) verts[i] += dv[i] * hang;
                }
            }
            var bones = skin.bones;
            var bind = mesh.bindposes;
            var mats = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) mats[i] = (bones[i] != null ? bones[i].localToWorldMatrix : skin.transform.localToWorldMatrix) * bind[i];
            var per = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            var world = new Vector3[verts.Length];
            int cursor = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 sum = Vector3.zero;
                int count = per[i];
                for (int k = 0; k < count; k++)
                {
                    var w = weights[cursor + k];
                    sum += mats[w.boneIndex].MultiplyPoint3x4(verts[i]) * w.weight;
                }
                cursor += count;
                world[i] = sum;
            }
            return world;
        }

        static Transform AssertBone(Animator anim, HumanBodyBones bone, string path)
        {
            var t = anim.GetBoneTransform(bone);
            Assert.IsNotNull(t, path + " " + bone);
            return t;
        }

        static void CheckRestArm(Transform shoulder, Transform elbow, string label, System.Collections.Generic.List<string> misses)
        {
            Vector3 dir = (elbow.position - shoulder.position).normalized;
            // Measured rest drop tops out at 0.629 on bus-f-1, an authored A-pose. 0.72 still catches a hanging rest arm.
            if (Mathf.Abs(dir.y) >= 0.72f) misses.Add(label + " upper arm rest drop " + Mathf.Abs(dir.y).ToString("0.000"));
            float reach = new Vector2(dir.x, dir.z).magnitude;
            // The same A-pose keeps 0.777 of the arm horizontal. 0.70 still catches an arm folded down.
            if (reach <= 0.70f) misses.Add(label + " upper arm rest reach " + reach.ToString("0.000"));
        }
    }
}
