// Six crew members and the player across the middle of the road at night, away from the lamps, at several strengths of
// the night fill, then on the sidewalk and at dusk. Logged like LookShots. Dec 31: Matthew's "whats up with the lighting".
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class NightPeopleShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; BuildingCuller.On = true; }

        [UnityTest, Timeout(600000)]
        public IEnumerator PeopleAtNightOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null; BuildingCuller.On = false;
            var cam = Camera.main; const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h;
            var war = TurfWar.Instance; var c = war.Center(BlockShots.Block); c.y = 0f; var day = Object.FindFirstObjectByType<DayCycle>(); var pm = Object.FindFirstObjectByType<StreetEmpire.Player.PlayerMotor>();
            var row = c + new Vector3(27.5f, 0f, 10f); GameClock.Frozen = true; GameClock.FrozenHour = 22f;
            pm.Teleport(row + new Vector3(-4.2f, 0.3f, 0f), 180f);
            var ids = war.crewWave5Ids; var picks = ids.Distinct().Select(id => war.crewWave5Templates[System.Array.IndexOf(ids, id)]).Where(t => t != null).Take(6).ToArray(); Assert.Greater(picks.Length, 3);
            for (int k = 0; k < picks.Length; k++)
            {
                var go = Object.Instantiate(picks[k], row + new Vector3(-2.8f + 1.4f * k, 0.05f, 0f), Quaternion.Euler(0f, 180f, 0f)); go.SetActive(true); CrewSpawnLook.Apply(go, k + 1);
                foreach (var b in go.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
            }
            yield return new WaitForSeconds(2f);
            // which light reaches them: each suspect switched in turn, the crew's and the player's brightness read off the picture
            var nf = day.nightFill; var town = day.townFill; var sun = day.sun; var urp = UnityEngine.QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; var lamps = Object.FindFirstObjectByType<LampLights>();
            var man = GameObject.Find(picks[3].name + "(Clone)").GetComponentInChildren<SkinnedMeshRenderer>(); var him = pm.GetComponentInChildren<SkinnedMeshRenderer>();
            Debug.Log($"[NightWhy] quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} per object {urp.maxAdditionalLightsCount}; night {day.Night} fill on {nf != null && nf.enabled} {nf?.intensity} dir {nf?.transform.forward} mode {nf?.renderMode} mask {nf?.renderingLayerMask} cull {nf?.cullingMask}; man layers {man.renderingLayerMask} go layer {man.gameObject.layer} shader {man.sharedMaterial.shader.name} block {man.HasPropertyBlock()} bounds {man.bounds.size}; him {him.renderingLayerMask} {him.sharedMaterial.shader.name} bounds {him.bounds.size}; game cam {cam.transform.forward}");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled && l.intensity > 0f && (l.type == LightType.Directional || Vector3.Distance(l.transform.position, row) < l.range + 4f)) Debug.Log($"[NightWhy] on: {l.name} {l.type} {l.intensity:0.00} {l.renderMode} range {l.range:0} at {Vector3.Distance(l.transform.position, row):0.0} m");
            yield return Try("as it is", () => { }); yield return Try("fill 5", () => nf.intensity = 5f); yield return Try("fill 5 important", () => { nf.intensity = 5f; nf.renderMode = LightRenderMode.ForcePixel; });
            yield return Try("fill 5, sun named", () => { nf.intensity = 5f; RenderSettings.sun = sun; }); yield return Try("fill 5, limit 8", () => { nf.intensity = 5f; urp.maxAdditionalLightsCount = 8; }); yield return Try("fill 5, lamps off", () => { nf.intensity = 5f; foreach (var l in lamps.lights) if (l) l.enabled = false; }); yield return Try("fill 5, moon off", () => { nf.intensity = 5f; day.moon.enabled = false; }); yield return Try("fill 0.7 important", () => { nf.intensity = 0.7f; nf.renderMode = LightRenderMode.ForcePixel; });
            nf.renderMode = LightRenderMode.ForcePixel;
            foreach (var l in new[] { 0.24f, 0.5f, 0.7f, 0.95f }) { day.nightFillLevel = l; yield return Wait(); yield return Snap("people-road-" + l.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), row + new Vector3(-0.7f, 1.7f, -7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f); }
            foreach (var l in new[] { 0.24f, DayCycle.NightFill }) { day.nightFillLevel = l; yield return Wait(); string n = l < 0.3f ? "was" : "now"; yield return Snap("people-back-" + n, row + new Vector3(-0.7f, 1.7f, 7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f); yield return Snap("people-him-" + n, row + new Vector3(-3.7f, 1.7f, -2.8f), row + new Vector3(-3.7f, 1.2f, 0f), 45f); }
            GameClock.FrozenHour = 19.1f; yield return Wait(); yield return Snap("people-dusk", row + new Vector3(-0.7f, 1.7f, -7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f);
            Object.Destroy(rt); Object.Destroy(tex);

            IEnumerator Try(string what, System.Action set)
            {
                int limit = urp.maxAdditionalLightsCount; var mode = nf.renderMode; day.enabled = false; lamps.enabled = false; yield return null; set(); yield return null; yield return null;
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (row + new Vector3(-0.7f, 1.7f, -7.5f), Quaternion.LookRotation(new Vector3(0f, -0.7f, 7.5f)), 45f); while (!snap.done) yield return null; Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev; float Mean(int x0, int x1, int y0, int y1) { float t = 0f; int n = 0; for (int x = x0; x < x1; x++) for (int y = y0; y < y1; y++) { t += tex.GetPixel(x, y).grayscale; n++; } return t / n; }
                Debug.Log($"[NightWhy] {what}: crew {Mean(500, 1040, 190, 330):0.000}, teal man {Mean(985, 1030, 230, 290):0.000}, road {Mean(500, 800, 20, 100):0.000}; fill enabled {nf.enabled} {nf.intensity:0.00}");
                nf.renderMode = mode; urp.maxAdditionalLightsCount = limit; RenderSettings.sun = town; day.moon.enabled = true; day.enabled = true; lamps.enabled = true; yield return null; yield return new WaitForSeconds(0.3f); yield return null;
            }
            IEnumerator Wait() { for (int i = 0; i < 25; i++) yield return null; }
            IEnumerator Snap(string name, Vector3 from, Vector3 look, float fov)
            {
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev; string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(88)); int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
            }
        }
    }
}
