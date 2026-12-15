// One set of colors and the safe rect for the title, the shift cards, and the room list.
// The boot scene stays empty of city meshes so a crash report can show before Eastside loads.
// If a mesh is already in front of the boot camera, the menu leaves it visible instead of covering it.
using UnityEngine;

namespace StreetEmpire.Boot
{
    public static class MenuTheme
    {
        public static readonly Color Ink = new Color(0.05f, 0.05f, 0.06f, 0.82f);
        public static readonly Color Accent = new Color(0.96f, 0.5f, 0.08f, 1f);
        public static readonly Color Panel = new Color(0.06f, 0.06f, 0.07f, 0.94f);
        public static readonly Color Mid = new Color(0.24f, 0.24f, 0.27f, 1f);
        public static readonly Color Muted = new Color(0.78f, 0.76f, 0.72f, 1f);
        public static readonly Color PlateTop = new Color(0.10f, 0.09f, 0.08f, 1f);
        public static readonly Color PlateBottom = new Color(0.16f, 0.12f, 0.08f, 1f);
        public static readonly Color PlateDimTop = new Color(0.05f, 0.05f, 0.055f, 1f);
        public static readonly Color PlateDimBottom = new Color(0.09f, 0.08f, 0.07f, 1f);

        public static Rect Safe()
        {
            var sa = Screen.safeArea;
            if (sa.width <= 0f || sa.height <= 0f) return new Rect(0, 0, Screen.width, Screen.height);
            return new Rect(sa.x, Screen.height - sa.yMax, sa.width, sa.height);
        }

        public static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        public static bool CityInFrontOfCamera()
        {
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            return renderers != null && renderers.Length > 0;
        }
    }
}
