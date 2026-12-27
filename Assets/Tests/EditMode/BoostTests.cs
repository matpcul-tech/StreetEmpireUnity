// The chop shop: boost orders for the mechanic, and the inside of the shop as a cinematic.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class BoostTests
    {
        [Test]
        public void TheShiftStartsWithAStealAndCrewsDropOnlyEveryFourth()
        {
            Assert.IsTrue(ChopRule.IsBoostOrder(0), "the first car he steals himself, none is waiting at the bay");
            Assert.IsTrue(ChopRule.IsBoostOrder(1));
            Assert.IsTrue(ChopRule.IsBoostOrder(2));
            Assert.IsFalse(ChopRule.IsBoostOrder(3), "every fourth an NPC crew drops one off");
            Assert.IsTrue(ChopRule.IsBoostOrder(4));
        }

        [Test]
        public void TheOrderPaysTheMechanicOnly()
        {
            Assert.AreEqual(JobPay.BoostOrderCash, JobPay.For(JobVerb.BoostOrder, 1).Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Mechanic, JobVerb.BoostOrder));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.BoostOrder));
        }

        [Test]
        public void ShopLinesAreTheMechanics()
        {
            foreach (var line in new[] { "Chop shop: boost the coupe near the Laundromat.", "Press Use to roll it into the shop.", "Hold USE to strip the hood." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.BusDriver, line), line);
            }
        }
    }
}
