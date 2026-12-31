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
        [UnityTest, Timeout(900000)]
        public IEnumerator RenderCrewsBesideThePlayer()
        {
            MuggerOpening.AutoStart = false; TurfWar.AutoStart = false; Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            for (int i = 0; i < 6; i++) yield return null;
            var player = GameSession.Instance.player;
            var turf = TurfWar.Instance;
            Assert.IsNotNull(player); Assert.IsNotNull(turf);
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
            var spawned = new List<GameObject>();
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
                var r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.enabled);
                var block = new MaterialPropertyBlock();
                if (r) r.GetPropertyBlock(block);
                Debug.Log("[CrewLookDiag] spawned " + p.name + " layers=" + (r ? r.renderingLayerMask : 0) + " mpb=" + (r && r.HasPropertyBlock()) + " mpbBase=" + (block.HasColor("_BaseColor") ? block.GetColor("_BaseColor").ToString() : "none") + " mat=" + (r && r.sharedMaterial ? r.sharedMaterial.name : "null") + " shader=" + (r && r.sharedMaterial ? r.sharedMaterial.shader.name : "null"));
                k++;
            }
            var pr = player.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(x => x.enabled && x.sharedMaterial && x.sharedMaterial.shader.name == "StreetEmpire/Character");
            Debug.Log("[CrewLookDiag] player layers=" + (pr ? pr.renderingLayerMask : 0) + " mpb=" + (pr && pr.HasPropertyBlock()) + " mat=" + (pr && pr.sharedMaterial ? pr.sharedMaterial.name : "null"));

            var cam = Camera.main;
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = false;
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            GameClock.Frozen = true;
            var rt = new RenderTexture(960, 540, 24);
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            foreach (float hour in new[] { 19.35f, 3.33f, 13f })
            {
                GameClock.FrozenHour = hour;
                yield return null; yield return null; yield return null;
                Vector3 mid = origin - player.transform.right * (1.15f * picks.Count * 0.5f) + Vector3.up * 1.0f;
                cam.transform.position = mid + player.transform.forward * 4.2f + Vector3.up * 0.8f;
                cam.transform.LookAt(mid);
                yield return null;
                var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) yield return null;
                Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = prev;
                string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(80));
                int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++)
                    Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[CrewShot] h{0} {1}/{2} {3}", hour, i + 1, parts, b64.Substring(i * 6000, System.Math.Min(6000, b64.Length - i * 6000)));
            }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                var data = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                Debug.Log("[CrewLookDiag] light " + l.name + " on=" + l.enabled + " active=" + l.gameObject.activeInHierarchy + " intensity=" + l.intensity.ToString("0.00") + " layers=" + l.renderingLayerMask + " urpLayers=" + (data ? data.renderingLayers.ToString() : "none") + " dir=" + l.transform.forward);
            }
            foreach (var go in spawned)
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    r.SetPropertyBlock(null);
            foreach (float hour in new[] { 19.35f, 3.33f })
            {
                GameClock.FrozenHour = hour;
                yield return null; yield return null; yield return null;
                Vector3 mid = origin - player.transform.right * (1.15f * picks.Count * 0.5f) + Vector3.up * 1.0f;
                cam.transform.position = mid + player.transform.forward * 4.2f + Vector3.up * 0.8f;
                cam.transform.LookAt(mid);
                yield return null;
                var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) yield return null;
                Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = prev;
                string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(80));
                int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++)
                    Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[CrewShot] nompb-h{0} {1}/{2} {3}", hour, i + 1, parts, b64.Substring(i * 6000, System.Math.Min(6000, b64.Length - i * 6000)));
            }
            for (int si = 0; si < spawned.Count; si++)
            {
                foreach (var r in spawned[si].GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var block = new MaterialPropertyBlock();
                    if (si < 2)
                    {
                        r.GetPropertyBlock(block);
                        Debug.Log("[CrewLookDiag] block " + spawned[si].name + " empty=" + block.isEmpty + " hasBaseMap=" + block.HasTexture("_BaseMap") + " hasBump=" + block.HasTexture("_BumpMap") + " baseMap=" + (block.GetTexture("_BaseMap") ? block.GetTexture("_BaseMap").name : "null"));
                        r.SetPropertyBlock(null);
                        var fresh = new MaterialPropertyBlock();
                        fresh.SetColor("_BaseColor", Color.white);
                        r.SetPropertyBlock(fresh);
                    }
                    else if (si < 4)
                    {
                        r.SetPropertyBlock(null);
                    }
                }
            }
            GameClock.FrozenHour = 3.33f;
            yield return null; yield return null; yield return null;
            {
                Vector3 mid = origin - player.transform.right * (1.15f * picks.Count * 0.5f) + Vector3.up * 1.0f;
                cam.transform.position = mid + player.transform.forward * 4.2f + Vector3.up * 0.8f;
                cam.transform.LookAt(mid);
                yield return null;
                var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) yield return null;
                Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = prev;
                string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(80));
                int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++)
                    Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[CrewShot] split-h3.33 {0}/{1} {2}", i + 1, parts, b64.Substring(i * 6000, System.Math.Min(6000, b64.Length - i * 6000)));
            }
            Assert.Pass();
        }
    }
}
