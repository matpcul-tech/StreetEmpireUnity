// Low, High and Ultra presets, anisotropic filtering, and the Ultra governor hold.
using NUnit.Framework;
using StreetEmpire.EditorTools;
using StreetEmpire.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Tests
{
    public class GraphicsTierTests
    {
        [Test]
        public void EnsureBuildsLowHighAndUltraPresets()
        {
            GraphicsSetup.Ensure();
            var ultra = GraphicsSetup.Ultra;
            var high = GraphicsSetup.High;
            var low = GraphicsSetup.Low;
            Assert.IsNotNull(ultra, "Ultra asset");
            Assert.IsNotNull(high, "High asset");
            Assert.IsNotNull(low, "Low asset");

            Assert.AreEqual(1f, ultra.renderScale, 1e-4f, "Ultra stays at 1.0 render scale");
            Assert.AreEqual(120f, ultra.shadowDistance, 1e-3f, "Ultra shadow reach");
            Assert.AreEqual(4, ultra.shadowCascadeCount, "Ultra 4 cascades");
            Assert.AreEqual(4096, ultra.mainLightShadowmapResolution, "Ultra 4096 shadow map");
            Assert.AreEqual(4, ultra.msaaSampleCount, "Ultra 4x MSAA");
            Assert.AreEqual(6, ultra.maxAdditionalLightsCount, "Ultra lamp lights");

            Assert.AreEqual(0.7f, high.renderScale, 1e-4f, "High stays at 70% render scale");
            Assert.AreEqual(40f, high.shadowDistance, 1e-3f, "High shadow reach");
            Assert.AreEqual(2, high.shadowCascadeCount, "High 2 cascades");
            Assert.AreEqual(2048, high.mainLightShadowmapResolution, "High 2048 shadow map");
            Assert.AreEqual(4, high.msaaSampleCount, "High 4x MSAA");
            Assert.AreEqual(3, high.maxAdditionalLightsCount, "High lamp lights");

            Assert.AreEqual(0.65f, low.renderScale, 1e-4f, "Low about 0.65 render scale");
            Assert.AreEqual(25f, low.shadowDistance, 1e-3f, "Low shadow reach about 25 m");
            Assert.That(low.shadowCascadeCount, Is.InRange(1, 2), "Low 1-2 cascades");
            Assert.AreEqual(1024, low.mainLightShadowmapResolution, "Low 1024 shadow map");
            Assert.That(low.msaaSampleCount, Is.LessThanOrEqualTo(2), "Low 2x or off MSAA");
            Assert.That(low.maxAdditionalLightsCount, Is.InRange(1, 2), "Low 1-2 additional lights");
        }

        [Test]
        public void AnisotropicFilteringIsEnabledAndNearMapsImportAtEight()
        {
            GraphicsSetup.Ensure();
            Assert.AreEqual(AnisotropicFiltering.Enable, QualitySettings.anisotropicFiltering);
            Assert.AreEqual(8, GraphicsQuality.AnisoOf(GraphicsQuality.Ultra));
            Assert.AreEqual(4, GraphicsQuality.AnisoOf(GraphicsQuality.High));
            Assert.That(GraphicsQuality.AnisoOf(GraphicsQuality.LowTier), Is.InRange(1, 2));

            var road = AssetImporter.GetAtPath("Assets/Art/Textures/Ground/worn_asphalt_basecolor.jpg") as TextureImporter;
            var walk = AssetImporter.GetAtPath("Assets/Art/Textures/Ground/concrete_pavement_basecolor.jpg") as TextureImporter;
            var car = AssetImporter.GetAtPath("Assets/Art/Textures/Cars/V2/sedan_body.jpg") as TextureImporter;
            Assert.IsNotNull(road, "road texture");
            Assert.IsNotNull(walk, "sidewalk texture");
            Assert.IsNotNull(car, "car texture");
            Assert.GreaterOrEqual(road.anisoLevel, 8, "road anisotropic");
            Assert.GreaterOrEqual(walk.anisoLevel, 8, "sidewalk anisotropic");
            Assert.GreaterOrEqual(car.anisoLevel, 8, "car anisotropic");
        }

        [Test]
        public void UltraGovernorHoldsFullScaleOnHealthyFrames()
        {
            Assert.AreEqual(1f, GraphicsQuality.Next(1f, 55f, 0, false), 1e-4f);
            Assert.AreEqual(1f, GraphicsQuality.Next(1f, 50f, 4, false), 1e-4f);
            Assert.Less(GraphicsQuality.Next(1f, 40f, 0, false), 1f, "sustained pressure can still step down");
            Assert.AreEqual(GraphicsQuality.Ultra, GraphicsQuality.ClampTier(99), "unknown prefs stay Ultra");
            Assert.AreEqual(GraphicsQuality.High, GraphicsQuality.NextTier(GraphicsQuality.Ultra));
            Assert.AreEqual(GraphicsQuality.LowTier, GraphicsQuality.NextTier(GraphicsQuality.High));
            Assert.AreEqual(GraphicsQuality.Ultra, GraphicsQuality.NextTier(GraphicsQuality.LowTier));
            Assert.AreEqual("GFX LOW", GraphicsQuality.LabelOf(GraphicsQuality.LowTier));
            Assert.AreEqual("GFX HIGH", GraphicsQuality.LabelOf(GraphicsQuality.High));
            Assert.AreEqual("GFX ULTRA", GraphicsQuality.LabelOf(GraphicsQuality.Ultra));
            Assert.AreEqual(1.3f, GraphicsQuality.LodReach(GraphicsQuality.Ultra), 1e-4f);
            Assert.AreEqual(0.8f, GraphicsQuality.LodReach(GraphicsQuality.High), 1e-4f);
            Assert.AreEqual(0.65f, GraphicsQuality.LodReach(GraphicsQuality.LowTier), 1e-4f);
        }

        [Test]
        public void CurbDetailReachIsFortyFiveMeters()
        {
            Assert.AreEqual(45f, StreetEmpire.City.CurbDetail.Reach);
            Assert.IsTrue(StreetEmpire.City.CurbDetail.Keep(45f));
            Assert.IsFalse(StreetEmpire.City.CurbDetail.Keep(45.01f));
            Assert.IsFalse(StreetEmpire.City.CurbDetail.Keep(80f));
        }
    }
}
