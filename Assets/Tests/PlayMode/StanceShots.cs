// Photos of the player standing still, from the side, the front and behind, and of the curb and its corner, by day and
// at dusk. Logged like LookShots. The bends of his back and neck are logged with each photo.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class StanceShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; StandTall.On = true; }

        [UnityTest, Timeout(600000)]
        public IEnumerator HimAndTheCurbOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var cam = Camera.main; const int w = 900, h = 700; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h;
            var pm = Object.FindFirstObjectByType<StreetEmpire.Player.PlayerMotor>(); var a = pm.animator; var c = TurfWar.Instance.Center(BlockShots.Block); c.y = 0f;
            GameClock.Frozen = true; GameClock.FrozenHour = 13f;
            pm.Teleport(c + new Vector3(20.4f, 0.3f, 15.6f), 0f); yield return new WaitForSeconds(1.5f);
            foreach (var on in new[] { false, true })
            {
                StandTall.On = on; yield return new WaitForSeconds(2.5f);
                for (int i = 0; i < 3; i++)
                {
                    string n = (on ? "him-new" : "him-was") + i; var p = pm.transform; yield return Snap(n + "-side", p.TransformPoint(new Vector3(3f, 1.05f, 0f)), p.TransformPoint(new Vector3(0f, 0.95f, 0f)), 42f);
                    if (i == 0) { yield return Snap(n + "-front", p.TransformPoint(new Vector3(0.9f, 1.2f, 2.8f)), p.TransformPoint(new Vector3(0f, 0.95f, 0f)), 42f); yield return Snap(n + "-back", p.TransformPoint(new Vector3(-0.8f, 1.5f, -2.8f)), p.TransformPoint(new Vector3(0f, 0.95f, 0f)), 42f); yield return Snap(n + "-feet", p.TransformPoint(new Vector3(1.1f, 0.25f, 0.25f)), p.TransformPoint(new Vector3(0f, 0.12f, 0f)), 45f); yield return Snap(n + "-head", p.TransformPoint(new Vector3(-0.8f, 1.75f, -0.75f)), p.TransformPoint(new Vector3(0f, 1.62f, 0f)), 40f); }
                    var (round, crane) = StandTall.Bends(a); var rest = pm.GetComponent<StreetEmpire.Player.UprightBody>().AtRest; foreach (bool left in new[] { true, false }) { var (tip, over) = StandTall.Foot(a, rest, left); Debug.Log($"[StanceShots] {n} {(left ? "left" : "right")} foot: tipped {tip:0.0}, ankle {over * 100f:0.0} cm over"); } Debug.Log($"[StanceShots] {n}: knees {ShotDirector.Knee(a, true):0.0} {ShotDirector.Knee(a, false):0.0}, upper back {round:0.0}, neck {crane:0.0}, lean {ShotDirector.Lean(a, a.transform):0.0}");
                    yield return new WaitForSeconds(1.1f);
                }
            }
            foreach (var o in Object.FindObjectsByType<NpcBody>(FindObjectsSortMode.None)) if (o.animator != null && o.animator.isHuman && o.Speed < 0.1f) { var toes = o.animator.GetBoneTransform(HumanBodyBones.LeftToes); var foot = o.animator.GetBoneTransform(HumanBodyBones.LeftFoot); if (toes != null && foot != null) Debug.Log($"[StanceShots] npc {o.model?.name}: ankle over toes {(foot.position.y - toes.position.y) * 100f:0.0} cm, ankle {(foot.position.y - o.transform.position.y) * 100f:0.0} cm up"); }
            pm.Teleport(c + new Vector3(10f, 0.4f, 17f), 90f);
            foreach (var (when, hour) in new[] { ("day", 13f), ("dusk", 19.1f) })
            {
                GameClock.FrozenHour = hour; for (int i = 0; i < 25; i++) yield return null;
                yield return Snap("curb-" + when + "-corner", c + new Vector3(24.6f, 1.6f, 25.4f), c + new Vector3(21.2f, 0f, 21f), 50f);
                yield return Snap("curb-" + when + "-along", c + new Vector3(23.6f, 1.1f, 20f), c + new Vector3(21.9f, 0.1f, 14f), 50f);
                yield return Snap("curb-" + when + "-low", c + new Vector3(27f, 0.9f, 23f), c + new Vector3(20f, 0.4f, 16f), 55f);
                yield return Snap("curb-" + when + "-air", c + new Vector3(34f, 13f, 34f), c + new Vector3(16f, 0f, 16f), 50f);
            }
            Object.Destroy(rt); Object.Destroy(tex);

            IEnumerator Snap(string name, Vector3 from, Vector3 look, float fov)
            {
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev; string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
            }
        }
    }
}
