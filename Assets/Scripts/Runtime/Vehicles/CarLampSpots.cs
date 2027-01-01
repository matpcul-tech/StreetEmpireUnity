// Where each car's lamps are on its mesh. The glows used to be set from the body box (a third of its width in from
// each side, on its front plane), which on a rounded nose left them out in the air ahead of the car and beside the
// fenders (phone, build 4d5af48). These were read from the front views of each car's own mesh and a ray from ahead
// to the nose surface at that spot: x is the distance of each lamp from the centre line, y its height, z the nose
// (or tail) surface there. Tail lamps sit at the same x. Cars not in the table keep the old box rule.
// A body that is rebuilt needs its row measured again: the tow truck lost a meter off its back and its brake lights stayed
// where the old tail was, glowing on the road behind it (phone, build ea9ddff). CarLampSpotTests checks every row.
// Motorcycle lamps are listed apart: one headlamp on the centre line and one tail lamp.
using System.Collections.Generic;
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public static class CarLampSpots
    {
        public readonly struct Spot
        {
            public readonly float x, headY, headZ, tailY, tailZ, tailX;
            public Spot(float x, float headY, float headZ, float tailY, float tailZ, float tailX = 0f) { this.x = x; this.tailX = tailX > 0f ? tailX : x; this.headY = headY; this.headZ = headZ; this.tailY = tailY; this.tailZ = tailZ; }
        }

        static readonly Dictionary<string, Spot> Cars = new()
        {
            ["sedan-clean"] = new Spot(0.52f, 0.66f, 2.29f, 0.75f, -2.35f),   // built car: the middle of its lamps
            ["sedan"] = new Spot(0.54f, 0.65f, 2.46f, 0.72f, -2.46f),   // built car: the middle of its lamps
            ["police"] = new Spot(0.56f, 0.67f, 2.51f, 0.75f, -2.59f),   // built car: the middle of its lamps
            ["coupe"] = new Spot(0.54f, 0.61f, 2.17f, 0.70f, -2.22f),   // built car: the middle of its lamps
            ["lowrider"] = new Spot(0.69f, 0.64f, 2.59f, 0.69f, -2.59f),   // built car: the middle of its lamps
            ["pickup"] = new Spot(0.58f, 0.79f, 2.57f, 0.91f, -2.56f, 0.85f),   // built car: the middle of its lamps
            ["suv"] = new Spot(0.57f, 0.78f, 2.39f, 0.96f, -2.37f, 0.79f),   // built car: the middle of its lamps
            ["taxi"] = new Spot(0.56f, 0.68f, 2.56f, 0.75f, -2.56f),   // built car: the middle of its lamps
            ["van"] = new Spot(0.63f, 0.81f, 2.62f, 0.97f, -2.61f, 0.85f),   // built car: the middle of its lamps
            ["hatchback"] = new Spot(0.51f, 0.64f, 1.97f, 0.76f, -1.99f, 0.57f),   // built car: the middle of its lamps
            ["minivan"] = new Spot(0.55f, 0.69f, 2.37f, 0.85f, -2.39f, 0.75f),   // built car: the middle of its lamps
            ["luxury-sedan"] = new Spot(0.54f, 0.67f, 2.59f, 0.75f, -2.59f),   // built car: the middle of its lamps
            ["limo"] = new Spot(0.55f, 0.68f, 3.36f, 0.76f, -3.36f),   // built car: the middle of its lamps
            ["tow-truck"] = new Spot(0.83f, 1.05f, 3.63f, 0.90f, -3.05f, 0.76f),   // Jan 1: on its own lamps, on the body as it is now
            ["ambulance"] = new Spot(0.76f, 0.94f, 3.19f, 0.86f, -3.15f),
            ["ice-cream-truck"] = new Spot(0.84f, 0.91f, 3.23f, 0.87f, -3.25f),
            ["armored-truck"] = new Spot(0.92f, 1.05f, 3.11f, 1.01f, -3.30f),
            ["swat-van"] = new Spot(0.88f, 1.05f, 3.10f, 1.01f, -3.31f),
            ["school-bus"] = new Spot(0.72f, 1.08f, 5.80f, 1.04f, -5.76f),   // Jan 1: on its own lamps, on the body as it is now
            ["city-bus"] = new Spot(0.85f, 0.94f, 5.85f, 0.90f, -6.01f),   // Jan 1: on its own lamps, on the body as it is now
            ["fire-engine"] = new Spot(0.81f, 1.22f, 4.81f, 1.15f, -4.60f, 0.99f),   // Jan 1: on its own lamps, on the body as it is now
            ["garbage-truck"] = new Spot(0.76f, 1.12f, 4.85f, 1.08f, -4.84f),
            ["dump-truck"] = new Spot(0.93f, 1.15f, 4.16f, 1.22f, -4.09f, 0.81f),   // Jan 1: on its own lamps, on the body as it is now
            ["supercar-wedge"] = new Spot(0.64f, 0.48f, 1.91f, 0.59f, -2.05f),   // the six of Dec 30: read off the middle of each lamp
            ["supercar-gt"] = new Spot(0.70f, 0.60f, 2.07f, 0.74f, -2.20f),
            ["supercar-hyper"] = new Spot(0.75f, 0.56f, 1.86f, 0.63f, -2.13f),
            ["luxury-coupe"] = new Spot(0.71f, 0.69f, 2.22f, 0.74f, -2.31f),
            ["luxury-convertible"] = new Spot(0.74f, 0.70f, 2.25f, 0.83f, -2.37f),
            ["luxury-suv"] = new Spot(0.77f, 0.92f, 2.31f, 0.96f, -2.46f),
            ["semi-tractor"] = new Spot(0.88f, 0.94f, 3.09f, 0.83f, -3.20f, 0.33f),   // Jan 1: on its own lamps, on the body as it is now
        };

        /// <summary>Headlamp and tail lamp on a bike, bike space: the lamp on the centre line at this height and depth.</summary>
        static readonly Dictionary<string, Spot> Bikes = new()
        {
            ["cruiser"] = new Spot(0f, 0.95f, 0.74f, 0.72f, -0.98f),
            ["dirt-bike"] = new Spot(0f, 1.00f, 0.47f, 0.92f, -0.68f),
            ["sport-bike"] = new Spot(0f, 0.90f, 0.78f, 0.95f, -0.95f),
        };

        public static bool TryGetCar(string kind, out Spot s) { s = default; return kind != null && Cars.TryGetValue(kind, out s); }
        public static bool TryGetBike(string kind, out Spot s) { s = default; return kind != null && Bikes.TryGetValue(kind, out s); }
        public static IEnumerable<string> CarKinds => Cars.Keys;

        /// <summary>The kind a car body was built from, read from its drawn mesh ("car-sedan" or "car-sedan-lod1"), or null.</summary>
        public static string KindOf(Transform car)
        {
            if (car == null) return null;
            var model = car.Find("Model"); var mf = model != null ? model.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return null;
            string n = mf.sharedMesh.name;
            if (!n.StartsWith("car-")) return null;
            n = n.Substring(4); if (n.EndsWith("-lod1")) n = n.Substring(0, n.Length - 5);
            return n;
        }

        /// <summary>The glow size for a car of this length: a lamp on a long truck is bigger than on a hatchback.</summary>
        public static float HeadSize(float length) => length > 5.6f ? 0.34f : 0.3f;
        public static float TailSize(float length) => length > 5.6f ? 0.28f : 0.24f;
    }
}
