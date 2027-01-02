// The interview room in Matthew's pictures (Dec 29): the wall with the cork board on the far wall, the one with the one-way mirror
// on the left, and a floor from both (tools/interview_plate.py took the lamp out of them: the game hangs its own over the table).
// Live in it: the two of them, the table and chairs, the lamp, and what is pinned on the board.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        // the room, and the pictures' camera: how far it stood from its wall and how high, its lens and the point it looks at
        const float TalkSide = 2.235f, TalkFar = 2.1f, TalkNear = -2.3f, TalkTall = 2.8f, TalkOff = 4.85f, TalkEye = 1.067f, TalkLens = 800f, TalkMid = 357f;
        static Texture2D talkBoard, talkMirror, talkFloor; Vector3 cardSize;

        /// <summary>Have the pictures ready before they sit down.</summary>
        public static void WarmInterview() { PropModel.Warm("table"); PropModel.Warm("chair"); PropModel.WarmKit(false); Plate(ref talkBoard, "plate-interview-board"); Plate(ref talkMirror, "plate-interview-mirror"); Plate(ref talkFloor, "plate-interview-floor"); }

        /// <summary>The room from his pictures. False when they are not there (the plain one stands in).</summary>
        bool BuildInterview()
        {
            WarmInterview(); if (talkBoard == null || talkMirror == null || talkFloor == null) return false;
            plated = true; set.position += Vector3.right * 2000f;
            var board = Picture("interview board", talkBoard, 1.4f); var mirror = Picture("interview mirror", talkMirror, 1.4f); var floor = Picture("interview floor", talkFloor, 1.3f);
            Vector2 At(float side, float y, float away) { away = Mathf.Max(0.4f, away); return new Vector2((640f + TalkLens * side / away) / 1280f, 1f - (TalkMid - TalkLens * (y - TalkEye) / away) / 720f); }
            Vector2 Board(Vector3 p) => At(p.x, p.y, p.z - (TalkFar - TalkOff)); Vector2 Mirror(Vector3 p) => At(p.z - (TalkFar + TalkNear) * 0.5f, p.y, TalkOff - TalkSide - p.x);
            Vector3 X = Vector3.right * TalkSide * 2f, Y = Vector3.up * TalkTall, Z = Vector3.forward * (TalkFar - TalkNear); var corner = new Vector3(-TalkSide, 0f, TalkNear);
            Bent("Far wall", corner + Z, X, Y, Board, board); Bent("Right wall", corner + X, Z, Y, Board, board); Bent("Left wall", corner, Z, Y, Mirror, mirror); Bent("Ceiling", corner + Y, Z, X, Board, board);
            Bent("Floor", corner, Z, X, p => new Vector2((p.x + 2.3f) / 4.6f, (p.z - TalkNear) / (TalkFar - TalkNear)), floor);

            // the table and the chairs: bare steel, scuffed dull
            var steel = M("table steel", 0.2f, 0.205f, 0.21f, 0.5f); var dark = M("dark", 0.05f, 0.05f, 0.06f, 0.3f); var chair = M("chair steel", 0.13f, 0.13f, 0.14f, 0.45f);
            if (PropModel.Place("table", set, Vector3.zero) == null)
            {
                Solid(Box("Table", set, new Vector3(0f, 0.75f, 0f), new Vector3(1.5f, 0.03f, 0.8f), steel)); Solid(Box("Table skirt", set, new Vector3(0f, 0.705f, 0f), new Vector3(1.4f, 0.06f, 0.7f), chair));
                foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -0.32f, 0.32f }) Solid(Box("Table leg", set, new Vector3(s * 0.67f, 0.36f, z), new Vector3(0.045f, 0.72f, 0.045f), chair));
                Solid(Can("Cuff bar", set, new Vector3(0f, 0.8f, 0.2f), 0.018f, 0.36f, chair, Quaternion.Euler(0f, 0f, 90f))); foreach (float s in new[] { -1f, 1f }) Box("Cuff bar foot", set, new Vector3(s * 0.18f, 0.782f, 0.2f), new Vector3(0.03f, 0.04f, 0.03f), chair);
            }
            if (PropModel.Place("chair", set, new Vector3(0f, 0f, 0.9f)) == null) Chair(new Vector3(0f, 0f, 0.86f), -1f, chair);
            if (PropModel.Place("chair", set, new Vector3(0.62f, 0f, -0.95f), 172f) == null) Chair(new Vector3(0.62f, 0f, -0.95f), 1f, chair);
            if (Thing("casefile", set, new Vector3(-0.3f, 0.768f, -0.1f), Quaternion.Euler(0f, 9f, 0f)) == null) { Solid(Box("Case file", set, new Vector3(-0.3f, 0.772f, -0.1f), new Vector3(0.31f, 0.012f, 0.23f), M("folder", 0.5f, 0.38f, 0.2f, 0.1f), Quaternion.Euler(0f, 9f, 0f))); Box("Page", set, new Vector3(-0.28f, 0.781f, -0.1f), new Vector3(0.21f, 0.004f, 0.28f), M("page", 0.62f, 0.6f, 0.55f, 0.1f), Quaternion.Euler(0f, 96f, 0f)); }
            if (Thing("recorder", set, new Vector3(0.45f, 0.783f, 0.02f), Quaternion.Euler(0f, -14f, 0f)) == null) { Solid(Box("Recorder", set, new Vector3(0.45f, 0.785f, 0.02f), new Vector3(0.15f, 0.04f, 0.09f), dark, Quaternion.Euler(0f, -14f, 0f))); }
            Shape(PrimitiveType.Sphere, "Recorder light", set, new Vector3(0.405f, 0.803f, 0.0f), new Vector3(0.007f, 0.004f, 0.007f), Glow("rec", new Color(4f, 0.2f, 0.1f)));
            Can("Lamp cord", set, new Vector3(0f, 2.47f, 0f), 0.012f, 0.7f, dark); Can("Lamp neck", set, new Vector3(0f, 2.13f, 0f), 0.08f, 0.1f, dark); Can("Lamp shade", set, new Vector3(0f, 2.07f, 0f), 0.42f, 0.05f, dark); Shape(PrimitiveType.Sphere, "Bulb", set, new Vector3(0f, 2.035f, 0f), Vector3.one * 0.09f, Glow("bulb", new Color(6f, 4.6f, 2.9f)));

            var him = Extra(0, "Suspect", new Vector3(0f, 0f, 0.8f), 180f); him.Seat = 0.53f;
            Me = new StageActor(set, "Detective", view.Player.transform, new Vector3(-0.28f, 0f, -0.78f), 8f);
            Dim(Me, new Color(0.5f, 0.52f, 0.55f)); Dim(him, new Color(0.72f, 0.7f, 0.7f));
            PinBoard(dark);

            // the lamp over the table, with a real shadow; a little of it back off the walls
            var key = new GameObject("Lamp light").AddComponent<Light>(); key.transform.SetParent(set, false); key.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.1f, -1f, 0.22f));
            key.type = LightType.Directional; key.color = new Color(1f, 0.84f, 0.62f); key.intensity = 1.25f; key.shadows = LightShadows.Soft; key.shadowStrength = 0.75f;
            key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 1.4f; key.shadowNormalBias = 1.8f;
            Spot(new Vector3(0f, 1.92f, 0f), new Color(1f, 0.8f, 0.55f), 1.7f).range = 3.4f; Spot(new Vector3(1.7f, 1.9f, -1.3f), new Color(0.85f, 0.88f, 0.9f), 4.2f).range = 6f; Spot(new Vector3(0.9f, 1.1f, -2.1f), new Color(0.95f, 0.88f, 0.78f), 2f).range = 5f;
            void Under(Transform on, Vector3 at, float wide, float deep, float strength) => ChopRoom.Shade(ref streetSoft, made, on, at, new Vector2(wide, deep), strength);
            Under(set, Vector3.zero, 2f, 1.3f, 0.75f); Under(set, new Vector3(0f, 0f, 0.86f), 0.9f, 0.9f, 0.6f); Under(set, new Vector3(0.62f, 0f, -0.95f), 0.8f, 0.8f, 0.5f); Under(Me.Root, Vector3.zero, 0.9f, 0.9f, 0.7f);
            Grade(set, made); Motes();
            return true;
        }

        /// <summary>How the suspect is holding up: looking at you, looking away, caught, or pleased with himself.</summary>
        public const int Steady = 0, Uneasy = 1, Caught = 2, Cocky = 3;
        /// <summary>StageView.Step at the end: the cuffs, a handshake at the door, or a walk out.</summary>
        public const int TalkCuffs = 1, TalkPeace = 2, TalkWalk = 3;
        Transform[] cuffs; bool talkCut;

        /// <summary>The interview as it runs: the camera is over the detective's shoulder, on the suspect's face, while there is something to read
        /// in it, and off to the side when the detective has spoken. Then the end of it.</summary>
        void PlayTalk()
        {
            var v = view; var him = Others[0]; bool done = holdT > 0f; Hud(false);
            for (int i = 0; i < 3; i++) { bool lit = i == v.Choice; cardMat[i].SetColor("_EmissionColor", cardMat[i].GetColor("_BaseColor") * (lit ? plated ? 0.5f : 1.2f : 0f)); }
            Me.Lean = 18f; Me.Nod = 4f; Me.Left = new Vector3(-0.5f, 0.82f, -0.28f); Me.Right = new Vector3(0.0f, 0.82f, -0.28f);
            if (done && v.Step == TalkCuffs) { Cuff(him); return; }
            if (done)
            {
                // on his feet: a hand over the table, or straight past it
                him.Seat = 0f; him.At = new Vector3(-0.16f, 0f, 0.56f); Me.At = new Vector3(-0.28f, 0f, -0.52f); Me.Left = null; him.Lean = v.Step == TalkPeace ? 14f : 0f; him.Nod = 0f; him.Look = v.Step == TalkPeace ? 0f : 24f; him.Left = null;
                him.Right = v.Step == TalkPeace ? new Vector3(-0.2f, 1.07f, 0.06f) : (Vector3?)null; Me.Lean = 12f; Me.Right = v.Step == TalkPeace ? new Vector3(-0.22f, 1.07f, 0.03f) : new Vector3(0.05f, 0.82f, -0.28f);
                Look(new Vector3(1.55f, 1.6f, -1.2f), new Vector3(-0.05f, 1.2f, 0.2f), 50f); return;
            }
            float t = age; him.Lean = 12f; him.Nod = 2f; him.Look = 9f; him.Left = new Vector3(0.14f, 0.82f, 0.3f); him.Right = new Vector3(-0.1f, 0.82f, 0.3f);
            if (v.Mood == Uneasy)
            {
                // away from you, back for a moment, away again; the hands do not sit still
                float away = Mathf.Repeat(t, 4.6f) < 4f ? 1f : 0.15f; him.Look = -38f * away; him.Nod = 12f * away; float rub = Mathf.Sin(t * 5.5f) * 0.035f;
                him.Left = new Vector3(0.05f + rub, 0.85f, 0.28f); him.Right = new Vector3(-0.03f - rub, 0.83f, 0.3f);
            }
            else if (v.Mood == Caught) { him.Nod = 34f; him.Lean = 24f; him.Look = -4f; him.Left = new Vector3(0.1f, 0.82f, 0.24f); him.Right = new Vector3(-0.1f, 0.82f, 0.24f); }
            else if (v.Mood == Cocky) { him.Lean = -8f; him.Nod = -4f; him.Look = 8f; him.Left = new Vector3(0.26f, 0.84f, 0.42f); him.Right = new Vector3(-0.26f, 0.84f, 0.42f); }
            if (v.Answered) { Me.Lean = 26f; Me.Right = new Vector3(0.08f, 0.82f, -0.05f); Look(new Vector3(1.5f, 1.55f, -1.55f), new Vector3(-0.02f, 1.02f, 0.5f), 48f); }
            else Look(new Vector3(0.34f, 1.56f, -1.75f), new Vector3(0.0f, 1.0f, 0.72f), 38f);
        }

        /// <summary>Up, turned to the wall, both hands behind, and the cuffs go on.</summary>
        void Cuff(StageActor him)
        {
            if (!talkCut) { talkCut = true; camSet = false; fadeT = 0.6f; him.At = new Vector3(1.35f, 0f, 1.25f); him.Yaw = 0f; Me.At = him.At + Vector3.back * 0.6f; Me.Yaw = 0f; }
            var turn = Quaternion.identity; Vector3 back = him.At + turn * new Vector3(0f, 0.98f, -0.2f), side = turn * Vector3.right;
            him.Seat = 0f; him.Lean = 8f; him.Nod = 20f; him.Look = 0f; float shut = Mathf.Clamp01((holdAge - 0.5f) / 0.5f);
            him.Left = back - side * 0.07f; him.Right = back + side * 0.07f;
            Me.Lean = 12f; Me.Nod = 16f; var reach = turn * Vector3.back * Mathf.Lerp(0.16f, 0.07f, shut); Me.Left = back - side * 0.1f + reach; Me.Right = back + side * 0.1f + reach;
            if (cuffs == null) { var steel = M("cuff steel", 0.55f, 0.56f, 0.58f, 0.8f); cuffs = new[] { Can("Cuff", set, back, 0.085f, 0.022f, steel), Can("Cuff", set, back, 0.085f, 0.022f, steel), Can("Cuff chain", set, back, 0.014f, 0.1f, steel) }; }
            foreach (var c in cuffs) c.gameObject.SetActive(holdAge > 0.75f);
            Look(new Vector3(-0.15f, 1.4f, 0.05f), new Vector3(1.35f, 1.12f, 0.98f), 46f);
        }

        /// <summary>The cuffs sit on the wrists the pose ended up with.</summary>
        void CuffProps()
        {
            if (cuffs == null || cuffs[0] == null || Others.Count == 0) return;
            var him = Others[0]; Vector3 l = him.HandL, r = him.HandR, d = r - l;
            cuffs[0].position = l; cuffs[1].position = r; cuffs[0].up = (him.PalmL - l).normalized; cuffs[1].up = (him.PalmR - r).normalized;
            cuffs[2].position = (l + r) * 0.5f; if (d.sqrMagnitude > 1e-6f) cuffs[2].up = d.normalized; cuffs[2].localScale = new Vector3(0.014f, d.magnitude * 0.5f, 0.014f);
        }

        /// <summary>On the cork: three crews, each on its color with its people, and red string from each to the picture of the scene.</summary>
        void PinBoard(Material dark)
        {
            cards = new Transform[3]; cardMat = new Material[3]; cardSize = new Vector3(0.64f, 0.44f, 0.006f); float z = TalkFar - 0.012f;
            var col = new[] { new Color(0.42f, 0.045f, 0.035f), new Color(0.04f, 0.11f, 0.4f), new Color(0.46f, 0.32f, 0.05f) }; var paper = M("pinned", 0.5f, 0.48f, 0.43f, 0.1f); var photo = M("photo dark", 0.12f, 0.12f, 0.125f, 0.4f); var skin = M("photo man", 0.27f, 0.25f, 0.235f, 0.2f); var pin = M("pin", 0.6f, 0.05f, 0.04f, 0.6f); var yarn = M("yarn", 0.45f, 0.03f, 0.025f, 0.1f);
            void Face(Vector3 at, float turn)
            {
                var f = new GameObject("Photo").transform; f.SetParent(set, false); f.localPosition = at; f.localRotation = Quaternion.Euler(0f, 0f, turn);
                Box("Border", f, Vector3.zero, new Vector3(0.15f, 0.185f, 0.003f), paper); Box("Picture", f, new Vector3(0f, 0.012f, -0.008f), new Vector3(0.128f, 0.138f, 0.002f), photo);
                Shape(PrimitiveType.Sphere, "Man", f, new Vector3(0f, 0.03f, -0.016f), new Vector3(0.052f, 0.066f, 0.004f), skin); Shape(PrimitiveType.Sphere, "Man", f, new Vector3(0f, -0.022f, -0.013f), new Vector3(0.1f, 0.05f, 0.004f), skin);
                Shape(PrimitiveType.Sphere, "Pin", f, new Vector3(0f, 0.083f, -0.012f), Vector3.one * 0.014f, pin);
            }
            var scene = new Vector3(0f, 0.98f, z - 0.01f); Box("Scene", set, scene, new Vector3(0.36f, 0.24f, 0.004f), paper, Quaternion.Euler(0f, 0f, 2f)); Box("Scene picture", set, scene + Vector3.back * 0.009f, new Vector3(0.33f, 0.21f, 0.002f), photo, Quaternion.Euler(0f, 0f, 2f)); Box("Scene street", set, scene + new Vector3(0f, -0.05f, -0.017f), new Vector3(0.33f, 0.08f, 0.002f), skin, Quaternion.Euler(0f, 0f, 2f));
            for (int i = 0; i < 3; i++)
            {
                float x = -0.8f + i * 0.8f; cardMat[i] = new Material(Lit()) { name = "Crew card " + i }; made.Add(cardMat[i]); cardMat[i].SetColor("_BaseColor", col[i]); cardMat[i].SetFloat("_Smoothness", 0.1f); cardMat[i].EnableKeyword("_EMISSION");
                cards[i] = Box("Crew card", set, new Vector3(x, 1.5f, z), cardSize, cardMat[i], Quaternion.Euler(0f, 0f, (i - 1) * -1.5f));
                for (int k = 0; k < 3; k++) Face(new Vector3(x - 0.19f + k * 0.19f, 1.5f + 0.012f * ((k + i) % 3 - 1), z - 0.018f), ((k * 7 + i * 5) % 9 - 4) * 1.1f);
                if (i != 1) Box("Note", set, new Vector3(x * 1.08f, 1.06f, z), new Vector3(0.24f, 0.2f, 0.003f), paper, Quaternion.Euler(0f, 0f, i * 3f - 4f));
                Vector3 a = new Vector3(x, 1.29f, z - 0.024f), b = scene + new Vector3((i - 1) * 0.12f, 0.11f, -0.02f), d = b - a;
                Box("String", set, (a + b) * 0.5f, new Vector3(0.006f, d.magnitude, 0.004f), yarn, Quaternion.FromToRotation(Vector3.up, d)); Shape(PrimitiveType.Sphere, "Pin", set, a, Vector3.one * 0.016f, pin); Shape(PrimitiveType.Sphere, "Pin", set, b, Vector3.one * 0.016f, pin);
            }
        }
    }
}
