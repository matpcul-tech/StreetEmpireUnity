// v76z31 playtest (Dec 15): his clip from 937eb19 shows no dark patch under him or under the parked sedan on the cracked
// lot at night, and he wants to see the Mechanic working on the car. These photo tests render the lot with the ground
// shades on and off and read the pixels at his feet and beside the car, and film the repair.
using System.Collections;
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
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            done = true;
        }
    }

    static class Playtest31
    {
        public const int W = 1280, H = 591;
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
            Debug.Log($"[Shade31] the lot's other car {(other != null ? other.name : "none")}; standing on the {(toA ? "+right" : "-right")} side");
            return p;
        }
    }

    [PrebuildSetup(typeof(SceneSetup))]
    public class ConcreteBeforeProbe
    {
        [TearDown] public void End() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; }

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
                if (frame == 14 || frame == 16) Playtest31.Shot("before-lamps-swap-" + frame, tex, cam, rt, stand, 0, 0);
            }
            float d11 = Vector3.Distance(order[keep - 1].transform.position, eye), d12 = keep < order.Length ? Vector3.Distance(order[keep].transform.position, eye) : 0f;
            Debug.Log($"[SwapBefore31] the 11th lamp {d11:F0} m from the camera, the 12th {d12:F0} m; worst frame to frame change on the pad {worst:P1}, {jumps} changes over 3%: {sb}");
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
            Debug.Log($"[PerLightBefore31] {all.Length} lights tried, {moved} move the pad over 3%: {sb}");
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
                if (frame % 60 == 0) Playtest31.Shot("before-close-circle-" + frame, tex, cam, rt, at, 0, 0);
            }
            Debug.Log($"[CloseBefore31] lamp {bd:F1} m from the lot car; circle: worst frame to frame {worst:P1}, {jumps} jumps over 5%, {flips} lamp switches: {sb}");
            // stand still, look at the pad toward the lamp
            Vector3 toLamp = (lampFoot - center); toLamp.y = 0f; toLamp.Normalize();
            motor.Teleport(center - toLamp * 2f, Quaternion.LookRotation(toLamp).eulerAngles.y);
            for (int i = 0; i < 60; i++) yield return null;
            lamps.enabled = false;
            var pad = Enumerable.Range(0, 5).Select(i => Vector3.Lerp(center, lampFoot, 0.2f + i * 0.12f)).Select(q => new Vector3(q.x, 0.26f, q.z)).ToArray();
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float on = Playtest31.Luma(tex, cam, rt, pad);
            Playtest31.Shot("before-close-lamp-on", tex, cam, rt, center, 0, 0);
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
            Playtest31.Shot("before-close-lamp-with-6-beams", tex, cam, rt, center, 0, 0);
            foreach (var l in extra) Object.Destroy(l.gameObject);
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float back = Playtest31.Luma(tex, cam, rt, pad);
            Debug.Log($"[CloseBefore31] pad toward the lamp: {on:F4} with it, {off:F4} with it off, {beams:F4} with six beams 20 to 35 m off pointed away, {back:F4} after they go");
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
            Playtest31.Shot("before-fill-normal", tex, cam, rt, stand, 0, 0);
            float b = -1f; bool fillOn = day != null && day.townFill != null && day.townFill.enabled;
            if (fillOn) { day.townFill.enabled = false; yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); b = Playtest31.Luma(tex, cam, rt, pts); Playtest31.Shot("before-fill-off", tex, cam, rt, stand, 0, 0); day.townFill.enabled = true; }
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
            Playtest31.Shot("before-fill-eight-small-lights", tex, cam, rt, stand, 0, 0);
            foreach (var l in extra) Object.Destroy(l.gameObject);
            yield return null;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
            float d = Playtest31.Luma(tex, cam, rt, pts);
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Debug.Log($"[FillBefore31] pad middle {mid} is {Vector3.Distance(mid, stand):F1} m from him, in view {cam.WorldToViewportPoint(mid)}; pad {string.Join(",", pad.Select(r => r.name + " " + r.bounds.size.ToString("F0")))}; per object limit {(urp != null ? urp.maxAdditionalLightsCount : -1)}; town fill {(fillOn ? "on " + day.townFill.intensity.ToString("F3") : "off")}, moon {(day != null && day.moon != null ? day.moon.enabled + " " + day.moon.intensity.ToString("F3") : "none")}; the pad ahead reads {a:F4} as is, {b:F4} with the town fill off, {c:F4} with eight small lights further up the pad, {d:F4} after they go");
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
            Playtest31.Shot("before-moon-no-shadows", tex, cam, rt, stand, 0, 0);
            if (main != null) main.shadows = was;
            foreach (var r in pad) r.receiveShadows = false;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float c = Playtest31.Luma(tex, cam, rt, pts);
            foreach (var r in pad) r.receiveShadows = true;
            var cast = pad.Select(r => r.shadowCastingMode).ToArray();
            foreach (var r in pad) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex); float d = Playtest31.Luma(tex, cam, rt, pts);
            for (int i = 0; i < pad.Length; i++) pad[i].shadowCastingMode = cast[i];
            Playtest31.Shot("before-moon-as-is", tex, cam, rt, stand, 0, 0);
            Debug.Log($"[MoonBefore31] main light {(main != null ? main.name + " " + main.intensity.ToString("F3") + " shadows " + was : "none")}; pad {string.Join(",", pad.Select(r => r.name + " cast " + r.shadowCastingMode + " receive " + r.receiveShadows + " static batch " + r.isPartOfStaticBatch))}; the pad ahead reads {a:F4} as is, {b:F4} with no moon shadows, {c:F4} with the pad not receiving, {d:F4} with the pad casting none");
            if (lamps != null) lamps.enabled = true;
            rt.Release();
        }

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
            Debug.Log($"[LotWalkBefore31] on the lot {onLot} frames, off it {offLot}; moon missing on {gone} frames; {flips} steps over 3%; {path}; {sb}");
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
            Debug.Log($"[OnPadBefore31] moon missing on {gone} of 80 frames, {flips} steps over 3%: {sb}");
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
            Debug.Log($"[FirstBefore31] {sb}");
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
            Debug.Log($"[BeamsBefore31] {sb}");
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
            Debug.Log($"[SlotsBefore31] per object {perObject}: {sb}");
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
            Debug.Log($"[ClipBefore31] per object {perObject}: {reads} readings, lights in view {least} to {most} (a phone keeps 16 or 32 besides the main light), worst step {worst:P1}, {jumps} steps over 3%: {sb} series {series}");
            if (urp != null) urp.maxAdditionalLightsCount = wasLimit;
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
                    if (reads % 90 == 0) Playtest31.Shot("before-concrete-walk-" + reads / 45, tex, cam, rt, at, 0, 0);
                }
            }
            Debug.Log($"[ConcreteBefore31] {reads} readings over {t:F1} s, {toggles} lamp switches anywhere in town; worst step {worst:P1}, {jumps} steps over 5%: {sb}; range {lo:F3} to {hi:F3}; series {series}");
            rt.Release();
        }

    }
}
