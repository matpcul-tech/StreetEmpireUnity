// The contest build without fistfights (Peace): rivals back down instead of falling, jobs and turf still move on, the
// opening goes straight to Unc, officers arrest without a punch, cars do not knock anybody down, and no line of text
// asks for a fight. TestGuard keeps the switch off for every other test.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class PeaceTests
    {
        [SetUp] public void On() => Peace.On = true;
        [TearDown] public void Reset() { JobCutscene.Release(); Time.timeScale = 1f; MuggerOpening.AutoStart = false; }

        IEnumerator Town(bool opening)
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = opening; SideHustles.AutoStart = false; StreetCalls.AutoStart = false;
            SceneManager.LoadScene("Eastside"); yield return null; yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ARivalBacksDownAndTheJobsPass()
        {
            yield return Town(false);
            var s = GameSession.Instance; var player = s.player; var board = JobBoard.Instance; var combat = player.GetComponent<PlayerCombat>();
            float hp = s.playerHealth.hp;

            // Rook's lieutenant: stand in front of him until he leaves
            board.SkipTo(13); yield return null; board.scriptTalk = true; yield return null; yield return null;
            Assert.AreEqual(1, board.Hostiles.Count, "the lieutenant is on the street");
            StringAssert.Contains("Run the Red Kings lieutenant off", s.Message); StringAssert.Contains("Stand up to", board.runner.Objective);
            var man = board.Hostiles[0]; int done = board.Done; float t = 0f;
            while (!man.GaveUp && t < 25f)
            {
                if ((man.transform.position - player.transform.position).magnitude > 6f) player.Teleport(man.transform.position + man.transform.forward * 2f, man.transform.eulerAngles.y + 180f);
                combat.scriptAttack = true; t += Time.deltaTime; yield return null;
            }
            Assert.IsTrue(man.GaveUp, "he backs down after " + t.ToString("F1") + " s");
            Assert.AreEqual(man.max, man.hp, "without a scratch"); Assert.AreEqual(0, combat.Punches, "no punch is thrown");
            Assert.AreEqual(hp, s.playerHealth.hp, "nobody hits the player"); Assert.IsFalse(man.GetComponent<HitReaction>().IsDown, "he is on his feet");
            yield return null; yield return null; Assert.AreEqual(done + 1, board.Done, "the job is done");

            // Send a Message: three of them, one after the other
            board.SkipTo(9); yield return null; board.scriptTalk = true; yield return null; yield return null;
            done = board.Done; t = 0f; Time.timeScale = 2f;
            while (board.Done == done && t < 90f)
            {
                var next = board.Hostiles.Where(h => h != null && !h.Down).OrderBy(h => (h.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                if (next != null && (next.transform.position - player.transform.position).magnitude > 6f) player.Teleport(next.transform.position + next.transform.forward * 2f, next.transform.eulerAngles.y + 180f);
                t += Time.deltaTime; yield return null;
            }
            Assert.AreEqual(done + 1, board.Done, "three Red Kings backed off in " + t.ToString("F0") + " s");
            Assert.AreEqual(hp, s.playerHealth.hp, "and still nobody was hit");
            for (int i = 0; i < 400 && JobCutscene.Blocking; i++) yield return null;   // the payoff shot holds the clock: let it finish
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheOpeningGoesStraightToUncAndThereIsNoHitButton()
        {
            yield return Town(true);
            var s = GameSession.Instance; var o = Object.FindFirstObjectByType<MuggerOpening>(); var hud = Object.FindFirstObjectByType<GameHud>();
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(MuggerOpening.Beat.Done, o.Stage); Assert.AreEqual(0, o.crew.Count, "nobody jumps him"); Assert.AreEqual(1, o.Step, "talk to Unc");
            StringAssert.Contains("1/2", o.StepText); Assert.AreEqual("", hud.weapon.text, "no FISTS on the screen");
            var hit = hud.GetComponentInParent<Canvas>().rootCanvas.GetComponentsInChildren<Transform>(true).First(x => x.name == "Hit" && x.parent.name == "FootButtons");
            Assert.IsFalse(hit.gameObject.activeSelf, "no HIT button");
            Assert.IsFalse(s.player.GetComponent<PlayerCombat>().Give("bat"), "no bat"); Assert.IsNull(WeaponShop.Pick(100f, 100f, "fists", 0f), "and none for sale");

            // an officer who stays on him makes the arrest, without a mark on him
            s.AddHeat(45f); var at = s.player.transform.position;
            var cop = Object.Instantiate(s.copTemplates[0], at + new Vector3(1.4f, 0f, 0f), Quaternion.identity); cop.SetActive(true);
            float hp = s.playerHealth.hp, t = 0f;
            while (s.Busts == 0 && t < 15f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(1, s.Busts, "arrested"); Assert.Greater(t, 2f, "with time to get away"); Assert.AreEqual(hp, s.playerHealth.hp, "no punches"); StringAssert.StartsWith("BUSTED", s.Message);
        }

        [UnityTest]
        public IEnumerator NoJobAsksForAFight()
        {
            yield return Town(false);
            foreach (var m in JobBoard.Instance.missions)
                foreach (var line in Peace.Brief(m).Append(Peace.Intro(m)))
                    foreach (var word in new[] { "knock", "fight", "ground and", "hit him", "beat" })
                        StringAssert.DoesNotContain(word, line.ToLowerInvariant(), m.title);
            Assert.IsTrue(Peace.NoClip("beat")); Assert.IsFalse(Peace.NoClip("race"));
        }
    }
}
