// Each job kind plays a short intro on the game camera. A tap (Skip) puts input and the clock back.
// A retry from the seat does not play that intro again.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class JobCutsceneTests
    {
        static readonly string[] Kinds = {
            "hook", "collect", "fetch", "chop", "deliver", "take", "own",
            "tail", "chase", "race", "beat", "hit", "defend", "escape"
        };

        [UnityTest, Timeout(300000)]
        public IEnumerator EachKindPlaysIntroSkipRestoresAndRetryDoesNotReplay()
        {
            Assert.That(JobCutscene.IntroSeconds, Is.InRange(3f, 5f));
            Assert.That(JobCutscene.OutroSeconds, Is.InRange(3f, 5f));
            Assert.Less(JobCutscene.FailSeconds, 3f);
            Assert.IsTrue(JobCutscene.IsShotName("intro-tail"));
            Assert.IsTrue(JobCutscene.IsShotName("outro-hook"));
            Assert.IsTrue(JobCutscene.IsShotName("fail-escape"));
            Assert.IsFalse(JobCutscene.IsShotName("intro-nope"));
            Assert.IsFalse(JobCutscene.IsShotName("job"));

            const float scale = 1.7f;
            Time.timeScale = scale;
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance;
            var player = Object.FindFirstObjectByType<PlayerMotor>();
            var runner = Object.FindFirstObjectByType<MissionRunner>();
            var board = JobBoard.Instance;
            var brain = Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            Assert.IsNotNull(player); Assert.IsNotNull(runner); Assert.IsNotNull(board); Assert.IsNotNull(brain);
            Assert.IsTrue(player.inputEnabled);
            for (int i = 0; i < Kinds.Length; i++) Assert.IsTrue(JobCutscene.Known(Kinds[i]), Kinds[i]);

            // Unc's Bag Back starts straight into play: no intro clip and no in-engine intro, and the sticks stay his.
            int intros = JobCutscene.Intros;
            runner.scriptTalk = true;
            yield return null;
            Assert.AreEqual(MissionRunner.State.GetBag, runner.Stage, "Bag Back started");
            Assert.AreEqual(intros, JobCutscene.Intros, "no Bag Back intro");
            Assert.IsFalse(JobCutscene.Blocking, "nothing holds the town after talking to Unc");
            Assert.IsFalse(JobVideo.Blocking, "no Unc clip");
            Assert.IsTrue(player.inputEnabled, "the sticks stay his");
            Assert.AreEqual(scale, Time.timeScale, 0.001f, "the clock keeps running");
            Assert.IsTrue(brain.enabled, "the game camera stays on");

            foreach (var kind in Kinds)
            {
                if (kind == "hook") continue;
                int idx = -1;
                for (int i = 1; i < board.missions.Count; i++)
                    if (board.missions[i].kind == kind) { idx = i; break; }
                Assert.GreaterOrEqual(idx, 1, kind);
                board.SkipTo(idx);
                yield return null;
                var job = board.Current;
                intros = JobCutscene.Intros;
                board.scriptTalk = true;
                yield return null;
                if (JobCutscene.IsUncJob(job))
                {
                    Assert.AreEqual(intros, JobCutscene.Intros, job.title + ": Unc's jobs play no intro");
                    Assert.IsFalse(JobCutscene.Blocking, job.title);
                    Assert.IsTrue(player.inputEnabled, job.title);
                    Assert.AreEqual(scale, Time.timeScale, 0.001f, job.title);
                }
                else
                {
                    Assert.AreEqual(intros + 1, JobCutscene.Intros, kind + " intro");
                    Assert.IsTrue(JobCutscene.IsIntro, kind);
                    Assert.AreEqual(kind, JobCutscene.Kind);
                    Assert.AreEqual(job.title, JobCutscene.TitleLine, kind);
                    Assert.AreEqual("$" + job.reward, JobCutscene.SubLine, kind);
                    Assert.IsFalse(player.inputEnabled, kind);
                    if (kind == "fetch")
                    {
                        Time.timeScale = 0f;
                        JobCutscene.Instance.Backgrounded();
                        Assert.AreEqual(scale, Time.timeScale, 0.001f, "background puts the clock back");
                        Assert.IsTrue(player.inputEnabled, "background gives the sticks back");
                        Assert.IsFalse(JobCutscene.Blocking);
                        Assert.IsTrue(brain.enabled);
                    }
                    else
                    {
                        JobCutscene.Instance.Skip();
                        Assert.IsFalse(JobCutscene.Blocking, kind);
                        Assert.IsTrue(player.inputEnabled, kind);
                        Assert.AreEqual(scale, Time.timeScale, 0.001f, kind);
                        Assert.IsTrue(brain.enabled, kind);
                    }
                }
                if (kind == "escape") s.heat = 0f;
                if (kind == "collect")
                {
                    int outs = JobCutscene.Outros;
                    for (int n = 0; n < job.need; n++)
                    {
                        player.Teleport(board.Target + Vector3.up * 0.2f, 0f);
                        yield return new WaitForSeconds(0.25f);
                    }
                    player.Teleport(runner.giver.position + runner.giver.forward * 2f, 0f);
                    yield return new WaitForSeconds(0.3f);
                    Assert.AreEqual(outs + 1, JobCutscene.Outros, "the payoff shot");
                    Assert.IsFalse(JobCutscene.IsIntro);
                    Assert.AreEqual(job.title, JobCutscene.TitleLine);
                    Assert.AreEqual("$" + job.reward, JobCutscene.SubLine);
                    JobCutscene.Instance.Skip();
                    Assert.IsTrue(player.inputEnabled);
                    Assert.AreEqual(scale, Time.timeScale, 0.001f);
                }
                if (kind == "tail") yield return RetryFromTheSeat(s, board, player, scale);
            }
            Time.timeScale = 1f;
        }

        /// <summary>Matthew, Dec 28: "like the game play never stopped". The shot starts where the game camera is, stays with the
        /// player however far the job is, and a job that ends at the wheel takes nothing from him.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator ShotsMoveFromTheGameCameraAndNeverStopADriver()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) yield return null;
            var player = GameSession.Instance.player;
            var cam = Camera.main; var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            var m = JobBoard.Instance.missions.Find(x => x.kind == "tail");
            Assert.IsNotNull(m);
            var p = player.transform;
            Vector3 was = cam.transform.position;
            {
                JobCutscene.Show(m, true, true, null, p.position + p.right * 200f, null);
                yield return null;
                Assert.IsTrue(JobCutscene.IsIntro);
                Assert.Less(Vector3.Distance(was, cam.transform.position), 1.5f, "no cut at the start");
                for (int i = 0; i < 600 && JobCutscene.Blocking; i++)
                {
                    Assert.Less(Vector3.Distance(cam.transform.position, p.position), 9f, "the camera stays with him");
                    yield return null;
                }
                Assert.IsFalse(JobCutscene.Blocking); Assert.IsTrue(brain.enabled); Assert.IsTrue(player.inputEnabled);
            }

            CarController ride = null;
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
                if (!c.hasDriver && (ride == null || c.name == "Sedan")) ride = c;
            Assert.IsNotNull(ride);
            player.Teleport(ride.transform.position + ride.transform.right * 2.2f, ride.transform.eulerAngles.y);
            yield return null;
            Assert.IsTrue(player.GetComponent<VehicleUser>().TryEnter());
            int outros = JobCutscene.Outros;
            JobCutscene.Show(m, false, true, null, p.position, null);
            Assert.AreEqual(outros + 1, JobCutscene.Outros);
            Assert.IsFalse(JobCutscene.Blocking, "the wheel stays his");
            Assert.IsTrue(brain.enabled, "the chase camera stays on");
            Assert.AreEqual(m.title, JobCutscene.TitleLine);
            Assert.IsNotNull(GameObject.Find("Job Shot UI"), "the title and pay are up");
        }

        static IEnumerator RetryFromTheSeat(GameSession s, JobBoard board, PlayerMotor player, float scale)
        {
            s.heat = 0f;
            int intros = JobCutscene.Intros;
            int fails = JobCutscene.FailShots;
            Assert.IsNotNull(board.Mark, "the marked car");
            board.Mark.stopped = true;
            CarController ride = null;
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
                if (!c.hasDriver && (ride == null || c.name == "Sedan")) ride = c;
            Assert.IsNotNull(ride, "a car to stay in");
            var user = player.GetComponent<VehicleUser>();
            player.Teleport(ride.transform.position + ride.transform.right * 2.2f, ride.transform.eulerAngles.y);
            yield return null;
            Assert.IsTrue(user.TryEnter(), "in the car for the retry");
            ride.Place(board.Mark.Position + new Vector3(200f, 0f, 0f), 0f);
            yield return null;
            Time.timeScale = 12f;
            float wall = Time.realtimeSinceStartup;
            while (board.Again < 1 && Time.realtimeSinceStartup - wall < 8f) yield return null;
            Assert.GreaterOrEqual(board.Again, 1, "the tail starts over from the seat");
            Assert.AreEqual(intros, JobCutscene.Intros, "againT does not replay the intro");
            Assert.AreEqual(fails + 1, JobCutscene.FailShots, "the fail shot still plays");
            Assert.IsFalse(JobCutscene.IsIntro);
            Assert.IsFalse(JobCutscene.Blocking, "the retry gives the camera back");
            Assert.IsTrue(player.inputEnabled);
            Time.timeScale = scale;
        }
    }
}
