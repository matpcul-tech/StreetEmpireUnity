// Ryde, the crew's rideshare side gig.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class RydeTests
    {
        [Test]
        public void ARydeAlwaysPaysUnderACab()
        {
            var best = JobPay.Ryde(1000, 99, false, false);
            Assert.AreEqual(JobPay.RydeBase + JobPay.RydeMaxTenths * JobPay.RydePerTenMeters + JobPay.RydeMaxTips * JobPay.RydeTipEach, best.Cash, "capped");
            Assert.Less(best.Cash, JobPay.Cab(JobPay.MaxMeterTenths, 0, false, false).Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Ryde));
        }

        [Test]
        public void TheServerRebuildsTheSamePay()
        {
            var line = JobPay.Ryde(17, 3, true, true);
            var again = JobPay.FromRequest(JobVerb.Ryde, line.Meter, line.Flags);
            Assert.AreEqual(line.Cash, again.Cash);
            Assert.AreEqual(line.Xp, again.Xp);
        }

        [Test]
        public void AQuietFarePaysHalfAndAStreakPaysMore()
        {
            int plain = JobPay.Ryde(20, 0, false, false).Cash;
            Assert.AreEqual(plain / 2, JobPay.Ryde(20, 0, true, false).Cash);
            Assert.AreEqual(plain + JobPay.RydeStreakCash, JobPay.Ryde(20, 0, false, true).Cash);
        }

        [Test]
        public void ARiderInAHurryTipsForClosePassesAndLeavesWhenLate()
        {
            var r = new RydeRide();
            r.Start(RydeMood.Hurry, false, 140f);
            Assert.AreEqual(140f / RydeRide.MetersPerSecondAllowed + RydeRide.SpareSeconds, r.Limit, 0.01f);
            r.Tick(5f, 50f, false, 2);
            Assert.AreEqual(2, r.Tips);
            Assert.AreEqual(RydeOutcome.Riding, r.Outcome);
            var paid = r.Drop(false);
            Assert.IsTrue(paid.Paid);
            Assert.AreEqual(2, paid.Flags & 255);
            r.Tick(r.Limit, 10f, false, 0);
            Assert.AreEqual(RydeOutcome.Late, r.Outcome);
            Assert.IsFalse(r.Drop(false).Paid, "late pays nothing");
        }

        [Test]
        public void ANervousRiderGetsOutAfterTwoKnocks()
        {
            var r = new RydeRide();
            r.Start(RydeMood.Calm, false, 100f);
            r.Tick(1f, 10f, true, 3);
            Assert.AreEqual(0, r.Tips, "only a rider in a hurry tips for close passes");
            Assert.AreEqual(RydeOutcome.Riding, r.Outcome);
            r.Tick(1f, 10f, true, 0);
            Assert.AreEqual(RydeOutcome.Shaken, r.Outcome);
        }

        [Test]
        public void RydePromptsAreCrewOnly()
        {
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, "Ryde: rider at the Barber Shop (in a hurry). Pull up."));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.CabDriver, "Ryde: drop at the Laundromat."));
        }
    }
}
