// New Game's first question: the street or the badge. Same city, two ways through it. The badge side picks the officer too.
using System;
using UnityEngine;

namespace StreetEmpire.Boot
{
    public class SidePicker : MonoBehaviour
    {
        static readonly Color Blue = new Color(0.36f, 0.58f, 1f);
        TitleScreen title; public CardCanvas View { get; private set; }

        public static SidePicker Open(TitleScreen title, Texture backdrop, Func<string, Sprite> face)
        {
            var p = new GameObject("Side Picker").AddComponent<SidePicker>();
            p.title = title;
            p.backdrop = backdrop; p.face = face;
            p.View = CardCanvas.Make(p.transform, "Side Picker Canvas", 60);
            p.Build();
            return p;
        }

        Texture backdrop; Func<string, Sprite> face; float laid;

        public void Build()
        {
            View.Clear();
            laid = View.Wide;
            View.Full(Color.black); View.Picture(backdrop); View.Full(new Color(0f, 0f, 0f, 0.62f));
            float w = View.Wide, gap = 28f, pad = 48f, cw = (w - pad * 2f - gap) / 2f;
            View.Key(View.Root, "BACK", pad, 26, 150, 58, new Color(0.86f, 0.86f, 0.86f), () => title.LeaveSides());
            View.Words(View.Root, "SAME CITY. PICK YOUR SIDE.", pad + 170, 18, w - (pad + 170) * 2f, 76, 64, Color.white, TextAnchor.MiddleCenter, true);
            Side(pad, cw, MenuTheme.Accent, "THE STREET", "One block, one crew. Run the jobs, hold your corners, and make the town yours.");
            Side(pad + cw + gap, cw, Blue, "THE BADGE", "Patrol, detective, SWAT. Work the cases and shut the last door in town.");
            float half = (cw - 48f - 20f) / 2f, x = pad + cw + gap + 24f;
            Who(pad + 24, cw - 48, null, "START ON THE BLOCK", MenuTheme.Accent, () => title.PickStreet());
            View.Face(View.Root, face("orange-rp-m-1"), pad + 24, 300, half, 284);
            View.Face(View.Root, face("orange-rp-f-1"), pad + 24 + half + 20f, 300, half, 284);
            Who(x, half, face("cop-rp-m-1"), "PLAY AS HIM", Blue, () => title.PickBadge(false));
            Who(x + half + 20f, half, face("cop-rp-f-1"), "PLAY AS HER", Blue, () => title.PickBadge(true));
        }

        void Side(float x, float w, Color c, string name, string line)
        {
            View.Block(View.Root, x, 112, w, 576, new Color(0.055f, 0.055f, 0.065f, 0.93f));
            View.Block(View.Root, x, 112, w, 6, c);
            View.Words(View.Root, name, x + 24, 126, w - 48, 84, 76, c, TextAnchor.MiddleLeft, true);
            View.Words(View.Root, line, x + 26, 212, w - 52, 68, 25, new Color(0.9f, 0.89f, 0.86f), TextAnchor.UpperLeft, false);
        }

        void Who(float x, float w, Sprite face, string label, Color c, Action pick)
        {
            var card = View.Block(View.Root, x, 292, w, 372, new Color(0.13f, 0.13f, 0.15f, 1f));
            View.Face(card.transform, face, 0, 8, w, 284);
            View.Block(card.transform, 0, 300, w, 72, c);
            View.Words(card.transform, label, 10, 300, w - 20, 72, 42, Color.black, TextAnchor.MiddleCenter, true);
            View.Hot(card.rectTransform, pick);
        }

        void Update()
        {
            if (View == null) return;
            if (Mathf.Abs(View.Wide - laid) > 2f) Build();   // the phone was turned, or its safe area came in late
            View.Taps();
        }
    }
}
