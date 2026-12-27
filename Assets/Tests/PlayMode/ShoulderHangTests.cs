// Standing bodies keep the upper arms beside the torso. The hang shapes stay identity,
// and the skin weights hold the shoulder on the chest.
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

            CheckStanding(player.gameObject, "player");
            CheckStanding(unc, "Unc");

            int checkedPeds = 0;
            foreach (var ped in peds)
            {
                var skin = ped.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.enabled && r.gameObject.activeInHierarchy);
                if (skin == null || skin.sharedMesh == null) continue;
                if (skin.sharedMesh.GetBlendShapeIndex(ShoulderCorrective.LeftShape) < 0) continue;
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
            Assert.Greater(skin.GetBlendShapeWeight(left), 40f, label + " left hang driver is on while the arm hangs");
            Assert.Greater(skin.GetBlendShapeWeight(right), 40f, label + " right hang driver is on while the arm hangs");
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
