// Slug to head shot. The boot scene holds this asset, so the portraits ship with the build and are not in Resources.
using UnityEngine;

namespace StreetEmpire.Boot
{
    public class RolePortraitTable : ScriptableObject
    {
        public const string Folder = "Assets/Art/UI/RolePortraits";
        public string[] Slugs = new string[0];
        public Sprite[] Faces = new Sprite[0];

        public static string PathFor(string slug) => Folder + "/" + slug + ".png";

        public Sprite Face(string slug)
        {
            if (string.IsNullOrEmpty(slug) || Slugs == null || Faces == null) return null;
            int n = Slugs.Length < Faces.Length ? Slugs.Length : Faces.Length;
            for (int i = 0; i < n; i++)
                if (Slugs[i] == slug) return Faces[i];
            return null;
        }

        public void Bind(string[] slugs, Sprite[] faces)
        {
            Slugs = slugs ?? new string[0];
            Faces = faces ?? new Sprite[0];
        }
    }
}
