// Fun audit 7: the pawn shop sells the bat. The spot is the walk in front of a pawn shop that is already in the
// town (the nearest one counts); the price is world.json's shop item. TurfWar draws the prompt and takes the Use
// press, the same way it does for hiring a guard.
using System.Collections.Generic;
using StreetEmpire.City;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class WeaponShop
    {
        public const string Model = "store-pawn";
        public const float Reach = 3.4f;
        static readonly List<Vector3> doors = new(); static int scene = -1;

        /// <summary>The spots on the walk in front of each pawn shop, found once per scene.</summary>
        public static IReadOnlyList<Vector3> Doors()
        {
            int now = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene == now && doors.Count > 0) return doors;
            scene = now; doors.Clear();
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                if (m.model != Model) continue;
                var col = m.GetComponent<BoxCollider>(); if (col == null) continue;
                // the holder's +Z faces its street; step out past the front wall
                Vector3 f = m.transform.forward; f.y = 0f; f.Normalize(); var b = col.bounds;
                float ext = Mathf.Abs(f.x) * b.extents.x + Mathf.Abs(f.z) * b.extents.z;
                var d = b.center + f * (ext + 1.1f); d.y = 0f; doors.Add(d);
            }
            return doors;
        }

        public static bool Near(Vector3 p)
        {
            foreach (var d in Doors()) { float dx = p.x - d.x, dz = p.z - d.z; if (dx * dx + dz * dz < Reach * Reach) return true; }
            return false;
        }

        public const float ArmorPoints = 100f;
        /// <summary>What the counter offers this customer, most needed first: patching up when hurt, the bat for
        /// bare fists, armor when there is none to speak of. Null when they want for nothing it sells.</summary>
        public static string Pick(float hp, float max, string weapon, float armor)
        {
            if (hp < max * 0.7f) return "patch";
            if (Peace.On) return null;   // no bat and no armor on the counter
            if (weapon == "fists") return "bat";
            if (armor < ArmorPoints * 0.5f) return "armor";
            return null;
        }

        public static string Label(string id) => id == "patch" ? "Patch up" : id == "bat" ? "Buy a bat" : id == "armor" ? "Buy armor" : id;

        /// <summary>The spots in front of each garage (the auto garage and tire shop buildings), a car's length out
        /// from the front wall: where a car pulls up to be fixed and resprayed.</summary>
        static readonly List<Vector3> bays = new(); static int bayScene = -1;
        public const float BayReach = 7.5f; public const int GarageCost = 150;   // vehicles.json garageCost
        public static IReadOnlyList<Vector3> Bays()
        {
            int now = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (bayScene == now && bays.Count > 0) return bays;
            bayScene = now; bays.Clear();
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                if (m.model == null || !(m.model.Contains("garage") || m.model.Contains("tire"))) continue;
                var col = m.GetComponent<BoxCollider>(); if (col == null) continue;
                Vector3 f = m.transform.forward; f.y = 0f; f.Normalize(); var b = col.bounds;
                float ext = Mathf.Abs(f.x) * b.extents.x + Mathf.Abs(f.z) * b.extents.z;
                var d = b.center + f * (ext + 4.5f); d.y = 0f; bays.Add(d);
            }
            return bays;
        }
        public static bool AtBay(Vector3 p)
        {
            foreach (var d in Bays()) { float dx = p.x - d.x, dz = p.z - d.z; if (dx * dx + dz * dz < BayReach * BayReach) return true; }
            return false;
        }

        public static int Cost(WorldFile world, string id)
        {
            var item = world != null && world.shopItems != null ? world.shopItems.Find(i => i.id == id) : null;
            return item != null ? item.cost : 80;
        }
    }
}
