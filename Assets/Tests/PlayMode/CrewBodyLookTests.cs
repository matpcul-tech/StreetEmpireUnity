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
    }
}
