// Phase 1 checks that do not need a scene: the character shader stays batchable, the face bias stays
// inside its clamp, and the derived crew maps stay at 1024.
using System.IO;
using NUnit.Framework;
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
            StringAssert.Contains("LightMode\" = \"DepthNormals\"", src);
            Assert.AreEqual(1, Count(src, "LightMode\" = \"UniversalForward\""), "one forward pass");
            StringAssert.DoesNotContain("multi_compile_instancing", src);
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
