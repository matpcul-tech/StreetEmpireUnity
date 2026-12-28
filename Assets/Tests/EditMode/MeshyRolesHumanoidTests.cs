// City roles release (meshy-roles-city-2026-12-13): every imported body loads, is a valid Humanoid,
// and is registered for the shift or the street pool it belongs to.
// swat-m-2 has a full body and only thumb and middle fingers. That is enough for the shared clips.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using StreetEmpire.Vehicles;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class MeshyRolesHumanoidTests
    {
        static readonly HumanBodyBones[] Required =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        [Test]
        public void RolesAndPoolsRegisterEveryImportedBody()
        {
            Assert.AreEqual(3, GameBuilder.SwatLooks.Length);
            Assert.AreEqual(2, GameBuilder.DetectiveLooks.Length);
            Assert.AreEqual(2, GameBuilder.PatrolLooks.Length);
            Assert.AreEqual(2, GameBuilder.BusLooks.Length);
            Assert.AreEqual(2, GameBuilder.CabLooks.Length);

            Assert.AreEqual("swat-m-1", GameBuilder.LooksForRole("Swat")[0].prefix);
            Assert.AreEqual("swat-m-2", GameBuilder.LooksForRole("Swat")[1].prefix);
            Assert.AreEqual("swat-f-1", GameBuilder.LooksForRole("Swat")[2].prefix);
            Assert.AreEqual("det-m-1", GameBuilder.LooksForRole("Investigator")[0].prefix);
            Assert.AreEqual("det-f-1", GameBuilder.LooksForRole("Investigator")[1].prefix);
            Assert.AreEqual("bus-m-1", GameBuilder.LooksForRole("BusDriver")[0].prefix);
            Assert.AreEqual("bus-f-1", GameBuilder.LooksForRole("BusDriver")[1].prefix);
            Assert.IsNull(GameBuilder.LooksForRole("Crew"));
            Assert.IsNull(GameBuilder.LooksForRole("Medic"));

            Assert.AreEqual("cop-m-1", GameBuilder.CopLooks[0].prefix);
            Assert.AreEqual("cop-m-2", GameBuilder.CopLooks[1].prefix);
            Assert.AreEqual(9, GameBuilder.CopLooks.Length);
            foreach (var look in GameBuilder.SwatLooks.Concat(GameBuilder.DetectiveLooks).Concat(GameBuilder.PatrolLooks))
                Assert.IsTrue(System.Array.Exists(GameBuilder.CopLooks, c => c.prefix == look.prefix), look.prefix + " is in the officer pool");

            Assert.AreEqual("ped-rp-f-4", GameBuilder.PedLooks[17].prefix);
            string[] crowd = { "ems-m-1", "mech-m-1", "vendor-m-1", "office-f-1", "elder-f-1" };
            for (int i = 0; i < crowd.Length; i++)
                Assert.AreEqual(crowd[i], GameBuilder.PedLooks[18 + i].prefix);
            Assert.AreEqual(58, GameBuilder.PedLooks.Length);
            string[] extra = { "ems-f-1", "const-m-1", "ped-m-6", "ped-f-6", "ped-m-7", "ped-f-7" };
            for (int i = 0; i < extra.Length; i++)
                Assert.AreEqual(extra[i], GameBuilder.PedLooks[23 + i].prefix);

            Vector3 seat;
            Assert.IsTrue(DriverSeat.TryGet("taxi", out seat));
            Assert.Less(seat.x, 0f, "taxi driver sits on the left");
            Assert.Greater(seat.z, 0f);
            Assert.IsTrue(DriverSeat.TryGet("city-bus", out seat));
            Assert.Less(seat.x, 0f);
            Assert.Greater(seat.z, 3f, "city bus driver sits toward the nose");
            Assert.IsTrue(DriverSeat.TryGet("school-bus", out seat));
            Assert.Less(seat.x, 0f);
            Assert.Greater(seat.z, 3f);
            Assert.IsFalse(DriverSeat.TryGet("sedan", out seat));
        }

        [Test]
        public void ImportedBodiesAreValidHumanoids()
        {
            var all = new List<GameBuilder.Look>();
            all.AddRange(GameBuilder.SwatLooks);
            all.AddRange(GameBuilder.DetectiveLooks);
            all.AddRange(GameBuilder.PatrolLooks);
            all.AddRange(GameBuilder.BusLooks);
            all.AddRange(GameBuilder.CabLooks);
            all.Add(GameBuilder.PedLooks[18]);
            all.Add(GameBuilder.PedLooks[19]);
            all.Add(GameBuilder.PedLooks[20]);
            all.Add(GameBuilder.PedLooks[21]);
            all.Add(GameBuilder.PedLooks[22]);
            // Extra civilians (Dec 21) import the same way.
            for (int i = 23; i < GameBuilder.PedLooks.Length; i++) all.Add(GameBuilder.PedLooks[i]);
            all.AddRange(GameBuilder.JobContactLooks);
            Assert.AreEqual(54, all.Count);

            foreach (var look in all)
            {
                string name = look.prefix;
                Assert.IsTrue(File.Exists(Absolute(look.Fbx)), look.Fbx);
                Assert.IsTrue(File.Exists(Absolute(look.Albedo)), look.Albedo);
                Assert.IsTrue(File.Exists(Absolute(look.Normal)), look.Normal);

                var importer = (ModelImporter)AssetImporter.GetAtPath(look.Fbx);
                Assert.IsNotNull(importer, look.Fbx);
                Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, name);
                Assert.AreEqual(ModelImporterAvatarSetup.CreateFromThisModel, importer.avatarSetup, name);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(look.Fbx);
                Assert.IsNotNull(prefab, look.Fbx);
                var assetAnim = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(assetAnim, name);
                Assert.IsNotNull(assetAnim.avatar, name);
                Assert.IsTrue(assetAnim.avatar.isValid, name + " avatar is valid");
                Assert.IsTrue(assetAnim.avatar.isHuman, name + " avatar is human");

                var inst = Object.Instantiate(prefab);
                try
                {
                    var anim = inst.GetComponentInChildren<Animator>(true);
                    Assert.IsTrue(anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman, name);
                    foreach (var bone in Required)
                    {
                        var tr = anim.GetBoneTransform(bone);
                        Assert.IsNotNull(tr, name + " " + bone);
                        StringAssert.StartsWith("mixamorig:", tr.name, name + " " + bone);
                    }
                    var head = anim.GetBoneTransform(HumanBodyBones.Head);
                    Assert.AreEqual("mixamorig:Neck", head.parent.name, name + " head stays on the neck");
                    var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    var foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Assert.Greater(head.position.y, hips.position.y, name + " head is above the hips");
                    Assert.Less(foot.position.y, hips.position.y - 0.4f, name + " the foot is below the hip");

                    int mixamo = 0;
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                        if (t.name.StartsWith("mixamorig:")) mixamo++;
                    if (name == "swat-m-2")
                    {
                        Assert.AreEqual(34, mixamo, "swat-m-2 keeps its 34 bones");
                        Assert.IsNull(anim.GetBoneTransform(HumanBodyBones.LeftIndexProximal), "no index finger");
                        Assert.IsNull(anim.GetBoneTransform(HumanBodyBones.RightIndexProximal), "no index finger");
                        Assert.IsNotNull(anim.GetBoneTransform(HumanBodyBones.LeftThumbProximal), "thumb is mapped");
                        Assert.IsNotNull(anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), "middle finger is mapped");
                        Assert.IsNotNull(anim.GetBoneTransform(HumanBodyBones.RightThumbProximal));
                        Assert.IsNotNull(anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal));
                    }
                    else Assert.GreaterOrEqual(mixamo, 52, name);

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
                    Assert.IsTrue(any, name);
                    Assert.That(bounds.size.y, Is.InRange(1.55f, 2.05f), name + " height " + bounds.size.y.ToString("0.00"));
                    Assert.That(bounds.min.y, Is.InRange(-0.12f, 0.12f), name + " feet " + bounds.min.y.ToString("0.00"));
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
        }

        static string Absolute(string asset) => Path.Combine(Application.dataPath, asset.Substring("Assets/".Length));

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
    }
}
