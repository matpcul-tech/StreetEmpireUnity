// The repair motion is an imported Humanoid clip, authored on the mechanic rig outside the game.
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class RepairClipTests
    {
        const string RepairFbx = "Assets/Art/Animations/repair-loop.fbx";

        [Test]
        public void RepairClipIsAnImportedLoop()
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(RepairFbx).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.name.Contains("Repair"));
            Assert.IsNotNull(clip, "Repair_Loop imported from " + RepairFbx);
            Assert.IsFalse(clip.legacy, "humanoid clip, not a legacy pose");
            Assert.Greater(clip.length, 0.5f, "the stroke has time to repeat");
            Assert.IsTrue(clip.isLooping, "the wrench stroke loops");
        }
    }
}
