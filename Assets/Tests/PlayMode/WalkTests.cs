// Every pedestrian model walks on the spot: its lean, how far its face tips up, and how bent the carrying knee is. The
// spine is straightened after the Animator (NpcBody), and the head must not ride it back to look at the sky.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class WalkTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator EveryPedestrianWalksUprightLookingAhead()
        {
            MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var life = TownLife.Instance; Assert.IsNotNull(life, "town life"); Assert.Greater(life.templates.Length, 0);
            var player = GameObject.FindGameObjectWithTag("Player");
            GameClock.Frozen = true; GameClock.FrozenHour = 14f;
            // a clear straight on the road beside the start
            Vector3 from = player.transform.position + new Vector3(2f, 0.05f, 3f), dir = Vector3.right;
            float worstUp = -99, worstDown = 99, worstBack = 99, worstFwd = -99; string upWho = "", backWho = "", kneeWho = ""; float worstKnee = 0;
            for (int i = 0; i < life.templates.Length; i++)
            {
                var tpl = life.templates[i]; if (tpl == null) continue;
                var who = Object.Instantiate(tpl, from, Quaternion.LookRotation(dir)); who.name = "Walker " + i; who.SetActive(true);
                var townie = who.GetComponent<Townie>(); if (townie != null) Object.DestroyImmediate(townie);
                var body = who.GetComponent<NpcBody>(); Assert.IsNotNull(body, tpl.name + " has a body");
                body.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                float t = 0, lean = 0, leanMin = 99, leanMax = -99, pitch = 0, pitchMax = -99, pitchMin = 99, ridden = 0, knee = 0, kneeMax = 0; int n = 0;
                while (t < 3.2f)
                {
                    // walking on the spot: the walk loop at its own pace, wherever the ground would let him go
                    body.animator.SetFloat("Speed", 1.8f); body.animator.speed = 1f; t += Time.deltaTime; yield return null;
                    if (t < 1.2f) continue;
                    lean += body.Lean; leanMin = Mathf.Min(leanMin, body.Lean); leanMax = Mathf.Max(leanMax, body.Lean);
                    pitch += body.HeadPitch; pitchMax = Mathf.Max(pitchMax, body.HeadPitch); pitchMin = Mathf.Min(pitchMin, body.HeadPitch); ridden += body.HeadPitchRidden; n++;
                    float carry = Mathf.Min(LegEase.Knee(body.animator, true), LegEase.Knee(body.animator, false));
                    knee += carry; kneeMax = Mathf.Max(kneeMax, carry);
                }
                lean /= n; pitch /= n; ridden /= n; knee /= n;
                if (kneeMax > worstKnee) { worstKnee = kneeMax; kneeWho = tpl.name; }
                Debug.Log($"[WalkTests] {i} {tpl.name}: lean mean {lean:0.0} ({leanMin:0.0} to {leanMax:0.0}) deg forward, face tipped up mean {pitch:0.0} ({pitchMin:0.0} to {pitchMax:0.0}) deg, would be {ridden:0.0} riding the spine, carrying knee mean {knee:0.0} worst {kneeMax:0.0}");
                if (pitchMax > worstUp) { worstUp = pitchMax; upWho = tpl.name; }
                worstDown = Mathf.Min(worstDown, pitchMin);
                if (leanMin < worstBack) { worstBack = leanMin; backWho = tpl.name; }
                worstFwd = Mathf.Max(worstFwd, leanMax);
                Object.Destroy(who); yield return null;
            }
            GameClock.Frozen = false;
            Debug.Log($"[WalkTests] worst: face up {worstUp:0.0} ({upWho}), face down {worstDown:0.0}, lean back {worstBack:0.0} ({backWho}), lean forward {worstFwd:0.0}, carrying knee {worstKnee:0.0} ({kneeWho})");
            Assert.Less(worstUp, NpcBody.FaceUpMax + 4f, $"nobody walks with the face tipped at the sky ({upWho})");
            Assert.Greater(worstDown, -NpcBody.FaceDownMax - 4f, "nor staring at the ground");
            Assert.Greater(worstBack, 3f, $"a walk carries the chest ahead of the hips ({backWho})");
            Assert.Less(worstFwd, 11f, "without hunching");
            Assert.Less(worstKnee, 20f, $"the leg that carries the body is near straight, not a crouch ({kneeWho})");
        }
    }
}
