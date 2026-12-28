// The crew the player is standing with. Empty means the original orange crew.
// New Game clears it. Continue keeps the last pick (the prefs key, or the worn body when the key is missing).
using UnityEngine;

namespace StreetEmpire.Boot
{
    public static class PlayerCrew
    {
        public const string Key = "player.crew";

        static string id = "";
        static bool loaded;

        public static void Set(string crew)
        {
            id = Normalize(crew);
            loaded = true;
            if (string.IsNullOrEmpty(id)) PlayerPrefs.DeleteKey(Key);
            else PlayerPrefs.SetString(Key, id);
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            id = "";
            loaded = true;
            PlayerPrefs.DeleteKey(Key);
        }

        /// <summary>reds, blues, golds, orange, or empty.</summary>
        public static string Current()
        {
            if (loaded) return id ?? "";
            loaded = true;
            id = Normalize(PlayerPrefs.GetString(Key, ""));
            if (string.IsNullOrEmpty(id) && OnlineArrival.Active)
                id = Normalize(OnlineArrival.Crew);
            if (string.IsNullOrEmpty(id))
                id = FromSlug(LookChoice.Slug);
            return id ?? "";
        }

        public static string Normalize(string crew)
        {
            if (string.IsNullOrWhiteSpace(crew)) return "";
            switch (crew.Trim().ToLowerInvariant())
            {
                case "red":
                case "reds": return "reds";
                case "blue":
                case "blues": return "blues";
                case "gold":
                case "golds": return "golds";
                case "green":
                case "greens": return "greens";
                case "purple":
                case "purples": return "purples";
                case "teal":
                case "teals": return "teals";
                case "orange": return "orange";
                default: return "";
            }
        }

        public static string FromSlug(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return "";
            if (slug.StartsWith("reds")) return "reds";
            if (slug.StartsWith("blue")) return "blues";
            if (slug.StartsWith("gold")) return "golds";
            if (slug.StartsWith("green")) return "greens";
            if (slug.StartsWith("purple")) return "purples";
            if (slug.StartsWith("teal")) return "teals";
            if (slug.StartsWith("orange")) return "orange";
            return "";
        }

        /// <summary>Rival template id for red, blue, and gold. Empty means the orange player set.</summary>
        public static string WearId(string crew)
        {
            switch (Normalize(crew))
            {
                case "reds": return "reds";
                case "blues": return "blues";
                case "golds": return "golds";
                case "greens": return "greens";
                case "purples": return "purples";
                case "teals": return "teals";
                default: return "";
            }
        }

        public static string GuardPrefix(string crew)
        {
            switch (Normalize(crew))
            {
                case "reds": return "reds-";
                case "blues": return "blue-rp-";
                case "golds": return "gold-rp-";
                case "greens": return "green-";
                case "purples": return "purple-";
                case "teals": return "teal-";
                default: return "orange-rp-";
            }
        }

        /// <summary>Same bytes as crews.json: reds, blues, golds, and the player orange.</summary>
        public static Color TurfColor(string crew)
        {
            switch (Normalize(crew))
            {
                case "reds": return new Color32(0xdd, 0x33, 0x33, 255);
                case "blues": return new Color32(0x33, 0x77, 0xee, 255);
                case "golds": return new Color32(0xb8, 0x92, 0x5a, 255);
                case "greens": return new Color32(0x2e, 0xa8, 0x4e, 255);
                case "purples": return new Color32(0x8c, 0x44, 0xcc, 255);
                case "teals": return new Color32(0x1e, 0xa6, 0xa6, 255);
                default: return new Color32(0xff, 0x8a, 0x1a, 255);
            }
        }
    }
}
