// The detective's trousers were tied to both legs and stretched like a web when she ran (phone, build 5d41976).
using System.Linq;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class LegFixTests
    {
        [TestCase("Cops", "det-f-1")]
        [TestCase("Peds", "worker-vendor-f-1")]
        public void EachLegHasItsOwnCloth(string dir, string body)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Models/Characters/{dir}/{body}.fbx"); Assert.IsNotNull(fbx, body);
            var skin = fbx.GetComponentInChildren<SkinnedMeshRenderer>(); var bones = skin.bones.Select(b => b.name).ToArray(); float cut = LegFix.Cut[body];
            var mesh = LegFix.Split(skin.sharedMesh, bones, cut, out int dropped, out int closed);
            Assert.Greater(dropped, 5, "faces ran across the middle"); Assert.Greater(closed, 5, "and the inside of the legs is closed"); Assert.AreEqual(skin.sharedMesh.vertexCount, skin.sharedMesh.boneWeights.Length, "the file itself is untouched");
            Assert.IsTrue(LegFix.Sides(skin.sharedMesh, bones, out var h, out var left)); var w = mesh.boneWeights; int mixed = 0;
            for (int i = 0; i < h.Length; i++)
            {
                if (h[i] > cut - 0.045f) continue; string other = left[i] ? "Right" : "Left";
                foreach (var (b, a) in new[] { (w[i].boneIndex0, w[i].weight0), (w[i].boneIndex1, w[i].weight1), (w[i].boneIndex2, w[i].weight2), (w[i].boneIndex3, w[i].weight3) }) if (a > 0.01f && bones[b].Contains(other) && (bones[b].Contains("Leg") || bones[b].Contains("Foot") || bones[b].Contains("Toe"))) { mixed++; break; }
            }
            Assert.AreEqual(0, mixed, "no cloth belongs to the other leg");
            var t = mesh.triangles; int across = 0; for (int i = 0; i < t.Length; i += 3) if (t[i] < h.Length && t[i + 1] < h.Length && t[i + 2] < h.Length && Mathf.Max(h[t[i]], h[t[i + 1]], h[t[i + 2]]) < cut - 0.045f && (left[t[i]] != left[t[i + 1]] || left[t[i]] != left[t[i + 2]])) across++;
            Assert.AreEqual(0, across, "no face runs from one leg to the other");
        }
    }
}
