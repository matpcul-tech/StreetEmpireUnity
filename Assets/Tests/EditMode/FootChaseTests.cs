// Foot chases: patrol suspects and cab fares who skip out.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class FootChaseTests
    {
        [Test]
        public void CatchUpThenHoldToFinish()
        {
            var c = new FootChase();
            c.Tick(1f, 10f, true);
            Assert.AreEqual(ChaseState.Running, c.State);
            c.Tick(0.1f, 1.5f, false);
            Assert.AreEqual(ChaseState.Down, c.Event);
            c.Tick(1f, 1f, false);
            Assert.AreEqual(ChaseState.Down, c.State, "has to hold");
            c.Tick(FootChase.HoldSeconds * 0.5f, 1f, true);
            c.Tick(1f, 5f, true);
            Assert.AreEqual(0f, c.Hold, "walking off starts over");
            c.Tick(FootChase.HoldSeconds + 0.1f, 1f, true);
            Assert.AreEqual(ChaseState.Done, c.Event);
        }

        [Test]
        public void FallBehindOrTakeTooLongAndHeIsGone()
        {
            var far = new FootChase();
            far.Tick(0.5f, FootChase.LoseMeters + 1f, false);
            Assert.AreEqual(ChaseState.Lost, far.State);
            var slow = new FootChase();
            for (int i = 0; i < 100 && slow.State == ChaseState.Running; i++) slow.Tick(1f, 20f, false);
            Assert.AreEqual(ChaseState.Lost, slow.State);
            Assert.LessOrEqual(slow.T, FootChase.GiveUpSeconds + 1f);
        }
    }
}
