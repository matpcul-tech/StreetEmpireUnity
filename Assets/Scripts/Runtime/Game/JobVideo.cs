// The lip-synced job intro clips: Assets/StreamingAssets/Jobs/job-<kind>.mp4 (1280x720 H.264/AAC, about 10 seconds, Git LFS).
// See Jobs/README.txt next to them.
//
// JobCutscene hands every intro to TryPlay first. A clip plays only when all of these hold:
//   the mission is not one of the shared-kind missions that keep the in-engine shot (NoClipIndexes, by the stable mission index
//   in jobs.json: Sal Dock Pickup, Sal Hot Cargo, Sal Gold Standard, Rook Blue Notice, Unc Run the City);
//   this is the first mission of that kind the player has started since the last New Game (the seen list, saved with the game);
//   the clip file is there and prepares in time.
// Anything else returns false (or calls fallback later, when the file turns out to be missing, will not prepare or times out) and
// JobCutscene plays the in-engine intro shot exactly as it did before. Outro and fail shots never come here.
// A tap skips; ending or skipping marks the kind seen. A retry from the seat does not call Show, so it never replays, and a kind
// that fell back to the in-engine shot is not marked seen, so the next mission of that kind tries the clip again.
//
// The picture, the probe, the player and the tap are VideoOverlay, shared with OpeningVideo (a RenderTexture shown by a full screen
// RawImage, which works under URP). This class holds the clock and the sticks for as long as the clip is up and puts them back.
// Every step logs with the prefix [JobVideo] (adb logcat -s Unity).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using StreetEmpire.Player;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(70)]
    public sealed class JobVideo : MonoBehaviour
    {
        public const string Folder = "Jobs";
        public const string SeenKey = "jobvideo.seen";
        const string Tag = "[JobVideo] ";

        public enum Phase { Off, Probing, Playing, Done }

        /// <summary>
        /// Missions that always keep the in-engine intro. They share a kind with a mission that has a clip, so the clip (made for the
        /// first of that kind) would be wrong for them. Matched by the mission's stable index in jobs.json, not by its title.
        /// 10 Blue Notice (Rook), 14 Dock Pickup (Sal), 15 Hot Cargo (Sal), 16 Gold Standard (Sal), 18 Run the City (Unc).
        /// </summary>
        public static readonly int[] NoClipIndexes = { 10, 14, 15, 16, 18 };

        /// <summary>The titles those indexes carry today. A test checks them against jobs.json, so a reorder of the list cannot move the exclusion unseen.</summary>
        public static readonly string[] NoClipTitles = { "Blue Notice", "Dock Pickup", "Hot Cargo", "Gold Standard", "Run the City" };

        /// <summary>The play build plays the clips. The test guard turns this off so those runs keep the in-engine shots.</summary>
        public static bool Allow = true;
        public static string UrlOverride;
        public static bool OverrideIsSet;
        public static void SetUrlOverride(string path) { OverrideIsSet = true; UrlOverride = path; }
        public static void ClearUrlOverride() { OverrideIsSet = false; UrlOverride = null; }

        public static JobVideo Instance { get; private set; }
        public static bool Blocking => Instance != null && (Instance.phase == Phase.Probing || Instance.phase == Phase.Playing);
        public static Phase Current => Instance != null ? Instance.phase : Phase.Off;
        public static string PlayingKind => Instance != null && Blocking ? Instance.kind : "";
        /// <summary>Clips that reached the picture (played to the end or skipped), since the game started.</summary>
        public static int Plays { get; private set; }
        /// <summary>Times a clip could not play and the in-engine intro was used instead.</summary>
        public static int Fallbacks { get; private set; }

        public static string RelativePath(string kind) => Folder + "/job-" + kind + ".mp4";

        public static string DefaultFileUrl(string kind)
        {
            var root = Application.streamingAssetsPath ?? "";
            var rel = RelativePath(kind);
            if (Application.platform == RuntimePlatform.WebGLPlayer || root.Contains("://"))
                return root.TrimEnd('/') + "/" + rel;
            return new Uri(Path.Combine(root, rel)).AbsoluteUri;
        }

        // ---- the seen list: one entry per kind, kept in memory, and saved with the game when this build saves ----
        static HashSet<string> seen;

        static HashSet<string> Seen()
        {
            if (seen != null) return seen;
            seen = new HashSet<string>();
            if (TurfWar.Persist)
            {
                var raw = PlayerPrefs.GetString(SeenKey, "");
                foreach (var k in raw.Split(',')) if (JobCutscene.Known(k)) seen.Add(k);
            }
            return seen;
        }

        public static bool IsSeen(string kind) => kind != null && Seen().Contains(kind);

        public static void MarkSeen(string kind)
        {
            if (!JobCutscene.Known(kind)) return;
            if (!Seen().Add(kind)) return;
            if (TurfWar.Persist)
            {
                PlayerPrefs.SetString(SeenKey, string.Join(",", seen));
                PlayerPrefs.Save();
            }
            Debug.Log(Tag + "seen " + kind + " (" + seen.Count + " of " + JobCutscene.Kinds.Length + ")");
        }

        /// <summary>New Game: every kind plays its clip again. Clears memory and the saved list.</summary>
        public static void ResetSeen()
        {
            seen = new HashSet<string>();
            PlayerPrefs.DeleteKey(SeenKey);
            Debug.Log(Tag + "seen list reset");
        }

        /// <summary>Forget the in-memory list only (the next read loads it again). For tests.</summary>
        public static void DropMemory() { seen = null; }

        public static bool Excluded(MissionData m)
        {
            if (m == null) return false;
            for (int i = 0; i < NoClipIndexes.Length; i++) if (NoClipIndexes[i] == m.index) return true;
            return false;
        }

        /// <summary>True when a clip would be tried for this mission now (not whether the file is there).</summary>
        public static bool Wants(MissionData m) => m != null && Allow && JobCutscene.Known(m.kind) && !Excluded(m) && !IsSeen(m.kind);

        MissionData job;
        string kind = "";
        Phase phase = Phase.Off;
        VideoOverlay overlay;
        Action fallback;
        PlayerMotor player;
        float savedScale = 1f;
        bool savedInput = true, locked;

        /// <summary>
        /// Takes the intro when a clip is to play. True: the clip has the screen (or is being looked for), and when it
        /// cannot play fallback runs once, so the caller can start the in-engine shot. False: nothing was taken, the caller plays the in-engine shot now.
        /// </summary>
        public static bool TryPlay(MissionData m, Action fallback)
        {
            if (m == null) return false;
            if (!Allow) return false;
            if (!JobCutscene.Known(m.kind)) return false;
            if (Peace.NoClip(m.kind)) { Debug.Log(Tag + "no clip for " + m.title + " in the contest build, the in-engine intro stays"); return false; }
            if (Excluded(m)) { Debug.Log(Tag + "no clip for " + m.title + " (#" + m.index + "), the in-engine intro stays"); return false; }
            if (IsSeen(m.kind)) { Debug.Log(Tag + "already seen " + m.kind + ", the in-engine intro plays for " + m.title); return false; }
            if (Blocking || OpeningVideo.Blocking) return false;
            var inst = Ensure();
            return inst.Begin(m, fallback);
        }

        static JobVideo Ensure()
        {
            if (Instance != null) return Instance;
            return new GameObject("Job Video").AddComponent<JobVideo>();
        }

        /// <summary>Drop a clip without marking it seen and without running fallback. Used when a job is cleaned up.</summary>
        public static void Abort()
        {
            if (Instance == null || !Blocking) return;
            Debug.Log(Tag + "aborted");
            Instance.End(false, false);
        }

        /// <summary>A tap, or a test, skips the clip.</summary>
        public static void Skip()
        {
            if (Instance == null || !Blocking) return;
            Debug.Log(Tag + "skip");
            Instance.End(true, false);
        }

        /// <summary>The clip reached the end (tests call this; a player build gets it from the video player).</summary>
        public static void NotifyEnded() { if (Instance != null && Instance.phase == Phase.Playing) Instance.overlay.NotifyEnded(); }

        /// <summary>The clip could not play (tests call this for a prepare failure or timeout). The in-engine intro starts instead.</summary>
        public static void NotifyFailed(string reason) { if (Instance != null && Instance.phase == Phase.Playing) Instance.overlay.NotifyFailed(reason); }

        /// <summary>Phone background: pause the clip, keep the game held. The clip comes back with the app.</summary>
        public static void NotifyAppPause(bool paused) { if (Instance != null && Instance.phase == Phase.Playing) Instance.overlay.Pause(paused); }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            overlay = new VideoOverlay(this, Tag, 82);
            overlay.Ended += () => { if (phase == Phase.Playing) End(true, false); };
            overlay.TapSkipped += () => { if (phase == Phase.Playing) End(true, false); };
            overlay.Failed += reason => { Debug.Log(Tag + "falling back to the in-engine intro: " + reason); End(false, true); };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (locked) Unlock();
            overlay?.Close();
        }

        void OnApplicationPause(bool paused) { if (!Application.isBatchMode) NotifyAppPause(paused); }
        void OnApplicationFocus(bool focus) { if (!Application.isBatchMode) NotifyAppPause(!focus); }

        void Update() { if (phase == Phase.Playing) overlay.Tick(); }

        bool Begin(MissionData m, Action onFallback)
        {
            string url;
            bool needProbe = false;
            if (OverrideIsSet)
            {
                if (string.IsNullOrEmpty(UrlOverride) || !File.Exists(UrlOverride))
                {
                    Debug.Log(Tag + "no clip at the test override for " + m.kind + ", the in-engine intro plays");
                    Fallbacks++;
                    return false;
                }
                url = new Uri(UrlOverride).AbsoluteUri;
            }
            else
            {
                var root = Application.streamingAssetsPath ?? "";
                url = DefaultFileUrl(m.kind);
                if (Application.platform == RuntimePlatform.WebGLPlayer || root.Contains("://")) needProbe = true;
                else if (!File.Exists(Path.Combine(root, RelativePath(m.kind))))
                {
                    Debug.Log(Tag + "no clip at " + Path.Combine(root, RelativePath(m.kind)) + ", the in-engine intro plays");
                    Fallbacks++;
                    return false;
                }
            }
            job = m; kind = m.kind; fallback = onFallback;
            Lock();
            Debug.Log(Tag + "intro for " + m.title + " (#" + m.index + ", " + kind + ") platform=" + Application.platform + " probe=" + needProbe);
            if (needProbe)
            {
                phase = Phase.Probing;
                StartCoroutine(ProbeThenBegin(url));
            }
            else
            {
                phase = Phase.Playing;
                overlay.Begin(url);
            }
            return true;
        }

        IEnumerator ProbeThenBegin(string url)
        {
            bool? found = null;
            yield return overlay.Probe(url, r => found = r);
            if (phase != Phase.Probing) yield break;   // dropped while asking
            if (found != true)
            {
                Debug.Log(Tag + "no clip at " + RelativePath(kind) + ", the in-engine intro plays");
                End(false, true);
                yield break;
            }
            phase = Phase.Playing;
            overlay.Begin(url);
        }

        /// <summary>Takes the picture down and gives back the clock and the sticks. played: it reached the picture, so the kind is marked seen. useFallback: start the in-engine shot.</summary>
        void End(bool played, bool useFallback)
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            var kindNow = kind;
            var then = fallback;
            fallback = null;
            phase = Phase.Done;
            overlay.Close();
            Unlock();
            if (played)
            {
                Plays++;
                MarkSeen(kindNow);
                Debug.Log(Tag + "done " + kindNow);
            }
            if (useFallback)
            {
                Fallbacks++;
                then?.Invoke();
            }
        }

        void Lock()
        {
            if (locked) return;
            savedScale = Time.timeScale;
            player = GameSession.Instance != null ? GameSession.Instance.player : null;
            if (player != null) savedInput = player.inputEnabled;
            Time.timeScale = 0f;
            if (player != null) player.inputEnabled = false;
            locked = true;
        }

        void Unlock()
        {
            if (!locked) return;
            locked = false;
            // a scale of 0 is never put back as 0, so a clip cannot leave the town stuck
            Time.timeScale = savedScale > 0f ? savedScale : 1f;
            if (player != null)
            {
                var s = GameSession.Instance;
                if (s == null || !s.IsDown) player.inputEnabled = savedInput;
            }
        }
    }
}
