// Phase 2 streetwear: Blue Hand, Gold Line, and the eight street pedestrians import as Humanoid,
// wear CharacterCloth, and keep a real body scale. Four of them (blue-rp-m-1, ped-rp-m-2, ped-rp-m-3,
// ped-rp-f-4) are reduced rigs: 22 Mixamo body bones plus six generic hand bones and no finger bones.
// ped-rp-m-3 hangs those hand chains off the opposite hands. The chains stay under the hands, so the
// human map still uses the Mixamo limbs.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class Phase2StreetwearHumanoidTests
    {
        static readonly HumanBodyBones[] Required =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        static readonly HumanBodyBones[] Fingers =
        {
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal,
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal,
        };

        // tip, mid, root. The root hangs off a hand. ped-rp-m-3 swaps which hand.
        static readonly (string tip, string mid, string root)[] HandChains =
        {
            ("Bone_012", "Bone_013", "Bone_014"),
            ("Bone_019", "Bone_020", "Bone_021"),
        };

        [Test]
        public void BlueAndGoldCrewsAreHumanoidAndWearCharacterCloth()
        {
            Assert.AreEqual(2, GameBuilder.BlueLooks.Length);
            Assert.AreEqual(2, GameBuilder.GoldLooks.Length);
            Assert.AreEqual("reds", GameBuilder.CrewLooks[0].crew);
            Assert.AreEqual("reds-m-3", GameBuilder.CrewLooks[0].man.prefix);
            Assert.AreEqual("blues", GameBuilder.CrewLooks[1].crew);
            Assert.AreEqual(GameBuilder.BlueLooks[0].Fbx, GameBuilder.CrewLooks[1].man.Fbx);
            Assert.AreEqual(GameBuilder.BlueLooks[1].Fbx, GameBuilder.CrewLooks[1].woman.Fbx);
            Assert.AreEqual("golds", GameBuilder.CrewLooks[2].crew);
            Assert.AreEqual(GameBuilder.GoldLooks[0].Fbx, GameBuilder.CrewLooks[2].man.Fbx);
            Assert.AreEqual(GameBuilder.GoldLooks[1].Fbx, GameBuilder.CrewLooks[2].woman.Fbx);

            CheckBody(GameBuilder.BlueLooks[0], "blue-rp-m-1", 1.80f, reduced: true, handsSwapped: false);
            CheckBody(GameBuilder.BlueLooks[1], "blue-rp-f-1", 1.68f, reduced: false, handsSwapped: false);
            CheckBody(GameBuilder.GoldLooks[0], "gold-rp-m-1", 1.80f, reduced: false, handsSwapped: false);
            CheckBody(GameBuilder.GoldLooks[1], "gold-rp-f-1", 1.68f, reduced: false, handsSwapped: false);
        }

        [Test]
        public void StreetPedestriansAreHumanoidAndWearCharacterCloth()
        {
            Assert.AreEqual(36, GameBuilder.PedLooks.Length);
            Assert.AreEqual("ems-m-1", GameBuilder.PedLooks[18].prefix, "city crowd starts after the phase 2 pedestrians");
            string[] kept =
            {
                "locals-m-3", "ped-f-1", "locals-m-1", "ped-f-2", "ped-m-3", "ped-f-3",
                "ped-m-4", "ped-f-4", "ped-m-5", "ped-f-5",
            };
            for (int i = 0; i < kept.Length; i++) Assert.AreEqual(kept[i], GameBuilder.PedLooks[i].prefix, "the first ten pedestrians stay in place");

            string[] added =
            {
                "ped-rp-m-1", "ped-rp-f-1", "ped-rp-m-2", "ped-rp-f-2",
                "ped-rp-m-3", "ped-rp-f-3", "ped-rp-m-4", "ped-rp-f-4",
            };
            for (int i = 0; i < added.Length; i++)
            {
                var look = GameBuilder.PedLooks[kept.Length + i];
                bool man = added[i].Contains("-m-");
                bool reduced = added[i] == "ped-rp-m-2" || added[i] == "ped-rp-m-3" || added[i] == "ped-rp-f-4";
                CheckBody(look, added[i], man ? 1.80f : 1.68f, reduced, handsSwapped: added[i] == "ped-rp-m-3");
            }
        }

        [Test]
        public void ReducedRigBodiesImportAsValidHumanoids()
        {
            // 22 Mixamo body bones, six generic hand bones, no finger bones. ped-rp-m-3 swaps the hands.
            CheckBody(GameBuilder.BlueLooks[0], "blue-rp-m-1", 1.80f, reduced: true, handsSwapped: false);
            CheckBody(Ped("ped-rp-m-2"), "ped-rp-m-2", 1.80f, reduced: true, handsSwapped: false);
            CheckBody(Ped("ped-rp-m-3"), "ped-rp-m-3", 1.80f, reduced: true, handsSwapped: true);
            CheckBody(Ped("ped-rp-f-4"), "ped-rp-f-4", 1.68f, reduced: true, handsSwapped: false);
        }

        [Test]
        public void Phase2StreetwearTexturesAreBaselineRgbJpegs()
        {
            var files = new (string folder, string name)[]
            {
                ("Crews", "blue-rp-m-1"), ("Crews", "blue-rp-f-1"), ("Crews", "gold-rp-m-1"), ("Crews", "gold-rp-f-1"),
                ("Peds", "ped-rp-m-1"), ("Peds", "ped-rp-f-1"), ("Peds", "ped-rp-m-2"), ("Peds", "ped-rp-f-2"),
                ("Peds", "ped-rp-m-3"), ("Peds", "ped-rp-f-3"), ("Peds", "ped-rp-m-4"), ("Peds", "ped-rp-f-4"),
            };
            Assert.AreEqual(12, files.Length);
            foreach (var (folder, name) in files)
            {
                foreach (var suffix in new[] { "_basecolor.jpg", "_normal.jpg" })
                {
                    string asset = $"Assets/Art/Models/Characters/{folder}/{name}{suffix}";
                    string path = Path.Combine(Application.dataPath, "Art/Models/Characters", folder, name + suffix);
                    var bytes = File.ReadAllBytes(path);
                    Assert.IsFalse(bytes.Length > 4 && bytes[0] == 0x89 && bytes[1] == 0x50, name + suffix + " is still a PNG");
                    var info = JpegInfo(bytes);
                    Assert.IsTrue(info.baseline, name + suffix + " baseline SOF0");
                    Assert.AreEqual(3, info.components, name + suffix);
                    Assert.AreEqual(1024, info.w, name + suffix);
                    Assert.AreEqual(1024, info.h, name + suffix);

                    var imp = (TextureImporter)AssetImporter.GetAtPath(asset);
                    Assert.IsNotNull(imp, asset);
                    Assert.AreEqual(1024, imp.maxTextureSize, asset);
                    if (suffix.Contains("normal"))
                    {
                        Assert.AreEqual(TextureImporterType.NormalMap, imp.textureType, asset);
                        Assert.IsFalse(imp.sRGBTexture, asset);
                    }
                    else
                    {
                        Assert.IsTrue(imp.sRGBTexture, asset);
                        Assert.GreaterOrEqual(imp.anisoLevel, 4, asset);
                    }
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
                    Assert.IsNotNull(tex, asset);
                    Assert.AreEqual(1024, tex.width, asset);
                    Assert.AreEqual(1024, tex.height, asset);
                }
            }
        }

        static GameBuilder.Look Ped(string name)
        {
            foreach (var look in GameBuilder.PedLooks)
                if (look.prefix == name) return look;
            Assert.Fail("missing pedestrian " + name);
            return default;
        }

        static void CheckBody(GameBuilder.Look look, string name, float gameHeight, bool reduced, bool handsSwapped)
        {
            string root = "Assets/Art/Models/Characters/" + look.dir + "/";
            Assert.AreEqual(gameHeight, look.height, 0.001f, name);
            Assert.AreEqual(root + name + ".fbx", look.Fbx);
            Assert.AreEqual(root + name + "_basecolor.jpg", look.Albedo);
            Assert.AreEqual(root + name + "_normal.jpg", look.Normal);
            StringAssert.DoesNotContain("Textures/Characters", look.Albedo);

            var importer = (ModelImporter)AssetImporter.GetAtPath(look.Fbx);
            Assert.IsNotNull(importer, look.Fbx);
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, name);
            Assert.AreEqual(ModelImporterAvatarSetup.CreateFromThisModel, importer.avatarSetup, name);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(look.Fbx);
            Assert.IsNotNull(prefab, look.Fbx);
            var assetAnim = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(assetAnim, name + " animator");
            Assert.IsNotNull(assetAnim.avatar, name + " avatar");
            Assert.IsTrue(assetAnim.avatar.isValid, name + " avatar is valid");
            Assert.IsTrue(assetAnim.avatar.isHuman, name + " avatar is human");

            var human = importer.humanDescription.human;
            if (human != null && human.Length > 0)
            {
                string Mapped(string humanName)
                {
                    foreach (var h in human)
                        if (h.humanName == humanName) return h.boneName;
                    return null;
                }
                string dump = string.Join(", ", human.Take(12).Select(h => h.humanName + "=" + h.boneName));
                Assert.AreEqual("mixamorig:Hips", Mapped("Hips"), name + " [" + dump + "]");
                Assert.AreEqual("mixamorig:LeftUpLeg", Mapped("LeftUpperLeg"), name);
                Assert.AreEqual("mixamorig:LeftLeg", Mapped("LeftLowerLeg"), name);
                Assert.AreEqual("mixamorig:LeftFoot", Mapped("LeftFoot"), name);
                Assert.AreEqual("mixamorig:RightUpLeg", Mapped("RightUpperLeg"), name);
                Assert.AreEqual("mixamorig:RightLeg", Mapped("RightLowerLeg"), name);
                Assert.AreEqual("mixamorig:RightFoot", Mapped("RightFoot"), name);
                Assert.AreEqual("mixamorig:LeftArm", Mapped("LeftUpperArm"), name);
                Assert.AreEqual("mixamorig:LeftForeArm", Mapped("LeftLowerArm"), name);
                Assert.AreEqual("mixamorig:LeftHand", Mapped("LeftHand"), name);
                Assert.AreEqual("mixamorig:RightArm", Mapped("RightUpperArm"), name);
                Assert.AreEqual("mixamorig:RightForeArm", Mapped("RightLowerArm"), name);
                Assert.AreEqual("mixamorig:RightHand", Mapped("RightHand"), name);
                Assert.AreEqual("mixamorig:Head", Mapped("Head"), name);
                foreach (var h in human)
                    StringAssert.DoesNotStartWith("Bone_", h.boneName, name + " mapped " + h.humanName + " to a generic bone");
            }

            var shader = GameBuilder.CharacterShader();
            Assert.AreEqual("StreetEmpire/Character", shader.name);
            var mat = new Material(shader);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(look.Albedo);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(look.Normal);
            Assert.IsNotNull(albedo, look.Albedo);
            Assert.IsNotNull(normal, look.Normal);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_BumpMap", normal);
            Assert.AreEqual(albedo, mat.GetTexture("_BaseMap"));
            Assert.AreEqual(normal, mat.GetTexture("_BumpMap"));
            Object.DestroyImmediate(mat);

            var inst = Object.Instantiate(prefab);
            try
            {
                int mixamo = 0, extra = 0;
                var byName = new Dictionary<string, Transform>();
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("mixamorig:")) mixamo++;
                    if (t.name.StartsWith("Bone_")) extra++;
                    byName[t.name] = t;
                }
                Assert.AreEqual(reduced ? 22 : 52, mixamo, name + " Mixamo bones");
                Assert.AreEqual(reduced ? 6 : 0, extra, name + " generic bones");

                var anim = inst.GetComponentInChildren<Animator>(true);
                Assert.IsTrue(anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman, name);
                foreach (var bone in Required)
                {
                    var tr = anim.GetBoneTransform(bone);
                    Assert.IsNotNull(tr, name + " " + bone);
                    StringAssert.StartsWith("mixamorig:", tr.name, name + " " + bone);
                }
                Assert.AreEqual(byName["mixamorig:LeftUpLeg"], anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg));
                Assert.AreEqual(byName["mixamorig:LeftLeg"], anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg));
                Assert.AreEqual(byName["mixamorig:LeftFoot"], anim.GetBoneTransform(HumanBodyBones.LeftFoot));
                Assert.AreEqual(byName["mixamorig:RightUpLeg"], anim.GetBoneTransform(HumanBodyBones.RightUpperLeg));
                Assert.AreEqual(byName["mixamorig:RightLeg"], anim.GetBoneTransform(HumanBodyBones.RightLowerLeg));
                Assert.AreEqual(byName["mixamorig:RightFoot"], anim.GetBoneTransform(HumanBodyBones.RightFoot));
                Assert.AreEqual(byName["mixamorig:LeftArm"], anim.GetBoneTransform(HumanBodyBones.LeftUpperArm));
                Assert.AreEqual(byName["mixamorig:LeftForeArm"], anim.GetBoneTransform(HumanBodyBones.LeftLowerArm));
                Assert.AreEqual(byName["mixamorig:LeftHand"], anim.GetBoneTransform(HumanBodyBones.LeftHand));
                Assert.AreEqual(byName["mixamorig:RightArm"], anim.GetBoneTransform(HumanBodyBones.RightUpperArm));
                Assert.AreEqual(byName["mixamorig:RightForeArm"], anim.GetBoneTransform(HumanBodyBones.RightLowerArm));
                Assert.AreEqual(byName["mixamorig:RightHand"], anim.GetBoneTransform(HumanBodyBones.RightHand));
                Assert.AreEqual(byName["mixamorig:Head"], anim.GetBoneTransform(HumanBodyBones.Head));
                Assert.AreEqual(byName["mixamorig:Hips"], anim.GetBoneTransform(HumanBodyBones.Hips));
                Assert.AreEqual(byName["mixamorig:Spine"], anim.GetBoneTransform(HumanBodyBones.Spine));
                Assert.AreEqual(byName["mixamorig:LeftUpLeg"], byName["mixamorig:LeftLeg"].parent, name + " leg chain");
                Assert.AreEqual(byName["mixamorig:LeftArm"], byName["mixamorig:LeftForeArm"].parent, name + " arm chain");
                Assert.AreEqual(byName["mixamorig:LeftForeArm"], byName["mixamorig:LeftHand"].parent, name + " left hand stays on the arm");
                Assert.AreEqual(byName["mixamorig:RightForeArm"], byName["mixamorig:RightHand"].parent, name + " right hand stays on the arm");

                foreach (var finger in Fingers)
                {
                    var tr = anim.GetBoneTransform(finger);
                    if (reduced) Assert.IsNull(tr, name + " " + finger + " has no finger bone");
                    else if (tr != null) StringAssert.StartsWith("mixamorig:", tr.name, name + " " + finger);
                }

                if (reduced)
                {
                    Assert.IsFalse(byName.ContainsKey("mixamorig:LeftHandIndex1"), name + " finger");
                    Assert.IsFalse(byName.ContainsKey("mixamorig:RightHandIndex1"), name + " finger");
                    string leftChain = handsSwapped ? "Bone_014" : "Bone_021";
                    string rightChain = handsSwapped ? "Bone_021" : "Bone_014";
                    foreach (var (tip, mid, rootBone) in HandChains)
                    {
                        Assert.IsTrue(byName.ContainsKey(tip), name + " " + tip);
                        Assert.AreEqual(byName[mid], byName[tip].parent, name + " " + tip);
                        Assert.AreEqual(byName[rootBone], byName[mid].parent, name + " " + mid);
                    }
                    Assert.AreEqual(byName["mixamorig:LeftHand"], byName[leftChain].parent, name + " left generic hand");
                    Assert.AreEqual(byName["mixamorig:RightHand"], byName[rightChain].parent, name + " right generic hand");
                }
                else
                {
                    Assert.IsTrue(byName.ContainsKey("mixamorig:LeftHandIndex1"), name + " fingers");
                    Assert.IsTrue(byName.ContainsKey("mixamorig:RightHandIndex1"), name + " fingers");
                }

                var bounds = new Bounds();
                bool any = false;
                foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Assert.IsNotNull(r.sharedMesh, name);
                    Assert.Greater(r.sharedMesh.vertexCount, 1000, name);
                    var world = WorldBounds(r);
                    if (!any) { bounds = world; any = true; }
                    else bounds.Encapsulate(world);
                }
                Assert.IsTrue(any, name + " mesh");
                Assert.That(bounds.size.y, Is.InRange(1.65f, 1.95f), name + " height " + bounds.size.y.ToString("0.00"));
                Assert.That(bounds.min.y, Is.InRange(-0.08f, 0.08f), name + " feet " + bounds.min.y.ToString("0.00"));
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        static Bounds WorldBounds(SkinnedMeshRenderer r)
        {
            var local = r.sharedMesh.bounds;
            var m = r.transform.localToWorldMatrix;
            var world = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
            var e = local.extents;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        world.Encapsulate(m.MultiplyPoint3x4(local.center + Vector3.Scale(e, new Vector3(x, y, z))));
            return world;
        }

        static (int w, int h, int components, bool baseline) JpegInfo(byte[] b)
        {
            Assert.Greater(b.Length, 4);
            Assert.AreEqual(0xFF, b[0]);
            Assert.AreEqual(0xD8, b[1]);
            for (int i = 2; i < b.Length - 10; i++)
            {
                if (b[i] != 0xFF) continue;
                int marker = b[i + 1];
                if (marker == 0xD8 || marker == 0xD9 || (marker >= 0xD0 && marker <= 0xD7)) { i++; continue; }
                int seglen = (b[i + 2] << 8) | b[i + 3];
                if (marker == 0xC0 || marker == 0xC2)
                {
                    int h = (b[i + 5] << 8) | b[i + 6];
                    int w = (b[i + 7] << 8) | b[i + 8];
                    return (w, h, b[i + 9], marker == 0xC0);
                }
                i += 1 + seglen;
            }
            return (0, 0, 0, false);
        }
    }
}
