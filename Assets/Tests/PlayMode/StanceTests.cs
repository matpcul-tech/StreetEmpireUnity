// Standing: the player's soles are flat on the ground, his knees forward and his back up. And the curb: what is drawn at a
// rounded corner is what is stood on, and the shoulders are lit as they hang.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class StanceTests
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; }

        [UnityTest, Timeout(180000)]
        public IEnumerator HeStandsFlatFootedAndUpright()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null; yield return new WaitForSeconds(2f);
            var pm = Object.FindFirstObjectByType<StreetEmpire.Player.PlayerMotor>(); var a = pm.animator; var rest = pm.GetComponent<StreetEmpire.Player.UprightBody>().AtRest; Assert.IsNotNull(rest?.feet, "his feet were measured");
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSeconds(0.5f); yield return null;
                foreach (bool left in new[] { true, false })
                {
                    var (tip, over) = StandTall.Foot(a, rest, left); Assert.Less(Mathf.Abs(tip), 2f, "the sole is flat, not up on the toes"); Assert.Less(Mathf.Abs(over), 0.01f, "at the height it was built to stand");
                    Assert.Greater(ShotDirector.Knee(a, left), 166f, "his leg is straight"); float knee = StandTall.Knee(a, left); Assert.Greater(knee, -0.002f, "the knee does not bend back"); Assert.Less(knee, 0.09f, "nor does he crouch");
                }
                var (round, crane) = StandTall.Bends(a); Assert.Less(round, StandTall.MaxRound + 2f, "his upper back is up"); Assert.Less(crane, StandTall.MaxCrane + 2f, "his head is over his shoulders");
            }
            // the older bodies' shoulders (the player's closer fitting one has no such shapes): Unc's
            var skin = GameObject.Find("Unc").GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.enabled && s.sharedMesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape) >= 0); var mesh = skin.sharedMesh; int n = mesh.vertexCount;
            foreach (var shape in new[] { ShoulderCorrective.LeftShape, ShoulderCorrective.RightShape }) { var dn = new Vector3[n]; mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex(shape), 0, new Vector3[n], dn, new Vector3[n]); Assert.Greater(dn.Count(d => d.magnitude > 0.1f), 50, shape + " carries the light of the hanging shoulder"); }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheCurbIsStoodOnWhereItIsDrawn()
        {
            MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var floors = Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(m => m.name == "Sidewalk").ToArray(); Assert.GreaterOrEqual(floors.Length, 25, "a floor for every block");
            foreach (var f in floors)
            {
                float Top(float x, float z) => f.Raycast(new Ray(f.transform.position + new Vector3(x, 3f, z), Vector3.down), out var hit, 5f) ? hit.point.y : -1f;
                foreach (var (x, z) in new[] { (0f, 0f), (20.5f, 3f), (-21.9f, -8f), (6f, 21.9f), (-14f, -21.9f), (21.6f, 21.6f), (-21.6f, 21.6f) }) Assert.AreEqual(0.22f, Top(x, z), 0.01f, $"{f.transform.parent.name}: the walk at {x}, {z}");
                foreach (var (x, z) in new[] { (21.95f, 21.95f), (-21.95f, -21.95f), (22.3f, 0f) }) Assert.AreEqual(-1f, Top(x, z), $"{f.transform.parent.name}: open road at {x}, {z}");
            }
        }
    }
}
