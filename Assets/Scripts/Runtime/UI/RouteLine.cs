// The way to the job, on the road (Matthew, Dec 28: "the yellow arrow is small and is hard to follow isn't there a better
// way"): gold chevrons along the streets from him to the goal, moving the way he should go, and a tall beam of light where
// it is. The same way is drawn on the radar (Minimap). The goal is the one the marker shows (ObjectiveArrow), so every job,
// mission and online point gets it. It follows the street center lines (StreetRoute), and is worked out again as he moves.
using System.Collections.Generic;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.UI
{
    [DefaultExecutionOrder(980)]
    public class RouteLine : MonoBehaviour
    {
        /// <summary>How much of the way is drawn on the road (m), how close to the goal the line stops, and its height over the
        /// street and over a sidewalk.</summary>
        public const float Shown = 130f, Close = 7f, OverStreet = 0.09f, OverWalk = 0.3f;
        const float Width = 1.7f, Every = 0.2f, Step = 4f;

        static RouteLine instance;
        static readonly List<Vector3> way = new List<Vector3>();
        /// <summary>From him to the goal along the streets; empty when there is no goal or he is at it.</summary>
        public static IReadOnlyList<Vector3> Way => way;
        public bool Drawn => line != null && line.enabled;
        public static RouteLine Instance => instance;

        LineRenderer line, beam; Material lineMat, beamMat; Texture2D chevron; float next; Vector3 planned;
        readonly List<Vector3> pts = new List<Vector3>();

        public static void Ensure()
        {
            if (instance == null) instance = new GameObject("Route Line").AddComponent<RouteLine>();
        }

        void OnDestroy()
        {
            if (instance == this) { instance = null; way.Clear(); }
            if (lineMat != null) Destroy(lineMat); if (beamMat != null) Destroy(beamMat); if (chevron != null) Destroy(chevron);
        }

        void LateUpdate()
        {
            var s = GameSession.Instance;
            bool on = ObjectiveArrow.HasGoal && s != null && s.player != null && s.streetX != null && s.streetX.Length > 0 && s.streetZ != null && s.streetZ.Length > 0;
            if (on && line == null) on = Build();
            if (!on) { way.Clear(); next = 0f; if (line != null) { line.enabled = false; beam.enabled = false; } return; }
            Vector3 me = s.player.transform.position, goal = ObjectiveArrow.Goal;
            float left = Flat(me, goal);
            next -= Time.deltaTime;
            if (next <= 0f || Flat(goal, planned) > 2f || way.Count == 0) { next = Every; planned = goal; Plan(s, me, goal, left); }
            else way[0] = new Vector3(me.x, way[0].y, me.z);
            line.enabled = left > Close; beam.enabled = left > 3f;
            if (line.enabled) Draw();
            lineMat.SetTextureOffset("_BaseMap", new Vector2(-Mathf.Repeat(Time.time * 1.1f, 1f), 0f));
            float y = goal.y - 1.2f; beam.SetPosition(0, new Vector3(goal.x, y, goal.z)); beam.SetPosition(1, new Vector3(goal.x, y + 6f, goal.z)); beam.SetPosition(2, new Vector3(goal.x, y + 26f, goal.z));
            beam.widthMultiplier = Mathf.Lerp(0.7f, 2.6f, Mathf.InverseLerp(15f, 150f, left));   // as easy to see from far off
        }

        /// <summary>From him to the nearest street, along the streets, and off the last one to the goal.</summary>
        static void Plan(GameSession s, Vector3 me, Vector3 goal, float left)
        {
            way.Clear();
            Add(me, OverWalk);
            Vector3 a = StreetRoute.OnStreet(s, me), b = StreetRoute.OnStreet(s, goal);
            // across the road or down the same street, straight there
            if (left < 14f) { Add(goal, OverWalk); return; }
            // already standing in the street: the line starts at him, not back at the center line
            if (Flat(me, a) > 4f) Add(a, OverStreet);
            foreach (var p in StreetRoute.Path(s, a, goal)) Add(p, OverStreet);
            if (Flat(b, goal) > 4f) Add(goal, OverWalk);
        }

        static void Add(Vector3 p, float y)
        {
            p.y = y; if (way.Count > 0 && Flat(way[way.Count - 1], p) < 0.6f) return;
            way.Add(p);
        }

        void Draw()
        {
            // short pieces, so it lies flat and fades out down the road
            pts.Clear(); float run = 0f;
            for (int i = 0; i + 1 < way.Count && run < Shown; i++)
            {
                Vector3 p = way[i], q = way[i + 1]; float len = Flat(p, q); int n = Mathf.Max(1, Mathf.CeilToInt(len / Step));
                for (int k = pts.Count == 0 ? 0 : 1; k <= n; k++) { if (run + len * k / n > Shown) break; pts.Add(Vector3.Lerp(p, q, k / (float)n)); }
                run += len;
            }
            line.positionCount = pts.Count; for (int i = 0; i < pts.Count; i++) line.SetPosition(i, pts[i]);
        }

        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        bool Build()
        {
            // the see-through material the sparks use: it is in every build, and it is unlit, so the line reads at night
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return false;
            const int n = 64; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f), v = Mathf.Abs(y / (n - 1f) - 0.5f) * 2f;      // a chevron pointing along +u
                float d = Mathf.Abs(u - (0.72f - 0.42f * v)), a = Mathf.Clamp01((0.15f - d) / 0.04f) * Mathf.Clamp01((0.94f - v) / 0.06f);
                float bed = Mathf.Clamp01((0.98f - v) / 0.05f) * 0.2f;                  // and a faint strip under them, so it is one line
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Max(a, bed)));
            }
            chevron = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Route chevrons", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            chevron.SetPixels32(px); chevron.Apply(true, true);
            line = Make("Way", fx.particleMat, chevron, new Color(1f, 0.74f, 0.1f, 1f), out lineMat);
            line.transform.rotation = Quaternion.Euler(90f, 0f, 0f); line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Tile; line.widthMultiplier = Width; line.numCornerVertices = 3;
            lineMat.SetTextureScale("_BaseMap", new Vector2(0.6f, 1f));
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.05f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0.15f, 1f) }); line.colorGradient = g;
            beam = Make("Beam", fx.particleMat, Texture2D.whiteTexture, new Color(1f, 0.74f, 0.1f, 1f), out beamMat);
            beam.positionCount = 3; var h = new Gradient(); h.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0.35f, 0.25f), new GradientAlphaKey(0f, 1f) }); beam.colorGradient = h;
            return true;
        }

        LineRenderer Make(string name, Material from, Texture tex, Color c, out Material m)
        {
            var l = new GameObject(name).AddComponent<LineRenderer>(); l.transform.SetParent(transform, false); l.useWorldSpace = true; l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false;
            m = new Material(from) { name = "Route " + name }; m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); l.sharedMaterial = m; l.enabled = false; return l;
        }
    }
}
