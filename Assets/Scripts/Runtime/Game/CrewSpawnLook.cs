// Per-spawn variety for a copied crew body. Height and build stay inside a few percent so the
// walk and the capsule still fit, and the tint is a small multiply on the crew albedo so the
// gang color stays readable. The rigged files are one skinned mesh, so there is no accessory slot.
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class CrewSpawnLook
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static void Apply(GameObject body, int serial)
        {
            if (body == null) return;
            uint h = Hash(serial, body.name);
            float height = 0.97f + (h % 1000) / 1000f * 0.06f;
            float build = 0.98f + ((h / 1000) % 1000) / 1000f * 0.04f;
            float warm = 0.97f + ((h / 1000000) % 1000) / 1000f * 0.06f;
            float cool = 0.97f + ((h / 1000000000) % 1000) / 1000f * 0.05f;

            var model = body.transform.Find("Model");
            if (model != null)
                model.localScale = Vector3.Scale(model.localScale, new Vector3(build, height, build));

            var cc = body.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.height *= height;
                cc.radius *= build;
                cc.center = new Vector3(0f, cc.height * 0.5f + cc.skinWidth, 0f);
            }

            var tint = new Color(warm, (warm + cool) * 0.5f, cool, 1f);
            // A property block on a crew body drops the extra lights that light people at dusk and night
            // (character fill and night fill). The body keeps its texture but its front goes dark, while the
            // player, who has no property block, stays lit. Matthew, Dec 31, Barber Shop at 19:21 and
            // Laundromat at 03:20. The small tint goes on a material copy instead, and any old block is cleared.
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
                if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColorId)) continue;
                var mat = r.material;
                mat.SetColor(BaseColorId, r.sharedMaterial.GetColor(BaseColorId) * tint);
            }
        }

        public static void AttachBat(GameObject body, GameObject batSource)
        {
            if (body == null || batSource == null) return;
            if (FindNamed(body.transform, "Bat") != null) return;
            var src = FindNamed(batSource.transform, "Bat");
            if (src == null) return;
            var anim = body.GetComponentInChildren<Animator>();
            var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var bat = Object.Instantiate(src.gameObject);
            bat.name = "Bat";
            bat.SetActive(true);
            if (hand != null)
            {
                bat.transform.SetParent(hand, false);
                bat.transform.localPosition = src.localPosition;
                bat.transform.localRotation = src.localRotation;
                bat.transform.localScale = src.localScale;
            }
            else bat.transform.SetParent(body.transform, false);
        }

        static Transform FindNamed(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static uint Hash(int serial, string name)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)serial) * 16777619u;
                if (name != null)
                    for (int i = 0; i < name.Length; i++) h = (h ^ name[i]) * 16777619u;
                return h == 0 ? 1u : h;
            }
        }
    }
}
