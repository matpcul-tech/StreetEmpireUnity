// Trouble at the bus door: put him off, or the fight spills over.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class BusTroubleTests
    {
        [Test]
        public void StartsAtEveryFourthStopFromTheThird()
        {
            Assert.IsFalse(BusTrouble.Starts(0));
            Assert.IsFalse(BusTrouble.Starts(1));
            Assert.IsTrue(BusTrouble.Starts(2));
            Assert.IsFalse(BusTrouble.Starts(3));
            Assert.IsTrue(BusTrouble.Starts(6));
        }

        [Test]
        public void StopGetOutAndHoldToPutHimOff()
        {
            var t = new BusTrouble();
            t.Tick(1f, false, true, true);
            Assert.AreEqual(0f, t.Hold, "not while the bus is moving");
            t.Tick(1f, true, false, true);
            Assert.AreEqual(0f, t.Hold, "not from across the street");
            t.Tick(BusTrouble.HoldSeconds * 0.5f, true, true, true);
            t.Tick(0.1f, true, true, false);
            Assert.AreEqual(0f, t.Hold, "letting go starts over");
            t.Tick(BusTrouble.HoldSeconds + 0.05f, true, true, true);
            Assert.AreEqual(BusTrouble.Handled, t.Event);
            var pay = JobPay.For(JobVerb.BusTrouble, 1);
            Assert.AreEqual(JobPay.BusTroubleCash, pay.Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.BusDriver, JobVerb.BusTrouble));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.CabDriver, JobVerb.BusTrouble));
        }

        [Test]
        public void LeaveItAndItSpills()
        {
            var t = new BusTrouble();
            for (int i = 0; i < 30 && t.State == BusTrouble.Brewing; i++) t.Tick(1f, false, false, false);
            Assert.AreEqual(BusTrouble.Spilled, t.State);
            Assert.LessOrEqual(t.T, BusTrouble.FuseSeconds + 1f);
            t.Tick(1f, true, true, true);
            Assert.AreEqual(-1, t.Event, "over is over");
        }

        [Test]
        public void TroubleLinesAreTheDriversOnly()
        {
            foreach (var line in new[] { "Bus: get to the door. 12s", "Hold to put him off the bus.", "A rider is starting a fight at the door!" })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.BusDriver, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
