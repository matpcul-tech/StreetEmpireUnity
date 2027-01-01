// The Badge: the police side of the game (Sim/Jobs/BadgeFile.cs has the chapters). New Game asks which side; this one starts
// on patrol with no mugging and no crew. It runs on the same police shifts as SHIFTS: each paid job counts toward the
// chapter, and a chapter on another unit loads the city again in that uniform. Saved on the phone after every job.
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class BadgeStory
    {
        public const string SaveKey = "badge.story";

        static BadgeSave save;
        public static BadgeSave Save
        {
            get
            {
                if (save != null) return save;
                var json = PlayerPrefs.GetString(SaveKey, "");
                if (string.IsNullOrEmpty(json)) return null;
                try { save = JsonUtility.FromJson<BadgeSave>(json); } catch (System.Exception) { save = null; }
                return save;
            }
        }

        /// <summary>The city was entered as a chapter of the story (or after it, on the same officer).</summary>
        public static bool Active => OnlineArrival.Active && OnlineArrival.Story && Save != null;
        /// <summary>A chapter is running: the HUD shows it in place of the day's goals.</summary>
        public static bool Playing => Active && !BadgeFile.Finished(Save);
        public static bool Exists() => Save != null;

        public static void Wipe() { save = null; PlayerPrefs.DeleteKey(SaveKey); }

        public static void Store()
        {
            if (save == null) return;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
            PlayerPrefs.Save();
        }

        public static bool StartNew(bool female)
        {
            if (TitleScreen.SpawnSlug == null) return false;
            SaveGame.Wipe();
            save = new BadgeSave { Female = female };
            Store();
            return Resume();
        }

        /// <summary>Into the city in the uniform of the chapter he is on.</summary>
        public static bool Resume()
        {
            if (Save == null || TitleScreen.SpawnSlug == null) return false;
            if (!TitleScreen.SpawnSlug(BadgeFile.Slug(Save))) return false;
            OnlineArrival.Story = true;
            Debug.Log("[Badge] chapter " + (Save.Chapter + 1) + " as " + BadgeFile.Slug(Save));
            return true;
        }

        public static bool Wants(int verb) => Active && BadgeFile.Wants(Save, verb);

        public static void Note(int verb)
        {
            if (!Active) return;
            bool done = BadgeFile.Note(Save, verb);
            Store();
            if (done) Debug.Log("[Badge] chapter " + (Save.Chapter + 1) + " done");
        }

        public static string Hud() => Save == null ? "" : BadgeFile.Hud(Save);

        /// <summary>Under CONTINUE on the title.</summary>
        public static string StatusLine()
        {
            var c = Save == null ? null : BadgeFile.Now(Save);
            return c == null ? "THE BADGE   CASE CLOSED" : "THE BADGE   CHAPTER " + (Save.Chapter + 1) + " OF " + BadgeFile.Chapters.Length + "   " + c.Title;
        }
    }
}
