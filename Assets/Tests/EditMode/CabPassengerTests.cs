// Cab passengers with moods, errands and a driver rating.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class CabPassengerTests
    {
        static CabFare Riding(int mood, float straight = 140f)
        {
            var c = new CabFare();
            c.Begin();
            c.SetMood(mood, straight);
            c.ArrivePickup();
            return c;
        }

        [Test]
        public void HurryTipNeedsTheClock()
        {
            var quick = Riding(CabMood.Hurry);
            Assert.AreEqual(140f / 7f + 15f, quick.Limit, 0.01f);
            quick.Drive(20f, 150f, false);
            Assert.IsFalse(quick.Late);
            Assert.AreEqual(JobVerb.CabTip, quick.ArriveDrop().Also, "on time: tip");
            var slow = Riding(CabMood.Hurry);
            slow.Drive(60f, 150f, false);
            Assert.IsTrue(slow.Late);
            Assert.AreNotEqual(JobVerb.CabTip, slow.ArriveDrop().Also, "late: no tip");
        }

        [Test]
        public void ErrandStopComesFirst()
        {
            var c = Riding(CabMood.Errand);
            Assert.IsTrue(c.StopPending);
            c.Drive(10f, 80f, false);
            Assert.IsFalse(c.ArriveDrop().Paid, "not before the stop");
            Assert.AreEqual(2, c.Phase, "still riding");
            Assert.IsFalse(c.WaitAtStop(1f));
            Assert.IsTrue(c.WaitAtStop(CabFare.StopSeconds));
            Assert.IsFalse(c.StopPending);
            c.Drive(10f, 80f, false);
            Assert.IsTrue(c.ArriveDrop().Paid);
        }

        [Test]
        public void StarsAndRating()
        {
            Assert.AreEqual(5, CabRating.Stars(CabMood.Normal, 0, false));
            Assert.AreEqual(4, CabRating.Stars(CabMood.Normal, 1, false));
            Assert.AreEqual(3, CabRating.Stars(CabMood.Calm, 1, false), "a calm rider takes a bump hard");
            Assert.AreEqual(3, CabRating.Stars(CabMood.Hurry, 0, true), "late");
            Assert.AreEqual(1, CabRating.Stars(CabMood.Calm, 5, true), "never under one");
            Assert.AreEqual(5f, CabRating.Average(0, 0));
            Assert.IsFalse(CabRating.Slow(6, 2), "too few rides to judge");
            Assert.IsTrue(CabRating.Slow(9, 3), "3.0 over three rides");
            Assert.IsTrue(CabRating.Premium(25, 5));
            Assert.IsFalse(CabRating.Premium(23, 5));
        }

        [Test]
        public void CabLinesAreTheDriversOnly()
        {
            foreach (var line in new[] { "Cab: swing by the Laundromat first. Meter $9", "Dispatch is slow for your rating. Next fare soon.", "Fare paid. 4 stars. Your rating 4.6." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.CabDriver, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
