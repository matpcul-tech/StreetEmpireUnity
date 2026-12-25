// The detective names the crew at the end of a worked scene.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class AccusationTests
    {
        static void TapOn(Accusation a, int crew)
        {
            for (int i = 0; i < 100 && a.Showing != crew; i++) a.Tick(0.1f, false);
            Assert.AreEqual(crew, a.Showing);
            a.Tick(0f, true);
        }

        [Test]
        public void NameTheRightCrew()
        {
            var a = new Accusation("Blue");
            TapOn(a, a.Truth);
            Assert.AreEqual(Accusation.Right, a.Event);
            Assert.IsTrue(a.Good);
            Assert.AreEqual(JobPay.SolvedCash, JobPay.For(JobVerb.Solved, 1).Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Solved));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Solved));
        }

        [Test]
        public void TheWrongCrewGoesCold()
        {
            var a = new Accusation("Gold");
            TapOn(a, (a.Truth + 1) % SceneSetup.Crews.Length);
            Assert.AreEqual(Accusation.Wrong, a.Event);
            Assert.IsFalse(a.Good);
            a.Tick(1f, true);
            Assert.AreEqual(-1, a.Event, "once");
        }

        [Test]
        public void OnePieceOfEvidenceNamesTheCrew()
        {
            for (int kind = 1; kind <= 4; kind++)
                for (int seed = 0; seed < 10; seed++)
                {
                    var s = SceneSetup.For(kind, seed);
                    int tags = 0;
                    foreach (var it in s.Items)
                        if (it.Type == SceneItemType.Evidence && !string.IsNullOrEmpty(it.Line)) { tags++; StringAssert.Contains(s.Crew, it.Line); }
                    Assert.AreEqual(1, tags, "kind " + kind + " seed " + seed);
                }
        }

        [Test]
        public void DetectiveLinesStayWithThePolice()
        {
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, "Detective: name the crew. Tap on Red."));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, "Detective: name the crew. Tap on Red."));
        }
    }
}
