// The repair clips are humanoid muscle curves written by RepairClipAuthor, not a pose in LateUpdate.
using NUnit.Framework;
using StreetEmpire.EditorTools;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class RepairClipTests
    {
        [Test]
        public void RepairClipsLoopAndTheStrokeIsLarge()
        {
            Assert.IsTrue(RepairClipAuthor.Ensure(), "clips written: " + RepairClipAuthor.LastError);
            var low = AssetDatabase.LoadAssetAtPath<AnimationClip>(RepairClipAuthor.LowAsset);
            var high = AssetDatabase.LoadAssetAtPath<AnimationClip>(RepairClipAuthor.HighAsset);
            Assert.IsNotNull(low, "low stroke clip");
            Assert.IsNotNull(high, "high stroke clip");
            Assert.IsFalse(low.legacy, "humanoid clip, not a legacy pose");
            Assert.IsFalse(high.legacy);
            var lowSet = AnimationUtility.GetAnimationClipSettings(low);
            var highSet = AnimationUtility.GetAnimationClipSettings(high);
            Assert.IsTrue(lowSet.loopTime, "the low stroke loops");
            Assert.IsTrue(highSet.loopTime, "the high stroke loops");
            Assert.AreEqual(low.length, high.length, 0.02f, "the two strokes stay in time");
            Assert.Greater(low.length, 0.5f);
            Assert.Greater(RepairClipAuthor.MeasuredStroke, 0.28f, "the played hand travels");
            Assert.Greater(RepairClipAuthor.MeasuredRise, 0.06f, "the high pose is above the low one");
            Assert.Greater(RepairClipAuthor.MeasuredHipDrop, 0.14f, "the crouch drops his hips");
            Assert.Less(RepairClipAuthor.MeasuredHipDrop, 0.36f, "playback does not sink him");
            Assert.Less(RepairClipAuthor.MeasuredHandY, 1.0f, "the played hand is not overhead");
            Assert.Greater(RepairClipAuthor.MeasuredHandY, 0.25f, "the played hand is up off the ground");
            Assert.Greater(RepairClipAuthor.MeasuredHandZ, 0.1f, "the played hand is in front of him");
            float range = CurveRange(low, "Right Arm Front-Back");
            Assert.Greater(range, 0.35f, "the right arm curve actually moves, range " + range.ToString("F2"));
            Assert.Greater(CurveRange(low, "Right Forearm Stretch"), 0.2f, "the elbow opens and closes");
        }

        static float CurveRange(AnimationClip clip, string property)
        {
            EditorCurveBinding found = default;
            bool any = false;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.propertyName != property) continue;
                found = b; any = true; break;
            }
            Assert.IsTrue(any, "missing curve " + property);
            var curve = AnimationUtility.GetEditorCurve(clip, found);
            Assert.IsNotNull(curve);
            Assert.Greater(curve.length, 2);
            float mn = curve.keys[0].value, mx = mn;
            foreach (var k in curve.keys) { if (k.value < mn) mn = k.value; if (k.value > mx) mx = k.value; }
            Assert.AreEqual(curve.keys[0].value, curve.keys[curve.length - 1].value, 0.02f, property + " does not loop");
            return mx - mn;
        }
    }
}
