// Phase 1 checks that do not need a scene: the character shader stays batchable, the face bias stays
// inside its clamp, and the derived crew maps stay at 1024.
using System.IO;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.UI;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class CharacterLookTests
    {
        [Test]
        public void CharacterShaderIsOneBatchablePass()
        {
            string path = Path.Combine(Application.dataPath, "Shaders/CharacterCloth.shader");
            Assert.IsTrue(File.Exists(path), path);
            string src = File.ReadAllText(path);
            StringAssert.Contains("Shader \"StreetEmpire/Character\"", src);
            StringAssert.Contains("CBUFFER_START(UnityPerMaterial)", src);
            StringAssert.Contains("_SE_NeonColor", src);
            StringAssert.Contains("_SE_LampColor", src);
            StringAssert.Contains("_SE_RimColor", src);
            StringAssert.Contains("#pragma multi_compile _ _LIGHT_LAYERS", src);
            StringAssert.Contains("IsMatchingLightLayer", src);
            StringAssert.Contains("#pragma multi_compile _ _CLUSTER_LIGHT_LOOP", src, "Forward+ hands out its lights by cluster");
            StringAssert.Contains("LIGHT_LOOP_BEGIN", src);
            StringAssert.Contains("URP_FP_DIRECTIONAL_LIGHTS_COUNT", src);
            StringAssert.Contains("LightMode\" = \"DepthNormals\"", src);
            Assert.AreEqual(1, Count(src, "LightMode\" = \"UniversalForward\""), "one forward pass");
            StringAssert.DoesNotContain("multi_compile_instancing", src);
        }

        [Test]
        public void CoolRimIsANarrowSkyCatch()
        {
            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Shaders/CharacterCloth.shader"));
            StringAssert.Contains("pow(saturate(1.0 - dot(n, viewDir)), 7.0)", src);
            StringAssert.Contains("pow(saturate(n.y * 0.5 + 0.5), 2.0)", src);
            StringAssert.Contains("lerp(0.35, 1.0, saturate(albedoLuma * 2.0))", src);
            StringAssert.DoesNotContain("pow(saturate(1.0 - dot(n, viewDir)), 3.0)", src);
            StringAssert.DoesNotContain("_SE_RimColor.a * night", src);
        }

        [Test]
        public void DuskRimStaysBelowNightAndDoesNotSpike()
        {
            Assert.AreEqual(0.08f, CharacterNight.RimStrength, 1e-4f);
            Assert.AreEqual(0.42f, CharacterNight.Rim.r, 1e-4f);
            Assert.AreEqual(0.60f, CharacterNight.Rim.g, 1e-4f);
            Assert.AreEqual(0.98f, CharacterNight.Rim.b, 1e-4f);
            Assert.AreEqual(0.50f, CharacterNight.LampStrength, 1e-4f, "warm lamp bounce still fills the body");
            Assert.AreEqual(0.70f, CharacterNight.NeonStrength, 1e-4f, "storefront bounce still fills the body");

            Assert.AreEqual(0f, CharacterNight.RimRamp(14f), 1e-4f, "no cool rim by day");
            Assert.AreEqual(0f, CharacterNight.RimRamp(18.67f), 1e-4f, "sunset does not turn the cool rim on");
            Assert.AreEqual(0f, CharacterNight.RimRamp(CharacterNight.RimDuskStart), 1e-4f);
            Assert.AreEqual(1f, CharacterNight.RimRamp(CharacterNight.RimDuskEnd), 1e-4f);
            Assert.AreEqual(1f, CharacterNight.RimRamp(22f), 1e-4f, "full night keeps the whisper, not a second strength");
            Assert.AreEqual(1f, CharacterNight.RimRamp(4f), 1e-4f);
            Assert.AreEqual(0f, CharacterNight.RimRamp(CharacterNight.RimDawnEnd), 1e-4f);

            float duskRamp = CharacterNight.RimRamp(20.4f);
            float smooth = DayCycle.Smooth(CharacterNight.RimDuskStart, CharacterNight.RimDuskEnd, 20.4f);
            Assert.AreEqual(smooth * smooth, duskRamp, 1e-4f, "20:24 is the delayed dusk curve, not DayCycle.Night");
            Assert.Greater(duskRamp, 0.45f);
            Assert.Less(duskRamp, 0.70f, "20:24 stays twilight, not a full night rim");
            Assert.Less(duskRamp, CharacterNight.RimRamp(22f));

            float prev = 0f;
            for (float h = 19f; h <= 21.001f; h += 0.2f)
            {
                float r = CharacterNight.RimRamp(h);
                Assert.GreaterOrEqual(r, prev - 1e-4f, $"rim ramp fell at {h}");
                Assert.Less(r - prev, 0.30f, $"rim ramp spikes at {h}");
                prev = r;
            }

            float dusk = CharacterNight.RimLevel(20.4f);
            float night = CharacterNight.RimLevel(22f);
            Assert.AreEqual(CharacterNight.RimStrength * duskRamp, dusk, 1e-4f);
            Assert.AreEqual(CharacterNight.RimStrength, night, 1e-4f);
            Assert.Greater(dusk, 0.02f, "twilight still separates the silhouette a little");
            Assert.Less(dusk, 0.06f, "20:24 does not glare");
            Assert.Less(night, 0.12f, "full night is a whisper, under the old 0.40 outline");
            Assert.Less(dusk, night);
        }

        [Test]
        public void FaceBiasStaysInsideAHalfMip()
        {
            Assert.AreEqual(0f, GraphicsQuality.CharMipBias(1f), 1e-4f);
            Assert.AreEqual(-0.55f, GraphicsQuality.CharMipBias(GraphicsQuality.Floor), 1e-3f);
            Assert.Greater(GraphicsQuality.CharMipBias(0.9f), -0.55f);
            Assert.Less(GraphicsQuality.CharMipBias(0.9f), 0f);
        }

        [Test]
        public void DerivedCrewMapsStayAt1024()
        {
            string dir = Path.Combine(Application.dataPath, "Art/Textures/Characters");
            string[] names =
            {
                "blues-m-3_basecolor.jpg", "blues-f-2_basecolor.jpg", "golds-m-3_basecolor.jpg", "golds-f-2_basecolor.jpg",
                "orange-m-2_basecolor.jpg", "orange-m-3_basecolor.jpg", "orange-f-1_basecolor.jpg",
            };
            foreach (var name in names)
            {
                string path = Path.Combine(dir, name);
                Assert.IsTrue(File.Exists(path), name);
                var (w, h) = JpegSize(File.ReadAllBytes(path));
                Assert.AreEqual(1024, w, name);
                Assert.AreEqual(1024, h, name);
            }
        }

        static int Count(string src, string needle)
        {
            int n = 0, i = 0;
            while ((i = src.IndexOf(needle, i, System.StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }

        static (int w, int h) JpegSize(byte[] b)
        {
            for (int i = 0; i < b.Length - 9; i++)
            {
                if (b[i] != 0xFF) continue;
                if (b[i + 1] != 0xC0 && b[i + 1] != 0xC2) continue;
                int h = (b[i + 5] << 8) | b[i + 6];
                int w = (b[i + 7] << 8) | b[i + 8];
                return (w, h);
            }
            return (0, 0);
        }
    }
}
