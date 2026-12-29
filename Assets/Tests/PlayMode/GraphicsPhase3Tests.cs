// Phase 3: Low, High and Ultra at run time, Ultra full scale and 4096 shadows, anisotropic filtering,
// and near curb detail that shares batches and stops at 45 m.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class GraphicsPhase3Tests
    {
        [TearDown]
        public void Reset()
        {
            MuggerOpening.AutoStart = true;
            var gq = Object.FindFirstObjectByType<GraphicsQuality>();
            if (gq != null) gq.Apply(GraphicsQuality.Ultra);
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
        }

        [UnityTest]
        public IEnumerator UltraIsDefaultAtFullScaleAndFourKShadows()
        {
            MuggerOpening.AutoStart = false;
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;

            var gq = Object.FindFirstObjectByType<GraphicsQuality>();
            Assert.IsNotNull(gq, "graphics quality");
            Assert.AreEqual(GraphicsQuality.Ultra, GraphicsQuality.Tier, "Ultra is the default");
            Assert.IsNotNull(gq.ultra); Assert.IsNotNull(gq.high); Assert.IsNotNull(gq.low);

            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            Assert.IsNotNull(urp, "URP asset");
            Assert.AreEqual(1f, urp.renderScale, 1e-4f, "Ultra stays at 1.0 render scale");
            Assert.AreEqual(120f, urp.shadowDistance, 1e-3f, "Ultra 120 m shadows");
            Assert.AreEqual(4, urp.shadowCascadeCount, "Ultra 4 cascades");
            Assert.AreEqual(4096, urp.mainLightShadowmapResolution, "Ultra 4096 shadows");
            Assert.AreEqual(AnisotropicFiltering.Enable, QualitySettings.anisotropicFiltering);
            Assert.AreEqual(1f, GraphicsQuality.Scale, 1e-4f, "governor scale stays 1 in tests");
            Assert.IsFalse(GraphicsQuality.ShortShadows, "full shadow quality in tests");
            var road = Resources.FindObjectsOfTypeAll<Texture2D>().FirstOrDefault(t => t != null && t.name.IndexOf("worn_asphalt", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (road != null) Assert.AreEqual(8, road.anisoLevel, "Ultra keeps 8x anisotropic on the road");
        }

        [UnityTest]
        public IEnumerator HighAndLowPresetsApplyWithoutChangingUltraDefault()
        {
            MuggerOpening.AutoStart = false;
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var gq = Object.FindFirstObjectByType<GraphicsQuality>();
            Assert.IsNotNull(gq);

            QualitySettings.skinWeights = SkinWeights.TwoBones;   // what a phone starts with
            gq.Apply(GraphicsQuality.High);
            Assert.AreEqual(SkinWeights.FourBones, QualitySettings.skinWeights, "High bends bodies on four bones");
            var high = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            Assert.AreEqual(GraphicsQuality.High, GraphicsQuality.Tier);
            Assert.AreEqual(0.7f, high.renderScale, 1e-4f);
            Assert.AreEqual(40f, high.shadowDistance, 1e-3f);
            Assert.AreEqual(2, high.shadowCascadeCount);
            Assert.AreEqual(2048, high.mainLightShadowmapResolution);
            Assert.AreEqual(4, GraphicsQuality.AnisoOf(GraphicsQuality.High));
            Assert.IsTrue(GraphicsQuality.CurbMicroDetail, "High keeps near curb detail");

            QualitySettings.skinWeights = SkinWeights.TwoBones;
            gq.Apply(GraphicsQuality.LowTier);
            Assert.AreEqual(SkinWeights.FourBones, QualitySettings.skinWeights, "so does Low");
            var low = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            Assert.AreEqual(GraphicsQuality.LowTier, GraphicsQuality.Tier);
            Assert.AreEqual(0.65f, low.renderScale, 1e-4f);
            Assert.AreEqual(25f, low.shadowDistance, 1e-3f);
            Assert.That(low.shadowCascadeCount, Is.InRange(1, 2));
            Assert.AreEqual(1024, low.mainLightShadowmapResolution);
            Assert.That(low.msaaSampleCount, Is.LessThanOrEqualTo(2));
            Assert.That(GraphicsQuality.AnisoOf(GraphicsQuality.LowTier), Is.InRange(1, 2));
            Assert.IsFalse(GraphicsQuality.CurbMicroDetail, "Low turns off near curb micro-detail");
            var curb = Object.FindFirstObjectByType<CurbDetail>();
            Assert.IsNotNull(curb);
            Assert.IsFalse(curb.enabled, "Low disables the curb detail drawer");

            gq.Apply(GraphicsQuality.Ultra);
            var ultra = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            Assert.AreEqual(1f, ultra.renderScale, 1e-4f);
            Assert.AreEqual(4096, ultra.mainLightShadowmapResolution);
            Assert.AreEqual(4, ultra.shadowCascadeCount);
        }

        [UnityTest]
        public IEnumerator CurbDetailSharesBatchesAndStopsAtFortyFiveMeters()
        {
            MuggerOpening.AutoStart = false;
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null; yield return null;

            var curb = Object.FindFirstObjectByType<CurbDetail>();
            Assert.IsNotNull(curb, "curb detail drawer");
            Assert.AreEqual(3, curb.batches.Length, "three shared curb detail batches");
            Assert.IsFalse(curb.batches.Any(b => b.name != null && System.Text.RegularExpressions.Regex.IsMatch(b.name, @"@\d")),
                "no batch is split by a baked placement scale");
            foreach (var b in curb.batches)
            {
                Assert.AreEqual(CurbDetail.Reach, b.cullDistance, 1e-3f, b.name + " culls at 45 m");
                Assert.IsFalse(b.castShadows, b.name + " does not add a shadow pass");
                Assert.Greater(b.matrices.Length, 100, b.name + " copies");
                Assert.Greater(b.matrices.Select(m => $"{m.lossyScale.x:0.00},{m.lossyScale.z:0.00}").Distinct().Count(), 8,
                    b.name + " copies carry their own scale on the instance matrix");
            }
            int draws = curb.batches.Sum(b => b.materials.Length);
            Assert.LessOrEqual(draws, 3, "curb detail stays inside a 3 draw budget");
            Assert.LessOrEqual(curb.batches.Length, 3, "curb detail stays inside a 3 batch budget");

            var player = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(player, "player");
            var eye = player.transform.position + Vector3.up * 1.6f;
            int near = curb.CountWithin(eye);
            Assert.Greater(near, 0, "some curb detail sits inside 45 m of the player");
            int far = curb.CountWithin(eye + Vector3.up * 400f);
            Assert.AreEqual(0, far, "nothing is kept past 45 m");
            foreach (var b in curb.batches)
                foreach (var m in b.matrices)
                {
                    float d = Vector3.Distance(eye + Vector3.up * 400f, m.MultiplyPoint3x4(b.center));
                    Assert.Greater(d, CurbDetail.Reach, "the far probe is outside the 45 m keep");
                }

            var props = Object.FindFirstObjectByType<PropInstancer>();
            Assert.IsNotNull(props);
            int propDraws = props.batches.Sum(b => b.materials.Length * (b.lod1 ? 2 : 1));
            Debug.Log($"[GraphicsPhase3Tests] curb batches {curb.batches.Length}, curb draws {draws}, near copies {near}, prop batches {props.batches.Length}, prop max draws {propDraws}");
            Assert.Less(props.batches.Length, 200, "Phase 1 shared prop batches stay bounded");
            Assert.Less(propDraws, 700, "Phase 1 prop draw budget stays bounded");
        }
    }
}
