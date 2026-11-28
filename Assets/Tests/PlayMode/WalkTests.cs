// Every pedestrian model walks past a camera: its lean, how far its face tips up, and a photo from the side. The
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
            var camGo = new GameObject("Walk cam"); var cam = camGo.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 38f;
            var rt = new RenderTexture(640, 360, 24); var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
            // a clear straight on the road beside the start
            Vector3 from = player.transform.position + new Vector3(2f, 0.05f, 3f), dir = Vector3.right;
            float worstUp = -99, worstDown = 99, worstBack = 99, worstFwd = -99; string upWho = "", backWho = "";
            for (int i = 0; i < life.templates.Length; i++)
            {
                var tpl = life.templates[i]; if (tpl == null) continue;
                var who = Object.Instantiate(tpl, from, Quaternion.LookRotation(dir)); who.name = "Walker " + i; who.SetActive(true);
                var townie = who.GetComponent<Townie>(); if (townie != null) Object.DestroyImmediate(townie);
                var body = who.GetComponent<NpcBody>(); Assert.IsNotNull(body, tpl.name + " has a body");
                body.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                float t = 0, lean = 0, leanMin = 99, leanMax = -99, pitch = 0, pitchMax = -99, pitchMin = 99, ridden = 0; int n = 0;
                while (t < 3.2f)
                {
                    // walking on the spot: the walk loop at its own pace, wherever the ground would let him go
                    body.animator.SetFloat("Speed", 1.8f); body.animator.speed = 1f; t += Time.deltaTime; yield return null;
                    if (t < 1.2f) continue;
                    lean += body.Lean; leanMin = Mathf.Min(leanMin, body.Lean); leanMax = Mathf.Max(leanMax, body.Lean);
                    pitch += body.HeadPitch; pitchMax = Mathf.Max(pitchMax, body.HeadPitch); pitchMin = Mathf.Min(pitchMin, body.HeadPitch); ridden += body.HeadPitchRidden; n++;
                    if (n == 40)
                    {
                        // the bones still hold last frame's finished pose here (coroutines resume before this frame's Animator)
                        var mid = who.transform.position + Vector3.up * 1.0f;
                        cam.transform.position = mid - Vector3.forward * 4.2f + Vector3.up * 0.2f; cam.transform.LookAt(mid);
                        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply(); RenderTexture.active = null;
                        string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(70)); int parts = (b64.Length + 5999) / 6000;
                        for (int k = 0; k < parts; k++)
                            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] walk-{0} {1}/{2} {3}", i, k + 1, parts, b64.Substring(k * 6000, Mathf.Min(6000, b64.Length - k * 6000)));
                    }
                }
                lean /= n; pitch /= n; ridden /= n;
                Debug.Log($"[WalkTests] {i} {tpl.name}: lean mean {lean:0.0} ({leanMin:0.0} to {leanMax:0.0}) deg forward, face tipped up mean {pitch:0.0} ({pitchMin:0.0} to {pitchMax:0.0}) deg, would be {ridden:0.0} riding the spine");
                if (pitchMax > worstUp) { worstUp = pitchMax; upWho = tpl.name; }
                worstDown = Mathf.Min(worstDown, pitchMin);
                if (leanMin < worstBack) { worstBack = leanMin; backWho = tpl.name; }
                worstFwd = Mathf.Max(worstFwd, leanMax);
                Object.Destroy(who); yield return null;
            }
            GameClock.Frozen = false;
            Debug.Log($"[WalkTests] worst: face up {worstUp:0.0} ({upWho}), face down {worstDown:0.0}, lean back {worstBack:0.0} ({backWho}), lean forward {worstFwd:0.0}");
            Assert.Less(worstUp, NpcBody.FaceUpMax + 4f, $"nobody walks with the face tipped at the sky ({upWho})");
            Assert.Greater(worstDown, -NpcBody.FaceDownMax - 4f, "nor staring at the ground");
            Assert.Greater(worstBack, 3f, $"a walk carries the chest ahead of the hips ({backWho})");
            Assert.Less(worstFwd, 11f, "without hunching");
        }
    }
}
