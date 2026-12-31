// Cuts a car into the parts the chop shop takes off it. Every car is drawn as one merged mesh with no doors or hood of
// its own, so the parts are cut out of the body itself with planes: a door each side behind the front wheel, under the
// windshield pillar; the hood between the windshield and the nose; the wheels by their own material. What is left is
// the shell. Where to cut is read off the car (its wheels and its glass), so one rule fits the sedan, the van and the
// pickup. Checked on the car models in Blender before it was written here.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Vehicles
{
    public sealed class CarCut
    {
        public const int LeftDoor = 0, RightDoor = 1, Hood = 2, Wheels = 3, Shell = 4;

        /// <summary>One cut piece. Its mesh is centered on itself; Center puts it back where it was on the car.</summary>
        public sealed class Piece { public int Part; public Mesh Mesh; public Material[] Materials; public Vector3 Center; public Bounds Box; }

        public readonly List<Piece> Pieces = new List<Piece>();
        /// <summary>Where the tool runs to free each part (LeftDoor to Wheels), on the car's surface in the car's own space.</summary>
        public readonly Vector3[][] Paths = new Vector3[4][];
        /// <summary>The same for each wheel, in the order the wheels are in Pieces: a ring round the hub on its outer face.</summary>
        public readonly List<Vector3[]> WheelPaths = new List<Vector3[]>();
        /// <summary>The car in its own space: x right, y up, z forward, the wheels on 0.</summary>
        public float Height, Half, Front, Back, DoorFront, DoorBack, HoodBack, HoodTop, HoodLow, Sill, WheelRadius;
        /// <summary>Its cabin: the bottom and top of the side glass, how far the windshield and the last side window reach, and the ends of the flat of the roof.</summary>
        public float Belt, GlassTop, GlassFront, CabBack, RoofFront, RoofBack;
        /// <summary>Half its width at the doors without the mirrors, and where the back wheels start.</summary>
        public float Waist, WheelRear;
        public Vector3 WheelAt;

        struct V { public Vector3 p, n; public Vector2 uv; }
        struct Plane3 { public Vector3 n; public float d; public Plane3(Vector3 n, float d) { this.n = n; this.d = d; } }

        sealed class Tris
        {
            public readonly List<V> v = new List<V>(); public readonly Material mat; public readonly bool wheel, glass;
            public Tris(Material m)
            {
                mat = m; string s = m != null ? m.name.ToLowerInvariant() : "";
                wheel = s.Contains("wheel"); glass = s.Contains("glass");
            }
        }

        /// <summary>The car cut up, or null when its mesh cannot be read. With clear windows the body is cut away behind the glass, so one can
        /// see in: on most of these cars the glass lies on a closed body.</summary>
        public static CarCut From(Transform car, bool clearWindows = false)
        {
            if (car == null) return null;
            var src = Read(car);
            if (src.Count == 0) return null;
            var c = new CarCut();
            c.Measure(src);
            if (clearWindows) { c.Hollow(src); Windows(src); c.Empty(src); }
            c.Cut(src, clearWindows);
            return c.Pieces.Count > 0 ? c : null;
        }

        static List<Tris> Read(Transform car)
        {
            var list = new List<Tris>();
            var model = car.Find("Model"); if (model == null) model = car;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null) continue;
                var lod = r.GetComponent<CarLod>();
                var mesh = lod != null && lod.lod0 != null ? lod.lod0 : mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var m = car.worldToLocalMatrix * r.transform.localToWorldMatrix;
                bool flip = m.determinant < 0f;
                var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles || mats.Length == 0) continue;
                    var t = new Tris(mats[Mathf.Min(s, mats.Length - 1)]);
                    var idx = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < idx.Length; i += 3)
                        for (int k = 0; k < 3; k++)
                        {
                            int j = idx[i + (flip ? 2 - k : k)];
                            t.v.Add(new V { p = m.MultiplyPoint3x4(p[j]), n = n.Length == p.Length ? m.MultiplyVector(n[j]).normalized : Vector3.up, uv = uv.Length == p.Length ? uv[j] : Vector2.zero });
                        }
                    if (t.v.Count > 0) list.Add(t);
                }
            }
            return list;
        }

        float glassTop, pillarTop, windshield, hoodFrontY, hoodBackY, hoodFront;
        bool leans; Vector3 leanN; float leanD;   // the front edge of the door, read off its own window

        void Measure(List<Tris> src)
        {
            Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            float wheelRear = -1e6f, wheelFront = 1e6f; Vector3 wLo = lo, wHi = hi; bool wheels = false;
            float nose = 0f; foreach (var t in src) foreach (var v in t.v) nose = Mathf.Max(nose, v.p.z);   // a long truck has its back wheels ahead of its middle
            foreach (var t in src)
                foreach (var v in t.v)
                {
                    if (!t.wheel) { lo = Vector3.Min(lo, v.p); hi = Vector3.Max(hi, v.p); continue; }
                    wheels = true;
                    if (v.p.z > nose * 0.35f) wheelFront = Mathf.Min(wheelFront, v.p.z); else wheelRear = Mathf.Max(wheelRear, v.p.z);
                    if (v.p.z > nose * 0.35f && v.p.x < 0f) { wLo = Vector3.Min(wLo, v.p); wHi = Vector3.Max(wHi, v.p); }
                }
            if (lo.x > hi.x) { lo = wLo; hi = wHi; }
            Height = Mathf.Max(0.5f, hi.y); Half = Mathf.Max(0.3f, Mathf.Min(-lo.x, hi.x)); Front = hi.z; Back = lo.z;
            float len = Front - Back;
            if (!wheels || wheelFront > 1e5f || wheelRear < -1e5f) { wheelFront = Front - len * 0.29f; wheelRear = Back + len * 0.29f; }
            if (wLo.x > wHi.x) { wLo = new Vector3(-Half, 0f, wheelFront); wHi = new Vector3(-Half * 0.75f, 0.66f, wheelFront + 0.66f); }
            WheelAt = new Vector3(wLo.x, (wLo.y + wHi.y) * 0.5f, (wLo.z + wHi.z) * 0.5f);
            WheelRadius = Mathf.Clamp((wHi.y - wLo.y) * 0.5f, 0.2f, 0.7f);
            DoorFront = wheelFront - 0.055f;
            DoorBack = DoorFront - Mathf.Clamp((DoorFront - wheelRear) * 0.62f, 0.5f, 1.2f);
            DoorBack = Pillar(src, DoorBack);
            Sill = 0.2f * Height;
            // the windshield, off the glass near the middle of the car
            float gz = -1e6f; glassTop = 0f;
            foreach (var t in src) if (t.glass) foreach (var v in t.v)
                if (v.p.y > 0.72f * Height && Mathf.Abs(v.p.x) < 0.5f * Half) { gz = Mathf.Max(gz, v.p.z); glassTop = Mathf.Max(glassTop, v.p.y); }
            if (gz < -1e5f) { gz = DoorFront - 0.1f; glassTop = 0.92f * Height; }
            windshield = Mathf.Min(gz + 0.14f, Front - 0.55f);
            pillarTop = -1e6f;
            foreach (var t in src) if (t.glass) foreach (var v in t.v)
                if (v.p.z > 0f && v.p.y > glassTop - 0.1f && Mathf.Abs(v.p.x) < 0.5f * Half) pillarTop = Mathf.Max(pillarTop, v.p.z);
            if (pillarTop < -1e5f) pillarTop = windshield - 0.6f;
            pillarTop = Mathf.Min(pillarTop, windshield - 0.3f);
            Belt = 1e6f; CabBack = 1e6f; RoofFront = -1e6f; RoofBack = 1e6f; GlassTop = glassTop; GlassFront = windshield - 0.14f;
            foreach (var t in src) if (t.glass) foreach (var v in t.v)
            {
                if (v.p.y < 0.55f * Height || v.p.z > windshield) continue;
                bool atSide = Mathf.Abs(v.p.x) > 0.6f * Half; if (atSide) CabBack = Mathf.Min(CabBack, v.p.z); if (atSide && v.p.z < DoorFront - 0.25f && v.p.z > DoorBack - 0.3f) Belt = Mathf.Min(Belt, v.p.y);
                if (v.p.y > glassTop - 0.1f && Mathf.Abs(v.p.x) < 0.6f * Half) { RoofFront = Mathf.Max(RoofFront, v.p.z); RoofBack = Mathf.Min(RoofBack, v.p.z); }
            }
            if (Belt > 1e5f) Belt = 0.66f * Height; if (CabBack > 1e5f) CabBack = DoorBack - 0.1f; Belt = Mathf.Clamp(Belt, 0.55f * Height, glassTop - 0.2f);
            if (RoofFront < -1e5f) RoofFront = pillarTop; if (RoofFront - RoofBack < 0.5f) RoofBack = CabBack + 0.1f;
            WheelRear = wheelRear; Waist = Mathf.Min(Wide(src, Belt - 0.22f, Belt - 0.03f), Wide(src, Sill + 0.1f, Sill + 0.35f));
            // the hood's slope, off the body along the middle
            hoodFront = Front - 0.22f; HoodBack = windshield;
            hoodFrontY = Top(src, hoodFront); hoodBackY = Mathf.Min(Top(src, HoodBack + 0.08f), hoodFrontY + 0.35f);
            HoodTop = Mathf.Max(hoodFrontY, hoodBackY); HoodLow = Mathf.Min(hoodFrontY, hoodBackY);
        }

        /// <summary>Where the front side window ends is where its door ends: the door comes off along the line that is drawn on the car.</summary>
        float Pillar(List<Tris> src, float otherwise)
        {
            var span = new List<Vector2>(); foreach (var t in src) if (t.glass) for (int i = 0; i + 2 < t.v.Count; i += 3)
            {
                Vector3 a = t.v[i].p, b = t.v[i + 1].p, c = t.v[i + 2].p;
                if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) < 0.55f * Half || Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.x) < 0.7f) continue;
                span.Add(new Vector2(Mathf.Min(a.z, Mathf.Min(b.z, c.z)), Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
            }
            span.Sort((p, q) => q.y.CompareTo(p.y)); if (span.Count == 0) return otherwise;
            float end = span[0].x; foreach (var s in span) { if (s.y < end - 0.03f) { if (DoorFront - end > 0.5f) break; end = s.x; } else end = Mathf.Min(end, s.x); }
            float wide = DoorFront - end; if (wide < 0.5f || wide > 1.85f) return otherwise;
            // and how its front edge leans: from the foot of the glass to the front end of its top edge
            var pane = new List<Vector3>(); float lo = 1e6f, hi = -1e6f; foreach (var t in src) if (t.glass) for (int i = 0; i + 2 < t.v.Count; i += 3)
            {
                Vector3 a = t.v[i].p, b = t.v[i + 1].p, c = t.v[i + 2].p;
                if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) < 0.55f * Half || Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.x) < 0.7f || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) < end - 0.01f) continue;
                foreach (var q in new[] { a, b, c }) { pane.Add(q); lo = Mathf.Min(lo, q.y); hi = Mathf.Max(hi, q.y); }
            }
            float foot = -1e6f, head = -1e6f; foreach (var q in pane) { if (q.y < lo + 0.05f) foot = Mathf.Max(foot, q.z); if (q.y > hi - 0.05f) head = Mathf.Max(head, q.z); }
            if (hi - lo > 0.2f && foot - head > 0.05f && foot - head < 1.6f)
            {
                var up = new Vector3(0f, hi - lo, head - foot); leanN = new Vector3(0f, up.z, -up.y).normalized; leanD = 1e6f;
                foreach (var q in pane) leanD = Mathf.Min(leanD, Vector3.Dot(leanN, q)); leanD -= 0.034f; leans = true;
            }
            return end - 0.036f;
        }

        /// <summary>Half the body's width between two heights at the doors: the middle one of what is there, so a mirror or a handle does not count.</summary>
        float Wide(List<Tris> src, float y0, float y1)
        {
            var x = new List<float>(); foreach (var t in src) if (!t.wheel && !t.glass) foreach (var v in t.v) if (v.p.y > y0 && v.p.y < y1 && v.p.z > DoorBack - (leans ? 0f : 0.4f) && v.p.z < DoorFront - 0.3f && Mathf.Abs(v.p.x) > 0.6f * Half) x.Add(Mathf.Abs(v.p.x));
            if (x.Count < 6) return 0.88f * Half; x.Sort(); return Mathf.Clamp(x[x.Count / 2], 0.7f * Half, 0.98f * Half);
        }

        float Top(List<Tris> src, float z)
        {
            float y = -1f;
            foreach (var t in src) if (!t.wheel && !t.glass) foreach (var v in t.v)
                if (Mathf.Abs(v.p.x) < 0.35f * Half && Mathf.Abs(v.p.z - z) < 0.12f) y = Mathf.Max(y, v.p.y);
            return y > 0f ? y : 0.6f * Height;
        }

        /// <summary>A door is everything on one side inside these planes; the front edge leans back with the windshield pillar.</summary>
        Plane3[] Door(float side)
        {
            float belt = 0.62f * Height;
            var along = new Vector3(0f, glassTop - belt, pillarTop - windshield);
            var n = new Vector3(0f, along.z, -along.y).normalized;   // toward the back of the car
            var on = new Vector3(0f, belt, windshield - 0.1f);
            return new[]
            {
                new Plane3(new Vector3(side, 0f, 0f), 0.45f * Half), new Plane3(Vector3.up, Sill), new Plane3(Vector3.down, 0.02f - glassTop),
                new Plane3(Vector3.back, -DoorFront), new Plane3(Vector3.forward, DoorBack), leans ? new Plane3(leanN, leanD) : new Plane3(n, Vector3.Dot(n, on)),
            };
        }

        Plane3[] HoodPlanes()
        {
            var n = new Vector3(0f, hoodFront - HoodBack, hoodBackY - hoodFrontY).normalized;
            var on = new Vector3(0f, hoodBackY - 0.1f, HoodBack);
            float wide = leans ? 0.78f * Waist : 0.8f * Half;   // a built car's hood ends inside its lamps
            return new[]
            {
                new Plane3(Vector3.right, -wide), new Plane3(Vector3.left, -wide), new Plane3(Vector3.forward, HoodBack),
                new Plane3(Vector3.back, -hoodFront), new Plane3(n, Vector3.Dot(n, on)), new Plane3(Vector3.down, -(HoodTop + 0.12f)),
            };
        }

        /// <summary>Some models carry a dark block inside, so that nothing shows through their glass: any piece that lies wholly in the cabin goes.</summary>
        void Hollow(List<Tris> src)
        {
            foreach (var t in src)
            {
                if (t.glass || t.wheel) continue; int n = t.v.Count; var id = new int[n]; var up = new List<int>(); var seen = new Dictionary<Vector3Int, int>();
                int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
                for (int i = 0; i < n; i++) { var q = Vector3Int.RoundToInt(t.v[i].p * 1000f); if (!seen.TryGetValue(q, out int k)) { k = up.Count; up.Add(k); seen[q] = k; } id[i] = k; }
                for (int i = 0; i < n; i += 3) { up[Top(id[i + 1])] = Top(id[i]); up[Top(id[i + 2])] = Top(id[i]); }
                var outside = new HashSet<int>(); for (int i = 0; i < n; i++) { var p = t.v[i].p; if (Mathf.Abs(p.x) > 0.93f * Waist || p.y > GlassTop + 0.03f || p.y < Sill || p.z > GlassFront + 0.02f || p.z < CabBack - 0.1f || p.z < Back + 0.14f) outside.Add(Top(id[i])); }
                var keep = new List<V>(n); for (int i = 0; i < n; i += 3) if (outside.Contains(Top(id[i]))) { keep.Add(t.v[i]); keep.Add(t.v[i + 1]); keep.Add(t.v[i + 2]); }
                if (keep.Count < n) { t.v.Clear(); t.v.AddRange(keep); }
            }
        }

        /// <summary>The body behind each pane goes: the pane's outline, a little inside its edge, pushed through the sheet it lies on.</summary>
        static void Windows(List<Tris> src)
        {
            var planes = new List<Plane3[]>(); var trim = new Tris(Rubber);
            foreach (var t in src) if (t.glass)
            {
                // panes are pieces of glass that do not touch
                int n = t.v.Count; var id = new int[n]; var up = new List<int>(); var seen = new Dictionary<Vector3Int, int>();
                int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
                for (int i = 0; i < n; i++) { var q = Vector3Int.RoundToInt(t.v[i].p * 500f); if (!seen.TryGetValue(q, out int k)) { k = up.Count; up.Add(k); seen[q] = k; } id[i] = k; }
                for (int i = 0; i < n; i += 3) { up[Top(id[i + 1])] = Top(id[i]); up[Top(id[i + 2])] = Top(id[i]); }
                var groups = new Dictionary<int, List<Vector3>>(); for (int i = 0; i < n; i++) { int g = Top(id[i]); if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<Vector3>(); l.Add(t.v[i].p); }
                foreach (var g in groups.Values) { var p = Pane(g, trim.v); if (p != null) planes.Add(p); }
            }
            foreach (var t in src)
            {
                if (t.glass || t.wheel) continue; var rest = t.v;
                foreach (var p in planes) { Split(rest, p, out var behind, out var outside); if (behind.Count > 0) rest = outside; }
                if (rest != t.v) { t.v.Clear(); t.v.AddRange(rest); }
            }
            if (trim.v.Count > 0) src.Add(trim);
        }

        /// <summary>What is left of a scan inside the cabin goes: a dark box as wide as the seats, bits of a roof lining, a second skin. It came away
        /// with the door as a big black block (Matthew, Dec 30). The outer sheet, the pillars and the frames keep a hand's width.</summary>
        void Empty(List<Tris> src)
        {
            var top = new List<float>(); foreach (var t in src) if (t.glass) foreach (var v in t.v) if (Mathf.Abs(v.p.x) > 0.5f * Half && v.p.y > GlassTop - 0.16f && v.p.z < DoorFront && v.p.z > DoorBack - 0.4f) top.Add(Mathf.Abs(v.p.x));
            top.Sort(); float low = Waist - 0.12f, high = Mathf.Min(low, (top.Count > 0 ? top[top.Count / 2] : 0.72f * Waist) - 0.11f), roof = GlassTop - 0.02f, back = Mathf.Max(CabBack + 0.05f, WheelRear + 0.02f);
            // a plane through two points of its outline, along the third axis, keeping what is on the cabin's side
            Plane3 Through(Vector3 a, Vector3 b, Vector3 along, Vector3 inside) { var n = Vector3.Cross(b - a, along).normalized; if (Vector3.Dot(n, inside - a) < 0f) n = -n; return new Plane3(n, Vector3.Dot(n, a)); }
            var mid = new Vector3(0f, Belt - 0.1f, (DoorFront + back) * 0.5f);
            var room = new[]
            {
                new Plane3(Vector3.up, Sill + 0.02f), new Plane3(Vector3.down, -roof), new Plane3(Vector3.right, -low), new Plane3(Vector3.left, -low), new Plane3(Vector3.back, -0.06f - DoorFront), new Plane3(Vector3.forward, back),
                Through(new Vector3(low, Belt, 0f), new Vector3(high, roof, 0f), Vector3.forward, mid), Through(new Vector3(-low, Belt, 0f), new Vector3(-high, roof, 0f), Vector3.forward, mid),
                Through(new Vector3(0f, Belt, GlassFront - 0.12f), new Vector3(0f, roof, RoofFront - 0.08f), Vector3.right, mid), Through(new Vector3(0f, Belt, CabBack + 0.12f), new Vector3(0f, roof, RoofBack + 0.08f), Vector3.right, mid),
            };
            foreach (var t in src) { if (t.glass || t.wheel) continue; Split(t.v, room, out var gone, out var rest); if (gone.Count > 0) { t.v.Clear(); t.v.AddRange(rest); } }
        }

        static Material rubber;
        /// <summary>The black of window trim and door seals.</summary>
        public static Material Rubber { get { if (rubber == null) { rubber = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "rubber" }; rubber.SetColor("_BaseColor", new Color(0.016f, 0.016f, 0.018f)); rubber.SetFloat("_Smoothness", 0.35f); rubber.SetFloat("_Metallic", 0f); } return rubber; } }

        static void Quad(List<V> to, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 uv0, Vector2 uv1)
        {
            var A = new V { p = a, n = n, uv = uv0 }; var B = new V { p = b, n = n, uv = uv1 }; var C = new V { p = c, n = n, uv = uv1 }; var D = new V { p = d, n = n, uv = uv0 };
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) { to.Add(A); to.Add(C); to.Add(B); to.Add(A); to.Add(D); to.Add(C); } else { to.Add(A); to.Add(B); to.Add(C); to.Add(A); to.Add(C); to.Add(D); }
        }

        /// <summary>A rubber trim round a pane, lying on it: over the edge of the glass on both sides, so the hole behind it is a window and not a gap in the sheet.</summary>
        static void Trim(List<V> to, List<Vector2> hull, List<Vector2> pts2, List<float> deep, Vector3 mid, Vector3 x, Vector3 y, Vector3 normal)
        {
            // which side is out: away from the middle of the car
            if (Vector3.Dot(normal, new Vector3(mid.x, (mid.y - 0.9f) * 0.5f, mid.z * 0.3f)) < 0f) normal = -normal; float flip = Vector3.Dot(Vector3.Cross(x, y), normal) > 0f ? 1f : -1f;
            float Deep(Vector2 q) { float w = 0f, s = 0f; for (int i = 0; i < pts2.Count; i++) { float d = (pts2[i] - q).sqrMagnitude + 1e-5f, k = 1f / (d * d); w += k; s += k * deep[i]; } return s / w; }
            // the outline in even steps, its corners rounded by where the two edges' offsets meet
            var ring = new List<Vector2>(); var sharp = new List<Vector2>(); foreach (var h in hull) if (sharp.Count == 0 || (h - sharp[sharp.Count - 1]).magnitude > 0.02f) sharp.Add(h);
            if (sharp.Count > 2 && (sharp[0] - sharp[sharp.Count - 1]).magnitude < 0.02f) sharp.RemoveAt(sharp.Count - 1);
            for (int i = 0; i < sharp.Count; i++) { var a = sharp[i]; var b = sharp[(i + 1) % sharp.Count]; int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.09f)); for (int k = 0; k < n; k++) ring.Add(Vector2.Lerp(a, b, k / (float)n)); }
            int m = ring.Count; if (m < 3) return; var sect = new[] { new Vector2(0.018f, -0.006f), new Vector2(0.014f, 0.006f), new Vector2(-0.010f, 0.006f), new Vector2(-0.012f, 0f), new Vector2(-0.012f, -0.022f), new Vector2(0.018f, -0.022f) };
            var rows = new Vector3[m][];
            for (int i = 0; i < m; i++)
            {
                Vector2 e0 = (ring[i] - ring[(i + m - 1) % m]).normalized, e1 = (ring[(i + 1) % m] - ring[i]).normalized, n0 = new Vector2(e0.y, -e0.x), n1 = new Vector2(e1.y, -e1.x), o = (n0 + n1).normalized; float k = 1f / Mathf.Max(0.5f, Vector2.Dot(o, n0));   // out of the pane: the hull runs counter-clockwise
                rows[i] = new Vector3[sect.Length]; float z = Deep(ring[i]) ;
                for (int j = 0; j < sect.Length; j++) { var q = ring[i] + o * (sect[j].x * k); rows[i][j] = mid + x * q.x + y * q.y + normal * (z * flip + sect[j].y); }
            }
            for (int i = 0; i < m; i++) for (int j = 0; j < sect.Length; j++)
            {
                int a = (i + 1) % m, b = (j + 1) % sect.Length; var c = (rows[i][j] + rows[a][b]) * 0.5f; var core = (rows[i][0] + rows[i][2] + rows[i][4] + rows[a][0] + rows[a][2] + rows[a][4]) / 6f;
                var n = Vector3.Cross(rows[a][j] - rows[i][j], rows[i][b] - rows[i][j]).normalized; if (Vector3.Dot(n, c - core) < 0f) n = -n; Quad(to, rows[i][j], rows[a][j], rows[a][b], rows[i][b], n, Vector2.zero, Vector2.zero);
            }
        }

        static Plane3[] Pane(List<Vector3> v, List<V> trim)
        {
            var normal = Vector3.zero; var mid = Vector3.zero; float area = 0f;
            for (int i = 0; i + 2 < v.Count; i += 3)
            {
                var c = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]); float a = c.magnitude; if (Vector3.Dot(c, normal) < 0f) c = -c; normal += c; mid += (v[i] + v[i + 1] + v[i + 2]) / 3f * a; area += a;
            }
            if (area < 0.06f || normal.magnitude < area * 0.5f) return null; mid /= area; normal.Normalize();   // a lamp lens, or glass that wraps right round
            var x = Vector3.Cross(Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up, normal).normalized; var y = Vector3.Cross(normal, x); float deep = 0f; var pts = new List<Vector2>(); var depth = new List<float>(); var axis = Vector3.Cross(x, y);
            foreach (var p in v) { var d = p - mid; pts.Add(new Vector2(Vector3.Dot(d, x), Vector3.Dot(d, y))); depth.Add(Vector3.Dot(d, axis)); deep = Mathf.Max(deep, Mathf.Abs(Vector3.Dot(d, normal))); }
            var all = new List<Vector2>(pts); pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y)); var hull = new List<Vector2>(); float Turn(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count; foreach (var p in pts) { while (hull.Count >= start + 2 && Turn(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 1e-6f) hull.RemoveAt(hull.Count - 1); hull.Add(p); }
                hull.RemoveAt(hull.Count - 1); pts.Reverse();
            }
            float reach = Mathf.Min(deep, 0.16f) + 0.05f; var list = new List<Plane3> { new Plane3(normal, Vector3.Dot(normal, mid) - reach), new Plane3(-normal, -Vector3.Dot(normal, mid) - reach) };
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i]; var b = hull[(i + 1) % hull.Count]; var e = b - a; if (e.magnitude < 0.02f) continue;
                var n = new Vector2(-e.y, e.x).normalized; var n3 = x * n.x + y * n.y; list.Add(new Plane3(n3, Vector3.Dot(n3, mid) + Vector2.Dot(n, a) + 0.012f));
            }
            if (list.Count <= 4) return null; Trim(trim, hull, all, depth, mid, x, y, normal); return list.ToArray();
        }

        /// <summary>The sheet's edge turned in along a door's cut: the door gets a side as thick as a door, and the opening a jamb with its seal.</summary>
        void Edges(List<(Material m, List<V> v)> door, List<(Material m, List<V> v)> shell, Plane3[] planes, float side)
        {
            const float Thick = 0.05f, Jamb = 0.075f, Seal = 0.016f; var seal = new List<V>(); var more = new List<(Material, List<V>)>(); var back = new List<(Material, List<V>)>(); var into = Vector3.right * -side;
            foreach (var (m, v) in door)
            {
                if (m == rubber || m != null && m.name.ToLowerInvariant().Contains("glass")) continue; var own = new List<V>(); var jamb = new List<V>();
                for (int i = 0; i < v.Count; i += 3) for (int k = 0; k < 3; k++)
                {
                    var a = v[i + k]; var b = v[i + (k + 1) % 3]; if ((a.p - b.p).sqrMagnitude < 1e-7f) continue;
                    for (int q = 1; q < planes.Length; q++)
                    {
                        var pl = planes[q]; if (Mathf.Abs(Vector3.Dot(a.p, pl.n) - pl.d) > 2e-4f || Mathf.Abs(Vector3.Dot(b.p, pl.n) - pl.d) > 2e-4f) continue;
                        if (a.n.x * side < 0.15f || b.n.x * side < 0.15f) break;   // the outer sheet only
                        Quad(own, a.p, b.p, b.p + into * Thick, a.p + into * Thick, -pl.n, a.uv, b.uv); Quad(jamb, a.p, b.p, b.p + into * Jamb, a.p + into * Jamb, pl.n, a.uv, b.uv);
                        Vector3 s0 = a.p + into * (Jamb * 0.8f), s1 = b.p + into * (Jamb * 0.8f), r = pl.n * Seal; Quad(seal, s0, s1, s1 + r, s0 + r, -into, Vector2.zero, Vector2.zero); Quad(seal, s0 + r, s1 + r, s1 + r + into * Seal, s0 + r + into * Seal, pl.n, Vector2.zero, Vector2.zero);
                        break;
                    }
                }
                if (own.Count > 0) more.Add((m, own)); if (jamb.Count > 0) back.Add((m, jamb));
            }
            void Join(List<(Material m, List<V> v)> to, Material m, List<V> v) { foreach (var t in to) if (t.m == m) { t.v.AddRange(v); return; } to.Add((m, v)); }
            foreach (var (m, v) in more) Join(door, m, v); foreach (var (m, v) in back) Join(shell, m, v); if (seal.Count > 0) Join(shell, Rubber, seal);
        }

        void Cut(List<Tris> src, bool finished = false)
        {
            var parts = new List<(Material m, List<V> v)>[5];
            for (int i = 0; i < 5; i++) parts[i] = new List<(Material, List<V>)>();
            var planes = new[] { Door(-1f), Door(1f), HoodPlanes() };
            var wheel = new List<(Material m, List<V> v)>[4];
            for (int i = 0; i < 4; i++) wheel[i] = new List<(Material, List<V>)>();
            foreach (var t in src)
            {
                if (t.wheel)
                {
                    var each = new List<V>[4]; for (int i = 0; i < 4; i++) each[i] = new List<V>();
                    for (int i = 0; i < t.v.Count; i += 3)
                    {
                        var c = t.v[i].p + t.v[i + 1].p + t.v[i + 2].p;
                        var to = each[(c.x > 0f ? 1 : 0) + (c.z > 0f ? 0 : 2)];
                        to.Add(t.v[i]); to.Add(t.v[i + 1]); to.Add(t.v[i + 2]);
                    }
                    for (int i = 0; i < 4; i++) if (each[i].Count > 0) wheel[i].Add((t.mat, each[i]));
                    continue;
                }
                var rest = t.v; List<V> ahead = null;
                if (t.glass && finished) for (int i = 0; i + 2 < t.v.Count; i += 3)      // the light in a window lies across it on a slant, whatever the street picture did there
                {
                    var n = Vector3.Cross(t.v[i + 1].p - t.v[i].p, t.v[i + 2].p - t.v[i].p).normalized; bool flank = Mathf.Abs(n.x) > 0.5f;
                    for (int k = 0; k < 3; k++) { var q = t.v[i + k]; float along = flank ? q.p.z : q.p.x + 0.35f; q.uv = new Vector2(along * 0.62f + (q.p.y - Belt) * 0.42f, (q.p.y - Belt) * 0.8f); t.v[i + k] = q; }
                }
                if (t.glass)      // the windshield and the back glass stay on the car
                {
                    ahead = new List<V>(); rest = new List<V>();
                    for (int i = 0; i + 2 < t.v.Count; i += 3) { var to = Mathf.Abs(Vector3.Cross(t.v[i + 1].p - t.v[i].p, t.v[i + 2].p - t.v[i].p).normalized.x) < 0.5f ? ahead : rest; to.Add(t.v[i]); to.Add(t.v[i + 1]); to.Add(t.v[i + 2]); }
                }
                for (int k = 0; k < 3; k++)
                {
                    Split(rest, planes[k], out var inside, out var outside);
                    if (inside.Count > 0) parts[k].Add((t.mat, inside));
                    rest = outside;
                }
                if (ahead != null && ahead.Count > 0) { ahead.AddRange(rest); rest = ahead; }
                if (rest.Count > 0) parts[Shell].Add((t.mat, rest));
            }
            for (int s = 0; s < 2; s++) Paths[s] = DoorPath(parts[s], s == 0 ? -1f : 1f);
            Paths[Hood] = HoodPath(parts[Hood]);
            var ring = new List<Vector3>();
            for (int i = 0; i <= 24; i++) { float a = i / 24f * Mathf.PI * 2f; ring.Add(new Vector3(WheelAt.x - 0.01f, WheelAt.y + Mathf.Cos(a) * WheelRadius * 0.45f, WheelAt.z + Mathf.Sin(a) * WheelRadius * 0.45f)); }
            Paths[Wheels] = ring.ToArray();
            if (finished) for (int s = 0; s < 2; s++) Edges(parts[s], parts[Shell], planes[s], s == 0 ? -1f : 1f);
            for (int i = 0; i < 3; i++) Add(i, parts[i]);
            for (int i = 0; i < 4; i++) { int had = Pieces.Count; Add(Wheels, wheel[i]); if (Pieces.Count > had) WheelPaths.Add(Ring(Pieces[had].Box)); }
            Add(Shell, parts[Shell]);
        }

        Vector3[] Ring(Bounds b)
        {
            var o = new Vector3[25]; float x = Mathf.Sign(b.center.x) * (Mathf.Abs(b.center.x) + b.extents.x + 0.01f), r = Mathf.Min(b.extents.y, b.extents.z) * 0.45f;
            for (int i = 0; i < o.Length; i++) { float a = i / 24f * Mathf.PI * 2f; o[i] = new Vector3(x, b.center.y + Mathf.Cos(a) * r, b.center.z + Mathf.Sin(a) * r); }
            return o;
        }

        /// <summary>Triangles inside every plane and the rest. A triangle across a plane is cut along it.</summary>
        static void Split(List<V> v, Plane3[] planes, out List<V> inside, out List<V> outside)
        {
            outside = new List<V>(v.Count);
            var cur = v;
            var a = new List<V>(4); var b = new List<V>(4); var d = new float[3];
            foreach (var pl in planes)
            {
                var keep = new List<V>(cur.Count / 2);
                for (int i = 0; i < cur.Count; i += 3)
                {
                    int n = 0;
                    for (int k = 0; k < 3; k++) { d[k] = Vector3.Dot(cur[i + k].p, pl.n) - pl.d; if (d[k] >= 0f) n++; }
                    if (n == 3 || n == 0) { var to = n == 3 ? keep : outside; to.Add(cur[i]); to.Add(cur[i + 1]); to.Add(cur[i + 2]); continue; }
                    a.Clear(); b.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        int j = (k + 1) % 3; var p = cur[i + k];
                        (d[k] >= 0f ? a : b).Add(p);
                        if (d[k] >= 0f == d[j] >= 0f) continue;
                        var q = cur[i + j]; float u = d[k] / (d[k] - d[j]);
                        var m = new V { p = Vector3.Lerp(p.p, q.p, u), n = Vector3.Lerp(p.n, q.n, u).normalized, uv = Vector2.Lerp(p.uv, q.uv, u) };
                        a.Add(m); b.Add(m);
                    }
                    for (int k = 1; k + 1 < a.Count; k++) { keep.Add(a[0]); keep.Add(a[k]); keep.Add(a[k + 1]); }
                    for (int k = 1; k + 1 < b.Count; k++) { outside.Add(b[0]); outside.Add(b[k]); outside.Add(b[k + 1]); }
                }
                cur = keep;
            }
            inside = cur;
        }

        Vector3[] DoorPath(List<(Material m, List<V> v)> door, float side)
        {
            float top = 0.6f * Height, low = Sill + 0.05f, f = DoorFront - 0.04f, b = DoorBack + 0.04f;
            var pts = Line(new Vector2(f, top), new Vector2(f, low), new Vector2(b, low), new Vector2(b, top));
            var o = new Vector3[pts.Count]; float x = Half * 0.85f;
            for (int i = 0; i < o.Length; i++)
            {
                if (Surface(door, 2, 1, 0, side, pts[i], out float hit)) x = hit;
                o[i] = new Vector3(side * (x + 0.01f), pts[i].y, pts[i].x);
            }
            return o;
        }

        Vector3[] HoodPath(List<(Material m, List<V> v)> hood)
        {
            float w = 0.74f * Half, f = hoodFront - 0.03f, b = f - 0.3f;
            var pts = Line(new Vector2(-w, b), new Vector2(-w, f), new Vector2(w, f), new Vector2(w, b));
            var o = new Vector3[pts.Count]; float y = hoodFrontY;
            for (int i = 0; i < o.Length; i++)
            {
                if (Surface(hood, 0, 2, 1, 1f, pts[i], out float hit)) y = hit;
                o[i] = new Vector3(pts[i].x, y + 0.01f, pts[i].y);
            }
            return o;
        }

        static List<Vector2> Line(params Vector2[] c)
        {
            var o = new List<Vector2>();
            for (int i = 0; i + 1 < c.Length; i++)
            {
                int n = Mathf.Max(2, Mathf.CeilToInt((c[i + 1] - c[i]).magnitude / 0.06f));
                for (int k = 0; k < n; k++) o.Add(Vector2.Lerp(c[i], c[i + 1], k / (float)n));
            }
            o.Add(c[c.Length - 1]);
            return o;
        }

        /// <summary>The outermost surface over a point, looking along one axis (u and v are the other two).</summary>
        static bool Surface(List<(Material m, List<V> v)> part, int u, int w, int axis, float side, Vector2 at, out float hit)
        {
            hit = -1e6f;
            foreach (var (_, t) in part)
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = t[i].p, b = t[i + 1].p, c = t[i + 2].p;
                    float d = (b[w] - c[w]) * (a[u] - c[u]) + (c[u] - b[u]) * (a[w] - c[w]); if (Mathf.Abs(d) < 1e-9f) continue;
                    float k0 = ((b[w] - c[w]) * (at.x - c[u]) + (c[u] - b[u]) * (at.y - c[w])) / d;
                    float k1 = ((c[w] - a[w]) * (at.x - c[u]) + (a[u] - c[u]) * (at.y - c[w])) / d;
                    if (k0 < 0f || k1 < 0f || k0 + k1 > 1f) continue;
                    hit = Mathf.Max(hit, side * (a[axis] * k0 + b[axis] * k1 + c[axis] * (1f - k0 - k1)));
                }
            return hit > -1e5f;
        }

        void Add(int part, List<(Material m, List<V> v)> subs)
        {
            int count = 0; foreach (var s in subs) count += s.v.Count;
            if (count == 0) return;
            Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            foreach (var s in subs) foreach (var v in s.v) { lo = Vector3.Min(lo, v.p); hi = Vector3.Max(hi, v.p); }
            var center = (lo + hi) * 0.5f;
            var p = new List<Vector3>(count); var n = new List<Vector3>(count); var uv = new List<Vector2>(count);
            var mesh = new Mesh { name = "Cut " + part, indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var mats = new Material[subs.Count]; var tris = new List<int>[subs.Count];
            for (int s = 0; s < subs.Count; s++)
            {
                mats[s] = subs[s].m; tris[s] = new List<int>(subs[s].v.Count);
                foreach (var v in subs[s].v) { tris[s].Add(p.Count); p.Add(v.p - center); n.Add(v.n); uv.Add(v.uv); }
            }
            mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(tris[s], s, false);
            mesh.RecalculateBounds();
            Pieces.Add(new Piece { Part = part, Mesh = mesh, Materials = mats, Center = center, Box = new Bounds(center, hi - lo) });
        }
    }
}
