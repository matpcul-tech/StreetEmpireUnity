// Which bed the soundtrack should play. His songs are the car radio and nothing else (Matthew, Jan 1, as in the web game):
// nine King Rando songs in one shuffled playlist, see MusicPlaylist, in a chase too. Everywhere else an instrumental plays by
// place and hour. Three more songs (Juicy Bootie, Snitches, Arm and Hammer) stay out until the Meshy awards are judged: the
// contest bars sexual and violent content and other people's brands.
using StreetEmpire.City;

namespace StreetEmpire.Audio
{
    public enum MusicBed { Menu, DayFoot, Night, Chase, Radio }

    public static class MusicScore
    {
        public const float CrossfadeSeconds = 1.75f;

        public const string Hook = "kingrando_01_hook";
        public const string FameGameWhiplash = "kingrando_02_fame_game_whiplash";
        public const string ClubbinAndPoppin = "kingrando_03_clubbin_and_poppin";
        public const string WeInTheClub = "kingrando_04_we_in_the_club";
        public const string ClickBeTight = "kingrando_05_click_be_tight";
        public const string BounceThat = "kingrando_06_bounce_that";
        public const string DropItLow = "kingrando_07_drop_it_low";
        public const string Untitled = "kingrando_08_untitled";
        public const string BrohoodWars = "kingrando_09_brohood_wars";

        public const string PalmCity = "street_empire_01_west_coast_trap";
        public const string AfterDark = "street_empire_02_cinematic_trap";
        public const string SunsetCruise = "street_empire_03_gfunk_cruise";
        public const string NightBlocks = "street_empire_04_gritty_drill";
        public const string TakeTheCity = "street_empire_05_anthem_bounce";

        /// <summary>The radio: every King Rando song in the game.</summary>
        public static readonly string[] PlaylistIds =
        {
            Hook, FameGameWhiplash, ClubbinAndPoppin, WeInTheClub, ClickBeTight, BounceThat, DropItLow, Untitled, BrohoodWars
        };

        /// <summary>The instrumentals. Each loops for as long as its bed lasts.</summary>
        public static readonly string[] BedIds = { PalmCity, AfterDark, SunsetCruise, NightBlocks, TakeTheCity };

        public static bool NightAt(float hour) => hour < DayCycle.SunriseHour || hour > DayCycle.SunsetHour;

        /// <summary>A car with its radio on plays the radio, wanted or not. Otherwise wanted takes over.</summary>
        public static MusicBed Pick(bool menu, bool wanted, bool inVehicle, bool radioOn, bool night)
        {
            if (menu) return MusicBed.Menu;
            if (inVehicle && radioOn) return MusicBed.Radio;
            if (wanted) return MusicBed.Chase;
            if (night) return MusicBed.Night;
            return MusicBed.DayFoot;
        }

        /// <summary>Only the radio plays from the shuffled playlist.</summary>
        public static bool UsesPlaylist(MusicBed bed) => bed == MusicBed.Radio;

        /// <summary>The instrumental for a bed, or null for the radio. The day moves through three of them.</summary>
        public static string BedClip(MusicBed bed, float hour)
        {
            if (bed == MusicBed.Radio) return null;
            if (bed == MusicBed.Chase) return NightBlocks;
            if (bed == MusicBed.Night) return AfterDark;
            if (bed == MusicBed.Menu || hour < 11f) return PalmCity;
            return hour < 15f ? TakeTheCity : SunsetCruise;
        }

        public static string TitleOf(string clipId)
        {
            switch (clipId)
            {
                case Hook: return "Hook (Chorus)";
                case FameGameWhiplash: return "Fame Game Whiplash";
                case ClubbinAndPoppin: return "Clubbin and Poppin";
                case WeInTheClub: return "We in the Club";
                case ClickBeTight: return "Click Be Tight";
                case BounceThat: return "Bounce That";
                case DropItLow: return "Drop It Low";
                case Untitled: return "King Rando Track 8";
                case BrohoodWars: return "Brohood Wars";
                case PalmCity: return "Palm City";
                case AfterDark: return "After Dark";
                case SunsetCruise: return "Sunset Cruise";
                case NightBlocks: return "Night Blocks";
                case TakeTheCity: return "Take the City";
                default: return clipId ?? "";
            }
        }
    }
}
