// Standing bodies drive the hang correctives, and the upper arms stay beside the torso
// instead of sweeping behind a collapsed shoulder.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class ShoulderHangTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator StandingShouldersKeepHangVolumeAndStayForward()
        {
            MuggerOpening.AutoStart = false;
            StreetEmpire.Boot.LookChoice.Clear();
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;

            var player = Object.FindFirstObjectByType<PlayerMotor>();
            Assert.IsNotNull(player, "player");
            if (player.animator != null) player.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Assert.IsNotNull(player.GetComponent<ShoulderCorrective>(), "player drives the hang correctives");

            var unc = GameObject.Find("Unc");
            Assert.IsNotNull(unc, "Unc");
            var uncBody = unc.GetComponent<NpcBody>();
            Assert.IsNotNull(uncBody, "Unc body");
            uncBody.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var peds = Object.FindObjectsByType<Ped>(FindObjectsSortMode.None);
            Assert.Greater(peds.Length, 0, "pedestrians");
            foreach (var ped in peds)
            {
                var body = ped.GetComponent<NpcBody>();
                if (body != null && body.animator != null) body.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            yield return new WaitForSeconds(2.5f);
            yield return null;

            // The player: his own head on the closer fitting hoodie body (tools/player_head_swap.py), which needs no hang shapes.
            var playerSkin = ActiveSkin(player.gameObject, "player");
            var playerMap = playerSkin.sharedMaterial.GetTexture("_BaseMap");
            Assert.IsNotNull(playerMap, "player color map");
            Assert.AreEqual("player_basecolor", playerMap.name, "a new game starts as the main character");
            Assert.Less(playerSkin.sharedMesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape), 0, "the old boxy body carried hang shapes");
            CheckArms(player.gameObject, "player");
            CheckHangingShoulders(player.gameObject, playerSkin, "player");
            CheckStanding(unc, "Unc");

            int checkedPeds = 0;
            foreach (var ped in peds)
            {
                var skin = ped.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.enabled && r.gameObject.activeInHierarchy);
                if (skin == null || skin.sharedMesh == null) continue;
                if (skin.sharedMesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape) < 0)
                {
                    CheckArms(ped.gameObject, ped.name + " " + LookId.Of(ped.gameObject));
                    continue;
                }
                Assert.IsNotNull(ped.GetComponent<ShoulderCorrective>(), ped.name + " drives the hang correctives");
                CheckArms(ped.gameObject, ped.name);
                checkedPeds++;
            }
            Assert.Greater(checkedPeds, 0, "a re-rigged pedestrian is on the street");
        }

        static void CheckStanding(GameObject go, string label)
        {
            CheckArms(go, label);
            var skin = ActiveSkin(go, label);
            int left = skin.sharedMesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape);
            int right = skin.sharedMesh.GetBlendShapeIndex(ShoulderCorrective.RightShape);
            Assert.GreaterOrEqual(left, 0, label + " left hang shape");
            Assert.GreaterOrEqual(right, 0, label + " right hang shape");
            Assert.Greater(skin.GetBlendShapeWeight(left), 40f, label + " left hang shape is on while the arm hangs");
            Assert.Greater(skin.GetBlendShapeWeight(right), 40f, label + " right hang shape is on while the arm hangs");
            CheckHangingShoulders(go, skin, label);
        }

        /// <summary>With the arms hanging down in play, the posed shoulder skin stays inside a sane outline:
        /// no point sticking out behind the upper back and none sticking out past the shoulder.</summary>
        static void CheckHangingShoulders(GameObject go, SkinnedMeshRenderer skin, string label)
        {
            var anim = go.GetComponentInChildren<Animator>();
            var leftArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rightArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var leftElbow = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            float armLength = (leftElbow.position - leftArm.position).magnitude;
            Vector3 lateral = rightArm.position - leftArm.position; lateral.y = 0f;
            float half = lateral.magnitude * 0.5f;
            lateral.Normalize();
            Vector3 forward = Vector3.Cross(lateral, Vector3.up).normalized;
            if (Vector3.Dot(forward, go.transform.forward) < 0f) forward = -forward;
            Vector3 center = (leftArm.position + rightArm.position) * 0.5f;

            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked, true);
                var toWorld = skin.transform.localToWorldMatrix;
                float torsoBack = float.MinValue, capBack = float.MinValue, capOut = 0f;
                int samples = 0;
                foreach (var v in baked.vertices)
                {
                    Vector3 d = toWorld.MultiplyPoint3x4(v) - center;
                    if (Mathf.Abs(d.y) > 0.3f * armLength) continue;
                    float side = Mathf.Abs(Vector3.Dot(d, lateral));
                    float back = -Vector3.Dot(d, forward);
                    if (side < 0.5f * half) torsoBack = Mathf.Max(torsoBack, back);
                    else if (side > 0.7f * half && side < 2.5f * half)
                    {
                        capBack = Mathf.Max(capBack, back);
                        samples++;
                        if (d.y > 0f) capOut = Mathf.Max(capOut, (side - half) / armLength);
                    }
                }
                Assert.Greater(samples, 20, label + " shoulder skin sample");
                Assert.Greater(torsoBack, float.MinValue, label + " upper back sample");
                float rear = (capBack - torsoBack) / armLength;
                Assert.Less(rear, 0.25f, label + " shoulder does not spike behind the upper back");
                Assert.Less(capOut, 0.8f, label + " shoulder does not spike outward");
            }
            finally
            {
                Object.Destroy(baked);
            }
        }

        static void CheckArms(GameObject go, string label)
        {
            var anim = go.GetComponentInChildren<Animator>();
            Assert.IsNotNull(anim, label + " animator");
            Assert.IsTrue(anim.isHuman, label + " humanoid");
            var chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            Assert.IsNotNull(chest, label + " chest");
            foreach (bool leftSide in new[] { true, false })
            {
                var arm = anim.GetBoneTransform(leftSide ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var elbow = anim.GetBoneTransform(leftSide ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Assert.IsNotNull(arm, label + " upper arm");
                Assert.IsNotNull(elbow, label + " lower arm");
                Vector3 upper = (elbow.position - arm.position).normalized;
                float back = Vector3.Dot(upper, -go.transform.forward);
                Assert.Less(back, 0.55f, label + " upper arm is not held far behind the body");
                float shoulderBack = Vector3.Dot(chest.position - arm.position, go.transform.forward);
                Assert.Less(shoulderBack, 0.22f, label + " shoulder joint is not parked far behind the chest");
            }
        }

        static SkinnedMeshRenderer ActiveSkin(GameObject go, string label)
        {
            var skin = go.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.enabled && r.gameObject.activeInHierarchy);
            Assert.IsNotNull(skin, label + " skin");
            return skin;
        }
    }
}
