// Street crews a player can stand with while their shift is Crew.
// Red, blue, and gold use the same ids as the offline data. Orange is a multiplayer crew only.
using System;

namespace StreetEmpire.Multiplayer
{
    public enum CrewId
    {
        None = 0,
        Red = 1,
        Blue = 2,
        Orange = 3,
        Gold = 4,
    }

    public static class CrewIds
    {
        public static readonly CrewId[] Playable = { CrewId.Red, CrewId.Blue, CrewId.Orange, CrewId.Gold };

        public static bool IsPlayable(CrewId id)
        {
            for (int i = 0; i < Playable.Length; i++)
                if (Playable[i] == id) return true;
            return false;
        }

        /// <summary>Empty text means "pick for me" and returns None. Unknown names return false.</summary>
        public static bool TryParse(string text, out CrewId crew)
        {
            crew = CrewId.None;
            if (string.IsNullOrWhiteSpace(text)) return true;
            switch (text.Trim().ToLowerInvariant())
            {
                case "red":
                case "reds": crew = CrewId.Red; return true;
                case "blue":
                case "blues": crew = CrewId.Blue; return true;
                case "orange": crew = CrewId.Orange; return true;
                case "gold":
                case "golds": crew = CrewId.Gold; return true;
                default: return false;
            }
        }

        public static string ToId(CrewId crew)
        {
            switch (crew)
            {
                case CrewId.Red: return "reds";
                case CrewId.Blue: return "blues";
                case CrewId.Orange: return "orange";
                case CrewId.Gold: return "golds";
                default: return "";
            }
        }
    }
}
