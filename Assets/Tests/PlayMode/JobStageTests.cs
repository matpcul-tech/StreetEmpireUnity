// The scene each job plays its big moment in (JobStage): every set opens with the player's own body in it doing the
// work, in the picture, and gives the street back after.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class JobStageTests
    {
        static bool InPicture(Camera cam, Vector3 at)
        {
            var v = cam.WorldToViewportPoint(at);
            return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryJobPlaysItsSceneWithThePlayerInIt()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance; var player = s.player; var cam = Camera.main; var brain = cam.GetComponent<CinemachineBrain>();
            Assert.IsNotNull(TownLife.Instance, "people in town"); var looks = TownLife.Instance.templates.Where(t => t != null).Take(3).Select(t => t.transform).ToArray();
            Assert.AreEqual(3, looks.Length, "looks for the others");
            Vector3 stood = player.transform.position; bool motor = player.enabled; int key = 100;

            var views = new List<StageView>
            {
                new StageView { Set = StageView.Rig, Act = Injury.Bleeding, K = 0.5f, Working = true, Health = 0.6f },
                new StageView { Set = StageView.Rig, Act = Injury.NotBreathing, Beat = true, Health = 0.4f },
                new StageView { Set = StageView.Rig, Act = Injury.BrokenLeg, Step = 1, K = 0.5f, Working = true, Health = 0.7f },
                new StageView { Set = StageView.Rig, Act = Injury.Cardiac, Step = 1, Beat = true, Health = 0.3f },
                new StageView { Set = StageView.Rig, Act = Injury.Unconscious, Step = 1, Choice = 1, Health = 0.5f, Options = new[] { "a", "b", "c" } },
                new StageView { Set = StageView.Window, Act = Plate.Contraband, Step = 2, K = 0.5f, Working = true },
                new StageView { Set = StageView.Cab }, new StageView { Set = StageView.Cab, Act = 1, Step = 1, Choice = 5 },
                new StageView { Set = StageView.Bus }, new StageView { Set = StageView.Bus, Act = 1, K = 0.4f, Working = true },
                new StageView { Set = StageView.Interview, Choice = 1, Options = new[] { "Red", "Blue", "Gold" } },
                new StageView { Set = StageView.Breach, K = 0.6f, Working = true }, new StageView { Set = StageView.Money },
            };
            foreach (var v in views)
            {
                string what = "set " + v.Set + " act " + v.Act + " step " + v.Step;
                v.Player = player; v.Key = key++; v.Others = v.Set == StageView.Bus && v.Act == 0 ? looks : looks.Take(1).ToArray(); v.Title = what; v.Line = what;
                for (float t = 0f; t < 2.6f; t += Time.deltaTime) { Assert.IsTrue(JobStage.Show(v), what + " shows"); yield return null; }
                var stage = JobStage.Instance;
                Assert.IsTrue(JobStage.Active, what + " is up"); Assert.AreEqual(v.Set, stage.Set);
                Assert.IsTrue(stage.Me.Posed, what + ": the player's own rig is in it"); Assert.IsNotEmpty(stage.Others, what + ": somebody with him");
                foreach (var o in stage.Others) Assert.IsTrue(o.Posed, what + ": " + o.Root.name + " has a rig");
                Assert.IsTrue(InPicture(cam, stage.Me.Head), what + ": he is in the picture");
                Assert.IsTrue(stage.Others.Any(o => InPicture(cam, o.Head)), what + ": and so is the other one");
                Assert.Less(cam.transform.position.y, -JobStage.Depth + 4f, what + ": the camera is on the set");
                if (stage.Me.Seat > 0f) Assert.AreEqual(stage.Me.Root.position.y + stage.Me.Seat, stage.Me.Hips.y, 0.06f, what + ": he sits on the seat");
                if (v.Set == StageView.Rig)
                {
                    var him = stage.Others[0]; Assert.Less(Mathf.Abs(him.Head.y - him.Hips.y), 0.3f, what + ": the patient lies flat");
                    if (v.Act == Injury.Bleeding) Assert.Less(Vector3.Distance(stage.Me.HandR, him.Hips), 0.55f, "a hand on the wound");
                }
                // nobody shows it any more: it closes by itself and the street is back
                yield return null; yield return null; yield return null;
                Assert.IsFalse(JobStage.Active, what + " closed by itself"); Assert.IsTrue(brain == null || brain.enabled, what + ": the street camera is back");
                Assert.AreEqual(motor, player.enabled, what + ": he can walk again");
            }
            Assert.Less(Vector3.Distance(stood, player.transform.position), 3f, "his own body stayed in town");

            // the end of a scene stays up, and then lets go
            var last = new StageView { Set = StageView.Interview, Key = key, Player = player, Others = looks, Options = new[] { "Red", "Blue", "Gold" } };
            Assert.IsTrue(JobStage.Show(last)); yield return null;
            JobStage.Hold(0.8f, "", true); Assert.IsTrue(JobStage.Holding);
            yield return new WaitForSeconds(0.4f); Assert.IsTrue(JobStage.Active, "still up");
            yield return new WaitForSeconds(0.8f); Assert.IsFalse(JobStage.Active, "and closed");
        }
    }
}
