// The police story's chapters: every one can be finished with the jobs its unit does, in the right uniform.
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class BadgeFileTests
    {
        [Test]
        public void EveryChapterCanBeFinishedByItsOwnUnit()
        {
            foreach (var c in BadgeFile.Chapters)
            {
                Assert.That(c.Tasks.Length, Is.InRange(1, 2), c.Title + ": the save keeps two counts");
                int role = c.Rank == BadgeRank.Swat ? ShiftIds.Swat : ShiftIds.Investigator;
                foreach (var t in c.Tasks)
                {
                    Assert.Greater(t.Need, 0);
                    foreach (int v in t.Verbs) Assert.IsTrue(JobPay.RoleAllows(role, v), c.Title + ": " + t.Label + " verb " + v + " is not paid on this shift");
                }
                Assert.IsNotEmpty(c.Brief); Assert.IsNotEmpty(c.Done);
            }
        }

        [Test]
        public void TheStoryPlaysThroughToTheEnd()
        {
            var s = new BadgeSave();
            Assert.AreEqual("cop-rp-m-1", BadgeFile.Slug(s));
            int guard = 0;
            while (!BadgeFile.Finished(s) && guard++ < 200)
            {
                var c = BadgeFile.Now(s);
                for (int i = 0; i < c.Tasks.Length; i++)
                    while (s.Count(i) < c.Tasks[i].Need) BadgeFile.Note(s, c.Tasks[i].Verbs[0]);
                Assert.IsTrue(BadgeFile.Complete(s), c.Title);
                BadgeFile.Advance(s);
                Assert.AreEqual(0, s.C0 + s.C1, "a new chapter starts at nothing");
            }
            Assert.IsTrue(BadgeFile.Finished(s));
            Assert.AreEqual("", BadgeFile.Hud(s));
            Assert.AreEqual("det-m-1", BadgeFile.Slug(s), "he stays a detective");
            Assert.Greater(s.Solved, 3); Assert.Greater(s.Raids, 3); Assert.AreEqual(1, s.Rescued);
        }

        [Test]
        public void OnlyTheChaptersOwnWorkCounts()
        {
            var s = new BadgeSave();
            Assert.IsFalse(BadgeFile.Note(s, JobVerb.Secure));
            Assert.AreEqual(0, s.C0);
            Assert.IsTrue(BadgeFile.Wants(s, JobVerb.Ticket));
            Assert.IsFalse(BadgeFile.Note(s, JobVerb.Ticket));
            Assert.IsTrue(BadgeFile.Note(s, JobVerb.Warning), "the second good call finishes it");
            Assert.IsFalse(BadgeFile.Note(s, JobVerb.Warning), "and it finishes once");
            Assert.AreEqual(2, s.C0);
            Assert.IsFalse(BadgeFile.Wants(s, JobVerb.Ticket));
        }

        [Test]
        public void HerOfficerHasHerOwnBodies()
        {
            var s = new BadgeSave { Female = true };
            for (int i = 0; i <= BadgeFile.Chapters.Length; i++)
            {
                s.Chapter = i;
                StringAssert.Contains("-f-1", BadgeFile.Slug(s));
                Assert.IsTrue(RoleLineup.All.Contains(BadgeFile.Slug(s)), BadgeFile.Slug(s));
                Assert.IsTrue(CastBoard.TryGet(BadgeFile.Slug(s), out var slot) && slot.Playable, BadgeFile.Slug(s) + " can be played");
            }
        }
    }
}
