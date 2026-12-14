// A picked slug replaces the player mesh in a real scene load, and a cuff home keeps it.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class RoleWearPlayTests
    {
        [TearDown]
        public void End()
        {
            LookChoice.Clear();
            OnlineArrival.Clear();
        }

        static string MatOf(GameObject go) => go.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial?.name ?? "";

        [UnityTest]
        public IEnumerator DetectiveSlugReplacesThePlayerAndSurvivesRespawn()
        {
            LookChoice.Set("det-m-1");
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            Assert.IsNotNull(motor, "player");
            var wear = motor.GetComponent<RoleWear>();
            Assert.IsNotNull(wear, "role wear");
            var cast = Object.FindFirstObjectByType<RoleCast>();
            Assert.IsNotNull(cast, "cast");
            Assert.IsNotNull(cast.BodyForSlug("det-m-1"), "detective body missing from the cast");
            Assert.AreEqual("det-m-1", LookChoice.Slug);
            Assert.IsTrue(wear.Apply(), RoleWear.LastMiss);
            Assert.IsTrue(LookChoice.Same(MatOf(motor.gameObject), "det-m-1"), "worn " + MatOf(motor.gameObject) + " " + RoleWear.LastMiss);
            var anim = motor.animator;
            Assert.IsNotNull(anim, "animator");
            Assert.IsNotNull(anim.avatar, "avatar");
            Assert.IsTrue(anim.avatar.isValid, "avatar is valid");
            Assert.IsTrue(anim.avatar.isHuman, "avatar is human");
            var session = GameSession.Instance;
            Assert.IsNotNull(session);
            session.CuffHome();
            Assert.IsTrue(LookChoice.Same(MatOf(motor.gameObject), "det-m-1"), "still worn after respawn");
            Assert.AreEqual("det-m-1", LookChoice.AfterRespawn());
        }
    }
}
