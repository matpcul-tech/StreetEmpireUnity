using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class CrewLookDiagTests
    {
        Camera cam; RenderTexture rt; Texture2D tex;
        List<GameObject> spawned = new List<GameObject>();
        GameObject player;

        IEnumerator Snap(string name)
        {
            yield return null;
            var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
            while (!snap.done) yield return null;
            Object.Destroy(snap);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(82));
            int parts = (b64.Length + 5999) / 6000;
            for (int i = 0; i < parts; i++)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[CrewShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, System.Math.Min(6000, b64.Length - i * 6000)));
        }

        void Frame(Vector3 mid, Vector3 fwd, float dist)
        {
            cam.transform.position = mid + fwd * dist + Vector3.up * 0.8f;
            cam.transform.LookAt(mid);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Probe()
        {
            MuggerOpening.AutoStart = false; TurfWar.AutoStart = false; Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            for (int i = 0; i < 6; i++) yield return null;
            player = GameSession.Instance.player.gameObject;
            var turf = TurfWar.Instance;
            var picks = new List<(string name, GameObject tpl)>();
            void Add(string label, GameObject[] arr, int i) { if (arr != null && i < arr.Length && arr[i] != null) picks.Add((label, arr[i])); }
            Add("blues-old", turf.crewTemplates, 3);
            Add("green-old", turf.crewTemplates, 9);
            var w5 = turf.crewWave5Templates;
            for (int i = 0; i < w5.Length; i++)
            {
                var id = w5[i] != null ? w5[i].GetComponent<LookId>() : null;
                string slug = id ? id.slug : "";
                if (slug == "blues-m-5" || slug == "green-m-4" || slug == "reds-m-5") picks.Add((slug, w5[i]));
            }
            Vector3 origin = player.transform.position;
            int k = 0;
            foreach (var p in picks)
            {
                var go = Object.Instantiate(p.tpl);
                go.SetActive(true);
                go.name = "Diag " + p.name;
                Vector3 at = origin - player.transform.right * (1.15f * (k + 1));
                at.y = origin.y;
                go.transform.position = at;
                go.transform.rotation = player.transform.rotation;
                foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (b is Brawler || b is NpcBody) b.enabled = false;
                CrewSpawnLook.Apply(go, k + 3);
                spawned.Add(go);
                k++;
            }
            cam = Camera.main;
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = false;
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            GameClock.Frozen = true;
            rt = new RenderTexture(960, 540, 24);
            tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            Vector3 fwd = player.transform.forward;
            Vector3 mid = origin - player.transform.right * (1.15f * picks.Count * 0.5f) + Vector3.up * 1.0f;

            foreach (float hour in new[] { 19.35f, 3.33f })
            {
                GameClock.FrozenHour = hour;
                for (int i = 0; i < 4; i++) yield return null;
                Frame(mid, fwd, 4.2f);
                yield return Snap("base-h" + hour);
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!l.enabled || l.intensity <= 0.001f) continue;
                    float d = (l.transform.position - origin).magnitude;
                    if (l.type != LightType.Directional && d > 45f) continue;
                    var data = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                    Debug.Log("[CrewProbe] h" + hour + " light " + l.name + " type=" + l.type + " inten=" + l.intensity.ToString("0.00") + " range=" + l.range.ToString("0.0") + " dist=" + d.ToString("0.0") + " layers=" + l.renderingLayerMask + " urp=" + (data ? data.renderingLayers.ToString() : "none") + " color=" + l.color + " dir=" + l.transform.forward + " pos=" + l.transform.position);
                }
                var all = new List<GameObject> { player }; all.AddRange(spawned);
                foreach (var go in all)
                    foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var m = r.sharedMaterial;
                        Debug.Log("[CrewProbe] h" + hour + " body " + go.name + " rend=" + r.name + " enabled=" + r.enabled + " layers=" + r.renderingLayerMask + " probes=" + r.lightProbeUsage + " recvShadow=" + r.receiveShadows + " mpb=" + r.HasPropertyBlock() + " mat=" + (m ? m.name : "null") + " shader=" + (m ? m.shader.name : "null") + " base=" + (m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "") + " kw=" + (m ? string.Join(",", m.shaderKeywords) : "") + " pos=" + go.transform.position + " fwd=" + go.transform.forward);
                    }
                Debug.Log("[CrewProbe] h" + hour + " ambient mode=" + RenderSettings.ambientMode + " sky=" + RenderSettings.ambientSkyColor + " eq=" + RenderSettings.ambientEquatorColor + " ground=" + RenderSettings.ambientGroundColor + " intensity=" + RenderSettings.ambientIntensity + " probe0=" + RenderSettings.ambientProbe[0, 0] + "," + RenderSettings.ambientProbe[1, 0] + "," + RenderSettings.ambientProbe[2, 0]);
            }

            // masks: hide one body at a time at night
            GameClock.FrozenHour = 3.33f;
            for (int i = 0; i < 4; i++) yield return null;
            Frame(mid, fwd, 4.2f);
            {
                var all = new List<GameObject> { player }; all.AddRange(spawned);
                var saved = all.Select(g => g.GetComponentsInChildren<Renderer>(true).Select(r => r.enabled).ToArray()).ToArray();
                for (int bi = 0; bi < all.Count; bi++)
                {
                    for (int bj = 0; bj < all.Count; bj++)
                    {
                        var rs = all[bj].GetComponentsInChildren<Renderer>(true);
                        for (int q = 0; q < rs.Length; q++) rs[q].enabled = bj == bi ? saved[bj][q] : false;
                    }
                    yield return Snap("mask" + bi);
                }
                for (int bj = 0; bj < all.Count; bj++)
                {
                    var rs = all[bj].GetComponentsInChildren<Renderer>(true);
                    for (int q = 0; q < rs.Length; q++) rs[q].enabled = saved[bj][q];
                }
            }

            // swap: crew bodies wear the player material
            var pm = player.GetComponentsInChildren<SkinnedMeshRenderer>().First(x => x.sharedMaterial && x.sharedMaterial.shader.name == "StreetEmpire/Character").sharedMaterial;
            var orig = spawned.Select(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMaterial).ToArray()).ToArray();
            foreach (var g in spawned) foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.sharedMaterial = pm;
            foreach (float hour in new[] { 19.35f, 3.33f })
            {
                GameClock.FrozenHour = hour;
                for (int i = 0; i < 4; i++) yield return null;
                Frame(mid, fwd, 4.2f);
                yield return Snap("playermat-h" + hour);
            }
            for (int si = 0; si < spawned.Count; si++)
            {
                var rs = spawned[si].GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int q = 0; q < rs.Length; q++) rs[q].sharedMaterial = orig[si][q];
            }

            // lights: no point or spot lights
            var punct = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToArray();
            foreach (var l in punct) l.enabled = false;
            GameClock.FrozenHour = 3.33f;
            for (int i = 0; i < 4; i++) yield return null;
            Frame(mid, fwd, 4.2f);
            yield return Snap("nopunct-h3.33");
            foreach (var l in punct) l.enabled = true;

            // far crews: 18 m and 28 m ahead of the player, camera between
            var far = new List<GameObject>();
            for (int i = 0; i < 2; i++)
            {
                var go = Object.Instantiate(spawned[i + 2]);
                go.name = "Far " + i;
                go.transform.position = origin + fwd * (i == 0 ? 18f : 28f) + player.transform.right * (i == 0 ? -1.5f : 1.5f);
                go.transform.rotation = Quaternion.LookRotation(-fwd);
                far.Add(go);
            }
            foreach (float hour in new[] { 19.35f, 3.33f })
            {
                GameClock.FrozenHour = hour;
                for (int i = 0; i < 4; i++) yield return null;
                Frame(origin + fwd * 12f + Vector3.up * 1f, -fwd, 16f);
                yield return Snap("far-h" + hour);
                Frame(origin + Vector3.up * 1f, fwd, 5f);
                yield return Snap("farclose-h" + hour);
            }
            Assert.Pass();
        }
    }
}
