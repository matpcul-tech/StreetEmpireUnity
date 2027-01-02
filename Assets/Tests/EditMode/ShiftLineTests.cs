// Each job sees its own lines. "Reach the scene at the bodega" was taken for a detective's and hidden from EMS.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class ShiftLineTests
    {
        [TestCase(ShiftIds.Ems, "Reach the scene at the Bodega.")]
        [TestCase(ShiftIds.Investigator, "Hold to bag the stash.")]
        [TestCase(ShiftIds.BusDriver, "Get in your bus.")]
        [TestCase(ShiftIds.BusDriver, "Drive to the stop at the Laundromat.")]
        [TestCase(ShiftIds.CabDriver, "Get in your cab.")]
        public void ALineOfHisOwnJobShows(int role, string line) => Assert.IsTrue(ShiftGate.Allows(role, line), line);

        [TestCase(ShiftIds.CabDriver, "Get in your bus.")]
        [TestCase(ShiftIds.Ems, "Hold to cuff.")]
        [TestCase(ShiftIds.Investigator, "Get in your cab.")]
        public void AnotherJobsDoesNot(int role, string line) => Assert.IsFalse(ShiftGate.Allows(role, line), line);
    }
}
