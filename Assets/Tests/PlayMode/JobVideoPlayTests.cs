// The job intro clips in the game: the first mission of each kind plays its clip, a tap skips it, a retry and a later mission of
// the same kind do not, the five excluded missions keep the in-engine shot, and a missing or failing clip falls back to that shot.
// The stand-in file is a few bytes, not a video: the batch test runner has no video device, so the state machine runs and a
// player build decodes the real files.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class JobVideoPlayTests
    {
        const float Scale = 1.7f;

        [TearDown]
        public void Reset()
        {
            JobCutscene.Release();
            JobVideo.Allow = false;
            JobVideo.ClearUrlOverride();
            JobVideo.DropMemory();
            TurfWar.Persist = false;
            MuggerOpening.AutoStart = false;
            Time.timeScale = 1f;
        }

        static string StandInPath()
        {
            var src = Path.Combine(Application.dataPath, "Tests/PlayMode/Fixtures/one-block-stand-in.bytes");
            var dst = Path.Combine(Application.temporaryCachePath, "job-stand-in.mp4");
            File.Copy(src, dst, true);
            return dst;
        }

        static List<MissionData> All()
        {
            var list = new List<MissionData>();
            var seen = new HashSet<int>();
            var runner = MissionRunner.Instance != null ? MissionRunner.Instance : Object.FindFirstObjectByType<MissionRunner>();
            if (runner != null && runner.mission != null && seen.Add(runner.mission.index)) list.Add(runner.mission);
            foreach (var m in JobBoard.Instance.missions) if (seen.Add(m.index)) list.Add(m);
            list.Sort((a, b) => a.index.CompareTo(b.index));
            return list;
        }

        static MissionData First(List<MissionData> all, string kind)
        {
            foreach (var m in all) if (m.kind == kind && !JobVideo.Excluded(m)) return m;
            return null;
        }

        static IEnumerator Load(bool withClip = true)
        {
            Time.timeScale = Scale;
            MuggerOpening.AutoStart = false;
            TurfWar.Persist = false;
            JobVideo.Allow = true;
            JobVideo.DropMemory();
            if (withClip) JobVideo.SetUrlOverride(StandInPath());
            else
            {
                var gone = Path.Combine(Application.temporaryCachePath, "no-such-job-clip.mp4");
                if (File.Exists(gone)) File.Delete(gone);
                JobVideo.SetUrlOverride(gone);
            }
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
        }

        static void ShowIntro(MissionData m)
        {
            var p = GameSession.Instance.player.transform;
            JobCutscene.Show(m, true, true, null, p.position + p.forward * 12f, null);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FirstMissionOfEachKindPlaysItsClipOnceAndOnlyOnce()
        {
            yield return Load();
            var s = GameSession.Instance;
            var player = s.player;
            var all = All();
            Assert.GreaterOrEqual(all.Count, 19);
            int playsAtStart = JobVideo.Plays;
            foreach (var kind in JobCutscene.Kinds)
            {
                var m = First(all, kind);
                Assert.IsNotNull(m, kind);
                if (JobCutscene.IsUncJob(m))
                {
                    int uncPlays = JobVideo.Plays, uncIntros = JobCutscene.Intros;
                    ShowIntro(m);
                    Assert.IsFalse(JobVideo.Blocking, m.title + ": Unc's jobs play no clip");
                    Assert.IsFalse(JobCutscene.Blocking, m.title + ": Unc's jobs play no intro");
                    Assert.AreEqual(uncPlays, JobVideo.Plays);
                    Assert.AreEqual(uncIntros, JobCutscene.Intros);
                    Assert.AreEqual(Scale, Time.timeScale, 0.001f, m.title);
                    yield return null;
                    continue;
                }
                Assert.IsFalse(JobVideo.IsSeen(kind), kind + " is new");
                int intros = JobCutscene.Intros, plays = JobVideo.Plays;
                ShowIntro(m);
                Assert.IsTrue(JobVideo.Blocking, kind + " plays its clip");
                Assert.AreEqual(kind, JobVideo.PlayingKind);
                Assert.IsTrue(JobCutscene.Blocking, "a clip counts as a cut scene for the rest of the game");
                Assert.AreEqual(intros, JobCutscene.Intros, kind + ": no in-engine intro under the clip");
                Assert.AreEqual(0f, Time.timeScale, 0.001f, "the town holds while the clip plays");
                Assert.IsFalse(player.inputEnabled);
                Assert.IsNotNull(GameObject.Find("Video Overlay UI"), "the full screen picture layer is up");
                JobVideo.NotifyEnded();
                Assert.IsFalse(JobVideo.Blocking, kind + " clip ended");
                Assert.AreEqual(plays + 1, JobVideo.Plays);
                Assert.IsTrue(JobVideo.IsSeen(kind));
                Assert.AreEqual(Scale, Time.timeScale, 0.001f, "the clock is back");
                Assert.IsTrue(player.inputEnabled, "the sticks are back");
                Assert.IsFalse(JobCutscene.Blocking);
                yield return null;
                Assert.IsNull(GameObject.Find("Video Overlay UI"), "the picture layer is gone");

                // the next intro of that kind (a later job, or the same one asked again) is the in-engine shot
                ShowIntro(m);
                Assert.IsFalse(JobVideo.Blocking, kind + " does not play twice");
                Assert.AreEqual(intros + 1, JobCutscene.Intros, kind + ": the in-engine intro plays");
                Assert.IsTrue(JobCutscene.IsIntro);
                JobCutscene.Instance.Skip();
                Assert.AreEqual(Scale, Time.timeScale, 0.001f);
                Assert.IsTrue(player.inputEnabled);
                yield return null;
            }
            Assert.AreEqual(playsAtStart + JobCutscene.Kinds.Length - 4, JobVideo.Plays, "every kind but Unc's four played exactly once");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ATapSkipsTheClipAndPutsEverythingBack()
        {
            yield return Load();
            var s = GameSession.Instance;
            var m = First(All(), "tail");
            ShowIntro(m);
            Assert.IsTrue(JobVideo.Blocking);
            JobVideo.NotifyAppPause(true);
            JobVideo.NotifyAppPause(false);
            Assert.IsTrue(JobVideo.Blocking, "backgrounding does not drop the clip");
            Time.timeScale = 0.2f;   // something else moved the clock: the clip puts the saved one back
            JobCutscene.Instance.Skip();   // the tap
            Assert.IsFalse(JobVideo.Blocking);
            Assert.IsTrue(JobVideo.IsSeen("tail"), "a skipped clip is seen");
            Assert.AreEqual(Scale, Time.timeScale, 0.001f);
            Assert.IsTrue(s.player.inputEnabled);
            Assert.IsFalse(JobCutscene.Blocking, "no in-engine shot follows a skip");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ARetryFromTheSeatDoesNotReplayTheClip()
        {
            yield return Load();
            var board = JobBoard.Instance;
            var m = First(All(), "chase");
            ShowIntro(m);
            JobVideo.NotifyEnded();
            Assert.IsTrue(JobVideo.IsSeen("chase"));
            // JobBoard's retry cleans up with Release and never calls Show for the intro again
            int plays = JobVideo.Plays, intros = JobCutscene.Intros;
            JobCutscene.Release();
            Assert.IsFalse(JobVideo.Blocking);
            Assert.AreEqual(plays, JobVideo.Plays);
            Assert.AreEqual(intros, JobCutscene.Intros);
            // and even if something asked for the intro again, the seen kind stays an in-engine shot
            ShowIntro(m);
            Assert.IsFalse(JobVideo.Blocking);
            Assert.AreEqual(plays, JobVideo.Plays);
            Assert.IsNotNull(board);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ExcludedMissionsKeepTheInEngineShotAndDoNotUseUpTheKind()
        {
            yield return Load();
            var all = All();
            Assert.AreEqual(5, JobVideo.NoClipIndexes.Length);
            foreach (var idx in JobVideo.NoClipIndexes)
            {
                MissionData m = null;
                foreach (var x in all) if (x.index == idx) m = x;
                Assert.IsNotNull(m, "mission #" + idx);
                int intros = JobCutscene.Intros, plays = JobVideo.Plays;
                ShowIntro(m);
                Assert.IsFalse(JobVideo.Blocking, m.title + " never plays a clip");
                Assert.AreEqual(plays, JobVideo.Plays);
                if (JobCutscene.IsUncJob(m))
                {
                    Assert.AreEqual(intros, JobCutscene.Intros, m.title + ": Unc's jobs play no intro");
                    Assert.IsFalse(JobCutscene.Blocking, m.title);
                    yield return null;
                    continue;
                }
                Assert.AreEqual(intros + 1, JobCutscene.Intros, m.title + " keeps the in-engine intro");
                Assert.IsTrue(JobCutscene.IsIntro);
                JobCutscene.Instance.Skip();
                Assert.IsFalse(JobVideo.IsSeen(m.kind), m.title + " does not mark " + m.kind + " seen");
                Assert.AreEqual(Scale, Time.timeScale, 0.001f);
                yield return null;
            }
            // Blue Notice (beat) and Dock Pickup (collect) went first; the first real beat and collect job still get theirs
            foreach (var kind in new[] { "beat", "collect", "deliver", "hit", "take" })
            {
                var m = First(all, kind);
                ShowIntro(m);
                if (JobCutscene.IsUncJob(m))
                {
                    Assert.IsFalse(JobVideo.Blocking, m.title + ": Unc's jobs play no clip");
                    Assert.IsFalse(JobCutscene.Blocking, m.title);
                    continue;
                }
                Assert.IsTrue(JobVideo.Blocking, kind + " clip still plays for its own first mission (" + m.title + ")");
                JobVideo.NotifyEnded();
                Assert.IsTrue(JobVideo.IsSeen(kind));
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AMissingFileFallsBackToTheInEngineIntro()
        {
            yield return Load(false);
            var s = GameSession.Instance;
            var m = First(All(), "race");
            int intros = JobCutscene.Intros, fallbacks = JobVideo.Fallbacks;
            ShowIntro(m);
            Assert.IsFalse(JobVideo.Blocking, "no file, no video");
            Assert.AreEqual(fallbacks + 1, JobVideo.Fallbacks);
            Assert.AreEqual(intros + 1, JobCutscene.Intros, "the in-engine intro plays instead");
            Assert.IsTrue(JobCutscene.IsIntro);
            Assert.IsFalse(JobVideo.IsSeen("race"), "a clip that never showed is not seen");
            JobCutscene.Instance.Skip();
            Assert.AreEqual(Scale, Time.timeScale, 0.001f);
            Assert.IsTrue(s.player.inputEnabled);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator APrepareFailureOrTimeoutFallsBackToo()
        {
            yield return Load();
            var s = GameSession.Instance;
            var all = All();
            foreach (var reason in new[] { "prepare failed", "prepare timed out" })
            {
                var kind = reason == "prepare failed" ? "own" : "escape";
                var m = First(all, kind);
                int intros = JobCutscene.Intros, fallbacks = JobVideo.Fallbacks;
                ShowIntro(m);
                Assert.IsTrue(JobVideo.Blocking, "the clip is tried first");
                Assert.AreEqual(0f, Time.timeScale, 0.001f);
                JobVideo.NotifyFailed(reason);
                Assert.IsFalse(JobVideo.Blocking);
                Assert.AreEqual(fallbacks + 1, JobVideo.Fallbacks);
                Assert.AreEqual(intros + 1, JobCutscene.Intros, reason + ": the in-engine intro starts");
                Assert.IsTrue(JobCutscene.IsIntro);
                Assert.IsFalse(JobVideo.IsSeen(kind));
                JobCutscene.Instance.Skip();
                Assert.AreEqual(Scale, Time.timeScale, 0.001f, "the clock is back after the fallback shot");
                Assert.IsTrue(s.player.inputEnabled);
                yield return null;
            }
            Assert.AreEqual(12f, VideoOverlay.PrepareTimeout, "the timeout the player build uses");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator OutroAndFailShotsNeverPlayAClip()
        {
            yield return Load();
            var m = First(All(), "fetch");
            var p = GameSession.Instance.player.transform;
            int outros = JobCutscene.Outros, fails = JobCutscene.FailShots;
            JobCutscene.Show(m, false, true, null, p.position + p.forward * 12f, null);
            Assert.IsFalse(JobVideo.Blocking);
            Assert.AreEqual(outros + 1, JobCutscene.Outros);
            JobCutscene.Instance.Skip();
            JobCutscene.Show(m, false, false, null, p.position + p.forward * 12f, null);
            Assert.IsFalse(JobVideo.Blocking);
            Assert.AreEqual(fails + 1, JobCutscene.FailShots);
            JobCutscene.Instance.Skip();
            Assert.IsFalse(JobVideo.IsSeen("fetch"));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ReleaseDropsAClipWithoutMarkingItSeen()
        {
            yield return Load();
            var m = First(All(), "defend");
            int intros = JobCutscene.Intros;
            ShowIntro(m);
            Assert.IsTrue(JobVideo.Blocking);
            JobCutscene.Release();
            Assert.IsFalse(JobVideo.Blocking);
            Assert.IsFalse(JobVideo.IsSeen("defend"));
            Assert.AreEqual(intros, JobCutscene.Intros, "no late in-engine shot after the job was cleaned up");
            Assert.AreEqual(Scale, Time.timeScale, 0.001f);
            Assert.IsTrue(GameSession.Instance.player.inputEnabled);
        }
    }
}
