// v76z31 playtest (Dec 15): his clip from 937eb19 shows no dark patch under him or under the parked sedan on the cracked
// lot at night, and he wants to see the Mechanic working on the car. These photo tests render the lot with the ground
// shades on and off and read the pixels at his feet and beside the car, and film the repair.
using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    static class Playtest31
    {
        public const int W = 1280, H = 591;   // his phone's shape (2340 by 1080)

        public static IEnumerator Render(Camera cam, RenderTexture rt)
        {
            var s = cam.gameObject.AddComponent<LateSnap>(); s.cam = cam; s.rt = rt;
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

        /// <summary>The parked car on a lot nearest the start, as a marker or a car.</summary>
        public static Transform LotCar(Vector3 near)
        {
            Transform best = null; float bd = float.MaxValue;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (m.kind != "parked car" || m.GetComponent<BoxCollider>() == null) continue;
                if (!GroundAt(m.transform.position).Contains("Lot")) continue;
                float d = (m.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = m.transform; }
            }
            if (best != null) return best;
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
            {
                if (c.GetComponent<BoxCollider>() == null || c.bike) continue;
                float d = (c.transform.position - near).sqrMagnitude; if (d < bd) { bd = d; best = c.transform; }
            }
            return best;
        }
    }

    // Photos: run by name (tests input PlaytestV76z31).
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z31Shots
    {
        [TearDown]
        public void End() { OnlineArrival.Clear(); LookChoice.Clear(); MuggerOpening.AutoStart = true; GameClock.Frozen = false; GroundShades.On = true; }

        // the lot at 20:45 like his clip: the frame with the shades on and off, the pixels at his feet and along the car side
        [UnityTest, Timeout(600000)]
        public IEnumerator ShadeOnTheLotAtNight()
        {
            MuggerOpening.AutoStart = false;
            LookChoice.Set("mech-m-1");
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 20.75f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var player = motor.transform;
            var wear = motor.GetComponent<RoleWear>(); if (wear != null) wear.Apply();
            var cam = Camera.main;
            var car = Playtest31.LotCar(player.position); Assert.IsNotNull(car, "a parked car on a lot");
            var box = car.GetComponent<BoxCollider>();
            Vector3 mid = car.TransformPoint(box.center);
            Vector3 side = car.right * (box.size.x * 0.5f + 1.3f);
            Vector3 stand = mid + side; stand.y = mid.y;
            motor.Teleport(stand + Vector3.up * 0.3f, Quaternion.LookRotation(-car.forward).eulerAngles.y);
            for (int i = 0; i < 120; i++) yield return null;
            Vector3 feet = player.position;
            Debug.Log($"[Shade31] car {car.name} at {mid}; feet {feet}; ground meshes at feet: {Playtest31.GroundAt(feet)} colliders: {Playtest31.RayAt(feet)}");
            var shades = GroundShades.Instance; Assert.IsNotNull(shades);
            var sb = new StringBuilder();
            foreach (Transform s in shades.transform)
            {
                if (!s.gameObject.activeSelf) continue;
                var d = s.position - feet; if (new Vector2(d.x, d.z).magnitude > 6f) continue;
                var r = s.GetComponent<MeshRenderer>(); var m = r.sharedMaterial;
                sb.Append($"[{s.position.y:F3} scale {s.localScale.x:F2}x{s.localScale.z:F2} enabled {r.enabled} visible {r.isVisible} layer {s.gameObject.layer} shader {(m ? m.shader.name : "none")} q {(m ? m.renderQueue : 0)} color {(m ? m.GetColor("_BaseColor").ToString() : "")} kw {(m ? string.Join(",", m.shaderKeywords) : "")}] ");
            }
            Debug.Log($"[Shade31] patches near him: {sb}; drawn {shades.Drawn}, under cars {shades.UnderCars}, person strength {shades.PersonStrength:F2}, car strength {shades.CarStrength:F2}; cam near {cam.nearClipPlane:F2} far {cam.farClipPlane:F0} mask {cam.cullingMask}");
            var rt = new RenderTexture(Playtest31.W, Playtest31.H, 24); var tex = new Texture2D(Playtest31.W, Playtest31.H, TextureFormat.RGB24, false);
            float gy = feet.y + 0.03f;
            var round = new[] { 0f, 60f, 120f, 180f, 240f, 300f }.Select(a => new Vector3(feet.x, gy, feet.z) + Quaternion.Euler(0, a, 0) * Vector3.forward * 0.32f).ToArray();
            var away = round.Select(p => p + (p - new Vector3(feet.x, gy, feet.z)).normalized * 1.6f).ToArray();
            var carSide = Enumerable.Range(0, 5).Select(i => mid + car.right * (box.size.x * 0.5f + 0.12f) + car.forward * (box.size.z * (i / 4f - 0.5f) * 0.7f)).Select(p => new Vector3(p.x, gy, p.z)).ToArray();
            var carAway = carSide.Select(p => p + car.right * 0.9f).ToArray();
            float[] on = new float[4], off = new float[4];
            for (int pass = 0; pass < 2; pass++)
            {
                GroundShades.On = pass == 0;
                for (int i = 0; i < 3; i++) yield return null;
                yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                var v = pass == 0 ? on : off;
                v[0] = Playtest31.Luma(tex, cam, rt, round); v[1] = Playtest31.Luma(tex, cam, rt, away);
                v[2] = Playtest31.Luma(tex, cam, rt, carSide); v[3] = Playtest31.Luma(tex, cam, rt, carAway);
                Playtest31.Shot("lot-" + (pass == 0 ? "shades-on" : "shades-off"), tex, cam, rt, feet, 0, 0);
                Playtest31.Shot("feet-" + (pass == 0 ? "shades-on" : "shades-off"), tex, cam, rt, feet + Vector3.up * 0.6f, 420, 300);
            }
            GroundShades.On = true;
            Debug.Log($"[Shade31] brightness at his feet {on[0]:F4} with shades, {off[0]:F4} without (1.6 m out {on[1]:F4} / {off[1]:F4}); beside the car {on[2]:F4} with, {off[2]:F4} without (0.9 m out {on[3]:F4} / {off[3]:F4})");
            // the ground while he walks across the lot: six frames a quarter second apart
            Vector3 from = feet, dir = Vector3.ProjectOnPlane(-car.right, Vector3.up).normalized;
            dir = Quaternion.Euler(0, 70f, 0) * dir;
            float t = 0f; int shot = 0;
            while (shot < 6)
            {
                t += Time.deltaTime;
                motor.Teleport(from + dir * (t * 2.2f), Quaternion.LookRotation(dir).eulerAngles.y);
                yield return null;
                if (t >= shot * 0.25f)
                {
                    yield return Playtest31.Render(cam, rt); Playtest31.Read(rt, tex);
                    Playtest31.Shot("walk-" + shot, tex, cam, rt, player.position, 0, 0);
                    shot++;
                }
            }
            rt.Release();
        }
    }
}
