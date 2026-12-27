using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class StepAwayTests
    {
        [Test]
        public void ThePushHeRunsUpWithDoesNotThrowHimOut()
        {
            var s = new StepAway(); s.Reset();
            for (int i = 0; i < 100; i++) Assert.IsFalse(s.Tick(0.05f, 1f, true), "still the same push");
            Assert.IsFalse(s.Tick(0.05f, 0f, true));
            bool left = false; for (int i = 0; i < 14; i++) left |= s.Tick(0.05f, 1f, true);
            Assert.IsTrue(left, "a new push steps away");
        }

        [Test]
        public void AShortNudgeOrWorkKeepsHimIn()
        {
            var s = new StepAway(); s.Reset(); s.Tick(0.05f, 0f, true);
            for (int i = 0; i < 6; i++) Assert.IsFalse(s.Tick(0.05f, 1f, true));
            Assert.IsFalse(s.Tick(0.05f, 0f, true));
            for (int i = 0; i < 40; i++) Assert.IsFalse(s.Tick(0.05f, 1f, false), "not while he works");
        }
    }
}
