// A shift must not be offered another shift's prompts.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.UI;

namespace StreetEmpire.Tests
{
    public class ShiftGateTests
    {
        [Test]
        public void EachRoleRejectsForeignPrompts()
        {
            const string hire = "USE  Hire a guard ($100)";
            const string arm = "USE  Arm guards ($80)";
            const string talk = "Talk to Unc: Corner Collection, $200";
            const string dice = "USE  Shoot dice ($20)   Pot $40";
            const string stash = "Collected $40 from the stash.";
            const string cuff = "Hold to cuff.";
            const string clue = "Hold to collect a clue.  4s";
            const string raid = "Hold to raid the block.";
            const string bus = "Waiting at the stop.";
            const string cab = "Drop the fare. Meter $18";
            const string ems = "Hold to revive.";
            const string wrench = "Hold to repair.";
            const string walk = "Walk to the marker.";

            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, hire));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, arm));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, talk));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, dice));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, cuff));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, raid));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, bus));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, cab));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, ems));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, wrench));

            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, hire), "detective hire");
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, arm), "detective arm");
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, talk), "detective unc");
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, dice), "detective dice");
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, stash), "detective stash");
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, cuff));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, clue));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, walk));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, raid));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, bus));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, cab));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, ems));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, wrench));

            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Swat, cuff));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Swat, raid));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Swat, hire));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Swat, talk));

            Assert.IsTrue(ShiftGate.Allows(ShiftIds.BusDriver, bus));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.BusDriver, hire));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.BusDriver, cuff));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.BusDriver, cab));

            Assert.IsTrue(ShiftGate.Allows(ShiftIds.CabDriver, cab));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.CabDriver, hire));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.CabDriver, bus));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.CabDriver, ems));

            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Ems, ems));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Ems, hire));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Ems, wrench));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Ems, cuff));

            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, wrench));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Mechanic, hire));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Mechanic, ems));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Mechanic, talk));
        }

        [Test]
        public void ShiftListSitsBelowTheJobLine()
        {
            Assert.LessOrEqual(GameHud.DailyY, GameHud.ObjectiveY - GameHud.ObjectiveH);
            Assert.LessOrEqual(GameHud.OnboardingY, GameHud.DailyY - GameHud.DailyH);
        }
    }
}
