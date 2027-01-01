// A full screen card over the city: a chapter's brief or result, and the ending of either side. A chapter card holds the
// town while it is up. The ending lets it run: the camera leaves the player and circles over the block.
// Drawn on its own canvas (CardCanvas), so no scene has to be rebuilt for it and the tests can photograph it.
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
        public CardCanvas View { get; private set; }
        GameObject buttons;

        public static StoryCard Show(Color accent, string eyebrow, string title, string body, string button, Action done)
        {
            if (Instance != null) Instance.Close(false);
            var c = new GameObject("Story Card").AddComponent<StoryCard>();
            c.accent = accent; c.Eyebrow = eyebrow; c.Title = title; c.Body = body; c.Button = button; c.done = done;
            c.Hold(0f);
            c.Build();
            return c;
        }

        /// <summary>The end of a side: the town keeps going under it, at the given hour.</summary>
        public static StoryCard ShowEnding(Color accent, string eyebrow, string title, string body, float hour, Action menu)
        {
            var c = Show(accent, eyebrow, title, body, "KEEP PLAYING", null);
            c.Ending = true; c.menu = menu; c.Build();
            Time.timeScale = 1f;
            c.clockWas = GameClock.Frozen; c.hourWas = GameClock.FrozenHour;
            GameClock.Frozen = true; GameClock.FrozenHour = hour;
            c.cam = Camera.main;
            if (c.cam != null) { c.fov = c.cam.fieldOfView; c.turn = c.cam.transform.eulerAngles.y; }
            // over the middle of town, where there is a town on every side; he may be out by the wall at the edge of it
            var turf = TurfWar.Instance;
            if (turf != null && turf.centers != null && turf.centers.Length > 0)
            {
                var mid = Vector3.zero; foreach (var at in turf.centers) mid += at;
                c.center = mid / turf.centers.Length;
            }
            else c.center = c.player != null ? c.player.transform.position : Vector3.zero;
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
            if (View != null) { View.Alpha = Mathf.Clamp01(age / 0.35f); if (age >= (Ending ? EndingGuard : Guard)) { buttons.SetActive(true); View.Taps(); } }
            if (!Ending || this == null) return;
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
            float r = Mathf.Lerp(30f, 62f, rise), h = Mathf.Lerp(16f, 34f, rise);
            var at = center + new Vector3(Mathf.Sin(a) * r, h, Mathf.Cos(a) * r);
            // look past him over the roofs, so the town fills the frame
            var look = center + new Vector3(-Mathf.Sin(a), 0f, -Mathf.Cos(a)) * Mathf.Lerp(10f, 45f, rise) + Vector3.up * Mathf.Lerp(4f, 9f, rise);
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
            cam.fieldOfView = 50f;
        }

        void Build()
        {
            if (View != null) Destroy(View.gameObject);
            View = CardCanvas.Make(transform, "Story Card Canvas", 120);
            var r = View.Root;
            View.Full(Ending ? new Color(0f, 0f, 0f, 0.18f) : new Color(0f, 0f, 0f, 0.62f));
            View.Shade();
            View.Words(r, Eyebrow, 60, 52, 1100, 44, 34, accent, TextAnchor.LowerLeft, true);
            View.Words(r, Title, 60, 96, 1400, 120, 104, Color.white, TextAnchor.MiddleLeft, true);
            View.Block(r, 62, 222, 150, 6, accent);
            View.Words(r, Body, 60, 250, 900, 320, 29, new Color(0.95f, 0.94f, 0.91f), TextAnchor.UpperLeft, false);
            buttons = new GameObject("Buttons", typeof(RectTransform));
            var b = (RectTransform)buttons.transform; b.SetParent(r, false); b.anchorMin = Vector2.zero; b.anchorMax = Vector2.one; b.offsetMin = b.offsetMax = Vector2.zero;
            float w = Mathf.Max(300f, Button.Length * 19f + 80f);
            View.Key(b, Button, 60, 592, w, 84, accent, Press);
            if (menu != null) View.Key(b, "MAIN MENU", 84 + w, 592, 280, 84, new Color(0.86f, 0.86f, 0.86f), PressMenu);
            buttons.SetActive(false);
            View.Alpha = 0f;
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
            StoryCard.ShowEnding(StoryCard.Blue, "THE BADGE", "A QUIET MORNING IN PORT CALDER", body, 8f, MainMenu);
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

        /// <summary>Over the town while the next one loads behind it. It goes with the scene it was made in.</summary>
        public static void Cover(string line)
        {
            var c = CardCanvas.Make(null, "Loading Cover", 130);
            c.Full(Color.black);
            c.Words(c.Root, line, 60, 560, 1200, 84, 64, Color.white, TextAnchor.LowerLeft, true);
            c.Words(c.Root, "Loading...", 62, 648, 600, 36, 26, new Color(0.7f, 0.7f, 0.7f), TextAnchor.UpperLeft, false);
            var s = GameSession.Instance;
            if (s != null && s.player != null) s.player.inputEnabled = false;
        }

        /// <summary>Back to the title, with everything kept.</summary>
        public static void MainMenu()
        {
            Time.timeScale = 1f;
            if (TurfWar.Instance != null) TurfWar.Instance.Save();
            if (ShiftSync.RemoteCity) OnlineLaunch.Cancel();   // out of the room first
            OnlineArrival.Clear();
            BootScreen.Seen = true;
            Cover("PORT CALDER");
            TitleScreen.Loader("Boot");
        }
    }
}
