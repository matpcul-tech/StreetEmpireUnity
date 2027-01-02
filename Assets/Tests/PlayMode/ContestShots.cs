// Frames for the contest cover (him and the officer either side of the street, the skyline at sunset, no HUD), the puddle at dawn
// and at night, and the big trucks from behind with their lights on. Logged like LookShots.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class ContestShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; BuildingCuller.On = true; }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheCoverOnCamera()
        {
            yield return Town(); BuildingCuller.On = false; var s = GameSession.Instance; var pm = s.player; var spot = Spot(out _);

            // the patrol car at an angle across the right lane, its roof lights on; him on the left, the officer on the right
            var go = Object.Instantiate(s.cruiserTemplate); var hunt = go.GetComponent<PoliceCruiser>(); if (hunt != null) Object.DestroyImmediate(hunt);
            go.SetActive(true); var car = go.GetComponent<CarController>(); car.Place(spot + new Vector3(2.9f, 0.05f, 4.6f), 205f); car.enabled = false; foreach (var l in go.GetComponentsInChildren<CarLod>()) l.lod1Distance = 1e6f;
            var bar = EmergencyLights.FitPolice(go); bar.on = true;
            var cop = Object.Instantiate(s.copTemplates.FirstOrDefault(c => c.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial.name.StartsWith("cop-rp-m-1")) ?? s.copTemplates[0], spot + new Vector3(1.05f, 0.05f, 0.1f), Quaternion.Euler(0f, 196f, 0f)); cop.SetActive(true);
            foreach (var b in cop.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
            pm.Teleport(spot + new Vector3(-1.05f, 0.1f, 0f), 164f); pm.inputEnabled = false;
            // batch mode draws nothing by itself, and a body no camera draws keeps its built pose: these two move regardless
            foreach (var a in cop.GetComponentsInChildren<Animator>(true).Concat(pm.GetComponentsInChildren<Animator>(true))) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            GameClock.FrozenHour = 18.9f; yield return Live(30); yield return Snap("warm", spot + new Vector3(0f, 1.35f, -3.6f), spot + new Vector3(0f, 1.5f, 0f), 42f, 64, 36); yield return Live(10);   // the first picture after a load has a flat skyline
            yield return Snap("cover-dusk-close", spot + new Vector3(0f, 1.35f, -3.6f), spot + new Vector3(0f, 1.5f, 0f), 42f, 1600, 900);

        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheTruckLightsAndThePuddleOnCamera()
        {
            yield return Town(); var spot = Spot(out var here); cam.aspect = 1170f / 540f;
            // the trucks from behind, lights on
            GameSession.Instance.player.Teleport(spot + new Vector3(-12f, 0.2f, -12f), 0f); GameClock.FrozenHour = 5.3f;
            var tow = Object.Instantiate(GameSession.Instance.towTemplate); tow.SetActive(true); var truck = tow.GetComponent<CarController>(); truck.Place(spot + new Vector3(0f, 0.05f, 6f), 0f); truck.enabled = false; truck.hasDriver = true; WheelLift.Fit(tow.transform); foreach (var l in tow.GetComponentsInChildren<CarLod>()) l.lod1Distance = 1e6f;
            yield return Live(40); yield return Snap("lamps-tow-back", spot + new Vector3(0.6f, 2.6f, -5.5f), spot + new Vector3(0f, 1f, 4f), 50f, 1170, 540); yield return Snap("lamps-tow-side", spot + new Vector3(7.5f, 1.8f, 1.5f), spot + new Vector3(0f, 1f, 5f), 55f, 1170, 540);
            tow.SetActive(false);

            // the puddle nearest him, as a driver sees it
            // (PropBuilder lays one in the road in front of every street lamp; the built mesh is not readable, so go by the lamp)
            var lamp = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => m.model == "street-lamp-1").OrderBy(m => (m.transform.position - here).sqrMagnitude).FirstOrDefault();
            Assert.IsNotNull(lamp, "a street lamp"); var wet = lamp.transform.position - lamp.transform.forward * 2.15f; wet.y = 0f;
            foreach (var (when, hour) in new[] { ("dawn", 5.3f), ("dusk", 18.9f), ("night", 22f), ("day", 13f) })
            {
                GameClock.FrozenHour = hour; yield return Live(30);
                yield return Snap("puddle-" + when, wet - lamp.transform.forward * 5f + Vector3.up * 3f, wet, 60f, 1170, 540);
            }

        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheStorefrontsOnCamera()
        {
            yield return Town(); var here = GameSession.Instance.player.transform.position; GameClock.FrozenHour = 15f;
            foreach (var model in new[] { "store-bodega", "store-pawn", "store-laundromat", "store-takeout", "store-check-cashing" })
            {
                var b = Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None).Where(m => m.model == model).OrderBy(m => (m.transform.position - here).sqrMagnitude).FirstOrDefault();
                if (b == null) { Debug.Log("no " + model + " in town"); continue; }
                var at = b.transform.position; var f = b.transform.forward; GameSession.Instance.player.Teleport(at + f * 16f + b.transform.right * 8f + Vector3.up * 0.2f, 0f); yield return Live(25);
                yield return Snap(model, at + f * 13.5f + b.transform.right * 3f + Vector3.up * 1.8f, at + Vector3.up * 2.4f, 52f, 1100, 620);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheDetectiveAndTheStopSignOnCamera()
        {
            yield return Town(); GameClock.FrozenHour = 15f; var spot = Spot(out var here); yield return Live(20); yield return Snap("warm", spot + Vector3.up * 2f, spot + Vector3.forward * 10f + Vector3.up, 50f, 64, 36);
            var cast = Object.FindFirstObjectByType<RoleCast>(FindObjectsInactive.Include); var she = Object.Instantiate(cast.investigator[1], spot + new Vector3(3f, 0f, 2f), Quaternion.identity); she.SetActive(true); yield return null;
            foreach (var c in she.GetComponentsInChildren<Behaviour>()) c.enabled = false; var root = she.transform;
            void Turn(string bone, float deg) { var b = she.GetComponentsInChildren<Transform>().First(x => x.name.EndsWith(bone)); b.Rotate(root.right, deg, Space.World); }
            Turn("LeftUpLeg", -50f); Turn("LeftLeg", 75f); Turn("RightUpLeg", 25f); Turn("RightLeg", 20f); Turn("LeftArm", 0f); var at = root.position + Vector3.up * 0.75f;
            yield return Snap("det-back", at + new Vector3(1.1f, 0.4f, -2.3f), at, 50f, 900, 700); yield return Snap("det-front", at + new Vector3(-1.1f, 0.3f, 2.3f), at, 50f, 900, 700);
            var swat = Object.Instantiate(cast.swat[0], spot + new Vector3(-3f, 0f, 2f), Quaternion.identity); swat.SetActive(true); yield return Live(5); at = swat.transform.position + Vector3.up * 1.1f; yield return Snap("swat-back", at + new Vector3(0.5f, 0.3f, -2f), at, 50f, 700, 700);
            var sign = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => m.model == "stop-sign").OrderBy(m => (m.transform.position - here).sqrMagnitude).First().transform; at = sign.position + Vector3.up * 2.1f; GameSession.Instance.player.Teleport(sign.position + sign.forward * 8f, 0f); yield return Live(25);
            yield return Snap("stop-front", at + sign.forward * 3.2f + sign.right * 0.8f, at, 50f, 600, 600); yield return Snap("stop-back", at - sign.forward * 3.2f + sign.right * 0.8f, at, 50f, 600, 600);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheVideoCarsOnCamera()
        {
            yield return Town(); GameClock.FrozenHour = 15f; var here = GameSession.Instance.player.transform.position; var marks = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => m.kind == "parked car").ToArray(); bool first = true;
            foreach (var kind in new[] { "sedan-clean", "coupe", "lowrider", "police", "pickup", "suv", "luxury-sedan", "supercar-gt", "tow-truck", "taxi" })
            {
                var m = marks.Where(x => x.model == kind).OrderBy(x => (x.transform.position - here).sqrMagnitude).FirstOrDefault(); if (m == null) { Debug.Log("no " + kind + " parked"); continue; }
                var box = m.GetComponent<BoxCollider>(); var t = m.transform; var c = t.TransformPoint(box.center); float len = Mathf.Max(box.size.z, box.size.x); Vector3 side = Physics.Raycast(c + Vector3.up + t.right * 1.6f, t.right, 7f) ? -t.right : t.right;
                GameSession.Instance.player.Teleport(c + side * 12f, 0f); yield return Live(12); if (first) { yield return Snap("warm", c + side * 6f, c, 50f, 64, 36); first = false; }
                yield return Snap("car-" + kind + "-f", c + t.forward * (len * 0.72f) + side * (len * 0.62f) + Vector3.up * 0.75f, c, 52f, 900, 520); yield return Snap("car-" + kind + "-r", c - t.forward * (len * 0.72f) + side * (len * 0.62f) + Vector3.up * 0.75f, c, 52f, 900, 520);
            }
        }

        Camera cam;

        IEnumerator Town()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            cam = Camera.main; GameClock.Frozen = true;
        }

        static Vector3 Spot(out Vector3 here)
        {
            var s = GameSession.Instance; var p = here = s.player.transform.position; return new Vector3(s.streetX.OrderBy(v => Mathf.Abs(v - p.x)).First(), 0f, p.z);
        }

        static IEnumerator Live(int frames) { for (int i = 0; i < frames; i++) yield return null; }

        IEnumerator Snap(string name, Vector3 from, Vector3 to, float fov, int w, int h)
        {
            int k = w > 1200 ? 2 : 1; var rt = new RenderTexture(w * k, h * k, 24);   // the cover is drawn twice as big and brought down: smooth edges
            cam.aspect = w / (float)h;
            var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(to - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); if (k > 1) { var small = new RenderTexture(w, h, 0) { filterMode = FilterMode.Bilinear }; rt.filterMode = FilterMode.Bilinear; Graphics.Blit(rt, small); Object.Destroy(rt); rt = small; } var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(w > 1200 ? 93 : 85)); int parts = (b64.Length + 5999) / 6000; Object.Destroy(tex); Object.Destroy(rt);
            for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }
    }
}
