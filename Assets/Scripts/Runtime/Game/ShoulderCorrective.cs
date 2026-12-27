// Hang correctives for the 28 older Mixamo bodies. Those meshes were raised from an
// A-pose into the Humanoid T-pose with linear blend skinning, which collapsed the
// deltoid and armpit. The bind mesh keeps that T-pose. When an upper arm drops, the
// matching shape, ShoulderHangL or ShoulderHangR, puts the authored hang volume back
// so the shoulder stays on the arm and the chest does not jut past a sheared cap.
// A raised arm leaves its shape off, so a punch or a forward swing is unchanged.
using UnityEngine;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(80)]
    public class ShoulderCorrective : MonoBehaviour
    {
        public const string LeftShape = "ShoulderHangL";
        public const string RightShape = "ShoulderHangR";
        /// <summary>Upper arm down-dot where the hang shape starts, and where it is full.</summary>
        public const float HangStart = 0.35f, HangFull = 0.72f;

        Animator animator;
        SkinnedMeshRenderer skin;
        int leftIndex = -2, rightIndex = -2;

        void LateUpdate()
        {
            if (!Bind()) return;
            float left = SideWeight(true);
            float right = SideWeight(false);
            if (leftIndex >= 0) skin.SetBlendShapeWeight(leftIndex, left * 100f);
            if (rightIndex >= 0) skin.SetBlendShapeWeight(rightIndex, right * 100f);
        }

        bool Bind()
        {
            var found = ActiveSkin();
            if (found == null || found.sharedMesh == null) return false;
            if (found != skin || leftIndex == -2)
            {
                skin = found;
                leftIndex = skin.sharedMesh.GetBlendShapeIndex(LeftShape);
                rightIndex = skin.sharedMesh.GetBlendShapeIndex(RightShape);
            }
            if (leftIndex < 0 && rightIndex < 0) return false;
            if (animator == null || !animator.isHuman || !animator.isActiveAndEnabled)
                animator = found.GetComponentInParent<Animator>();
            return animator != null && animator.isHuman;
        }

        SkinnedMeshRenderer ActiveSkin()
        {
            var skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                var r = skins[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy) return r;
            }
            return null;
        }

        float SideWeight(bool left)
        {
            var sh = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var el = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            if (sh == null || el == null) return 0f;
            Vector3 upper = el.position - sh.position;
            if (upper.sqrMagnitude < 1e-8f) return 0f;
            float down = Vector3.Dot(upper.normalized, -transform.up);
            float t = Mathf.InverseLerp(HangStart, HangFull, down);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Add the driver once. Safe to call from the player or an NPC body.</summary>
        public static void Ensure(GameObject root)
        {
            if (root == null) return;
            if (root.GetComponent<ShoulderCorrective>() == null) root.AddComponent<ShoulderCorrective>();
        }
    }
}
