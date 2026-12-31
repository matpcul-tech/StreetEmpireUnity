// The breach in Matthew's pictures (Dec 29): his hallway thrown onto a hall of the right size, the end wall with its door
// square on, and the apartment behind it (tools/breach_plate.py). They carry their own light. Live in it: the team, the
// charge, the door, the splinters and the smoke, and who is in there.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        // the hall: half its width, its height, the end wall; and the picture's eye, lens and middle. The hall in the picture is
        // longer than ours, so ours is its near end, where the picture is sharpest.
        const float HallHalf = 1.27f, HallTall = 2.85f, HallEnd = 1.7f, HallLens = 850f, LeafHalf = 0.49f, LeafTall = 2.12f;
        static readonly Vector3 HallEye = new Vector3(0f, 1.14f, -6.3f); static readonly Vector2 HallMid = new Vector2(651f, 338f);
        // the room past the door
        const float DenLeft = -2.12f, DenRight = 2.2f, DenTall = 2.7f, DenFar = 5.6f, DenLens = 800f;
        static readonly Vector3 DenEye = new Vector3(0f, 1.17f, -0.8f); static readonly Vector2 DenMid = new Vector2(655f, 304f);
        static Texture2D breachHall, breachRoom, breachEnd, breachSide; Transform[] splinters; Vector3[] splinterGo; float nextSmoke;

        /// <summary>Have the pictures ready before the team is at the door.</summary>
        public static void WarmBreach() { PropModel.WarmKit(false); Plate(ref breachHall, "plate-breach-hall"); Plate(ref breachRoom, "plate-breach-room"); Plate(ref breachEnd, "plate-breach-end"); Plate(ref breachSide, "plate-breach-side"); }

        /// <summary>One wall with a picture thrown on it from the spot it was taken.</summary>
        void Thrown(string name, Transform parent, Vector3 at, Vector3 along, Vector3 up, Vector3 eye, float lens, Vector2 mid, Material m)
        {
            const int n = 40; var v = new Vector3[(n + 1) * (n + 1)]; var uv = new Vector2[v.Length]; var tri = new int[n * n * 6];
            for (int j = 0, k = 0; j <= n; j++) for (int i = 0; i <= n; i++, k++)
            {
                v[k] = at + along * ((float)i / n) + up * ((float)j / n); var d = v[k] - eye; float z = Mathf.Max(0.05f, d.z);
                uv[k] = new Vector2((mid.x + lens * d.x / z) / 1280f, 1f - (mid.y - lens * d.y / z) / 720f);
            }
            for (int j = 0, k = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i; tri[k++] = a; tri[k++] = a + n + 1; tri[k++] = a + 1; tri[k++] = a + 1; tri[k++] = a + n + 1; tri[k++] = a + n + 2; }
            Shown(name, parent, v, uv, tri, m);
        }

        /// <summary>A flat piece of the end wall's picture, from (x0, y0) to (x1, y1) in metres from the middle of its foot.</summary>
        Transform EndPiece(string name, Transform parent, float x0, float y0, float x1, float y1, Vector3 shift, Material m)
        {
            Vector2 Uv(float x, float y) => new Vector2(x / (HallHalf * 2f) + 0.5f, y / HallTall);
            return Shown(name, parent, new[] { new Vector3(x0, y0, 0f) + shift, new Vector3(x1, y0, 0f) + shift, new Vector3(x0, y1, 0f) + shift, new Vector3(x1, y1, 0f) + shift }, new[] { Uv(x0, y0), Uv(x1, y0), Uv(x0, y1), Uv(x1, y1) }, new[] { 0, 2, 1, 1, 2, 3 }, m);
        }

        Transform Shown(string name, Transform parent, Vector3[] v, Vector2[] uv, int[] tri, Material m)
        {
            var mesh = new Mesh { name = "Plate " + name, vertices = v, uv = uv, triangles = tri }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.renderingLayerMask = 2u;   // lit already
            return go.transform;
        }

        Material Picture(string name, Texture2D tex, float gain)
        {
            var m = new Material(Lit()) { name = "Stage " + name }; made.Add(m); m.SetColor("_BaseColor", Color.black); m.SetFloat("_Smoothness", 0f); m.SetFloat("_Metallic", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", Color.white * gain); return m;
        }

        /// <summary>The hall, the door and the room from his pictures. False when they are not there (the plain hall stands in).</summary>
        bool BuildBreachPlates()
        {
            WarmBreach(); if (breachHall == null || breachRoom == null || breachEnd == null || breachSide == null) return false;
            plated = true; set.position += Vector3.right * 2000f;
            var hall = Picture("breach hall", breachHall, 1.35f); var end = Picture("breach end", breachEnd, 1.35f); var den = Picture("breach room", breachRoom, 1.7f);
            Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward; const float z0 = -3f; float l = HallEnd - z0, w = HallHalf * 2f; var o = new Vector3(-HallHalf, 0f, z0);
            Thrown("Hall floor", set, o, X * w, Z * l, HallEye + Z * 3f, HallLens, HallMid, hall);   // from closer: its near tiles are the sharp ones, and they are the ones in the shot
            Thrown("Hall ceiling", set, o + Y * HallTall, X * w, Z * l, HallEye, HallLens, HallMid, hall);
            var side = Picture("breach side", breachSide, 1.35f);
            foreach (float s in new[] { -1f, 1f })
            {
                var a = new Vector3(s * HallHalf, 0f, z0); float v0 = s < 0f ? 0.501f : 0.001f, v1 = v0 + 0.498f;
                Shown(s < 0f ? "Hall left" : "Hall right", set, new[] { a, a + Z * l, a + Y * HallTall, a + Z * l + Y * HallTall }, new[] { new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), new Vector2(1f, v1) }, new[] { 0, 2, 1, 1, 2, 3 }, side);
            }
            // the end wall round the opening, and the door with its own piece of the picture on it
            var foot = new Vector3(0f, 0f, HallEnd); EndPiece("End left", set, -HallHalf, 0f, -LeafHalf, HallTall, foot, end); EndPiece("End right", set, LeafHalf, 0f, HallHalf, HallTall, foot, end); EndPiece("End over", set, -LeafHalf, LeafTall, LeafHalf, HallTall, foot, end);
            var jamb = M("jamb", 0.05f, 0.075f, 0.06f, 0.25f); foreach (float s in new[] { -1f, 1f }) Box("Jamb", set, new Vector3(s * (LeafHalf + 0.03f), LeafTall * 0.5f, HallEnd + 0.09f), new Vector3(0.06f, LeafTall, 0.16f), jamb);
            Box("Head jamb", set, new Vector3(0f, LeafTall + 0.03f, HallEnd + 0.09f), new Vector3(LeafHalf * 2f + 0.12f, 0.06f, 0.16f), jamb);
            door = new GameObject("Door").transform; door.SetParent(set, false); door.localPosition = new Vector3(0f, 1.05f, HallEnd - 0.02f);
            Box("Door slab", door, new Vector3(0f, 0.01f, 0.045f), new Vector3(LeafHalf * 2f - 0.01f, LeafTall - 0.02f, 0.05f), jamb); EndPiece("Door face", door, -LeafHalf, 0f, LeafHalf, LeafTall, new Vector3(0f, -1.05f, 0.018f), end);

            far = new GameObject("Room").transform; far.SetParent(set, false);
            float dz = HallEnd + 0.17f, dl = DenFar - dz, dw = DenRight - DenLeft; var d0 = new Vector3(DenLeft, 0f, dz);
            Thrown("Room floor", far, d0, X * dw, Z * dl, DenEye, DenLens, DenMid, den); Thrown("Room ceiling", far, d0 + Y * DenTall, X * dw, Z * dl, DenEye, DenLens, DenMid, den);
            Thrown("Room left", far, d0, Z * dl, Y * DenTall, DenEye, DenLens, DenMid, den); Thrown("Room right", far, d0 + X * dw, Z * dl, Y * DenTall, DenEye, DenLens, DenMid, den);
            Thrown("Room back", far, new Vector3(DenLeft, 0f, DenFar), X * dw, Y * DenTall, DenEye, DenLens, DenMid, den);
            // the lamp by the couch and the window's blue, on whoever stands in there
            beyond = Spot(new Vector3(-1f, 1.25f, 4.7f), new Color(1f, 0.72f, 0.4f), 7f); beyond.enabled = false; beyond.range = 6f;
            var blue2 = Spot(new Vector3(1.3f, 1.7f, 4.8f), new Color(0.25f, 0.5f, 1f), 4f); blue2.transform.SetParent(far, false); var face = Spot(new Vector3(0f, 1.9f, 2.2f), new Color(1f, 0.82f, 0.6f), 2.6f); face.transform.SetParent(far, false); face.range = 3.5f;

            // the bulb over the team, the one before it, and the lamp's shadows
            var key = new GameObject("Hall light").AddComponent<Light>(); key.transform.SetParent(set, false); key.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.14f, -1f, 0.22f));
            key.type = LightType.Directional; key.color = new Color(1f, 0.82f, 0.58f); key.intensity = 0.95f; key.shadows = LightShadows.Soft; key.shadowStrength = 0.9f;
            key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 1.4f; key.shadowNormalBias = 1.8f;
            Spot(new Vector3(0f, 2.45f, 0f), new Color(1f, 0.8f, 0.55f), 3.4f).range = 5f; Spot(new Vector3(0.5f, 1.9f, -2f), new Color(1f, 0.84f, 0.64f), 2.6f).range = 5f;

            // what the blast leaves in the air: splinters of the door
            splinters = new Transform[14]; splinterGo = new Vector3[14];
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.4f; splinters[i] = Box("Splinter", set, Vector3.zero, new Vector3(0.02f + 0.012f * (i % 3), 0.012f, 0.1f + 0.05f * (i % 4)), i % 3 == 0 ? M("raw wood", 0.42f, 0.29f, 0.17f, 0.05f) : jamb); splinters[i].gameObject.SetActive(false);
                splinterGo[i] = new Vector3(Mathf.Sin(a) * 1.1f, 1.2f + 0.9f * Mathf.Abs(Mathf.Cos(a * 1.7f)), -1.4f - 0.5f * (i % 4));
            }
            nextSmoke = 0f; Grade(set, made);
            return true;
        }

        /// <summary>Over the team's shoulders at the door, creeping in; once it has gone, low and straight at the opening.</summary>
        void BreachCamera(bool boom)
        {
            float k = Mathf.SmoothStep(0f, 1f, boom ? blown / 2.5f : age / 7f);
            if (boom) Look(Vector3.Lerp(new Vector3(0.5f, 1.55f, -1.95f), new Vector3(0.42f, 1.5f, -1.6f), k), new Vector3(-0.02f, 1.2f, 2.2f), 48f);
            else Look(Vector3.Lerp(new Vector3(0.88f, 1.72f, -1.75f), new Vector3(0.8f, 1.66f, -1.4f), k), new Vector3(-0.18f, 1.18f, 1.2f), 50f);
        }

        void BreachShade(StageActor who) => ChopRoom.Shade(ref streetSoft, made, who.Root, Vector3.zero, new Vector2(0.95f, 0.95f), 0.75f);

        /// <summary>After it goes: splinters out into the hall and down, smoke rolling out of the opening and thinning. b is the time since.</summary>
        void BreachDust(float b)
        {
            for (int i = 0; i < splinters.Length; i++)
            {
                float land = (splinterGo[i].y + Mathf.Sqrt(splinterGo[i].y * splinterGo[i].y + 19.6f * (0.7f + 0.1f * (i % 8)))) / 9.8f, t = Mathf.Min(b, land);
                splinters[i].gameObject.SetActive(true); splinters[i].localPosition = new Vector3(-0.35f + 0.1f * (i % 8), Mathf.Max(0.012f, 0.7f + 0.1f * (i % 8) + splinterGo[i].y * t - 4.9f * t * t), HallEnd - 0.1f) + new Vector3(splinterGo[i].x, 0f, splinterGo[i].z) * t * 0.75f;
                splinters[i].localRotation = b < land ? Quaternion.Euler(t * 700f + i * 40f, i * 73f, t * 400f) : Quaternion.Euler(0f, i * 73f, 0f);
            }
            if (b > 2.4f || b < nextSmoke) return;
            nextSmoke = b + Mathf.Lerp(0.035f, 0.2f, b / 2.4f); float g = 0.55f, k = 1f - b / 2.4f;
            CombatFx.Steam(set.TransformPoint(new Vector3(Mathf.Sin(b * 31f) * 0.45f, 0.35f + 0.8f * Mathf.Repeat(b * 5.3f, 1f), HallEnd + 0.1f)), new Color(g, g * 0.95f, g * 0.88f, 0.5f * k));
        }
    }
}
