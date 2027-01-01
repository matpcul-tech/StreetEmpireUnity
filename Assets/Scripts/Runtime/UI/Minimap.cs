// The round radar from the web game (main.js drawRadar): 80 m out from the player to the rim, turned with the
// camera so straight ahead is up. Dark green ground (#2a332b), grey streets 14 m wide with dashed yellow center
// lines, blocks tinted by crew (Locals #aaa at 35%, yours in the chosen crew color at 60% with a light edge) and the capture
// ring in each; people as crew dots, officers and cruisers flashing red and blue, Unc as a big yellow dot
// (and his letter at the rim when he is off the map) while his job is on offer, the job marker as a yellow dot
// held at the rim, the player as a white arrow, and N on the rim.
using System.Collections.Generic;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.UI
{
    public class Minimap : MonoBehaviour
    {
        [Header("Baked by GameBuilder")]
        public Vector2 worldMin, worldSize;          // the map texture covers this (Unity x and z)
        public float[] streetX, streetZ; public Vector2 spanX, spanZ;
        public Vector3[] blocks; public bool[] yours; public float blockSize = 40f;
        public Transform unc; public MissionRunner job;
        /// <summary>Set by TurfWar: a dot in the owner's color on each block of the turf map.</summary>
        [System.NonSerialized] public Vector3[] turfAt; [System.NonSerialized] public Color[] turfColor;
        [Header("Parts")]
        public RectTransform frame, map; public RawImage mapImage; public Image arrow, frameImage, rimImage; public Text north, uncLetter;
        public float rimMeters = 80f;

        readonly List<Image> dots = new(); readonly List<Health> people = new();
        float scanT; int used;
        static readonly Color Ground = new Color32(0x2a, 0x33, 0x2b, 255), Road = new Color32(0x7a, 0x7a, 0x7a, 255),
            Locals = new Color32(0xaa, 0xaa, 0xaa, 255),
            Gold = new Color32(0xff, 0xcc, 0x33, 255), CopRed = new Color32(0xff, 0x22, 0x22, 255), CopBlue = new Color32(0x22, 0x66, 0xff, 255),
            CallOrange = new Color32(0xff, 0x7a, 0x1a, 255), CallDim = new Color32(0xff, 0xff, 0xff, 255);
        /// <summary>Fill used for blocks you held when the map was drawn. Follows the crew you picked.</summary>
        public Color PlayerTint = new Color32(0xff, 0x8a, 0x1a, 255);

        void Start()
        {
            if (frameImage) frameImage.sprite = HudArt.Circle();
            if (rimImage) rimImage.sprite = HudArt.Circle();
            if (arrow) arrow.sprite = HudArt.Arrow();
            Swap(Draw(512));
        }

        /// <summary>Owned blocks use this color the next time the ground is drawn.</summary>
        public void UseTint(Color tint)
        {
            PlayerTint = tint;
            Swap(Draw(512));
        }

        void Swap(Texture2D next)
        {
            if (mapImage == null)
            {
                if (next != null) Destroy(next);
                return;
            }
            var old = mapImage.texture;
            mapImage.texture = next;
            if (old is Texture2D tex && tex.hideFlags == HideFlags.HideAndDontSave && tex != next)
                Destroy(tex);
        }

        float PxPerMeter => frame.rect.width / 2f / rimMeters;

        Texture2D Draw(int n)
        {
            var px = new Color32[n * n];
            float mpp = worldSize.x / n;
            Color edge = Color.Lerp(PlayerTint, Color.white, 0.45f);
            Vector2 W(int x, int y) => worldMin + new Vector2((x + 0.5f) * mpp, (y + 0.5f) * mpp);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = W(x, y); Color c = Ground;
                    for (int i = 0; blocks != null && i < blocks.Length; i++)
                    {
                        var d = new Vector2(Mathf.Abs(p.x - blocks[i].x), Mathf.Abs(p.y - blocks[i].z)); float h = blockSize / 2f;
                        if (d.x > h || d.y > h) continue;
                        bool mine = yours != null && i < yours.Length && yours[i];
                        c = Color.Lerp(Ground, mine ? PlayerTint : Locals, mine ? 0.6f : 0.35f);
                        if (h - Mathf.Max(d.x, d.y) < 1.6f) c = mine ? edge : Color.Lerp(c, Color.black, 0.6f);
                        float ring = Mathf.Abs(d.magnitude - 5f);
                        if (ring < 0.9f) c = mine ? PlayerTint : Locals;
                    }
                    bool road = false, line = false;
                    foreach (var sx in streetX) if (Mathf.Abs(p.x - sx) < 7f && p.y > spanZ.x - 7f && p.y < spanZ.y + 7f) { road = true; line |= Mathf.Abs(p.x - sx) < 0.6f && Mathf.Repeat(p.y, 8f) < 4f; }
                    foreach (var sz in streetZ) if (Mathf.Abs(p.y - sz) < 7f && p.x > spanX.x - 7f && p.x < spanX.y + 7f) { road = true; line |= Mathf.Abs(p.y - sz) < 0.6f && Mathf.Repeat(p.x, 8f) < 4f; }
                    if (road) c = line ? Color.Lerp(Road, new Color(1f, 0.82f, 0.31f), 0.55f) : Road;
                    px[y * n + x] = c;
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        Image Dot()
        {
            if (used < dots.Count) { var d0 = dots[used++]; d0.enabled = true; return d0; }
            var go = new GameObject("Dot", typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(frame, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            var img = go.AddComponent<Image>(); img.sprite = HudArt.Circle(); img.raycastTarget = false;
            dots.Add(img); used++; return img;
        }

        /// <summary>A world point on the radar (pixels from its center), straight ahead of the camera up.</summary>
        Vector2 ToRadar(Vector3 world, Vector3 player, float yaw)
        {
            var d = new Vector2(world.x - player.x, world.z - player.z) * PxPerMeter;
            float a = yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
        }

        void Put(Vector2 at, Color col, float size, bool clampToRim, bool outline)
        {
            float rim = frame.rect.width / 2f - 14f;
            if (at.magnitude > rim) { if (!clampToRim) return; at = at.normalized * rim; }
            if (outline) { var o = Dot(); o.color = Color.black; o.rectTransform.anchoredPosition = at; o.rectTransform.sizeDelta = Vector2.one * (size + 4f); o.transform.SetAsLastSibling(); }
            var d = Dot(); d.color = col; d.rectTransform.anchoredPosition = at; d.rectTransform.sizeDelta = Vector2.one * size; d.transform.SetAsLastSibling();
        }

        readonly List<Image> strokes = new();
        /// <summary>The way to the goal over the streets (JobRoute), and the goal itself held on the rim.</summary>
        void DrawRoute(Vector3 player, float yaw)
        {
            var way = JobRoute.Way; int n = 0; float reach = frame.rect.width * 0.6f;
            if (JobRoute.HasGoal)
                for (int i = 0; i + 1 < way.Count; i++)
                {
                    Vector2 a = ToRadar(way[i], player, yaw), b = ToRadar(way[i + 1], player, yaw), d = b - a; float len = d.magnitude;
                    if (len < 0.5f) continue;
                    float near = Mathf.Clamp(-Vector2.Dot(a, d) / (len * len), 0f, 1f); if ((a + d * near).magnitude > reach) continue;
                    if (n == strokes.Count)
                    {
                        var r = (RectTransform)new GameObject("Route", typeof(RectTransform)).transform; r.SetParent(frame, false); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                        r.SetSiblingIndex(map.GetSiblingIndex() + 1); var img = r.gameObject.AddComponent<Image>(); img.color = Gold; img.raycastTarget = false; strokes.Add(img);
                    }
                    var s = strokes[n++]; s.enabled = true; s.rectTransform.anchoredPosition = (a + b) * 0.5f; s.rectTransform.sizeDelta = new Vector2(len + 8f, 8f);
                    s.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                }
            for (; n < strokes.Count; n++) strokes[n].enabled = false;
        }

        readonly List<PlayerPose> playerPoses = new(); readonly List<bool> playerFresh = new();
        static readonly Color[] CrewTints = { Color.white, new Color32(0xe8, 0x3b, 0x3b, 255), new Color32(0x3b, 0x82, 0xf6, 255), new Color32(0xff, 0x8a, 0x1a, 255), new Color32(0xf2, 0xc1, 0x2e, 255) };
        static Color CrewTint(ulong id)
        {
            for (int i = 0; i < ShiftSync.RemoteCount && i < ShiftSync.Remotes.Length; i++) if (ShiftSync.Remotes[i].Id == id) return CrewTints[Mathf.Clamp(ShiftSync.Remotes[i].Crew, 0, CrewTints.Length - 1)];
            return CrewTints[0];
        }

        void LateUpdate()
        {
            var s = GameSession.Instance; var cam = Camera.main;
            if (s == null || s.player == null || cam == null) return;
            var p = s.player.transform.position; float yaw = cam.transform.eulerAngles.y;
            // the map turns about the player
            map.sizeDelta = worldSize * PxPerMeter;
            map.pivot = new Vector2((p.x - worldMin.x) / worldSize.x, (p.z - worldMin.y) / worldSize.y);
            map.anchoredPosition = Vector2.zero; map.localEulerAngles = new Vector3(0, 0, yaw);

            for (int i = 0; i < used; i++) dots[i].enabled = false;
            used = 0;
            DrawRoute(p, yaw);
            if ((scanT -= Time.deltaTime) <= 0)
            {
                scanT = 0.5f; people.Clear();
                foreach (var h in FindObjectsByType<Health>(FindObjectsSortMode.None)) if (h.gameObject != s.player.gameObject) people.Add(h);
            }
            for (int i = 0; turfAt != null && turfColor != null && i < turfAt.Length && i < turfColor.Length; i++)
                Put(ToRadar(turfAt[i], p, yaw), turfColor[i], 20f, false, true);
            bool flash = Mathf.FloorToInt(Time.time / 0.2f) % 2 == 0;
            foreach (var h in people)
            {
                if (h == null || h.Down) continue;
                bool cop = h.GetComponent<Cop>() != null;
                Put(ToRadar(h.transform.position, p, yaw), cop ? (flash ? CopRed : CopBlue) : Locals, cop ? 10f : 8f, false, false);
            }
            // the other players in the room, near or across town, in their crew's color with a dark ring
            if (ShiftSync.HasLocal)
            {
                PlayerSync.Read(Time.unscaledTime, playerPoses, playerFresh);
                for (int i = 0; i < playerPoses.Count; i++) if (playerPoses[i].Id != ShiftSync.LocalId && !playerPoses[i].Down) Put(ToRadar(playerPoses[i].At, p, yaw), CrewTint(playerPoses[i].Id), 15f, false, true);
            }
            foreach (var c in s.cruisers) if (c != null) Put(ToRadar(c.transform.position, p, yaw), flash ? CopBlue : CopRed, 13f, false, false);
            bool offer = job != null && job.Stage == MissionRunner.State.Offered;
            if (unc != null && offer) Put(ToRadar(unc.position, p, yaw), Gold, 20f, false, true);
            if (job != null && (job.Stage == MissionRunner.State.GetBag || job.Stage == MissionRunner.State.ReturnBag))
                Put(ToRadar(job.Target, p, yaw), Gold, 26f, true, true);
            else if (JobRoute.HasGoal && !offer) Put(ToRadar(JobRoute.Goal, p, yaw), Gold, 26f, true, true);
            // a corner call: a mark flashing orange and white where it is, held on the rim when it is off the map
            var calls = StreetCalls.Instance;
            if (calls != null && calls.Now != StreetCalls.Phase.None) Put(ToRadar(calls.Spot, p, yaw), flash ? CallOrange : CallDim, 22f, true, true);
            float rim = frame.rect.width / 2f - 14f;
            if (uncLetter)
            {
                var u = unc != null ? ToRadar(unc.position, p, yaw) : Vector2.zero;
                uncLetter.enabled = offer && u.magnitude > rim;
                if (uncLetter.enabled) uncLetter.rectTransform.anchoredPosition = u.normalized * rim;
            }
            if (north) north.rectTransform.anchoredPosition = ToRadar(p + Vector3.back * 1000f, p, yaw).normalized * (rim + 2f);
            if (arrow) { arrow.rectTransform.localEulerAngles = new Vector3(0, 0, yaw - s.player.transform.eulerAngles.y); arrow.transform.SetAsLastSibling(); }
        }
    }
}
