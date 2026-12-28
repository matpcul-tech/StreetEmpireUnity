// Vehicle glass and lamps, cleaned at scene build so every current car and every new Meshy GLB
// shades as whole panes and lamp faces. Meshy windows arrive as slightly bent triangle sheets with
// split vertices; MeshMerge then used to save the combined car with Low mesh compression, which
// quantized those positions and normals. Adjacent triangles of one pane then sat at different
// depths and the window (and the tail lamp) showed its triangles. Buildings already save
// uncompressed for the same reason (SceneBuilder.Compress, v75i).
using System.Collections.Generic;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class VehicleMeshFix
    {
        public const float Weld = 0.0004f;
        public const float GlassLift = 0.006f;

        public static bool IsPane(Material m)
        {
            if (m == null || m.name == null) return false;
            string n = m.name.ToLowerInvariant();
            return n.Contains("glass") || n.Contains("lights") || n.EndsWith("_light") || n.Contains("marking");
        }

        /// <summary>Fix glass and lamp submeshes on an imported car. Does not touch the body or wheels.</summary>
        public static void Apply(GameObject model)
        {
            if (model == null) return;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var rend = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || rend == null) continue;
                var mesh = Object.Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name;
                bool any = false;
                var mats = rend.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    // markings (stripes, lettering, bezels) are panes for the far car only: their flat faces keep their own shading
                    if (!IsPane(mats[s]) || mats[s].name.ToLowerInvariant().Contains("marking")) continue;
                    SmoothSubmesh(mesh, s, mats[s].name.ToLowerInvariant().Contains("glass"));
                    any = true;
                }
                if (any) mf.sharedMesh = mesh;
                else Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>LOD1 keeps the near glass, lamp and marking meshes. The simplifier tears panes and can collapse
        /// a lamp to a single triangle (tow-truck lights: 5 tris to 1) or chew a painted stripe.</summary>
        public static void KeepNearPanes(GameObject far, GameObject near)
        {
            if (far == null || near == null) return;
            var nearPanes = new Dictionary<string, Mesh>();
            foreach (var mf in near.GetComponentsInChildren<MeshFilter>(true))
            {
                var rend = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || rend == null) continue;
                if (!HasPane(rend)) continue;
                nearPanes[Key(mf)] = mf.sharedMesh;
            }
            foreach (var mf in far.GetComponentsInChildren<MeshFilter>(true))
            {
                var rend = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || rend == null || !HasPane(rend)) continue;
                if (nearPanes.TryGetValue(Key(mf), out var src) && src != null)
                    mf.sharedMesh = src;
            }
        }

        static bool HasPane(MeshRenderer rend)
        {
            foreach (var m in rend.sharedMaterials) if (IsPane(m)) return true;
            return false;
        }

        static string Key(MeshFilter mf) => mf.gameObject.name + "/" + mf.sharedMesh.subMeshCount;

        /// <summary>Weld a pane, rebuild smooth normals, and lift glass off the body so the triangles do not z-fight. Corners that
        /// meet at one point but read different colors stay apart: they used to take the first one's color, which could even be the
        /// body's, and black and red ran across the lamps (phone, build 9d02170: "head and tail lights look busted").</summary>
        public static void SmoothSubmesh(Mesh mesh, int sub, bool liftGlass)
        {
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uv = mesh.uv;
            var tris = mesh.GetTriangles(sub);
            if (tris.Length < 3) return;
            var map = new Dictionary<(long, int, int), int>();
            var place = new Dictionary<long, int>();   // the shading is shared by everything at a point, whatever its color
            var at = new List<int>();
            var remap = new int[verts.Length];
            var nv = new List<Vector3>();
            var nn = new List<Vector3>();
            var nu = new List<Vector2>();
            foreach (int i in new HashSet<int>(tris))
            {
                long spot = Pack(verts[i]);
                var c = uv != null && uv.Length == verts.Length ? uv[i] : Vector2.zero;
                var key = (spot, Mathf.RoundToInt(c.x * 4096f), Mathf.RoundToInt(c.y * 4096f));
                if (!map.TryGetValue(key, out int id))
                {
                    id = nv.Count; map[key] = id;
                    if (!place.TryGetValue(spot, out int p)) place[spot] = p = place.Count;
                    at.Add(p);
                    nv.Add(verts[i]);
                    nn.Add(norms != null && norms.Length == verts.Length ? norms[i] : Vector3.up);
                    nu.Add(uv != null && uv.Length == verts.Length ? uv[i] : Vector2.zero);
                }
                remap[i] = id;
            }
            var acc = new Vector3[place.Count];
            var nt = new int[tris.Length];
            for (int i = 0; i < tris.Length; i++) nt[i] = remap[tris[i]];
            for (int i = 0; i < nt.Length; i += 3)
            {
                var a = nv[nt[i]]; var b = nv[nt[i + 1]]; var c = nv[nt[i + 2]];
                var fn = Vector3.Cross(b - a, c - a);
                acc[at[nt[i]]] += fn; acc[at[nt[i + 1]]] += fn; acc[at[nt[i + 2]]] += fn;
            }
            for (int i = 0; i < nv.Count; i++)
            {
                if (acc[at[i]].sqrMagnitude > 1e-10f) nn[i] = acc[at[i]].normalized;
                if (liftGlass) nv[i] += nn[i] * GlassLift;
            }
            // write back: keep unused body verts, replace pane verts through the submesh
            var outV = new List<Vector3>(verts);
            var outN = norms != null && norms.Length == verts.Length ? new List<Vector3>(norms) : new List<Vector3>(new Vector3[verts.Length]);
            var outU = uv != null && uv.Length == verts.Length ? new List<Vector2>(uv) : new List<Vector2>(new Vector2[verts.Length]);
            var used = new Dictionary<int, int>();
            for (int i = 0; i < nt.Length; i++)
            {
                int src = nt[i];
                if (!used.TryGetValue(src, out int dst))
                {
                    dst = outV.Count; used[src] = dst;
                    outV.Add(nv[src]); outN.Add(nn[src]); outU.Add(nu[src]);
                }
                tris[i] = dst;
            }
            mesh.SetVertices(outV); mesh.SetNormals(outN); mesh.SetUVs(0, outU);
            mesh.SetTriangles(tris, sub, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }

        static long Pack(Vector3 p)
        {
            int x = Mathf.RoundToInt(p.x / Weld);
            int y = Mathf.RoundToInt(p.y / Weld);
            int z = Mathf.RoundToInt(p.z / Weld);
            return ((long)(x & 0x1FFFFF)) | ((long)(y & 0x1FFFFF) << 21) | ((long)(z & 0x1FFFFF) << 42);
        }
    }
}
