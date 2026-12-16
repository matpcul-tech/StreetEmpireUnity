// A new game does not wear the mechanic from the last session.
// The crew picked for this run is the crew on the hired guards and on the turf.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using StreetEmpire.Player;
using StreetEmpire.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class TeamColorPlayTests
    {
        string prior;

        [SetUp]
        public void Begin()
        {
            prior = PlayerPrefs.GetString(JobBridge.LocalKey, "");
            PlayerCrew.Clear();
            LookChoice.Clear();
            OnlineArrival.Clear();
            MuggerOpening.AutoStart = false;
            TurfWar.AutoStart = true;
            TurfWar.Persist = false;
            Time.timeScale = 1f;
        }

        [TearDown]
        public void End()
        {
            PlayerCrew.Clear();
            OnlineArrival.Clear();
            MuggerOpening.AutoStart = false;
            TurfWar.AutoStart = true;
            TurfWar.Persist = false;
            Time.timeScale = 1f;
            if (string.IsNullOrEmpty(prior)) JobBridge.Forget();
            else
            {
                var back = PlayerProfile.FromJson(prior);
                if (back != null) JobBridge.Remember(back);
                else JobBridge.Forget();
            }
            LookChoice.Clear();
        }

        static string MatOf(GameObject go)
        {
            if (go == null) return "";
            return go.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial?.name ?? "";
        }

        static bool Close(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;

        [UnityTest]
        public IEnumerator NewGameDoesNotRestoreTheMechanic()
        {
            var profile = PlayerProfile.Create(0);
            profile.BodySlug = "mech-m-1";
            profile.LastRole = (int)CityRole.Mechanic;
            JobBridge.Remember(profile);
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            Assert.AreEqual("mech-m-1", LookChoice.Slug);
            SaveGame.Wipe();
            Assert.AreEqual("", LookChoice.Slug);
            Assert.IsNull(JobBridge.Peek());

            MuggerOpening.AutoStart = false;
            TurfWar.AutoStart = true;
            TurfWar.Persist = false;
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
            yield return null;

            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            Assert.IsNotNull(motor, "player");
            string worn = MatOf(motor.gameObject);
            Assert.IsFalse(LookChoice.Same(worn, "mech-m-1"), "new game wore " + worn);
            Assert.AreEqual("", LookChoice.Slug);
            Assert.AreEqual("", PlayerCrew.Current());

            var turf = TurfWar.Instance;
            Assert.IsNotNull(turf, "turf");
            Assert.IsNotNull(turf.radar, "radar");
            Assert.IsTrue(Close(turf.Tint(Turf.You), turf.CrewColor("player")), "a new game's turf stays the orange player color");
            Assert.IsTrue(Close(turf.radar.PlayerTint, turf.CrewColor("player")), "the map fill stays orange");
        }

        [UnityTest]
        public IEnumerator ChosenCrewDrivesGuardsAndTurf()
        {
            PlayerCrew.Set("reds");
            LookChoice.Set("reds-m-3");
            OnlineArrival.Set("Crew", "reds", "RED", 150, Vector3.zero);
            MuggerOpening.AutoStart = false;
            TurfWar.AutoStart = true;
            TurfWar.Persist = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
            yield return null;

            var session = GameSession.Instance;
            var turf = TurfWar.Instance;
            Assert.IsNotNull(session, "session");
            Assert.IsNotNull(turf, "turf");
            Assert.IsNotNull(turf.radar, "radar");
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            Assert.IsNotNull(motor, "player");
            Assert.IsTrue(LookChoice.Same(MatOf(motor.gameObject), "reds-m-3"), "worn " + MatOf(motor.gameObject));

            int homeId = -1;
            for (int i = 0; i < turf.State.blocks.Count; i++)
                if (turf.State.blocks[i].owner == Turf.You) homeId = turf.State.blocks[i].id;
            int homeIndex = System.Array.IndexOf(turf.blockIds, homeId);
            Assert.GreaterOrEqual(homeIndex, 0, "home block");
            Assert.IsTrue(Close(turf.radar.turfColor[homeIndex], turf.CrewColor("reds")), "your block reads red");
            Assert.IsFalse(Close(turf.radar.turfColor[homeIndex], turf.CrewColor("player")), "your block is not orange");
            Assert.IsTrue(Close(turf.radar.PlayerTint, turf.CrewColor("reds")), "the map fill is red");

            session.player.Teleport(turf.Center(homeId) + new Vector3(0f, 0.3f, 12f), 180f);
            float t = 0f;
            while (turf.FriendlyBodies < 1 && t < 3f) { t += Time.deltaTime; yield return null; }
            var guards = Object.FindObjectsByType<TurfGuard>(FindObjectsSortMode.None);
            Assert.Greater(guards.Length, 0, "a hired guard stands on your block");
            for (int i = 0; i < guards.Length; i++)
            {
                string mat = MatOf(guards[i].gameObject);
                Assert.IsTrue(mat.StartsWith("reds-"), "red guard wore " + mat);
                Assert.IsFalse(mat.StartsWith("orange-rp-"), mat);
            }

            Expect(turf, homeIndex, "blues", "blue-rp-", "blues");
            Expect(turf, homeIndex, "golds", "gold-rp-", "golds");
            Expect(turf, homeIndex, "orange", "orange-rp-", "player");
            PlayerCrew.Clear();
            turf.ApplyCrewColors();
            Assert.IsTrue(Close(turf.Tint(Turf.You), turf.CrewColor("player")));
            string back = MatOf(turf.TemplateFor(Turf.You, false));
            Assert.IsTrue(back.StartsWith("orange-rp-"), back);
        }

        static void Expect(TurfWar turf, int homeIndex, string crew, string prefix, string colorId)
        {
            PlayerCrew.Set(crew);
            turf.ApplyCrewColors();
            Assert.IsTrue(Close(turf.radar.turfColor[homeIndex], turf.CrewColor(colorId)), crew);
            Assert.IsTrue(Close(turf.radar.PlayerTint, turf.CrewColor(colorId)), crew + " fill");
            string mat = MatOf(turf.TemplateFor(Turf.You, false));
            Assert.IsTrue(mat.StartsWith(prefix), crew + " wore " + mat);
            string rival = MatOf(turf.TemplateFor("reds", false));
            Assert.IsTrue(rival.StartsWith("reds-"), "rival reds stayed " + rival);
        }
    }
}
