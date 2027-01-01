// A full screen card over the city: a chapter's brief or result, and the ending of either side. A chapter card holds the
// town while it is up. The ending lets it run: the camera leaves the player and circles over the block.
// IMGUI like the title screen, in the same face and colors, so no scene needs a canvas for it.
using System;
using StreetEmpire.Boot;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(5000)]   // after the game camera has taken its place
    public class StoryCard : MonoBehaviour
    {
        public static readonly Color Blue = new Color(0.30f, 0.52f, 0.95f);
        /// <summary>Real seconds before the button works, so a tap meant for the game does not close it.</summary>
        public const float Guard = 0.7f;
        public const float EndingGuard = 2.5f;

        public static StoryCard Instance { get; private set; }
        public static bool Showing => Instance != null;

        public string Eyebrow { get; private set; }
        public string Title { get; private set; }
        public string Body { get; private set; }
        public string Button { get; private set; }
        public bool Ending { get; private set; }

        Color accent; Action done; Action menu;
        float age, scale = 1f; bool input = true; PlayerMotor player;
        Canvas hud; Camera cam; float fov; Vector3 center; float turn;
        bool clockWas; float hourWas;
        GUIStyle eyebrow, title, body, button; int styled;

        public static StoryCard Show(Color accent, string eyebrow, string title, string body, string button, Action done)
        {
            if (Instance != null) Instance.Close(false);
            var c = new GameObject("Story Card").AddComponent<StoryCard>();
            c.accent = accent; c.Eyebrow = eyebrow; c.Title = title; c.Body = body; c.Button = button; c.done = done;
            c.Hold(0f);
            return c;
        }

        /// <summary>The end of a side: the town keeps going under it, at the given hour.</summary>
        public static StoryCard ShowEnding(Color accent, string eyebrow, string title, string body, float hour, Action menu)
        {
            var c = Show(accent, eyebrow, title, body, "KEEP PLAYING", null);
            c.Ending = true; c.menu = menu;
            Time.timeScale = 1f;
            c.clockWas = GameClock.Frozen; c.hourWas = GameClock.FrozenHour;
            GameClock.Frozen = true; GameClock.FrozenHour = hour;
            c.cam = Camera.main;
            if (c.cam != null) { c.fov = c.cam.fieldOfView; c.turn = c.cam.transform.eulerAngles.y; }
            c.center = c.player != null ? c.player.transform.position : Vector3.zero;
            return c;
        }

        void Awake() => Instance = this;

        void Hold(float to)
        {
            scale = Time.timeScale;
            Time.timeScale = to;
            var s = GameSession.Instance;
            player = s != null ? s.player : null;
            if (player != null) { input = player.inputEnabled; player.inputEnabled = false; }
            var go = GameObject.Find("HUD");
            hud = go != null ? go.GetComponentInParent<Canvas>() : null;
            if (hud != null) hud.enabled = false;
        }

        public void Press()
        {
            if (age < (Ending ? EndingGuard : Guard)) return;
            Close(true);
        }

        public void PressMenu()
        {
            if (age < EndingGuard || menu == null) return;
            var go = menu; done = null;
            Close(false);
            go();
        }

        void Close(bool run)
        {
            if (Instance == this) Instance = null;
            Back();
            var d = done; done = null;
            Destroy(gameObject);
            if (run) d?.Invoke();
        }

        bool back;
        void Back()
        {
            if (back) return;
            back = true;
            Time.timeScale = scale <= 0f ? 1f : scale;
            if (player != null) { var s = GameSession.Instance; if (s == null || !s.IsDown) player.inputEnabled = input; }
            if (hud != null) hud.enabled = true;
            if (Ending) { GameClock.Frozen = clockWas; GameClock.FrozenHour = hourWas; if (cam != null) cam.fieldOfView = fov; }
        }

        void OnDestroy() { if (Instance == this) Instance = null; Back(); }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            if (!Ending) return;
            // nobody gets to spoil it
            var s = GameSession.Instance;
            if (s == null) return;
            s.heat = 0f;
            if (s.playerHealth != null) s.playerHealth.Restore();
        }

        void LateUpdate()
        {
            if (!Ending || cam == null) return;
            float rise = Mathf.SmoothStep(0f, 1f, age / 9f);
            float a = (turn + 180f + age * 4f) * Mathf.Deg2Rad;
            float r = Mathf.Lerp(7f, 46f, rise), h = Mathf.Lerp(3f, 30f, rise);
            var at = center + new Vector3(Mathf.Sin(a) * r, h, Mathf.Cos(a) * r);
            // look past him over the roofs, so the town fills the frame
            var look = center + new Vector3(-Mathf.Sin(a), 0f, -Mathf.Cos(a)) * Mathf.Lerp(0f, 30f, rise) + Vector3.up * Mathf.Lerp(1.4f, 4f, rise);
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
            cam.fieldOfView = 50f;
        }

        void OnGUI() => Draw(MenuTheme.Safe(), Screen.width, Screen.height);

        void Styles(float h)
        {
            int key = Mathf.RoundToInt(h);
            if (title != null && styled == key) return;
            styled = key;
            var display = Resources.Load<Font>("Fonts/BebasNeue-Regular");
            eyebrow = new GUIStyle(GUI.skin.label) { font = display, fontSize = Mathf.RoundToInt(h * 0.045f), alignment = TextAnchor.LowerLeft, normal = { textColor = accent } };
            title = new GUIStyle(eyebrow) { fontSize = Mathf.RoundToInt(h * 0.14f), alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow, normal = { textColor = Color.white } };
            body = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(h * 0.042f), alignment = TextAnchor.UpperLeft, wordWrap = true, normal = { textColor = new Color(0.94f, 0.93f, 0.9f) } };
            button = new GUIStyle(GUI.skin.button) { font = display, fontSize = Mathf.RoundToInt(h * 0.055f), alignment = TextAnchor.MiddleCenter };
            button.normal.background = button.hover.background = button.active.background = button.focused.background = Texture2D.whiteTexture;
            button.normal.textColor = button.hover.textColor = button.active.textColor = button.focused.textColor = Color.black;
        }

        void Draw(Rect sa, float sw, float sh)
        {
            float h = sa.height, w = sa.width;
            Styles(h);
            float fade = Mathf.Clamp01(age / 0.35f);
            GUI.color = new Color(0f, 0f, 0f, (Ending ? 0.18f : 0.66f) * fade);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, sw * 0.7f, sh), MenuTheme.LeftFade(), ScaleMode.StretchToFill, true);
            float x = sa.x + w * 0.06f, cw = w * 0.62f;
            float fit = title.CalcSize(new GUIContent(Title)).x;
            if (fit > w * 0.88f) title.fontSize = Mathf.FloorToInt(title.fontSize * w * 0.88f / fit);
            GUI.Label(new Rect(x, sa.y + h * 0.10f, cw, h * 0.07f), Eyebrow, eyebrow);
            GUI.Label(new Rect(x, sa.y + h * 0.17f, w * 0.88f, h * 0.16f), Title, title);
            GUI.color = new Color(accent.r, accent.g, accent.b, fade);
            GUI.DrawTexture(new Rect(x, sa.y + h * 0.345f, w * 0.09f, Mathf.Max(3f, h * 0.008f)), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.Label(new Rect(x, sa.y + h * 0.385f, cw, h * 0.40f), Body, body);
            bool ready = age >= (Ending ? EndingGuard : Guard);
            if (!ready) return;
            float bh = h * 0.115f, bw = Mathf.Max(w * 0.22f, button.CalcSize(new GUIContent(Button)).x + h * 0.08f);
            GUI.backgroundColor = accent;
            if (GUI.Button(new Rect(x, sa.y + h * 0.82f, bw, bh), Button, button)) Press();
            if (menu != null)
            {
                GUI.backgroundColor = new Color(0.85f, 0.85f, 0.85f);
                if (GUI.Button(new Rect(x + bw + w * 0.02f, sa.y + h * 0.82f, bw, bh), "MAIN MENU", button)) PressMenu();
            }
            GUI.backgroundColor = Color.white;
        }
    }

    /// <summary>The last card of each side.</summary>
    public static class StoryEnding
    {
        /// <summary>Tests and captures of the last job turn it off.</summary>
        public static bool Allow = true;

        public static void Badge(Sim.Jobs.BadgeSave s)
        {
            string body = "No stolen cars on the radio. No tape on the corners.\nThe coffee is still hot, and nobody is calling.\n\n"
                + "Cases closed  " + s.Solved + "      Arrests  " + s.Arrests + "\nDoors opened  " + s.Raids + "      Hostages home  " + s.Rescued;
            StoryCard.ShowEnding(StoryCard.Blue, "THE BADGE", "A QUIET MORNING IN PORT CALDER", body, 7.2f, MainMenu);
        }

        /// <summary>Unc's last job is done. Waits for the job's own scene, then the town.</summary>
        public static void Street(MonoBehaviour host) { if (Allow) host.StartCoroutine(AfterTheJob()); }

        static System.Collections.IEnumerator AfterTheJob()
        {
            yield return new WaitForSecondsRealtime(1f);
            while (JobCutscene.Blocking) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            while (JobCutscene.Blocking || (GameSession.Instance != null && GameSession.Instance.IsDown)) yield return null;
            var s = GameSession.Instance;
            var turf = TurfWar.Instance;
            if (s == null) yield break;
            int mine = turf != null && turf.State != null ? turf.State.Owned(Sim.Turf.You) : 1;
            string body = "Unc:\n\"One block. That is what we had.\"\n\"Look at it now. Go on, look.\"\n\nBlocks held  " + mine + "      Cash  $" + Mathf.FloorToInt(s.cash) + "\nRep  " + s.rep;
            StoryCard.ShowEnding(MenuTheme.Accent, "THE STREET", "PORT CALDER KNOWS YOUR NAME", body, 20.4f, MainMenu);
        }

        /// <summary>Back to the title, with everything kept.</summary>
        public static void MainMenu()
        {
            Time.timeScale = 1f;
            if (TurfWar.Instance != null) TurfWar.Instance.Save();
            if (ShiftSync.RemoteCity) OnlineLaunch.Cancel();   // out of the room first
            OnlineArrival.Clear();
            BootScreen.Seen = true;
            TitleScreen.Loader("Boot");
        }
    }
}
