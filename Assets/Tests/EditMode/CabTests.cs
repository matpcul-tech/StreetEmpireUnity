// Cab fares from real places (docs/ROLES.md, step 7).
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class CabTests
    {
        [Test]
        public void CaseCallLinesStayWithThePolice()
        {
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, "Call: suspect at the Laundromat."));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Ems, "Call: suspect at the Laundromat."));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Swat, "Raid at the Barber Shop."));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, "Raid at the Barber Shop."));
        }

        [Test]
        public void MedicCallPromptsAreEmsOnly()
        {
            foreach (var line in new[] { "Call: someone took a bad fall at the Laundromat.", "Reach the patient at the Barber Shop.", "Waiting on the next call." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Ems, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.CabDriver, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }

        [Test]
        public void FarePromptsAreCabOnly()
        {
            foreach (var line in new[] { "Pick up the fare at the Barber Shop.", "Pick up the fare at the robbery scene.", "Drop them at the Laundromat. Meter $14", "Catch the fare.", "Hold to collect the fare." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.CabDriver, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
