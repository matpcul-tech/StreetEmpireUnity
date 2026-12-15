// Shifts on the phone. Medic stays off the list. SWAT is not its own button:
// the Investigator button deploys as SWAT at 3 stars or during a major turf raid.
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public static class LaunchRoles
    {
        public static readonly CityRole[] Offered =
        {
            CityRole.Crew,
            CityRole.Investigator,
            CityRole.BusDriver,
            CityRole.CabDriver,
            CityRole.Ems,
            CityRole.Mechanic,
        };
        public static readonly CrewId[] Crews = { CrewId.Red, CrewId.Blue, CrewId.Orange, CrewId.Gold };

        public static bool IsOffered(CityRole role)
        {
            for (int i = 0; i < Offered.Length; i++)
                if (Offered[i] == role) return true;
            return false;
        }

        public static CityRole Resolve(CityRole picked, int heat, bool majorRaid)
        {
            if (picked == CityRole.Investigator && RoleRules.CanDeploySwat(heat, majorRaid)) return CityRole.Swat;
            return picked;
        }

        public static string Label(CityRole role, int heat, bool majorRaid)
        {
            if (role == CityRole.Investigator && RoleRules.CanDeploySwat(heat, majorRaid)) return "SWAT";
            switch (role)
            {
                case CityRole.Crew: return "CREW";
                case CityRole.Investigator: return "INVESTIGATOR";
                case CityRole.BusDriver: return "BUS DRIVER";
                case CityRole.CabDriver: return "CAB DRIVER";
                case CityRole.Ems: return "EMS";
                case CityRole.Mechanic: return "MECHANIC";
                default: return "SHIFT";
            }
        }

        public static string CrewLabel(CrewId crew)
        {
            switch (crew)
            {
                case CrewId.Red: return "RED";
                case CrewId.Blue: return "BLUE";
                case CrewId.Orange: return "ORANGE";
                case CrewId.Gold: return "GOLD";
                default: return "CREW";
            }
        }

        /// <summary>Short name under the objective beam.</summary>
        public static string BeamLabel(CityRole role, CrewId crew)
        {
            switch (role)
            {
                case CityRole.Crew: return CrewLabel(crew) + " BLOCK";
                case CityRole.Swat: return "CALL";
                case CityRole.BusDriver: return "STOP";
                case CityRole.Investigator: return "CASE";
                case CityRole.CabDriver: return "FARE";
                case CityRole.Ems: return "PATIENT";
                case CityRole.Mechanic: return "WRECK";
                default: return "SHIFT";
            }
        }

        /// <summary>Meters from the city spawn, on the street, where the beam points.</summary>
        public static Vector3 Offset(CityRole role)
        {
            switch (role)
            {
                case CityRole.Crew: return new Vector3(0f, 0f, 24f);
                case CityRole.Swat: return new Vector3(16f, 0f, 10f);
                case CityRole.BusDriver: return new Vector3(0f, 0f, 40f);
                case CityRole.Investigator: return new Vector3(16f, 0f, 10f);
                case CityRole.CabDriver: return new Vector3(0f, 0f, 32f);
                case CityRole.Ems: return new Vector3(-16f, 0f, 12f);
                case CityRole.Mechanic: return new Vector3(12f, 0f, 28f);
                default: return new Vector3(0f, 0f, 20f);
            }
        }
    }
}
