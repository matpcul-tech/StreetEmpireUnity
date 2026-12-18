// The incident board and the scenes it stages (docs/ROLES.md, step 1).
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class IncidentTests
    {
        [Test]
        public void AFightCallsTheDetectiveSwatAndEms()
        {
            var board = new IncidentBoard();
            var inc = board.Report(IncidentKind.Fight, 10f, 10f, 0f, true, 7);
            Assert.IsTrue(inc.OpenFor(ShiftIds.Investigator));
            Assert.IsTrue(inc.OpenFor(ShiftIds.Swat));
            Assert.IsTrue(inc.OpenFor(ShiftIds.Ems));
            Assert.IsFalse(inc.OpenFor(ShiftIds.Mechanic));
            Assert.IsFalse(inc.OpenFor(ShiftIds.BusDriver));
        }

        [Test]
        public void ACrashCallsTheMechanic()
        {
            var board = new IncidentBoard();
            var inc = board.Report(IncidentKind.Crash, 0f, 0f, 0f, false, 3);
            Assert.IsTrue(inc.OpenFor(ShiftIds.Mechanic));
            Assert.IsFalse(inc.OpenFor(ShiftIds.Ems), "nobody hurt, no ambulance");
        }

        [Test]
        public void PunchesInOneFightAreOneIncident()
        {
            var board = new IncidentBoard();
            var a = board.Report(IncidentKind.Fight, 0f, 0f, 0f, false, 1);
            var b = board.Report(IncidentKind.Fight, 4f, 3f, 5f, true, 2);
            Assert.AreSame(a, b);
            Assert.AreEqual(1, board.All.Count);
            Assert.IsTrue(a.OpenFor(ShiftIds.Ems), "someone went down later in the same fight");
            var far = board.Report(IncidentKind.Fight, 60f, 0f, 6f, false, 3);
            Assert.AreNotSame(a, far);
            var late = board.Report(IncidentKind.Fight, 0f, 0f, 5f + IncidentBoard.MergeSeconds + 1f, false, 4);
            Assert.AreNotSame(a, late);
        }

        [Test]
        public void NearestSkipsClosedAndOldIncidents()
        {
            var board = new IncidentBoard();
            var near = board.Report(IncidentKind.Robbery, 5f, 0f, 0f, false, 1);
            var far = board.Report(IncidentKind.StolenCar, 50f, 0f, 0f, false, 2);
            Assert.AreSame(near, board.Nearest(ShiftIds.Investigator, 0f, 0f, 1f, 200f));
            Assert.IsNull(board.Nearest(ShiftIds.Swat, 0f, 0f, 1f, 200f), "SWAT waits for a worked scene");
            board.Close(near, ShiftIds.Investigator);
            near.Worked = true;
            Assert.IsFalse(near.OpenFor(ShiftIds.Investigator));
            Assert.AreSame(near, board.Nearest(ShiftIds.Swat, 0f, 0f, 1f, 200f), "the worked scene is SWAT's warrant");
            board.Close(near, ShiftIds.Swat);
            Assert.AreEqual(1, board.All.Count, "served and worked: gone");
            Assert.AreSame(far, board.Nearest(ShiftIds.Investigator, 0f, 0f, 1f, 200f));
            Assert.IsNull(board.Nearest(ShiftIds.Investigator, 0f, 0f, 1f, 20f), "out of range");
            Assert.IsNull(board.Nearest(ShiftIds.Investigator, 0f, 0f, IncidentBoard.Life + 1f, 200f), "too old");
        }

        [Test]
        public void TheBoardKeepsTheNewest()
        {
            var board = new IncidentBoard();
            for (int i = 0; i < IncidentBoard.Capacity + 3; i++) board.Report(IncidentKind.Crash, i * 100f, 0f, 0f, false, i);
            Assert.AreEqual(IncidentBoard.Capacity, board.All.Count);
            Assert.AreEqual((IncidentBoard.Capacity + 2) * 100f, board.All[board.All.Count - 1].X);
        }

        [Test]
        public void TheRoomFindsAnIncidentByKindAndPlace()
        {
            var board = new IncidentBoard();
            var crash = board.Report(IncidentKind.Crash, 10f, 10f, 0f, false, 5);
            board.Report(IncidentKind.Fight, 10f, 10f, 0f, false, 6);
            Assert.AreSame(crash, board.Find(IncidentKind.Crash, 14f, 12f));
            Assert.IsNull(board.Find(IncidentKind.Crash, 60f, 10f), "too far");
            Assert.IsNull(board.Find(IncidentKind.Robbery, 10f, 10f), "wrong kind");
        }

        [Test]
        public void ThePhoneTakesTheRoomList()
        {
            var phone = new IncidentBoard();
            phone.Report(IncidentKind.Fight, 0f, 0f, 0f, false, 1);
            var room = new System.Collections.Generic.List<Incident>
            {
                new Incident { Id = 7, Kind = IncidentKind.Crash, X = 30f, Z = 0f, Seed = 99, Open = IncidentKind.Calls(IncidentKind.Crash, false), Secured = true },
            };
            phone.Replace(room);
            Assert.AreEqual(1, phone.All.Count);
            Assert.AreEqual(99, phone.All[0].Seed, "same seed, same scene on every phone");
            Assert.IsTrue(phone.All[0].Secured);
            Assert.AreSame(phone.All[0], phone.Nearest(ShiftIds.Mechanic, 0f, 0f, 1f, 100f));
        }

        [Test]
        public void EveryKindStagesEvidenceWitnessesAndAVictimLine()
        {
            int[] kinds = { IncidentKind.Fight, IncidentKind.Robbery, IncidentKind.StolenCar, IncidentKind.Crash };
            foreach (int kind in kinds)
                for (int seed = 1; seed < 40; seed++)
                {
                    var s = SceneSetup.For(kind, seed);
                    Assert.AreEqual(3, s.Count(SceneItemType.Evidence), "kind " + kind);
                    int w = s.Count(SceneItemType.Witness);
                    Assert.IsTrue(w == 2 || w == 3, "kind " + kind + " witnesses " + w);
                    Assert.IsFalse(string.IsNullOrEmpty(s.VictimLine));
                    Assert.Contains(s.Crew, SceneSetup.Crews);
                    int agree = 0;
                    foreach (var it in s.Items)
                    {
                        float r = (float)System.Math.Sqrt(it.Dx * it.Dx + it.Dz * it.Dz);
                        if (it.Type == SceneItemType.Evidence) Assert.Less(r, SceneSetup.TapeRadius - 1f, "evidence inside the tape");
                        else
                        {
                            Assert.Greater(r, SceneSetup.TapeRadius, "witnesses outside the tape");
                            if (it.Line.Contains(s.Crew)) agree++;
                        }
                    }
                    Assert.GreaterOrEqual(agree, 2, "most witnesses name the same crew");
                }
        }

        [Test]
        public void TheSameIncidentStagesTheSameScene()
        {
            var a = SceneSetup.For(IncidentKind.Robbery, 1234);
            var b = SceneSetup.For(IncidentKind.Robbery, 1234);
            Assert.AreEqual(a.Crew, b.Crew);
            Assert.AreEqual(a.Items.Length, b.Items.Length);
            for (int i = 0; i < a.Items.Length; i++) { Assert.AreEqual(a.Items[i].Dx, b.Items[i].Dx); Assert.AreEqual(a.Items[i].Line, b.Items[i].Line); }
        }

        [Test]
        public void EachItemPaysAClueAndTheSceneEnds()
        {
            var work = new SceneWork(SceneSetup.For(IncidentKind.StolenCar, 9));
            int paid = 0;
            Assert.IsFalse(work.Tick(1f, 0, false).Paid, "not holding");
            Assert.IsFalse(work.Tick(0.5f, 0, true).Paid, "not long enough");
            for (int i = 0; i < work.Done.Length; i++)
            {
                var pay = work.Tick(2f, i, true);
                Assert.IsTrue(pay.Paid, "item " + i);
                Assert.AreEqual(JobVerb.Clue, pay.Verb);
                Assert.AreEqual(i, work.Finished);
                paid++;
                Assert.IsFalse(work.Tick(2f, i, true).Paid, "done items do not pay twice");
            }
            Assert.AreEqual(work.Done.Length, paid);
            Assert.IsTrue(work.Complete);
        }

        [Test]
        public void SwatGoesStraightToTheRaid()
        {
            var c = new CaseWork(); c.OpenWarrant();
            Assert.AreEqual(5, c.Phase);
            c.Arrive();
            Assert.AreEqual(JobVerb.Raid, c.RaidDone().Verb);
        }

        [Test]
        public void AWorkedSceneSendsSwatToTheRaid()
        {
            var swat = new CaseWork(); swat.OpenScene(); swat.Arrive();
            Assert.AreEqual(4, swat.Phase);
            swat.SceneDone(true);
            Assert.AreEqual(5, swat.Phase);
            var det = new CaseWork(); det.OpenScene(); det.Arrive();
            det.SceneDone(false);
            Assert.AreEqual(0, det.Phase);
        }

        [Test]
        public void ScenePromptsShowOnlyOnCaseShifts()
        {
            string[] lines = { "Walk to the scene: robbery.", "Work the scene. 4 left.", "Hold to bag the broken glass.", "Hold to hear the witness." };
            foreach (var line in lines)
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Swat, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Mechanic, line), line);
            }
        }
    }
}
