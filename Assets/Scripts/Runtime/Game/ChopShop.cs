// The chop shop at the back garage (docs/ROLES.md, step 2). It holds the hot car waiting to be stripped and how
// many hot cars have gone through since the police last came looking.
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class ChopShop
    {
        /// <summary>The hot car in the bay, waiting for the mechanic.</summary>
        public static CarController Waiting;
        /// <summary>Hot cars through the shop since the last time the police came.</summary>
        public static int Hot;
        public static float NextCrewDrop;
        /// <summary>When the hot car came in.</summary>
        public static float Since;

        /// <summary>The chop bay: in front of the last garage in town, so the first one stays the paint and fix bay.</summary>
        public static bool Spot(out Vector3 at)
        {
            var bays = WeaponShop.Bays();
            if (bays.Count == 0) { at = default; return false; }
            at = bays[bays.Count - 1];
            return true;
        }

        public static bool Has => Waiting != null && Waiting.gameObject.activeInHierarchy;

        /// <summary>The fix bay for towed cars: the first garage, so it never lands in the chop bay.</summary>
        public static bool FixBay(out Vector3 at)
        {
            var bays = WeaponShop.Bays();
            if (bays.Count == 0) { at = default; return false; }
            at = bays[0];
            return true;
        }

        public static void Reset()
        {
            Waiting = null;
            Hot = 0;
            NextCrewDrop = 0f;
        }
    }
}
