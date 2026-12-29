// Street furniture, signs, lot fill and road markings for the Eastside, placed from the block layout.
// Every model comes from Assets/Art/Models/Props: Poly Haven CC0 props and our own modeled props, all
// finished and checked in Sovereign Asset (docs/sovereign-assets/props). Their textures are pulled out by
// tools/extract_prop_textures.mjs so Unity compresses them; this file makes the URP materials from that manifest.
//
// Layout, per block (Unity space, distances from the block center; the sidewalk ring runs 19 to 22 m and the
// pedestrians walk a rounded loop at 21 m, so nothing with a collider sits between 20.4 and 21.6 m):
//   curb line 21.75 m: street lamps, hydrants, utility poles, stop signs, signals, street name posts
//   inner line 19.6 m, only in the gap between the two corner buildings of a side: benches, bins, boxes, bus stop
//   the open lots between the buildings (7 to 19 m in, 13 m wide): pocket park, parking lot, fenced vacant
//   lot, fenced side yard or service yard, dealt so neighbors differ; the backyards in the middle get trees,
//   fences and clutter
//   the street: parked cars 24 m out, manholes, crosswalks and stop bars at every crossing (one mesh)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Vehicles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StreetEmpire.EditorTools
{
    public static class PropBuilder
    {
        const string Models = "Assets/Art/Models/Props";
        const string Tex = "Assets/Art/Textures/Props";
        const string MatDir = "Assets/Art/Materials/Props";
        const string MeshDir = "Assets/Art/Meshes";

        public const float SidewalkTop = 0.22f, YardTop = 0.24f, LotTop = 0.255f;
        public const float CurbLine = 21.75f, InnerLine = 19.6f, ParkLine = 24.1f;
        // street names: the east-west streets (constant z, south to north) and the north-south avenues (constant x)
        // 49 block town: eight streets each way. There are four name blades each way (street-blade-0 to 7), so until
        // blades for the new names exist the fifth post on carry the first four names again.
        public static readonly string[] XStreetNames = { "E 31ST ST", "E 33RD ST", "E 35TH ST", "E 37TH ST", "E 39TH ST", "E 41ST ST", "E 43RD ST", "E 45TH ST" };
        public static readonly string[] ZStreetNames = { "KING AVE", "GARFIELD AVE", "PRAIRIE AVE", "INDIANA AVE", "CALUMET AVE", "WABASH AVE", "HARBOR AVE", "CALDER AVE" };
        const int Blades = 4;

        [Serializable] class Entry { public string prop, material, alpha, basecolor, normal, metalsmooth, emission; public float cutoff, metallic, roughness; public float[] color, tiling, emissive; }
        [Serializable] class Manifest { public Entry[] materials; }

        enum Col { None, Bounds, Pole }
        static Dictionary<string, Entry> manifest;
        static readonly Dictionary<string, Material> mats = new();
        static readonly Dictionary<string, int> counts = new();
        static long tris;
        static List<(Vector3 p, float r)> keep;
        static System.Random rng;
        /// <summary>Where the street lamps stand (their feet), for the night light pools.</summary>
        public static readonly List<Vector3> LampSpots = new();
        /// <summary>v75: prop materials with a lit window emission map (the far towers), for DayCycle.</summary>
        public static readonly List<Material> EmissiveMaterials = new();
        static TrafficSignalCycle signals;
        static readonly Dictionary<string, PropBatch> batches = new();
        static readonly Dictionary<string, List<Matrix4x4>> placed = new();

        public struct BlockInfo { public int id; public Vector3 center; }

        public static void Build(IList<BlockInfo> blocks, float[] streetX, float[] streetZ, Transform parent)
        {
            LoadManifest(); mats.Clear(); counts.Clear(); tris = 0; rng = new System.Random(1931); LampSpots.Clear(); EmissiveMaterials.Clear();
            batches.Clear(); placed.Clear(); carMeshes.Clear();
            KeepClear(); LandmarkBoxes();
            var root = new GameObject("Props").transform; root.SetParent(parent, false);
            var cycle = new GameObject("Traffic Signals"); cycle.transform.SetParent(root, false);
            signals = cycle.AddComponent<TrafficSignalCycle>();
            var instancer = new GameObject("Prop Instancer").AddComponent<PropInstancer>(); instancer.transform.SetParent(root, false);

            var marks = new Marks();
            foreach (var b in blocks)
            {
                var bt = new GameObject($"Block {b.id} props").transform; bt.SetParent(root, false);
                for (int k = 0; k < 4; k++) Side(b, k, bt, marks);
                Backyards(b, bt);
                Joints(b, marks);
            }
            var streets = new GameObject("Street props").transform; streets.SetParent(root, false);
            Intersections(blocks, streetX, streetZ, streets, marks);
            Manholes(streetX, streetZ, streets);
            PowerLines(blocks, streets);
            Edge(streetX, streetZ, root);
            foreach (var b in blocks) for (int k = 0; k < 4; k++) Grime(b, k, StreetAt(b, k, streetX, streetZ), marks);
            Graffiti(marks);
            foreach (var b in blocks)
            {
                if (b.id == PassBlock) BlockPass(b, root.Find($"Block {b.id} props"), marks);
                else BlockWear(b, root.Find($"Block {b.id} props"), marks);
            }
            GroundPass(blocks, marks);
            marks.Save(root);
            CurbDetailBuilder.Build(blocks, root);

            foreach (var kv in batches) kv.Value.matrices = placed[kv.Key].ToArray();
            instancer.batches = batches.Values.Where(b => b.matrices.Length > 0).OrderBy(b => b.name).ToArray();
            signals.instancer = instancer;
            Material Lens(string group, string color) => batches.TryGetValue("traffic-signal@mx#" + group, out var sb)
                ? sb.materials.FirstOrDefault(m => m != null && m.name.Contains("lens_" + color)) : null;
            signals.lenses = new[] { Lens("A", "red"), Lens("A", "yellow"), Lens("A", "green"), Lens("B", "red"), Lens("B", "yellow"), Lens("B", "green") };
            int draws = instancer.batches.Sum(b => b.materials.Length * (b.lod1 ? 2 : 1));
            Debug.Log($"[PropBuilder] {counts.Values.Sum()} props, {tris} triangles at full detail, {instancer.batches.Length} instanced models " +
                $"({draws} draws at most): " + string.Join(", ", counts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}")));
            foreach (var b in instancer.batches)
                Debug.Log($"[PropBuilder] {b.name}: {b.matrices.Length} x {MeshMerge.Triangles(b.lod0)} tris, {b.materials.Length} materials, " +
                    $"lod1 {(b.lod1 ? MeshMerge.Triangles(b.lod1) + " tris at " + b.lod1Distance + " m" : "none")}, drawn to {b.cullDistance} m, shadows {(b.castShadows ? "to " + b.shadowDistance + " m" : "off")}");
        }

        // ---------------------------------------------------------------- per block side

        static Vector3 N(int k) => k switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back };
        static Vector3 T(int k) { var n = N(k); return new Vector3(-n.z, 0, n.x); }
        static Vector3 At(BlockInfo b, int k, float d, float s, float y) { var p = b.center + N(k) * d + T(k) * s; p.y = y; return p; }
        static Quaternion Face(Vector3 dir) => Quaternion.LookRotation(dir, Vector3.up);
        static float Jit(float a) => (float)(rng.NextDouble() * 2 - 1) * a;

        static void Side(BlockInfo b, int k, Transform parent, Marks marks)
        {
            var n = N(k); var t = T(k); int deal = b.id * 4 + k;
            // a lamp per side, staggered so facing sides do not line up
            var lamp = Place("street-lamp-1", "streetlight", b.id, At(b, k, CurbLine, OffGarage(b, k, k % 2 == 0 ? -10 : 10, 1.1f), SidewalkTop), Face(-n), parent, Col.Bounds, 0f);
            if (lamp != null)
            {
                // v74: the lamp light sits just under the head: the top of the model, over the middle of the arm
                var rs = lamp.GetComponentsInChildren<Renderer>(); var bb = rs.Length > 0 ? rs[0].bounds : new Bounds(lamp.transform.position, Vector3.zero);
                foreach (var r in rs) bb.Encapsulate(r.bounds);
                LampSpots.Add(rs.Length > 0 ? new Vector3(bb.center.x, bb.max.y - 0.45f, bb.center.z) : lamp.transform.position + Vector3.up * 4.3f);
            }
            // street palms along the curb like the original web Eastside (two slots a side, about a third left
            // empty); the east curb carries the utility poles at 14 m, so its palms stand nearer the middle
            for (int i = 0; i < 2; i++)
            {
                if ((deal * 7 + i * 3) % 3 == 0) continue;
                float s = (i == 0 ? -1 : 1) * (k == 0 ? 6.5f : 12.8f) + Jit(0.6f);
                s = PalmOffSignedFront(b, k, s);
                // no two alike: each stands a little taller or shorter and broader or leaner than the next
                float spin = Jit(180);   // dealt either way, so the rest of the town stays as it is
                if (GarageFront(b, k, s, out _)) continue;   // cars go in and out here: no palm on this half of the side
                float ph = 0.86f + ((deal * 5 + i * 3 + k) % 7) * 0.05f, pw = 0.92f + ((deal * 3 + i + k * 2) % 5) * 0.045f;
                Place((deal + i) % 3 == 0 ? "palm-short" : "palm-tall", "tree", b.id, At(b, k, CurbLine, s, SidewalkTop), Quaternion.Euler(0, spin, 0), parent, Col.Pole, 0f, new Vector3(pw, ph, pw), pole: 0.25f);
            }
            if (k == b.id % 4) Place(b.id % 3 == 0 ? "hydrant-aged" : "hydrant", "hydrant", b.id, At(b, k, CurbLine, Drive(b, k) ? 4.6f : 3.2f, SidewalkTop), Face(-n) * Quaternion.Euler(0, Jit(25), 0), parent, Col.Bounds, 0.01f);

            bool drive = Drive(b, k);
            // a lot's driveway runs out through the middle of the gap: what stands there moves out to the sides of it
            float In(float s) => drive ? (s < 0f ? s - 3f : s + 3f) : s;
            if (BusSide(b.id, k))
            {
                Place("bus-shelter", "bus stop", b.id, At(b, k, InnerLine, 0, SidewalkTop), Face(n), parent, Col.Bounds, 0.01f);
                Place("bus-stop-sign", "bus stop sign", b.id, At(b, k, CurbLine, -3.2f, SidewalkTop), Face(t), parent, Col.Pole, 0.01f, pole: 0.05f);
            }
            else switch (deal % 5)
            {
                case 0: case 4:
                    Place("bench", "bench", b.id, At(b, k, InnerLine, In(-2.2f), SidewalkTop), Face(n), parent, Col.Bounds, 0.012f);
                    Place("trash-can", "trash can", b.id, At(b, k, InnerLine, In(-0.2f), SidewalkTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.Bounds, 0.012f);
                    break;
                case 1:
                    Place("newspaper-box", "newspaper box", b.id, At(b, k, InnerLine, In(-1.6f), SidewalkTop), Face(n), parent, Col.Bounds, 0.012f);
                    Place("newspaper-box", "newspaper box", b.id, At(b, k, InnerLine, In(-1.0f), SidewalkTop), Face(n), parent, Col.Bounds, 0.012f);
                    Place("mailbox", "mailbox", b.id, At(b, k, InnerLine, In(1.4f), SidewalkTop), Face(n), parent, Col.Bounds, 0.012f);
                    break;
                case 2:
                    Place("trash-can-rust", "trash can", b.id, At(b, k, InnerLine, In(-3f), SidewalkTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.Bounds, 0.012f);
                    break;
                case 3:
                    Place("utility-box-2", "utility box", b.id, At(b, k, InnerLine, In(2.4f), SidewalkTop), Face(n), parent, Col.Bounds, 0.012f);
                    break;
            }

            Lot(b, k, deal, parent, marks);
            if (drive) Driveway(b, k, parent, marks);

            // parked cars on about half the sides, in the curb lane, nose either way
            if ((b.id + k) % 2 == 0)
            {
                float s = (deal % 3 - 1) * 7f + Jit(1.5f);
                var dir = deal % 2 == 0 ? t : -t;
                // cars v2: the curb is a mix of all nine, a cruiser now and then
                string kind = deal % 7 == 0 ? "police" : StreetCar(deal + b.id * 3 + k);
                if (drive) s = OffDrive(s, VehicleBuilder.V2Length(kind));
                Car(kind, b, At(b, k, ParkLine, s, 0), Face(dir), parent);
                if (deal % 4 == 1) Car(StreetCar(deal + b.id * 5 + k + 4), b, At(b, k, ParkLine, s + (drive ? Mathf.Sign(s) * 6.4f : deal % 2 == 0 ? -6.4f : 6.4f), 0), Face(dir), parent);
            }
            // motorcycles v2: one at the curb on some of the sides without cars, leaned over as if on its stand
            else if (b.id % 2 == 0)
            {
                string bike = VehicleBuilder.V2Bikes[(b.id / 2 + k) % VehicleBuilder.V2Bikes.Length];
                Car(bike, b, At(b, k, ParkLine, drive ? OffDrive((deal % 3 - 1) * 6f, 2.2f) : (deal % 3 - 1) * 6f, 0), Face(deal % 2 == 0 ? t : -t), parent, 0f, 9f);
            }
            // wave C: a bus, a truck or the like along some of the sides that are still empty, one to a side
            else if (deal % 2 == 0)
            {
                int bigs = VehicleBuilder.V2Big.Length;
                string big = VehicleBuilder.V2Big[((deal / 2 + b.id * 3 + k) % bigs + bigs) % bigs];
                Car(big, b, At(b, k, ParkLine + 0.35f, drive ? OffDrive(deal % 4 == 0 ? 1f : -1f, VehicleBuilder.V2Length(big)) : 0f, 0), Face(deal % 4 == 0 ? t : -t), parent);
            }
        }

        /// <summary>The open lot between the two corner buildings of a side.</summary>
        static void Lot(BlockInfo b, int k, int deal, Transform parent, Marks marks)
        {
            var n = N(k); var t = T(k);
            Vector3 L(float d, float s, float y = YardTop) => At(b, k, d, s, y);
            int type = Pick(b.id, k);
            switch (type)
            {
                case 0: // pocket park: two palms, a hedge along the walk, a bench looking out
                    Place("palm-tall", "tree", b.id, L(12.5f, -3f), Quaternion.Euler(0, Jit(180), 0), parent, Col.Pole, 0f, pole: 0.28f);
                    Place("palm-short", "tree", b.id, L(9.5f, 3.6f), Quaternion.Euler(0, Jit(180), 0), parent, Col.Pole, 0f, pole: 0.2f);
                    Place("dry-hedge", "hedge", b.id, L(18.2f, -3.6f), Face(n), parent, Col.Bounds, 0.01f);
                    Place("dry-hedge", "hedge", b.id, L(18.2f, 3.6f), Face(n), parent, Col.Bounds, 0.01f);
                    Place("bench", "bench", b.id, L(15.2f, 0.4f), Face(n), parent, Col.Bounds, 0.012f);
                    Place("dry-shrub", "bush", b.id, L(8.4f, -5f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                    LotClumps(b, k, parent, 10);
                    break;
                case 1: // parking lot: cracked concrete pad, four stalls along the back, an aisle in front of them, two cars
                    // Matthew, build 07ddb9e: "Terrible setup for parking lots and most are this way". Two concrete barriers stood
                    // in the mouth, the bus shelter in the middle of it, a wall light on the floor, and no way down to the street.
                    marks.Pad("Lot", L(13f, 0, 0), t, n, 12.6f, 11.6f, LotTop);
                    for (int i = 0; i < 5; i++) marks.Line(L(9.9f, -5.6f + i * 2.8f, 0), t, n, 0.12f, 5f, LotTop + 0.002f);
                    WheelStopModel();
                    for (int i = 0; i < 4; i++) Place("wheel-stop", "wheel stop", b.id, L(7.75f, -4.2f + i * 2.8f, LotTop), Face(n), parent, Col.None, 0f);
                    // both backed in, nose to the street: whoever takes one drives straight out
                    Car(StreetCar(deal + b.id), b, L(9.9f, -4.2f, LotTop), Face(n), parent);
                    Car(deal % 3 == 0 ? "police" : StreetCar(deal + b.id + 5), b, L(9.9f, 4.2f, LotTop), Face(n), parent, 0.35f);
                    break;
                case 2: // fenced vacant lot: dirt, chain link along the walk, junk inside
                    marks.Pad("Dirt", L(13f, 0, 0), t, n, 12.6f, 11.6f, LotTop);
                    for (int i = 0; i < 6; i++)
                        Place("chainlink-panel", "chain link fence", b.id, L(18.6f, -4.7f + i * 1.88f), Face(n), parent, Col.Bounds, 0.01f, new Vector3(2f, 1f, 1f));
                    Place("chainlink-post", "chain link fence", b.id, L(18.6f, -5.64f), Quaternion.identity, parent, Col.Bounds, 0.01f);
                    Place("chainlink-post", "chain link fence", b.id, L(18.6f, 5.64f), Quaternion.identity, parent, Col.Bounds, 0.01f);
                    Place("tyre", "junk", b.id, L(13f, -2f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("tyre", "junk", b.id, L(12.2f, -1.4f, LotTop), Quaternion.Euler(90, Jit(180), 0), parent, Col.None, 0.02f, lift: 0.08f);
                    Place("trashbag", "junk", b.id, L(10f, 3f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("trashbag", "junk", b.id, L(9.6f, 3.7f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("barrel", "junk", b.id, L(8.4f, -4.8f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.Bounds, 0.02f);
                    Place("cardboard-box", "junk", b.id, L(15.5f, 2.2f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("dry-shrub", "bush", b.id, L(16.8f, -4.6f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                    Place("dry-shrub", "bush", b.id, L(11f, 5.4f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                    break;
                case 3: // side yard: wood fence along the walk, a tall palm, a bush
                    for (int i = 0; i < 5; i++)
                        Place("wood-fence", "wood fence", b.id, L(18.6f, -5f + i * 2.5f), Face(n), parent, Col.Bounds, 0.01f);
                    Place("palm-tall", "tree", b.id, L(12f, 1.5f), Quaternion.Euler(0, Jit(180), 0), parent, Col.Pole, 0f, pole: 0.32f);
                    Place("dry-shrub", "bush", b.id, L(16.6f, -4.4f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                    Place("aircon", "aircon", b.id, L(9f, -6.1f), Face(t), parent, Col.Bounds, 0.015f);
                    LotClumps(b, k, parent, 10);
                    break;
                default: // service yard: dumpsters, bags, boxes, crates, a utility box
                    marks.Pad("Lot", L(13f, 0, 0), t, n, 12.6f, 11.6f, LotTop);
                    Place("dumpster", "dumpster", b.id, L(9f, -3.4f, LotTop), Face(n), parent, Col.Bounds, 0.012f);
                    Place("dumpster", "dumpster", b.id, L(9f, -1.1f, LotTop), Face(n) * Quaternion.Euler(0, Jit(6), 0), parent, Col.Bounds, 0.012f);
                    Place("trashbag", "junk", b.id, L(10.6f, 0.6f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("trashbag", "junk", b.id, L(10.2f, 1.2f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("trashbag", "junk", b.id, L(9.4f, 0.9f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("cardboard-box", "junk", b.id, L(11f, -5.2f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("cardboard-box", "junk", b.id, L(11.4f, -4.6f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("crate", "junk", b.id, L(12.8f, 3.6f, LotTop), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("crate", "junk", b.id, L(12.8f, 3.6f, LotTop + 0.25f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
                    Place("utility-box-1", "utility box", b.id, L(15.8f, 5.6f, LotTop), Face(n), parent, Col.Bounds, 0.012f);
                    break;
            }
        }

        /// <summary>Lot type per side: five kinds dealt so the four sides of a block are all different and
        /// the same kind does not repeat across a street as often.</summary>
        /// A side with a bus stop is a pocket park: its shelter stands in the middle, where a lot has its way out.</summary>
        public static int Pick(int blockId, int side) => BusSide(blockId, side) ? 0 : (blockId * 2 + side * 3 + blockId / 9) % 5;

        static bool BusSide(int id, int k) => (id == 1 && k == 3) || (id == 19 && k == 2) || (id == 9 && k == 1);

        /// <summary>Half the width of a driveway (m).</summary>
        public const float DriveHalf = 2.6f;
        const float DriveTop = SidewalkTop + 0.014f, RampFrom = 22.1f, RampTo = 23.05f;

        /// <summary>Whether this side's lot is one to drive into (parking lot, service yard) with a clear way through to it.</summary>
        public static bool Drive(BlockInfo b, int k) => Pick(b.id, k) is 1 or 4 && !InLandmark(At(b, k, 15f, 0f, 0f), DriveHalf) && !InLandmark(At(b, k, 18.5f, 0f, 0f), DriveHalf);

        /// <summary>A place along the curb for something this long that leaves the driveway and a meter beside it open.</summary>
        static float OffDrive(float s, float length) => (s < 0f ? -1f : 1f) * Mathf.Max(Mathf.Abs(s), DriveHalf + 1f + length * 0.5f);

        /// <summary>The way out of a lot: concrete across the sidewalk, a dropped curb down to the street (with a floor of its own,
        /// so a car rolls over it instead of jumping the 22 cm step), an arrow each way, and low stops along the rest of the front.</summary>
        static void Driveway(BlockInfo b, int k, Transform parent, Marks marks)
        {
            Vector3 n = N(k), t = T(k);
            Vector3 P(float d, float s, float y) => At(b, k, d, s, y);
            const float W = DriveHalf, Flare = 0.6f, Foot = 0.008f;
            marks.Pad("Drive", P((18.7f + RampFrom) * 0.5f, 0, 0), t, n, W * 2f, RampFrom - 18.7f, DriveTop);
            marks.Face("Drive", P(RampFrom, -W, DriveTop), P(RampFrom, W, DriveTop), P(RampTo, W, Foot), P(RampTo, -W, Foot));
            foreach (float s in new[] { -1f, 1f })
            {
                marks.Face("Drive", P(RampFrom, s * W, DriveTop), P(RampFrom + 0.06f, s * (W + Flare), Foot), P(RampTo, s * W, Foot), P(RampTo, s * W, Foot));
                // in on the right, out on the left, as seen from the street
                float a = s * 1.3f, dir = s > 0f ? -1f : 1f, d = 16.2f, y = LotTop + 0.002f;
                marks.Line(P(d - dir * 0.35f, a, 0), t, n, 0.14f, 1.1f, y);
                marks.Face("White", P(d + dir * 0.85f, a, y), P(d + dir * 0.2f, a - 0.36f, y), P(d + dir * 0.2f, a + 0.36f, y), P(d + dir * 0.2f, a + 0.36f, y));
            }
            WheelStopModel();
            foreach (float s in new[] { -5.4f, -3.6f, 3.6f, 5.4f }) Place("wheel-stop", "wheel stop", b.id, P(18.5f, s, LotTop), Face(n), parent, Col.None, 0f);
            // the floor of the dropped curb
            var ramp = new GameObject("Driveway ramp"); ramp.transform.SetParent(parent, false);
            const float From = 21.95f;   // a little under the slab's edge (22 m), so there is no gap between them
            float run = RampTo - From, rise = SidewalkTop, len = Mathf.Sqrt(run * run + rise * rise);
            var rot = Face(n) * Quaternion.Euler(Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            ramp.transform.SetPositionAndRotation(P((From + RampTo) * 0.5f, 0f, rise * 0.5f) - rot * Vector3.up * 0.05f, rot);
            ramp.AddComponent<BoxCollider>().size = new Vector3(W * 2f, 0.1f, len);
        }

        /// <summary>A concrete wheel stop, 1.7 m long.</summary>
        static void WheelStopModel()
        {
            if (batches.ContainsKey("wheel-stop")) return;
            var temp = new GameObject("wheel-stop parts"); var concrete = Plain("wheel-stop__concrete", new Color(0.58f, 0.57f, 0.53f), 0.1f);
            Part(temp, concrete, new Vector3(0, 0.05f, 0), new Vector3(1.7f, 0.1f, 0.17f)); Part(temp, concrete, new Vector3(0, 0.11f, 0), new Vector3(1.62f, 0.03f, 0.11f));
            Built("wheel-stop", temp, 45f, false);
        }

        /// <summary>The middle of the block behind the buildings: back fences, two trees, some clutter.</summary>
        static void Backyards(BlockInfo b, Transform parent)
        {
            for (int i = 0; i < 5; i++)
                Place("wood-fence", "wood fence", b.id, b.center + new Vector3(0, YardTop, -5f + i * 2.5f), Quaternion.Euler(0, 90, 0), parent, Col.Bounds, 0.01f);
            Place(b.id % 2 == 0 ? "palm-short" : "palm-tall", "tree", b.id, b.center + new Vector3(-3.6f, YardTop, 3.4f), Quaternion.Euler(0, Jit(180), 0), parent, Col.Pole, 0f, pole: 0.3f);
            Place("palm-short", "tree", b.id, b.center + new Vector3(3.8f, YardTop, -3.2f), Quaternion.Euler(0, Jit(180), 0), parent, Col.Pole, 0f, pole: 0.2f);
            Place("barrel", "junk", b.id, b.center + new Vector3(1.2f, YardTop, 4.6f), Quaternion.Euler(0, Jit(180), 0), parent, Col.Bounds, 0.02f);
            Place("tyre", "junk", b.id, b.center + new Vector3(-1.4f, YardTop, -4.4f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.02f);
            Place("dry-shrub", "bush", b.id, b.center + new Vector3(-5.6f, YardTop, -5.4f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
            Place("aircon", "aircon", b.id, b.center + new Vector3(5.8f, YardTop, 5.9f), Quaternion.Euler(0, 180, 0), parent, Col.Bounds, 0.015f);
            // yard pass: the middle of a block was one fence, two palms and four bits of junk on a lawn. A second fence
            // now crosses the first (four back yards, one panel left out as a way through), and each block is dealt a
            // washing line, a shed, bins, and a car under a cover or a stack of crates.
            // its own dice, so the rest of the town is dealt as before
            var yr = new System.Random(4400 + b.id * 29); int gap = yr.Next(5);
            float YJ(float a) => (float)(yr.NextDouble() * 2 - 1) * a;
            Vector3 Y(float x, float z) => b.center + new Vector3(x, YardTop, z);
            for (int i = 0; i < 5; i++)
                if (i != gap && i != 2) Place("wood-fence", "wood fence", b.id, b.center + new Vector3(-5f + i * 2.5f, YardTop, 0), Quaternion.identity, parent, Col.Bounds, 0.01f);
            YardModels();
            Place("washing-line", "washing line", b.id, Y(3.5f, 2.2f), Quaternion.Euler(0, yr.Next(2) * 180f, 0), parent, Col.None, 0.02f);
            Place("yard-shed", "shed", b.id, Y(-4.6f, -1.9f), Quaternion.Euler(0, 90f, 0), parent, Col.Bounds, 0.015f);
            Place("trash-can", "trash can", b.id, Y(-6.3f, 1.2f), Quaternion.Euler(0, YJ(180), 0), parent, Col.Bounds, 0.012f);
            Place("trash-can-rust", "trash can", b.id, Y(-6.25f, 1.95f), Quaternion.Euler(0, YJ(180), 0), parent, Col.Bounds, 0.012f);
            Place("trashbag", "junk", b.id, Y(-5.6f, 1.6f), Quaternion.Euler(0, YJ(180), 0), parent, Col.None, 0.02f);
            if (b.id % 3 == 0) Place("covered-car", "covered car", b.id, Y(4.4f, -5.2f), Quaternion.Euler(0, 90f + YJ(6f), 0), parent, Col.Bounds, 0.01f);
            else
            {
                Place("crate", "junk", b.id, Y(5.6f, -5.6f), Quaternion.Euler(0, YJ(180), 0), parent, Col.None, 0.02f);
                Place("crate", "junk", b.id, Y(5.5f, -5.6f) + Vector3.up * 0.25f, Quaternion.Euler(0, YJ(180), 0), parent, Col.None, 0.02f);
                Place("cardboard-box", "junk", b.id, Y(4.7f, -5.9f), Quaternion.Euler(0, YJ(180), 0), parent, Col.None, 0.02f);
                Place("milk-crate", "milk crate", b.id, Y(2.2f, 5.4f), Quaternion.Euler(0, YJ(180), 0), parent, Col.None, 0.02f, lift: 0.14f, variant: "blue");
            }
            Place("pallet", "pallet", b.id, Y(-2.2f, 6.2f), Quaternion.Euler(0, YJ(12f), 0), parent, Col.None, 0.012f);
            Place("dry-shrub", "bush", b.id, Y(6.1f, 0.9f), Quaternion.Euler(0, YJ(180), 0), parent, Col.None, 0.01f);
            // tufts where a mower does not reach: round the trees, the barrel, the unit and along the back
            if (Clumps)
            {
                var gr = new System.Random(b.id * 31 + 7);
                foreach (var o in new[] { new Vector3(-3.6f, 0, 3.4f), new Vector3(3.8f, 0, -3.2f), new Vector3(1.2f, 0, 4.6f), new Vector3(5.8f, 0, 5.9f), new Vector3(-5.6f, 0, -5.4f) })
                    for (int i = 0; i < 2; i++) Clump(b.id, b.center + o + new Vector3(R(gr, -0.7f, 0.7f), YardTop, R(gr, -0.7f, 0.7f)), gr, parent);
                for (int i = 0; i < 4; i++) Clump(b.id, b.center + new Vector3(R(gr, -6.5f, 6.5f), YardTop, R(gr, -6.5f, 6.5f)), gr, parent);
            }
        }

        /// <summary>Yard pass: the two back yard props that are built here, not modeled. A washing line (two T posts
        /// 4 m apart, three lines, washing pegged along them) and a small plank shed with a tin roof and a door.</summary>
        static void YardModels()
        {
            PassModels();   // the pallet's wood and the milk crates
            if (!batches.ContainsKey("washing-line"))
            {
                var post = Plain("washing-line__post", new Color(0.42f, 0.43f, 0.44f), 0.3f);
                var white = Plain("washing-line__white", new Color(0.86f, 0.85f, 0.8f), 0.05f); var blue = Plain("washing-line__blue", new Color(0.24f, 0.36f, 0.55f), 0.05f);
                var temp = new GameObject("washing-line parts");
                foreach (float x in new[] { -2f, 2f })
                {
                    Part(temp, post, new Vector3(x, 1f, 0), new Vector3(0.07f, 2f, 0.07f));
                    Part(temp, post, new Vector3(x, 1.97f, 0), new Vector3(0.06f, 0.06f, 1.2f));
                }
                foreach (float z in new[] { -0.5f, 0f, 0.5f }) Part(temp, post, new Vector3(0, 1.96f, z), new Vector3(4f, 0.012f, 0.012f));
                // the wash: (x, line z, width, drop, blue)
                foreach (var (x, z, w, d, isBlue) in new[] { (-1.35f, -0.5f, 0.8f, 0.95f, false), (-0.3f, -0.5f, 0.55f, 0.6f, true), (0.9f, -0.5f, 0.9f, 1.1f, false),
                    (-0.9f, 0.5f, 0.6f, 0.7f, true), (0.2f, 0.5f, 0.5f, 0.5f, false), (1.2f, 0.5f, 0.7f, 0.85f, true), (0.5f, 0f, 1.1f, 0.75f, false) })
                    Part(temp, isBlue ? blue : white, new Vector3(x, 1.95f - d * 0.5f, z), new Vector3(w, d, 0.015f));
                Built("washing-line", temp, 45f, false);   // no shadows: the frame rate fell on the phone after the yard pass
            }
            if (!batches.ContainsKey("yard-shed"))
            {
                var wood = Textured("yard-shed__planks", $"{Tex}/wood-fence__fence_boards_basecolor.jpg", $"{Tex}/wood-fence__fence_boards_normal.jpg", 1f, 0.08f, new Color(0.7f, 0.66f, 0.6f));
                var tin = Plain("yard-shed__tin", new Color(0.33f, 0.34f, 0.35f), 0.35f); var door = Plain("yard-shed__door", new Color(0.3f, 0.24f, 0.19f), 0.1f);
                var temp = new GameObject("yard-shed parts");
                Part(temp, wood, new Vector3(0, 1.0f, 0), new Vector3(2.4f, 2.0f, 1.9f));
                var roof = Part(temp, tin, new Vector3(0, 2.1f, 0.05f), new Vector3(2.7f, 0.07f, 2.3f)); roof.transform.localRotation = Quaternion.Euler(-6f, 0, 0);
                Part(temp, door, new Vector3(0.3f, 0.92f, 0.955f), new Vector3(0.85f, 1.8f, 0.03f));
                Built("yard-shed", temp, 60f, false);
            }
        }

        /// <summary>A dry grass clump on a yard (own model, through Sovereign Asset), size and turn varied.</summary>
        static void Clump(int blockId, Vector3 p, System.Random r, Transform parent)
        {
            float s = R(r, 0.7f, 1.35f);
            Place("grass-clump", "grass", blockId, p, Quaternion.Euler(0, R(r, 0, 360), 0), parent, Col.None, 0.006f, new Vector3(s, R(r, 0.8f, 1.25f) * s, s));
        }

        /// <summary>Cut in v73 for draw calls, back for the realism pass: the phone holds 60 fps on High with room to
        /// spare (build 791d03f), and the tufts are instanced and drawn only within 40 m.</summary>
        static readonly bool Clumps = true;

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>Grass clumps across a lot that shows the yard (pocket park, side yard).</summary>
        static void LotClumps(BlockInfo b, int k, Transform parent, int n)
        {
            if (!Clumps) return;
            var r = new System.Random(b.id * 53 + k * 11 + 3);
            for (int i = 0; i < n; i++) Clump(b.id, At(b, k, R(r, 8f, 18f), R(r, -6f, 6f), YardTop), r, parent);
        }

        // ---------------------------------------------------------------- crossings, signs and signals

        static void Intersections(IList<BlockInfo> blocks, float[] xs, float[] zs, Transform parent, Marks marks)
        {
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < zs.Length; j++)
                {
                    var p = new Vector3(xs[i], 0, zs[j]);
                    var around = blocks.Where(b => Mathf.Abs(Mathf.Abs(b.center.x - p.x) - 29f) < 1f && Mathf.Abs(Mathf.Abs(b.center.z - p.z) - 29f) < 1f).ToList();
                    bool signal = i > 0 && i < xs.Length - 1 && j > 0 && j < zs.Length - 1;
                    var cross = new GameObject($"Crossing {ZStreetNames[i]} and {XStreetNames[j]}").transform; cross.SetParent(parent, false);
                    bool post = false;
                    foreach (var b in around)
                    {
                        float sx = Mathf.Sign(p.x - b.center.x), sz = Mathf.Sign(p.z - b.center.z);
                        // drivers keep right: the item for traffic on the north-south avenue stands at the corners
                        // where sx * sz < 0, the one for the east-west street where sx * sz > 0
                        bool avenue = sx * sz < 0;
                        var corner = avenue ? b.center + new Vector3(sx * CurbLine, SidewalkTop, sz * 20.5f) : b.center + new Vector3(sx * 20.5f, SidewalkTop, sz * CurbLine);
                        var face = avenue ? new Vector3(0, 0, -sz) : new Vector3(-sx, 0, 0);     // toward oncoming traffic
                        var arm = avenue ? new Vector3(sx, 0, 0) : new Vector3(0, 0, sz);         // out over the street
                        if (signal) Signal(corner, arm, avenue, cross);
                        else Place("stop-sign", "stop sign", -1, corner, Face(face), cross, Col.Pole, 0.004f, pole: 0.05f);
                        if (!post)
                        {
                            post = true;
                            var at = b.center + new Vector3(sx * CurbLine, SidewalkTop, sz * CurbLine);
                            Place("sign-post", "street name sign", -1, at, Quaternion.identity, cross, Col.Pole, 0.004f, pole: 0.05f);
                            Place($"street-blade-{j % Blades}", "street name blade", -1, at + Vector3.up * 3.02f, Quaternion.identity, cross, Col.None, 0.004f);
                            Place($"street-blade-{Blades + i % Blades}", "street name blade", -1, at + Vector3.up * 2.84f, Quaternion.Euler(0, 90, 0), cross, Col.None, 0.004f);
                        }
                    }
                    Crosswalks(p, marks);
                }
        }

        /// <summary>A mast arm signal with its pole on the corner sidewalk. The model has its arm along -X and the
        /// heads facing +Z (Unity space); mirrored on X it matches drive-on-the-right, so the arm runs along the
        /// holder's +X (out over the street) and the heads face its +Z (oncoming traffic). v75: the holder is placed
        /// from where the pole really is in the mirrored mesh (the mean of its vertices under 1 m), so the pole stands
        /// on the corner and only the arm and heads reach over the lanes (v74 put the pole about 4.7 m into the
        /// road). PoleOnSidewalk checks it and the build stops if one would stand on the roadway.</summary>
        static void Signal(Vector3 corner, Vector3 arm, bool avenue, Transform parent)
        {
            var fwd = new Vector3(-arm.z, 0, arm.x);    // right = arm, so forward = (-arm.z, 0, arm.x)
            var batch = Batch("traffic-signal", true, avenue ? "A" : "B");
            if (batch == null) return;
            var foot = PoleFoot(batch.lod0);
            var rot = Face(fwd);
            var off = rot * new Vector3(foot.x, 0, foot.z);
            var holder = Place("traffic-signal", "traffic signal", -1, corner - off, rot, parent, Col.None, 0f, mirrorX: true, variant: avenue ? "A" : "B");
            if (holder == null) return;
            var poleWorld = holder.transform.TransformPoint(new Vector3(foot.x, 0, foot.z));
            if (Vector3.Distance(new Vector3(poleWorld.x, 0, poleWorld.z), new Vector3(corner.x, 0, corner.z)) > 0.05f)
                throw new Exception($"[PropBuilder] traffic signal pole at {poleWorld} is not on its corner {corner}");
            var pole = new GameObject("Pole collider"); pole.transform.SetParent(holder.transform, false);
            pole.transform.position = new Vector3(poleWorld.x, corner.y + 2.8f, poleWorld.z);
            var c = pole.AddComponent<BoxCollider>(); c.size = new Vector3(0.24f, 5.6f, 0.24f);
        }

        /// <summary>The middle of a pole model's base: the mean of its vertices under 1 m, in the mesh's own space.</summary>
        public static Vector3 PoleFoot(Mesh m)
        {
            var sum = Vector3.zero; int n = 0;
            foreach (var v in m.vertices) if (v.y < 1f) { sum += v; n++; }
            return n > 0 ? sum / n : Vector3.zero;
        }

        /// <summary>How tall each far tower file stands (edge-tower-a to d), for standing one on another.</summary>
        static readonly float[] TowerTop = { 42f, 64f, 28f, 20f };

        /// <summary>What stands on a far tower's roof: a plant room, a tank and a mast, one small mesh built here.</summary>
        static string RoofKit()
        {
            const string name = "edge-roofkit";
            if (batches.ContainsKey(name)) return name;
            var metal = Plain("edge-roofkit__metal", new Color(0.34f, 0.35f, 0.37f), 0.15f);
            var temp = new GameObject("edge-roofkit parts");
            Part(temp, metal, new Vector3(-1.5f, 1.6f, 0.5f), new Vector3(6f, 3.2f, 4.4f));    // plant room
            Part(temp, metal, new Vector3(3.2f, 1.1f, -2.2f), new Vector3(2.2f, 2.2f, 2.2f));   // tank
            Part(temp, metal, new Vector3(-1.5f, 9f, 0.5f), new Vector3(0.45f, 11.6f, 0.45f));  // mast
            Part(temp, metal, new Vector3(-1.5f, 10.5f, 0.5f), new Vector3(2.4f, 0.3f, 0.3f));  // its cross arm
            Built(name, temp, 2000f, false);
            return name;
        }

        /// <summary>v75 district edge (Matthew's review of shot 08: the town ended on a bare plane under one flat
        /// skyline strip). A raised freeway with a sound wall rings the district 40 m out from the outer streets,
        /// and three rings of plain far towers (edge-tower-a to d, lit window maps that DayCycle brings up at night)
        /// stand at about 190, 255 and 325 m from the middle, so the skyline stacks up in the fog. Low detail, no
        /// colliders, no shadows: they are scenery only.</summary>
        static void Edge(float[] xs, float[] zs, Transform parent)
        {
            var root = new GameObject("District Edge").transform; root.SetParent(parent, false);
            float x0 = xs.Min(), x1 = xs.Max(), z0 = zs.Min(), z1 = zs.Max();
            var mid = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            const float Out = 40f, Seg = 40f;
            // the town ends at the freeway: nothing stopped a bike from riding under it and out over empty ground,
            // 560 m from anything (phone, build 1dc9528). Four unseen walls stand just inside the freeway's line.
            {
                const float In = Out - 7f, Thick = 6f, Tall = 40f;
                float wx0 = x0 - In, wx1 = x1 + In, wz0 = z0 - In, wz1 = z1 + In;
                void Wall(string n, Vector3 c, Vector3 size)
                {
                    var g = new GameObject(n); g.transform.SetParent(root, false); g.transform.position = c;
                    g.AddComponent<BoxCollider>().size = size; g.isStatic = true;
                }
                Wall("Town Edge W", new Vector3(wx0 - Thick / 2, Tall / 2, mid.z), new Vector3(Thick, Tall, wz1 - wz0 + Thick * 2));
                Wall("Town Edge E", new Vector3(wx1 + Thick / 2, Tall / 2, mid.z), new Vector3(Thick, Tall, wz1 - wz0 + Thick * 2));
                Wall("Town Edge S", new Vector3(mid.x, Tall / 2, wz0 - Thick / 2), new Vector3(wx1 - wx0 + Thick * 2, Tall, Thick));
                Wall("Town Edge N", new Vector3(mid.x, Tall / 2, wz1 + Thick / 2), new Vector3(wx1 - wx0 + Thick * 2, Tall, Thick));
            }
            var fw = Batch("edge-freeway", false, null);
            if (fw != null)
            {
                // which side of the model the sound wall is on, from the mesh itself (the vertices above the deck)
                float wx = 0; int wn = 0;
                foreach (var v in fw.lod0.vertices) if (v.y > 10.5f) { wx += v.x; wn++; }
                float wallSide = wn > 0 && wx < 0 ? -1f : 1f;
                float hx = (x1 - x0) / 2 + Out, hz = (z1 - z0) / 2 + Out;
                // the four sides, each a run of 40 m segments along its length with the wall facing out
                foreach (var (n, half, len) in new[] { (Vector3.right, hx, hz), (Vector3.left, hx, hz), (Vector3.forward, hz, hx), (Vector3.back, hz, hx) })
                {
                    var along = new Vector3(-n.z, 0, n.x);
                    // the model runs along its z; its wall side (x * wallSide) has to point along n
                    var rot = Quaternion.LookRotation(along, Vector3.up);
                    if (Vector3.Dot(rot * Vector3.right * wallSide, n) < 0) rot = Quaternion.LookRotation(-along, Vector3.up);
                    float runLen = 2 * len + 14f; int count = Mathf.CeilToInt(runLen / Seg);
                    for (int i = 0; i < count; i++)
                    {
                        float t = -count * Seg / 2 + Seg * (i + 0.5f);
                        Place("edge-freeway", "district edge", -1, mid + n * half + along * t, rot, root, Col.None, 0f);
                    }
                }
            }
            string[] towers = { "edge-tower-a", "edge-tower-b", "edge-tower-c", "edge-tower-d" };
            var rand = new System.Random(75);
            // v75c: pushed back from the freeway wall (was 190, 255, 325 m: flat gray boxes right behind it by day),
            // so the day fog (140 to 520 m) hazes the near ring and nearly melts the back one into the sky
            // 25 block town: the rings step out with the town (they were set for a 174 m district) so the near one
            // still stands well behind the freeway wall
            float grow = Mathf.Max(0f, Mathf.Max(x1 - x0, z1 - z0) / 2f - 87f) * 0.6f;
            foreach (var (r0, count0) in new[] { (265f, 34), (340f, 40), (415f, 46) })
            {
                float r = r0 + grow; int count = Mathf.RoundToInt(count0 * r / r0);
                for (int i = 0; i < count; i++)
                {
                    float a = (i + (float)rand.NextDouble() * 0.6f) / count * Mathf.PI * 2f;
                    float rr = r + ((float)rand.NextDouble() - 0.5f) * 26f;
                    var p = mid + new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
                    var face = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f * rand.Next(4) + ((float)rand.NextDouble() - 0.5f) * 14f, 0);
                    // the tall ones more often in the back rings, so the layers step up
                    int pick = rand.Next(4); if (r > 300f && pick == 3) pick = 1; if (r < 200f && pick == 1) pick = 2;
                    Place(towers[pick], "district edge", -1, p, face, root, Col.None, 0f);
                    // skyline pass: the four files are plain boxes (10 triangles each) and read as gray blocks. Stood on
                    // one another they make stepped towers and towers on a podium, with plant and a mast on the roof.
                    // The same four batches, so the only draw added is the roof kit's.
                    float top = TowerTop[pick];
                    if (pick == 3 && rand.Next(10) < 6) { int up = rand.Next(3) == 0 ? 0 : 2; Place(towers[up], "district edge", -1, p + face * new Vector3(((float)rand.NextDouble() - 0.5f) * 8f, top, 0f), face, root, Col.None, 0f); top += TowerTop[up]; pick = up; }
                    if (pick == 0 && rand.Next(10) < 4) { Place(towers[2], "district edge", -1, p + Vector3.up * top, face, root, Col.None, 0f); top += TowerTop[2]; pick = 2; }
                    else if (pick == 1 && r > 300f && rand.Next(10) < 4) { Place(towers[2], "district edge", -1, p + Vector3.up * top, face, root, Col.None, 0f); top += TowerTop[2]; pick = 2; }
                    if (rand.Next(10) < 6) Place(RoofKit(), "district edge", -1, p + Vector3.up * top, face * Quaternion.Euler(0, 90f * rand.Next(4), 0), root, Col.None, 0f);
                }
            }
        }

        /// <summary>Zebra crosswalks on all four approaches and a stop bar in the lane that comes in.</summary>
        static void Crosswalks(Vector3 p, Marks marks)
        {
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                var across = new Vector3(dir.z, 0, -dir.x);
                for (float o = -7.6f; o <= 7.61f; o += 1.0f)
                    marks.Line(p + dir * 11f + across * o, across, dir, 0.5f, 3f, 0.016f);
                // the lane coming in toward the crossing is on its driver's right: driving along -dir
                var right = new Vector3(-dir.z, 0, dir.x); // right of -dir: right(d) = (d.z, 0, -d.x)
                marks.Line(p + dir * 13.2f + right * 4.4f, across, dir, 8.4f, 0.45f, 0.016f);
            }
        }

        static void Manholes(float[] xs, float[] zs, Transform parent)
        {
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j + 1 < zs.Length; j++)
                {
                    float m = (zs[j] + zs[j + 1]) / 2;
                    Place("manhole", "manhole", -1, new Vector3(xs[i] + 2.4f, -0.045f, m - 7f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                    Place("manhole", "manhole", -1, new Vector3(xs[i] - 2.6f, -0.045f, m + 9f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                }
            for (int j = 0; j < zs.Length; j++)
                for (int i = 0; i + 1 < xs.Length; i++)
                {
                    float m = (xs[i] + xs[i + 1]) / 2;
                    Place("manhole", "manhole", -1, new Vector3(m + 6f, -0.045f, zs[j] - 2.4f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                    Place("manhole", "manhole", -1, new Vector3(m - 8f, -0.045f, zs[j] + 2.6f), Quaternion.Euler(0, Jit(180), 0), parent, Col.None, 0.01f);
                }
        }

        /// <summary>Wood utility poles down the east curb of every block, strung with three sagging wires per
        /// span (line renderers: simple geometry made here, not a model).</summary>
        static void PowerLines(IList<BlockInfo> blocks, Transform parent)
        {
            var wire = Plain("Wire", new Color(0.05f, 0.05f, 0.05f), 0.3f);
            foreach (var col in blocks.GroupBy(b => Mathf.Round(b.center.x)))
            {
                var tops = new List<Transform>();
                foreach (var b in col.OrderBy(b => b.center.z))
                    foreach (float s in new[] { -14f, 14f })
                    {
                        var h = Place("utility-pole", "utility pole", b.id, b.center + new Vector3(CurbLine, SidewalkTop, OffGarage(b, 0, s, s < 0f ? 2.75f : 2.2f)), Quaternion.identity, parent, Col.Pole, 0f, pole: 0.14f, poleAt: new Vector3(0, 0, 0.25f));
                        if (h != null) tops.Add(h.transform);
                    }
                for (int a = 0; a + 1 < tops.Count; a++)
                    foreach (float x in new[] { -1.05f, 0f, 1.05f })
                    {
                        var p0 = tops[a].TransformPoint(new Vector3(x, 9.47f, 0.25f)); var p1 = tops[a + 1].TransformPoint(new Vector3(x, 9.47f, 0.25f));
                        var go = new GameObject("Wire"); go.transform.SetParent(parent, false);
                        var lr = go.AddComponent<LineRenderer>();
                        lr.useWorldSpace = true; lr.widthMultiplier = 0.028f; lr.numCapVertices = 0; lr.sharedMaterial = wire;
                        lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false;
                        const int seg = 10; lr.positionCount = seg + 1;
                        float sag = 0.022f * Vector3.Distance(p0, p1);
                        for (int q = 0; q <= seg; q++) { float u = q / (float)seg; lr.SetPosition(q, Vector3.Lerp(p0, p1, u) + Vector3.down * sag * 4f * u * (1 - u)); }
                        Count("power line");
                    }
            }
        }

        static void Joints(BlockInfo b, Marks marks)
        {
            // sidewalk slab joints every 1.5 m across the ring, and a pale curb edge
            for (int k = 0; k < 4; k++)
            {
                var n = N(k); var t = T(k);
                for (float s = -21f; s <= 21.01f; s += 1.5f)
                    marks.Line(b.center + n * 20.4f + t * s, n, t, 2.5f, 0.04f, SidewalkTop + 0.003f, "Joint");   // v75c: inside the walk (was 19 to 22 m, over the curb)
                marks.Line(b.center + n * 21.86f, t, n, 44f, 0.28f, SidewalkTop + 0.003f, "CurbEdge");
            }
        }

        // ---------------------------------------------------------------- placing

        // the cars people park: plain ones often, the lowrider and the taxi now and then
        static readonly string[] StreetCars = { "sedan", "sedan-clean", "coupe", "pickup", "hatchback", "suv", "sedan", "van", "minivan", "sedan-clean", "lowrider", "suv", "luxury-sedan", "pickup", "taxi", "coupe", "hatchback", "minivan" };
        static string StreetCar(int deal) => StreetCars[((deal % StreetCars.Length) + StreetCars.Length) % StreetCars.Length];

        // one merged mesh pair for each kind of car, shared by all its paints
        static readonly Dictionary<string, (Mesh lod0, Mesh lod1, List<Material> order)> carMeshes = new();

        static void Car(string kind, BlockInfo b, Vector3 at, Quaternion rot, Transform parent, float jitter = 0f, float lean = 0f)
        {
            // a long vehicle keeps clear over its whole length
            float reach = lean > 0f ? 2f : Mathf.Max(4f, VehicleBuilder.V2Length(kind) * 0.5f + 0.5f);
            if (Blocked(at, reach) || InLandmark(at, Mathf.Max(3f, reach - 1f))) return;
            // v75u: the paint is dealt from where the car stands, so a street is not five of one color
            string color = VehicleBuilder.PaintName(kind, Mathf.Abs(Mathf.RoundToInt(at.x * 3.1f + at.z * 1.7f)) + b.id);
            string key = color == null ? $"car-{kind}" : $"car-{kind}-{color}";
            if (!batches.TryGetValue(key, out var batch))
            {
                if (!carMeshes.TryGetValue(kind, out var cm))
                {
                    // the full car up close and its far version (Models/Cars/V2/LOD1) past CarLod.SwitchMeters, fitted the same way
                    var near = VehicleBuilder.ParkedCar(kind);
                    var order = new List<Material>();
                    // cars stay uncompressed: Low mesh compression quantized glass and lamp verts and drew triangle edges
                    var lod0 = MeshMerge.Merge(near, m => m, order, false, $"{MeshDir}/Props/car-{kind}.asset", compress: false);
                    Mesh lod1 = null;
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(VehicleBuilder.V2Glb(kind, true)) != null)
                    {
                        var far = VehicleBuilder.ParkedCar(kind, true);
                        VehicleMeshFix.KeepNearPanes(far, near);
                        MeshIntegrityFix.ApplyVehicle(far);
                        lod1 = MeshMerge.Merge(far, m => m, order, false, $"{MeshDir}/Props/car-{kind}-lod1.asset", compress: false);
                        Object.DestroyImmediate(far);
                    }
                    Object.DestroyImmediate(near);
                    carMeshes[kind] = cm = (lod0, lod1, order);
                }
                var mats = color == null ? cm.order
                    : cm.order.Select(m => m != null && m.name.EndsWith("_body") ? VehicleBuilder.Painted(m, kind, color) : m).ToList();
                batch = NewBatch(key, cm.lod0, cm.lod1, mats, StreetEmpire.Vehicles.CarLod.SwitchMeters, 150f, true);
                batch.shadowDistance = 40f; batch.renderingLayers = 5;   // layer 3: the day fill reaches cars; the night fill (layer 2) does not, see DayCycle.CarGlow
            }
            var car = new GameObject($"Parked {kind}");
            car.transform.SetParent(parent, false);
            car.transform.SetPositionAndRotation(at, rot * Quaternion.Euler(0, Jit(jitter * 6f), lean));
            var box = car.AddComponent<BoxCollider>(); box.center = batch.lod0.bounds.center; box.size = batch.lod0.bounds.size;
            var mk = car.AddComponent<PropMarker>(); mk.kind = "parked car"; mk.model = kind; mk.blockId = b.id;
            placed[key].Add(car.transform.localToWorldMatrix);
            tris += MeshMerge.Triangles(batch.lod0);
            Count("parked car");
        }

        static PropBatch NewBatch(string key, Mesh lod0, Mesh lod1, List<Material> order, float lod1At, float cullAt, bool shadows)
        {
            var bs = lod0.bounds; if (lod1) bs.Encapsulate(lod1.bounds);
            foreach (var m in order) if (m != null && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
            var batch = new PropBatch
            {
                name = key, lod0 = lod0, lod1 = lod1, materials = order.ToArray(), lod1Distance = lod1At, cullDistance = cullAt,
                castShadows = shadows, center = bs.center, radius = bs.extents.magnitude,
            };
            batches[key] = batch; placed[key] = new List<Matrix4x4>();
            return batch;
        }

        /// <summary>Draw rules per model: where the lower detail mesh takes over, how far it draws, shadows.</summary>
        static (float lod1, float cull, bool shadows) Rule(string model)
        {
            if (model.StartsWith("edge-")) return (99999f, 2000f, false);   // the far ring: no lower level, no shadows
            if (model is "street-lamp-1") return (20f, 170f, true);
            if (model is "utility-pole" or "traffic-signal" or "stop-sign" or "sign-post" or "bus-shelter" or "bus-stop-sign"
                || model.StartsWith("tree-") || model.StartsWith("palm-") || model.StartsWith("street-blade")) return (40f, 170f, true);
            if (model is "grass-clump") return (14f, 40f, false);
            if (model is "dry-shrub" or "newspaper-box" or "mailbox") return (18f, 55f, false);   // small, low: no shadow caster pass (draw calls back toward v67)
            if (model is "covered-car") return (18f, 45f, false);   // 6,000 triangles in a back yard: near only, no shadow pass
            if (model is "manhole" or "cardboard-box" or "crate" or "trashbag" or "tyre") return (15f, 45f, false);
            if (model is "wood-fence" or "chainlink-panel" or "chainlink-post" or "hedge" or "dry-hedge" or "dumpster" or "road-barrier" or "bench") return (22f, 80f, true);
            return (18f, 60f, true);
        }

        /// <summary>How far a prop's shadow is drawn: tall ones throw long shadows that read from farther away;
        /// the rest stop at 30 m (the buildings keep the full Ultra 100 m).</summary>
        static float ShadowReach(string model) =>
            model is "street-lamp-1" or "utility-pole" or "traffic-signal" or "bus-shelter" || model.StartsWith("tree-") || model.StartsWith("palm-") ? 60f : 30f;

        /// <summary>The model merged into one mesh per material (and its LOD1, from Models/Props/LOD1), made once.
        /// Mirror stays in the mesh (negative scale would flip winding). Placement scale lives on the instance matrix.</summary>
        static PropBatch Batch(string model, bool mirrorX, string variant)
        {
            // bake only the mirror: glTFast folds a lone root node's offset into the prefab root, so mirroring after
            // that offset moved the signals. Scale is applied per copy on the instance matrix, so grass, palms and
            // stretched chain link panels share one mesh instead of one batch per size.
            var rootScale = mirrorX ? new Vector3(-1f, 1f, 1f) : Vector3.one;
            string key = model + (mirrorX ? "@mx" : "") + (variant != null ? "#" + variant : "");
            if (batches.TryGetValue(key, out var have)) return have;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.glb");
            if (asset == null) { Debug.LogError($"[PropBuilder] missing prop model {model}"); return null; }
            Func<Material, Material> map = m => Variant(PropMat(model, m), variant);
            var order = new List<Material>();
            string name = key.Replace("#", "-").Replace("@", "-").Replace(".", "_");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            var lod0 = MeshMerge.Merge(inst, map, order, rootScale, $"{MeshDir}/Props/{name}.asset");
            Object.DestroyImmediate(inst);
            Mesh lod1 = null;
            var low = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/LOD1/{model}.glb");
            if (low != null)
            {
                inst = (GameObject)PrefabUtility.InstantiatePrefab(low);
                lod1 = MeshMerge.Merge(inst, map, order, rootScale, $"{MeshDir}/Props/{name}-lod1.asset");
                Object.DestroyImmediate(inst);
            }
            var (l1, cull, sh) = Rule(model);
            var nb = NewBatch(key, lod0, lod1, order, l1, cull, sh);
            nb.shadowDistance = ShadowReach(model);
            return nb;
        }

        /// <summary>The second signal group (the east-west streets) lights its own copies of the lens materials.</summary>
        static Material Variant(Material m, string variant)
        {
            if (m == null || variant != "B" || !m.name.Contains("lens_")) return m;
            string path = $"{MatDir}/{m.name}_B.mat";
            var b = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (b == null) { b = new Material(m); AssetDatabase.CreateAsset(b, path); } else b.CopyPropertiesFromMaterial(m);
            b.shader = m.shader; b.shaderKeywords = m.shaderKeywords; b.enableInstancing = true;
            EditorUtility.SetDirty(b);
            return b;
        }

        static GameObject Place(string model, string kind, int blockId, Vector3 pos, Quaternion rot, Transform parent, Col col, float cull,
            Vector3? scale = null, float pole = 0.1f, Vector3? poleAt = null, bool mirrorX = false, float lift = 0f, string variant = null)
        {
            if (col != Col.None && Blocked(pos, 1.2f)) return null;
            var sc = scale ?? Vector3.one;
            var batch = Batch(model, mirrorX, variant);
            if (batch == null) return null;
            // keep the previous landmark radius: the baked mesh extents were already scaled, then multiplied by
            // scale again, so the same props stay out of the landmark lots
            float sx = Mathf.Abs(sc.x), sy = Mathf.Abs(sc.y), sz = Mathf.Abs(sc.z);
            var ext = batch.lod0.bounds.extents;
            if (landmarkBoxes.Count > 0 && InLandmark(pos, Mathf.Max(ext.x * sx * sx, ext.z * sz * sz, ext.x * sx * sz, ext.z * sz * sx) + 0.15f)) return null;
            var holder = new GameObject($"{kind} ({model})");
            holder.transform.SetParent(parent, false);
            // colliders stay in world units on a unit-scale holder: palm poles keep their authored radius, and a
            // bounds box grows with the same scale the instance matrix draws
            var b = batch.lod0.bounds;
            var scaledCenter = Vector3.Scale(b.center, sc);
            var scaledSize = Vector3.Scale(b.size, new Vector3(sx, sy, sz));
            if (col == Col.Bounds) { var c = holder.AddComponent<BoxCollider>(); c.center = scaledCenter; c.size = scaledSize; }
            else if (col == Col.Pole)
            {
                var c = holder.AddComponent<BoxCollider>();
                var at = poleAt ?? Vector3.zero;
                float h = Mathf.Min(scaledSize.y, 4f);
                c.center = new Vector3(at.x, h / 2, at.z); c.size = new Vector3(pole * 2, h, pole * 2);
            }
            holder.transform.SetPositionAndRotation(pos + Vector3.up * lift, rot);
            var mk = holder.AddComponent<PropMarker>(); mk.kind = kind; mk.model = model; mk.blockId = blockId;
            var matrix = holder.transform.localToWorldMatrix;
            if (sc != Vector3.one) matrix *= Matrix4x4.Scale(sc);
            placed[batch.name].Add(matrix);
            tris += MeshMerge.Triangles(batch.lod0);
            Count(kind);
            return holder;
        }

        static void Count(string kind) { counts.TryGetValue(kind, out int c); counts[kind] = c + 1; }

        static void Static(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>Places the scene builder already used: the player, the cars, Unc, people, the job.</summary>
        static void KeepClear()
        {
            keep = new List<(Vector3, float)>();
            foreach (var c in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) keep.Add((c.transform.position, 1.6f));
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) keep.Add((c.transform.position, 4.5f));
            foreach (var m in Object.FindObjectsByType<MissionRunner>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (m.giver) keep.Add((m.giver.position, 2.5f));
        }

        /// <summary>v75t: the footprints of the landmark lots (SceneBuilder.Landmarks). Those files can be wider or
        /// deeper than the 13 m lot and reach into the side yards, so a prop or a parked car that would stand
        /// inside one is not placed. Props around every other building are placed as before.
        /// Curb, sidewalk and street props (lamps, poles, signals, parked cars at the curb) stand more than 20 m out
        /// from the block center, past any lot, so only spots inside the block are checked.</summary>
        static List<(Bounds box, Vector3 block)> landmarkBoxes = new();

        static void LandmarkBoxes()
        {
            Physics.SyncTransforms();
            landmarkBoxes = Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None)
                .Where(m => (m.kind == "landmark" || SceneBuilder.AtlasFinished.Contains(m.model)) && m.GetComponent<BoxCollider>() != null)
                .Select(m => (m.GetComponent<BoxCollider>().bounds, m.transform.parent != null ? m.transform.parent.position : m.transform.position)).ToList();
        }

        static bool InLandmark(Vector3 p, float r)
        {
            foreach (var (b, c) in landmarkBoxes)
            {
                if (Mathf.Abs(p.x - c.x) > 19.9f || Mathf.Abs(p.z - c.z) > 19.9f) continue;
                if (p.x > b.min.x - r && p.x < b.max.x + r && p.z > b.min.z - r && p.z < b.max.z + r) return true;
            }
            return false;
        }

        static bool Blocked(Vector3 p, float r)
        {
            foreach (var (q, kr) in keep) { var d = p - q; d.y = 0; if (d.magnitude < r + kr) return true; }
            return false;
        }

        // ---------------------------------------------------------------- materials

        static void LoadManifest()
        {
            manifest = new Dictionary<string, Entry>();
            var path = $"{Tex}/manifest.json";
            if (!File.Exists(path)) { Debug.LogWarning("[PropBuilder] no prop texture manifest"); return; }
            foreach (var e in JsonUtility.FromJson<Manifest>(File.ReadAllText(path)).materials) manifest[$"{e.prop}|{e.material}"] = e;
        }

        /// <summary>v75r: if a curb palm would stand in front of the takeout or check cashing board, slide it
        /// along the curb to the side of that lot (further for check cashing, so CHECK CASHING is clear).
        /// The instancer records the matrix at Place, so this runs first.</summary>
        static float PalmOffSignedFront(BlockInfo b, int k, float s)
        {
            var pos = At(b, k, CurbLine, s, SidewalkTop);
            var nCurb = N(k); var tCurb = T(k);
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                if (m.model != "store-takeout" && m.model != "store-check-cashing") continue;
                if (m.blockId != b.id) continue;
                var col = m.GetComponent<BoxCollider>();
                var bb = col ? col.bounds : new Bounds(m.transform.position, Vector3.one * 8f);
                var blk = new Vector3(b.center.x, 0f, b.center.z);
                var n = m.transform.forward; n.y = 0f; if (n.sqrMagnitude < 1e-6f) continue; n.Normalize();
                var outward = bb.center - blk; outward.y = 0f;
                if (Vector3.Dot(n, outward) < 0f) n = -n;
                if (Vector3.Dot(nCurb, n) < 0.7f) continue;
                var t = Vector3.Cross(Vector3.up, n);
                var face = bb.center + n * Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z))));
                face.y = 0f;
                var dp = pos; dp.y = 0f; dp -= face;
                float along = Vector3.Dot(dp, n);
                float side = Vector3.Dot(dp, t);
                float halfW = Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(t.x), 0f, Mathf.Abs(t.z))));
                // v75r: check cashing needs more room (v75q still left a trunk over CH). Takeout can stay closer.
                float slop = m.model == "store-check-cashing" ? 3.5f : 1.2f;
                float extra = m.model == "store-check-cashing" ? 6.0f : 2.2f;
                if (along < -1f || along > 12f || Mathf.Abs(side) > halfW + slop) continue;
                float dest = ((side > 0.05f || (Mathf.Abs(side) <= 0.05f && s >= 0f)) ? 1f : -1f) * (halfW + extra);
                var np = face + t * dest + n * along;
                s = Vector3.Dot(np - new Vector3(b.center.x, 0f, b.center.z), tCurb);
                break;
            }
            return s;
        }

        /// <summary>Whether a garage (auto garage, tire shop or chop shop) opens onto this half of the side, and how far from the side's middle its
        /// front begins.</summary>
        static bool GarageFront(BlockInfo b, int k, float s, out float edge)
        {
            var n = N(k); var t = T(k); edge = 0f;
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                if (m.blockId != b.id || m.model == null || !(m.model.Contains("garage") || m.model.Contains("tire") || m.model.Contains("chop-shop")) || Vector3.Dot(m.transform.forward, n) < 0.7f) continue;
                var col = m.GetComponent<BoxCollider>(); if (col == null) continue;
                float at = Vector3.Dot(m.transform.TransformPoint(col.center) - b.center, t), half = col.size.x * Mathf.Abs(m.transform.lossyScale.x) * 0.5f;
                if (at * s <= 0f) continue;
                edge = Mathf.Max(0f, Mathf.Abs(at) - half); return true;
            }
            return false;
        }

        /// <summary>A pole's place along the curb, moved toward the middle of the side when it would stand in front of a garage
        /// (Matthew, Dec 29: "there is a light pole right in front of our chop shop door").</summary>
        static float OffGarage(BlockInfo b, int k, float s, float room) => GarageFront(b, k, s, out float edge) && Mathf.Abs(s) > edge - room ? Mathf.Sign(s) * Mathf.Max(0.5f, edge - room) : s;

        /// <summary>One loose copy of a prop model with its URP materials (the mugger's bat), outside the merged batches.</summary>
        public static GameObject Loose(string model)
        {
            if (manifest == null) LoadManifest();
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.glb");
            if (asset == null) { Debug.LogError($"[PropBuilder] missing prop model {model}"); return null; }
            var go = (GameObject)Object.Instantiate(asset); go.name = model;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(m => PropMat(model, m)).ToArray();
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return go;
        }

        static Material PropMat(string prop, Material src)
        {
            if (src == null) return null;
            string key = $"{prop}|{src.name}";
            if (mats.TryGetValue(key, out var done) && done != null) return done;
            if (!manifest.TryGetValue(key, out var e))
                e = manifest.Values.FirstOrDefault(x => x.prop == prop && (src.name.StartsWith(x.material) || x.material.StartsWith(src.name)));
            if (e == null)
            {
                Debug.LogWarning($"[PropBuilder] no manifest entry for {prop} material {src.name}, using a plain copy");
                e = new Entry { prop = prop, material = src.name, alpha = "OPAQUE", color = new[] { 0.5f, 0.5f, 0.5f, 1f }, metallic = 0, roughness = 0.8f, tiling = new[] { 1f, 1f } };
            }
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{Safe(prop)}__{Safe(e.material)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); } else m.shader = lit;
            Texture2D Tx(string f) => string.IsNullOrEmpty(f) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/{f}");
            var c = e.color != null && e.color.Length == 4 ? new Color(e.color[0], e.color[1], e.color[2], e.color[3]) : Color.white;
            var col = c.gamma; col.a = c.a;     // glTF factors are linear; material colors are entered in sRGB
            m.SetTexture("_BaseMap", Tx(e.basecolor));
            var tiling = e.tiling != null && e.tiling.Length == 2 ? new Vector2(e.tiling[0], e.tiling[1]) : Vector2.one;
            m.SetTextureScale("_BaseMap", tiling);
            var nm = Tx(e.normal); m.SetTexture("_BumpMap", nm); m.SetFloat("_BumpScale", 1f);
            if (nm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            var ms = Tx(e.metalsmooth);
            if (ms != null)
            {
                m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            else
            {
                m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", Mathf.Clamp01(e.metallic)); m.SetFloat("_Smoothness", Mathf.Clamp(1f - e.roughness, 0f, 0.9f));
            }
            bool glass = e.material.ToLowerInvariant().Contains("glass");
            bool cutout = !glass && e.alpha != "OPAQUE";
            m.SetShaderPassEnabled("ShadowCaster", !glass);
            if (glass)
            {
                if (ms == null && Tx(e.basecolor) == null) col = new Color(0.62f, 0.72f, 0.78f, 0.28f); else col.a = Mathf.Min(col.a, 0.45f);
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_AlphaClip", 0); m.DisableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaToMask", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent; m.SetFloat("_Cull", 0f);
            }
            else
            {
                m.SetFloat("_Surface", 0); m.SetFloat("_ZWrite", 1); m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.Zero);
                if (cutout)
                {
                    m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", e.alpha == "MASK" ? e.cutoff : 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaToMask", 1f);   // alpha to coverage under MSAA: soft cut edges
                    m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                else
                {
                    m.SetFloat("_AlphaClip", 0); m.DisableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaToMask", 0f);
                    m.SetOverrideTag("RenderType", "Opaque"); m.renderQueue = -1;
                }
                // Poly Haven scans can be open shells (inside of a bin, a lamp cage), so they stay two sided;
                // our own modeled props are closed and cull their backs
                m.SetFloat("_Cull", cutout || ms != null ? 0f : 2f);
            }
            // v75: the signal mast read pure black (a 15% gray base, 60% metal and a dull sky to reflect): painted
            // steel gray now, mostly not metal
            if (prop == "traffic-signal" && e.material.Contains("pole")) { col = new Color(Mathf.Min(1, col.r * 2.6f), Mathf.Min(1, col.g * 2.6f), Mathf.Min(1, col.b * 2.6f), col.a); m.SetFloat("_Metallic", 0.4f); }
            // the street name blades are flat two faced boards: cull the back so the far face's mirrored print never shows
            if (prop.StartsWith("street-blade")) m.SetFloat("_Cull", 2f);
            m.SetColor("_BaseColor", col);
            var emap = Tx(e.emission);
            bool signLit = e.material != null && (e.material.Contains("sign_lit") || e.material.Contains("liquor_sign"));
            if (emap != null && signLit)
            {
                // v75q: DayCycle ramps signMaterials from 0.10 by day to full at night. The glTF factor is
                // 0 to 1; the color is boosted a little so the letters read at night, less than v75p so the
                // boards stay subtle at 14:00 and the price totem does not bloom out the grades.
                var ef = e.emissive != null && e.emissive.Length >= 3 ? e.emissive : new[] { 1f, 0.77f, 0.43f };
                float boost = prop == "gas-price-sign" ? 1.15f : 1.55f;
                m.SetTexture("_EmissionMap", emap);
                m.SetColor("_EmissionColor", new Color(ef[0], ef[1], ef[2]) * boost);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else if (emap != null)
            {
                // v75j: the far towers (our own Blender boxes, tools/model_edge.py, not Sovereign Asset) no longer
                // glow: their lit window map is not wired (Matthew: only his finished files' windows light)
                m.SetTexture("_EmissionMap", null); m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
            }
            else if (e.material.StartsWith("lens_"))
            {
                // the traffic light lenses glow through TrafficSignalCycle; off by default. v75c: an unlit lens is
                // dark tinted glass (a bright red base read as lit next to the green by day, Matthew 08:23)
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                col = new Color(col.r * 0.22f, col.g * 0.22f, col.b * 0.22f, 1f); m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", 0.85f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else if (prop == "street-lamp-1" && glass)
            {
                // v75c: dark by default; LampLights lights a run-time copy with the night ramp (Matthew: the globes
                // glowed at 07:20 and 09:36)
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            mats[key] = m;
            return m;
        }

        public static Material Plain(string name, Color c, float smooth, bool unlit = false)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var sh = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Textured(string name, string basecolor, string normal, float tile, float smooth, Color tint)
        {
            var m = Plain(name, tint, smooth);
            var bc = AssetDatabase.LoadAssetAtPath<Texture2D>(basecolor);
            var nm = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normal) : null;
            m.SetTexture("_BaseMap", bc); m.SetTextureScale("_BaseMap", new Vector2(tile, tile));
            m.SetTexture("_BumpMap", nm); m.SetFloat("_BumpScale", 1f);
            if (nm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        static string Safe(string s) => new string((s ?? "mat").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());

        // ---------------------------------------------------------------- block pass (one block dressed as a real street)

        /// <summary>The block that has had the street pass: block 1, across the street from where a new game starts,
        /// with the card table on its corner. More stands on its curbs (trash put out by the lamps, bins, newspaper
        /// boxes, pallets, cones round a road patch, milk crates), and its ground is worn: gutter grime, a dirt line
        /// along the lots and walls, cracks, oil, asphalt patches and puddles that take a sheen at night (NightLook).
        /// Everything goes through Place and the instancer like the rest of the props; the ground wear is flat
        /// quads in the Marks meshes. Nothing with a collider stands in the walkers' lane (20.4 to 21.6 m).</summary>
        public const int PassBlock = 1;
        /// <summary>The puddle material (PropBuilder makes it, NightLook gives it its sheen at night).</summary>
        public static Material WetMaterial { get; private set; }

        static void BlockPass(BlockInfo b, Transform parent, Marks marks)
        {
            if (parent == null) return;
            PassModels();
            var r = new System.Random(8101);   // its own dice: the rest of the town is dealt as before
            float J(float a) => (float)(r.NextDouble() * 2 - 1) * a;
            Quaternion Spin() => Quaternion.Euler(0, J(180), 0);
            const float Curb = CurbLine + 0.15f;   // 21.9 m: between the walkers' lane and the curb edge
            for (int k = 0; k < 4; k++)
            {
                // trash put out at the curb beside the lamp, a bag fallen into the gutter, a flattened box
                float lamp = k % 2 == 0 ? -10f : 10f, by = -1f;
                if (GarageFront(b, k, lamp, out _)) { lamp = OffGarage(b, k, lamp, 1.1f); by = -Mathf.Sign(lamp); }   // the lamp has moved off a garage's door: so has its trash
                for (int i = 0; i < 3; i++)
                    Place("trashbag", "junk", b.id, At(b, k, Curb + J(0.1f), lamp + by * (1.3f + i * 0.56f) + J(0.08f), SidewalkTop), Spin(), parent, Col.None, 0.02f);
                Place("trashbag", "junk", b.id, At(b, k, 22.55f, lamp + by * 1.9f, 0f), Spin(), parent, Col.None, 0.02f);
                Place("cardboard-box", "junk", b.id, At(b, k, 22.6f, lamp + by * 3.1f, 0f), Spin(), parent, Col.None, 0.02f);
                PassGround(b, k, marks, r, k.ToString());
            }
            Vector3 n = N(0), t = T(0);
            // east side, the one a new game looks at: a rusty bin, newspaper boxes at the curb, pallets by the lot
            // fence, cones round a patch in the parking lane, milk crates by the corner
            Place("trash-can-rust", "trash can", b.id, At(b, 0, Curb, -8.4f, SidewalkTop), Quaternion.identity, parent, Col.Bounds, 0.012f);
            Place("newspaper-box", "newspaper box", b.id, At(b, 0, Curb, 11.2f, SidewalkTop), Face(-n), parent, Col.Bounds, 0.012f);
            Place("newspaper-box", "newspaper box", b.id, At(b, 0, Curb, 11.85f, SidewalkTop), Face(-n), parent, Col.Bounds, 0.012f);
            for (int i = 0; i < 3; i++)
                Place("pallet", "pallet", b.id, At(b, 0, 19.58f, 4.3f, SidewalkTop + i * PalletHeight), Face(t) * Quaternion.Euler(0, J(5f), 0), parent, i == 0 ? Col.Bounds : Col.None, 0.012f);
            Place("pallet", "pallet", b.id, At(b, 0, 18.82f, 2.3f, SidewalkTop), Face(n) * Quaternion.Euler(74f, 0, 0), parent, Col.None, 0.012f, lift: 0.5f);   // stood against the lot fence
            foreach (var (d, s2) in new[] { (22.75f, 8.1f), (23.75f, 9.4f), (23.7f, 11.2f), (22.7f, 12.3f) })
                Place("traffic-cone", "cone", b.id, At(b, 0, d, s2, 0f), Spin(), parent, Col.None, 0.02f);
            Place("traffic-cone", "cone", b.id, At(b, 0, 22.5f, 13.4f, 0f), Quaternion.Euler(0, 40f, 0) * Quaternion.Euler(84f, 0, 0), parent, Col.None, 0.02f, lift: 0.13f);
            marks.Pad("PassPatch0", At(b, 0, 23.4f, 10.2f, 0), t, n, 3.4f, 1.9f, 0.006f);
            marks.Decal("PassPuddle0", At(b, 0, 23.0f, 9.9f, 0.012f), t, n, Vector3.up, 2.3f, 1.25f, WetPuddle2);
            Place("milk-crate", "milk crate", b.id, At(b, 0, Curb, 17.0f, SidewalkTop), Quaternion.Euler(0, 8f, 0), parent, Col.None, 0.02f, lift: 0.14f, variant: "blue");
            Place("milk-crate", "milk crate", b.id, At(b, 0, Curb, 17.02f, SidewalkTop), Quaternion.Euler(0, 31f, 0), parent, Col.None, 0.02f, lift: 0.42f, variant: "red");
            Place("milk-crate", "milk crate", b.id, At(b, 0, Curb + 0.03f, 16.5f, SidewalkTop), Quaternion.Euler(0, -12f, 0) * Quaternion.Euler(90f, 0, 0), parent, Col.None, 0.02f, lift: 0.17f, variant: "black");
            // north side: a bench in the gap, a tyre against the lamp, a barrel, boxes by the newspaper boxes, a cone
            n = N(2); t = T(2);
            Place("bench", "bench", b.id, At(b, 2, InnerLine, 4.5f, SidewalkTop), Face(n), parent, Col.Bounds, 0.012f);
            Place("tyre", "junk", b.id, At(b, 2, Curb + 0.05f, -9.1f, SidewalkTop), Quaternion.Euler(90, J(180), 0), parent, Col.None, 0.02f, lift: 0.08f);
            Place("barrel", "junk", b.id, At(b, 2, Curb, 8.6f, SidewalkTop), Spin(), parent, Col.Bounds, 0.02f);
            Place("cardboard-box", "junk", b.id, At(b, 2, 19.5f, -2.7f, SidewalkTop), Quaternion.Euler(0, 14f, 0), parent, Col.None, 0.02f);
            Place("cardboard-box", "junk", b.id, At(b, 2, 19.45f, -3.35f, SidewalkTop), Quaternion.Euler(0, -22f, 0), parent, Col.None, 0.02f);
            Place("traffic-cone", "cone", b.id, At(b, 2, Curb, 12.2f, SidewalkTop), Spin(), parent, Col.None, 0.02f);
            Place("milk-crate", "milk crate", b.id, At(b, 2, Curb, -16.4f, SidewalkTop), Quaternion.Euler(0, 25f, 0), parent, Col.None, 0.02f, lift: 0.14f, variant: "black");
            // west side: tyres and a plastic crate at the curb
            Place("tyre", "junk", b.id, At(b, 1, Curb + 0.05f, -4.2f, SidewalkTop), Quaternion.Euler(90, J(180), 0), parent, Col.None, 0.02f, lift: 0.08f);
            Place("crate", "junk", b.id, At(b, 1, Curb, -5.3f, SidewalkTop), Spin(), parent, Col.None, 0.02f);
            Place("pallet", "pallet", b.id, At(b, 1, 22.95f, -12.2f, 0f), Face(T(1)) * Quaternion.Euler(0, J(8f), 0), parent, Col.None, 0.012f);
            // south side, the bus stop: a bin and a newspaper box at the curb for the people waiting
            Place("trash-can", "trash can", b.id, At(b, 3, Curb, 2.7f, SidewalkTop), Quaternion.identity, parent, Col.Bounds, 0.012f);
            Place("newspaper-box", "newspaper box", b.id, At(b, 3, Curb, 4.3f, SidewalkTop), Face(-N(3)), parent, Col.Bounds, 0.012f);
            Place("traffic-cone", "cone", b.id, At(b, 3, 22.6f, -6.4f, 0f), Spin(), parent, Col.None, 0.02f);
        }

        /// <summary>The wear on one side of the pass block: grime the length of the gutter and along the inside of
        /// the walk, cracks and oil on the road, cracks, stains and litter on the walk, two asphalt patches, puddles
        /// in the gutter and one out under the lamp.</summary>
        static void PassGround(BlockInfo b, int k, Marks marks, System.Random r, string tag)
        {
            var n = N(k); var t = T(k);
            string dec = $"PassDecal{tag}", wet = $"PassWet{tag}", patch = $"PassPatch{tag}", puddle = $"PassPuddle{tag}";
            float U() => (float)r.NextDouble();
            (Vector3 right, Vector3 up) Turn() { float a = U() * Mathf.PI * 2f; var rt = Mathf.Cos(a) * t + Mathf.Sin(a) * n; return (rt, Vector3.Cross(Vector3.up, rt) * -1f); }
            for (int i = 0; i < 4; i++)
            {
                float s = -16.5f + i * 11f;
                // dark against the curb, fading out into the lane; every other piece is turned end for end
                marks.Decal(wet, At(b, k, 22.15f + 0.6f, s, 0.007f), i % 2 == 0 ? t : -t, n, Vector3.up, 11.3f, 1.2f, WetDust);
                marks.Decal(wet, At(b, k, 19.34f, s, SidewalkTop + 0.005f), i % 2 == 0 ? -t : t, n, Vector3.up, 11.3f, 0.68f, WetStrip);
            }
            for (int i = 0; i < 6; i++)
            {
                float s = -15f + i * 6f + (U() - 0.5f) * 3f;
                var (rt, up) = Turn(); float size = 2.4f + U() * 1.4f;
                marks.Decal(dec, At(b, k, 23.4f + U() * 4.6f, s, 0.008f), rt, up, Vector3.up, size, size, Tile(Cracks[r.Next(3)]));
                if (i % 2 == 0) { (rt, up) = Turn(); size = 1.5f + U() * 1.1f; marks.Decal(dec, At(b, k, ParkLine + (U() - 0.5f) * 1.2f, s + 2.5f, 0.009f), rt, up, Vector3.up, size, size, Tile(Oils[r.Next(3)])); }
                if (i % 2 == 1) { (rt, up) = Turn(); marks.Decal(dec, At(b, k, 22.7f + U() * 0.4f, s - 1.6f, 0.01f), rt, up, Vector3.up, 1.3f, 1.3f, Tile(Litters[r.Next(2)])); }
            }
            for (int i = 0; i < 5; i++)
            {
                float s = -16f + i * 8f + (U() - 0.5f) * 4f;
                var (rt, up) = Turn(); float size = 1.3f + U() * 0.7f;
                marks.Decal(dec, At(b, k, 20.1f + U() * 1.2f, s, SidewalkTop + 0.006f), rt, up, Vector3.up, size, size, Tile(i == 3 ? Litters[1] : Cracks[r.Next(3)]));
                (rt, up) = Turn(); size = 1.1f + U() * 1.0f;
                marks.Decal(wet, At(b, k, 19.9f + U() * 1.6f, s + 3.5f, SidewalkTop + 0.007f), rt, up, Vector3.up, size, size, i % 2 == 0 ? WetStain : WetStain2);
            }
            for (int i = 0; i < 2; i++)
                marks.Pad(patch, At(b, k, 25.2f + U() * 2.2f, (i == 0 ? -9f : 5f) + (U() - 0.5f) * 6f, 0), t, n, 2.4f + U() * 1.8f, 1.3f + U() * 0.9f, 0.006f);
            foreach (float s in new[] { -3.5f + (U() - 0.5f) * 3f, 14.5f - U() * 2f })
                marks.Decal(puddle, At(b, k, 22.15f + 0.72f, s, 0.012f), U() < 0.5f ? t : -t, n, Vector3.up, 2.0f + U() * 1.2f, 1.2f + U() * 0.3f, U() < 0.5f ? WetPuddle1 : WetPuddle2);
            float lamp = k % 2 == 0 ? -10f : 10f;
            marks.Decal(puddle, At(b, k, 23.9f, lamp + 1.2f, 0.012f), t, n, Vector3.up, 3.0f, 1.9f, WetPuddle1);
            // tyre marks where somebody pulled away hard
            marks.Decal(wet, At(b, k, 25.6f + U() * 1.6f, -4f + U() * 12f, 0.009f), U() < 0.5f ? t : -t, n, Vector3.up, 8f, 2.3f, WetSkid);
        }

        /// <summary>The rest of the town after the pass block: every other block gets the same worn ground on all four
        /// sides (one mesh per block and kind, so the nearest lamps reach it) and a little put out at the curb: two
        /// trash bags by each lamp on the side toward the middle of the block, clear of the curb palms, and now and
        /// then a tyre, a crate, a box or a cone. Nothing here has a collider, nothing stands in the roadway where the
        /// parked cars are dealt, and the spots kept clear for the story stay clear. Its own dice per block.</summary>
        static void BlockWear(BlockInfo b, Transform parent, Marks marks)
        {
            if (parent == null) return;
            PassModels();
            var r = new System.Random(8200 + b.id * 13);
            float J(float a) => (float)(r.NextDouble() * 2 - 1) * a;
            Quaternion Spin() => Quaternion.Euler(0, J(180), 0);
            const float Curb = CurbLine + 0.15f;
            void Put(string model, string kind, Vector3 at, Quaternion rot, float lift = 0f, string variant = null)
            {
                if (Blocked(at, 0.8f)) return;
                Place(model, kind, b.id, at, rot, parent, Col.None, 0.02f, lift: lift, variant: variant);
            }
            for (int k = 0; k < 4; k++)
            {
                PassGround(b, k, marks, r, "B" + b.id);
                float lamp = k % 2 == 0 ? -10f : 10f, toMid = k % 2 == 0 ? 1f : -1f;
                int bags = r.Next(4);   // none on a quarter of the sides
                for (int i = 0; i < Mathf.Min(bags, 2); i++)
                    Put("trashbag", "junk", At(b, k, Curb + J(0.1f), lamp + toMid * (1.25f + i * 0.56f) + J(0.06f), SidewalkTop), Spin());
                if (r.Next(5) < 3)
                {
                    float s = new[] { -15.6f, 0.5f, 15.6f }[r.Next(3)] + J(0.3f);
                    if (Mathf.Abs(s) < DriveHalf + 1f && Drive(b, k)) s = 15.6f;
                    var at = At(b, k, Curb, s, SidewalkTop);
                    switch (r.Next(5))
                    {
                        case 0: Put("tyre", "junk", At(b, k, Curb + 0.05f, s, SidewalkTop), Quaternion.Euler(90, J(180), 0), 0.08f); break;
                        case 1: Put("crate", "junk", at, Spin()); break;
                        case 2: Put("cardboard-box", "junk", at, Spin()); break;
                        case 3: Put("traffic-cone", "cone", at, Spin()); break;
                        default: Put("milk-crate", "milk crate", at, Spin(), 0.14f, new[] { "blue", "red", "black" }[r.Next(3)]); break;
                    }
                }
            }
        }

        /// <summary>Ground pass: what ties things to the ground. A soft dark skirt round the foot of every building
        /// (they stood on the grass and the walk like boxes set down on a table), and grass creeping over the hard
        /// straight edges where the yard meets the walk and where a lot's pad meets the yard. All of it goes in each
        /// block's own wet decal mesh, so no draw call is added.</summary>
        static void GroundPass(IList<BlockInfo> blocks, Marks marks)
        {
            string Set(int id) => id == PassBlock ? "PassWet0" : "PassWetB" + id;
            // the skirt starts under the building: its box takes in eaves and awnings, so the wall can stand that far in
            const float Skirt = 1.4f, Under = 0.45f, Yard = 19f;
            Physics.SyncTransforms();
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                var col = m.GetComponent<BoxCollider>(); if (col == null || m.transform.parent == null) continue;
                var box = col.bounds; var mid = m.transform.parent.position; string set = Set(m.blockId);
                // a front walk: where the front stands back from the sidewalk, a strip of concrete from the door side
                // to the walk. The barber stood in the middle of a lawn with no way to its door (phone, build 1dc9528).
                Vector3 fwd = m.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.5f)
                {
                    fwd.Normalize(); var side = new Vector3(-fwd.z, 0f, fwd.x);
                    float ext = Mathf.Abs(fwd.x) * box.extents.x + Mathf.Abs(fwd.z) * box.extents.z;
                    float front = Vector3.Dot(box.center - mid, fwd) + ext, gap = Yard + 0.05f - front;
                    float across = Mathf.Abs(Vector3.Dot(box.center - mid, side));
                    if (gap > 0.5f && gap < 9f && across < Yard - 1f)
                    {
                        var pc = mid + fwd * (front + gap * 0.5f) + side * Vector3.Dot(box.center - mid, side);
                        marks.Pad("Lot", pc, fwd, side, gap, 1.5f, YardTop + 0.004f);
                    }
                }
                for (int e = 0; e < 4; e++)
                {
                    // the four sides of the footprint: out is the way the shadow falls, run is along the wall
                    Vector3 outW = e == 0 ? Vector3.right : e == 1 ? Vector3.left : e == 2 ? Vector3.forward : Vector3.back, run = e < 2 ? Vector3.forward : Vector3.right;
                    float len = e < 2 ? box.size.z : box.size.x; int n = Mathf.Max(1, Mathf.CeilToInt(len / 2f)); float step = len / n;
                    var start = new Vector3(e == 0 ? box.max.x : e == 1 ? box.min.x : box.min.x, 0f, e == 2 ? box.max.z : e == 3 ? box.min.z : box.min.z);
                    for (int i = 0; i < n; i++)
                    {
                        var c = start + run * ((i + 0.5f) * step) + outW * (Skirt * 0.5f - Under);
                        float off = Mathf.Max(Mathf.Abs(c.x - mid.x), Mathf.Abs(c.z - mid.z));
                        if (off > CurbLine) continue;   // nothing hangs over the street
                        c.y = (off > Yard ? SidewalkTop : YardTop) + 0.0035f;
                        marks.Decal(set, c, run, outW, Vector3.up, step, Skirt, WetContact);
                    }
                }
            }
            foreach (var b in blocks)
            {
                var r = new System.Random(9300 + b.id * 17); float U() => (float)r.NextDouble();
                string set = Set(b.id);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 n = N(k), t = T(k);
                    // the yard's edge on the walk, between the two corner buildings
                    for (int i = 0; i < 6; i++)
                    {
                        float w = 0.42f + U() * 0.3f, s = -5.5f + i * 2.2f + (U() - 0.5f) * 0.5f;
                        bool gone = U() < 0.15f;
                        if (gone) continue;
                        if (Mathf.Abs(s) < DriveHalf + 1.2f && Drive(b, k)) { U(); continue; }   // not over the driveway
                        marks.Decal(set, At(b, k, Yard + w * 0.5f - 0.02f, s, SidewalkTop + 0.008f), U() < 0.5f ? t : -t, n, Vector3.up, 2.3f, w, WetOvergrowth);
                    }
                    int type = Pick(b.id, k); if (type == 0 || type == 3) continue;
                    // the lot's pad (12.6 m by 11.6 m about 13 m out): grass over all four of its edges, growing inward
                    for (int side = 0; side < 4; side++)
                    {
                        bool ends = side < 2; float len = ends ? 11.6f : 12.6f; int count = Mathf.RoundToInt(len / 2.3f);
                        for (int i = 0; i < count; i++)
                        {
                            float w = 0.4f + U() * 0.3f, a = -len * 0.5f + (i + 0.5f) * len / count;
                            if (U() < 0.2f) continue;
                            if (side == 3 && Mathf.Abs(a) < DriveHalf + 1.2f && Drive(b, k)) { U(); continue; }
                            Vector3 grow = side == 0 ? -t : side == 1 ? t : side == 2 ? n : -n, along = ends ? n : t;
                            var c = ends ? At(b, k, 13f + a, (side == 0 ? 1f : -1f) * (6.3f - w * 0.5f + 0.02f), LotTop + 0.006f)
                                         : At(b, k, 13f + (side == 2 ? -1f : 1f) * (5.8f - w * 0.5f + 0.02f), a, LotTop + 0.006f);
                            marks.Decal(set, c, U() < 0.5f ? along : -along, grow, Vector3.up, len / count, w, WetOvergrowth);
                        }
                    }
                }
            }
        }

        public const float PalletHeight = 0.144f;

        /// <summary>The props of the block pass that are built here, not modeled: a traffic cone, a wood pallet and
        /// the milk crate (the card table's seats, SceneBuilder.MilkCrateMesh) in three colors. Each is one merged
        /// mesh in the instancer like every other prop. Their materials are named prop__part like the manifest's.</summary>
        static void PassModels()
        {
            if (!batches.ContainsKey("traffic-cone"))
            {
                var orange = Plain("traffic-cone__orange", new Color(0.93f, 0.34f, 0.07f), 0.3f); var band = Plain("traffic-cone__band", new Color(0.88f, 0.88f, 0.85f), 0.45f);
                var temp = new GameObject("traffic-cone parts");
                Part(temp, orange, new Vector3(0, 0.015f, 0), new Vector3(0.36f, 0.03f, 0.36f));
                Part(temp, orange, new Vector3(0, 0.03f, 0), Vector3.one, Frustum(0.125f, 0.028f, 0.52f, 10));
                Part(temp, band, new Vector3(0, 0.03f + 0.26f, 0), Vector3.one, Frustum(0.083f, 0.062f, 0.11f, 10));
                Built("traffic-cone", temp, 50f, true);
            }
            if (!batches.ContainsKey("pallet"))
            {
                var wood = Textured("pallet__wood", $"{Tex}/wood-fence__fence_boards_basecolor.jpg", $"{Tex}/wood-fence__fence_boards_normal.jpg", 1f, 0.08f, new Color(0.82f, 0.76f, 0.66f));
                wood.SetTextureScale("_BaseMap", new Vector2(0.12f, 1f)); wood.SetTextureOffset("_BaseMap", new Vector2(0.13f, 0f));   // one board of the fence map, not all eight
                var temp = new GameObject("pallet parts");
                // 1.2 m by 1.0 m: five deck boards on three stringers, three boards underneath
                for (int i = 0; i < 5; i++) Part(temp, wood, new Vector3(0, 0.133f, -0.45f + i * 0.225f), new Vector3(1.2f, 0.022f, 0.1f + (i % 2) * 0.02f));
                for (int i = 0; i < 3; i++) Part(temp, wood, new Vector3(-0.56f + i * 0.56f, 0.072f, 0), new Vector3(0.045f, 0.1f, 1.0f));
                for (int i = 0; i < 3; i++) Part(temp, wood, new Vector3(0, 0.011f, -0.45f + i * 0.45f), new Vector3(1.2f, 0.022f, 0.1f));
                Built("pallet", temp, 60f, true);
            }
            foreach (var (variant, color) in new[] { ("blue", new Color(0.13f, 0.25f, 0.44f)), ("red", new Color(0.52f, 0.13f, 0.1f)), ("black", new Color(0.07f, 0.07f, 0.08f)) })
            {
                if (batches.ContainsKey("milk-crate#" + variant)) continue;
                var nb = NewBatch("milk-crate#" + variant, SceneBuilder.MilkCrateMesh(), null, new List<Material> { Plain("milk-crate__" + variant, color, 0.32f) }, 99999f, 45f, true);
                nb.shadowDistance = 20f;
            }
        }

        static GameObject Part(GameObject parent, Material mat, Vector3 at, Vector3 size, Mesh mesh = null)
        {
            GameObject go;
            if (mesh == null) { go = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(go.GetComponent<Collider>()); }
            else { go = new GameObject("Part"); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>(); }
            go.transform.SetParent(parent.transform, false); go.transform.localPosition = at; go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>The parts under <paramref name="temp"/> as one instanced model named <paramref name="model"/>.</summary>
        static PropBatch Built(string model, GameObject temp, float cull, bool shadows)
        {
            var order = new List<Material>();
            var mesh = MeshMerge.Merge(temp, m => m, order, Vector3.one, $"{MeshDir}/Props/{model}.asset");
            Object.DestroyImmediate(temp);
            var nb = NewBatch(model, mesh, null, order, 99999f, cull, shadows);
            nb.shadowDistance = 25f;
            return nb;
        }

        /// <summary>A cone with its top cut off, standing on y = 0: radius r0 at the foot, r1 at the top.</summary>
        static Mesh Frustum(float r0, float r1, float h, int seg)
        {
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float slope = (r0 - r1) / h;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r0); v.Add(d * r1 + Vector3.up * h);
                var nn = (d + Vector3.up * slope).normalized; nr.Add(nn); nr.Add(nn);
                uv.Add(new Vector2(i / (float)seg, 0)); uv.Add(new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++) { int q = i * 2; tri.Add(q); tri.Add(q + 1); tri.Add(q + 3); tri.Add(q); tri.Add(q + 3); tri.Add(q + 2); }
            int c = v.Count; v.Add(Vector3.up * h); nr.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * r1, h, Mathf.Sin(a) * r1)); nr.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f)); }
            for (int i = 0; i < seg; i++) { tri.Add(c); tri.Add(c + 2 + i); tri.Add(c + 1 + i); }
            var m = new Mesh { name = "Frustum" }; m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        // the wet atlas tiles by column and row (four across, two up, row 0 at the bottom of the texture), two texels in
        // from each tile's edge, as the rectangle Marks.Decal takes (measured from the top left)
        const int WetTilePx = 128, WetCols = 4, WetRows = 2;
        static Rect WetTile(int x, int y)
        {
            float w = 1f / WetCols, h = 1f / WetRows, ix = 2f / (WetTilePx * WetCols), iy = 2f / (WetTilePx * WetRows);
            return new Rect(x * w + ix, 1f - (y + 1) * h + iy, w - 2f * ix, h - 2f * iy);
        }
        static readonly Rect WetStrip = WetTile(0, 0), WetDust = WetTile(1, 0), WetStain = WetTile(2, 0), WetSkid = WetTile(3, 0),
            WetPuddle1 = WetTile(0, 1), WetPuddle2 = WetTile(1, 1), WetStain2 = WetTile(2, 1);
        // ground pass: the last tile, in halves (see WetMats). Contact: dark at the bottom edge. Overgrowth: rooted at the bottom edge.
        static Rect WetHalf(bool upper) { var r = WetTile(3, 1); return upper ? new Rect(r.x, r.y, r.width, r.height * 0.47f) : new Rect(r.x, r.y + r.height * 0.53f, r.width, r.height * 0.47f); }
        static readonly Rect WetContact = WetHalf(false), WetOvergrowth = WetHalf(true);

        /// <summary>The gutter dust, sidewalk grime, stain, tyre mark and puddle materials, drawn here (no file): one
        /// atlas of 128 px tiles for both. The dirt material is matte. The puddle material is a mirror (metal): by day
        /// it shows a dull piece of sky, and NightLook turns its smoothness and reflectance up at night, so the
        /// puddles shine paler than the dark road round them.</summary>
        static (Material dirt, Material puddle) WetMats()
        {
            const int tw = WetTilePx, W = tw * WetCols, H = tw * WetRows; const string dir = "Assets/Art/Textures/Generated";
            var col = new Color[W * H];
            float Noise(float x, float y) => Mathf.PerlinNoise(x + 31.3f, y + 7.9f);
            Color dark = new Color(0.07f, 0.062f, 0.055f), dust = new Color(0.36f, 0.32f, 0.26f), rubber = new Color(0.025f, 0.025f, 0.028f);
            Color damp = new Color(0.03f, 0.035f, 0.045f), water = new Color(0.36f, 0.4f, 0.46f);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int tx = x / tw, ty = y / tw; float u = (x % tw + 0.5f) / tw, v = (y % tw + 0.5f) / tw;
                float cu = u - 0.5f, cv = v - 0.5f, rad = Mathf.Sqrt(cu * cu + cv * cv), ang = Mathf.Atan2(cv, cu);
                // fades to nothing at every tile edge, so no tile bleeds into its neighbor
                float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 14f);
                float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 12f);
                Color c = dark; float a = 0f;
                if (ty == 0 && tx == 0)        // grime along a wall or fence: v = 0 is the dark edge
                {
                    a = Mathf.Clamp01(Mathf.Pow(1f - v, 1.6f) * (0.55f + 0.75f * Noise(u * 9f, v * 3f))) * 0.8f * ends * Mathf.Clamp01((1f - v) * 14f);
                }
                else if (ty == 0 && tx == 1)   // gutter dust: pale silt washed against the curb (v = 0), grainy, in drifts
                {
                    float drift = 0.35f + 0.65f * Noise(u * 5f + 9f, 0.5f);
                    a = Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(1f - v / drift), 1.3f) * (0.5f + 0.7f * Noise(u * 40f, v * 14f))) * 0.62f * ends * Mathf.Clamp01((1f - v) * 14f);
                    c = dust;
                }
                else if (tx == 2)              // stains: a mottled blot, two of them
                {
                    float ph = ty * 2.3f;
                    float reach = 0.3f + 0.06f * Mathf.Sin(ang * 2f + 1f + ph) + 0.05f * Mathf.Sin(ang * 3f + 4f + ph) + 0.03f * Mathf.Sin(ang * 7f);
                    a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - rad / reach) * 2.2f)) * (0.25f + 0.75f * Noise(u * 12f + 40f * ty, v * 12f)) * (ty == 0 ? 0.5f : 0.62f) * edge;
                }
                else if (ty == 0 && tx == 3)   // two tyre marks along u, broken up
                {
                    float band = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(v - 0.33f) / 0.05f), Mathf.Clamp01(1f - Mathf.Abs(v - 0.67f) / 0.05f));
                    a = band * Mathf.Clamp01(0.2f + 0.9f * Noise(u * 7f, v * 2f)) * 0.55f * Mathf.Clamp01(Mathf.Min(u * 3f, (1f - u) * 8f));
                    c = rubber;
                }
                else if (ty == 1 && tx <= 1)   // the puddles: a round one and a long one with two lobes
                {
                    float reach = tx == 1
                        ? 0.2f + 0.2f * Mathf.Abs(Mathf.Cos(ang)) + 0.04f * Mathf.Sin(ang * 3f + 2f) + 0.025f * Mathf.Sin(ang * 5f + 1f)
                        : 0.33f + 0.06f * Mathf.Sin(ang * 2f + 0.6f) + 0.045f * Mathf.Sin(ang * 3f + 3.1f) + 0.03f * Mathf.Sin(ang * 5f + 5f);
                    float inside = Mathf.Clamp01((1f - rad / reach) * 5f), deep = Mathf.Clamp01((inside - 0.35f) / 0.4f);
                    a = Mathf.SmoothStep(0f, 1f, inside) * 0.85f * edge;
                    // standing water in the middle (pale: the puddle material is a mirror, this is how much it reflects),
                    // a dark damp rim round it
                    c = Color.Lerp(damp, water, deep);
                }
                else if (ty == 1 && tx == 3)   // ground pass: the lower half a contact shadow, the upper half grass over an edge
                {
                    if (v < 0.5f)
                    {
                        // the dark where a wall meets the ground: full from v = 0, gone by the top; the same all along u so
                        // pieces laid end to end join
                        float vv = v / 0.47f;
                        float fade = 1f - Mathf.Clamp01((vv - 0.3f) / 0.7f);   // full for the first third (that part lies under the eaves), then away
                        a = vv < 1f ? 0.66f * fade * fade * (0.86f + 0.28f * Noise(u * 6f, v * 5f + 3f)) : 0f;
                        c = new Color(0.035f, 0.033f, 0.03f);
                    }
                    else
                    {
                        // grass creeping over a hard edge: rooted along v = 0.53, tufts of uneven reach with a ragged
                        // top and gaps between them, nothing at either end of the tile
                        float vv = Mathf.Clamp01((v - 0.53f) / 0.47f);
                        float clump = Mathf.Clamp01((Noise(u * 4.3f, 3.1f) - 0.3f) / 0.5f), tuft = Noise(u * 21f, 9.7f), blade = Noise(u * 70f, 1.3f);
                        float reach = (0.1f + 0.78f * clump * (0.45f + 0.55f * tuft)) * (0.72f + 0.28f * blade) * Mathf.Clamp01(Mathf.Min(u, 1f - u) * 9f);
                        a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((reach - vv) / 0.1f)) * Mathf.Clamp01((1f - v) * 14f);
                        float tone = 0.82f + 0.36f * Noise(u * 48f + 11f, v * 48f), up = reach > 1e-3f ? Mathf.Clamp01(vv / reach) : 1f;
                        c = Color.Lerp(new Color(0.27f, 0.25f, 0.12f), new Color(0.47f, 0.45f, 0.22f), up) * tone;
                    }
                }
                c.a = a; col[y * W + x] = c;
            }
            string path = $"{dir}/wet-atlas.asset";
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "wet-atlas", wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(col); tex.Apply(true);
            Directory.CreateDirectory(dir);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            var dirt = DecalMat("Decal Wet");
            dirt.SetTexture("_BaseMap", tex); dirt.SetFloat("_Smoothness", 0.08f); EditorUtility.SetDirty(dirt);
            var puddle = DecalMat("Decal Puddle");
            puddle.SetTexture("_BaseMap", tex); puddle.SetFloat("_Metallic", 1f);
            puddle.SetFloat("_Smoothness", NightLook.DayWet); puddle.SetColor("_BaseColor", NightLook.DayWetColor);
            EditorUtility.SetDirty(puddle);
            WetMaterial = puddle;
            return (dirt, puddle);
        }

        // ---------------------------------------------------------------- flat markings, one mesh per material

        // ---------------------------------------------------------------- decals (cracks, oil, litter, graffiti)

        /// <summary>The decal atlas tiles (tools/draw_decals.py, finished by Sovereign Asset as decal-set.glb):
        /// two rows of four 256 px ground tiles, then four 512 x 256 graffiti pieces.</summary>
        static Rect Tile(int i) => new Rect((i % 4) * 0.25f, (i / 4) * 0.25f, 0.25f, 0.25f);
        static Rect Piece(int i) => new Rect((i % 2) * 0.5f, 0.5f + (i / 2) * 0.25f, 0.5f, 0.25f);
        static readonly int[] Cracks = { 0, 1, 6 }, Oils = { 2, 3, 7 }, Litters = { 4, 5 };
        static int Hash(int a, int b, int c) { unchecked { int h = a * 73856093 ^ b * 19349663 ^ c * 83492791; return h & 0x7fffffff; } }

        /// <summary>How far the street center lies past the block center on side k (0 if the side faces the edge).</summary>
        static float StreetAt(BlockInfo b, int k, float[] xs, float[] zs)
        {
            float c = k < 2 ? b.center.x : b.center.z; float sign = k % 2 == 0 ? 1 : -1;
            var lines = k < 2 ? xs : zs; float best = 0;
            foreach (var l in lines) { float d = (l - c) * sign; if (d > CurbLine && (best == 0 || d < best)) best = d; }
            return best;
        }

        /// <summary>Street grime along one block side: cracks in the asphalt and the sidewalk, oil where cars park and
        /// stop, litter in the gutter and on the walk. Dealt by a hash so the build is the same every time.</summary>
        static void Grime(BlockInfo b, int k, float street, Marks marks)
        {
            var n = N(k); var t = T(k);
            float far = street > 0 ? street - 0.6f : CurbLine + 5f;    // stay on this block's half of the street
            for (int i = 0; i < 6; i++)
            {
                float s = -17f + i * 6.8f; int h = Hash(b.id, k, i);
                float ang = (h % 360) * Mathf.Deg2Rad; var r = Mathf.Cos(ang) * t + Mathf.Sin(ang) * n; var u = Vector3.Cross(Vector3.up, r) * -1f;
                if (h % 3 == 0) marks.Decal("Decal", At(b, k, Mathf.Lerp(CurbLine + 1.5f, far, (h / 7 % 10) / 10f), s, 0.008f), r, u, Vector3.up, 2.2f, 2.2f, Tile(Cracks[h / 3 % 3]));
                if (h % 4 == 1 && ParkLine < far) marks.Decal("Decal", At(b, k, ParkLine + (h / 5 % 3 - 1) * 0.4f, s + 2f, 0.009f), r, u, Vector3.up, 1.7f, 1.7f, Tile(Oils[h / 4 % 3]));
                if (h % 5 == 2) marks.Decal("Decal", At(b, k, CurbLine + 0.55f, s - 1.5f, 0.01f), r, u, Vector3.up, 1.3f, 1.3f, Tile(Litters[h / 5 % 2]));
                if (h % 7 == 3) marks.Decal("Decal", At(b, k, 20.8f, s + 1f, SidewalkTop + 0.006f), r, u, Vector3.up, 1.4f, 1.4f, Tile(h % 2 == 0 ? Cracks[0] : Litters[1]));
            }
        }

        /// <summary>Tags and pieces on the side walls of about half the buildings, found by a ray against the real
        /// wall (a mesh collider on the near model while the scene is built, removed after) so they sit on it.</summary>
        static void Graffiti(Marks marks)
        {
            int tagged = 0, skipped = 0;
            foreach (var bm in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None).OrderBy(x => x.blockId).ThenBy(x => x.index))
            {
                int h = Hash(bm.blockId, bm.index, 5);
                if (h % 2 == 1) continue;
                var lod = bm.GetComponent<RuntimeLod>(); var box = bm.GetComponent<BoxCollider>();
                if (lod == null || box == null || lod.near == null) continue;
                var temp = new List<MeshCollider>();
                foreach (var r in lod.near) { var mf = r != null ? r.GetComponent<MeshFilter>() : null; if (mf != null && mf.sharedMesh != null) { var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc); } }
                Physics.SyncTransforms();
                var bounds = box.bounds; var side = bm.transform.right * (h % 4 == 0 ? 1 : -1); var fwd = bm.transform.forward;
                var from = bounds.center + side * (bounds.extents.magnitude + 2f) + fwd * (bounds.extents.z * 0.3f);
                from.y = 1.5f;
                var hit = Physics.RaycastAll(from, -side, bounds.extents.magnitude + 3f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(x => temp.Contains(x.collider as MeshCollider)).OrderBy(x => x.distance).FirstOrDefault();
                if (hit.collider != null && Mathf.Abs(hit.normal.y) < 0.3f)
                {
                    var nrm = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
                    var right = Vector3.Cross(Vector3.up, -nrm);
                    // v75c: the piece must sit on plain flat wall (Matthew: a tag over a window on the EMPIRE house).
                    // Try the first spot, then along the wall; every one of 7 x 4 points over the piece must hit the
                    // same wall plane (within 6 cm: no window recess, frame, door or edge) on a part that is not glass
                    Vector3? at = null;
                    foreach (var slide in new[] { 0f, 1.2f, -1.2f, 2.4f, -2.4f, 3.6f, -3.6f })
                    {
                        foreach (var lift in new[] { 0f, 0.5f, -0.3f })
                        {
                            var c = hit.point + right * slide + Vector3.up * lift;
                            if (c.y - 0.65f < 0.3f) continue;
                            if (PlainWall(c, nrm, right, 2.6f, 1.3f, temp)) { at = c; break; }
                        }
                        if (at != null) break;
                    }
                    if (at != null)
                    {
                        marks.Decal("Graffiti", at.Value + nrm * 0.03f, right, Vector3.up, nrm, 2.6f, 1.3f, Piece(h / 2 % 4));
                        bm.graffiti = h / 2 % 4; bm.graffitiAt = at.Value; bm.graffitiNormal = nrm;
                        tagged++;
                    }
                    else skipped++;
                }
                foreach (var mc in temp) Object.DestroyImmediate(mc);
            }
            Debug.Log($"[PropBuilder] graffiti on {tagged} walls, {skipped} walls with no plain spot clear of windows and doors left bare");
        }

        /// <summary>v75c: whether a w by h piece centered on c (facing n) lies on one flat plain wall of the model:
        /// rays from just in front of every point of a 7 x 4 grid over it (plus a 0.15 m border) all hit the
        /// building within 6 cm of the center's depth, on a material that is not glass, window or door.</summary>
        static bool PlainWall(Vector3 c, Vector3 n, Vector3 right, float w, float h, List<MeshCollider> cols)
        {
            float? depth = null;
            for (int i = 0; i < 7; i++) for (int j = 0; j < 4; j++)
            {
                var p = c + right * ((i / 6f - 0.5f) * (w + 0.3f)) + Vector3.up * ((j / 3f - 0.5f) * (h + 0.3f));
                var from = p + n * 1.5f;
                var hits = Physics.RaycastAll(from, -n, 3f, ~0, QueryTriggerInteraction.Ignore).Where(x => cols.Contains(x.collider as MeshCollider)).OrderBy(x => x.distance).ToArray();
                if (hits.Length == 0) return false;
                var hh = hits[0];
                if (depth == null) depth = hh.distance; else if (Mathf.Abs(hh.distance - depth.Value) > 0.06f) return false;
                if (Vector3.Dot(hh.normal, n) < 0.95f) return false;
                var mc = hh.collider as MeshCollider; var mesh = mc.sharedMesh; var r = mc.GetComponent<Renderer>();
                if (mesh == null || r == null) continue;
                int sub = SubmeshOf(mesh, hh.triangleIndex);
                var mats = r.sharedMaterials; var mat = sub >= 0 && sub < mats.Length ? mats[sub] : null;
                string nm = mat != null ? mat.name.ToLowerInvariant() : "";
                if (nm.Contains("window") || nm.Contains("glass") || nm.Contains("door")) return false;
            }
            return true;
        }

        static int SubmeshOf(Mesh mesh, int tri)
        {
            for (int i = 0; i < mesh.subMeshCount; i++) { var d = mesh.GetSubMesh(i); int a = d.indexStart / 3, b = a + d.indexCount / 3; if (tri >= a && tri < b) return i; }
            return -1;
        }

        /// <summary>The decal material: lit, alpha blended over the ground or wall, no shadow of its own.</summary>
        static Material DecalMat(string name)
        {
            string path = $"{MatDir}/{name.Replace(" ", "_")}.mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { Directory.CreateDirectory(MatDir); m = new Material(lit); AssetDatabase.CreateAsset(m, path); } else m.shader = lit;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/decal-set__decals_basecolor.png"));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f);
            // block pass: the atlas is never quite clear (alpha 6 of 255 over a pale color), so every decal showed as
            // a faint pale square on the asphalt, worst in sunlight. Anything under 3.5% is cut away.
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.035f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaToMask", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent - 100; m.SetFloat("_Cull", 2f);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        class Marks
        {
            readonly Dictionary<string, (List<Vector3> v, List<Vector2> uv, List<int> t)> sets = new();
            readonly Dictionary<string, List<Vector3>> normals = new();

            /// <summary>A decal: a w by h quad centered on c, `right` across it and `up` along it, facing n, showing the
            /// atlas rectangle uv (0 to 1, from the top left of the decal atlas).</summary>
            public void Decal(string set, Vector3 c, Vector3 right, Vector3 up, Vector3 n, float w, float h, Rect uv)
            {
                if (!sets.TryGetValue(set, out var s)) sets[set] = s = (new List<Vector3>(), new List<Vector2>(), new List<int>());
                if (!normals.TryGetValue(set, out var nl)) normals[set] = nl = new List<Vector3>();
                while (nl.Count < s.v.Count) nl.Add(Vector3.up);
                var a = right.normalized * (w / 2); var b = up.normalized * (h / 2);
                int i = s.v.Count;
                s.v.Add(c - a - b); s.v.Add(c - a + b); s.v.Add(c + a + b); s.v.Add(c + a - b);
                // atlas rows run from the top (glTF), Unity v runs from the bottom
                float u0 = uv.xMin, u1 = uv.xMax, v0 = 1f - uv.yMax, v1 = 1f - uv.yMin;
                s.uv.Add(new Vector2(u0, v0)); s.uv.Add(new Vector2(u0, v1)); s.uv.Add(new Vector2(u1, v1)); s.uv.Add(new Vector2(u1, v0));
                for (int q = 0; q < 4; q++) nl.Add(n.normalized);
                bool front = Vector3.Dot(Vector3.Cross(b, a), n) > 0;
                if (front) { s.t.Add(i); s.t.Add(i + 1); s.t.Add(i + 2); s.t.Add(i); s.t.Add(i + 2); s.t.Add(i + 3); }
                else { s.t.Add(i); s.t.Add(i + 2); s.t.Add(i + 1); s.t.Add(i); s.t.Add(i + 3); s.t.Add(i + 2); }
            }

            /// <summary>A flat rectangle centered on c, `along` meters along a and `across` along b, at height y.</summary>
            public void Line(Vector3 c, Vector3 a, Vector3 b, float along, float across, float y, string set = "White") => Quad(set, c, a, b, along, across, y, 1f);
            /// <summary>A flat face through four points (the last two may be one), turned to face up.</summary>
            public void Face(string set, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                set = Cell(set, p0);
                if (!sets.TryGetValue(set, out var s)) sets[set] = s = (new List<Vector3>(), new List<Vector2>(), new List<int>());
                int i = s.v.Count;
                foreach (var p in new[] { p0, p1, p2, p3 }) { s.v.Add(p); s.uv.Add(new Vector2(p.x, p.z) * 0.25f); }
                foreach (var (a, b, c) in new[] { (0, 1, 2), (0, 2, 3) })
                {
                    var pa = s.v[i + a]; var pb = s.v[i + b]; var pc = s.v[i + c]; float up = Vector3.Cross(pb - pa, pc - pa).y;
                    if (Mathf.Abs(up) < 1e-6f) continue;
                    s.t.Add(i + a); s.t.Add(i + (up > 0f ? b : c)); s.t.Add(i + (up > 0f ? c : b));
                }
            }
            public void Pad(string set, Vector3 c, Vector3 a, Vector3 b, float along, float across, float y) => Quad(set, c, a, b, along, across, y, 0.25f);

            /// <summary>v76z31: the lot pads (concrete and dirt) are cut into cells this wide (m), a mesh each. As one mesh for the
            /// whole town they were lit by the 6 lights URP picks per object (3 on High) for all of it, so the lamp beside a lot
            /// could miss its pad while lighting the road beside it, and the pick changed as lamps switched near the camera.</summary>
            public const float PadCell = 40f;
            public const string CellMark = "-c";

            static string Cell(string set, Vector3 c)
            {
                if (set != "Lot" && set != "Dirt" && set != "Drive") return set;
                return set + CellMark + Mathf.FloorToInt(c.x / PadCell) + "x" + Mathf.FloorToInt(c.z / PadCell);
            }

            static string Kind(string key) { int i = key.IndexOf(CellMark, System.StringComparison.Ordinal); return i > 0 ? key.Substring(0, i) : key; }

            void Quad(string set, Vector3 c, Vector3 a, Vector3 b, float along, float across, float y, float uvPerMeter)
            {
                set = Cell(set, c);
                if (!sets.TryGetValue(set, out var s)) sets[set] = s = (new List<Vector3>(), new List<Vector2>(), new List<int>());
                a = a.normalized * (along / 2); b = b.normalized * (across / 2); c.y = y;
                int i = s.v.Count;
                s.v.Add(c - a - b); s.v.Add(c - a + b); s.v.Add(c + a + b); s.v.Add(c + a - b);
                float u = along * uvPerMeter, w = across * uvPerMeter;
                s.uv.Add(new Vector2(0, 0)); s.uv.Add(new Vector2(0, w)); s.uv.Add(new Vector2(u, w)); s.uv.Add(new Vector2(u, 0));
                // wind so the face points up whichever way a and b turn
                bool up = Vector3.Cross(b, a).y > 0;
                if (up) { s.t.Add(i); s.t.Add(i + 1); s.t.Add(i + 2); s.t.Add(i); s.t.Add(i + 2); s.t.Add(i + 3); }
                else { s.t.Add(i); s.t.Add(i + 2); s.t.Add(i + 1); s.t.Add(i); s.t.Add(i + 3); s.t.Add(i + 2); }
            }

            public void Save(Transform parent)
            {
                Directory.CreateDirectory(MeshDir);
                var look = new Dictionary<string, Material>
                {
                    ["White"] = Plain("Marking", new Color(0.66f, 0.65f, 0.61f), 0.25f),   // worn grey like the web crosswalks (9a9a92)
                    ["Joint"] = Plain("SidewalkJoint", new Color(0.30f, 0.30f, 0.30f), 0.05f),   // v75c: neutral (the joints read as orange stripes under per vertex lamp light)
                    ["CurbEdge"] = Plain("CurbEdge", new Color(0.72f, 0.71f, 0.68f), 0.1f),
                    ["Lot"] = Textured("LotConcrete", "Assets/Art/Textures/Ground/cracked_concrete_basecolor.jpg", "Assets/Art/Textures/Ground/cracked_concrete_normal.jpg", 1f, 0.1f, Color.white),
                    ["Drive"] = Textured("Driveway", "Assets/Art/Textures/Ground/concrete_pavement_basecolor.jpg", "Assets/Art/Textures/Ground/concrete_pavement_normal.jpg", 1f, 0.08f, new Color(0.84f, 0.83f, 0.8f)),
                    ["Decal"] = DecalMat("Decal Ground"),
                    ["Graffiti"] = DecalMat("Decal Graffiti"),
                    ["Dirt"] = Textured("LotDirt", "Assets/Art/Textures/Ground/park_dirt_basecolor.jpg", "Assets/Art/Textures/Ground/park_dirt_normal.jpg", 1f, 0.05f, Color.white),
                };
                // block pass: that block's ground wear, a mesh per side and kind so each is in reach of its own lamps
                if (sets.Keys.Any(key => key.StartsWith("Pass")))
                {
                    var patch = Textured("AsphaltPatch", "Assets/Art/Textures/Ground/worn_asphalt_basecolor.jpg", "Assets/Art/Textures/Ground/worn_asphalt_normal.jpg", 1f, 0.2f, new Color(0.69f, 0.69f, 0.71f));   // a shade under the road's 0.78: at 0.46 a patch read at night as a black block on the street (clip and phone, Dec 27)
                    var (wet, puddle) = WetMats();
                    // the pass block a mesh per side, every other block one per kind
                    foreach (var key in sets.Keys)
                    {
                        if (key.StartsWith("PassDecal")) look[key] = look["Decal"];
                        else if (key.StartsWith("PassPatch")) look[key] = patch;
                        else if (key.StartsWith("PassWet")) look[key] = wet;
                        else if (key.StartsWith("PassPuddle")) look[key] = puddle;
                    }
                }
                foreach (var kv in sets)
                {
                    string path = $"{MeshDir}/Markings-{kv.Key}.asset";
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                    var mesh = new Mesh { name = $"Markings {kv.Key}", indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(kv.Value.v); mesh.SetUVs(0, kv.Value.uv); mesh.SetTriangles(kv.Value.t, 0);
                    var nl = normals.TryGetValue(kv.Key, out var got) ? got : new List<Vector3>();
                    while (nl.Count < kv.Value.v.Count) nl.Add(Vector3.up);
                    mesh.SetNormals(nl);
                    mesh.RecalculateTangents(); mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, path);
                    var go = new GameObject($"Markings {kv.Key}"); go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = look.TryGetValue(kv.Key, out var lm) ? lm : look[Kind(kv.Key)];
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    tris += kv.Value.t.Count / 3;
                }
            }
        }
    }
}
