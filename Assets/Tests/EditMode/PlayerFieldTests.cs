// Who hears about whom in a full room, and that others move smoothly between the words we get.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class PlayerFieldTests
    {
        static PoseNet At(uint id, float x, float z) => PoseNet.From(new PlayerPose { Id = id, At = new Vector3(x, 0.15f, z), Yaw = 90f });

        [Test]
        public void APoseSurvivesTheWire()
        {
            Assert.AreEqual(PoseNet.Bytes, System.Runtime.InteropServices.Marshal.SizeOf<PoseNet>());
            var p = new PlayerPose { Id = 41, At = new Vector3(-312.37f, 4.21f, 655.52f), Yaw = 271.3f, Car = PlayerSync.CarCode("lowrider"), Down = true };
            var q = PoseNet.From(p).ToPose();
            Assert.AreEqual(41, q.Id); Assert.Less((q.At - p.At).magnitude, 0.05f); Assert.AreEqual(271.3f, q.Yaw, 0.02f); Assert.AreEqual("lowrider", PlayerSync.CarName(q.Car)); Assert.IsTrue(q.Down);
            Assert.IsNull(PlayerSync.CarName(0), "on foot"); Assert.AreEqual("sedan-clean", PlayerSync.CarName(PlayerSync.CarCode("spaceship")));
        }

        [Test]
        public void InACrowdEachHearsTheNearestAndTheRestOnceASecond()
        {
            var f = new PlayerField(); var near = new List<PoseNet>(); var far = new List<PoseNet>();
            for (uint i = 0; i < 50; i++) f.Set(At(i, i * 2f, 0f), 0f);   // all fifty on one block
            f.For(0, near, far);
            CollectionAssert.AreEqual(Enumerable.Range(1, PlayerField.MaxNear).Select(i => (uint)i), near.Select(p => p.Id)); Assert.AreEqual(49, near.Count + far.Count);
            float perSecond = near.Count * PoseNet.Bytes * NetworkWorldBridge.PoseRate + far.Count * PoseNet.Bytes * NetworkWorldBridge.FarRate;
            Debug.Log($"[Room] the worst case for one phone is {perSecond / 1024f:0.0} KB a second"); Assert.Less(perSecond, 5f * 1024f);
        }

        [Test]
        public void AcrossTownHeIsOnlyADotAndOneWhoWentQuietIsForgotten()
        {
            var f = new PlayerField(); var near = new List<PoseNet>(); var far = new List<PoseNet>();
            f.Set(At(1, 0f, 0f), 0f); f.Set(At(2, 30f, 0f), 0f); f.Set(At(3, 400f, 0f), 0f);
            f.For(1, near, far); Assert.AreEqual(2, near.Single().Id); Assert.AreEqual(3, far.Single().Id);
            f.For(1, near, null); Assert.AreEqual(1, near.Count);
            f.Set(At(1, 0f, 0f), 6f); f.Expire(6f); Assert.AreEqual(1, f.Count);
            f.For(1, near, far); Assert.AreEqual(0, near.Count + far.Count);
        }

        [Test]
        public void OthersMoveSmoothlyAndJumpWhenTheyShould()
        {
            PlayerSync.Clear(); var poses = new List<PlayerPose>(); var fresh = new List<bool>(); Vector3 last = Vector3.zero; float now = 0f, worst = 0f;
            for (int i = 0; i <= 120; i++, now += 1f / 60f)
            {
                if (i % 6 == 0) PlayerSync.Receive(new PlayerPose { Id = 7, At = new Vector3(now * 9f, 0f, 0f) }, now);   // a sprint, ten words a second
                PlayerSync.Read(now, poses, fresh); if (i > 12) worst = Mathf.Max(worst, Mathf.Abs((poses[0].At - last).x - 0.15f)); last = poses[0].At;
            }
            Assert.Less(worst, 0.06f, "each frame moves him about the 15 cm he runs"); Assert.IsTrue(fresh[0]);
            PlayerSync.Receive(new PlayerPose { Id = 7, At = new Vector3(300f, 0f, 0f) }, now); PlayerSync.Read(now, poses, fresh); Assert.AreEqual(300f, poses[0].At.x, 0.01f, "a respawn is not a slide");
            PlayerSync.Read(now + 1f, poses, fresh); Assert.IsFalse(fresh[0]); PlayerSync.Read(now + 7f, poses, fresh); Assert.AreEqual(0, poses.Count);
        }
    }
}
