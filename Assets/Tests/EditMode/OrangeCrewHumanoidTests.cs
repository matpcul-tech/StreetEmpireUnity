// Phase 2 Orange streetwear: orange-rp-m-1 and orange-rp-f-1 import as Humanoid, wear CharacterCloth,
// and keep a real body scale. The woman has eight extra cloth and hip helpers. They are siblings of the
// next Mixamo bone, not links in the human chain, so the avatar stays valid.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class OrangeCrewHumanoidTests
    {
        const string Crews = "Assets/Art/Models/Characters/Crews/";

        static readonly HumanBodyBones[] Required =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        // Child of the limb, next to the Mixamo bone that continues the chain.
        static readonly (string bone, string parent, string sibling)[] FemaleHelpers =
        {
            ("Bone_015", "mixamorig:LeftUpLeg", "mixamorig:LeftLeg"),
            ("Bone_025", "mixamorig:LeftLeg", "mixamorig:LeftFoot"),
            ("Bone_013", "mixamorig:RightUpLeg", "mixamorig:RightLeg"),
            ("Bone_022", "mixamorig:RightLeg", "mixamorig:RightFoot"),
            ("Bone_017", "mixamorig:LeftArm", "mixamorig:LeftForeArm"),
            ("Bone_027", "mixamorig:LeftForeArm", "mixamorig:LeftHand"),
            ("Bone_019", "mixamorig:RightArm", "mixamorig:RightForeArm"),
            ("Bone_029", "mixamorig:RightForeArm", "mixamorig:RightHand"),
        };

        [Test]
        public void OrangePilotBodiesAreHumanoidAndWearCharacterCloth()
        {
            Assert.AreEqual(2, GameBuilder.OrangeLooks.Length);
            CheckBody(GameBuilder.OrangeLooks[0], "orange-rp-m-1", 1.80f, helpers: false);
            CheckBody(GameBuilder.OrangeLooks[1], "orange-rp-f-1", 1.68f, helpers: true);
        }

        [Test]
        public void LocalsBodiesAreHumanoidAndReplaceTheGreyMuggers()
        {
            Assert.AreEqual(3, GameBuilder.LocalsLooks.Length);
            CheckBody(GameBuilder.LocalsLooks[0], "locals-m-1", 1.80f, helpers: false);
            CheckBody(GameBuilder.LocalsLooks[1], "locals-f-1", 1.68f, helpers: false);
            CheckBody(GameBuilder.LocalsLooks[2], "locals-m-2", 1.80f, helpers: false);
            // the grey bodies are gone from the sidewalks too
            CheckBody(GameBuilder.PedLooks[0], "locals-m-3", 1.80f, helpers: false);
            Assert.AreEqual("locals-m-1", GameBuilder.PedLooks[2].prefix);
            CheckBody(GameBuilder.DefaultPlayer, "player", 1.80f, helpers: false);
            Assert.AreEqual("Assets/Art/Models/Characters/Player/player.fbx", GameBuilder.DefaultPlayer.Fbx);
            Assert.AreEqual(GameBuilder.DefaultPlayer.Fbx, PlayerBuilder.PlayerFbx, "New Game wears the original main character");
            CheckBody(GameBuilder.OrangeHoodie, "orange-rp-m-3", 1.80f, helpers: false);
            var playerMat = PlayerBuilder.PlayerMaterial();
            Assert.AreEqual(GameBuilder.DefaultPlayer.Albedo, AssetDatabase.GetAssetPath(playerMat.GetTexture("_BaseMap")));
            Assert.AreEqual(GameBuilder.DefaultPlayer.Normal, AssetDatabase.GetAssetPath(playerMat.GetTexture("_BumpMap")));
            string builder = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Editor/GameBuilder.cs"));
            StringAssert.Contains("opening.templates = LocalsLooks.Select(", builder);
            // Turf defenders use the full 15-body Locals pool, not the three opening mugger templates.
            Assert.AreEqual(15, GameBuilder.LocalsTurfLooks.Length, "Locals turf pool");
            CollectionAssert.AllItemsAreUnique(GameBuilder.LocalsTurfLooks.Select(look => look.prefix).ToArray(), "Locals turf bodies do not repeat");
            foreach (var look in GameBuilder.LocalsLooks)
                CollectionAssert.Contains(GameBuilder.LocalsTurfLooks.Select(item => item.prefix).ToArray(), look.prefix, look.prefix);
            StringAssert.Contains("turf.templates = LocalsTurfLooks.Select(", builder);
            StringAssert.DoesNotContain("turf.templates = opening.templates;", builder);
        }

        [Test]
        public void LocalsTexturesAreBaselineRgbJpegs()
        {
            foreach (var name in new[] { "locals-m-1", "locals-f-1", "locals-m-2", "locals-m-3" })
            {
                foreach (var suffix in new[] { "_basecolor.jpg", "_normal.jpg" })
                {
                    string asset = Crews + name + suffix;
                    var bytes = File.ReadAllBytes(Path.Combine(Application.dataPath, "Art/Models/Characters/Crews", name + suffix));
                    var info = JpegInfo(bytes);
                    Assert.IsTrue(info.baseline, name + suffix + " baseline SOF0");
                    Assert.AreEqual(3, info.components, name + suffix);
                    Assert.AreEqual(1024, info.w, name + suffix);
                    Assert.AreEqual(1024, info.h, name + suffix);
                    var imp = (TextureImporter)AssetImporter.GetAtPath(asset);
                    Assert.IsNotNull(imp, asset);
                    if (suffix.Contains("normal")) Assert.AreEqual(TextureImporterType.NormalMap, imp.textureType, asset);
                    else Assert.IsTrue(imp.sRGBTexture, asset);
                }
            }
        }

        [Test]
        public void OrangePilotTexturesAreBaselineRgbJpegs()
        {
            foreach (var name in new[] { "orange-rp-m-1", "orange-rp-f-1", "orange-rp-m-3" })
            {
                foreach (var suffix in new[] { "_basecolor.jpg", "_normal.jpg" })
                {
                    string asset = Crews + name + suffix;
                    string path = Path.Combine(Application.dataPath, "Art/Models/Characters/Crews", name + suffix);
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

        static void CheckBody(GameBuilder.Look look, string name, float gameHeight, bool helpers)
        {
            Assert.AreEqual(gameHeight, look.height, 0.001f, name);
            // Crew bodies live under Crews. The original main character lives under Player.
            string folder = "Assets/Art/Models/Characters/" + look.dir + "/";
            Assert.AreEqual(name, look.prefix, name);
            Assert.AreEqual(folder + name + ".fbx", look.Fbx);
            Assert.AreEqual(folder + name + "_basecolor.jpg", look.Albedo);
            Assert.AreEqual(folder + name + "_normal.jpg", look.Normal);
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
                Assert.AreEqual("mixamorig:LeftArm", Mapped("LeftUpperArm"), name);
                Assert.AreEqual("mixamorig:RightArm", Mapped("RightUpperArm"), name);
                Assert.AreEqual("mixamorig:Head", Mapped("Head"), name);
                foreach (var h in human)
                    StringAssert.DoesNotStartWith("Bone_", h.boneName, name + " mapped " + h.humanName + " to a helper");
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
                Assert.AreEqual(52, mixamo, name + " Mixamo bones");
                Assert.AreEqual(helpers ? 8 : 0, extra, name + " helper bones");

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
                Assert.AreEqual(byName["mixamorig:LeftUpLeg"], byName["mixamorig:LeftLeg"].parent, name + " leg chain");
                Assert.AreEqual(byName["mixamorig:LeftArm"], byName["mixamorig:LeftForeArm"].parent, name + " arm chain");

                if (helpers)
                {
                    Assert.AreEqual(8, FemaleHelpers.Length);
                    foreach (var (bone, parent, sibling) in FemaleHelpers)
                    {
                        Assert.IsTrue(byName.ContainsKey(bone), bone);
                        Assert.AreEqual(byName[parent], byName[bone].parent, bone + " parent");
                        Assert.AreEqual(byName[parent], byName[sibling].parent, sibling + " stays on the human chain");
                        Assert.AreNotSame(byName[bone], byName[sibling]);
                    }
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
