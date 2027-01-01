// First scene. Normally it shows the title screen (TitleScreen), which loads Eastside. If the last run crashed (on Android) it shows what the
// previous run logged and how Android says it died, with Copy and Continue buttons, before loading anything heavy.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StreetEmpire.Boot
{
    public class BootScreen : MonoBehaviour
    {
        public const string NextScene = "Eastside";
        public RolePortraitTable Portraits;
        /// <summary>Back at the title from inside the game: the last run's crash report was already shown this launch.</summary>
        public static bool Seen;
        bool showReport, loading, titleUp;
        string report;
        Vector2 scroll;
        GUIStyle text, button;

        void Start()
        {
            // Dedicated server builds (UNITY_SERVER) and -server skip the title and the city scene.
            // A normal launch never sets either, so single-player boot stays the default.
            if (ServerLaunch.IsDedicated)
            {
                BootDiagnostics.Write("dedicated server, no title");
                ServerLaunch.Begin();
                return;
            }
            BootDiagnostics.Write("boot scene up");
            showReport = Application.platform == RuntimePlatform.Android && BootDiagnostics.PreviousCrashed && !Seen;
            if (showReport)
            {
                var prev = BootDiagnostics.PreviousLog.Split('\n');
                int from = Mathf.Max(0, prev.Length - 45);
                string what = BootDiagnostics.PreviousStarted ? "last run crashed" : "last run did not finish starting";
                report = $"Street Empire {Label()} | {what}\n{BootDiagnostics.PreviousExit}\n\nprevious run log (last lines):\n{string.Join("\n", prev, from, prev.Length - from)}";
            }
            else Proceed();
        }

        /// <summary>After the crash report (if there was one): the title screen, or straight into the game for screenshot runs.</summary>
        void Proceed()
        {
            showReport = false;
            if (TitleScreen.ShouldShow()) { titleUp = true; gameObject.AddComponent<TitleScreen>(); }
            else Load();
        }

        void Load()
        {
            if (loading) return;
            loading = true;
            BootDiagnostics.Write("loading " + NextScene);
            SceneManager.LoadSceneAsync(NextScene);
        }

        static string Label() { var t = Resources.Load<TextAsset>("build-label"); return t != null ? t.text.Trim() : "dev"; }

        void OnGUI()
        {
            if (ServerLaunch.IsDedicated) return;
            int fs = Mathf.Max(14, Screen.height / 40);
            text ??= new GUIStyle(GUI.skin.label) { fontSize = fs, wordWrap = true, normal = { textColor = Color.white } };
            button ??= new GUIStyle(GUI.skin.button) { fontSize = fs + 4 };
            if (titleUp) return;
            if (!showReport || loading)
            {
                GUI.Label(new Rect(20, Screen.height - fs * 3, Screen.width - 40, fs * 2), $"Loading Eastside...  {Label()}", text);
                return;
            }
            float bh = fs * 3f, w = Screen.width - 40;
            GUILayout.BeginArea(new Rect(20, 20, w, Screen.height - bh - 50));
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(report, text);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (GUI.Button(new Rect(20, Screen.height - bh - 20, w / 2 - 10, bh), "Copy report", button)) GUIUtility.systemCopyBuffer = report;
            if (GUI.Button(new Rect(20 + w / 2 + 10, Screen.height - bh - 20, w / 2 - 10, bh), "Continue", button)) Proceed();
        }

        void Update()
        {
            if (ServerLaunch.IsDedicated) return;
            // touch scrolling for the report
            var touch = UnityEngine.InputSystem.Touchscreen.current;
            if (showReport && !loading && touch != null && touch.primaryTouch.press.isPressed) scroll.y += touch.primaryTouch.delta.ReadValue().y;
        }
    }
}
