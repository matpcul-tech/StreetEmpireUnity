// The contest build has no fistfights. One switch: On, and nobody in the city throws a punch. A rival comes up, you
// stand your ground next to him, and after a moment he backs down and walks off. His crew, his block and the job all
// hear the same thing they heard when he was knocked out (Health.GiveUp raises KnockedOut), so turf, raids and jobs
// run on the same rules. Officers arrest by staying on you, cars never knock anybody down, and the pawn shop sells no
// bat. Turn it off to have the fighting game back exactly as it was; the older tests run with it off.
using StreetEmpire.Sim.Data;

namespace StreetEmpire.Game
{
    public static class Peace
    {
        public static bool On = true;

        /// <summary>How close is standing up to somebody, and how long it takes him to think better of it.</summary>
        public const float Close = 3.6f, Nerve = 1.4f, BossNerve = 3.2f;
        /// <summary>How close an officer has to stay, and for how long, to put the cuffs on.</summary>
        public const float CuffRange = 2.25f, CuffTime = 2.6f;

        static readonly string[] Lines =
        {
            "Alright, alright. We're leaving.",
            "Not worth it. Keep the corner.",
            "You got it. We're gone.",
            "Okay. This is your block.",
            "Nah, I'm good. I'm walking.",
        };
        static int said;
        public static string BackDown() => Lines[said++ % Lines.Length];

        /// <summary>The words a contact says for a job. Six jobs were written as fights and say it another way here.</summary>
        public static string[] Brief(MissionData m)
        {
            var was = m.brief != null ? m.brief.ToArray() : new string[0];
            if (!On) return was;
            switch (m.title)
            {
                case "Send a Message": return new[] { "Rook: \"You hear what the Red Kings been saying about your people?\"", "You: \"I heard.\"", "Rook: \"Then go stand in front of them and see if they still say it.\"" };
                case "Blue Notice": return new[] { "Rook: \"Blue Hand thinks the Red Kings were a one off.\"", "Rook: \"Walk up and let them see you are not.\"" };
                case "The Lieutenant": return new[] { "Rook: \"The Red Kings have a lieutenant who plans every raid.\"", "Rook: \"Look him in the eye until he leaves. The raids get stupid without him.\"" };
                case "Six Blocks": return new[] { "Sal: \"You stand your ground. Holding it is different.\"", "Sal: \"Come back when six blocks answer to you.\"" };
                default: return was;
            }
        }

        public static string Intro(MissionData m)
        {
            if (!On) return m.intro;
            switch (m.title)
            {
                case "Send a Message": return "Rook: \"Back 3 Red Kings off their corner. No hands.\"";
                case "Blue Notice": return "Rook: \"Back 4 Blue Hand off. Same way.\"";
                case "The Lieutenant": return "Rook: \"Run the Red Kings lieutenant off. He is on the marker.\"";
                case "Gold Standard": return "Sal: \"Run the Gold Line captain off my docks. He is on the marker.\"";
                default: return m.intro;
            }
        }

        /// <summary>The filmed intros for these kinds talk about a fight, so the in-engine shot plays instead.</summary>
        public static bool NoClip(string kind) => On && (kind == "beat" || kind == "hit" || kind == "defend");
    }
}
