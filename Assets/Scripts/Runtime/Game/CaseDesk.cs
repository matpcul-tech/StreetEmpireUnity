// The detective's notebook and the interview, on a card canvas. The notebook holds every clue found and the three people it
// could be; it stops the town while it is open. In the interview the suspect talks and three buttons say what the
// detective will say. Nothing here runs on a clock. The rules are in Sim/Jobs/CaseTalk.cs.
using System.Collections.Generic;
using StreetEmpire.Boot;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StreetEmpire.Game
{
    public class CaseDesk : MonoBehaviour
    {
        public const int Shut = 0, Notes = 1, Talk = 2, Pick = 3, Calls = 4, Board = 5;
        static readonly Color Paper = new Color(0.93f, 0.90f, 0.82f), Ink = new Color(0.13f, 0.13f, 0.15f), Soft = new Color(0.40f, 0.37f, 0.32f), Night = new Color(0.02f, 0.04f, 0.08f, 0.93f), Amber = new Color(1f, 0.78f, 0.36f), Red = new Color(0.86f, 0.25f, 0.2f), Good = new Color(0.35f, 0.8f, 0.5f), White = new Color(0.96f, 0.96f, 0.94f);
        static readonly Color[] Crews = { new Color(0.85f, 0.2f, 0.18f), new Color(0.25f, 0.48f, 0.95f), new Color(0.9f, 0.66f, 0.16f) };

        public static CaseDesk Instance { get; private set; }
        /// <summary>The notebook is open over the town: the shift waits.</summary>
        public static bool Reading => Instance != null && Instance.held;
        /// <summary>Any of it is up.</summary>
        public static bool Showing => Instance != null && Instance.Mode != Shut;

        public int Mode { get; private set; }
        public CardCanvas View { get; private set; }
        /// <summary>The last thing said has been read. The shift carries on with the outcome.</summary>
        public bool Done { get; private set; }
        /// <summary>A reply is up; Next goes on.</summary>
        public bool Replying { get; private set; }

        CrimeScene scene; CaseBook book; bool canBring, held, peek; float age, scale = 1f; bool input = true; PlayerMotor player; Canvas hud; CardCanvas tab; float wide;

        public static CaseDesk Ensure()
        {
            if (Instance == null) Instance = new GameObject("Case Desk").AddComponent<CaseDesk>();
            return Instance;
        }

        public static void CloseAll() { if (Instance != null) { Instance.Close(); Instance.Tab(false); } }

        // ---------------------------------------------------------------- what the shift calls

        /// <summary>The scene this desk is about. The book is null until the scene is worked.</summary>
        public void About(CrimeScene at, CaseBook open) { if (scene != at || book != open) { scene = at; book = open; tabCount = -1; } }

        /// <summary>The small NOTEBOOK key on the street, while there is a case and nothing else is up.</summary>
        public void Tab(bool on)
        {
            on &= scene != null && Mode == Shut && !StoryCard.Showing && !JobStage.Active;
            if (!on) { if (tab != null) tab.gameObject.SetActive(false); return; }
            if (tab == null) tab = CardCanvas.Make(transform, "Notebook Key", 40);
            tab.gameObject.SetActive(true);
            int n = Found().Count;
            if (n != tabCount || Mathf.Abs(tab.Wide - tabWide) > 1f)
            {
                tab.Clear(); tabCount = n; tabWide = tab.Wide;
                tab.Key(tab.Root, "NOTEBOOK  " + n, tabWide * 0.5f - 232f, 84f, 224f, 56f, book != null ? Amber : Paper, () => OpenNotes(book != null));
                tab.Key(tab.Root, "LOOK CLOSER", tabWide * 0.5f + 8f, 84f, 224f, 56f, new Color(0.35f, 0.85f, 0.95f), () => CaseVision.Look(scene));
            }
            tab.Taps();
            var k = Keyboard.current; if (k != null && k.nKey.wasPressedThisFrame) OpenNotes(book != null); if (k != null && k.vKey.wasPressedThisFrame) CaseVision.Look(scene);
        }
        int tabCount = -1; float tabWide;

        /// <summary>Open the notebook. With bring, the three can be brought in.</summary>
        public void OpenNotes(bool bring)
        {
            if (scene == null || Mode != Shut) return;
            canBring = bring && book != null; peek = false; Hold(); Go(Notes);
        }

        public void OpenTalk() { Done = false; Replying = false; last = ""; Go(Talk); }

        public void Close()
        {
            Mode = Shut; Release();
            if (View != null) { Destroy(View.gameObject); View = null; }
        }

        int callA, callB; bool callBig; public int First => callA; public int Second => callB; System.Action<int> took;

        /// <summary>Dispatch: two calls, and the big one when it is ready. The one he takes comes back by its kind (-1 for the big one).</summary>
        public void OpenCalls(int a, int b, bool big, System.Action<int> then) { if (Mode != Shut) return; callA = a; callB = b; callBig = big; took = then; Hold(); Go(Calls); }

        // kept between visits
        const string Key = "case.memory"; static bool read;
        public static void Keep() { PlayerPrefs.SetString(Key, CaseMemory.Pack()); PlayerPrefs.Save(); }
        public static void Forget() { PlayerPrefs.DeleteKey(Key); CaseMemory.Reset(); }
        void Awake() { if (!read) { read = true; CaseMemory.Unpack(PlayerPrefs.GetString(Key, "")); } }

        // ---------------------------------------------------------------- what the player (or a test) does

        public void Take(int kind) { if (Mode != Calls) return; var t = took; took = null; Close(); t?.Invoke(kind); }

        public void Bring(int who) { if (Mode != Notes || !canBring || book.Talk != null || !book.Open(who)) return; book.Bring(who); Close(); }
        public void Cross(int who) { if (book == null || who < 0 || who > 2 || book.Cleared[who]) return; book.Crossed[who] = !book.Crossed[who]; Draw(); }
        public void Answer(int pick)
        {
            if (Mode != Talk || Replying || book?.Talk == null || book.Talk.State != CaseTalk.Talking) return;
            if (pick == Claim.Accuse) { Go(Pick); return; }
            book.Talk.Answer(pick); Said();
        }
        public void Show(int item) { if (Mode != Pick || book?.Talk == null || scene.Work == null || item < 0 || item >= scene.Work.Done.Length || !scene.Work.Done[item]) return; book.Talk.Show(item); Said(); }
        public void Decide(bool charge) { if (Mode != Talk || Replying || book?.Talk == null) return; book.Talk.Decide(charge); if (book.Talk.State != CaseTalk.Ending) Said(); else Draw(); }
        public void Finish(int choice) { if (Mode != Talk || Replying || book?.Talk == null) return; book.Talk.Finish(choice); taught = true; Said(); }
        public void Next() { if (Mode != Talk || !Replying) return; Replying = false; if (book?.Talk == null || book.Talk.State == CaseTalk.Over) { Done = true; return; } Draw(); }
        void ShowBoard() { if (Mode == Notes) Go(Board); }
        public void Back() { if (Mode == Board) Go(Notes); else if (Mode == Pick) Go(Talk); else if (Mode == Notes && peek) { peek = false; Go(Talk); } else if (Mode == Notes) Close(); }
        void Peek() { if (Mode != Talk) return; peek = true; canBring = false; Go(Notes); }

        string last = ""; static bool taught;
        void Said() { last = book.Talk.Reply; Replying = true; Go(Talk); }

        /// <summary>The camera goes in on the face a moment after something is said.</summary>
        public bool OnFace => !Replying && (Mode == Pick || Mode == Talk && age > 0.8f);

        /// <summary>For the room: how the suspect is holding up (JobStage reads it into the pose).</summary>
        public int Mood
        {
            get
            {
                var t = book?.Talk; if (t == null) return JobStage.Steady;
                if (Replying) return t.Event == CaseTalk.Right ? (t.Broken > 0 && t.At > 0 && t.Said[t.At - 1].Answer == Claim.Accuse ? JobStage.Caught : JobStage.Steady) : t.Event == CaseTalk.Wrong ? JobStage.Cocky : JobStage.Uneasy;
                if (t.State == CaseTalk.Verdict || t.State == CaseTalk.Ending) return t.Guilty ? JobStage.Caught : JobStage.Steady;
                return t.Now != null && t.Now.Shifty ? JobStage.Uneasy : JobStage.Steady;
            }
        }

        // ---------------------------------------------------------------- the town waits while the notebook is open

        void Hold()
        {
            if (held) return; held = true;
            scale = Time.timeScale; if (!ShiftSync.RemoteCity) Time.timeScale = 0f;
            var s = GameSession.Instance; player = s != null ? s.player : null;
            if (player != null) { input = player.inputEnabled; player.inputEnabled = false; }
            var go = GameObject.Find("HUD"); hud = go != null ? go.GetComponentInParent<Canvas>() : null; if (hud != null) hud.enabled = false;
        }

        void Release()
        {
            if (!held) return; held = false;
            Time.timeScale = scale <= 0f ? 1f : scale;
            if (player != null) { var s = GameSession.Instance; if (s == null || !s.IsDown) player.inputEnabled = input; }
            if (hud != null) hud.enabled = true;
        }

        void OnDestroy() { Release(); if (Instance == this) Instance = null; }

        void Update()
        {
            if (Mode == Shut || View == null) return;
            age += Time.unscaledDeltaTime;
            if (Mathf.Abs(View.Wide - wide) > 1f) Draw();
            // a tap meant for the street does not land on the page
            if (age > 0.25f) View.Taps();
        }

        // ---------------------------------------------------------------- drawing

        void Go(int mode) { Mode = mode; age = 0f; Draw(); }

        List<int> Found()
        {
            var l = new List<int>(); if (scene == null || scene.Work == null) return l;
            for (int i = 0; i < scene.Work.Done.Length; i++) if (scene.Work.Done[i]) l.Add(i);
            return l;
        }

        void Draw()
        {
            if (View == null) View = CardCanvas.Make(transform, "Case Desk Canvas", 60);
            View.Clear(); wide = View.Wide;
            if (Mode == Talk) DrawTalk(); else if (Mode == Calls) DrawCalls(); else if (Mode == Board) DrawBoard(); else DrawBook(Mode == Pick);
        }

        void DrawBook(bool picking)
        {
            var r = View.Root; View.Full(Night); float w = wide, left = picking ? w - 88f : Mathf.Min(620f, w * 0.44f);
            View.Words(r, picking ? "WHICH CLUE PROVES IT?" : "THE NOTEBOOK", 44, 22, left, 54, 48, picking ? Amber : White, TextAnchor.MiddleLeft, true);
            View.Words(r, picking ? book.Talk.Now.Says : IncidentKind.Name(scene.Incident.Kind).ToUpperInvariant() + "   " + Found().Count + " OF " + scene.Setup.Items.Length + " CLUES", 44, 74, left, 30, 23, new Color(0.72f, 0.75f, 0.8f), TextAnchor.MiddleLeft, false);
            // the page
            var found = Found(); float top = 116f, room = 488f; View.Block(r, 44, top, left, room, Paper);
            string tip = book != null ? book.Tip : ""; int rows = Mathf.Max(6, found.Count + (tip.Length > 0 && !picking ? 1 : 0)); float h = room / rows, y = top;
            if (found.Count == 0) View.Words(r, "Nothing yet. Work the scene.", 66, top + 8, left - 44, h, 25, Soft, TextAnchor.MiddleLeft, false);
            if (tip.Length > 0 && !picking) { View.Words(r, tip, 66, y, left - 44, h, 24, new Color(0.12f, 0.35f, 0.3f), TextAnchor.MiddleLeft, false); y += h; }
            foreach (int i in found)
            {
                int n = i; var row = View.Block(r, 52, y + 3, left - 16, h - 6, picking ? new Color(0.99f, 0.97f, 0.9f) : new Color(0f, 0f, 0f, 0f));
                View.Words(row.transform, scene.Setup.Items[i].Line, 16, 0, left - 48, h - 6, 25, Ink, TextAnchor.MiddleLeft, false);
                if (!picking) View.Block(r, 62, y + h - 1, left - 36, 1.5f, new Color(0f, 0f, 0f, 0.14f)); else View.Hot(row.rectTransform, () => Show(n));
                y += h;
            }
            if (!picking) DrawPeople(44 + left + 26, w - 44);
            View.Key(r, picking ? "NOT YET" : peek ? "BACK TO THE ROOM" : "CLOSE", 44, 626, picking || !peek ? 230 : 330, 64, new Color(0.8f, 0.82f, 0.85f), Back);
            if (!picking && !peek) View.Key(r, "THE BOARD  " + CaseMemory.Board.Count, w - 284, 626, 240, 64, Paper, ShowBoard);
            if (!picking && !peek) View.Words(r, canBring ? "Each clue clears somebody. Who is left?" : "Finish the scene, then bring somebody in.", 300, 626, w - 604, 64, 25, Amber, TextAnchor.MiddleLeft, false);
        }

        void DrawCalls()
        {
            var r = View.Root; View.Full(Night); float w = wide; int n = callBig ? 3 : 2; float gap = 26f, cw = Mathf.Min(560f, (w - 88f - gap * (n - 1)) / n), x = (w - cw * n - gap * (n - 1)) * 0.5f;
            View.Words(r, "DISPATCH", 44, 26, 600, 56, 50, White, TextAnchor.MiddleLeft, true); View.Words(r, callBig ? "Two calls came in. And the board is finished." : "Two calls came in. Which one do you take?", 44, 82, w - 88, 34, 26, Amber, TextAnchor.MiddleLeft, false);
            for (int i = 0; i < n; i++)
            {
                int kind = i == 0 ? callA : i == 1 ? callB : -1; var c = View.Block(r, x + i * (cw + gap), 146, cw, 420, kind < 0 ? new Color(0.20f, 0.10f, 0.08f) : new Color(0.09f, 0.12f, 0.17f)).transform; View.Block(c, 0, 0, cw, 7, kind < 0 ? Red : StoryCard.Blue);
                string crew = Suspects.CrewNames[CaseMemory.BigCrew]; var call = kind < 0 ? new[] { "The " + crew, "Every case you closed sold to the same people. You know the door now." } : SceneSetup.Call(kind);
                View.Words(c, kind < 0 ? "THE BIG ONE" : IncidentKind.Name(kind).ToUpperInvariant(), 26, 26, cw - 52, 60, 52, White, TextAnchor.MiddleLeft, true); View.Words(c, call[0], 26, 92, cw - 52, 34, 25, new Color(0.72f, 0.75f, 0.8f), TextAnchor.MiddleLeft, false);
                View.Words(c, call[1], 26, 142, cw - 52, 130, 31, White, TextAnchor.UpperLeft, false); View.Words(c, kind < 0 ? "Go in with SWAT. Cuffs only." : "Work the scene, then work out who.", 26, 280, cw - 52, 34, 22, new Color(0.72f, 0.75f, 0.8f), TextAnchor.MiddleLeft, false);
                View.Key(c, kind < 0 ? "SERVE THE WARRANT" : "TAKE IT", 26, 330, cw - 52, 68, kind < 0 ? Red : Amber, () => Take(kind));
            }
        }

        /// <summary>Everybody he closed a case on, and where the lines run.</summary>
        void DrawBoard()
        {
            var r = View.Root; View.Full(new Color(0.16f, 0.105f, 0.06f, 0.97f)); float w = wide; var pins = CaseMemory.Board; int n = Mathf.Max(CaseMemory.Lines, pins.Count); float cw = Mathf.Min(220f, (w - 88f) / n - 18f), x = (w - n * (cw + 18f) + 18f) * 0.5f;
            View.Words(r, "THE BOARD", 44, 22, 600, 56, 50, White, TextAnchor.MiddleLeft, true); View.Words(r, CaseMemory.BigReady ? "The lines meet. Dispatch will have the big one for you." : "Close " + (CaseMemory.Lines - pins.Count) + " more and the lines will meet.", 44, 78, w - 88, 32, 25, Amber, TextAnchor.MiddleLeft, false);
            for (int i = 0; i < n; i++)
            {
                float px = x + i * (cw + 18f); bool has = i < pins.Count; var mid = new Vector2(px + cw * 0.5f, 400f); String(r, mid, new Vector2(w * 0.5f, 508f), has ? Red : new Color(1f, 1f, 1f, 0.10f));
                var c = View.Block(r, px, 130, cw, 270, has ? Paper : new Color(0f, 0f, 0f, 0.22f)).transform; if (!has) { View.Words(c, "?", 0, 60, cw, 130, 110, new Color(1f, 1f, 1f, 0.2f), TextAnchor.MiddleCenter, true); continue; }
                var who = Suspects.All[pins[i].Person]; float f = Mathf.Min(cw - 24f, 168f); View.Face(c, FaceOf(who.Look), (cw - f) * 0.5f, 12, f, f); View.Words(c, who.Name.ToUpperInvariant(), 8, 184, cw - 16, 34, 30, Ink, TextAnchor.MiddleCenter, true); View.Words(c, Cap(IncidentKind.Name(pins[i].Kind)), 8, 220, cw - 16, 36, 21, Soft, TextAnchor.MiddleCenter, false);
            }
            var top = View.Block(r, w * 0.5f - 190f, 500, 380, 84, CaseMemory.BigReady ? Red : new Color(0.1f, 0.07f, 0.05f)).transform; View.Words(top, CaseMemory.BigReady ? "THE " + Suspects.CrewNames[CaseMemory.BigCrew].ToUpperInvariant() : "WHO IS BUYING?", 10, 0, 360, 84, 46, White, TextAnchor.MiddleCenter, true);
            View.Key(r, "BACK", 44, 626, 230, 64, new Color(0.8f, 0.82f, 0.85f), Back); if (CaseMemory.Bosses > 0) View.Words(r, "Doors at the top: " + CaseMemory.Bosses, 300, 626, 500, 64, 25, Amber, TextAnchor.MiddleLeft, false);
        }

        void String(Transform on, Vector2 a, Vector2 b, Color c) { var d = b - a; var l = View.Block(on, a.x, a.y, d.magnitude, 3.5f, c).rectTransform; l.pivot = new Vector2(0f, 0.5f); l.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg); }

        void DrawPeople(float x0, float x1)
        {
            var r = View.Root; var s = scene.Setup; float gap = 16f, cw = (x1 - x0 - gap * 2f) / 3f;
            View.Words(r, "WHO COULD IT BE", x0, 22, x1 - x0, 54, 40, White, TextAnchor.MiddleLeft, true); View.Words(r, "From the patrol log, last night", x0, 74, x1 - x0, 30, 23, new Color(0.72f, 0.75f, 0.8f), TextAnchor.MiddleLeft, false);
            for (int i = 0; i < 3; i++)
            {
                int who = i; var c = Suspects.All[s.People[i]]; float x = x0 + i * (cw + gap); bool cleared = book != null && book.Cleared[i], crossed = book != null && book.Crossed[i], off = cleared || crossed;
                var card = View.Block(r, x, 116, cw, 488, new Color(0.09f, 0.12f, 0.17f)); var t = card.transform; View.Block(t, 0, 0, cw, 6, Crews[c.Crew]);
                float face = Mathf.Min(cw - 20f, 176f); View.Face(t, FaceOf(c.Look), (cw - face) * 0.5f, 14, face, face);
                if (off) View.Block(t, (cw - face) * 0.5f, 14, face, face, new Color(0.03f, 0.05f, 0.08f, 0.72f));
                var dim = off ? new Color(0.5f, 0.53f, 0.57f) : White;
                View.Words(t, c.Name.ToUpperInvariant(), 8, 194, cw - 16, 36, 32, dim, TextAnchor.MiddleCenter, true); View.Words(t, Suspects.CrewNames[c.Crew], 8, 228, cw - 16, 26, 21, off ? dim : Color.Lerp(Crews[c.Crew], Color.white, 0.25f), TextAnchor.MiddleCenter, false);
                string log = Cap(Fact.Places[s.Night[i, Fact.Place]]) + "\n" + Fact.Wears[s.Night[i, Fact.Shoes]] + "\n" + Cap(Fact.Cars[s.Night[i, Fact.Car]]);
                View.Words(t, log, 8, 258, cw - 16, 104, 25, dim, TextAnchor.MiddleCenter, false);
                int heat = CaseMemory.Heat(c.Crew);
                View.Words(t, cleared ? "CLEARED" : heat > 0 ? "SORE AT YOU" : "", 8, 362, cw - 16, 34, 26, cleared ? Good : Red, TextAnchor.MiddleCenter, true);
                if (!canBring || cleared) continue;
                View.Key(t, crossed ? "PUT BACK" : "CROSS OFF", 12, 398, cw - 24, 38, new Color(0.45f, 0.49f, 0.55f), () => Cross(who));
                if (!crossed) View.Key(t, "BRING IN", 12, 442, cw - 24, 40, Amber, () => Bring(who));
            }
        }

        static string Cap(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        void DrawTalk()
        {
            var r = View.Root; var t = book != null ? book.Talk : null; if (t == null) return; float w = wide;
            // over the picture: who this is, how much patience is left, and the notebook
            View.Words(r, t.Card.Name.ToUpperInvariant(), 44, 18, 500, 48, 42, White, TextAnchor.MiddleLeft, true); View.Words(r, Suspects.CrewNames[t.Card.Crew], 44, 62, 500, 26, 22, Color.Lerp(Crews[t.Card.Crew], Color.white, 0.25f), TextAnchor.MiddleLeft, false);
            if (t.State == CaseTalk.Talking || t.Outcome == CaseTalk.Lawyer)
            {
                View.Words(r, "UNTIL THE LAWYER", w * 0.5f - 190f, 22, 200, 28, 24, new Color(0.8f, 0.82f, 0.86f), TextAnchor.MiddleRight, true);
                for (int i = 0; i < CaseTalk.Patience; i++) View.Block(r, w * 0.5f + 24 + i * 34, 27, 24, 18, i < t.Left ? Amber : new Color(1f, 1f, 1f, 0.16f));
            }
            if (!Replying) View.Key(r, "NOTEBOOK", w - 234, 20, 190, 50, Paper, Peek);

            var box = View.Block(r, 24, 436, w - 48, 264, new Color(0.02f, 0.04f, 0.08f, 0.86f)).transform; float bw = w - 48;
            if (Replying)
            {
                View.Block(box, 0, 0, 7, 264, t.Event == CaseTalk.Wrong ? Red : t.Event == CaseTalk.Close ? Amber : Good);
                View.Words(box, last, 36, 18, bw - 72, 146, 32, White, TextAnchor.MiddleLeft, false); View.Key(box, "NEXT", bw - 264, 178, 236, 66, Amber, Next); return;
            }
            if (t.State == CaseTalk.Verdict)
            {
                View.Words(box, "That is everything. Is it " + t.Card.First + "?", 36, 14, bw - 72, 44, 32, White, TextAnchor.MiddleLeft, false);
                View.Words(box, t.Broken > 0 ? "You caught " + t.Broken + (t.Broken == 1 ? " lie" : " lies") + " with what was at the scene." : "You did not catch a single lie.", 36, 60, bw - 72, 34, 24, new Color(0.75f, 0.78f, 0.83f), TextAnchor.MiddleLeft, false);
                float k = (bw - 90f) * 0.5f; View.Key(box, "CHARGE " + t.Card.First.ToUpperInvariant(), 36, 140, k, 92, Red, () => Decide(true)); View.Key(box, "LET " + t.Card.First.ToUpperInvariant() + " GO", 54 + k, 140, k, 92, new Color(0.8f, 0.82f, 0.85f), () => Decide(false)); return;
            }
            if (t.State == CaseTalk.Ending)
            {
                View.Words(box, "\"Why?\"", 36, 8, bw - 72, 30, 23, Amber, TextAnchor.MiddleLeft, false); View.Words(box, t.Reply, 36, 38, bw - 72, 70, 31, White, TextAnchor.MiddleLeft, false);
                Say(box, bw, 0, "ARREST", "\"Turn around. Hands behind you.\"", Red, () => Finish(CaseTalk.Arrest)); Say(box, bw, 1, "MAKE IT RIGHT", scene.Setup.Kind == IncidentKind.Tagging ? "\"Paint it back, and say sorry.\"" : "\"Give it all back, and say sorry.\"", Good, () => Finish(CaseTalk.MakeGood)); Say(box, bw, 2, "INFORMANT", "\"You owe me one. I'll call.\"", Amber, () => Finish(CaseTalk.Inform)); return;
            }
            var c = t.Now; if (c == null) return;
            View.Words(box, "You: \"" + c.Ask + "\"", 36, 8, bw - 72, 30, 23, Amber, TextAnchor.MiddleLeft, false); View.Words(box, c.Says, 36, 38, bw - 72, 52, 35, White, TextAnchor.MiddleLeft, false);
            View.Words(box, t.Card.Say(c.Shifty ? Away[(t.At + t.Who) % Away.Length] : Straight[(t.At + t.Who) % Straight.Length]) + (taught ? "" : "   Eyes on you: Truth. Eyes away: Doubt, or Accuse if a clue proves it."), 36, 90, bw - 72, 26, 21, new Color(0.72f, 0.75f, 0.8f), TextAnchor.MiddleLeft, false);
            Say(box, bw, 0, "TRUTH", Claim.Words[0], Good, () => Answer(Claim.Truth)); Say(box, bw, 1, "DOUBT", Claim.Words[1], Amber, () => Answer(Claim.Doubt)); Say(box, bw, 2, "ACCUSE", Claim.Words[2], Red, () => Answer(Claim.Accuse));
        }

        static readonly string[] Straight = { "{He} looks right at you.", "{His} eyes stay on yours.", "{He} doesn't look away." }, Away = { "{He} looks at the door.", "{He} looks down at the table.", "{His} eyes go to the mirror." };

        /// <summary>A button that says what the detective will say.</summary>
        void Say(Transform box, float bw, int i, string name, string words, Color c, System.Action act)
        {
            float gap = 16f, k = (bw - 72f - gap * 2f) / 3f; var b = View.Block(box, 36 + i * (k + gap), 130, k, 112, new Color(0.13f, 0.16f, 0.22f)); b.name = name;
            View.Block(b.transform, 0, 0, k, 6, c); View.Words(b.transform, name, 14, 12, k - 28, 46, 40, c, TextAnchor.MiddleCenter, true); View.Words(b.transform, words, 10, 60, k - 20, 44, 23, White, TextAnchor.MiddleCenter, false); View.Hot(b.rectTransform, act);
        }

        static readonly Dictionary<string, Sprite> faces = new();
        public static Sprite FaceOf(string look)
        {
            if (faces.TryGetValue(look, out var had) && had != null) return had;
            var data = Resources.Load<TextAsset>("face-" + look); if (data == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "face-" + look, wrapMode = TextureWrapMode.Clamp }; if (!tex.LoadImage(data.bytes, true)) return null;
            return faces[look] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
    }
}
