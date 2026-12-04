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

        public static int Cost(WorldFile world, string id)
        {
            var item = world != null && world.shopItems != null ? world.shopItems.Find(i => i.id == id) : null;
            return item != null ? item.cost : 80;
        }
    }
}
