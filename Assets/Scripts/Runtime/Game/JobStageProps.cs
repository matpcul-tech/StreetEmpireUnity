// What people hold and work with in the job scenes, as real things (Matthew, Dec 30: the splint was "a long rectangle", and
// "all have that kind of work ... make them realistic"): models at true size from tools/props/tools_kit.py, one set of
// pictures shared by the medical and police things and one by the roadside and shop things. Each helper stands the model
// where the plain block stood; the block is only drawn when the model is not there. What is held goes to the palm, not the
// wrist, and what is worn (the splint, the mask) goes where the patient's own bones are.
using System.Collections.Generic;
using UnityEngine;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        Transform splintShell, splintLoose, splintOn, squeeze, roll, filler, neck; LineRenderer cordR, cordL; bool toolsIn, padsIn, padsFace, paper; Vector3 splintAt, splintUp, dripEnd; Material readout; static Texture2D readerFace;

        void ClearTools() { splintShell = splintLoose = splintOn = squeeze = roll = filler = neck = null; cordR = cordL = null; toolsIn = padsIn = padsFace = paper = false; splintAt = splintUp = Vector3.zero; readout = null; }

        static Transform Thing(string name, Transform parent, Vector3 at = default, Quaternion? turn = null) => PropModel.Tool(name, parent, at, turn);

        /// <summary>The splint: a padded shell he holds open over the shin, then laid on it and its straps done up.</summary>
        Transform BuildSplint(float bx)
        {
            var s = new GameObject("Splint").transform; s.SetParent(set, false);
            splintShell = Thing("splint", s); if (splintShell == null) { Box("Splint shell", s, Vector3.zero, new Vector3(0.16f, 0.05f, 0.46f), M("splint", 0.05f, 0.08f, 0.2f, 0.2f)); return s; }
            splintLoose = Thing("splint-loose", s); splintOn = Thing("splint-straps", s); return s;
        }

        /// <summary>The middle of the leg he works on (the patient's left, on the medic's side), and which way it runs: to the knee.</summary>
        Vector3 Shin(StageActor him, out Vector3 along)
        {
            float bx = -0.32f; along = Vector3.forward; if (!him.Posed || him.Knee == null || him.Ankle == null) return new Vector3(bx + 0.12f, Bed + 0.12f, -0.5f);
            Vector3 a = set.InverseTransformPoint(him.Ankle.position), k = set.InverseTransformPoint(him.Knee.position); along = (k - a).normalized; return Vector3.Lerp(a, k, 0.52f);
        }

        /// <summary>The breathing bag: the mask on his face, and the bag out to the medic's side that he squeezes.</summary>
        Transform BuildBag()
        {
            var b = new GameObject("Breathing bag").transform; b.SetParent(set, false);
            if (Thing("bvm-mask", b) == null) { squeeze = Shape(PrimitiveType.Sphere, "Bag", b, new Vector3(0.14f, 0.07f, 0f), new Vector3(0.2f, 0.13f, 0.13f), M("bagblue", 0.12f, 0.4f, 0.6f, 0.5f)); return b; }
            squeeze = Thing("bvm-bag", b, new Vector3(0.041f, 0.068f, 0f)); return b;
        }

        Transform Choice(int i, string name)
        {
            var t = new GameObject(name).transform; t.SetParent(set, false);
            if (Thing(i == 0 ? "glucose" : i == 1 ? "coldpack" : "pillow", t) == null) Box(name, t, Vector3.zero, i == 2 ? new Vector3(0.4f, 0.1f, 0.28f) : new Vector3(0.1f, 0.03f, 0.18f), i == 0 ? M("yellow", 0.8f, 0.55f, 0.05f, 0.4f) : M("white", 0.9f, 0.9f, 0.9f, 0.1f));
            return t;
        }

        /// <summary>Notes held out in a hand, or a slip of paper off his pad.</summary>
        Transform Notes(bool ticket = false) 
        {
            var t = Thing(ticket ? "ticket" : "bills", set); paper = t != null; if (paper) return t;
            return Box("Cash", set, Vector3.zero, new Vector3(0.14f, 0.012f, 0.07f), ticket ? M("white", 0.9f, 0.9f, 0.9f, 0.1f) : M("cash", 0.28f, 0.5f, 0.28f, 0.1f));
        }

        /// <summary>The plate reader: a tablet with its screen lit (hot: how bright), turned to whoever holds it.</summary>
        Transform Reader()
        {
            var t = new GameObject("Plate reader").transform; t.SetParent(set, false); if (Thing("reader", t) == null) Box("Reader case", t, Vector3.zero, new Vector3(0.27f, 0.19f, 0.022f), M("dark", 0.05f, 0.05f, 0.06f, 0.3f));
            hot = readout = new Material(Glow("reader", new Color(0.1f, 0.7f, 1f))); made.Add(readout); readout.SetTexture("_EmissionMap", ReaderFace());
            Shape(PrimitiveType.Quad, "Reader screen", t, new Vector3(0f, 0.003f, -0.0135f), new Vector3(0.226f, 0.146f, 1f), readout); return t;
        }

        /// <summary>A plate up in a box with lines of a record under it, drawn once.</summary>
        static Texture2D ReaderFace()
        {
            if (readerFace != null) return readerFace; const int w = 128, h = 80; readerFace = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "reader face" }; var c = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int down = h - 1 - y; float v = 0.10f; if (down < 11) v = 0.45f; else if (x >= 8 && x < 72 && down >= 18 && down < 42) { v = 0.95f; if (down > 23 && down < 37 && (x - 12) % 9 < 6 && x > 11 && x < 66 && ((x * 7 + down / 5 * 3) % 5 != 0)) v = 0.08f; }
                else if (x >= 82 && x < 118 && down >= 18 && down < 60) { float dx = x - 100f, dy = down - 32f; v = dx * dx + dy * dy < 64f || down > 44 && Mathf.Abs(dx) < 13f ? 0.6f : 0.25f; }
                else if (x >= 8 && x < 74 - down * 7 % 13 && down >= 48 && down % 7 < 3) v = 0.55f;
                byte b = (byte)(v * 255f); c[y * w + x] = new Color32(b, b, b, 255);
            }
            readerFace.SetPixels32(c); readerFace.Apply(true, true); return readerFace;
        }

        /// <summary>After the pose: held things to the palms, the splint to his leg, the cords from the paddles to the machine.</summary>
        void ToolProps()
        {
            if (view.Set == StageView.Rig)
            {
                var him = Others[0];
                if (splint != null && splint.gameObject.activeSelf)
                {
                    var at = Shin(him, out var along); bool on = splintUp.sqrMagnitude < 1e-6f; splint.localRotation = Quaternion.LookRotation(on ? along : Vector3.Slerp(along, Vector3.forward, 0.5f), Vector3.up); splint.localPosition = splintAt = at + splintUp;
                    if (splintLoose != null) { splintLoose.gameObject.SetActive(!on); splintOn.gameObject.SetActive(on); }
                }
                if (padsIn) { Paddle(inRight, Me.PalmR, Me.PalmL); Paddle(inLeft, Me.PalmL, Me.PalmR); Cord(cordR, inRight); Cord(cordL, inLeft); }
                if (cordR != null) cordR.enabled = cordL.enabled = padsIn && CombatFx.Instance != null;
                if (roll != null && roll.gameObject.activeSelf) roll.position = Me.PalmR;
                for (int i = 0; i < 3; i++) if (fixes[i].gameObject.activeSelf)
                {
                    // the small ones in his hand with the label to the camera, the pillow between both
                    if (i == 2) { fixes[i].position = (Me.PalmR + Me.PalmL) * 0.5f + Vector3.up * 0.075f; fixes[i].localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(18f, 0f, 0f); }
                    else { fixes[i].position = Me.PalmR + new Vector3(0f, 0.045f, 0f); fixes[i].localRotation = Quaternion.LookRotation(new Vector3(0.1f, 1f, 0f), new Vector3(-1f, 0.2f, -0.45f)); }
                }
            }
            if (tablet != null && tablet.gameObject.activeSelf && (Me.Head - tablet.position).sqrMagnitude > 1e-4f) { tablet.position = Me.PalmL + set.TransformVector(new Vector3(0f, 0.085f, 0f)); tablet.rotation = Quaternion.LookRotation(tablet.position - Me.Head); }
        }

        /// <summary>One in each hand, plates down; while they charge, plate to plate.</summary>
        void Paddle(Transform p, Vector3 at, Vector3 other) { var up = padsFace ? (at - other).normalized : Vector3.up; if (up.sqrMagnitude < 0.5f) up = Vector3.up; p.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(Me.Root.forward, up).normalized, up)); }

        void Cord(LineRenderer l, Transform p)
        {
            if (l == null) return; var a = set.InverseTransformPoint(p.TransformPoint(new Vector3(0f, -0.03f, -0.10f))); var b = monitor.localPosition + monitor.localRotation * new Vector3(0.16f, -0.24f, -0.02f);
            Chain(l, a, b, 0.2f);
        }
    }
}
