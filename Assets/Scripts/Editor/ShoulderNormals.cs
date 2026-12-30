// The bodies with hang shapes (ShoulderCorrective) got the shape of a hanging shoulder but not its light: the normals
// were still the ones of the folded T-pose shoulder, turned with the arm, so faces of the cap were lit as if they
// looked at the ground and read as dark rips in the sleeve (phone, build 2f947fe). On import the arms are hung, the
// normals of that surface are worked out, and what they need on top of the T-pose ones goes into the same shapes.
using System.Collections.Generic;
using System.Linq;
using StreetEmpire.Game;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public class ShoulderNormals : AssetPostprocessor
    {
        /// <summary>How the arm hangs when standing (see ArmRest), degrees.</summary>
        const float Out = 11f, Behind = 3f;
        /// <summary>Full inside the first, nothing past the second, in lengths of the upper arm from the shoulder joint.</summary>
        const float Near = 0.65f, Far = 1.05f;

        public override uint GetVersion() => 1;

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.Contains("/Characters/")) return;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Bake(skin);
        }

        /// <summary>True when the shapes were there to fill.</summary>
        public static bool Bake(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh; if (mesh == null) return false;
            int[] shape = { mesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape), mesh.GetBlendShapeIndex(ShoulderCorrective.RightShape) };
            if (shape[0] < 0 || shape[1] < 0) return false;
            var bones = skin.bones; var bind = mesh.bindposes;
            int Bone(string name) => System.Array.FindIndex(bones, b => b != null && b.name.EndsWith(name));
            Vector3 At(int b) => bind[b].inverse.GetColumn(3);
            int hips = Bone(":Hips"), head = Bone(":Head"); int[] arm = { Bone(":LeftArm"), Bone(":RightArm") }, fore = { Bone(":LeftForeArm"), Bone(":RightForeArm") };
            if (hips < 0 || head < 0 || arm.Concat(fore).Any(b => b < 0)) return false;

            // each arm turned down about its shoulder joint, in the mesh's own space
            Vector3 up = (At(head) - At(hips)).normalized, right = Vector3.ProjectOnPlane(At(arm[1]) - At(arm[0]), up).normalized, ahead = Vector3.Cross(right, up);
            var turn = new Matrix4x4[2]; var under = new bool[2][]; var reach = new float[2];
            for (int s = 0; s < 2; s++)
            {
                Vector3 joint = At(arm[s]), along = At(fore[s]) - joint, side = s == 0 ? -right : right; reach[s] = along.magnitude;
                var want = (-up + side * Mathf.Tan(Out * Mathf.Deg2Rad) - ahead * Mathf.Tan(Behind * Mathf.Deg2Rad)).normalized;
                turn[s] = Matrix4x4.Translate(joint) * Matrix4x4.Rotate(Quaternion.FromToRotation(along.normalized, want)) * Matrix4x4.Translate(-joint);
                under[s] = bones.Select(b => b != null && b.IsChildOf(bones[arm[s]])).ToArray();
            }

            int n = mesh.vertexCount; var v = mesh.vertices; var normal = mesh.normals; var weights = mesh.boneWeights;
            var dv = new Vector3[2][]; var dn = new Vector3[2][]; var dt = new Vector3[2][];
            for (int s = 0; s < 2; s++) { dv[s] = new Vector3[n]; dn[s] = new Vector3[n]; dt[s] = new Vector3[n]; mesh.GetBlendShapeFrameVertices(shape[s], 0, dv[s], dn[s], dt[s]); }
            var skinned = new Matrix4x4[n]; var hung = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var w = weights[i]; float l = 0f, r = 0f, all = 0f;
                foreach (var (b, a) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) })
                { if (a <= 0f) continue; all += a; if (under[0][b]) l += a; else if (under[1][b]) r += a; }
                if (all > 0f) { l /= all; r /= all; }
                var m = new Matrix4x4(); for (int e = 0; e < 16; e++) m[e] = turn[0][e] * l + turn[1][e] * r + Matrix4x4.identity[e] * (1f - l - r);
                skinned[i] = m; hung[i] = m.MultiplyPoint3x4(v[i] + dv[0][i] + dv[1][i]);
            }

            // smooth over every corner that shares a place in the T-pose, whatever its texture seam
            var place = new Dictionary<(int, int, int), int>(); var at = new int[n]; float grid = 2e4f / reach[0];
            for (int i = 0; i < n; i++) { var key = (Mathf.RoundToInt(v[i].x * grid), Mathf.RoundToInt(v[i].y * grid), Mathf.RoundToInt(v[i].z * grid)); if (!place.TryGetValue(key, out at[i])) place[key] = at[i] = place.Count; }
            var sum = new Vector3[place.Count];
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tri = mesh.GetTriangles(sub);
                for (int t = 0; t < tri.Length; t += 3) { var f = Vector3.Cross(hung[tri[t + 1]] - hung[tri[t]], hung[tri[t + 2]] - hung[tri[t]]); for (int c = 0; c < 3; c++) sum[at[tri[t + c]]] += f; }
            }

            for (int i = 0; i < n; i++)
            {
                int s = Vector3.Dot(v[i] - At(hips), right) < 0f ? 0 : 1;
                float far = Vector3.Distance(hung[i], At(arm[s])) / reach[s], m = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(Near, Far, far));
                if (m <= 0f || sum[at[i]].sqrMagnitude < 1e-20f) continue;
                var want = skinned[i].inverse.MultiplyVector(sum[at[i]].normalized).normalized;   // the skin turns it back
                dn[1 - s][i] = Vector3.Lerp(dn[1 - s][i], Vector3.zero, m); dn[s][i] = Vector3.Lerp(dn[s][i], want - normal[i], m);
            }

            // shapes can only be written afresh, in the order they came
            var keep = Enumerable.Range(0, mesh.blendShapeCount).Select(k =>
            {
                int s = System.Array.IndexOf(shape, k); if (s >= 0) return (mesh.GetBlendShapeName(k), dv[s], dn[s], dt[s]);
                var a = new Vector3[n]; var b = new Vector3[n]; var c = new Vector3[n]; mesh.GetBlendShapeFrameVertices(k, 0, a, b, c); return (mesh.GetBlendShapeName(k), a, b, c);
            }).ToArray();
            mesh.ClearBlendShapes(); foreach (var (name, a, b, c) in keep) mesh.AddBlendShapeFrame(name, 100f, a, b, c);
            return true;
        }
    }
}
