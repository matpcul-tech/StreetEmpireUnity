// The traffic stop on Matthew's street (Dec 29): the very car he pulled over, a cruiser behind it with its lights going, him
// at the window with the reader for the plate and the call, and the driver out with his hands on the roof for the search.
// All of it stands in the street pictures (JobStageStreet.cs). With no car to show, the shot from inside past the driver
// stands in (JobStage.cs), and looks the other way, so it gets the street in the mirror, like the tow.
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        Transform stopInside, stopOutside; bool stopOut, stopCar; float stopHalf, stopFront, stopBack, cruiserZ, barTop, barZ; Material barRed, barBlue;
        /// <summary>The stop is seen from outside, with the real cars, and whether the driver is out of his.</summary>
        public bool StopFromOutside => stopOut;
        public bool DriverOut => stopOut && stopSearch;

        void ClearStop() { stopInside = stopOutside = null; stopOut = stopCar = stopSearch = false; stopLamps.Clear(); barRed = barBlue = null; }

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
            foreach (var l in set.GetComponentsInChildren<Light>()) if (l != red && l != blue && l != flash && l != streetKey) stopLamps.Add(l);   // the lamps of the inside
            int n = set.childCount; stopCar = false;
            StreetMesh(false, 0f);
            if (view.Car != null)
            {
                var body = new GameObject("Stopped car").transform; body.SetParent(set, false); Copy(view.Car, body); var b = Extent(body);
                if (b.size.z > 2f)
                {
                    stopCar = true; stopHalf = b.extents.x; stopFront = b.max.z; stopBack = b.min.z; carTop = b.size.y; body.localPosition = new Vector3(-b.center.x, -b.min.y, 0f);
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

        /// <summary>From one shot to the next: at the window, then the driver out with his hands on the car.</summary>
        void StopCut(bool driverOut, bool melt)
        {
            if (melt) CamFlow.Dissolve();
            stopSearch = driverOut; camSet = false; shotAge = 0f; var him = Others[0];
            foreach (var r in him.Root.GetComponentsInChildren<Renderer>(true)) r.enabled = driverOut;   // until then he is behind dark glass
            him.At = driverOut ? new Vector3(-stopHalf - 0.42f, 0f, -0.5f) : new Vector3(-0.38f, 0f, 0.02f); him.Seat = driverOut ? 0f : SeatTop - CarFloor + 0.06f; him.Yaw = driverOut ? 90f : 0f;
            Me.At = driverOut ? new Vector3(-stopHalf - 1.35f, 0f, -1.15f) : new Vector3(-stopHalf - 1.5f, 0f, -0.7f); Me.Left = Me.Right = null;
        }

        /// <summary>Everything the camera does not go inside for: all of it, once there is a real car to stand at.</summary>
        void OpenStop()
        {
            stopOut = stopCar; stopInside.gameObject.SetActive(!stopOut); stopOutside.gameObject.SetActive(stopOut); if (!stopOut) return;
            foreach (var l in stopLamps) if (l != null) l.enabled = false;
            foreach (Transform t in set) if (t.name == "Lamp") t.gameObject.SetActive(false);   // its dome light showed through the roof
            if (streetKey != null) streetKey.transform.localRotation = Quaternion.LookRotation(streetNight ? new Vector3(-0.55f, -1f, -0.3f) : new Vector3(0.5f, -1f, -0.45f));
            red.transform.localPosition = new Vector3(0.1f, barTop + 0.25f, cruiserZ + barZ + 1.1f); blue.transform.localPosition = new Vector3(1f, barTop + 0.25f, cruiserZ + barZ + 1.1f); red.range = blue.range = 16f;
            StopCut(view.Step >= 2, false);
        }

        /// <summary>He walks up to the window and runs the plate, makes the call, and searches the driver if it comes to that.</summary>
        void PlayStopOutside()
        {
            var v = view; var him = Others[0]; bool on = v.Working && holdT <= 0f, done = holdT > 0f; float w = Mathf.Sin(age * 5f); shotAge += dt;
            bool arrest = v.Act == Sim.Jobs.Plate.Warrant || v.Act == Sim.Jobs.Plate.Contraband, wantOut = v.Step >= 2 || done && good && arrest;
            if (wantOut && !stopSearch) StopCut(true, true);
            Me.Look = 0f; Me.Twist = 0f; Me.Left = Me.Right = null; pointAt = null; cash.gameObject.SetActive(false); inRight.gameObject.SetActive(false); tablet.gameObject.SetActive(false);
            float k = Mathf.SmoothStep(0f, 1f, shotAge / 5f), side = -stopHalf;
            if (stopSearch)
            {
                // hands on the roof, feet back; cuffed, they come round behind him
                bool cuffed = done && good && arrest; var h = him.At; him.Look = cuffed ? -18f : -26f + 10f * Mathf.Sin(age * 0.7f); him.Nod = cuffed ? 16f : 6f;
                him.Lean = Mathf.MoveTowards(him.Lean, cuffed ? 6f : 15f, 30f * dt); him.Crouch = 0.03f;
                if (cuffed) { him.Left = h + new Vector3(-0.24f, 0.98f, 0.07f); him.Right = h + new Vector3(-0.24f, 0.98f, -0.07f); }
                else { him.Left = new Vector3(side + 0.2f, carTop + 0.02f, h.z + 0.3f); him.Right = new Vector3(side + 0.2f, carTop + 0.02f, h.z - 0.3f); }
                bool by = Me.Go(new Vector3(h.x - 0.62f, 0f, h.z - 0.42f), 1.3f, dt); if (by) Me.Turn(58f, dt); Me.Lean = by ? 10f : 0f; Me.Nod = 8f; Me.Crouch = by ? 0.06f : 0f;
                if (by && cuffed) { Me.Left = h + new Vector3(-0.28f, 1.02f, 0.02f); Me.Right = h + new Vector3(-0.14f, 1.34f, -0.16f); }
                else if (by)
                {
                    // the torch in one hand, the other going down his side and back up
                    Me.Left = h + new Vector3(-0.2f, 1.08f + (on ? 0.24f * Mathf.Sin(age * 2.1f) : 0f), -0.12f); inRight.gameObject.SetActive(true); Me.Right = h + new Vector3(-0.5f, 1.42f, -0.5f);
                    pointAt = h + new Vector3(0f, 1.05f + 0.2f * Mathf.Sin(age * 2.1f), 0f);
                }
                Look(Vector3.Lerp(new Vector3(side - 2.35f, 1.55f, 1.95f), new Vector3(side - 2.05f, 1.5f, 1.65f), k), new Vector3(side - 0.55f, 1.16f, -0.75f), 46f);
            }
            else
            {
                bool leave = done && !good; bool there = Me.Go(leave ? new Vector3(side - 1.5f, 0f, -1.1f) : new Vector3(side - 0.5f, 0f, 0.28f), 1.3f, dt); if (there) Me.Turn(leave ? 60f : 74f, dt);
                Me.Lean = there && !leave ? 9f : 0f; Me.Crouch = there && !leave ? 0.04f : 0f; Me.Nod = there ? 14f : 0f;
                if (done && good)
                {
                    // the ticket, or his papers back, through the window
                    Me.Right = new Vector3(side + 0.02f, 1.16f, 0.42f); Me.Nod = 6f; Me.Lean = 14f; cash.gameObject.SetActive(true); cash.localPosition = Me.Right.Value + new Vector3(0.13f, 0.06f, 0f); if (paper) cash.localRotation = Quaternion.LookRotation(new Vector3(0.5f, 1f, 0f), new Vector3(-0.6f, 0.3f, 1f));
                }
                else if (!leave)
                {
                    var at = Me.At + (there ? new Vector3(0.24f, 1.2f, 0.16f) : new Vector3(0.2f, 1.05f, 0.12f)); Me.Left = at;
                    if (there) Me.Right = at + new Vector3(0.02f, 0.05f + (on ? 0.02f * w : 0f), -0.12f + (on ? 0.03f * Mathf.Sin(age * 3.1f) : 0f));
                    tablet.gameObject.SetActive(true); tablet.localPosition = at + new Vector3(0.02f, 0.06f, 0f); hot.SetColor("_EmissionColor", on || v.Step == 1 ? new Color(0.1f, 0.7f, 1f) * (1f + 0.5f * w) : new Color(0.05f, 0.25f, 0.35f));
                    // the answer is back: he looks from the reader to the driver
                    if (v.Step == 1) Me.Nod = 8f + 8f * Mathf.Sin(age * 1.1f);
                }
                if (v.Step == 0 || done) Look(Vector3.Lerp(new Vector3(side - 2.3f, 1.5f, 2.9f), new Vector3(side - 2.05f, 1.46f, 2.45f), k), new Vector3(side - 0.1f, 1.16f, -0.3f), 46f);
                else Look(new Vector3(side - 1.55f, 1.52f, 1.75f), new Vector3(side - 0.2f, 1.26f, -0.1f), 44f);
            }
            float f = Mathf.Repeat(age, 0.7f); bool r = f < 0.35f, blink = Mathf.Repeat(age, 0.175f) < 0.12f; float power = streetNight ? 34f : 10f;
            red.intensity = r && blink ? power : 0f; blue.intensity = !r && blink ? power : 0f;
            if (barRed != null) { barRed.SetColor("_EmissionColor", r && blink ? new Color(9f, 0.4f, 0.3f) : new Color(0.5f, 0.02f, 0.02f)); barBlue.SetColor("_EmissionColor", !r && blink ? new Color(0.5f, 1.2f, 11f) : new Color(0.02f, 0.05f, 0.6f)); }
        }
        bool stopSearch; float shotAge, carTop; readonly System.Collections.Generic.List<Light> stopLamps = new System.Collections.Generic.List<Light>();
    }
}
