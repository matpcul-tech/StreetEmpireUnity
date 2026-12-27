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
            StringAssert.Contains("GetVersion() => 8;", rules);
            string arms = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Editor/GameBuilder.cs"));
            StringAssert.Contains("CopyBlendShapes(src, mesh)", arms);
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
            Assert.GreaterOrEqual(files.Length, 60, "character roster");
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
                    AssertRestArm(leftArm, leftElbow, path + " left");
                    AssertRestArm(rightArm, rightElbow, path + " right");

                    var leftShoulder = anim.GetBoneTransform(HumanBodyBones.LeftShoulder) ?? leftArm;
                    var rightShoulder = anim.GetBoneTransform(HumanBodyBones.RightShoulder) ?? rightArm;
                    Vector3 lateral = rightShoulder.position - leftShoulder.position;
                    lateral.y = 0f;
                    Assert.Greater(lateral.sqrMagnitude, 1e-4f, path + " shoulders span the chest");
                    Vector3 forward = Vector3.Cross(lateral.normalized, Vector3.up).normalized;
                    float leftBack = Vector3.Dot(chest.position - leftShoulder.position, forward);
                    float rightBack = Vector3.Dot(chest.position - rightShoulder.position, forward);
                    // A shoulder rolled far behind the chest is the posture the owner saw in profile.
                    Assert.Less(Mathf.Abs(leftBack), 0.18f, path + " left shoulder stays with the chest");
                    Assert.Less(Mathf.Abs(rightBack), 0.18f, path + " right shoulder stays with the chest");
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
        }

        [Test]
        public void EveryCharacterMeshHasNormalizedSkinWeights()
        {
            foreach (var path in CharacterFbx())
            {
                var mesh = BodyMesh(path);
                var bonesPer = mesh.GetBonesPerVertex();
                var weights = mesh.GetAllBoneWeights();
                Assert.AreEqual(mesh.vertexCount, bonesPer.Length, path + " weight counts");
                int cursor = 0;
                int bad = 0;
                int shoulderMixed = 0;
                int shoulderVerts = 0;
                var verts = mesh.vertices;
                var bounds = mesh.bounds;
                float shoulderY = bounds.min.y + bounds.size.y * 0.72f;
                for (int i = 0; i < bonesPer.Length; i++)
                {
                    float sum = 0f;
                    int influences = bonesPer[i];
                    for (int k = 0; k < influences; k++) sum += weights[cursor + k].weight;
                    cursor += influences;
                    if (influences == 0 || sum < 0.98f || sum > 1.02f) bad++;
                    if (verts[i].y >= shoulderY)
                    {
                        shoulderVerts++;
                        if (influences >= 2) shoulderMixed++;
                    }
                }
                Assert.AreEqual(0, bad, path + " has unweighted or non-normalized vertices");
                Assert.Greater(shoulderVerts, 20, path + " shoulder band");
                Assert.Greater(shoulderMixed, shoulderVerts / 5, path + " shoulder weights stay blended");
            }
        }

        static Transform AssertBone(Animator anim, HumanBodyBones bone, string path)
        {
            var t = anim.GetBoneTransform(bone);
            Assert.IsNotNull(t, path + " " + bone);
            return t;
        }

        static void AssertRestArm(Transform shoulder, Transform elbow, string label)
        {
            Vector3 dir = (elbow.position - shoulder.position).normalized;
            // Older files rest in a T-pose. Newer files keep a slight A-pose drop, still mostly level.
            Assert.Less(Mathf.Abs(dir.y), 0.40f, label + " upper arm stays near level in the rest pose");
            Assert.Greater(new Vector2(dir.x, dir.z).magnitude, 0.80f, label + " upper arm reaches out in the rest pose");
        }
    }
}
