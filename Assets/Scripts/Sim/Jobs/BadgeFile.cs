// The police story, chapter by chapter: patrol, detective, SWAT. Each chapter is the work those shifts already do
// (stops, calls, scenes, the interview, raids) with a reason for it and a count to reach. No Unity types.
namespace StreetEmpire.Sim.Jobs
{
    public static class BadgeRank
    {
        public const int Patrol = 0, Detective = 1, Swat = 2;
        public static string Name(int rank) => rank == Swat ? "SWAT" : rank == Detective ? "DETECTIVE" : "PATROL";
    }

    public sealed class BadgeTask
    {
        public readonly string Label;
        public readonly int Need;
        /// <summary>Any of these jobs counts toward it.</summary>
        public readonly int[] Verbs;
        public BadgeTask(string label, int need, params int[] verbs) { Label = label; Need = need; Verbs = verbs; }
        public bool Takes(int verb) { foreach (int v in Verbs) if (v == verb) return true; return false; }
    }

    public sealed class BadgeChapter
    {
        public string Title;
        public int Rank;
        public string[] Brief;
        public string[] Done;
        public BadgeTask[] Tasks;
    }

    /// <summary>How far along a player is. Plain fields, so it saves as JSON.</summary>
    [System.Serializable]
    public sealed class BadgeSave
    {
        public int Chapter;
        public int C0, C1;
        public bool Female;
        /// <summary>The ending has been shown.</summary>
        public bool Ended;
        public int Stops, Arrests, Solved, Raids, Rescued;

        public int Count(int task) => task == 0 ? C0 : C1;
        public void Set(int task, int n) { if (task == 0) C0 = n; else C1 = n; }
    }

    public static class BadgeFile
    {
        public const string Captain = "Captain Hale";

        public static readonly BadgeChapter[] Chapters =
        {
            new BadgeChapter
            {
                Title = "FIRST SHIFT", Rank = BadgeRank.Patrol,
                Brief = new[] { "\"New badge. Old streets. Go let them see your face.\"", "\"Run the plate before you open your mouth. Then make the right call.\"" },
                Tasks = new[] { new BadgeTask("Make the right call at a stop", 2, JobVerb.Warning, JobVerb.Ticket, JobVerb.Arrest) },
                Done = new[] { "\"Two good calls. You listen first. That is rarer than you think.\"" },
            },
            new BadgeChapter
            {
                Title = "FIRST ON SCENE", Rank = BadgeRank.Patrol,
                Brief = new[] { "\"The radio is lighting up tonight.\"", "\"Whoever gets there first decides how it goes. Be first.\"" },
                Tasks = new[] { new BadgeTask("Secure a scene", 2, JobVerb.Secure), new BadgeTask("Make an arrest", 1, JobVerb.Arrest) },
                Done = new[] { "\"Cars gone, cars stripped. Somebody is collecting them.\"", "\"Turn in the uniform. I need you asking questions.\"" },
            },
            new BadgeChapter
            {
                Title = "PLAIN CLOTHES", Rank = BadgeRank.Detective,
                Brief = new[] { "\"You are a detective now. Nobody waves at you anymore.\"", "\"Bag everything, hear everyone, then name the crew.\"" },
                Tasks = new[] { new BadgeTask("Work the evidence", 4, JobVerb.Clue), new BadgeTask("Close a case", 1, JobVerb.Solved) },
                Done = new[] { "\"That one will stand up in court. Do it again before they notice.\"" },
            },
            new BadgeChapter
            {
                Title = "THE PATTERN", Rank = BadgeRank.Detective,
                Brief = new[] { "\"Different crews, same kind of scene. They are all selling to one man.\"", "\"Close two more and the line will draw itself.\"" },
                Tasks = new[] { new BadgeTask("Close a case", 2, JobVerb.Solved) },
                Done = new[] { "\"Every line ends at a locked door.\"", "\"So we open the door.\"" },
            },
            new BadgeChapter
            {
                Title = "OPEN THE DOOR", Rank = BadgeRank.Swat,
                Brief = new[] { "\"You built the case, so you go in with the team.\"", "\"Charge, cover, cuffs. Everybody goes home tonight, theirs included.\"" },
                Tasks = new[] { new BadgeTask("Serve the warrant", 1, JobVerb.Raid) },
                Done = new[] { "\"Clean. And there is a second address on the table in there.\"" },
            },
            new BadgeChapter
            {
                Title = "SOMEBODY INSIDE", Rank = BadgeRank.Swat,
                Brief = new[] { "\"They are holding a witness at the next one.\"", "\"The clock starts when the door goes. Get them out first.\"" },
                Tasks = new[] { new BadgeTask("Get the hostage out", 1, JobVerb.Rescue), new BadgeTask("Clear the spot", 1, JobVerb.Raid) },
                Done = new[] { "\"Your witness is safe, and wants to talk.\"", "\"Get your coat back on.\"" },
            },
            new BadgeChapter
            {
                Title = "THE NAME", Rank = BadgeRank.Detective,
                Brief = new[] { "\"We have a face. Now I need a name that holds up.\"", "\"One more scene. Take your time with it.\"" },
                Tasks = new[] { new BadgeTask("Work the evidence", 3, JobVerb.Clue), new BadgeTask("Close the case", 1, JobVerb.Solved) },
                Done = new[] { "\"That is him.\"", "\"Two doors left in this town. Both tonight.\"" },
            },
            new BadgeChapter
            {
                Title = "LAST DOOR", Rank = BadgeRank.Swat,
                Brief = new[] { "\"Two spots, one night. When they are shut, the cars stop moving.\"", "\"I will have the coffee on.\"" },
                Tasks = new[] { new BadgeTask("Shut down a spot", 2, JobVerb.Raid) },
                Done = new[] { "\"That is all of them.\"", "\"Go home. You earned a quiet morning.\"" },
            },
        };

        public static bool Finished(BadgeSave s) => s.Chapter >= Chapters.Length;
        public static BadgeChapter Now(BadgeSave s) => Finished(s) ? null : Chapters[s.Chapter < 0 ? 0 : s.Chapter];

        /// <summary>The body for the chapter: the patrol uniform, the coat, the vest. After the story he stays a detective.</summary>
        public static string Slug(BadgeSave s)
        {
            var c = Now(s);
            string who = s.Female ? "f" : "m";
            int rank = c == null ? BadgeRank.Detective : c.Rank;
            return (rank == BadgeRank.Patrol ? "cop-rp-" : rank == BadgeRank.Swat ? "swat-" : "det-") + who + "-1";
        }

        /// <summary>A job was paid. True when it finished the chapter.</summary>
        public static bool Note(BadgeSave s, int verb)
        {
            if (verb == JobVerb.Arrest) s.Arrests++;
            else if (verb == JobVerb.Solved) s.Solved++;
            else if (verb == JobVerb.Raid) s.Raids++;
            else if (verb == JobVerb.Rescue) s.Rescued++;
            if (verb == JobVerb.Warning || verb == JobVerb.Ticket) s.Stops++;
            var c = Now(s);
            if (c == null || Complete(s)) return false;
            bool moved = false;
            for (int i = 0; i < c.Tasks.Length; i++)
                if (c.Tasks[i].Takes(verb) && s.Count(i) < c.Tasks[i].Need) { s.Set(i, s.Count(i) + 1); moved = true; }
            return moved && Complete(s);
        }

        public static bool Complete(BadgeSave s)
        {
            var c = Now(s);
            if (c == null) return false;
            for (int i = 0; i < c.Tasks.Length; i++) if (s.Count(i) < c.Tasks[i].Need) return false;
            return true;
        }

        /// <summary>The chapter still needs this kind of job.</summary>
        public static bool Wants(BadgeSave s, int verb)
        {
            var c = Now(s);
            if (c == null) return false;
            for (int i = 0; i < c.Tasks.Length; i++) if (c.Tasks[i].Takes(verb) && s.Count(i) < c.Tasks[i].Need) return true;
            return false;
        }

        public static void Advance(BadgeSave s)
        {
            if (Finished(s)) return;
            s.Chapter++;
            s.C0 = s.C1 = 0;
        }

        public static string Hud(BadgeSave s)
        {
            var c = Now(s);
            if (c == null) return "";
            string text = "CHAPTER " + (s.Chapter + 1) + " OF " + Chapters.Length + "   " + c.Title;
            for (int i = 0; i < c.Tasks.Length; i++) text += "\n" + c.Tasks[i].Label + "  " + s.Count(i) + "/" + c.Tasks[i].Need;
            return text;
        }
    }
}
