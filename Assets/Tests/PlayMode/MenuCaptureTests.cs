// Real pictures of the shift menu, the character step, and the job list.
// Written for the CI artifact menu-captures. Not a stand-in drawing.
using System.Collections;
using System.IO;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StreetEmpire.Tests
{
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
            Screen.SetResolution(2400, 1080, false);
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
            // -batchmode never resumes WaitForEndOfFrame, and the runner fails the test for yielding it.
            yield return null;
            yield return null;
            if (!Application.isBatchMode) yield return new WaitForEndOfFrame();
            Write("role-menu.png");

            var slugs = RoleLineup.Bodies(ShiftIds.Investigator);
            var names = new string[slugs.Length];
            for (int i = 0; i < slugs.Length; i++) names[i] = RoleLineup.BodyLabel(slugs[i]);
            title.ShowLooks(names, 0, null, null, null, slugs);
            yield return null;
            yield return null;
            if (!Application.isBatchMode) yield return new WaitForEndOfFrame();
            Write("character-step.png");

            title.enabled = false;
            BuildHud();
            yield return null;
            yield return null;
            if (!Application.isBatchMode) yield return new WaitForEndOfFrame();
            Write("hud-top-left.png");

            Assert.Greater(new FileInfo(Path.Combine(dir, "role-menu.png")).Length, 8000, "role menu capture");
            Assert.Greater(new FileInfo(Path.Combine(dir, "character-step.png")).Length, 8000, "character step capture");
            Assert.Greater(new FileInfo(Path.Combine(dir, "hud-top-left.png")).Length, 4000, "hud capture");
        }

        void Write(string name)
        {
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.IsNotNull(tex, name);
            File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        static RolePortraitTable LoadPortraits()
        {
            var table = ScriptableObject.CreateInstance<RolePortraitTable>();
            var slugs = RoleLineup.All;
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
