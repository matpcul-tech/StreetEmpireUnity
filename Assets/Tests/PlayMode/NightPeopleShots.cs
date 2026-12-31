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
            foreach (var l in new[] { 0.24f, 0.5f, 0.7f, 0.95f }) { day.nightFillLevel = l; yield return Wait(); yield return Snap("people-road-" + l.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), row + new Vector3(-0.7f, 1.7f, -7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f); }
            foreach (var l in new[] { 0.24f, DayCycle.NightFill }) { day.nightFillLevel = l; yield return Wait(); string n = l < 0.3f ? "was" : "now"; yield return Snap("people-back-" + n, row + new Vector3(-0.7f, 1.7f, 7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f); yield return Snap("people-him-" + n, row + new Vector3(-3.7f, 1.7f, -2.8f), row + new Vector3(-3.7f, 1.2f, 0f), 45f); }
            // under a street lamp, and by day
            var lamps = Object.FindFirstObjectByType<LampLights>(); var lamp = lamps.lights.Where(l => l != null).OrderBy(l => (l.transform.position - row).sqrMagnitude).First().transform.position; lamp.y = 0.05f;
            var men = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Where(a => a.name.EndsWith("(Clone)") && picks.Any(p => a.name == p.name + "(Clone)") || a.transform.parent != null && picks.Any(p => a.transform.parent.name == p.name + "(Clone)")).Select(a => a.name.EndsWith("(Clone)") ? a.transform : a.transform.parent).Distinct().Take(3).ToArray(); var was = men.Select(m => m.position).ToArray();
            for (int k = 0; k < men.Length; k++) men[k].position = lamp + new Vector3(-1.3f + 1.3f * k, 0.15f, -0.8f); yield return Wait(); yield return Snap("people-lamp", lamp + new Vector3(0f, 1.7f, -6f), lamp + new Vector3(0f, 1.1f, -0.8f), 45f);
            for (int k = 0; k < men.Length; k++) men[k].position = was[k];
            GameClock.FrozenHour = 13f; yield return Wait(); yield return Snap("people-day", row + new Vector3(-0.7f, 1.7f, -7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f);
            GameClock.FrozenHour = 19.1f; yield return Wait(); yield return Snap("people-dusk", row + new Vector3(-0.7f, 1.7f, -7.5f), row + new Vector3(-0.7f, 1f, 0f), 45f);
            Object.Destroy(rt); Object.Destroy(tex);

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
