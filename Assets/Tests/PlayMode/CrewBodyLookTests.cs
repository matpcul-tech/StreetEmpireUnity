// Every crew body keeps its own color map and the character shader, and a spawned crew body
// must not carry a material property block: that block drops the dusk and night fill on people,
// so the crew goes dark while the player stays lit (Matthew, Dec 31).
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class CrewBodyLookTests
    {
        [UnityTest]
        public IEnumerator EveryCrewBodyKeepsItsOwnAlbedoAndTheCharacterShader()
        {
            MuggerOpening.AutoStart = false; TurfWar.AutoStart = true; Time.timeScale = 1f;
            SceneManager.LoadScene("Eastside");
            for (int i = 0; i < 6; i++) yield return null;
            var turf = TurfWar.Instance;
            Assert.IsNotNull(turf, "turf");
            var bodies = new List<GameObject>();
            void AddAll(GameObject[] arr) { if (arr == null) return; foreach (var t in arr) if (t != null && !bodies.Contains(t)) bodies.Add(t); }
            AddAll(turf.templates);
            AddAll(turf.crewTemplates);
            AddAll(turf.crewBossTemplates);
            AddAll(turf.crewExtraTemplates);
            AddAll(turf.crewWave3Templates);
            AddAll(turf.crewWave4Templates);
            AddAll(turf.crewWave5Templates);
            AddAll(turf.crewSpareTemplates);
            AddAll(turf.youTemplates);
            Assert.Greater(bodies.Count, 80, "crew templates are in the scene");
            int checkedBodies = 0;
            foreach (var tpl in bodies)
            {
                var skin = tpl.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotNull(skin, tpl.name + " has a skinned body");
                var mat = skin.sharedMaterial;
                Assert.IsNotNull(mat, tpl.name + " has a material");
                Assert.AreEqual("StreetEmpire/Character", mat.shader.name, tpl.name + " uses the character shader");
                Assert.IsNotNull(mat.GetTexture("_BaseMap"), tpl.name + " has its own color map");
                string slug = LookId.Of(tpl);
                if (!string.IsNullOrEmpty(slug))
                    StringAssert.StartsWith(slug, mat.GetTexture("_BaseMap").name, tpl.name + " color map belongs to " + slug);
                Assert.AreNotEqual(0u, skin.renderingLayerMask & 2u, tpl.name + " receives the character fill");

                var copy = Object.Instantiate(tpl);
                copy.SetActive(true);
                CrewSpawnLook.Apply(copy, checkedBodies + 1);
                foreach (var r in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Assert.IsFalse(r.HasPropertyBlock(), tpl.name + " spawned copy has no property block");
                    Assert.IsNotNull(r.sharedMaterial, tpl.name + " spawned copy has a material");
                    Assert.AreEqual("StreetEmpire/Character", r.sharedMaterial.shader.name, tpl.name + " spawned copy keeps the character shader");
                    Assert.IsNotNull(r.sharedMaterial.GetTexture("_BaseMap"), tpl.name + " spawned copy keeps its color map");
                    Assert.AreNotEqual(0u, r.renderingLayerMask & 2u, tpl.name + " spawned copy receives the character fill");
                }
                Object.Destroy(copy);
                checkedBodies++;
            }
            Assert.Greater(checkedBodies, 80, "every crew body was checked");
        }

        /// <summary>A light other than the main one has to show on a person. The renderer went to Forward+ and the character
        /// shader still counted its lights the old way, so every lamp, storefront and fill was lost on people (Dec 31).</summary>
        [UnityTest]
        public IEnumerator TheNightFillShowsOnACrewMember()
        {
            MuggerOpening.AutoStart = false; Time.timeScale = 1f; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            bool frozen = GameClock.Frozen; GameClock.Frozen = true; GameClock.FrozenHour = 22f; var day = Object.FindFirstObjectByType<StreetEmpire.City.DayCycle>(); var cam = Camera.main;
            var rt = new RenderTexture(200, 200, 24); var tex = new Texture2D(200, 200, TextureFormat.RGB24, false); GameObject man = null;
            try
            {
                var at = new Vector3(0f, 200f, 0f); man = Object.Instantiate(TurfWar.Instance.crewWave5Templates[0], at, Quaternion.identity); man.SetActive(true); foreach (var b in man.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false; foreach (var b in man.GetComponentsInChildren<Rigidbody>()) b.isKinematic = true;
                var level = new float[2];
                for (int k = 0; k < 2; k++)
                {
                    day.nightFillLevel = k * 2f; for (int i = 0; i < 5; i++) yield return null;
                    var look = -(day.nightFill.transform.forward); look.y = 0f; look.Normalize(); man.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look));
                    var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (at + look * 3f + Vector3.up * 1.2f, Quaternion.LookRotation(-look), 40f); while (!snap.done) yield return null; Object.Destroy(snap);
                    var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 200, 200), 0, 0); tex.Apply(); RenderTexture.active = prev; foreach (var c in tex.GetPixels(85, 60, 30, 80)) level[k] += c.grayscale / 2400f;
                }
                Debug.Log($"[NightFill] a crew member's middle reads {level[0]:0.000} without the night fill and {level[1]:0.000} with a strong one");
                Assert.AreSame(day.townFill, RenderSettings.sun, "the town fill stays the main light"); Assert.Greater(level[1], level[0] + 0.04f, "the night fill lights him");
            }
            finally { GameClock.Frozen = frozen; if (man) Object.Destroy(man); Object.Destroy(rt); Object.Destroy(tex); }
        }
    }
}
