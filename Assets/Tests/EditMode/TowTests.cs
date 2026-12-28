// Tow calls for the mechanic.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class TowTests
    {
        [Test]
        public void EveryOtherJobAfterTheFirstRepair()
        {
            Assert.IsFalse(TowJob.IsTowCall(0), "the first job is always a wreck close by");
            Assert.IsTrue(TowJob.IsTowCall(1));
            Assert.IsFalse(TowJob.IsTowCall(2));
            Assert.IsTrue(TowJob.IsTowCall(3));
        }

        [Test]
        public void HoldBesideTheCarToHookIt()
        {
            var t = new TowJob();
            t.Hook(1f, false, true);
            Assert.AreEqual(0f, t.Hold, "not from a distance");
            t.Hook(0.5f, true, true);
            t.Hook(0.1f, true, false);
            Assert.AreEqual(0.5f, t.Hold, 1e-4f, "letting go keeps the work done so far");
            t.Hook(TowJob.HookSeconds - 0.45f, true, true);
            Assert.AreEqual(TowState.Hooked, t.Event);
            Assert.AreEqual(TowState.Hooked, t.State);
        }

        [Test]
        public void TheTowPaysByDistanceOnce()
        {
            var t = new TowJob();
            Assert.IsFalse(t.Drop(100f).Paid, "nothing until it is hooked");
            t.State = TowState.Hooked;
            var near = new TowJob { State = TowState.Hooked }.Drop(60f);
            var far = t.Drop(250f);
            Assert.Greater(far.Cash, near.Cash);
            Assert.AreEqual(JobPay.TowBase + 25 * JobPay.TowPerTenMeters, far.Cash);
            Assert.IsFalse(t.Drop(250f).Paid, "once");
            var capped = new TowJob { State = TowState.Hooked }.Drop(9999f);
            Assert.AreEqual(JobPay.TowBase + JobPay.TowMaxTenths * JobPay.TowPerTenMeters, capped.Cash);
            Assert.AreEqual(far.Cash, JobPay.FromRequest(JobVerb.Tow, far.Meter, far.Flags).Cash, "the server pays the same");
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Mechanic, JobVerb.Tow));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.CabDriver, JobVerb.Tow));
        }

        [Test]
        public void TowLinesAreTheMechanicsOnly()
        {
            foreach (var line in new[] { "Mechanic: tow call at the Laundromat.", "Hold to hook it up.", "Dropped in the bay. Tow paid $45. Now fix it." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
