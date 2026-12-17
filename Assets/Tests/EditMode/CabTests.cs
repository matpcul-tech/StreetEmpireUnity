// Cab fares from real places (docs/ROLES.md, step 7).
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class CabTests
    {
        [Test]
        public void FarePromptsAreCabOnly()
        {
            foreach (var line in new[] { "Pick up the fare at the Barber Shop.", "Pick up the fare at the robbery scene.", "Drop them at the Laundromat. Meter $14" })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.CabDriver, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
