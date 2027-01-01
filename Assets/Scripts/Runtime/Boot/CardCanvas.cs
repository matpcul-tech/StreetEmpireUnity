// A canvas for full screen cards: the two sides on the title and the story's cards in town. It sizes by height (720 units tall on every
// phone), stays inside the safe area, and reads its own taps, so it needs no event system in the scene it opens in.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StreetEmpire.Boot
{
    public class CardCanvas : MonoBehaviour
    {
        public const float Tall = 720f;
        public Canvas Canvas { get; private set; }
        /// <summary>The safe area. Positions are from its top left, y down.</summary>
        public RectTransform Root { get; private set; }
        RectTransform screen; CanvasGroup group; Font display, plain;
        readonly List<(RectTransform at, Action act)> keys = new();
        int pressed = -1; Rect safe;

        public float Alpha { get => group.alpha; set => group.alpha = value; }
        /// <summary>Width of the safe area in card units.</summary>
        public float Wide { get { Fit(); return Root.rect.width; } }

        public static CardCanvas Make(Transform parent, string name, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var c = go.AddComponent<CardCanvas>();
            c.Canvas = go.AddComponent<Canvas>(); c.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; c.Canvas.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1560f, Tall); s.matchWidthOrHeight = 1f;
            c.group = go.AddComponent<CanvasGroup>();
            c.display = Resources.Load<Font>("Fonts/BebasNeue-Regular"); c.plain = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (c.display == null) c.display = c.plain;
            c.screen = c.Stretch("Screen", go.transform); c.Root = c.Stretch("Safe", go.transform);
            Canvas.ForceUpdateCanvases(); c.Fit();
            return c;
        }

        RectTransform Stretch(string name, Transform parent)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform; r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        void Fit()
        {
            var sa = Screen.safeArea; if (sa == safe || Screen.width < 1 || Screen.height < 1) return;
            safe = sa;
            Root.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height); Root.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        }

        RectTransform At(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
            return r;
        }

        /// <summary>A color over the whole screen, notch and all.</summary>
        public void Full(Color c) { var i = Stretch("Fill", screen).gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; }

        /// <summary>The dark side behind the words.</summary>
        public void Shade()
        {
            var r = Stretch("Shade", screen); r.anchorMax = new Vector2(0.75f, 1f);
            var i = r.gameObject.AddComponent<RawImage>(); i.texture = MenuTheme.LeftFade(); i.raycastTarget = false;
        }

        /// <summary>A picture that fills the screen without stretching.</summary>
        public void Picture(Texture t)
        {
            if (t == null) return;
            var i = Stretch("Picture", screen).gameObject.AddComponent<RawImage>(); i.texture = t; i.raycastTarget = false;
            float want = Screen.width / (float)Mathf.Max(1, Screen.height), has = t.width / (float)t.height;
            i.uvRect = want > has ? new Rect(0f, (1f - has / want) / 2f, 1f, has / want) : new Rect((1f - want / has) / 2f, 0f, want / has, 1f);
        }

        public Image Block(Transform parent, float x, float y, float w, float h, Color c) { var i = At(parent, "Block", x, y, w, h).gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i; }

        public Text Words(Transform parent, string text, float x, float y, float w, float h, int size, Color c, TextAnchor anchor, bool big)
        {
            var t = At(parent, "Words", x, y, w, h).gameObject.AddComponent<Text>();
            t.font = big ? display : plain; t.fontSize = size; t.color = c; t.alignment = anchor; t.text = text; t.raycastTarget = false; t.lineSpacing = big ? 1f : 1.12f;
            // a long line shrinks to its box rather than running off a narrow phone
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(12, size / 2); t.resizeTextMaxSize = size;
            return t;
        }

        public void Face(Transform parent, Sprite s, float x, float y, float w, float h)
        {
            if (s == null) return;
            var r = At(parent, "Face", x + w * 0.5f, y + h * 0.5f, w, h); r.pivot = new Vector2(0.5f, 0.5f);   // a kept aspect sits on the pivot
            var i = r.gameObject.AddComponent<Image>(); i.sprite = s; i.preserveAspect = true; i.raycastTarget = false;
        }

        public RectTransform Key(Transform parent, string label, float x, float y, float w, float h, Color c, Action act)
        {
            var b = Block(parent, x, y, w, h, c); b.name = label;
            Words(b.transform, label, 14, 0, w - 28, h, Mathf.RoundToInt(h * 0.56f), Color.black, TextAnchor.MiddleCenter, true);
            keys.Add((b.rectTransform, act));
            return b.rectTransform;
        }

        /// <summary>Makes an area a button with no look of its own.</summary>
        public void Hot(RectTransform r, Action act) => keys.Add((r, act));

        /// <summary>Call once a frame while the buttons work. A tap counts when it goes down and comes up on the same button.</summary>
        public void Taps()
        {
            var p = Pointer.current; if (p == null) return;
            var at = p.position.ReadValue();
            if (p.press.wasPressedThisFrame) pressed = Over(at);
            if (!p.press.wasReleasedThisFrame) return;
            int up = Over(at), down = pressed; pressed = -1;
            if (up >= 0 && up == down) keys[up].act();
        }

        int Over(Vector2 at)
        {
            var cam = Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera;
            for (int i = keys.Count - 1; i >= 0; i--)
                if (keys[i].at != null && keys[i].at.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(keys[i].at, at, cam)) return i;
            return -1;
        }

        /// <summary>Takes everything off, for a card that lays itself out again at a new width.</summary>
        public void Clear()
        {
            keys.Clear(); pressed = -1;
            foreach (var r in new[] { screen, Root })
                for (int i = r.childCount - 1; i >= 0; i--) { var c = r.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
        }

        void LateUpdate() => Fit();
    }
}
