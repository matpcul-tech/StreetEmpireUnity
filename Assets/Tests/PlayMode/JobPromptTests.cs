// The pay on the job prompt: every job's prompt (Unc's Bag Back included) names the job and its real pay from jobs.json, and
// never shows an empty "$000" or "$0".
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class JobPromptTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator EveryJobPromptNamesItsRealPay()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var runner = Object.FindFirstObjectByType<MissionRunner>(); var board = JobBoard.Instance;
            Assert.IsNotNull(runner); Assert.IsNotNull(board);
            for (int i = 0; i < 5; i++) yield return null;

            // Bag Back is Unc's first job and belongs to the runner: its prompt names the job and what it pays too
            Assert.AreEqual(MissionRunner.State.Offered, runner.Stage);
            StringAssert.Contains("Unc", runner.Objective);
            StringAssert.Contains(JobBoard.Offer(runner.mission), runner.Objective, "Bag Back on the prompt");
            StringAssert.Contains("$" + runner.mission.reward, runner.Objective, "its real pay");

            for (int i = 1; i < board.missions.Count; i++)
            {
                var m = board.missions[i];
                board.SkipTo(i); yield return null; yield return null;
                string said = m.by + ": " + m.title + " pays " + m.reward;
                StringAssert.Contains(m.by, runner.Objective, said);
                StringAssert.Contains(m.title + ", $" + m.reward, runner.Objective, said);
                StringAssert.DoesNotContain("$000", runner.Objective, said);
                StringAssert.DoesNotContain("$0 ", runner.Objective + " ", said);
            }
        }
    }
}
