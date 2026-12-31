// The chop shop as Matthew pictured it (Dec 28): his two pictures of one garage, taken from its two ends, unwrapped into a
// whole room (tools/shop_plate.py, plate-shop.bytes), so the camera can go round the car with him. The room carries its own
// light, already in the pictures. Live in it: the car, the mechanic, the lamps over them, the sparks and the roll door.
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class ChopRoom
    {
        const float PlateHeight = 4.1f, PlateGain = 1.6f;
        // the roll door in the door wall's picture: its left and right edges and its top, 0 to 1
        const float DoorLeft = 0.29f, DoorRight = 0.9f, DoorTop = 0.8f;
        static Texture2D plateShop;
        /// <summary>The shop stands in his pictures.</summary>
        public bool Plated { get; private set; }

        /// <summary>Have the pictures ready before the car is in the door.</summary>
        public static void Warm() { JobStage.Plate(ref plateShop, "plate-shop"); MotorModel.Warm(); CabinKit.Warm(); PropModel.WarmKit(true); }

        /// <summary>A flat piece of wall showing part of the atlas: cell in atlas pixels from the top left (x, y, w, h), and the share of it to show.</summary>
        void Pane(string name, Transform parent, Vector3 at, Vector3 along, Vector3 up, Rect cell, Rect part, Material m)
        {
            Vector2 Uv(float u, float v)
            {
                u = Mathf.Lerp(part.xMin, part.xMax, u); v = Mathf.Lerp(part.yMin, part.yMax, v);
                return new Vector2((cell.x + Mathf.Clamp(u * cell.width, 2f, cell.width - 2f)) / 2048f, 1f - (cell.y + Mathf.Clamp((1f - v) * cell.height, 2f, cell.height - 2f)) / 2048f);
            }
            var mesh = new Mesh { name = "Shop plate " + name, vertices = new[] { at, at + along, at + up, at + along + up }, uv = new[] { Uv(0f, 0f), Uv(1f, 0f), Uv(0f, 1f), Uv(1f, 1f) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.renderingLayerMask = 2u;   // the lamps here light the first layer: the picture is lit already
        }

        /// <summary>The shop from his pictures. False when they are not there (the plain shop stands in).</summary>
        bool BuildPlateShop()
        {
            var tex = JobStage.Plate(ref plateShop, "plate-shop"); if (tex == null) return false;
            Plated = true;
            // out from under the town, so the lamp's shadows are only of what is in here
            transform.position += Vector3.right * 2000f;
            halfZ = Mathf.Max(4f, (front - back) * 0.5f + 1.65f);
            float w = halfX * 2f, d = halfZ * 2f, h = PlateHeight; var all = new Rect(0f, 0f, 1f, 1f);
            var pic = Mat("plate", Color.black, 0f, 0f, null, default, Color.white * PlateGain); pic.SetTexture("_EmissionMap", tex); pic.SetFloat("_Cull", 0f);
            Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward, o = new Vector3(-halfX, 0f, -halfZ);
            Pane("Bench wall", transform, o, Z * d, Y * h, new Rect(0f, 0f, 1024f, 512f), all, pic);
            Pane("Shelf wall", transform, new Vector3(halfX, 0f, halfZ), -Z * d, Y * h, new Rect(1024f, 0f, 1024f, 512f), all, pic);
            Pane("Plain wall", transform, new Vector3(-halfX, 0f, halfZ), X * w, Y * h, new Rect(1024f, 512f, 1024f, 512f), all, pic);
            Pane("Floor", transform, o, X * w, Z * d, new Rect(0f, 1024f, 1024f, 1024f), all, pic);
            Pane("Ceiling", transform, o + Y * h, X * w, Z * d, new Rect(1024f, 1024f, 1024f, 1024f), all, pic);
            // the door wall in three pieces round the opening, and the door itself, which slides up behind it
            var dw = new Rect(0f, 512f, 1024f, 512f); doorHeight = DoorTop * h;
            Pane("Door wall left", transform, o, X * (w * DoorLeft), Y * h, dw, new Rect(0f, 0f, DoorLeft, 1f), pic);
            Pane("Door wall right", transform, o + X * (w * DoorRight), X * (w * (1f - DoorRight)), Y * h, dw, new Rect(DoorRight, 0f, 1f - DoorRight, 1f), pic);
            Pane("Lintel", transform, o + X * (w * DoorLeft) + Y * doorHeight, X * (w * (DoorRight - DoorLeft)), Y * (h - doorHeight), dw, new Rect(DoorLeft, DoorTop, DoorRight - DoorLeft, 1f - DoorTop), pic);
            door = new GameObject("Roll door").transform; door.SetParent(transform, false);
            Pane("Slats", door, new Vector3(-halfX + w * DoorLeft, -doorHeight * 0.5f, -0.06f), X * (w * (DoorRight - DoorLeft)), Y * doorHeight, dw, new Rect(DoorLeft, 0f, DoorRight - DoorLeft, DoorTop), pic);
            // the night past the door, closed on every side so no sky shows round its frame
            var night = Mat("night", Color.black, 0f, 0f, null, default, new Color(0.002f, 0.006f, 0.014f)); float aw = w + 6f, back0 = -halfZ - 0.3f;
            foreach (var t in new[] {
                Box("Alley", transform, new Vector3(0f, h * 0.5f, back0 - 6f), new Vector3(aw, h + 6f, 0.1f), night), Box("Alley floor", transform, new Vector3(0f, -0.07f, back0 - 2.85f), new Vector3(aw, 0.1f, 6.4f), night),
                Box("Alley top", transform, new Vector3(0f, h * 2f, back0 - 2.85f), new Vector3(aw, 0.1f, 6.4f), night),
                Box("Alley side", transform, new Vector3(-aw * 0.5f, h, back0 - 2.85f), new Vector3(0.1f, h * 2f + 1f, 6.4f), night), Box("Alley side", transform, new Vector3(aw * 0.5f, h, back0 - 2.85f), new Vector3(0.1f, h * 2f + 1f, 6.4f), night) })
                t.GetComponent<MeshRenderer>().renderingLayerMask = 2u;

            // the lamps: one over each side of the car, where he works
            var dark = Mat("dark", new Color(0.05f, 0.05f, 0.055f), 0.3f); var bulb = Mat("bulb", Color.white, 0.1f, 0f, null, default, new Color(6f, 4.4f, 2.6f));
            foreach (float s in new[] { -1f, 1f })
            {
                var at = new Vector3(s * (a + 0.95f), 2.95f, 0.25f);
                foreach (var part in new[] { Can("Lamp cord", transform, new Vector3(at.x, (at.y + h) * 0.5f + 0.1f, at.z), 0.014f, h - at.y, dark), Can("Lamp neck", transform, at + Y * 0.1f, 0.1f, 0.12f, dark), Can("Lamp shade", transform, at, 0.5f, 0.06f, dark) })
                    part.GetComponent<MeshRenderer>().renderingLayerMask = 2u;   // dark against its own light
                Shape(PrimitiveType.Sphere, "Bulb", transform, at - Y * 0.05f, Vector3.one * 0.1f, bulb);
                PlateLight(at - Y * 0.25f, new Color(1f, 0.76f, 0.48f), 7f, 6.5f);
            }
            PlateLight(new Vector3(0.9f, 0.45f, -halfZ + 0.5f), new Color(0.25f, 0.5f, 1f), 3f, 4.5f);
            var key = new GameObject("Shop key").AddComponent<Light>(); key.transform.SetParent(transform, false); key.transform.localRotation = Quaternion.LookRotation(new Vector3(0.12f, -1f, 0.18f));
            key.type = LightType.Directional; key.color = new Color(1f, 0.8f, 0.56f); key.intensity = 1.1f; key.shadows = LightShadows.Soft; key.shadowStrength = 0.9f;
            key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 1.4f; key.shadowNormalBias = 1.8f;
            Shade(new Vector2(a * 2f + 1.3f, front - back + 1.2f), 0.9f, transform, Vector3.zero);
            JobStage.Grade(transform, made);
            return true;
        }

        void PlateLight(Vector3 at, Color c, float power, float range)
        {
            var l = new GameObject("Shop light").AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.localPosition = at;
            l.type = LightType.Point; l.color = c; l.intensity = power; l.range = range; l.shadows = LightShadows.None;
        }

        Texture2D softDark;
        void Shade(Vector2 size, float strength, Transform parent, Vector3 at) => Shade(ref softDark, made, parent, at, size, strength);

        /// <summary>The dark a thing throws on a floor that is only a picture. The scene that asks keeps the soft spot and what is made.</summary>
        internal static void Shade(ref Texture2D soft, System.Collections.Generic.List<Object> made, Transform parent, Vector3 at, Vector2 size, float strength)
        {
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return;
            if (soft == null)
            {
                const int n = 64; var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / n * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / n * 2f - 1f);
                    float k = Mathf.SmoothStep(0f, 1f, (1f - dx) / 0.5f) * Mathf.SmoothStep(0f, 1f, (1f - dy) / 0.4f);
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(k * 255f));
                }
                soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Shop shade", wrapMode = TextureWrapMode.Clamp }; soft.SetPixels32(px); soft.Apply(); made.Add(soft);
            }
            var m = new Material(fx.particleMat) { name = "Shop shade" }; made.Add(m); m.SetTexture("_BaseMap", soft); m.SetColor("_BaseColor", new Color(0f, 0f, 0f, strength)); m.renderQueue = 2990;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Shade"; var col = go.GetComponent<Collider>(); if (col != null) { col.enabled = false; Destroy(col); }
            var t = go.transform; t.SetParent(parent, false); t.localPosition = at + Vector3.up * 0.012f; t.localRotation = Quaternion.Euler(90f, 0f, 0f); t.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>What the lamps throw shadows from, once the car and the man are in.</summary>
        void PlateShadows()
        {
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.TwoSided;
            foreach (var m in twoSided.Values) if (m != null) m.SetShaderPassEnabled("ShadowCaster", true);
            Shade(new Vector2(0.95f, 0.95f), 0.75f, man, Vector3.zero);
        }
    }
}
