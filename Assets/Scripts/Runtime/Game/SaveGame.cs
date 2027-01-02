// What counts as a saved game, and how to wipe one. The title screen uses this for Continue (shown only when a save
// exists) and for New Game (asks first when a save exists, then wipes). Keys are the ones the game already writes:
// the job list (JobBoard), the turf (TurfWar), the stash finds (SideHustles), and the saved body (ProfileKey).
// The job intro clips seen per kind (JobVideo.SeenKey) go with them, so a New Game plays each clip again.
// The chosen crew goes too, so a new game does not keep the last team or the last body.
// The graphics tier is a setting, not a save.
using StreetEmpire.Boot;
using StreetEmpire.Sim;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class SaveGame
    {
        /// <summary>The offline profile JobBridge writes. A new game deletes it so the last body cannot come back.</summary>
        public const string ProfileKey = "street-job-profile";

        /// <summary>Bumped by Wipe. JobBridge drops its in-memory profile when this moves.</summary>
        public static int Generation;
        /// <summary>A save with progress in it: a job done, a block taken or rep earned. A fresh game's start state does not count.</summary>
        public static bool Exists()
        {
            if (BadgeStory.Exists()) return true;
            if (PlayerPrefs.GetInt(JobBoard.SaveKey, 0) >= 1) return true;
            var j = PlayerPrefs.GetString(TurfWar.SaveKey, "");
            if (string.IsNullOrEmpty(j)) return false;
            try
            {
                var st = JsonUtility.FromJson<TurfState>(j);
                if (st == null) return false;
                var me = st.Crew(Turf.You);
                return st.Owned(Turf.You) > 1 || st.taken > 0 || (me != null && me.rep > 0);
            }
            catch (System.Exception) { return false; }
        }

        /// <summary>Delete the save: the next scene load is a new game, not the last body or team.</summary>
        public static void Wipe()
        {
            PlayerPrefs.DeleteKey(JobBoard.SaveKey);
            PlayerPrefs.DeleteKey(TurfWar.SaveKey);
            PlayerPrefs.DeleteKey(SideHustles.StashKey);
            PlayerPrefs.DeleteKey(ProfileKey);
            BadgeStory.Wipe(); CaseDesk.Forget();
            JobVideo.ResetSeen();
            LookChoice.Clear();
            PlayerCrew.Clear();
            OnlineArrival.Clear();
            Generation++;
            PlayerPrefs.Save();
            Debug.Log("[SaveGame] wiped");
        }
    }
}
