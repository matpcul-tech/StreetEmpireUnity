// Real pictures of the shift menu, the character step, and the job list.
// Written for the CI artifact menu-captures. Not a stand-in drawing.
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StreetEmpire.Tests
{
    // Its own CI job. The gating suite excludes this category so a capture stall cannot hold the APK.
    [Category("MenuCapture")]
    public class MenuCaptureTests
    {
        string dir;
        GameObject host;
        GameObject hudHost;

        [SetUp]
        public void Begin()
        {
            dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/playtest-v76z23/captures"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void End()
        {
            if (host != null) Object.Destroy(host);
            if (hudHost != null) Object.Destroy(hudHost);
        }

        [UnityTest]
        public IEnumerator CaptureRoleMenuCharacterStepAndHud()
        {
            // -batchmode has no Game view, so CaptureScreenshotAsTexture cannot find a buffer,
            // and WaitForEndOfFrame is never resumed. Opening a Game view from here stalls the editor.
            // The pictures are the real OnGUI and the real HUD, drawn into a texture the test owns.
            Screen.SetResolution(1920, 1080, false);
            yield return null;
            host = new GameObject("Menu Capture");
            var title = host.AddComponent<TitleScreen>();
            title.Portraits = LoadPortraits();
            title.PrepareOnline();
            var built = RoleMenu.Build(false, new int[8]);
            var views = new RoleCardView[built.Length];
            for (int i = 0; i < built.Length; i++)
            {
                views[i] = new RoleCardView
                {
                    Title = built[i].Name,
                    Blurb = built[i].Blurb,
                    Pay = built[i].Pay,
                    Rank = built[i].RankLine,
                    Accent = built[i].Accent,
                    Portrait = built[i].Portrait,
                };
            }
            title.ShowCards(views, 1, null, null, null);
            yield return PaintMenu(title, "role-menu.png");

            var slugs = RoleLineup.Bodies(ShiftIds.Investigator);
            var names = new string[slugs.Length];
            for (int i = 0; i < slugs.Length; i++) names[i] = RoleLineup.BodyLabel(slugs[i]);
            title.ShowLooks(names, 0, null, null, null, slugs);
            yield return PaintMenu(title, "character-step.png");

            title.enabled = false;
            BuildHud();
            yield return null;
            PaintHud("hud-top-left.png");

            Assert.Greater(new FileInfo(Path.Combine(dir, "role-menu.png")).Length, 8000, "role menu capture");
            Assert.Greater(new FileInfo(Path.Combine(dir, "character-step.png")).Length, 8000, "character step capture");
            Assert.Greater(new FileInfo(Path.Combine(dir, "hud-top-left.png")).Length, 4000, "hud capture");
        }

        [UnityTest]
        public IEnumerator CaptureHomeAndShiftCards()
        {
            Screen.SetResolution(2340, 1080, false);
            yield return null;
            host = new GameObject("Menu Capture Cards");
            var title = host.AddComponent<TitleScreen>();
            title.Portraits = LoadPortraits();
            yield return PaintMenu(title, "home-menu.png");
            var modeField = typeof(TitleScreen).GetProperty("Current");
            Assert.IsNotNull(modeField);
            modeField.SetValue(title, TitleScreen.Mode.Loading);
            yield return PaintMenu(title, "loading-menu.png");
            modeField.SetValue(title, TitleScreen.Mode.Menu);
            title.OpenCast(null);
            var tabField = typeof(TitleScreen).GetField("castTab", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(tabField);
            for (int t = 0; t < CastLayout.Tabs.Length; t++)
            {
                tabField.SetValue(title, t);
                yield return PaintMenu(title, "shifts-" + CastLayout.TabLabel[t].ToLowerInvariant() + ".png");
            }
            for (int t = 0; t < CastLayout.Tabs.Length; t++)
                Assert.Greater(new FileInfo(Path.Combine(dir, "shifts-" + CastLayout.TabLabel[t].ToLowerInvariant() + ".png")).Length, 8000, "shift card capture " + t);
        }

        // GUIUtility.EndGUI is null here because this method is not an OnGUI event.
        // The shot is taken from MenuShot.OnGUI, where IMGUI is already running.
        IEnumerator PaintMenu(TitleScreen title, string name)
        {
            var shot = host.AddComponent<MenuShot>();
            shot.title = title;
            shot.path = Path.Combine(dir, name);
            yield return null;
            yield return null;
            Assert.IsTrue(shot.wrote, name);
            Object.Destroy(shot);
        }

        sealed class MenuShot : MonoBehaviour
        {
            public TitleScreen title;
            public string path;
            public bool wrote;
            static MethodInfo onGui;

            void OnGUI()
            {
                if (wrote || title == null || Event.current == null || Event.current.type != EventType.Repaint) return;
                int w = Screen.width > 16 ? Screen.width : 1920;
                int h = Screen.height > 16 ? Screen.height : 1080;
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, w, h, 0);
                GL.Clear(true, true, new Color(0.03f, 0.03f, 0.035f, 1f));
                if (onGui == null)
                    onGui = typeof(TitleScreen).GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic);
                try { if (onGui != null) onGui.Invoke(title, null); }
                catch (TargetInvocationException ex) when (ex.InnerException != null && ex.InnerException.GetType().Name.Contains("ExitGUI")) { }
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                GL.PopMatrix();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                wrote = true;
            }
        }

        void PaintHud(string name)
        {
            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var camGo = new GameObject("Hud Capture Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.targetTexture = rt;
            var canvas = hudHost.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 100f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            try { Save(rt, name); }
            finally
            {
                RenderTexture.active = prev;
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(camGo);
            }
        }

        void Save(RenderTexture rt, string name)
        {
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        internal static RolePortraitTable LoadPortraits()
        {
            var table = ScriptableObject.CreateInstance<RolePortraitTable>();
            var slugs = new string[RoleLineup.All.Length + RoleLineup.CrewWear.Length];
            RoleLineup.All.CopyTo(slugs, 0);
            RoleLineup.CrewWear.CopyTo(slugs, RoleLineup.All.Length);
            var faces = new Sprite[slugs.Length];
            for (int i = 0; i < slugs.Length; i++)
            {
                var path = Path.Combine(Application.dataPath, "Art/UI/RolePortraits", slugs[i] + ".png");
                if (!File.Exists(path)) continue;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                if (!tex.LoadImage(File.ReadAllBytes(path))) continue;
                faces[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            table.Bind(slugs, faces);
            return table;
        }

        void BuildHud()
        {
            hudHost = new GameObject("HUD Capture", typeof(Canvas), typeof(CanvasScaler));
            var canvas = hudHost.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hudHost.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.6f;
            var hud = hudHost.AddComponent<GameHud>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hud.objective = Line(hudHost.transform, "Objective", font, 26);
            hud.daily = Line(hudHost.transform, "Daily Shift", font, 22);
            hud.objective.text = "Talk to Unc: Corner Collection, $200";
            hud.daily.text = "Collect clues  0/3\nClear a call  0/1\nArrest suspects  0/2\nRank 1   $150";
            hud.ApplyLayout();
        }

        static Text Line(Transform parent, string name, Font font, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.UpperLeft;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }
    }
}
