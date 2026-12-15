// The body the player wears. Empty means the crew body that was built with the player.
// A respawn does not clear this. RoleWear reads it when the player wakes.
namespace StreetEmpire.Boot
{
    public static class LookChoice
    {
        public static string Slug = "";

        public static void Set(string slug) => Slug = slug ?? "";

        public static void Clear() => Slug = "";

        /// <summary>Respawn keeps the slug. Callers must not clear it.</summary>
        public static string AfterRespawn() => Slug ?? "";

        public static bool Same(string materialName, string slug)
        {
            if (string.IsNullOrEmpty(materialName) || string.IsNullOrEmpty(slug)) return false;
            if (materialName == slug) return true;
            if (!materialName.StartsWith(slug)) return false;
            if (materialName.Length == slug.Length) return true;
            char next = materialName[slug.Length];
            return next == ' ' || next == '(';
        }
    }
}
