// Street races, a crew side gig.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class StreetRaceTests
    {
        static StreetRace Going(float straight = 400f)
        {
            var r = new StreetRace(straight);
            r.Tick(0.1f, true, 10f, false);
            Assert.AreEqual(RaceState.Offered, r.State, "stop at the line first");
            r.Tick(0.1f, true, 0f, false);
            Assert.AreEqual(RaceState.Countdown, r.State);
            for (int i = 0; i < 40 && r.State == RaceState.Countdown; i++) r.Tick(0.1f, true, 0f, false);
            Assert.AreEqual(RaceState.Racing, r.State);
            return r;
        }

        [Test]
        public void HitEveryCheckpointUnderTheirTime()
        {
            var r = Going();
            Assert.AreEqual(400f / StreetRace.RivalSpeed + StreetRace.Slack, r.Target, 0.01f);
            for (int i = 0; i < StreetRace.Checkpoints; i++) { r.Tick(3f, false, 20f, false); r.Tick(0.1f, false, 20f, true); }
            Assert.AreEqual(RaceState.Won, r.State);
            Assert.AreEqual(JobPay.RaceWinCash, r.Pay().Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.RaceWin));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Swat, JobVerb.RaceWin));
        }

        [Test]
        public void TooSlowLoses()
        {
            var r = Going(150f);
            for (int i = 0; i < 100 && !r.Done; i++) r.Tick(1f, false, 10f, false);
            Assert.AreEqual(RaceState.Lost, r.State);
            Assert.IsFalse(r.Pay().Paid);
        }

        [Test]
        public void RaceLinesAreTheCrews()
        {
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, "Race: checkpoint 2/4 at the Laundromat. 31s"));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.CabDriver, "Race: checkpoint 2/4 at the Laundromat. 31s"));
        }
    }
}
