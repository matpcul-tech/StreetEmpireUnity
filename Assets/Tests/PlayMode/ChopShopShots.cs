// Photos of the chop shop in its pictures (ChopRoomPlate.cs): the car rolling in, each kind of cut, and the shell at the end.
// Logged like LookShots ("[LookShot] name part/parts data").
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    // A photo class: left out of every run and run only when asked for by name.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class ChopShopShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; }

        static IEnumerator Picture(string name, Camera cam, RenderTexture rt, Texture2D tex, Vector3 from, Vector3 look, float fov)
        {
            var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
            var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000;
            for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }

        /// <summary>Every kind of car parked in town, cut open without its near door, in daylight.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator EveryCabinOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null; GameClock.Frozen = true; GameClock.FrozenHour = 11f; for (int i = 0; i < 10; i++) yield return null;
            Assert.IsTrue(CabinKit.Warm(), "the interior is in the build"); var cam = Camera.main; var seen = new System.Collections.Generic.HashSet<string>();
            const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h;
            foreach (var mark in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model)).ToArray())
            {
                string kind = mark.model.Contains("-lod") ? mark.model.Split("-lod")[0] : mark.model; foreach (var c in new[] { "black", "silver", "maroon", "white", "red", "blue", "green", "gray", "tan" }) kind = kind.Replace("-" + c, ""); if (!seen.Add(kind)) continue;
                var car = ParkedCars.Take(mark); if (car == null) continue;
                // where it stands in the street first, from the side that is open
                foreach (var l in car.GetComponentsInChildren<CarLod>()) l.lod1Distance = 1e6f;   // the near one, wherever the game has its camera
                yield return null; yield return null; var c0 = car.transform.position; Vector3 best = Vector3.zero; float room = -1f; float long_ = car.GetComponentsInChildren<Renderer>().Max(r => r.bounds.size.magnitude) / 5.2f;
                foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { 1f, -1f })
                {
                    var to = (car.transform.right * sx * 3.7f + car.transform.forward * sz * 4.1f + Vector3.up * 0.9f) * Mathf.Max(1f, long_); var from0 = c0 + Vector3.up * 0.7f; float free = Physics.RaycastAll(from0, to.normalized, to.magnitude + 1f).Where(q => !q.transform.IsChildOf(car.transform)).Select(q => q.distance).DefaultIfEmpty(99f).Min() + (sz > 0f ? 0.5f : 0f);
                    if (free > room) { room = free; best = from0 + to; }
                }
                if (kind == "van" || kind == "sedan-clean")
                {
                    var look0 = c0 + Vector3.up * 0.65f * Mathf.Max(1f, long_ * 0.8f); yield return Picture("dots-" + kind + "-closer", cam, rt, tex, Vector3.Lerp(look0, best, 0.8f), look0, 40f);
                    var lit = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None).ToArray(); var had = lit.Select(l => l.shadows).ToArray(); foreach (var l in lit) l.shadows = LightShadows.None;
                    yield return Picture("dots-" + kind + "-noshadow", cam, rt, tex, best, look0, 40f); for (int i = 0; i < lit.Length; i++) lit[i].shadows = had[i];
                }
                yield return Picture("street-" + kind, cam, rt, tex, best, c0 + Vector3.up * 0.65f * Mathf.Max(1f, long_ * 0.8f), 40f);
                var cut = CarCut.From(car.transform, true); Object.Destroy(car.gameObject); if (cut == null) continue;
                var at = new Vector3(0f, 200f, 0f); var root = new GameObject("Cut " + kind).transform; root.position = at; Assert.IsNotNull(CabinKit.Fit(cut, root), kind);
                foreach (var p in cut.Pieces)
                {
                    if (p.Part == CarCut.LeftDoor) continue; var go = new GameObject("Piece"); go.transform.SetParent(root, false); go.transform.localPosition = p.Center; go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = p.Materials.Select(m => m != null && m.name.ToLowerInvariant().Contains("glass") ? CabinKit.Pane(CombatFx.Instance.particleMat) : m).ToArray(); if (p.Part == CarCut.RightDoor) CabinKit.Door(cut, go.transform, p.Center, 1f, p.Mesh.bounds.size.z);
                }
                Debug.Log("[Cabins] " + kind + " half " + cut.Half.ToString("0.00") + " belt " + cut.Belt.ToString("0.00") + " glass top " + cut.GlassTop.ToString("0.00") + " doors " + cut.DoorBack.ToString("0.00") + ".." + cut.DoorFront.ToString("0.00") + " back " + cut.CabBack.ToString("0.00") + " roof " + cut.RoofBack.ToString("0.00") + ".." + cut.RoofFront.ToString("0.00"));
                float d = Mathf.Max(1f, cut.Half); var mid = at + new Vector3(0f, cut.Belt * 0.86f, (cut.DoorFront + cut.DoorBack) * 0.5f - 0.1f);
                foreach (var (view, from, look, fov) in new[] { ("side", mid + new Vector3(-2.6f * d, 0.55f, 0.9f), mid, 42f), ("back", at + new Vector3(-2.2f * d, cut.GlassTop + 0.5f, cut.CabBack - 2.6f), at + new Vector3(0f, cut.Belt, cut.CabBack + 0.6f), 42f) })
                {
                    yield return Picture("cabin-" + kind + "-" + view, cam, rt, tex, from, look, fov);
                }
                Object.Destroy(root.gameObject); yield return null;
            }
            GameClock.Frozen = false; Object.Destroy(rt); Object.Destroy(tex); Assert.Greater(seen.Count, 3, "kinds of car seen");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheShopOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var player = GameSession.Instance.player; var cam = Camera.main; ChopRoom.Warm(); for (int i = 0; i < 10; i++) yield return null;
            var mark = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).First(m => ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model) && !ParkedCars.IsBig(m.model));
            string model = mark.model; var car = ParkedCars.Take(mark);
            const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            ChopScene.Open(car, model, player); var room = ChopScene.Room; Assert.IsTrue(room.Plated);
            var work = new ChopWork(); var shot = new System.Collections.Generic.HashSet<string>(); float over = 0f, carryT = 0f; bool ended = false;
            for (float t = 0f; t < 130f && over < 2.2f; t += Time.deltaTime)
            {
                float dt = Time.deltaTime; int near = -1; bool ready = false;
                if (!work.Complete)
                {
                    ready = ChopScene.Step(dt, Vector2.zero, true, work.Share, work.Done, work.WheelsOff, out near); work.Tick(dt, near, ready);
                    ChopScene.Draw(ChopWork.Parts, work.Done, near, work.Share, "", work.WheelsOff);
                }
                else { if (!ended) { ended = true; ChopScene.Finish(ChopWork.Parts, work.Done); } over += dt; ChopScene.Step(dt, Vector2.zero, false, 0f, null, ChopWork.WheelCount, out _); }
                carryT = room.Carrying ? carryT + dt : 0f;
                string name = !room.RolledIn ? (t > 0.7f ? "1-rolling-in" : null) : ended ? (over > 1.8f ? "9-shell" : null)
                    : room.Carrying ? (carryT > 0.9f ? "6-carry" + work.Done.Count(d => d) + work.WheelsOff : null)
                    : ready && near == CarCut.LeftDoor && work.Share > 0.12f && work.Share < 0.2f ? "2a-opens" : ready && near == CarCut.LeftDoor && work.Share > 0.35f && work.Share < 0.45f ? "2b-upper-bolt" : ready && near == CarCut.LeftDoor && work.Share > 0.88f ? "2c-lifts" : ready && work.Share > 0.5f ? (near == CarCut.Wheels ? "5-wheel" + work.WheelsOff : near == CarCut.LeftDoor ? "2-left-door" : near == CarCut.RightDoor ? "3-right-door" : "4-hood") : null;
                if (name != null && shot.Add(name))
                {
                    var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; while (!snap.done) yield return null; Object.Destroy(snap);
                    var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000;
                    for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] shop-{0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
                }
                yield return null;
            }
            ChopScene.Close(); yield return null;
            Object.Destroy(rt); Object.Destroy(tex); Object.Destroy(car.gameObject);
        }
    }
}
