// Which bed the soundtrack should play. The title screen plays King Rando's "Hook (Chorus)".
// Everywhere else in play (on foot by day or night, wanted or chase, and the car radio) plays from
// the 12 King Rando songs as one shuffled playlist, see MusicPlaylist.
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
        public const string JuicyBootie = "kingrando_10_juicy_bootie";
        public const string Snitches = "kingrando_11_snitches";
        public const string ArmAndHammer = "kingrando_12_arm_and_hammer";

        /// <summary>The title screen song.</summary>
        public const string MenuClip = Hook;

        /// <summary>Every song in the game. Gameplay draws from all 12.</summary>
        public static readonly string[] AllClipIds =
        {
            Hook, FameGameWhiplash, ClubbinAndPoppin, WeInTheClub,
            ClickBeTight, BounceThat, DropItLow, Untitled, BrohoodWars, JuicyBootie, Snitches, ArmAndHammer
        };

        /// <summary>The gameplay pool: all 12 songs, shared by foot, night, chase, and radio.</summary>
        public static readonly string[] PlaylistIds = AllClipIds;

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

        /// <summary>True for every bed that plays from the shuffled gameplay playlist.</summary>
        public static bool UsesPlaylist(MusicBed bed) => bed != MusicBed.Menu;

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
                case DropItLow: return "Drop It Low (Cover)";
                case Untitled: return "King Rando Track 8";
                case BrohoodWars: return "Brohood Wars";
                case JuicyBootie: return "Juicy Bootie";
                case Snitches: return "Snitches";
                case ArmAndHammer: return "Arm and Hammer";
                default: return clipId ?? "";
            }
        }
    }
}
