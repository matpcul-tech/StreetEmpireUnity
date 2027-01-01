// Set only after a player picks a shift from the Online button. Continue and New Game clear it,
// so the offline launch never spawns a role beam or skips the opening because of a previous attempt.
using UnityEngine;

namespace StreetEmpire.Boot
{
    public static class OnlineArrival
    {
        public static bool Active;
        public static string Role = "";
        public static string Crew = "";
        public static string Label = "";
        public static string Note = "";
        public static int Cash = 150;
        public static int BodyIndex;
        public static string ProfileJson = "";
        public static Vector3 Offset;
        public static Vector3 Point;
        public static bool HasPoint;
        /// <summary>This shift is a chapter of the police story (Game.BadgeStory). Any other way into the city clears it.</summary>
        public static bool Story;

        public static void Set(string role, string crew, string label, int cash, Vector3 offset, int bodyIndex = 0, string profileJson = null)
        {
            Active = true;
            Story = false;
            Role = role ?? "";
            Crew = crew ?? "";
            Label = string.IsNullOrEmpty(label) ? "SHIFT" : label;
            Cash = cash;
            BodyIndex = bodyIndex < 0 ? 0 : bodyIndex;
            ProfileJson = profileJson ?? "";
            Offset = offset;
            HasPoint = false;
            Point = Vector3.zero;
        }

        public static void Place(Vector3 spawn)
        {
            Point = spawn + Offset;
            HasPoint = true;
        }

        public static void Clear()
        {
            Active = false;
            Story = false;
            Role = "";
            Crew = "";
            Label = "";
            Note = "";
            Cash = 150;
            BodyIndex = 0;
            ProfileJson = "";
            Offset = Vector3.zero;
            HasPoint = false;
            Point = Vector3.zero;
        }
    }
}
