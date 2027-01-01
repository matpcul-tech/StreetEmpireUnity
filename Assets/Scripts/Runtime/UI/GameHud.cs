// The web game's HUD (style.css #hud, main.js updateHud): top right the clock, the weapon, cash in cream,
// HEAT with five slanted bars, the red health bar and "Rep n  Turf a/b"; top left the radar (Minimap) with
// the job objective and the onboarding box under it; the big message line in the middle.
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.UI
{
    public class GameHud : MonoBehaviour
    {
        public const float ObjectiveX = 26f;
        public const float ObjectiveY = -336f;
        public const float ObjectiveW = 640f;
        public const float ObjectiveH = 70f;
        public const float DailyY = -414f;
        public const float DailyH = 128f;
        public const float OnboardingY = -552f;

        public Text cash, objective, daily, message, clock, weapon, sub, heatLabel, onboarding;
        public Image[] stars;
        public Image hpFill;
        public GameObject onboardingBox, messageBox;
        public MissionRunner mission;
        public MuggerOpening opening;
        StreetEmpire.Player.PlayerCombat combat;
        public int turfOwned = 1, turfTotal = 25;
        /// <summary>Fun audit 6: what is piled up on the blocks you hold, waiting to be walked onto and collected.</summary>
        public int turfStash;

        void Update()
        {
            ApplyLayout();
            HideHit();
            var s = GameSession.Instance; if (s == null) return;
            if (cash) cash.text = $"${Mathf.FloorToInt(s.cash)}";
            int st = s.Stars;
            for (int i = 0; i < stars.Length; i++) if (stars[i]) stars[i].sprite = HudArt.Bar(i < st);
            if (heatLabel) heatLabel.color = new Color(0.96f, 0.9f, 0.77f, st > 0 ? 1f : 0.85f);
            if (clock)
            {
                float h = GameClock.Hour;   // the same clock the sun follows (DayCycle)
                clock.text = $"{Mathf.FloorToInt(h):00}:{Mathf.FloorToInt(h % 1f * 60f):00}";
            }
            if (weapon) { if (combat == null && s.player != null) combat = s.player.GetComponent<StreetEmpire.Player.PlayerCombat>(); weapon.text = (Peace.On ? "" : combat != null ? combat.Weapon.ToUpperInvariant() : "FISTS") + (s.playerHealth != null && s.playerHealth.armor >= 1f ? "   ARMOR " + Mathf.CeilToInt(s.playerHealth.armor) : ""); }
            if (hpFill && s.playerHealth) hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(s.playerHealth.hp / s.playerHealth.max), 1f);
            bool crew = PlayingShift.IsCrew();
            if (sub) sub.text = crew
                ? $"Rep {s.rep}   Turf {turfOwned}/{turfTotal}" + (turfStash >= 10 ? $"   Stash ${turfStash}" : "")
                : $"Rep {s.rep}";
            // one Unc prompt: while the onboarding box says "Talk to Unc", the objective line stays empty.
            // Other shifts do not get the crew job line at all.
            if (objective) objective.text = crew && mission != null && !(opening != null && opening.Step == 1) ? mission.Objective : "";
            if (onboarding)
            {
                string step = crew && opening != null ? opening.StepText : "";
                onboarding.text = step;
                if (onboardingBox) onboardingBox.SetActive(step.Length > 0);
            }
            if (message)
            {
                message.text = s.Message;
                message.color = s.Message.StartsWith("BUSTED") || s.Message.StartsWith("WASTED") ? new Color(1f, 0.3f, 0.25f) : new Color32(0xff, 0xcc, 0x66, 255);
                if (messageBox) messageBox.SetActive(!string.IsNullOrEmpty(s.Message));
            }
        }

        public void ApplyLayout() => NudgeLeft();

        /// <summary>The shift's own goals, drawn under the job line. A prompt for another shift is dropped.</summary>
        public void ShowShift(string goals, string prompt)
        {
            if (daily == null) return;
            if (!string.IsNullOrEmpty(prompt) && !StreetEmpire.Sim.Jobs.ShiftGate.Allows(PlayingShift.Role(), prompt)) prompt = "";
            if (string.IsNullOrEmpty(goals)) daily.text = prompt ?? "";
            else if (string.IsNullOrEmpty(prompt)) daily.text = goals;
            else daily.text = goals + "\n" + prompt;
        }

        Transform hit;
        /// <summary>No HIT button while nobody fights (Peace).</summary>
        void HideHit()
        {
            if (hit == null)
            {
                var canvas = GetComponentInParent<Canvas>(); if (canvas == null) return;
                foreach (var t in canvas.rootCanvas.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Hit" && t.parent != null && t.parent.name == "FootButtons") { hit = t; break; }
                if (hit == null) { hit = transform; return; }   // this canvas has none: stop looking
            }
            if (hit != transform && hit.gameObject.activeSelf == Peace.On) hit.gameObject.SetActive(!Peace.On);
        }

        void NudgeLeft()
        {
            var canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            float inset = ObjectiveX;
            if (scale > 0.01f)
            {
                float pad = Screen.safeArea.xMin / scale;
                if (pad + 12f > inset) inset = pad + 12f;
            }
            Move(objective, inset, ObjectiveY, ObjectiveW, ObjectiveH);
            Move(daily, inset, DailyY, ObjectiveW, DailyH);
            if (onboardingBox != null && onboardingBox.transform is RectTransform box)
                box.anchoredPosition = new Vector2(inset - 2f, OnboardingY);
        }

        static void Move(Text text, float x, float y, float w, float h)
        {
            if (text == null) return;
            var r = text.rectTransform;
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }
    }
}
