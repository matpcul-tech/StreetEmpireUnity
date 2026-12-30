// Music volume kept between runs. The title Settings page cycles it, the same way graphics quality cycles.
using UnityEngine;

namespace StreetEmpire.Audio
{
    public static class MusicVolume
    {
        public const string Key = "music.volume";
        public const int Full = 0, High = 1, Low = 2, Off = 3;
        /// <summary>Score sits under speech and effects. Full is already below a typical SFX peak.</summary>
        public const float BaseGain = 0.46f;

        public static int Level => Clamp(PlayerPrefs.GetInt(Key, High));

        public static int Clamp(int level) => level < Full || level > Off ? High : level;

        public static int Next(int level) => Clamp(level) == Off ? Full : Clamp(level) + 1;

        public static float GainOf(int level)
        {
            switch (Clamp(level))
            {
                case Full: return BaseGain;
                case High: return BaseGain * 0.7f;
                case Low: return BaseGain * 0.4f;
                default: return 0f;
            }
        }

        public static float Gain => GainOf(Level);

        public static string LabelOf(int level)
        {
            switch (Clamp(level))
            {
                case Full: return "MUSIC 100%";
                case High: return "MUSIC 70%";
                case Low: return "MUSIC 40%";
                default: return "MUSIC OFF";
            }
        }

        public static string Label => LabelOf(Level);

        public static void Cycle()
        {
            PlayerPrefs.SetInt(Key, Next(Level));
            PlayerPrefs.Save();
        }
    }
}
