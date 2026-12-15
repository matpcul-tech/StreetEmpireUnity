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

        public static int ButtonSize(int screenH) => ClampPx(screenH / 22, 22, 54);
        public static int BodySize(int screenH) => ClampPx(screenH / 36, 16, 34);
        public static int LinkSize(int screenH) => ClampPx(screenH / 46, 15, 28);
        public static int LabelSize(int screenH) => ClampPx(screenH / 28, 18, 40);
        public static int TitleSize(int screenH) => ClampPx(screenH / 16, 36, 92);

        public const int IconHome = 0;
        public const int IconShifts = 1;
        public const int IconOnline = 2;

        static Texture2D wordmark, iconHome, iconShifts, iconOnline;
        static readonly string[] GlyphRows =
        {
            "S", "01110", "10001", "10000", "01110", "00001", "10001", "01110",
            "T", "11111", "00100", "00100", "00100", "00100", "00100", "00100",
            "R", "11110", "10001", "10001", "11110", "10100", "10010", "10001",
            "E", "11111", "10000", "10000", "11110", "10000", "10000", "11111",
            "M", "10001", "11011", "10101", "10001", "10001", "10001", "10001",
            "P", "11110", "10001", "10001", "11110", "10000", "10000", "10000",
            "I", "11111", "00100", "00100", "00100", "00100", "00100", "11111",
        };

        public static Texture2D Wordmark()
        {
            if (wordmark == null) wordmark = BakeMark();
            return wordmark;
        }

        public static Texture2D TabIcon(int kind)
        {
            if (iconHome == null)
            {
                iconHome = IconHouse();
                iconShifts = IconPerson();
                iconOnline = IconRing();
            }
            if (kind == IconShifts) return iconShifts;
            if (kind == IconOnline) return iconOnline;
            return iconHome;
        }

        static int ClampPx(int v, int lo, int hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        static bool Glyph(char c, int row, int col)
        {
            if (c == ' ') return false;
            for (int i = 0; i < GlyphRows.Length; i += 8)
            {
                if (GlyphRows[i][0] != c) continue;
                string line = GlyphRows[i + 1 + row];
                return col >= 0 && col < line.Length && line[col] == '1';
            }
            return false;
        }

        static Texture2D BakeMark()
        {
            const int scale = 10;
            const string top = "STREET";
            const string bot = "EMPIRE";
            int cw = 5 * scale + scale;
            int ch = 7 * scale + scale;
            int w = 8 + top.Length * cw;
            int h = 16 + ch * 2;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pix = new Color[w * h];
            void Stamp(string word, int y0)
            {
                int x0 = (w - word.Length * cw) / 2;
                for (int i = 0; i < word.Length; i++)
                {
                    for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                    {
                        if (!Glyph(word[i], row, col)) continue;
                        int px = x0 + i * cw + col * scale;
                        int py = y0 + (6 - row) * scale;
                        for (int dy = 0; dy < scale - 1; dy++)
                        for (int dx = 0; dx < scale - 1; dx++)
                        {
                            int x = px + dx;
                            int y = py + dy;
                            if (x < 0 || y < 0 || x >= w || y >= h) continue;
                            float t = y / (float)(h - 1);
                            pix[y * w + x] = Color.Lerp(new Color(1f, 0.82f, 0.35f, 1f), Accent, t);
                        }
                    }
                }
            }
            Stamp(bot, 8);
            Stamp(top, 8 + ch);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (pix[y * w + x].a > 0.5f) continue;
                bool near = false;
                for (int oy = -2; oy <= 2 && !near; oy++)
                for (int ox = -2; ox <= 2; ox++)
                {
                    int xx = x + ox, yy = y + oy;
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                    if (pix[yy * w + xx].a > 0.8f && pix[yy * w + xx].r > 0.4f) near = true;
                }
                if (near) pix[y * w + x] = new Color(0.15f, 0.05f, 0f, 0.95f);
            }
            tex.SetPixels(pix);
            tex.Apply();
            return tex;
        }

        static Texture2D IconHouse()
        {
            var t = NewIcon();
            for (int y = 8; y < 28; y++)
            for (int x = 14; x < 34; x++)
                t.SetPixel(x, y, Color.white);
            for (int i = 0; i < 16; i++)
            {
                int y = 28 + i;
                for (int x = 24 - (16 - i); x <= 24 + (16 - i); x++)
                    if (x >= 0 && x < 48 && y < 48) t.SetPixel(x, y, Color.white);
            }
            t.Apply();
            return t;
        }

        static Texture2D IconPerson()
        {
            var t = NewIcon();
            for (int y = 30; y < 42; y++)
            for (int x = 18; x < 30; x++)
            {
                int dx = x - 24, dy = y - 36;
                if (dx * dx + dy * dy < 36) t.SetPixel(x, y, Color.white);
            }
            for (int y = 8; y < 28; y++)
            for (int x = 16; x < 32; x++)
                t.SetPixel(x, y, Color.white);
            t.Apply();
            return t;
        }

        static Texture2D IconRing()
        {
            var t = NewIcon();
            for (int y = 8; y < 40; y++)
            for (int x = 8; x < 40; x++)
            {
                int dx = x - 24, dy = y - 24;
                int d = dx * dx + dy * dy;
                if (d < 200 && d > 90) t.SetPixel(x, y, Color.white);
            }
            t.Apply();
            return t;
        }

        static Texture2D leftFade, bottomFade, continueWash;

        public static Texture2D LeftFade()
        {
            if (leftFade == null) leftFade = HFade(new Color(0f, 0f, 0f, 0.92f), new Color(0f, 0f, 0f, 0f));
            return leftFade;
        }

        public static Texture2D BottomFade()
        {
            if (bottomFade == null) bottomFade = VFade(new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0.9f));
            return bottomFade;
        }

        public static Texture2D ContinueWash()
        {
            if (continueWash == null) continueWash = HFade(Accent, new Color(Accent.r, Accent.g, Accent.b, 0f));
            return continueWash;
        }

        static Texture2D HFade(Color left, Color right)
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) t.SetPixel(x, 0, Color.Lerp(left, right, x / 63f));
            t.Apply();
            return t;
        }

        static Texture2D VFade(Color top, Color bottom)
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) t.SetPixel(0, y, Color.Lerp(bottom, top, y / 63f));
            t.Apply();
            return t;
        }

        static Texture2D NewIcon()
        {
            var t = new Texture2D(48, 48, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var clear = new Color[48 * 48];
            t.SetPixels(clear);
            return t;
        }
    }
}
