// The traffic stop on Matthew's street (Dec 29). Two shots: from outside while he runs the plate (the very car he pulled
// over, a cruiser behind it with its lights going, him at the window with the reader), then from inside past the driver for
// the call and the search. Both stand in the street pictures (JobStageStreet.cs); the second looks the other way, so it
// gets them in the mirror, like the tow.
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        Transform stopInside, stopOutside; bool stopOut, stopCar; float stopHalf, stopFront, stopBack, cruiserZ, barTop, barZ; Material barRed, barBlue;
        /// <summary>The stop is seen from outside just now, with the real cars.</summary>
        public bool StopFromOutside => stopOut;

        void ClearStop() { stopInside = stopOutside = null; stopOut = stopCar = false; barRed = barBlue = null; }

        /// <summary>Everything made since child n that is not a person goes under one parent, so a cut can show or hide it.</summary>
        Transform Gather(string name, int n)
        {
            var g = new GameObject(name).transform; var move = new System.Collections.Generic.List<Transform>();
            for (int i = n; i < set.childCount; i++) { var c = set.GetChild(i); if (c.name != "Stage grade" && c.name != "Road past it") move.Add(c); }   // those two hold for both shots
            g.SetParent(set, false); foreach (var t in move) t.SetParent(g, false); return g;
        }

        /// <summary>The space a copied vehicle takes up, in its own axes.</summary>
        static Bounds Extent(Transform root)
        {
            bool any = false; var all = new Bounds();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var b = f.sharedMesh.bounds; var m = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) { var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f))); if (any) all.Encapsulate(p); else { all = new Bounds(p, Vector3.zero); any = true; } }
            }
            return all;
        }

        /// <summary>The outside of it: his cruiser, the car he stopped, the light. Called with the inside already gathered.</summary>
        void BuildStopOutside()
        {
            int n = set.childCount; stopCar = false;
            StreetMesh(false, 0f);
            if (view.Car != null)
            {
                var body = new GameObject("Stopped car").transform; body.SetParent(set, false); Copy(view.Car, body); var b = Extent(body);
                if (b.size.z > 2f)
                {
                    stopCar = true; stopHalf = b.extents.x; stopFront = b.max.z; stopBack = b.min.z; body.localPosition = new Vector3(-b.center.x, -b.min.y, 0f);
                    StopShade(new Vector3(0f, 0f, b.center.z), b.size.x, b.size.z);
                }
            }
            if (stopCar && view.Truck != null)
            {
                var patrol = new GameObject("Cruiser").transform; patrol.SetParent(set, false); Copy(view.Truck, patrol); var b = Extent(patrol);
                if (b.size.z > 2f)
                {
                    // half a lane out and a little turned, the way they park behind one
                    cruiserZ = stopBack - 3.2f - b.max.z; patrol.localPosition = new Vector3(0.55f - b.center.x, -b.min.y, cruiserZ); patrol.localRotation = Quaternion.Euler(0f, -7f, 0f);
                    StopShade(new Vector3(0.55f, 0f, cruiserZ + b.center.z), b.size.x, b.size.z);
                    barTop = b.size.y; barZ = Roof(patrol, b);
                    barRed = new Material(Glow("bar", Color.black)); barBlue = new Material(barRed); made.Add(barRed); made.Add(barBlue);
                    Box("Bar red", patrol, new Vector3(b.center.x - 0.33f, b.max.y - 0.045f, barZ), new Vector3(0.5f, 0.1f, 0.2f), barRed); Box("Bar blue", patrol, new Vector3(b.center.x + 0.33f, b.max.y - 0.045f, barZ), new Vector3(0.5f, 0.1f, 0.2f), barBlue);
                }
            }
            if (streetNight)
            {
                Spot(new Vector3(-3f, 2f, 2.2f), new Color(1f, 0.8f, 0.58f), 11f); Spot(new Vector3(2.4f, 2.4f, 0.4f), new Color(1f, 0.62f, 0.28f), 6f);
                if (barRed != null) Spot(new Vector3(-1.5f, 0.8f, stopBack - 1f), new Color(1f, 0.96f, 0.86f), 7f);   // the cruiser's headlights on the back of it
            }
            stopOutside = Gather("Outside", n);
        }

        void StopShade(Vector3 at, float wide, float deep) => ChopRoom.Shade(ref streetSoft, made, set, at + new Vector3(streetNight ? -0.2f : 0.28f, 0f, streetNight ? -0.1f : -0.22f), new Vector2(wide + 0.95f, deep + 0.8f), streetNight ? 0.9f : 0.72f);

        /// <summary>Where along the car its highest part is: the light bar.</summary>
        static float Roof(Transform root, Bounds b)
        {
            float sum = 0f; int n = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.sharedMesh.isReadable) continue; var m = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices) { var p = m.MultiplyPoint3x4(v); if (p.y > b.max.y - 0.06f) { sum += p.z; n++; } }
            }
            return n > 0 ? sum / n : b.center.z - 0.1f;
        }

        /// <summary>From one shot to the other.</summary>
        void StopCut(bool outside, bool melt)
        {
            if (melt) CamFlow.Dissolve();
            stopOut = outside; camSet = false; stopInside.gameObject.SetActive(!outside); stopOutside.gameObject.SetActive(outside);
            foreach (var r in Others[0].Root.GetComponentsInChildren<Renderer>(true)) r.enabled = !outside;   // the glass is dark from out here
            Me.At = outside ? new Vector3(-stopHalf - 1.5f, 0f, -0.7f) : new Vector3(-1.4f, 0f, 0.02f); Me.Left = Me.Right = null; inRight.gameObject.SetActive(!outside);   // the torch is for the search
            if (streetKey != null) streetKey.transform.localRotation = Quaternion.LookRotation(streetNight ? new Vector3(outside ? -0.55f : 0.55f, -1f, -0.3f) : new Vector3(outside ? 0.5f : -0.5f, -1f, -0.45f));
            red.transform.localPosition = outside ? new Vector3(0.1f, barTop + 0.25f, cruiserZ + barZ + 1.1f) : new Vector3(-1.4f, 1.5f, -3.4f); blue.transform.localPosition = outside ? new Vector3(1f, barTop + 0.25f, cruiserZ + barZ + 1.1f) : new Vector3(0.6f, 1.5f, -3.4f);
            red.range = blue.range = outside ? 16f : 8f;
        }

        /// <summary>He walks up to the window and runs the plate.</summary>
        void PlayStopOutside()
        {
            var v = view; bool on = v.Working; float w = Mathf.Sin(age * 5f);
            bool there = Me.Go(new Vector3(-stopHalf - 0.5f, 0f, 0.28f), 1.3f, dt); if (there) Me.Turn(74f, dt);
            Me.Lean = there ? 9f : 0f; Me.Crouch = there ? 0.04f : 0f; Me.Nod = there ? 14f : 0f; Me.Look = 0f; Me.Twist = 0f; pointAt = null; Me.Right = null;
            var at = there ? Me.At + new Vector3(0.24f, 1.2f, 0.16f) : Me.At + new Vector3(0.2f, 1.05f, 0.12f); Me.Left = at;
            if (there) Me.Right = at + new Vector3(0.02f, 0.05f + (on ? 0.02f * w : 0f), -0.12f + (on ? 0.03f * Mathf.Sin(age * 3.1f) : 0f));
            tablet.gameObject.SetActive(true); tablet.localPosition = at + new Vector3(0.02f, 0.06f, 0f); hot.SetColor("_EmissionColor", on ? new Color(0.1f, 0.7f, 1f) * (1f + 0.8f * w) : new Color(0.05f, 0.25f, 0.35f));
            float f = Mathf.Repeat(age, 0.7f); bool r = f < 0.35f, blink = Mathf.Repeat(age, 0.175f) < 0.11f; float power = streetNight ? 34f : 10f;
            red.intensity = r && blink ? power : 0f; blue.intensity = !r && blink ? power : 0f;
            if (barRed != null) { barRed.SetColor("_EmissionColor", r && blink ? new Color(9f, 0.4f, 0.3f) : new Color(0.12f, 0.005f, 0.005f)); barBlue.SetColor("_EmissionColor", !r && blink ? new Color(0.5f, 1.2f, 11f) : new Color(0.005f, 0.01f, 0.14f)); }
            float k = Mathf.SmoothStep(0f, 1f, age / 5f);
            Look(Vector3.Lerp(new Vector3(-stopHalf - 2.3f, 1.5f, 2.9f), new Vector3(-stopHalf - 2.05f, 1.46f, 2.45f), k), new Vector3(-stopHalf - 0.15f, 1.16f, -0.3f), 46f);
        }
    }
}
