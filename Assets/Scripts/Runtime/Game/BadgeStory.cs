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

    /// <summary>Shows the chapter cards over the city: the brief when a chapter starts, the captain's word when it is done.</summary>
    public class BadgeRun : MonoBehaviour
    {
        enum At { Start, Working, Done, Leaving }
        At at = At.Start;
        /// <summary>Real seconds the last job's own scene gets before the card comes up.</summary>
        const float Breath = 2.6f;
        float wait = 0.8f;
        /// <summary>Frames of play before the first card: a card holds the clock, and a body that has not taken a pose yet would stand with its arms out behind it.</summary>
        int settle = 30;

        void Update()
        {
            if (!BadgeStory.Active || StoryCard.Showing || at == At.Leaving) return;
            var s = BadgeStory.Save;
            if (JobStage.Active || GameSession.Instance == null || GameSession.Instance.IsDown) { wait = Mathf.Max(wait, 0.6f); return; }
            if (BadgeFile.Complete(s) && at != At.Done) { at = At.Done; wait = Breath; }
            if (at == At.Working) return;
            // the frame that loaded the city is seconds long and is not time anybody saw
            if (settle > 0) settle--;
            if ((wait -= Mathf.Min(Time.unscaledDeltaTime, 0.1f)) > 0f || settle > 0) return;
            if (at == At.Start)
            {
                if (BadgeFile.Finished(s)) { at = At.Working; if (!s.Ended) End(s); return; }
                Brief(s);
                return;
            }
            var c = BadgeFile.Now(s);
            int last = BadgeFile.Chapters.Length - 1;
            string next = s.Chapter >= last ? "GO HOME" : BadgeFile.Chapters[s.Chapter + 1].Rank != c.Rank ? "REPORT TO " + BadgeRank.Name(BadgeFile.Chapters[s.Chapter + 1].Rank) : "NEXT CHAPTER";
            StoryCard.Show(StoryCard.Blue, "CHAPTER " + (s.Chapter + 1) + " CLOSED", c.Title, Lines(c.Done), next, Next);
        }

        static string Lines(string[] said) => BadgeFile.Captain + ":\n" + string.Join("\n", said);

        void Brief(BadgeSave s)
        {
            var c = BadgeFile.Now(s);
            at = At.Working;
            string goals = "";
            for (int i = 0; i < c.Tasks.Length; i++) goals += "\n" + c.Tasks[i].Label + "  " + s.Count(i) + "/" + c.Tasks[i].Need;
            StoryCard.Show(StoryCard.Blue, "CHAPTER " + (s.Chapter + 1) + " OF " + BadgeFile.Chapters.Length + "   " + BadgeRank.Name(c.Rank), c.Title, Lines(c.Brief) + "\n" + goals, "START", null);
        }

        void Next()
        {
            var s = BadgeStory.Save;
            if (s == null) return;
            string was = BadgeFile.Slug(s);
            BadgeFile.Advance(s);
            BadgeStory.Store();
            if (BadgeFile.Finished(s)) { at = At.Working; End(s); return; }
            if (BadgeFile.Slug(s) != was) { at = At.Leaving; if (BadgeStory.Resume()) return; }
            at = At.Start; wait = 0.2f;
        }

        void End(BadgeSave s)
        {
            s.Ended = true;
            BadgeStory.Store();
            StoryEnding.Badge(s);
        }
    }
}
