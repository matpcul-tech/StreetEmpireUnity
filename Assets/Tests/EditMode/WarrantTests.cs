// Warrants (docs/ROLES.md, step 4): a worked scene names a crew, SWAT raids that crew's spot.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class WarrantTests
    {
        [Test]
        public void EveryWitnessColorIsATurfCrew()
        {
            foreach (var c in SceneSetup.Crews) Assert.IsNotEmpty(SceneSetup.TurfId(c), c);
            Assert.AreEqual("reds", SceneSetup.TurfId("Red"));
            Assert.AreEqual("blues", SceneSetup.TurfId("Blue"));
            Assert.AreEqual("golds", SceneSetup.TurfId("Gold"));
            Assert.AreEqual("", SceneSetup.TurfId("Purple"));
        }

        [Test]
        public void TheRaidPaysOnceEveryoneIsCuffed()
        {
            var c = new CaseWork(); c.OpenScene(); c.Arrive(); c.SceneDone(true);
            Assert.AreEqual(5, c.Phase);
            Assert.IsFalse(c.RaidDone().Paid, "not there yet");
            c.Arrive();
            Assert.AreEqual(6, c.Phase);
            var pay = c.RaidDone();
            Assert.AreEqual(JobVerb.Raid, pay.Verb);
            Assert.AreEqual(0, c.Phase);
            Assert.IsFalse(c.RaidDone().Paid, "once");
        }

        [Test]
        public void RaidPromptsAreSwatOnly()
        {
            foreach (var line in new[] { "Raid the Red Kings spot.", "Take them down. 2 left." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Swat, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
