// Photos for the rider, headlamp and roof sign fixes, logged like LookShots ("[LookShot] name part/parts data"):
// each motorcycle with its rider from the side, ahead and behind; every car with its engine on at night from the
// front three quarters; and each roof sign of a store from the front, the side and above. Also logs the numbers the
// pictures are judged by ("[FixShots] ...").
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    // A photo class: left out of a pull request's run (the workflow passes -testCategory !Photos there) and run
    // on every merge to main and whenever asked for by name. It was these that took a run from 25 minutes to 45.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class FixShots
    {
        const int W = 960, H = 540;
        static bool clockHeld, clockWasFrozen; static float clockWasHour;
        [TearDown] public void Restore()
        {
            if (clockHeld) { GameClock.Frozen = clockWasFrozen; GameClock.FrozenHour = clockWasHour; clockHeld = false; }
            BuildingCuller.On = true; MuggerOpening.AutoStart = true; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; StreetDice.AutoStart = false;
            JobBoard.AutoStart = true; SideHustles.AutoStart = true;
        }

        /// <summary>Every car and truck that can be driven (the semi trailer cannot, the bikes are in TheRidersOnCamera).</summary>
        public static readonly string[] AllCars =
        {
            "sedan-clean", "sedan", "police", "coupe", "lowrider", "pickup", "suv", "taxi", "van", "hatchback", "minivan", "luxury-sedan", "limo", "tow-truck",
            "ambulance", "ice-cream-truck", "armored-truck", "swat-van", "school-bus", "city-bus", "fire-engine", "garbage-truck", "dump-truck", "semi-tractor",
        };

        RenderTexture rt; Texture2D tex; Camera cam;

        IEnumerator Setup(float hour)
        {
            MuggerOpening.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; StreetDice.AutoStart = false; JobBoard.AutoStart = false; SideHustles.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            clockWasFrozen = GameClock.Frozen; clockWasHour = GameClock.FrozenHour; clockHeld = true;
            GameClock.Frozen = true; GameClock.FrozenHour = hour; BuildingCuller.On = false;
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            cam = Camera.main; Assert.IsNotNull(cam, "the game camera");
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = false;
            cam.farClipPlane = 800f;
            rt = new RenderTexture(W, H, 24); tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            // the first frame drawn is not lit like the rest (a car came out white): take one and throw it away
            yield return Shoot("warm-up", cam.transform.position, cam.transform.position + cam.transform.forward, 60f, false);
        }

        IEnumerator Shoot(string name, Vector3 eye, Vector3 look, float fov, bool log = true)
        {
            cam.fieldOfView = fov; cam.transform.position = eye; cam.transform.LookAt(look);
            yield return null; yield return null;
            var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
            while (!snap.done) yield return null;
            Object.Destroy(snap);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
            if (!log) yield break;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(88));
            int parts = (b64.Length + 5999) / 6000;
            for (int i = 0; i < parts; i++)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheRidersOnCamera()
        {
            yield return Setup(14f);
            var s = GameSession.Instance; var player = Object.FindFirstObjectByType<PlayerMotor>(); var user = player.GetComponent<VehicleUser>();
            Assert.IsTrue(s.SpawnPoint(out var at, 15f, 90f, 4f), "a clear street");
            var hide = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => ParkedCars.IsBike(m.model) && ParkedCars.Drivable(m)).ToArray();
            int shot = 0; var misses = new System.Collections.Generic.List<string>();
            foreach (var kind in new[] { "cruiser", "dirt-bike", "sport-bike" })
            {
                var marker = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).FirstOrDefault(m => m.model == kind && ParkedCars.Drivable(m));
                if (marker == null) { Debug.Log($"[FixShots] no parked {kind}"); continue; }
                var bike = ParkedCars.Take(marker); Assert.IsNotNull(bike, kind);
                bike.Place(at, 0f);
                yield return new WaitForFixedUpdate(); yield return null;
                player.Teleport(bike.transform.position - bike.transform.right * 1.6f + Vector3.up * 0.3f, 0f);
                yield return null; yield return null;
                user.scriptUse = true;
                yield return null; yield return null;
                Assert.AreSame(bike, user.Car, kind);
                yield return new WaitForSeconds(1.0f);
                var bt = bike.transform; var an = player.animator;
                Vector3 L(Vector3 p) => bt.InverseTransformPoint(p);
                string Bone(HumanBodyBones b) { var t = an.GetBoneTransform(b); return t == null ? "none" : L(t.position).ToString("0.00"); }
                Debug.Log($"[FixShots] {kind} rider in bike space: hips {Bone(HumanBodyBones.Hips)} chest {Bone(HumanBodyBones.Chest)} head {Bone(HumanBodyBones.Head)} " +
                    $"handL {Bone(HumanBodyBones.LeftHand)} handR {Bone(HumanBodyBones.RightHand)} footL {Bone(HumanBodyBones.LeftFoot)} footR {Bone(HumanBodyBones.RightFoot)} " +
                    $"kneeL {Bone(HumanBodyBones.LeftLowerLeg)} shoulderL {Bone(HumanBodyBones.LeftUpperArm)} tuck {user.Tuck}");
                float hl = user.HandOffGrip(true), hr = user.HandOffGrip(false), fl = user.FootOffPeg(true), fr = user.FootOffPeg(false);
                Debug.Log($"[FixShots] {kind} hands off grips L {hl:0.000} R {hr:0.000} m, feet off pegs L {fl:0.000} R {fr:0.000} m, tuck {user.Tuck:0} deg, forward {user.Forward:0.00} m");
                if (hl > 0.1f || hr > 0.1f) misses.Add($"{kind} hands {hl:0.00} {hr:0.00}");
                if (fl > 0.12f || fr > 0.12f) misses.Add($"{kind} feet {fl:0.00} {fr:0.00}");
                Vector3 mid = bt.position + Vector3.up * 0.95f;
                foreach (var (name, eye, fov) in new[] { ("side-r", mid + bt.right * 2.6f + Vector3.up * 0.1f, 40f), ("side-l", mid - bt.right * 2.6f + Vector3.up * 0.1f, 40f),
                    ("front", mid + bt.forward * 3.2f + bt.right * 0.9f + Vector3.up * 0.2f, 45f), ("rear34", mid - bt.forward * 3.0f - bt.right * 1.6f + Vector3.up * 0.7f, 45f) })
                    yield return Shoot($"fix-rider-{kind}-{name}", eye, mid, fov);
                // a hard right turn at speed, from behind and ahead: the lean
                bike.scriptThrottle = 1f; bike.scriptSteer = 0f;
                yield return new WaitForSeconds(1.6f); bike.scriptSteer = 0.5f; yield return new WaitForSeconds(1.0f);
                var lt = bike.transform; Vector3 lm = lt.position + Vector3.up * 0.95f;
                yield return Shoot($"fix-rider-{kind}-turn-rear", lm - lt.forward * 3.2f + Vector3.up * 0.8f, lm, 50f);
                yield return Shoot($"fix-rider-{kind}-turn-side", lm + lt.right * 2.8f + Vector3.up * 0.1f, lm, 45f);
                bike.scriptThrottle = null; bike.scriptSteer = null; bike.scriptHandbrake = true;
                yield return new WaitForSeconds(1.5f); bike.scriptHandbrake = false;
                user.scriptUse = true; yield return null; yield return null;
                bike.gameObject.SetActive(false);
                shot++;
            }
            Assert.Greater(shot, 0, "at least one bike was photographed");
            Assert.IsEmpty(misses, "every rider has both hands on the grips and both feet on the pegs: " + string.Join("; ", misses));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheCarsOnCameraAtNight()
        {
            yield return Setup(22f);
            var s = GameSession.Instance;
            Assert.IsTrue(s.SpawnPoint(out var at, 15f, 90f, 4f), "a clear street");
            var kinds = AllCars.Where(k => !ParkedCars.IsBike(k)).ToArray();
            int shot = 0;
            foreach (var kind in kinds)
            {
                var marker = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).FirstOrDefault(m => m.model == kind && ParkedCars.Drivable(m));
                if (marker == null) { Debug.Log($"[FixShots] no parked {kind}"); continue; }
                var car = ParkedCars.Take(marker); if (car == null) { Debug.Log($"[FixShots] could not take {kind}"); continue; }
                car.Place(at, 0f); car.aiDriven = true;
                yield return new WaitForFixedUpdate(); yield return null; yield return null; yield return null;
                var box = car.GetComponent<BoxCollider>(); var t = car.transform;
                Vector3 c = t.TransformPoint(box.center); float len = box.size.z;
                var lampPos = string.Join(" ", t.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("Headlamp") && x.name != "Headlight beam").Select(x => $"{x.name}@{t.InverseTransformPoint(x.position):0.00}"));
                Debug.Log($"[FixShots] {kind} box center {box.center:0.00} size {box.size:0.00} lamps {lampPos}");
                float d = Mathf.Max(5.5f, len * 1.1f);
                yield return Shoot($"fix-car-{kind}-front34", c + t.forward * d + t.right * d * 0.6f + Vector3.up * 1.3f, c + t.forward * len * 0.25f + Vector3.up * 0.5f, 50f);
                yield return Shoot($"fix-car-{kind}-side", c + t.right * (d + 1f) + Vector3.up * 1.3f, c + Vector3.up * 0.6f, 50f);
                car.gameObject.SetActive(false);
                shot++;
            }
            Assert.Greater(shot, 5, "most cars photographed");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheRoofSignsOnCamera()
        {
            yield return Setup(14f);
            var seen = new System.Collections.Generic.HashSet<string>();
            int shot = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(x => x.name.StartsWith("Neon ")).OrderBy(x => x.name))
            {
                var holder = r.transform.parent; string key = r.name + "|" + (holder != null ? holder.name : "");
                if (holder == null) continue;
                var legs = holder.GetComponentsInChildren<Transform>().Where(x => x.name == "Sign Frame leg").ToArray();
                if (legs.Length == 0 || !seen.Add(key) || seen.Count > 14) continue;
                var st = r.transform; Vector3 p = st.position;
                var hb = holder.GetComponentsInChildren<Renderer>().Where(x => !x.name.StartsWith("Neon") && !x.name.StartsWith("Sign Frame")).Select(x => x.bounds).ToArray();
                Debug.Log($"[FixShots] sign {r.name} on {holder.name} at {p:0.00} legs {legs.Length} leg bottom y {legs.Min(l => l.position.y - l.lossyScale.y * 0.5f):0.00}");
                string nm = (r.name.Replace("Neon ", "") + "-" + holder.name).Replace(" ", "").Replace("(", "").Replace(")", "");
                yield return Shoot($"fix-sign-{nm}-front", p + st.forward * 16f + Vector3.up * 1.0f, p, 45f);
                yield return Shoot($"fix-sign-{nm}-side", p + st.right * 16f - st.forward * 3f + Vector3.up * 2.5f, p - st.forward * 2f, 45f);
                yield return Shoot($"fix-sign-{nm}-34", p + st.forward * 11f + st.right * 11f + Vector3.up * 4f, p - st.forward * 1.5f, 45f);
                shot++;
            }
            Assert.Greater(shot, 0, "roof signs photographed");
        }

        /// <summary>Parked vehicles keep clear of each other: no two body boxes interpenetrate (a depth over 5 cm).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NoTwoParkedVehiclesOverlap()
        {
            yield return Setup(14f);
            var marks = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => m.kind == "parked car" && m.GetComponent<BoxCollider>() != null).ToArray();
            var bad = new System.Collections.Generic.List<string>();
            for (int i = 0; i < marks.Length; i++)
                for (int j = i + 1; j < marks.Length; j++)
                {
                    if ((marks[i].transform.position - marks[j].transform.position).sqrMagnitude > 30f * 30f) continue;
                    var a = marks[i].GetComponent<BoxCollider>(); var b = marks[j].GetComponent<BoxCollider>();
                    if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float depth) && depth > 0.05f)
                        bad.Add($"{marks[i].model} at {marks[i].transform.position:0.0} and {marks[j].model} at {marks[j].transform.position:0.0} overlap {depth:0.00} m");
                }
            foreach (var l in bad) Debug.Log("[FixShots] overlap: " + l);
            Debug.Log($"[FixShots] {marks.Length} parked vehicles, {bad.Count} overlapping pairs");
            Assert.AreEqual(0, bad.Count, "overlapping parked vehicles: " + string.Join("; ", bad.Take(8)));
        }

        /// <summary>Every roof sign stands on its building: each leg's foot is within 15 cm above or 45 cm into the roof under it
        /// (before, the laundromat's leg stood 1.7 m up in the air on a rooftop box's height).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator EveryRoofSignStandsOnItsBuilding()
        {
            yield return Setup(14f);
            var bad = new System.Collections.Generic.List<string>(); int legs = 0, signs = 0; var seen = new System.Collections.Generic.HashSet<Transform>();
            foreach (var leg in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name == "Sign Frame leg"))
            {
                var holder = leg.parent; if (holder == null) continue;
                if (seen.Add(holder)) signs++;
                var foot = leg.position - leg.up * (leg.lossyScale.y * 0.5f);
                float top = float.NegativeInfinity;
                foreach (var f in holder.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.name.StartsWith("Neon") || f.name.StartsWith("Sign Frame") || f.sharedMesh == null) continue;
                    var m = f.sharedMesh; var xf = f.transform.localToWorldMatrix; var vs = m.vertices; var tr = m.triangles;
                    for (int i = 0; i + 2 < tr.Length; i += 3)
                    {
                        Vector3 a = xf.MultiplyPoint3x4(vs[tr[i]]), b = xf.MultiplyPoint3x4(vs[tr[i + 1]]), c = xf.MultiplyPoint3x4(vs[tr[i + 2]]);
                        if (RayDown(foot + Vector3.up * 0.6f, a, b, c, out float y)) top = Mathf.Max(top, y);
                    }
                }
                legs++;
                float gap = foot.y - top;
                Debug.Log($"[FixShots] sign leg on {holder.name} at {foot:0.00}: roof under it at {top:0.00}, foot {gap:0.00} m above it");
                if (float.IsNegativeInfinity(top) || gap > 0.15f || gap < -0.45f) bad.Add($"{holder.name} leg foot {foot:0.0} roof {top:0.00}");
            }
            Debug.Log($"[FixShots] {signs} roof signs, {legs} legs, {bad.Count} not on their roof");
            Assert.Greater(legs, 0, "roof signs exist");
            Assert.IsEmpty(bad, "roof signs floating off or sunk into their building: " + string.Join("; ", bad.Take(8)));
        }

        /// <summary>The y of the triangle abc where a straight-down ray from o meets it (false if it misses, or is not below o).</summary>
        static bool RayDown(Vector3 o, Vector3 a, Vector3 b, Vector3 c, out float y)
        {
            y = 0f;
            // in the x-z plane: is o inside the triangle?
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) return false;
            float u = ((b.z - c.z) * (o.x - c.x) + (c.x - b.x) * (o.z - c.z)) / d, v = ((c.z - a.z) * (o.x - c.x) + (a.x - c.x) * (o.z - c.z)) / d, w = 1f - u - v;
            if (u < 0f || v < 0f || w < 0f) return false;
            y = u * a.y + v * b.y + w * c.y;
            return y <= o.y;
        }

        /// <summary>Each car's headlamp glows sit on the car: inside its body box (a few cm over for the lens) and within 0.7 m (a truck bed overhangs its tail lamps)
        /// of its mesh, and each bike's lamp too. Before, the glows stood in the air off a rounded nose.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator EveryLampGlowSitsOnItsVehicle()
        {
            yield return Setup(22f);
            var s = GameSession.Instance; Assert.IsTrue(s.SpawnPoint(out var at, 15f, 90f, 4f), "a clear street");
            var bad = new System.Collections.Generic.List<string>(); int checkedKinds = 0;
            foreach (var kind in AllCars.Concat(new[] { "cruiser", "dirt-bike", "sport-bike" }))
            {
                var marker = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).FirstOrDefault(m => m.model == kind && ParkedCars.Drivable(m));
                if (marker == null) { Debug.Log($"[FixShots] no parked {kind}"); continue; }
                var car = ParkedCars.Take(marker); if (car == null) continue;
                car.Place(at, 0f); car.aiDriven = true;
                yield return new WaitForFixedUpdate(); yield return null; yield return null; yield return null;
                var t = car.transform; var box = car.GetComponent<BoxCollider>();
                var verts = new System.Collections.Generic.List<Vector3>();
                foreach (var f in t.GetComponentsInChildren<MeshFilter>()) { if (f.sharedMesh == null || f.name.Contains("lamp") || f.name.Contains("beam") || f.name.Contains("Pool")) continue; var xf = f.transform.localToWorldMatrix; foreach (var v in f.sharedMesh.vertices) verts.Add(xf.MultiplyPoint3x4(v)); }
                int n = 0;
                foreach (var lamp in t.GetComponentsInChildren<Transform>(true).Where(x => (x.name.StartsWith("Headlamp") || x.name.StartsWith("Tail lamp")) && x.name != "Headlight beam"))
                {
                    var lp = t.InverseTransformPoint(lamp.position); n++;
                    var half = box.size * 0.5f + Vector3.one * 0.08f; var d = lp - box.center;
                    float near = verts.Count == 0 ? 0f : Mathf.Sqrt(verts.Min(v => (v - lamp.position).sqrMagnitude));
                    Debug.Log($"[FixShots] {kind} {lamp.name} at {lp:0.00}, {near:0.00} m from the mesh");
                    if (Mathf.Abs(d.x) > half.x || Mathf.Abs(d.y) > half.y || Mathf.Abs(d.z) > half.z) bad.Add($"{kind} {lamp.name} outside the body at {lp:0.00}");
                    else if (near > 0.7f) bad.Add($"{kind} {lamp.name} {near:0.00} m off the mesh");
                }
                Assert.Greater(n, 0, kind + " has lamps");
                car.gameObject.SetActive(false); checkedKinds++;
            }
            Assert.Greater(checkedKinds, 8, "most vehicles checked");
            Assert.IsEmpty(bad, "glows off their vehicle: " + string.Join("; ", bad.Take(10)));
        }

        /// <summary>Traffic cars spawned on the same spot never end up inside one another or inside a parked car.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator SpawnedCarsNeverInterpenetrate()
        {
            yield return Setup(14f);
            var s = GameSession.Instance; var made = new System.Collections.Generic.List<JobCar>(); int tried = 0;
            for (int i = 0; i < 25; i++)
            {
                if (!s.SpawnPoint(out var at, 0f, 160f, 3f)) continue;
                for (int k = 0; k < 3; k++) { tried++; var c = JobCar.Spawn(at, 0.01f); if (c != null) made.Add(c); yield return null; }
            }
            yield return new WaitForFixedUpdate();
            var bad = new System.Collections.Generic.List<string>();
            var parked = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => m.kind == "parked car" && m.GetComponent<BoxCollider>() != null).Select(m => m.GetComponent<BoxCollider>()).ToArray();
            var boxes = made.Where(c => c != null).Select(c => c.GetComponent<BoxCollider>()).Where(b => b != null).ToArray();
            for (int i = 0; i < boxes.Length; i++)
            {
                foreach (var o in boxes.Skip(i + 1).Concat(parked))
                {
                    var a = boxes[i];
                    if ((a.transform.position - o.transform.position).sqrMagnitude > 25f * 25f) continue;
                    if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, o, o.transform.position, o.transform.rotation, out _, out float depth) && depth > 0.05f)
                        bad.Add($"{a.name} at {a.transform.position:0.0} into {o.name} at {o.transform.position:0.0} by {depth:0.00}");
                }
            }
            Debug.Log($"[FixShots] {tried} spawns tried, {boxes.Length} made, {bad.Count} overlaps");
            Assert.Greater(boxes.Length, 20, "most of the spawns were made");
            Assert.IsEmpty(bad, "spawned cars inside others: " + string.Join("; ", bad.Take(8)));
        }
    }
}
