// The ambulance in Matthew's pictures (Dec 29): his side wall laid over real cabinets and a real bench, so they stand out from
// the wall, his front wall at the end, and a floor of the same sheet (tools/ambulance_plate.py). They carry their own light. Live
// in it: the medic, the patient, what he works with, the monitor, and the drip.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        // the wall, the cabinets' doors, the bench's front, the two ends; the cabinets' underside, the bench's top, the ceiling
        const float RigWall = 1.55f, RigCabinet = 1.2f, RigBench = 1.1f, RigFront = 2.22f, RigBack = -3.02f, RigUnder = 1.1f, RigSeat = 0.56f, RigTall = 2.08f, RigLens = 800f;
        static readonly Vector3 RigSideEye = new Vector3(-2.07f, 0.9f, -0.4f), RigFrontEye = new Vector3(0.39f, 1.05f, -2.57f);
        static Texture2D rigSide, rigFront, rigFloor; Transform drip; LineRenderer dripLine; bool rigPics;

        /// <summary>Have the pictures ready before the patient is in.</summary>
        public static void WarmRig() { PropModel.Warm("stretcher"); PropModel.WarmKit(false); Plate(ref rigSide, "plate-rig-side"); Plate(ref rigFront, "plate-rig-front"); if (Plate(ref rigFloor, "plate-rig-floor") != null) rigFloor.wrapMode = TextureWrapMode.Mirror; }

        /// <summary>The inside of it from his pictures. False when they are not there (the plain one stands in).</summary>
        bool BuildRigPlates()
        {
            WarmRig(); if (rigSide == null || rigFront == null || rigFloor == null) return false;
            plated = rigPics = true; set.position += Vector3.right * 2000f;
            var side = Picture("rig side", rigSide, 1.12f); var front = Picture("rig front", rigFront, 1.12f); var floor = Picture("rig floor", rigFloor, 1.05f);
            Vector2 Side(Vector3 p) { var d = p - RigSideEye; float z = Mathf.Max(0.05f, d.x); return new Vector2((640f - RigLens * d.z / z) / 1280f, 1f - (345f - RigLens * d.y / z) / 720f); }
            // past the cabinets on the left, which are cut away for the camera, the front wall goes on plain
            Vector2 Front(Vector3 p) { var d = p - RigFrontEye; float z = Mathf.Max(0.05f, d.z); return new Vector2(Mathf.Max(506f, 630f + RigLens * d.x / z) / 1280f, 1f - (330f - RigLens * d.y / z) / 720f); }
            Vector3 Y = Vector3.up, Z = Vector3.forward, X = Vector3.right; var l = Z * (RigFront - RigBack);
            Bent("Rig wall", new Vector3(RigWall, RigSeat - 0.1f, RigBack), l, Y * (RigUnder - RigSeat + 0.2f), Side, side);
            Bent("Cabinets", new Vector3(RigCabinet, RigUnder, RigBack), l, Y * (RigTall - RigUnder), Side, side); Bent("Cabinets under", new Vector3(RigCabinet, RigUnder, RigBack), l, X * (RigWall - RigCabinet), Side, side);
            Bent("Bench front", new Vector3(RigBench, 0f, RigBack), l, Y * RigSeat, Side, side); Bent("Bench top", new Vector3(RigBench, RigSeat, RigBack), l, X * (RigWall - RigBench), Side, side);
            Bent("Rig front", new Vector3(-2.4f, 0f, RigFront), X * (RigWall + 2.4f), Y * RigTall, Front, front);
            Bent("Rig floor", new Vector3(-3f, 0f, RigBack), l, X * (RigWall + 3f), p => new Vector2(p.x, p.z) * (300f / 512f), floor);
            Shape(PrimitiveType.Quad, "Rig ceiling", set, new Vector3(-0.7f, RigTall, (RigFront + RigBack) * 0.5f), new Vector3(4.6f, RigFront - RigBack, 1f), Glow("rig ceiling", new Color(0.4f, 0.39f, 0.375f)), Quaternion.Euler(-90f, 0f, 0f)).GetComponent<MeshRenderer>().renderingLayerMask = 2u;

            // the long lights overhead: even, a little cool, with a soft shadow straight down
            var key = new GameObject("Rig light").AddComponent<Light>(); key.transform.SetParent(set, false); key.transform.localRotation = Quaternion.LookRotation(new Vector3(0.3f, -1f, 0.12f));
            key.type = LightType.Directional; key.color = new Color(0.96f, 0.98f, 1f); key.intensity = 0.95f; key.shadows = LightShadows.Soft; key.shadowStrength = 0.6f;
            key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 1.4f; key.shadowNormalBias = 1.8f;
            Spot(new Vector3(-1.6f, 1.9f, -0.6f), new Color(0.95f, 0.98f, 1f), 3.2f).range = 5f; Spot(new Vector3(0.7f, 1.95f, 1.2f), new Color(0.95f, 0.98f, 1f), 2.2f).range = 4f;
            Grade(set, made);
            return true;
        }

        /// <summary>A wall with a picture bent over it: a fine grid, each point asked where it is in the picture.</summary>
        void Bent(string name, Vector3 at, Vector3 along, Vector3 up, System.Func<Vector3, Vector2> to, Material m)
        {
            const int n = 30; var v = new Vector3[(n + 1) * (n + 1)]; var uv = new Vector2[v.Length]; var tri = new int[n * n * 6];
            for (int j = 0, k = 0; j <= n; j++) for (int i = 0; i <= n; i++, k++) { v[k] = at + along * ((float)i / n) + up * ((float)j / n); uv[k] = to(v[k]); }
            for (int j = 0, k = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i; tri[k++] = a; tri[k++] = a + n + 1; tri[k++] = a + 1; tri[k++] = a + 1; tri[k++] = a + n + 1; tri[k++] = a + n + 2; }
            Shown(name, set, v, uv, tri, m);
        }

        /// <summary>What hangs and moves: the monitor on the front wall, a drip from the ceiling, the dark under the cot and him.</summary>
        void FitRig(float bx)
        {
            monitor.localPosition = new Vector3(-0.72f, 1.36f, RigFront - 0.24f); monitor.localRotation = Quaternion.Euler(0f, 30f, 0f);
            var steel = M("steel", 0.4f, 0.42f, 0.45f, 0.6f); Box("Monitor arm", set, new Vector3(-0.68f, 1.36f, RigFront - 0.09f), new Vector3(0.07f, 0.07f, 0.2f), steel);
            drip = new GameObject("Drip").transform; drip.SetParent(set, false); drip.localPosition = new Vector3(bx - 0.12f, RigTall, 1.12f);
            dripEnd = new Vector3(0.018f, -0.52f, 0f); if (Thing("drip", drip) == null) { dripEnd = new Vector3(0f, -0.46f, 0f);
            Can("Drip hook", drip, new Vector3(0f, -0.09f, 0f), 0.008f, 0.18f, steel);
            Box("Drip bag", drip, new Vector3(0f, -0.29f, 0f), new Vector3(0.12f, 0.21f, 0.035f), M("drip", 0.78f, 0.84f, 0.88f, 0.85f)); Box("Drip label", drip, new Vector3(0f, -0.27f, -0.019f), new Vector3(0.075f, 0.09f, 0.002f), M("white", 0.9f, 0.9f, 0.9f, 0.1f));
            Can("Drip chamber", drip, new Vector3(0f, -0.43f, 0f), 0.02f, 0.06f, M("drip", 0.78f, 0.84f, 0.88f, 0.85f)); }
            dripLine = Line("Drip line", set, new Color(0.42f, 0.47f, 0.5f), 0.006f); dripLine.positionCount = 14;
            ChopRoom.Shade(ref streetSoft, made, set, new Vector3(bx + 0.06f, 0f, 0.05f), new Vector2(1.15f, 2.6f), 0.62f); ChopRoom.Shade(ref streetSoft, made, Me.Root, Vector3.zero, new Vector2(0.9f, 0.9f), 0.6f);
        }

        /// <summary>The bag swings a little on its hook, and the line runs down to his arm.</summary>
        void SwayRig()
        {
            drip.localRotation = Quaternion.Euler(2.2f * Mathf.Sin(age * 1.9f), 12f, 2.8f * Mathf.Sin(age * 1.5f + 1f)); var him = Others[0];
            var from = set.InverseTransformPoint(drip.TransformPoint(dripEnd)); var to = new Vector3(him.At.x - 0.25f, Bed + 0.17f + him.At.y, 0.16f);
            for (int i = 0; i < dripLine.positionCount; i++) { float t = i / (dripLine.positionCount - 1f); dripLine.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.down * 0.16f * Mathf.Sin(t * Mathf.PI)); }
        }

        void RigAir()
        {
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.46f, 0.49f); RenderSettings.ambientEquatorColor = new Color(0.36f, 0.37f, 0.385f); RenderSettings.ambientGroundColor = new Color(0.2f, 0.205f, 0.22f); RenderSettings.reflectionIntensity = 0.3f;
        }
    }
}
