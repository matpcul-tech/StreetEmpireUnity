// What a car has inside, for every car (Matthew, Dec 29): seats, a back bench, the dash, the wheel, door cards, a console, the
// carpet and the lining, modelled by tools/cars/cabin_kit.py and read from Resources. Fit sets them in a car by the car's own
// measures (CarCut), so the van sits higher than the coupe and the pickup has no back bench.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Vehicles
{
    public static class CabinKit
    {
        static readonly Dictionary<string, Mesh> parts = new Dictionary<string, Mesh>(); static Material skin, plain, pane; static Texture2D color, bump;
        /// <summary>The one material of all of it.</summary>
        public static Material Skin => skin;

        /// <summary>Have it ready before a door opens. False when it is not in the build.</summary>
        public static bool Warm()
        {
            if (skin != null && parts.Count > 0) return true;
            var data = Resources.Load<TextAsset>("cabin-kit"); var lit = Shader.Find("Universal Render Pipeline/Lit"); if (data == null || lit == null) return false;
            var b = data.bytes; int count = BitConverter.ToInt32(b, 0), at = 4; parts.Clear();
            for (int p = 0; p < count; p++)
            {
                string name = System.Text.Encoding.ASCII.GetString(b, at, 16).TrimEnd('\0'); int n = BitConverter.ToInt32(b, at + 16), m = BitConverter.ToInt32(b, at + 20); at += 24;
                var f = new float[n * 8]; Buffer.BlockCopy(b, at, f, 0, f.Length * 4); at += f.Length * 4; var idx = new int[m]; Buffer.BlockCopy(b, at, idx, 0, m * 4); at += m * 4;
                var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n];
                for (int i = 0, k = 0; i < n; i++, k += 8) { v[i] = new Vector3(f[k], f[k + 1], f[k + 2]); nm[i] = new Vector3(f[k + 3], f[k + 4], f[k + 5]); uv[i] = new Vector2(f[k + 6], f[k + 7]); }
                var mesh = new Mesh { name = "Cabin " + name, vertices = v, normals = nm, uv = uv, triangles = idx }; mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(true); parts[name] = mesh;
            }
            color = Picture("cabin-kit-color", false); bump = Picture("cabin-kit-normal", true);
            skin = new Material(lit) { name = "Cabin" }; skin.SetTexture("_BaseMap", color); skin.SetColor("_BaseColor", Color.white); skin.SetFloat("_Smoothness", 0.3f); skin.SetFloat("_Metallic", 0f);
            if (bump != null) { skin.SetTexture("_BumpMap", bump); skin.SetFloat("_BumpScale", 1f); skin.EnableKeyword("_NORMALMAP"); }
            plain = new Material(lit) { name = "Cabin metal" }; plain.SetColor("_BaseColor", new Color(0.045f, 0.045f, 0.048f)); plain.SetFloat("_Smoothness", 0.25f);
            return true;
        }

        static Texture2D Picture(string name, bool linear)
        {
            var bytes = Resources.Load<TextAsset>(name); if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true, linear) { name = name, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            if (!t.LoadImage(bytes.bytes, false)) { UnityEngine.Object.Destroy(t); return null; }
            t.Apply(true, true); return t;
        }

        /// <summary>Tinted glass one can see through, on the material the sparks use (it is in every build).</summary>
        public static Material Pane(Material clear)
        {
            if (pane == null && clear != null) { pane = new Material(clear) { name = "Cabin glass", renderQueue = 3010 }; pane.SetTexture("_BaseMap", Texture2D.whiteTexture); pane.SetColor("_BaseColor", new Color(0.012f, 0.017f, 0.019f, 0.42f)); pane.SetFloat("_Cull", 0f); }
            return pane;
        }

        public static Transform Put(string part, Transform parent, Vector3 at, Vector3 size, Quaternion? turn = null)
        {
            if (!parts.TryGetValue(part, out var mesh)) return null;
            var go = new GameObject("Cabin " + part); go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localScale = size; go.transform.localRotation = turn ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = skin; r.shadowCastingMode = ShadowCastingMode.Off; return go.transform;
        }

        static void Metal(Transform parent, Vector3 at, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Cabin metal"; var c = go.GetComponent<Collider>(); if (c != null) { c.enabled = false; UnityEngine.Object.Destroy(c); }
            go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localScale = size; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = plain; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>The whole inside of a car, but for its front doors. Null when the kit is not there.</summary>
        public static Transform Fit(CarCut car, Transform parent)
        {
            if (!Warm()) return null;
            var root = new GameObject("Cabin").transform; root.SetParent(parent, false);
            float inner = car.Waist - 0.12f, floor = Mathf.Max(car.Sill + 0.03f, car.Belt - 0.76f), tall = car.GlassTop - floor, wide = inner / 0.70f, s = Mathf.Clamp(tall / 1.17f, 0.8f, 1.05f), sx = Mathf.Clamp(inner / 0.80f, 0.8f, 1.1f);
            float edge = Mathf.Min(car.DoorFront - 0.3f, car.GlassFront - 0.4f), hip = Mathf.Max(edge - 0.55f, Mathf.Min(Mathf.Max(car.CabBack, car.Back + 0.3f) + 0.46f, edge - 0.44f)), front = car.DoorFront + 0.01f, lap = floor + 0.02f, arch = car.WheelRear + 0.06f;
            foreach (float q in new[] { -1f, 1f }) Put("seat", root, new Vector3(q * inner * 0.48f, lap, hip), new Vector3(sx, s, s));
            // as many rows behind as it has room for, narrower between the back wheels
            float room = Mathf.Max(car.CabBack, car.Back + 0.3f), last = hip, row = hip - 0.92f;
            for (int i = 0; i < 5 && row - 0.36f > room; i++, row -= 0.95f) { Put("bench", root, new Vector3(0f, lap, row), new Vector3(inner / 0.71f * (row - 0.3f < arch ? 0.86f : 1f), s, s)); last = row; }
            float back = last - (last == hip ? 0.42f : 0.5f), end = Mathf.Min(hip - 0.3f, Mathf.Max(back, arch));
            Put("dash", root, new Vector3(0f, car.Belt - 0.015f, edge), new Vector3(wide, 1f, Mathf.Clamp((car.GlassFront - 0.05f - edge) / 0.54f, 0.5f, 1f))); Put("wheel", root, new Vector3(-0.35f * wide, car.Belt - 0.09f, edge - 0.15f), Vector3.one * Mathf.Min(1f, wide), Quaternion.Euler(22f, 0f, 0f));
            Put("console", root, new Vector3(0f, floor, edge - 0.42f), new Vector3(1f, Mathf.Min(1f, (car.Belt - floor) / 0.72f), 1f));
            Put("floor", root, new Vector3(0f, floor, (front + end) * 0.5f), new Vector3(wide, 1f, (front - end) * 0.5f));
            float r0 = car.RoofBack + 0.16f, r1 = car.RoofFront - 0.16f; if (r1 - r0 > 0.3f) Put("roof", root, new Vector3(0f, car.GlassTop + 0.005f, (r0 + r1) * 0.5f), new Vector3(car.Waist * 0.6f / 0.6f, 1f, (r1 - r0) * 0.5f));
            // the walls: before the feet, behind the last seat, and trim along the sides past the doors as far as the wheels
            float low = Mathf.Min(car.Belt, car.HoodLow) - 0.09f, shelf = car.Belt - 0.12f; Metal(root, new Vector3(0f, (floor + low) * 0.5f, front), new Vector3(inner * 2f - 0.06f, low - floor, 0.02f)); if (back > car.Back + 0.2f) Metal(root, new Vector3(0f, (floor + shelf) * 0.5f, back), new Vector3((back < arch ? 0.8f : 1f) * inner * 2f - 0.06f, shelf - floor, 0.02f));
            float len = car.DoorBack - end; if (len > 0.3f) foreach (float q in new[] { -1f, 1f }) Card(root, q, car, new Vector3(q * (car.Waist - 0.05f), 0f, (car.DoorBack + end) * 0.5f), len);
            return root;
        }

        /// <summary>The inside of one front door, in the door's own space; at is the middle of the door in the car.</summary>
        public static void Door(CarCut car, Transform door, Vector3 at, float side, float length)
        {
            if (!Warm()) return;
            var p = new Vector3(side * (car.Waist - 0.055f) - at.x, -at.y, 0f); Card(door, side, car, p, length * 0.96f);
            float y0 = car.Sill + 0.03f; Metal(door, p + new Vector3(side * 0.012f, (y0 + car.Belt) * 0.5f, 0f), new Vector3(0.024f, (car.Belt - y0) * 0.94f, length * 0.95f));
        }

        static void Card(Transform parent, float side, CarCut car, Vector3 at, float length)
        {
            float y0 = car.Sill + 0.03f, h = car.Belt - y0; Put("door", parent, at + Vector3.up * (y0 + h * 0.5f), new Vector3(side, h / 0.51f, length));
        }
    }
}
