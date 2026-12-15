// Every body the shift menu can offer has a compressed portrait sprite.
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.EditorTools;
using StreetEmpire.Sim.Jobs;
using UnityEditor;

namespace StreetEmpire.Tests
{
    public class RolePortraitTests
    {
        [Test]
        public void EveryPickableCharacterHasAPortrait()
        {
            var table = RolePortraitBuilder.Ensure();
            int count = 0;
            var roles = new[]
            {
                ShiftIds.Crew, ShiftIds.Swat, ShiftIds.Investigator, ShiftIds.BusDriver,
                ShiftIds.CabDriver, ShiftIds.Ems, ShiftIds.Mechanic,
            };
            for (int r = 0; r < roles.Length; r++)
            {
                var bodies = RoleLineup.Bodies(roles[r]);
                for (int i = 0; i < bodies.Length; i++)
                {
                    count++;
                    string slug = bodies[i];
                    string path = RolePortraitTable.PathFor(slug);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    Assert.IsNotNull(importer, slug);
                    Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, slug);
                    Assert.IsFalse(importer.mipmapEnabled, slug);
                    Assert.AreEqual(1024, importer.maxTextureSize, slug);
                    var android = importer.GetPlatformTextureSettings("Android");
                    Assert.IsTrue(android.overridden, slug);
                    Assert.AreEqual(1024, android.maxTextureSize, slug);
                    Assert.AreEqual(TextureImporterFormat.ASTC_4x4, android.format, slug);
                    Assert.IsNotNull(table.Face(slug), slug);
                }
            }
            Assert.GreaterOrEqual(count, 13);
        }
    }
}
