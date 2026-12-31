// King Rando soundtrack with a 1.75 s crossfade and no hard cuts. Two streaming sources swap roles.
// The title screen plays "Hook (Chorus)". On foot by day or night, while wanted or in a chase, and on
// the car radio, the 12 King Rando songs play as one shuffled playlist: each song plays through once,
// no song repeats until all 12 have played, and never the same song twice in a row.
// Changing state in play does not cut a song; the next song comes when the current one ends.
// The radio NEXT TRACK button (or N) skips to the next song in the playlist.
// There is no mixer in this project, so music ducks on the source while a clip or job shot is up.
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StreetEmpire.Audio
{
    [DefaultExecutionOrder(40)]
    public class MusicManager : MonoBehaviour
    {
        public const string NextButtonName = "Radio Next Button";
        public const string RadioButtonName = "Radio Power Button";
        const string Tag = "[Music] ";
        const float DuckVideo = 0f;
        const float DuckShot = 0.22f;

        public static MusicManager Instance { get; private set; }
        /// <summary>PlayMode tests leave this off so the long songs stay out of the town tests' memory.</summary>
        public static bool Allow = true;
        public MusicBed CurrentBed { get; private set; } = MusicBed.Menu;
        public string CurrentClipId { get; private set; } = "";
        public bool RadioOn { get; private set; } = true;
        public int RadioIndex { get; private set; }

        AudioSource a, b;
        AudioSource live, idle;
        string liveId = "";
        float fade, fadeFromLive, fadeFromIdle;
        bool fading;
        VehicleUser user;
        GameObject nextButton, radioButton;
        Text radioLabel;
        bool clipsWarned;
        readonly MusicPlaylist playlist = new MusicPlaylist(MusicScore.PlaylistIds);
        bool skipRequested;
        bool pausedByApp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (Instance != null) return;
            if (ServerLaunch.IsDedicated) return;
            if (!Allow || Application.isBatchMode) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            a = MakeSource("Music A");
            b = MakeSource("Music B");
            live = a;
            idle = b;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource MakeSource(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.priority = 64;
            src.volume = 0f;
            src.dopplerLevel = 0f;
            return src;
        }

        void Update()
        {
            ReadRadioKeys();
            var want = DesiredBed();
            CurrentBed = want;
            string id = ChooseClip(want);
            if (!string.IsNullOrEmpty(id) && (id != liveId || RestartSameSong)) BeginCrossfade(id);
            RestartSameSong = false;
            CurrentClipId = liveId;
            TickFade();
            ApplyVolumes();
            SyncRadioHud();
        }

        bool RestartSameSong;

        /// <summary>Pick what should play now, or null to keep the current song playing through.</summary>
        string ChooseClip(MusicBed want)
        {
            if (want == MusicBed.Menu)
            {
                skipRequested = false;
                // The menu song repeats with a crossfade when it ends.
                if (liveId == MusicScore.MenuClip && (NearEnd() || SongStopped())) { RestartSameSong = true; return MusicScore.MenuClip; }
                return MusicScore.MenuClip;
            }
            if (string.IsNullOrEmpty(liveId))
            {
                skipRequested = false;
                return playlist.Next();
            }
            if (skipRequested)
            {
                skipRequested = false;
                // NEXT TRACK only changes the song while the radio is playing in a car.
                if (want == MusicBed.Radio) return playlist.Next();
            }
            // Coming back from the menu, the menu song keeps playing through if it is still going.
            if (NearEnd() || SongStopped()) return playlist.Next();
            return null;
        }

        bool NearEnd()
        {
            if (fading || live == null || live.clip == null || pausedByApp) return false;
            if (!live.isPlaying) return false;
            float left = live.clip.length - live.time;
            return left <= MusicScore.CrossfadeSeconds;
        }

        bool SongStopped()
        {
            // A non looping song that ran out: not playing, and the play head is back at the start.
            if (fading || live == null || live.clip == null || pausedByApp || Application.isBatchMode) return false;
            return !live.isPlaying && live.time <= 0.01f && liveHeardPlaying;
        }

        bool liveHeardPlaying;

        MusicBed DesiredBed()
        {
            bool menu = IsMenu();
            var session = GameSession.Instance;
            bool wanted = session != null && session.Stars > 0;
            if (user == null && session != null && session.player != null)
                user = session.player.GetComponent<VehicleUser>();
            if (user == null) user = FindFirstObjectByType<VehicleUser>();
            bool inVehicle = user != null && user.Car != null;
            bool night = MusicScore.NightAt(GameClock.Hour);
            return MusicScore.Pick(menu, wanted, inVehicle, RadioOn, night);
        }

        static bool IsMenu()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "Boot") return true;
            return FindFirstObjectByType<TitleScreen>() != null && GameSession.Instance == null;
        }

        void BeginCrossfade(string id)
        {
            var clip = Load(id);
            if (clip == null) return;
            // Remember the menu song so the first gameplay pick is not the same song right after it.
            if (CurrentBed == MusicBed.Menu) playlist.NotePlayed(id);
            liveHeardPlaying = false;
            if (string.IsNullOrEmpty(liveId) || live.clip == null)
            {
                live.clip = clip;
                live.loop = false;
                if (!Application.isBatchMode) live.Play();
                liveId = id;
                fading = false;
                live.volume = TargetGain();
                idle.volume = 0f;
                Debug.Log(Tag + "play " + MusicScore.TitleOf(id));
                return;
            }
            idle.clip = clip;
            idle.loop = false;
            idle.volume = 0f;
            if (!Application.isBatchMode) idle.Play();
            fade = 0f;
            fadeFromLive = live.volume;
            fadeFromIdle = 0f;
            fading = true;
            liveId = id;
            Debug.Log(Tag + "crossfade to " + MusicScore.TitleOf(id) + " (" + CurrentBed + ")");
        }

        void TickFade()
        {
            if (live != null && live.isPlaying) liveHeardPlaying = true;
            if (!fading) return;
            fade += Time.unscaledDeltaTime / MusicScore.CrossfadeSeconds;
            if (fade < 1f) return;
            fade = 1f;
            fading = false;
            live.Stop();
            live.clip = null;
            var swap = live;
            live = idle;
            idle = swap;
            idle.volume = 0f;
        }

        void ApplyVolumes()
        {
            float target = TargetGain();
            if (!fading)
            {
                live.volume = target;
                idle.volume = 0f;
                return;
            }
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fade));
            // Incoming source is idle until the swap at the end of the fade.
            idle.volume = Mathf.Lerp(fadeFromIdle, target, t);
            live.volume = Mathf.Lerp(fadeFromLive, 0f, t);
        }

        float TargetGain()
        {
            float duck = 1f;
            if (OpeningVideo.Blocking || JobVideo.Blocking) duck = DuckVideo;
            else if (JobCutscene.Blocking) duck = DuckShot;
            return MusicVolume.Gain * duck;
        }

        AudioClip Load(string id)
        {
            var clip = Resources.Load<AudioClip>("Music/" + id);
            if (clip == null && !clipsWarned)
            {
                clipsWarned = true;
                Debug.LogWarning(Tag + "missing clip Music/" + id);
            }
            return clip;
        }

        void ReadRadioKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.nKey.wasPressedThisFrame) SkipRadio();
            if (kb.rKey.wasPressedThisFrame) ToggleRadio();
        }

        public void SkipRadio()
        {
            if (!RadioOn) RadioOn = true;
            RadioIndex++;
            skipRequested = true;
        }

        public void ToggleRadio()
        {
            RadioOn = !RadioOn;
        }

        void SyncRadioHud()
        {
            bool driving = CurrentBed == MusicBed.Radio || (user != null && user.Car != null && GameSession.Instance != null);
            if (!driving)
            {
                if (nextButton != null) nextButton.SetActive(false);
                if (radioButton != null) radioButton.SetActive(false);
                return;
            }
            EnsureRadioHud();
            if (nextButton != null) nextButton.SetActive(true);
            if (radioButton != null)
            {
                radioButton.SetActive(true);
                if (radioLabel != null) radioLabel.text = RadioOn ? "RADIO ON" : "RADIO OFF";
            }
        }

        void EnsureRadioHud()
        {
            if (nextButton != null) return;
            var hud = GameObject.Find("HUD");
            if (hud == null) return;
            nextButton = MakeHudButton(hud.transform, NextButtonName, new Vector2(-86f, 36f), "NEXT TRACK", SkipRadio);
            radioButton = MakeHudButton(hud.transform, RadioButtonName, new Vector2(86f, 36f), RadioOn ? "RADIO ON" : "RADIO OFF", ToggleRadio);
            radioLabel = radioButton.GetComponentInChildren<Text>();
        }

        static GameObject MakeHudButton(Transform hud, string name, Vector2 pos, string text, UnityEngine.Events.UnityAction click)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(hud, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(160f, 52f);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.45f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(click);
            var labelGo = new GameObject("Label", typeof(RectTransform));
            var lr = (RectTransform)labelGo.transform;
            lr.SetParent(r, false);
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = Vector2.zero;
            lr.offsetMax = Vector2.zero;
            var t = labelGo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 22;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            t.text = text;
            return go;
        }

        void OnApplicationPause(bool paused)
        {
            if (Application.isBatchMode) return;
            pausedByApp = paused;
            if (paused) { a.Pause(); b.Pause(); }
            else { if (a.clip != null) a.UnPause(); if (b.clip != null) b.UnPause(); }
        }
    }
}
