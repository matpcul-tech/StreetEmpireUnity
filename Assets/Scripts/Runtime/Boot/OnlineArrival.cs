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
        public static Vector3 Offset;
        public static Vector3 Point;
        public static bool HasPoint;

        public static void Set(string role, string crew, string label, int cash, Vector3 offset)
        {
            Active = true;
            Role = role ?? "";
            Crew = crew ?? "";
            Label = string.IsNullOrEmpty(label) ? "SHIFT" : label;
            Cash = cash;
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
            Role = "";
            Crew = "";
            Label = "";
            Note = "";
            Cash = 150;
            Offset = Vector3.zero;
            HasPoint = false;
            Point = Vector3.zero;
        }
    }
}
