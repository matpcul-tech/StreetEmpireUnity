// Shoulder and chest rig checks for every character body. The 28 older Mixamo files
// keep identity hang shapes. Every file keeps a Humanoid rest pose, normalized weights,
// a low arm weight on the upper back, and shoulder bones that stay with the chest.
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
            "Player/player", "Player/player-f-1", "Player/player-f-4", "Player/player-m-2", "Player/player-m-3",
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

        [Test]
        public void CharacterImportKeepsHangShapes()
        {
            string rules = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Editor/ModelImportRules.cs"));
            StringAssert.Contains("m.importBlendShapes = IsCharacter(assetPath);", rules);
            StringAssert.Contains("GetVersion() => 9;", rules);
            string convert = File.ReadAllText(Path.Combine(Application.dataPath, "../tools/convert_character.sh"));
            StringAssert.Contains("tools/isolate_shoulder_weights.py", convert);
            string isolate = File.ReadAllText(Path.Combine(Application.dataPath, "../tools/isolate_shoulder_weights.py"));
            StringAssert.Contains("Upper back: almost no arm weight", isolate);
        }

        [Test]
        public void ReriggedBodiesCarryBoundedHangShapes()
        {
            Assert.AreEqual(28, Rerigged.Length);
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
            float max = 0f;
            for (int i = 0; i < deltaV.Length; i++)
            {
                float d = deltaV[i].magnitude;
                if (d > max) max = d;
            }
            // The old hang shapes pulled the upper back rearward. Identity keeps that pull from returning.
            Assert.Less(max, 0.0005f, label + " hang shape stays identity, max " + (max * 1000f).ToString("0.00") + " mm");
        }

        [Test]
        public void EveryCharacterKeepsHumanoidShouldersAndLevelArms()
        {
            var files = CharacterFbx();
            Assert.AreEqual(67, files.Length, "character roster");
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
        public void EveryCharacterKeepsUpperBackOffTheArmBones()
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
                    var chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
                    Assert.IsNotNull(chest, path + " chest");
                    var leftArm = AssertBone(anim, HumanBodyBones.LeftUpperArm, path);
                    var rightArm = AssertBone(anim, HumanBodyBones.RightUpperArm, path);
                    Vector3 lateral = rightArm.position - leftArm.position;
                    lateral.y = 0f;
                    if (lateral.sqrMagnitude <= 1e-4f)
                    {
                        misses.Add(path + " shoulders span the chest");
                        continue;
                    }
                    Vector3 forward = Vector3.Cross(lateral.normalized, Vector3.up).normalized;
                    var bones = skin.bones;
                    var bonesPer = mesh.GetBonesPerVertex();
                    var weights = mesh.GetAllBoneWeights();
                    var verts = mesh.vertices;
                    var toWorld = skin.transform.localToWorldMatrix;
                    int cursor = 0;
                    int counted = 0;
                    int heavy = 0;
                    float sum = 0f;
                    float max = 0f;
                    for (int i = 0; i < bonesPer.Length; i++)
                    {
                        float arm = 0f;
                        int influences = bonesPer[i];
                        for (int k = 0; k < influences; k++)
                        {
                            var w = weights[cursor + k];
                            if (w.boneIndex < 0 || w.boneIndex >= bones.Length || bones[w.boneIndex] == null) continue;
                            string name = bones[w.boneIndex].name;
                            if (name.Contains("Arm") || name.Contains("ForeArm") || name.Contains("Hand"))
                            {
                                if (name.Contains("Left") || name.Contains("Right")) arm += w.weight;
                            }
                        }
                        cursor += influences;
                        Vector3 world = toWorld.MultiplyPoint3x4(verts[i]);
                        Vector3 fromChest = world - chest.position;
                        if (fromChest.sqrMagnitude > 0.22f * 0.22f) continue;
                        if (Mathf.Abs(fromChest.y) > 0.16f) continue;
                        // Behind the chest, and not out on the sleeve.
                        if (Vector3.Dot(fromChest, forward) > -0.01f) continue;
                        float side = Mathf.Abs(Vector3.Dot(fromChest, lateral.normalized));
                        float shoulder = lateral.magnitude * 0.5f;
                        if (side > shoulder * 1.02f) continue;
                        counted++;
                        sum += arm;
                        if (arm > max) max = arm;
                        if (arm > 0.35f) heavy++;
                    }
                    if (counted < 8)
                    {
                        misses.Add(path + " upper back sample " + counted);
                        continue;
                    }
                    float mean = sum / counted;
                    // Measured after the hold, ped-m-2 sits at 0.06 mean and 0.13 max. 0.18 and 0.40 leave headroom.
                    if (mean >= 0.18f) misses.Add(path + " upper back arm mean " + mean.ToString("0.000"));
                    if (max >= 0.40f) misses.Add(path + " upper back arm max " + max.ToString("0.000"));
                    if (heavy > 4) misses.Add(path + " upper back arm heavy " + heavy);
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
