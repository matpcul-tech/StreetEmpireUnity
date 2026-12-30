// Which bed the soundtrack should play. Open world games keep a score on foot, a radio in the car,
// and a chase layer that takes over while the player is wanted. This picks that bed from the
// title screen, the clock, the wanted stars, and whether the player is in a vehicle.
using StreetEmpire.City;

namespace StreetEmpire.Audio
{
    public enum MusicBed { Menu, DayFoot, Night, Chase, Radio }

    public static class MusicScore
    {
        public const float CrossfadeSeconds = 1.75f;
        public const string PalmCity = "street_empire_01_west_coast_trap";
        public const string AfterDark = "street_empire_02_cinematic_trap";
        public const string SunsetCruise = "street_empire_03_gfunk_cruise";
        public const string NightBlocks = "street_empire_04_gritty_drill";
        public const string TakeTheCity = "street_empire_05_anthem_bounce";

        /// <summary>In-car rotation: the two radio tracks, then Palm City and After Dark.</summary>
        public static readonly string[] RadioIds = { SunsetCruise, TakeTheCity, PalmCity, AfterDark };

        public static readonly string[] AllClipIds = { PalmCity, AfterDark, SunsetCruise, NightBlocks, TakeTheCity };

        public static bool NightAt(float hour) => hour < DayCycle.SunriseHour || hour > DayCycle.SunsetHour;

        /// <summary>Wanted takes over on foot or in a car. Radio plays only in a vehicle with the radio on.</summary>
        public static MusicBed Pick(bool menu, bool wanted, bool inVehicle, bool radioOn, bool night)
        {
            if (menu) return MusicBed.Menu;
            if (wanted) return MusicBed.Chase;
            if (inVehicle && radioOn) return MusicBed.Radio;
            if (night) return MusicBed.Night;
            return MusicBed.DayFoot;
        }

        public static string ClipId(MusicBed bed, int radioIndex)
        {
            if (bed == MusicBed.Chase) return NightBlocks;
            if (bed == MusicBed.Night) return AfterDark;
            if (bed == MusicBed.Radio) return RadioIds[Wrap(radioIndex)];
            return PalmCity;
        }

        public static string TitleOf(string clipId)
        {
            if (clipId == AfterDark) return "After Dark";
            if (clipId == SunsetCruise) return "Sunset Cruise";
            if (clipId == NightBlocks) return "Night Blocks";
            if (clipId == TakeTheCity) return "Take the City";
            return "Palm City";
        }

        public static int Wrap(int radioIndex)
        {
            int n = RadioIds.Length;
            int i = radioIndex % n;
            return i < 0 ? i + n : i;
        }

        public static int NextRadio(int radioIndex) => Wrap(radioIndex + 1);
    }
}
