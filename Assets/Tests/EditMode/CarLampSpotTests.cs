// The lamp glows sit on the body: a ray from ahead and from behind at each spot meets the mesh where the table says.
using System.Linq;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class CarLampSpotTests
    {
        [Test]
        public void EveryLampIsOnItsOwnCar()
        {
            var off = new System.Collections.Generic.List<string>(); int seen = 0;
            foreach (var kind in CarLampSpots.CarKinds.Where(k => System.Array.IndexOf(VehicleBuilder.V2Kinds, k) >= 0))
            {
                CarLampSpots.TryGetCar(kind, out var s);
                var car = VehicleBuilder.ParkedCar(kind); seen++;
                try
                {
                    var tris = car.GetComponentsInChildren<MeshFilter>().SelectMany(f => { var v = f.sharedMesh.vertices; var t = f.sharedMesh.triangles; var m = f.transform.localToWorldMatrix; return Enumerable.Range(0, t.Length / 3).Select(i => (m.MultiplyPoint3x4(v[t[i * 3]]), m.MultiplyPoint3x4(v[t[i * 3 + 1]]), m.MultiplyPoint3x4(v[t[i * 3 + 2]]))); }).ToArray();
                    foreach (var (name, x, y, z, front) in new[] { ("head", s.x, s.headY, s.headZ, true), ("tail", s.tailX, s.tailY, s.tailZ, false) })
                        foreach (float side in new[] { x, -x })
                        {
                            float at = Surface(tris, side, y, front);
                            if (float.IsNaN(at) || Mathf.Abs(at - z) > 0.2f) off.Add($"{kind} {name} at x {side:0.00}: the table says {z:0.00}, the body is at {at:0.00}");
                        }
                }
                finally { Object.DestroyImmediate(car); }
            }
            Assert.Greater(seen, 20);
            Assert.IsEmpty(off, string.Join("\n", off));
        }

        /// <summary>The first surface met along z at this x and y, from ahead or from behind.</summary>
        static float Surface((Vector3 a, Vector3 b, Vector3 c)[] tris, float x, float y, bool front)
        {
            float best = float.NaN;
            foreach (var (a, b, c) in tris)
            {
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / d, v = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / d;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                float z = u * a.z + v * b.z + (1f - u - v) * c.z;
                if (float.IsNaN(best) || (front ? z > best : z < best)) best = z;
            }
            return best;
        }
    }
}
