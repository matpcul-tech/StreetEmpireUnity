// Occlusion bake constants: mobile cell settings, buildings marked without static batching.
using NUnit.Framework;
using StreetEmpire.EditorTools;
using UnityEditor;

namespace StreetEmpire.Tests
{
    public class OcclusionSetupTests
    {
        [Test]
        public void BuildingFlagsAreOccluderAndOccludeeWithoutBatching()
        {
            var flags = SceneBuilder.BuildingOcclusionFlags;
            Assert.AreEqual(StaticEditorFlags.OccluderStatic, flags & StaticEditorFlags.OccluderStatic);
            Assert.AreEqual(StaticEditorFlags.OccludeeStatic, flags & StaticEditorFlags.OccludeeStatic);
            Assert.AreEqual(0, (int)(flags & StaticEditorFlags.BatchingStatic), "buildings stay off static batching");
        }

        [Test]
        public void BakeSettingsStayInAMobileRange()
        {
            Assert.That(SceneBuilder.OcclusionSmallestOccluder, Is.InRange(2f, 5f), "houses still occlude, bake stays cheap");
            Assert.That(SceneBuilder.OcclusionSmallestHole, Is.InRange(0.5f, 2f), "street gaps stay open, window holes can close");
            Assert.AreEqual(100f, SceneBuilder.OcclusionBackfaceThreshold, "keep every cell so street views are not dropped");
            StringAssert.Contains("Eastside", SceneBuilder.OcclusionDataPath);
        }
    }
}
