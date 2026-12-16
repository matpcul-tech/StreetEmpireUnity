// v76z31 playtest (Dec 15): his clip from 937eb19 shows no dark patch under him or under the parked sedan on the cracked
// lot at night, and he wants to see the Mechanic working on the car. These photo tests render the lot with the ground
// shades on and off and read the pixels at his feet and beside the car, and film the repair.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Multiplayer;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [DefaultExecutionOrder(5000)]
    public class LastSnap : MonoBehaviour
    {
        public Camera cam; public RenderTexture rt; public bool done;
        void LateUpdate()
        {
            if (done) return;
            // the HUD canvas draws over the screen, not into a camera: hand it to this camera for the one frame
            Canvas hud = CombatFx.Instance != null && CombatFx.Instance.canvas != null ? CombatFx.Instance.canvas.GetComponentInParent<Canvas>() : null;
            if (hud != null) hud = hud.rootCanvas;
            var mode = hud != null ? hud.renderMode : RenderMode.ScreenSpaceOverlay; var was = hud != null ? hud.worldCamera : null; float plane = hud != null ? hud.planeDistance : 1f;
            if (hud != null) { hud.renderMode = RenderMode.ScreenSpaceCamera; hud.worldCamera = cam; hud.planeDistance = cam.nearClipPlane + 0.05f; Canvas.ForceUpdateCanvases(); }
            cam.targetTexture = rt;
            // the bar is placed for the phone's screen; place it again for this picture's shape
            foreach (var w in Object.FindObjectsByType<RepairWork>(FindObjectsSortMode.None)) w.PlaceBar();
            if (hud != null) Canvas.ForceUpdateCanvases();
            cam.Render(); cam.targetTexture = null;
            if (hud != null) { hud.renderMode = mode; hud.worldCamera = was; hud.planeDistance = plane; }
            done = true;
        }
    }

    static class Playtest31
    {
        public const int W = 1280, H = 591;   // his phone's shape (2340 by 1080)

        /// <summary>Renders after every LateUpdate pose (RepairWork runs at 960), so the frame shows what the phone draws.</summary>
        public static IEnumerator Render(Camera cam, RenderTexture rt)
        {
            var s = cam.gameObject.AddComponent<LastSnap>(); s.cam = cam; s.rt = rt;
            while (!s.done) yield return null;
            Object.Destroy(s);
        }

        public static Texture2D Read(RenderTexture rt, Texture2D into)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            into.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); into.Apply(); RenderTexture.active = prev;
            return into;
        }

        public static Vector2 Px(Camera cam, RenderTexture rt, Vector3 world)
        {
            var was = cam.targetTexture; cam.targetTexture = rt;
            var sp = cam.WorldToScreenPoint(world);
            cam.targetTexture = was;
            return new Vector2(sp.x, sp.y);
        }

        /// <summary>Mean brightness (0 to 1) of a 7 by 7 pixel patch round each world point.</summary>
        public static float Luma(Texture2D tex, Camera cam, RenderTexture rt, Vector3[] at)
        {
            float sum = 0f; int n = 0;
            foreach (var w in at)
            {
                var p = Px(cam, rt, w);
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int x = Mathf.RoundToInt(p.x) + dx, y = Mathf.RoundToInt(p.y) + dy;
                        if (x < 0 || y < 0 || x >= tex.width || y >= tex.height) continue;
                        var c = tex.GetPixel(x, y); sum += 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; n++;
                    }
            }
            return n > 0 ? sum / n : -1f;
        }

        public static void Shot(string tag, Texture2D tex, Camera cam, RenderTexture rt, Vector3 at, int cropW, int cropH)
        {
            Rect r = new Rect(0, 0, tex.width, tex.height);
            if (cropW > 0)
            {
                var p = Px(cam, rt, at);
                r = new Rect(Mathf.Clamp(p.x - cropW / 2f, 0, tex.width - cropW), Mathf.Clamp(p.y - cropH / 2f, 0, tex.height - cropH), cropW, cropH);
            }
            var c = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGB24, false);
            c.SetPixels(tex.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height)); c.Apply();
            string b64 = System.Convert.ToBase64String(c.EncodeToJPG(88));
            Object.Destroy(c);
            int parts = (b64.Length + 5999) / 6000;
            for (int i = 0; i < parts; i++)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[FixShot31] {0} {1}/{2} {3}", tag, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }

        /// <summary>The flat ground meshes drawn under a point: name, top and material, highest first.</summary>
        public static string GroundAt(Vector3 p)
        {
            var sb = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                         .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.bounds.size.y < 0.2f && r.bounds.max.y > -0.2f && r.bounds.max.y < 0.8f
                                     && p.x >= r.bounds.min.x && p.x <= r.bounds.max.x && p.z >= r.bounds.min.z && p.z <= r.bounds.max.z)
                         .OrderByDescending(r => r.bounds.max.y).Take(8))
                sb.Append($"{r.name} top {r.bounds.max.y:F3} mat {(r.sharedMaterial ? r.sharedMaterial.name : "none")} q {(r.sharedMaterial ? r.sharedMaterial.renderQueue : 0)}; ");
            return sb.ToString();
        }

        public static string RayAt(Vector3 p)
        {
            var sb = new StringBuilder();
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(4))
                sb.Append($"{h.collider.name} y {h.point.y:F3}; ");
            return sb.ToString();
        }

        /// <summary>A parked car on a lot (its marker stands on the lot pad, 0.255 m up, over the yard), nearest the start.</summary>
        public static Transform LotCar(Vector3 near)
        {
            Transform best = null; float bd = float.MaxValue;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (m.kind != "parked car" || m.GetComponent<BoxCollider>() == null) continue;
                if (Mathf.Abs(m.transform.position.y - 0.255f) > 0.03f) continue;
                float d = (m.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = m.transform; }
            }
            return best;
        }

        /// <summary>The drawn ground under a point, read off the merged ground meshes themselves (they have no colliders).</summary>
        public static string Drawn(Vector3 p)
        {
            var sb = new StringBuilder(); var temp = new System.Collections.Generic.List<MeshCollider>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.name.StartsWith("Markings") || r.isPartOfStaticBatch) continue;   // a static batch hands back the whole combined mesh
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || r.GetComponent<Collider>() != null) continue;
                var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc);
            }
            Physics.SyncTransforms();
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(12))
                sb.Append($"{h.collider.name}{(h.collider is MeshCollider ? " (drawn)" : " (collider)")} y {h.point.y:F3}; ");
            foreach (var mc in temp) Object.DestroyImmediate(mc);
            Physics.SyncTransforms();
            return sb.ToString();
        }

        /// <summary>A spot beside the car on the side that is over the lot pad (the other side can be the lawn).</summary>
        public static Vector3 Beside(Transform car, BoxCollider box, float out_)
        {
            Vector3 mid = car.TransformPoint(box.center);
            Vector3 a = mid + car.right * (box.size.x * 0.5f + out_), b = mid - car.right * (box.size.x * 0.5f + out_);
            // the lot's other car stands across the pad (the stalls are 8 m apart): the side toward it is over the concrete
            Transform other = null; float od = 12f * 12f;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (m.transform == car || m.kind != "parked car" || Mathf.Abs(m.transform.position.y - 0.255f) > 0.03f) continue;
                float d = (m.transform.position - car.position).sqrMagnitude; if (d < od) { od = d; other = m.transform; }
            }
            bool toA = other != null ? Vector3.Dot(other.position - mid, car.right) >= 0f : true;
            var p = toA ? a : b; p.y = 0.6f;
            Debug.Log($"[Shade31] the lot's other car {(other != null ? other.name : "none")}; standing on the {(toA ? "+right" : "-right")} side; drawn there: {Drawn(p)}");
            return p;
        }

        public class Reading { public float feetOn, feetOff, outOn, outOff, carOn, carOff, carOutOn, carOutOff; public string where = ""; }

        /// <summary>Stand him beside a lot car at night; render with the ground shades on and off and read the ground.</summary>
        public static IEnumerator ReadShade(Reading res, bool shots)
        {
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 20.75f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var player = motor.transform;
            var wear = motor.GetComponent<RoleWear>(); if (wear != null) wear.Apply();
            var cam = Camera.main;
            var car = LotCar(player.position); Assert.IsNotNull(car, "a parked car on a lot");
            var box = car.GetComponent<BoxCollider>();
            Vector3 mid = car.TransformPoint(box.center);
            Vector3 stand = Beside(car, box, 1.3f);
            motor.Teleport(stand, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 120; i++) yield return null;
            Vector3 feet = player.position;
            res.where = $"car {car.name} at {mid}; feet {feet}; under his feet: {Drawn(feet)}";
            var shades = GroundShades.Instance; Assert.IsNotNull(shades);
            var rt = new RenderTexture(W, H, 24); var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            float gy = 0.27f;
            var round = new[] { 0f, 60f, 120f, 180f, 240f, 300f }.Select(a => new Vector3(feet.x, gy, feet.z) + Quaternion.Euler(0, a, 0) * Vector3.forward * 0.32f).ToArray();
            var away = round.Select(q => q + (q - new Vector3(feet.x, gy, feet.z)).normalized * 1.6f).ToArray();
            Vector3 sideDir = Vector3.Dot(stand - mid, car.right) >= 0f ? car.right : -car.right;
            var carSide = Enumerable.Range(0, 5).Select(i => mid + sideDir * (box.size.x * 0.5f + 0.15f) + car.forward * (box.size.z * (i / 4f - 0.5f) * 0.7f)).Select(q => new Vector3(q.x, gy, q.z)).ToArray();
            var carAway = carSide.Select(q => q + sideDir * 0.85f).ToArray();
            for (int pass = 0; pass < 2; pass++)
            {
                GroundShades.On = pass == 0;
                for (int i = 0; i < 3; i++) yield return null;
                yield return Render(cam, rt); Read(rt, tex);
                if (pass == 0)
                {
                    var sb = new StringBuilder($"[ShadeDiag31] drawn {shades.Drawn}, under cars {shades.UnderCars}, car box on {box.enabled} active {car.gameObject.activeInHierarchy} layer {car.gameObject.layer}; patches within 6 m: ");
                    foreach (Transform q in shades.transform)
                        if (q.gameObject.activeSelf && (q.position - mid).sqrMagnitude < 36f)
                            sb.Append($"{q.GetComponent<MeshRenderer>().sharedMaterial.name} at {q.position} scale {q.localScale}; ");
                    Debug.Log(sb.ToString());
                }
                if (pass == 0) { res.feetOn = Luma(tex, cam, rt, round); res.outOn = Luma(tex, cam, rt, away); res.carOn = Luma(tex, cam, rt, carSide); res.carOutOn = Luma(tex, cam, rt, carAway); }
                else { res.feetOff = Luma(tex, cam, rt, round); res.outOff = Luma(tex, cam, rt, away); res.carOff = Luma(tex, cam, rt, carSide); res.carOutOff = Luma(tex, cam, rt, carAway); }
                if (shots)
                {
                    Shot("lot-" + (pass == 0 ? "shades-on" : "shades-off"), tex, cam, rt, feet, 0, 0);
                    Shot("feet-" + (pass == 0 ? "shades-on" : "shades-off"), tex, cam, rt, feet + Vector3.up * 0.6f, 420, 300);
                }
            }
            GroundShades.On = true;
            rt.Release();
        }
    }

    // Photos: run by name (tests input PlaytestV76z31).
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z31Shots
    {
        string prior;

        [SetUp]
        public void Begin() { prior = PlayerPrefs.GetString(JobBridge.LocalKey, ""); JobBridge.Forget(); }

        [TearDown]
        public void End()
        {
            OnlineArrival.Clear(); LookChoice.Clear(); MuggerOpening.AutoStart = true; GameClock.Frozen = false; GroundShades.On = true;
            JobBridge.Forget();
            if (!string.IsNullOrEmpty(prior)) { PlayerPrefs.SetString(JobBridge.LocalKey, prior); PlayerPrefs.Save(); }
        }

        // the lot at 20:45 like his clip: the frame with the shades on and off, the pixels at his feet and along the car side,
        // then the lot while he walks across it, with every street lamp near him that switches on or off on the way
        [UnityTest, Timeout(600000)]
        public IEnumerator ShadeOnTheLotAtNight()
        {
            MuggerOpening.AutoStart = false;
            LookChoice.Set("mech-m-1");
            var res = new Playtest31.Reading();
            yield return Playtest31.ReadShade(res, true);
            Debug.Log($"[Shade31] {res.where}");
            Debug.Log($"[Shade31] brightness at his feet {res.feetOn:F4} with shades, {res.feetOff:F4} without (1.6 m out {res.outOn:F4} / {res.outOff:F4}); beside the car {res.carOn:F4} with, {res.carOff:F4} without (0.85 m out {res.carOutOn:F4} / {res.carOutOff:F4})");
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var player = motor.transform; var cam = Camera.main;
            var rt = new RenderTexture(Playtest31.W, Playtest31.H, 24); var tex = new Texture2D(Playtest31.W, Playtest31.H, TextureFormat.RGB24, false);
            var lamps = Object.FindFirstObjectByType<LampLights>();
            var was = lamps != null ? lamps.lights.Select(l => l != null && l.enabled).ToArray() : new bool[0];
            Vector3 from = player.position, dir = Quaternion.Euler(0, 200f, 0) * player.forward; dir.y = 0f; dir.Normalize();
            float t = 0f; int shot = 0, toggles = 0; var sb = new StringBuilder();
            while (t < 3f)
            {
                t += Time.deltaTime;
                motor.Teleport(from + dir * (t * 1.8f), Quaternion.LookRotation(dir).eulerAngles.y);
                yield return null;
                if (lamps != null)
                    for (int i = 0; i < lamps.lights.Length; i++)
                    {
                        var l = lamps.lights[i]; if (l == null) continue;
                        bool on = l.enabled;
                        if (on != was[i])
                        {
                            float d = Vector3.Distance(l.transform.position, player.position);
                            if (d < 25f) { toggles++; sb.Append($"{t:F2}s lamp {i} {(on ? "on" : "off")} {d:F0} m; "); }
                            was[i] = on;
                        }
                    }
                if (t >= shot * 0.5f && shot < 6)
                {
                    yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                    Playtest31.Shot("walk-" + shot, tex, cam, rt, player.position, 0, 0);
                    shot++;
                }
            }
            Debug.Log($"[Lamps31] lamps within 25 m switched {toggles} times while he walked 5.4 m: {sb}");
            rt.Release();
        }

        // His Dec 15 3:41 PM clip (937eb19): from 6.7 s to 9.1 s the lot concrete gets about 15% lighter in one frame and
        // darker again in one frame, seven times, about every half second, while the grass beside it holds steady. Walk
        // him 10 m across the lot at night, read the same pad points in every other frame, and log every jump of more than
        // 5% from one reading to the next next to every lamp the camera switched on or off on that frame.
        // The steps in his clip are one frame long, every quarter second or a multiple of it (LampLights re-sorts the lit
        // lamps by camera distance four times a second), and both ends of the pad and the wall step together while the
        // grass holds. Stand him at the lot and do what a camera move does: swap the farthest of the 11 lit lamps for the
        // next one out and back, every 15 frames, and read the pad around him in every frame.
        [UnityTest, Timeout(600000)]
        public IEnumerator LotPadWhenTheLitLampsSwap()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); Assert.IsNotNull(lamps, "the lamps");
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 stand = Playtest31.Beside(car, box, 1.3f);
            motor.Teleport(stand, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            lamps.enabled = false;
            Vector3 eye = cam.transform.position;
            var order = lamps.lights.Where(l => l != null).OrderBy(l => (l.transform.position - eye).sqrMagnitude).ToArray();
            int keep = lamps.maxOn;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var pts = new[] { -3f, 3f }.SelectMany(x => new[] { -3f, 3f }.Select(z => stand + car.right * x + car.forward * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            var sb = new StringBuilder(); float last = -1f, worst = 0f; int jumps = 0;
            for (int frame = 0; frame < 150; frame++)
            {
                bool swapped = (frame / 15) % 2 == 1;
                for (int k = 0; k < order.Length; k++) order[k].enabled = swapped ? (k < keep - 1 || k == keep) : k < keep;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float v = Playtest31.Luma(tex, cam, rt, pts);
                if (last > 0f) { float s = Mathf.Abs(v - last) / last; worst = Mathf.Max(worst, s); if (s > 0.03f) { jumps++; sb.Append($"frame {frame} {(swapped ? "swapped" : "normal")} {last:F3} to {v:F3}; "); } }
                last = v;
                if (frame == 14 || frame == 16) Playtest31.Shot("lamps-swap-" + frame, tex, cam, rt, stand, 0, 0);
            }
            float d11 = Vector3.Distance(order[keep - 1].transform.position, eye), d12 = keep < order.Length ? Vector3.Distance(order[keep].transform.position, eye) : 0f;
            Debug.Log($"[Swap31] the 11th lamp {d11:F0} m from the camera, the 12th {d12:F0} m; worst frame to frame change on the pad {worst:P1}, {jumps} changes over 3%: {sb}");
            lamps.enabled = true;
            rt.Release();
        }

        // Which light, switched alone, moves the lot pad round him: every light in the scene off for a frame (or on, if it
        // was off), the pad read before and with it, the ones that move it more than 3% logged with who switches them.
        [UnityTest, Timeout(900000)]
        public IEnumerator LotPadPerLight()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); var day = Object.FindFirstObjectByType<DayCycle>();
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 stand = Playtest31.Beside(car, box, 1.3f);
            motor.Teleport(stand, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            if (lamps != null) lamps.enabled = false;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var pts = new[] { -3f, 3f }.SelectMany(x => new[] { -3f, 3f }.Select(z => stand + car.right * x + car.forward * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            var grass = new[] { stand + car.right * 6f, stand + car.right * 7f }.Select(q => new Vector3(q.x, 0.3f, q.z)).ToArray();
            var all = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.gameObject.activeInHierarchy).OrderBy(l => (l.transform.position - stand).sqrMagnitude).Take(60).ToArray();
            var sb = new StringBuilder(); int moved = 0;
            foreach (var l in all)
            {
                bool was = l.enabled;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float a = Playtest31.Luma(tex, cam, rt, pts), ga = Playtest31.Luma(tex, cam, rt, grass);
                l.enabled = !was;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float b = Playtest31.Luma(tex, cam, rt, pts), gb = Playtest31.Luma(tex, cam, rt, grass);
                l.enabled = was;
                float s = a > 0f ? (b - a) / a : 0f, gs = ga > 0f ? (gb - ga) / ga : 0f;
                string who = lamps != null && System.Array.IndexOf(lamps.lights, l) >= 0 ? "street lamp" : day != null && System.Array.IndexOf(day.nightLights, l) >= 0 ? "storefront" : day != null && day.nightFill == l ? "night fill" : "other";
                if (Mathf.Abs(s) > 0.03f) { moved++; sb.Append($"{l.name} ({who}, {l.type}, {(was ? "on" : "off")}, {Vector3.Distance(l.transform.position, stand):F0} m, range {l.range:F0}) pad {s:P0} grass {gs:P0}; "); }
            }
            Debug.Log($"[PerLight31] {all.Length} lights tried, {moved} move the pad over 3%: {sb}");
            if (lamps != null) lamps.enabled = true;
            rt.Release();
        }

        // A lot with a street lamp close to its pad (the lot in his clip has one at the sidewalk). He walks a 3 m circle on the
        // pad so the camera swings all the way round, the pad read in every frame; then the lamp alone off; then six car
        // headlight beams (range 26 m, pointed away from the pad) switched on 20 to 35 m off, the pad read with and without.
        [UnityTest, Timeout(900000)]
        public IEnumerator LotPadUnderACloseLamp()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); Assert.IsNotNull(lamps);
            Transform bestCar = null; Light bestLamp = null; float bd = float.MaxValue;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (m.kind != "parked car" || m.GetComponent<BoxCollider>() == null || Mathf.Abs(m.transform.position.y - 0.255f) > 0.03f) continue;
                foreach (var l in lamps.lights) { if (l == null) continue; var d = Vector2.Distance(new Vector2(l.transform.position.x, l.transform.position.z), new Vector2(m.transform.position.x, m.transform.position.z)); if (d < bd) { bd = d; bestCar = m.transform; bestLamp = l; } }
            }
            Assert.IsNotNull(bestCar);
            var box = bestCar.GetComponent<BoxCollider>();
            Vector3 center = Playtest31.Beside(bestCar, box, 2.5f);
            Vector3 lampFoot = new Vector3(bestLamp.transform.position.x, center.y, bestLamp.transform.position.z);
            motor.Teleport(center, 0f);
            for (int i = 0; i < 90; i++) yield return null;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var sb = new StringBuilder(); float last = -1f, worst = 0f; int jumps = 0, flips = 0;
            var was = lamps.lights.Select(l => l != null && l.enabled).ToArray();
            for (int frame = 0; frame < 240; frame++)
            {
                float ang = frame / 240f * Mathf.PI * 2f;
                Vector3 at = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 3f;
                Vector3 face = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                int f = 0; for (int i = 0; i < lamps.lights.Length; i++) { var l = lamps.lights[i]; if (l != null && l.enabled != was[i]) { f++; was[i] = l.enabled; } } flips += f;
                // the pad 2 to 4 m ahead of him, where the camera looks
                var pts = new[] { -1.5f, 0f, 1.5f }.SelectMany(x => new[] { 2.5f, 4f }.Select(z => at + Vector3.Cross(Vector3.up, face) * x + face * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
                float v = Playtest31.Luma(tex, cam, rt, pts);
                if (last > 0f && v > 0f) { float s = Mathf.Abs(v - last) / last; worst = Mathf.Max(worst, s); if (s > 0.05f) { jumps++; sb.Append($"frame {frame} {last:F3} to {v:F3} ({f} lamps flipped); "); } }
                if (v > 0f) last = v;
                if (frame % 60 == 0) Playtest31.Shot("close-circle-" + frame, tex, cam, rt, at, 0, 0);
            }
            Debug.Log($"[Close31] lamp {bd:F1} m from the lot car; circle: worst frame to frame {worst:P1}, {jumps} jumps over 5%, {flips} lamp switches: {sb}");
            // stand still, look at the pad toward the lamp
            Vector3 toLamp = (lampFoot - center); toLamp.y = 0f; toLamp.Normalize();
            motor.Teleport(center - toLamp * 2f, Quaternion.LookRotation(toLamp).eulerAngles.y);
            for (int i = 0; i < 60; i++) yield return null;
            lamps.enabled = false;
            var pad = Enumerable.Range(0, 5).Select(i => Vector3.Lerp(center, lampFoot, 0.2f + i * 0.12f)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float on = Playtest31.Luma(tex, cam, rt, pad);
            Playtest31.Shot("close-lamp-on", tex, cam, rt, center, 0, 0);
            bestLamp.enabled = false; yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float off = Playtest31.Luma(tex, cam, rt, pad);
            bestLamp.enabled = true;
            var extra = new System.Collections.Generic.List<Light>();
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f; Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (20f + k * 3f) + Vector3.up * 0.8f;
                var go = new GameObject("Test beam " + k); go.transform.position = p; go.transform.rotation = Quaternion.LookRotation(p - center);
                var l = go.AddComponent<Light>(); l.type = LightType.Spot; l.range = 26f; l.spotAngle = 72f; l.intensity = 9f; l.shadows = LightShadows.None; extra.Add(l);
            }
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float beams = Playtest31.Luma(tex, cam, rt, pad);
            Playtest31.Shot("close-lamp-with-6-beams", tex, cam, rt, center, 0, 0);
            foreach (var l in extra) Object.Destroy(l.gameObject);
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float back = Playtest31.Luma(tex, cam, rt, pad);
            Debug.Log($"[Close31] pad toward the lamp: {on:F4} with it, {off:F4} with it off, {beams:F4} with six beams 20 to 35 m off pointed away, {back:F4} after they go");
            lamps.enabled = true;
            rt.Release();
        }

        // His clip: the whole pad steps about 16% at once (R, G and B up by 5, 5 and 7 of 255, a cool white like the Town
        // Fill's color) while the wall and the grass hold. The Town Fill is a directional light, so on flat ground it adds the
        // same amount everywhere, and at night it is an additional light (the moon is the main one), so it takes one of the
        // per object light slots (6 on Ultra). Fill the pad's slots with small lights far from the points read, in view,
        // and see whether the pad drops by what the Town Fill alone gives it.
        [UnityTest, Timeout(600000)]
        public IEnumerator PadKeepsTheTownFill()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); var day = Object.FindFirstObjectByType<DayCycle>();
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 stand = Playtest31.Beside(car, box, 1.3f);
            motor.Teleport(stand, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            if (lamps != null) lamps.enabled = false;
            const int w = Playtest31.W / 2, h = Playtest31.H / 2;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, fwd);
            var pts = new[] { -1.5f, 1.5f }.SelectMany(x => new[] { 2f, 3.5f }.Select(z => stand + side * x + fwd * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            var pad = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Markings Lot") && r.bounds.Contains(new Vector3(stand.x, r.bounds.center.y, stand.z))).ToArray();
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float a = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot("fill-normal", tex, cam, rt, stand, 0, 0);
            float b = -1f; bool fillOn = day != null && day.townFill != null && day.townFill.enabled;
            if (fillOn) { day.townFill.enabled = false; yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); b = Playtest31.Luma(tex, cam, rt, pts); Playtest31.Shot("fill-off", tex, cam, rt, stand, 0, 0); day.townFill.enabled = true; }
            // eight small lights round the middle of the pad renderer's bounds (where Unity ranks a renderer's lights), each
            // reaching 2 m, so none lights the points read unless the middle is next to them
            var extra = new System.Collections.Generic.List<Light>();
            Vector3 mid = pad.Length > 0 ? pad[0].bounds.center : stand + fwd * 10f;
            for (int k = 0; k < 8; k++)
            {
                Vector3 p = mid + new Vector3(Mathf.Cos(k * 0.785f), 0f, Mathf.Sin(k * 0.785f)) * 0.6f; p.y = 0.6f;
                var go = new GameObject("Test light " + k); go.transform.position = p;
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 2f; l.intensity = 3f; l.shadows = LightShadows.None; extra.Add(l);
            }
            yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float c = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot("fill-eight-small-lights", tex, cam, rt, stand, 0, 0);
            foreach (var l in extra) Object.Destroy(l.gameObject);
            yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float d = Playtest31.Luma(tex, cam, rt, pts);
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Debug.Log($"[Fill31] pad middle {mid} is {Vector3.Distance(mid, stand):F1} m from him, in view {cam.WorldToViewportPoint(mid)}; pad {string.Join(",", pad.Select(r => r.name + " " + r.bounds.size.ToString("F0")))}; per object limit {(urp != null ? urp.maxAdditionalLightsCount : -1)}; town fill {(fillOn ? "on " + day.townFill.intensity.ToString("F3") : "off")}, moon {(day != null && day.moon != null ? day.moon.enabled + " " + day.moon.intensity.ToString("F3") : "none")}; the pad ahead reads {a:F4} as is, {b:F4} with the town fill off, {c:F4} with eight small lights further up the pad, {d:F4} after they go");
            if (lamps != null) lamps.enabled = true;
            rt.Release();
        }

        // Is the open lot pad under the moon's shadow? Read the pad ahead as is, with the moon casting no shadows, with the
        // pad not receiving shadows, and with the pad casting none.
        [UnityTest, Timeout(600000)]
        public IEnumerator PadUnderTheMoonShadow()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); var day = Object.FindFirstObjectByType<DayCycle>();
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 stand = Playtest31.Beside(car, box, 1.3f);
            motor.Teleport(stand, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            if (lamps != null) lamps.enabled = false;
            const int w = Playtest31.W / 2, h = Playtest31.H / 2;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, fwd);
            var pts = new[] { -1.5f, 1.5f }.SelectMany(x => new[] { 2f, 3.5f, 6f }.Select(z => stand + side * x + fwd * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            var pad = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Markings Lot") && r.bounds.Contains(new Vector3(stand.x, r.bounds.center.y, stand.z))).ToArray();
            var main = day != null && day.moon != null && day.moon.enabled ? day.moon : day != null ? day.sun : null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float a = Playtest31.Luma(tex, cam, rt, pts);
            var was = main != null ? main.shadows : LightShadows.None;
            if (main != null) main.shadows = LightShadows.None;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float b = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot("moon-no-shadows", tex, cam, rt, stand, 0, 0);
            if (main != null) main.shadows = was;
            foreach (var r in pad) r.receiveShadows = false;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float c = Playtest31.Luma(tex, cam, rt, pts);
            foreach (var r in pad) r.receiveShadows = true;
            var cast = pad.Select(r => r.shadowCastingMode).ToArray();
            foreach (var r in pad) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float d = Playtest31.Luma(tex, cam, rt, pts);
            for (int i = 0; i < pad.Length; i++) pad[i].shadowCastingMode = cast[i];
            Playtest31.Shot("moon-as-is", tex, cam, rt, stand, 0, 0);
            Debug.Log($"[Moon31] main light {(main != null ? main.name + " " + main.intensity.ToString("F3") + " shadows " + was : "none")}; pad {string.Join(",", pad.Select(r => r.name + " cast " + r.shadowCastingMode + " receive " + r.receiveShadows + " static batch " + r.isPartOfStaticBatch))}; the pad ahead reads {a:F4} as is, {b:F4} with no moon shadows, {c:F4} with the pad not receiving, {d:F4} with the pad casting none");
            if (lamps != null) lamps.enabled = true;
            rt.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ConcreteWhileHeWalksAtNight()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); Assert.IsNotNull(lamps, "the lamps");
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>(); Vector3 mid = car.TransformPoint(box.center);
            Vector3 from = Playtest31.Beside(car, box, 1.3f) - car.forward * 5f; from.y = motor.transform.position.y;
            Vector3 dir = car.forward; dir.y = 0f; dir.Normalize();
            motor.Teleport(from, Quaternion.LookRotation(dir).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var was = lamps.lights.Select(l => l != null && l.enabled).ToArray();
            float t = 0f; int frame = 0, toggles = 0, jumps = 0, reads = 0; float last = -1f, worst = 0f, lo = 9f, hi = 0f;
            var sb = new StringBuilder(); var series = new StringBuilder();
            // a fixed 2.5 cm a frame, not by the clock: the test runner draws few frames a second, and each reading must be
            // a short step from the last so a jump is the light changing, not the walk; for the last third he turns
            // through 90 degrees so the camera swings across the lot as it does in the clip
            while (frame < 360)
            {
                frame++; t = frame / 60f;
                float turn = frame > 240 ? (frame - 240) / 120f * 90f : 0f;
                var face = Quaternion.Euler(0f, turn, 0f) * dir;
                from += face * 0.025f; Vector3 at = from;
                motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
                int flipped = 0;
                for (int i = 0; i < lamps.lights.Length; i++)
                {
                    var l = lamps.lights[i]; if (l == null) continue;
                    if (l.enabled != was[i]) { flipped++; toggles++; was[i] = l.enabled; }
                }
                {
                    yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                    // pad points two to four meters ahead of him and to each side, on the drawn concrete
                    var pts = new[] { -2.2f, 2.2f }.SelectMany(x => new[] { 2f, 3f, 4f }.Select(z => at + car.right * x + face * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
                    float v = Playtest31.Luma(tex, cam, rt, pts); reads++;
                    if (v > 0f)
                    {
                        lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
                        if (last > 0f)
                        {
                            float step = Mathf.Abs(v - last) / last; worst = Mathf.Max(worst, step);
                            if (step > 0.05f) { jumps++; sb.Append($"{t:F2}s {last:F3} to {v:F3}, {flipped} lamps flipped; "); }
                        }
                        last = v;
                        if (reads % 20 == 0) series.Append($"{t:F1}s {v:F3} ");
                    }
                    if (reads % 90 == 0) Playtest31.Shot("concrete-walk-" + reads / 45, tex, cam, rt, at, 0, 0);
                }
            }
            Debug.Log($"[Concrete31] {reads} readings over {t:F1} s, {toggles} lamp switches anywhere in town; worst step {worst:P1}, {jumps} steps over 5%: {sb}; range {lo:F3} to {hi:F3}; series {series}");
            rt.Release();
        }

        // the lot concrete under the street lamps. All the lot pads in town were one mesh, and URP lights an object with its
        // nearest few lights only (6 on Ultra, 3 on High), picked for the whole town: the lamp beside a lot could be left
        // off its pad while it still lit the road next to it, and the pick changes as lamps switch near the camera.
        // Read the pad beside the lamp nearest the lot car: with every lamp on, with that lamp alone, and with every lamp
        // (the pads are cut into 40 m cells at build time on this branch).
        // the clip on his phone: the clock running through 20:38 to 21:12, him walking the lot and turning, the town as it
        // is (traffic, lamps, storefronts). Run at the Ultra per object limit (6) and at High's (3). Each frame logs the pad
        // reading and how many lights are on inside the camera's view; a phone draws at most 16 or 32 of those (URP's
        // mobile cap) and drops the rest, an editor draws 256. A step is read as over 3% from one frame to the next.
        // Which lights the lot pad keeps. URP lights each renderer with its own short list of additional lights
        // (6 on Ultra, 3 on High), chosen by the engine from the lights whose reach touches the renderer's bounds. The
        // moon is an additional light at night (the Town Fill is the main light). Here, at the clip's spot, extra
        // lamps like the street lamps (ForcePixel spots, intensity 52) are switched on one at a time 25 to 60 m up the
        // road, pointing at the sky so they light nothing he can see. Each still touches the bounds of a pad that
        // covers the whole town. The pad near him is read after each, with the moon on and off.
        // Lights near the middle of the pad's bounds. Unity ranks the few lights a renderer gets by how strongly each
        // reaches the renderer, and for a renderer as wide as the town that is judged from the middle of its bounds,
        // not from where he stands. Car headlight beams (CarFx: spots, intensity 9, range 26) are on for every driven car
        // in town. Here he faces the pad's middle so it is in view, as when the camera turns in the clip, and beams like
        // the cars' are switched on one at a time around that middle, far from the concrete being read.
        // The first frames of the clip walk, where main flipped 0.156 to 0.167 frame to frame (runs 49697566034).
        // Each frame is drawn twice, as is and with the moon off, and the lamps and storefront lights that are on are
        // listed, so a flip can be tied to the moon leaving the pad and to which light switched.
        // On the lot concrete itself, between the two lot cars (the earlier clip spot stood him on the yard grass
        // beside the lot, so those readings were mostly grass). He walks 2.5 cm a frame and turns, as in the clip;
        // each frame is read as is and with the moon off.
        // Stand him on the lot concrete itself, the way the 3:41 PM clip shows him (kneeling on the cracked concrete by the
        // pink building and the blue sedan). The earlier walks backed 5 m off the car beside the lot, onto the yard grass.
        // The lot pads are static batched, so their MeshFilter hands back the combined batch mesh; the pad's own mesh is the
        // asset saved at build (Assets/Art/Meshes/Markings-Lot*.asset, vertices in world space, the object at the origin).
        // A temporary MeshCollider is put on that mesh, the point under and round him is read by a raycast, and he is only
        // walked where the ray hits the lot concrete and no other ground mesh drawn above it.
        static Mesh LotMeshOf(MeshRenderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!r.isPartOfStaticBatch && mf != null) return mf.sharedMesh;
            var t = System.Type.GetType("UnityEditor.AssetDatabase, UnityEditor");
            if (t == null) return null;
            var m = t.GetMethod("LoadAssetAtPath", new[] { typeof(string), typeof(System.Type) });
            string path = "Assets/Art/Meshes/" + r.name.Replace(' ', '-') + ".asset";
            return m != null ? m.Invoke(null, new object[] { path, typeof(Mesh) }) as Mesh : null;
        }

        class GroundProbe
        {
            readonly System.Collections.Generic.List<MeshCollider> temp = new();
            readonly System.Collections.Generic.Dictionary<Collider, string> names = new();
            public string loaded = "";
            public GroundProbe()
            {
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.name.StartsWith("Markings") || r.GetComponent<Collider>() != null) continue;
                    var mesh = LotMeshOf(r); if (mesh == null) { loaded += r.name + " no mesh; "; continue; }
                    var go = new GameObject("Probe " + r.name);
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; temp.Add(mc); names[mc] = r.name;
                    if (r.name.StartsWith("Markings Lot") || r.name.StartsWith("Markings Dirt")) loaded += $"{r.name} batch {r.isPartOfStaticBatch} mesh {mesh.name} verts {mesh.vertexCount} at {r.transform.position}; ";
                }
                Physics.SyncTransforms();
            }
            /// <summary>The topmost drawn ground at p: its name and height.</summary>
            public string Top(Vector3 p, out float y)
            {
                y = -9f; string best = "none";
                foreach (var h in Physics.RaycastAll(new Vector3(p.x, 3f, p.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponent<CharacterController>() != null || h.collider.GetComponentInParent<CarController>() != null) continue;
                    string n = names.TryGetValue(h.collider, out var nm) ? nm : h.collider.name;
                    if (n.StartsWith("Shade") || n.StartsWith("Probe Shade")) continue;
                    if (h.point.y > y && h.point.y < 0.5f) { y = h.point.y; best = n; }
                }
                return best;
            }
            public bool OnLot(Vector3 p) { float y; var n = Top(p, out y); return n.StartsWith("Markings Lot") && y > 0.24f; }
            /// <summary>On the lot, and so are the points 1.2 m round it.</summary>
            public bool WellOnLot(Vector3 p)
            {
                if (!OnLot(p)) return false;
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; if (!OnLot(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.2f)) return false; }
                return true;
            }
            public void Dispose() { foreach (var mc in temp) if (mc != null) Object.DestroyImmediate(mc.gameObject); Physics.SyncTransforms(); }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator LotConcreteWalkMoon()
        {
            OnlineArrival.Clear();
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21.07f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var day = Object.FindFirstObjectByType<DayCycle>(); var lamps = Object.FindFirstObjectByType<LampLights>();
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            Assert.IsNotNull(wreck, "a wreck to fix");
            var box = wreck.GetComponent<BoxCollider>();
            Vector3 wc = wreck.transform.TransformPoint(box.center);
            var probe = new GroundProbe();
            var sb = new StringBuilder();
            sb.Append($"wreck {wreck.name} at {wc}; meshes: {probe.loaded}; ");
            // candidates beside the wreck, on the lot side, then a grid round it
            Vector3 stand = Vector3.zero; bool found = false; string cand = "";
            var tries = new System.Collections.Generic.List<Vector3>();
            foreach (float o in new[] { 1.5f, 2.2f, 3f }) { tries.Add(wc + wreck.transform.right * (box.size.x * 0.5f + o)); tries.Add(wc - wreck.transform.right * (box.size.x * 0.5f + o)); }
            for (float x = -7f; x <= 7f; x += 0.7f) for (float z = -7f; z <= 7f; z += 0.7f) tries.Add(wc + new Vector3(x, 0f, z));
            foreach (var c in tries)
            {
                float y; var n = probe.Top(c, out y);
                if (cand.Length < 600) cand += $"({c.x - wc.x:F1},{c.z - wc.z:F1}) {n}; ";
                if (!found && probe.WellOnLot(c) && Vector3.Distance(new Vector3(c.x, 0f, c.z), new Vector3(wc.x, 0f, wc.z)) > box.size.x * 0.5f + 0.6f) { stand = c; found = true; }
            }
            sb.Append($"under candidates: {cand}; ");
            Assert.IsTrue(found, "a spot on the lot concrete beside the wreck: " + sb);
            stand.y = motor.transform.position.y;
            // face so the camera behind him looks across the lot: toward the wreck's length
            Vector3 dir = wreck.transform.forward; dir.y = 0f; dir.Normalize();
            motor.Teleport(stand, Quaternion.LookRotation(dir).eulerAngles.y);
            for (int i = 0; i < 120; i++) yield return null;
            float fy; string under = probe.Top(motor.transform.position, out fy);
            sb.Append($"standing at {motor.transform.position}, under him {under} y {fy:F3}; ");
            const int w = Playtest31.W, h = Playtest31.H;
            const int sw = Playtest31.W / 2, sh = Playtest31.H / 2;
            var rt = new RenderTexture(sw, sh, 24); var tex = new Texture2D(sw, sh, TextureFormat.RGB24, false);
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            Playtest31.Shot("lotwalk-start", tex, cam, rt, stand, 0, 0);
            int onLot = 0, offLot = 0, gone = 0, flips = 0; float last = -1f;
            Vector3 from = stand;
            string path = "";
            for (int frame = 1; frame <= 120; frame++)
            {
                float turn = frame > 60 ? (frame - 60) / 60f * 90f : 0f;
                var face = Quaternion.Euler(0f, turn, 0f) * dir;
                Vector3 next = from + face * 0.025f;
                // stay on the concrete: if the next step would leave it, turn back along the lot
                if (!probe.OnLot(next + face * 1.5f)) { dir = -dir; face = Quaternion.Euler(0f, turn, 0f) * dir; next = from + face * 0.025f; path += $"f{frame} turned; "; }
                from = next; Vector3 at = from;
                motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                bool here = probe.OnLot(at); if (here) onLot++; else offLot++;
                var side = Vector3.Cross(Vector3.up, face);
                var pts = new System.Collections.Generic.List<Vector3>();
                foreach (float x in new[] { -1.5f, 0f, 1.5f }) foreach (float z in new[] { 2f, 3f, 4f }) { var q = at + side * x + face * z; if (probe.OnLot(q)) pts.Add(new Vector3(q.x, 0.26f, q.z)); }
                float v = pts.Count > 0 ? Playtest31.Luma(tex, cam, rt, pts.ToArray()) : -1f;
                if (frame % 20 == 1 || frame == 60) Playtest31.Shot("lotwalk-f" + frame, tex, cam, rt, at, 0, 0);
                day.enabled = false; bool lw = lamps != null && lamps.enabled; if (lamps != null) lamps.enabled = false; day.moon.enabled = false;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float nm = pts.Count > 0 ? Playtest31.Luma(tex, cam, rt, pts.ToArray()) : -1f;
                day.moon.enabled = true; day.enabled = true; if (lamps != null) lamps.enabled = lw;
                bool moonIn = v - nm > 0.004f; if (v > 0f && !moonIn) gone++;
                if (last > 0f && v > 0f && Mathf.Abs(v - last) / last > 0.03f) { flips++; path += $"f{frame} step {last:F3} to {v:F3}; "; }
                if (v > 0f) last = v;
                if (frame % 5 == 0 || frame <= 4) sb.Append($"f{frame} {(here ? "lot" : "OFF")} {v:F3}/{nm:F3} ({pts.Count} pts){(v > 0f && !moonIn ? " NO MOON" : "")}; ");
            }
            Debug.Log($"[LotWalk31] on the lot {onLot} frames, off it {offLot}; moon missing on {gone} frames; {flips} steps over 3%; {path}; {sb}");
            probe.Dispose();
            rt.Release();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OnThePadWalkMoon()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21.07f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var day = Object.FindFirstObjectByType<DayCycle>(); var lamps = Object.FindFirstObjectByType<LampLights>();
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            Transform other = null; float od = 100f;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (m.kind != "parked car" || m.transform == car || Mathf.Abs(m.transform.position.y - 0.255f) > 0.03f) continue;
                float d = Vector3.Distance(m.transform.position, car.position); if (d < od) { od = d; other = m.transform; }
            }
            Assert.IsNotNull(other, "the other lot car");
            Vector3 from = (car.position + other.position) * 0.5f; from.y = motor.transform.position.y;
            Vector3 dir = car.forward; dir.y = 0f; dir.Normalize();
            motor.Teleport(from, Quaternion.LookRotation(dir).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var sb = new StringBuilder(); int gone = 0, flips = 0; float last = -1f;
            for (int frame = 1; frame <= 80; frame++)
            {
                float turn = frame > 40 ? (frame - 40) / 40f * 120f : 0f;
                var face = Quaternion.Euler(0f, turn, 0f) * dir;
                from += face * 0.025f; Vector3 at = from;
                motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                var side = Vector3.Cross(Vector3.up, face);
                var pts = new[] { -1.2f, 1.2f }.SelectMany(x => new[] { 1.8f, 2.6f, 3.4f }.Select(z => at + side * x + face * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
                float v = Playtest31.Luma(tex, cam, rt, pts);
                if (frame % 20 == 1) Playtest31.Shot("onpad-f" + frame, tex, cam, rt, at, 0, 0);
                day.enabled = false; bool lw = lamps.enabled; lamps.enabled = false; day.moon.enabled = false;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float nm = Playtest31.Luma(tex, cam, rt, pts);
                day.moon.enabled = true; day.enabled = true; lamps.enabled = lw;
                bool moonIn = v - nm > 0.006f; if (!moonIn) gone++;
                if (last > 0f && Mathf.Abs(v - last) / last > 0.03f) flips++;
                last = v;
                sb.Append($"f{frame} {v:F3}/{nm:F3}{(moonIn ? "" : " NO MOON")}; ");
            }
            Debug.Log($"[OnPad31] moon missing on {gone} of 80 frames, {flips} steps over 3%: {sb}");
            rt.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ClipFirstFramesMoon()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 20.63f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var day = Object.FindFirstObjectByType<DayCycle>(); var lamps = Object.FindFirstObjectByType<LampLights>();
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 from = Playtest31.Beside(car, box, 1.3f) - car.forward * 5f; from.y = motor.transform.position.y;
            Vector3 dir = car.forward; dir.y = 0f; dir.Normalize();
            motor.Teleport(from, Quaternion.LookRotation(dir).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var sb = new StringBuilder(); string lastSet = "";
            for (int frame = 1; frame <= 24; frame++)
            {
                GameClock.FrozenHour = 20.63f + frame / 360f * 0.57f;
                from += dir * 0.025f; Vector3 at = from;
                motor.Teleport(at, Quaternion.LookRotation(dir).eulerAngles.y);
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                var pts = new[] { -2.2f, 2.2f }.SelectMany(x => new[] { 2f, 3f, 4f }.Select(z => at + car.right * x + dir * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
                float v = Playtest31.Luma(tex, cam, rt, pts);
                string set = string.Join(",", lamps.lights.Select((l, i) => l != null && l.enabled ? i.ToString() : null).Where(s => s != null)) + "|" + string.Join(",", day.nightLights.Select((l, i) => l != null && l.enabled ? i.ToString() : null).Where(s => s != null));
                if (frame <= 6) Playtest31.Shot("first-f" + frame, tex, cam, rt, at, 0, 0);
                // the same frame with the moon off; DayCycle held so it does not switch it back
                day.enabled = false; bool lampsWas = lamps.enabled; lamps.enabled = false; day.moon.enabled = false;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float nm = Playtest31.Luma(tex, cam, rt, pts);
                day.moon.enabled = true; day.enabled = true; lamps.enabled = lampsWas;
                sb.Append($"f{frame} {v:F4} moon off {nm:F4}{(set != lastSet ? " lights now " + set : "")}; ");
                lastSet = set;
            }
            Debug.Log($"[First31] {sb}");
            rt.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PadMiddleBeams()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21.07f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var day = Object.FindFirstObjectByType<DayCycle>(); Assert.IsNotNull(day, "the day cycle");
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 at = Playtest31.Beside(car, box, 1.3f) - car.forward * 3f; at.y = motor.transform.position.y;
            var pads = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Markings Lot") && r.bounds.Contains(new Vector3(at.x, r.bounds.center.y, at.z))).ToArray();
            Assert.IsTrue(pads.Length > 0, "the pad under him");
            var pb = pads[0].bounds;
            Vector3 mid = new Vector3(pb.center.x, 0.8f, pb.center.z);
            Vector3 face = mid - at; face.y = 0f;
            if (face.sqrMagnitude < 4f) face = car.forward;
            face.Normalize();
            motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
            for (int i = 0; i < 120; i++) yield return null;
            const int w = Playtest31.W / 2, h = Playtest31.H / 2;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var side = Vector3.Cross(Vector3.up, face);
            var pts = new[] { -1.8f, 1.8f }.SelectMany(x => new[] { 2.5f, 3.5f, 4.5f }.Select(z => at + side * x + face * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            var sb = new StringBuilder();
            var beams = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled && l.type == LightType.Spot && Mathf.Approximately(l.range, 26f)).ToArray();
            sb.Append($"pad {pads[0].name} size {pb.size}, middle {Vector3.Distance(mid, at):F0} m off, in view {cam.WorldToViewportPoint(mid)}, far clip {cam.farClipPlane:F0}; traffic beams on now {beams.Length}, nearest the middle {(beams.Length > 0 ? beams.Min(l => Vector3.Distance(l.transform.position, mid)).ToString("F0") : "none")} m; ");
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float v0 = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot("middle-beams-k0", tex, cam, rt, at, 0, 0);
            var moon = day.moon;
            moon.enabled = false; day.enabled = false; yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float vNoMoon = Playtest31.Luma(tex, cam, rt, pts);
            moon.enabled = true; day.enabled = true; yield return null;
            sb.Append($"pad ahead {v0:F4}, moon off {vNoMoon:F4}; ");
            var extra = new System.Collections.Generic.List<Light>();
            for (int k = 1; k <= 8; k++)
            {
                var l = new GameObject("Middle Beam " + k).AddComponent<Light>();
                l.type = LightType.Spot; l.range = 26f; l.spotAngle = 72f; l.innerSpotAngle = 38f; l.intensity = 9f; l.shadows = LightShadows.None;
                l.color = new Color(1f, 0.93f, 0.8f);
                l.transform.position = mid + new Vector3(Mathf.Cos(k * 0.785f), 0f, Mathf.Sin(k * 0.785f)) * 3f;
                l.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(k * 0.785f), -0.1f, Mathf.Sin(k * 0.785f)));
                extra.Add(l);
                yield return null; yield return null;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float v = Playtest31.Luma(tex, cam, rt, pts);
                sb.Append($"k{k} {v:F4}; ");
                if (k == 8) Playtest31.Shot("middle-beams-k8", tex, cam, rt, at, 0, 0);
            }
            moon.enabled = false; day.enabled = false; yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float v8NoMoon = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot("middle-beams-k8-nomoon", tex, cam, rt, at, 0, 0);
            moon.enabled = true; day.enabled = true;
            sb.Append($"k8 moon off {v8NoMoon:F4}");
            Debug.Log($"[Beams31] {sb}");
            foreach (var l in extra) Object.Destroy(l.gameObject);
            rt.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PadLightSlots([Values(6, 3)] int perObject)
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 20.9f;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int wasLimit = urp != null ? urp.maxAdditionalLightsCount : -1;
            if (urp != null) urp.maxAdditionalLightsCount = perObject;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var day = Object.FindFirstObjectByType<DayCycle>(); Assert.IsNotNull(day, "the day cycle");
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 at = Playtest31.Beside(car, box, 1.3f) - car.forward * 5f; at.y = motor.transform.position.y;
            Vector3 face = car.forward; face.y = 0f; face.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, face);
            motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            var pad = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Markings Lot") && r.bounds.Contains(new Vector3(at.x, r.bounds.center.y, at.z) + face * 3f)).ToArray();
            Bounds pb = pad.Length > 0 ? pad[0].bounds : new Bounds(at, Vector3.one);
            const int w = Playtest31.W / 2, h = Playtest31.H / 2;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var pts = new[] { -2.2f, 2.2f }.SelectMany(x => new[] { 2f, 3f, 4f }.Select(z => at + car.right * x + face * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            int Important() => Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.intensity > 0f && l.type != LightType.Directional && l.renderMode == LightRenderMode.ForcePixel
                && GeometryUtility.TestPlanesAABB(planes, new Bounds(l.transform.position, Vector3.one * 2f * l.range)) && pb.Intersects(new Bounds(l.transform.position, Vector3.one * 2f * l.range)));
            int Other() => Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.intensity > 0f && l.type != LightType.Directional && l.renderMode != LightRenderMode.ForcePixel
                && GeometryUtility.TestPlanesAABB(planes, new Bounds(l.transform.position, Vector3.one * 2f * l.range)) && pb.Intersects(new Bounds(l.transform.position, Vector3.one * 2f * l.range)));
            var moon = day.moon; var town = day.townFill;
            var sb = new StringBuilder();
            sb.Append($"pad {string.Join(",", pad.Select(r => r.name))} bounds {pb.size}; moon {(moon != null && moon.enabled ? moon.intensity.ToString("F2") : "off")} town fill {(town != null && town.enabled ? town.intensity.ToString("F2") : "off")} sun {(day.sun != null && day.sun.enabled ? "on" : "off")}; ");
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float base0 = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot($"slots{perObject}-k0", tex, cam, rt, at, 0, 0);
            if (moon != null) moon.enabled = false; day.enabled = false;
            yield return null; yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float noMoon0 = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot($"slots{perObject}-k0-nomoon", tex, cam, rt, at, 0, 0);
            if (moon != null) moon.enabled = true; day.enabled = true;
            yield return null;
            sb.Append($"before any extra: {Important()} ForcePixel lights and {Other()} others in view touch the pad bounds; pad {base0:F4}, moon off {noMoon0:F4}; ");
            var extra = new System.Collections.Generic.List<Light>();
            for (int k = 1; k <= 12; k++)
            {
                var l = new GameObject("Slot Probe " + k).AddComponent<Light>();
                l.type = LightType.Spot; l.range = 4f; l.spotAngle = 30f; l.intensity = 52f; l.renderMode = LightRenderMode.ForcePixel; l.shadows = LightShadows.None; l.renderingLayerMask = -1;
                l.transform.position = at + face * (25f + k * 3f) + side * ((k % 2 == 0 ? -1f : 1f) * 4f) + Vector3.up * 2.5f;
                l.transform.rotation = Quaternion.LookRotation(Vector3.up, face);
                extra.Add(l);
                yield return null; yield return null;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                float v = Playtest31.Luma(tex, cam, rt, pts);
                sb.Append($"k{k} ({Important()} ForcePixel touching) {v:F4}; ");
                if (k == 12) Playtest31.Shot($"slots{perObject}-k12", tex, cam, rt, at, 0, 0);
            }
            if (moon != null) moon.enabled = false; day.enabled = false;
            yield return null; yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float noMoon12 = Playtest31.Luma(tex, cam, rt, pts);
            Playtest31.Shot($"slots{perObject}-k12-nomoon", tex, cam, rt, at, 0, 0);
            if (moon != null) moon.enabled = true; day.enabled = true;
            sb.Append($"k12 moon off {noMoon12:F4}");
            Debug.Log($"[Slots31] per object {perObject}: {sb}");
            foreach (var l in extra) Object.Destroy(l.gameObject);
            if (urp != null) urp.maxAdditionalLightsCount = wasLimit;
            rt.Release();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ConcreteLikeTheClip([Values(6, 3)] int perObject)
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 20.63f;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            int wasLimit = urp != null ? urp.maxAdditionalLightsCount : -1;
            if (urp != null) urp.maxAdditionalLightsCount = perObject;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>();
            Vector3 from = Playtest31.Beside(car, box, 1.3f) - car.forward * 5f; from.y = motor.transform.position.y;
            Vector3 dir = car.forward; dir.y = 0f; dir.Normalize();
            motor.Teleport(from, Quaternion.LookRotation(dir).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            const int w = Playtest31.W / 4, h = Playtest31.H / 4;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var planes = new Plane[6];
            int frame = 0, jumps = 0, reads = 0, most = 0, least = 999; float last = -1f, worst = 0f; int lastCount = -1;
            var sb = new StringBuilder(); var series = new StringBuilder();
            while (frame < 360)
            {
                frame++;
                GameClock.FrozenHour = 20.63f + frame / 360f * 0.57f;
                float turn = frame > 240 ? (frame - 240) / 120f * 90f : 0f;
                var face = Quaternion.Euler(0f, turn, 0f) * dir;
                from += face * 0.025f; Vector3 at = from;
                motor.Teleport(at, Quaternion.LookRotation(face).eulerAngles.y);
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                var lit = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled && l.intensity > 0f && l.type != LightType.Directional
                    && GeometryUtility.TestPlanesAABB(planes, new Bounds(l.transform.position, Vector3.one * 2f * l.range))).ToArray();
                int dirs = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.intensity > 0f && l.type == LightType.Directional);
                int count = lit.Length + dirs;
                most = Mathf.Max(most, count); least = Mathf.Min(least, count);
                var pts = new[] { -2.2f, 2.2f }.SelectMany(x => new[] { 2f, 3f, 4f }.Select(z => at + car.right * x + face * z)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
                float v = Playtest31.Luma(tex, cam, rt, pts); reads++;
                if (v > 0f)
                {
                    if (last > 0f)
                    {
                        float step = Mathf.Abs(v - last) / last; worst = Mathf.Max(worst, step);
                        if (step > 0.03f) { jumps++; sb.Append($"f{frame} {last:F3} to {v:F3}, lights in view {lastCount} to {count}; "); }
                    }
                    last = v;
                }
                if (frame % 30 == 0) series.Append($"f{frame} {v:F3} lights {count} ({string.Join(",", lit.GroupBy(l => l.type).Select(g2 => g2.Key + " " + g2.Count()))}); ");
                lastCount = count;
            }
            Debug.Log($"[Clip31] per object {perObject}: {reads} readings, lights in view {least} to {most} (a phone keeps 16 or 32 besides the main light), worst step {worst:P1}, {jumps} steps over 3%: {sb} series {series}");
            if (urp != null) urp.maxAdditionalLightsCount = wasLimit;
            rt.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator LotPadUnderTheLamps()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 22f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var cam = Camera.main;
            var lamps = Object.FindFirstObjectByType<LampLights>(); Assert.IsNotNull(lamps, "the lamps");
            var car = Playtest31.LotCar(motor.transform.position); Assert.IsNotNull(car, "a lot car");
            var box = car.GetComponent<BoxCollider>(); Vector3 mid = car.TransformPoint(box.center);
            Vector3 stand = Playtest31.Beside(car, box, 1.3f);
            motor.Teleport(stand, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 90; i++) yield return null;
            var pad = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Markings Lot") && r.bounds.Contains(new Vector3(stand.x, r.bounds.center.y, stand.z))).ToArray();
            Light near = null; float nd = float.MaxValue;
            foreach (var l in lamps.lights) { if (l == null) continue; float d = Vector3.Distance(new Vector3(l.transform.position.x, 0f, l.transform.position.z), new Vector3(stand.x, 0f, stand.z)); if (d < nd) { nd = d; near = l; } }
            Assert.IsNotNull(near);
            Vector3 lampFoot = new Vector3(near.transform.position.x, 0.27f, near.transform.position.z);
            // points on the pad toward the lamp, and the same on the ground just off the pad if there is one
            var on = Enumerable.Range(0, 5).Select(i => Vector3.Lerp(new Vector3(stand.x, 0.27f, stand.z), lampFoot, i / 8f) + car.forward * 1.2f).ToArray();
            var rt = new RenderTexture(Playtest31.W, Playtest31.H, 24); var tex = new Texture2D(Playtest31.W, Playtest31.H, TextureFormat.RGB24, false);
            int visibleLamps = lamps.lights.Count(l => l != null && l.enabled);
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float all = Playtest31.Luma(tex, cam, rt, on);
            Playtest31.Shot("lamps-all-on", tex, cam, rt, stand, 0, 0);
            lamps.enabled = false;
            foreach (var l in lamps.lights) if (l != null) l.enabled = l == near;
            for (int i = 0; i < 3; i++) yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float alone = Playtest31.Luma(tex, cam, rt, on);
            Playtest31.Shot("lamps-nearest-alone", tex, cam, rt, stand, 0, 0);
            lamps.enabled = true;
            for (int i = 0; i < 20; i++) yield return null;
            var padInfo = string.Join(", ", pad.Select(r => r.name + " " + r.bounds.size.ToString("F0")));
            Debug.Log($"[LotLamps31] pad meshes under him: {padInfo}; nearest lamp {nd:F1} m; {visibleLamps} lamps on; the pad toward the lamp reads {all:F4} with every lamp on and {alone:F4} with that lamp alone (the pads are cut into 40 m cells at build time now)");
            rt.Release();
        }

        static string Path(Transform t) { if (t == null) return "none"; var p = t.name; while (t.parent != null && !t.parent.GetComponent<PlayerMotor>()) { t = t.parent; p = t.name + "/" + p; } return p; }

        // the repair from the game camera at night: before the tap, a quarter, past half, near the end, and done
        [UnityTest, Timeout(600000)]
        public IEnumerator RepairFrames([Values("mech-m-1", "")] string look)
        {
            MuggerOpening.AutoStart = false;
            if (look != "") LookChoice.Set(look); else LookChoice.Clear();
            PlayerMotor motor = null; CarController wreck = null;
            yield return PlaytestV76z31Tests.AtTheWreck((m, w) => { motor = m; wreck = w; }, 1.5f);
            GameClock.Frozen = true; GameClock.FrozenHour = 20.75f;
            var wear = motor.GetComponent<RoleWear>(); if (wear != null) wear.Apply();
            for (int i = 0; i < 30; i++) yield return null;
            var cam = Camera.main;
            var rt = new RenderTexture(Playtest31.W, Playtest31.H, 24); var tex = new Texture2D(Playtest31.W, Playtest31.H, TextureFormat.RGB24, false);
            Vector3 focus = Vector3.Lerp(motor.transform.position, wreck.transform.position, 0.5f) + Vector3.up * 0.9f;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            Playtest31.Shot((look == "" ? "crew-" : "") + "repair-0-before-tap-hp" + Mathf.RoundToInt(wreck.hp), tex, cam, rt, focus, 0, 0);
            var btn = Playtest30.UseButton(); var ev = new PointerEventData(EventSystem.current);
            btn.OnPointerDown(ev); yield return null; yield return null; btn.OnPointerUp(ev);
            float[] marks = { 0.25f, 0.55f, 0.85f }; int next = 0; float t = 0f;
            while (t < 7f && wreck.hp < wreck.stats.hp)
            {
                yield return null; t += Time.deltaTime;
                if (next < marks.Length && ShiftDirector.Wrenching && ShiftDirector.WrenchProgress >= marks[next])
                {
                    var work = motor.GetComponent<RepairWork>();
                    yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                    string tag = (look == "" ? "crew-" : "") + $"repair-{next + 1}-at-{Mathf.RoundToInt(ShiftDirector.WrenchProgress * 100f)}p-pose{(work != null ? work.Weight : 0f):F1}-hp{Mathf.RoundToInt(wreck.hp)}-bar-{(work != null ? work.BarText.Replace(' ', '_').Replace("%", "p") : "none")}";
                    Playtest31.Shot(tag, tex, cam, rt, focus, 0, 0);
                    Playtest31.Shot(tag + "-close", tex, cam, rt, motor.transform.position + Vector3.up * 0.8f, 520, 380);
                    if (work != null && work.Hips != null)
                    {
                        var an0 = work.Rig; var hr = an0 != null ? an0.GetBoneTransform(HumanBodyBones.RightHand) : null; var hd = an0 != null ? an0.GetBoneTransform(HumanBodyBones.Head) : null;
                        float gy = motor.transform.position.y;
                        Debug.Log($"[Pose31] look '{look}' at {ShiftDirector.WrenchProgress:P0}: pose progress {work.PoseProgress:F2}, hips {work.Hips.position.y - gy:F2} m, head {(hd ? hd.position.y - gy : 0f):F2} m, right hand {(hr ? hr.position.y - gy : 0f):F2} m, wrench {(work.Wrench ? work.Wrench.position.y - gy : 0f):F2} m over his feet");
                    }
                    if (next == 1 && work != null)
                    {
                        var sb = new StringBuilder();
                        sb.Append($"look '{look}', motor animator {Path(motor.animator ? motor.animator.transform : null)} human {(motor.animator ? motor.animator.isHuman : false)}, work rig {Path(work.Rig ? work.Rig.transform : null)}, hips {Path(work.Hips)} y {(work.Hips ? work.Hips.position.y - motor.transform.position.y : 0f):F2}; ");
                        foreach (var smr in motor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            sb.Append($"skin {Path(smr.transform)} on {smr.enabled && smr.gameObject.activeInHierarchy} root {Path(smr.rootBone)} hips in bones {System.Array.IndexOf(smr.bones, work.Hips) >= 0} bones {smr.bones.Length} bounds y {smr.bounds.min.y:F2}..{smr.bounds.max.y:F2}; ");
                        foreach (var an in motor.GetComponentsInChildren<Animator>(true))
                            sb.Append($"animator {Path(an.transform)} on {an.isActiveAndEnabled} human {an.isHuman} cull {an.cullingMode} mode {an.updateMode} optimized {!an.hasTransformHierarchy}; ");
                        Debug.Log("[Rig31] " + sb);
                        var rs = wreck.GetComponentsInChildren<Renderer>().Where(x => x.enabled && x is MeshRenderer || x is SkinnedMeshRenderer).ToArray();
                        if (rs.Length > 0)
                        {
                            var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                            Vector3 roof = cam.WorldToViewportPoint(new Vector3(work.BarOver.x, b.max.y, work.BarOver.z));
                            Debug.Log($"[Bar31] bar at viewport {work.BarAt}, over {work.BarOver}; drawn car top {b.max.y:F2}, the roof there in the frame at {roof.x:F2}, {roof.y:F2}; box top {wreck.GetComponent<BoxCollider>().bounds.max.y:F2}");
                        }
                    }
                    next++;
                }
            }
            for (int i = 0; i < 12; i++) yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            Playtest31.Shot((look == "" ? "crew-" : "") + "repair-4-done-hp" + Mathf.RoundToInt(wreck.hp) + "-of" + Mathf.RoundToInt(wreck.stats.hp), tex, cam, rt, focus, 0, 0);
            rt.Release();
        }
    }

    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z31Tests
    {
        string prior;

        [SetUp]
        public void Begin() { prior = PlayerPrefs.GetString(JobBridge.LocalKey, ""); JobBridge.Forget(); }

        [TearDown]
        public void End()
        {
            OnlineArrival.Clear(); MuggerOpening.AutoStart = true; GameClock.Frozen = false; GroundShades.On = true; LookChoice.Clear();
            JobBridge.Forget();
            if (!string.IsNullOrEmpty(prior)) { PlayerPrefs.SetString(JobBridge.LocalKey, prior); PlayerPrefs.Save(); }
        }

        public static IEnumerator AtTheWreck(System.Action<PlayerMotor, CarController> got, float outFromBody)
        {
            OnlineArrival.Clear();
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            Assert.IsNotNull(wreck, "a wreck to fix");
            var box = wreck.GetComponent<BoxCollider>();
            // beside the car, turned away from it: the repair has to turn him and step him in
            motor.Teleport(wreck.transform.TransformPoint(box.center) + wreck.transform.right * (box.size.x * 0.5f + outFromBody), wreck.transform.eulerAngles.y + 90f);
            for (int i = 0; i < 20; i++) yield return null;
            got(motor, wreck);
        }

        // his ask: "make it where we can tell we are fixing the car". A tap on USE: he turns to the car, steps in, crouches over it
        // with a wrench, the bar over the car fills, the car's health climbs so its smoke stops before the end, then REPAIRED
        [UnityTest, Timeout(300000)]
        public IEnumerator TapShowsTheMechanicWorkingTheCar()
        {
            MuggerOpening.AutoStart = false;
            LookChoice.Set("mech-m-1");
            PlayerMotor motor = null; CarController wreck = null;
            yield return AtTheWreck((m, w) => { motor = m; wreck = w; }, 1.7f);
            Assert.AreEqual("Hold to repair.", ShiftBoard.Prompt, "beside the wreck");
            var user = motor.GetComponent<VehicleUser>();
            var hips = motor.animator.GetBoneTransform(HumanBodyBones.Hips);
            float standHips = hips.position.y - motor.transform.position.y, startHp = wreck.hp;
            int before = Playtest30.Counted();
            var btn = Playtest30.UseButton(); var ev = new PointerEventData(EventSystem.current);
            btn.OnPointerDown(ev); yield return null; yield return null; btn.OnPointerUp(ev);
            var work = motor.GetComponent<RepairWork>();
            float t = 0f, maxWeight = 0f, maxDrop = 0f, lateDrop = 0f, minGap = 9f, minAngle = 180f, hpLate = 0f, lastFill = 0f, minClipW = 0f; bool sawBar = false, sawWrench = false, fillRose = true, smokeStopped = false, sawClip = false, weighed = false, procedural = false; int nLateDrop = 0;
            float earlySum = 0f, lateSum = 0f; int nEarly = 0, nLate = 0, shot = 0;
            var stroke = new List<Vector3>();
            float[] shotAt = { 0.2f, 0.5f, 0.82f };
            bool shotOut = false, shotBack = false;
            var cam = Camera.main;
            var rt = cam != null ? new RenderTexture(Playtest31.W, Playtest31.H, 24) : null;
            var tex = rt != null ? new Texture2D(Playtest31.W, Playtest31.H, TextureFormat.RGB24, false) : null;
            Vector3 focus = Vector3.Lerp(motor.transform.position, wreck.transform.position, 0.45f) + Vector3.up * 0.9f;
            var fx = wreck.GetComponent<CarFx>();
            while (t < 7f && wreck.hp < wreck.stats.hp)
            {
                yield return null; t += Time.deltaTime;
                Assert.IsNull(user.Car, "Use put him in the car");
                if (work == null) work = motor.GetComponent<RepairWork>();
                if (work == null || !ShiftDirector.Wrenching) continue;
                maxWeight = Mathf.Max(maxWeight, work.Weight);
                if (work.ClipOn) sawClip = true;
                if (work.Weight > 0.9f)
                {
                    if (!weighed || work.ClipWeight < minClipW) minClipW = work.ClipWeight;
                    weighed = true;
                    if (work.ProceduralPose) procedural = true;
                }
                if (work.BarShown && work.BarText.StartsWith("REPAIRING")) sawBar = true;
                if (work.BarFill + 0.001f < lastFill) fillRose = false; lastFill = work.BarFill;
                if (work.Wrench != null && work.Wrench.gameObject.activeInHierarchy) sawWrench = true;
                var rig = work.Rig != null ? work.Rig : motor.animator;
                var hand = rig != null ? rig.GetBoneTransform(HumanBodyBones.RightHand) : null;
                if (hand != null && work.Weight > 0.92f)
                {
                    // the whole job, not the first 1.2 s: the stroke photos yield frames and that short window
                    // then holds only one side of the loop
                    stroke.Add(motor.transform.InverseTransformPoint(hand.position));
                    if (ShiftDirector.WrenchProgress < 0.38f) { earlySum += hand.position.y; nEarly++; }
                    if (ShiftDirector.WrenchProgress > 0.74f) { lateSum += hand.position.y; nLate++; }
                }
                if (rt != null && work.Weight > 0.9f && ShiftDirector.WrenchProgress > 0.35f && ShiftDirector.WrenchProgress < 0.7f)
                {
                    bool outPhase = !shotOut && work.StrokePhase > 0.15f && work.StrokePhase < 0.35f;
                    bool backPhase = !shotBack && work.StrokePhase > 0.65f && work.StrokePhase < 0.85f;
                    if (outPhase || backPhase)
                    {
                        float phaseTime = Time.time;
                        yield return Playtest31.Render(cam, rt);
                        t += Mathf.Max(0f, Time.time - phaseTime);
                        Playtest31.Read(rt, tex);
                        string phaseTag = outPhase ? "repair-clip-stroke-out" : "repair-clip-stroke-back";
                        Playtest31.Shot(phaseTag, tex, cam, rt, motor.transform.position + Vector3.up * 0.85f, 560, 420);
                        if (outPhase) shotOut = true; else shotBack = true;
                    }
                }
                if (rt != null && shot < shotAt.Length && work.Weight > 0.8f && ShiftDirector.WrenchProgress >= shotAt[shot])
                {
                    // the render yields frames the wrench keeps ticking on. Count them or the job looks shorter than it is.
                    float shotAtTime = Time.time;
                    yield return Playtest31.Render(cam, rt);
                    t += Mathf.Max(0f, Time.time - shotAtTime);
                    Playtest31.Read(rt, tex);
                    string tag = "repair-clip-" + shot + "-p" + Mathf.RoundToInt(ShiftDirector.WrenchProgress * 100f);
                    Vector3 at = motor.transform.position + Vector3.up * 0.85f;
                    if (shot == 1) Playtest31.Shot(tag + "-wide", tex, cam, rt, focus, 0, 0);
                    Playtest31.Shot(tag + "-close", tex, cam, rt, at, 560, 420);
                    shot++;
                }
                if (work.Weight > 0.95f)
                {
                    float dropNow = standHips - (hips.position.y - motor.transform.position.y);
                    maxDrop = Mathf.Max(maxDrop, dropNow);
                    if (ShiftDirector.WrenchProgress > 0.8f) { lateDrop += dropNow; nLateDrop++; }
                    var d = work.WorkPoint - motor.transform.position; d.y = 0f; minGap = Mathf.Min(minGap, d.magnitude);
                    minAngle = Mathf.Min(minAngle, Vector3.Angle(motor.transform.forward, d));
                }
                if (ShiftDirector.WrenchProgress > 0.85f) { hpLate = wreck.hp; if (fx != null && !fx.Smoking) smokeStopped = true; }
            }
            if (rt != null) rt.Release();
            int turns; float span = StrokeSpan(stroke, out turns);
            float rise = nEarly > 0 && nLate > 0 ? lateSum / nLate - earlySum / nEarly : 0f;
            float lateHip = nLateDrop > 0 ? lateDrop / nLateDrop : 0f;
            Assert.AreEqual(wreck.stats.hp, wreck.hp, 0.01f, "a tap repaired the wreck to full");
            yield return null; yield return null;
            Debug.Log($"[Work31] repaired {wreck.stats.id} in {t:F1} s: pose weight {maxWeight:F2}, hips down {maxDrop:F2} m, hips still down {lateHip:F2} m, gap to the body {minGap:F2} m, facing off by {minAngle:F0} deg, bar seen {sawBar}, wrench seen {sawWrench}, hp {startHp:F0} then {hpLate:F0} at 85% of {wreck.stats.hp:F0}, smoke stopped {smokeStopped}, bar now '{work?.BarText}', counters {before} to {Playtest30.Counted()}, clip {sawClip}, clip pose weight {minClipW:F2}, procedural {procedural}, hand span {span:F3} m over {stroke.Count} samples, turns {turns}, hand rise {rise:F3} m");
            Assert.Greater(t, ShiftDirector.WrenchSeconds - 0.3f, "the work takes its time");
            Assert.Greater(maxWeight, 0.95f, "he went into the work pose");
            Assert.Greater(maxDrop, 0.12f, "he crouched");
            Assert.Less(maxDrop, 0.4f, "he stayed on the ground");
            Assert.Greater(lateHip, 0.12f, "he is still crouched at the end of the job");
            Assert.Less(minGap, 0.95f, "he stepped in to the car");
            Assert.Less(minAngle, 25f, "he faced the car");
            Assert.IsTrue(sawBar, "the bar over the car showed the percent");
            Assert.IsTrue(fillRose, "the bar only fills");
            Assert.IsTrue(sawWrench, "a wrench in his hand");
            Assert.Greater(hpLate, wreck.stats.hp * 0.75f, "the car's health climbed with the work");
            if (fx != null) Assert.IsTrue(smokeStopped, "its smoke stopped before the end");
            Assert.IsTrue(work.BarShown && work.BarText == "REPAIRED", "the bar reads REPAIRED");
            Assert.Greater(Playtest30.Counted(), before, "the shift counters moved");
            Assert.IsTrue(sawClip, "the repair played an animation clip on his animator");
            Assert.IsTrue(weighed, "the stroke was sampled while he was in the pose");
            Assert.Greater(minClipW, 0.5f, "the repair clip's pose weight is on");
            Assert.IsFalse(procedural, "the visible pose is not the procedural fallback");
            Assert.Greater(span, 0.22f, "his hand travels through a wrench stroke");
            Assert.GreaterOrEqual(turns, 2, "the stroke repeats, it is not one pose");
            Assert.Greater(rise, 0.04f, "his hands rise as the job goes on");
            for (int i = 0; i < 120; i++) yield return null;
            Assert.Less(work.Weight, 0.05f, "he stands up again");
        }

        /// <summary>Size of the hand path, and how many times it reverses along its longest axis.</summary>
        static float StrokeSpan(List<Vector3> pts, out int turns)
        {
            turns = 0;
            if (pts == null || pts.Count < 4) return 0f;
            Vector3 mn = pts[0], mx = pts[0];
            for (int i = 1; i < pts.Count; i++) { mn = Vector3.Min(mn, pts[i]); mx = Vector3.Max(mx, pts[i]); }
            Vector3 ext = mx - mn;
            int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
            int dir = 0;
            float prev = pts[0][axis];
            for (int i = 1; i < pts.Count; i++)
            {
                float v = pts[i][axis];
                int d = v > prev + 0.012f ? 1 : v < prev - 0.012f ? -1 : 0;
                if (d != 0 && dir != 0 && d != dir) turns++;
                if (d != 0) dir = d;
                prev = v;
            }
            return ext.magnitude;
        }

        // walking off mid repair: the work stops, the car is a wreck again at the health it had, he stands up, the bar goes
        [UnityTest, Timeout(300000)]
        public IEnumerator WalkingOffStopsTheWorkAndPutsTheWreckBack()
        {
            MuggerOpening.AutoStart = false;
            PlayerMotor motor = null; CarController wreck = null;
            yield return AtTheWreck((m, w) => { motor = m; wreck = w; }, 0.9f);
            float startHp = wreck.hp;
            var btn = Playtest30.UseButton(); var ev = new PointerEventData(EventSystem.current);
            btn.OnPointerDown(ev); yield return null; yield return null; btn.OnPointerUp(ev);
            float t = 0f;
            while (t < 2f) { yield return null; t += Time.deltaTime; }
            float midHp = wreck.hp;
            motor.Teleport(motor.transform.position + wreck.transform.right * 8f, 0f);
            for (int i = 0; i < 40; i++) yield return null;
            var work = motor.GetComponent<RepairWork>();
            Debug.Log($"[Work31] walked off: hp {startHp:F0}, {midHp:F0} at 2 s, {wreck.hp:F0} after; pose {work?.Weight:F2}, bar {work?.BarShown}, prompt '{ShiftBoard.Prompt}'");
            Assert.Greater(midHp, startHp, "the work was raising the car's health");
            Assert.AreEqual(startHp, wreck.hp, 0.01f, "the car is back to where it was");
            Assert.IsTrue(WreckRule.NeedsWork(wreck.hp, wreck.stats.hp), "still a wreck");
            Assert.IsNotNull(work); Assert.Less(work.Weight, 0.05f, "he stands up"); Assert.IsFalse(work.BarShown, "no bar");
            Assert.AreEqual("Reach the wreck.", ShiftBoard.Prompt);
        }
        // his clip: no shade to be seen under him or the sedan on the lot at night. Rendered, the patch must darken the ground
        // beside his feet and along the car side
        [UnityTest, Timeout(300000)]
        public IEnumerator ShadesReadOnTheLotAtNight()
        {
            MuggerOpening.AutoStart = false;
            var res = new Playtest31.Reading();
            yield return Playtest31.ReadShade(res, false);
            float feet = 1f - res.feetOn / res.feetOff, car = 1f - res.carOn / res.carOff, outFeet = 1f - res.outOn / res.outOff, outCar = 1f - res.carOutOn / res.carOutOff;
            Debug.Log($"[Shade31] {res.where}; darker by {feet:P0} beside his feet ({outFeet:P0} at 1.6 m), {car:P0} along the car ({outCar:P0} at 0.85 m out)");
            Assert.Greater(feet, 0.2f, "the patch reads beside his feet");
            Assert.Greater(car, 0.2f, "the patch reads along the car");
        }
    }
}
