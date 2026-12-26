// On the player. Runs before PlayerMotor so the animator it caches is the worn body.
// RoleCast wakes first (execution order). If that order ever flips, Apply still finds the list.
// An empty LookChoice keeps the crew body that was built with the player.
using StreetEmpire.Boot;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(-200)]
    public class RoleWear : MonoBehaviour
    {
        public static string LastMiss = "";

        public bool Apply()
        {
            var slug = LookChoice.Slug;
            if (string.IsNullOrEmpty(slug)) { LastMiss = "no slug"; return RestoreCrew(); }
            var current = ActiveRenderer();
            if (current != null && LookChoice.Same(current.sharedMaterial != null ? current.sharedMaterial.name : "", slug))
                return true;
            var cast = RoleCast.Instance;
            if (cast == null) cast = FindFirstObjectByType<RoleCast>(FindObjectsInactive.Include);
            if (cast == null) { LastMiss = "no cast"; return false; }
            var tpl = cast.BodyForSlug(slug);
            if (tpl == null) { LastMiss = "no body " + slug; return false; }
            var inst = Instantiate(tpl);
            Transform model = null;
            for (int i = 0; i < inst.transform.childCount; i++)
            {
                var child = inst.transform.GetChild(i);
                if (child.name == "Model") { model = child; break; }
            }
            if (model == null)
            {
                var rend = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                model = rend != null ? rend.transform : null;
                while (model != null && model.parent != null && model.parent != inst.transform) model = model.parent;
            }
            if (model == null)
            {
                LastMiss = "no model on " + tpl.name + " children " + inst.transform.childCount;
                DestroyImmediate(inst);
                return false;
            }
            var old = transform.Find("Model");
            if (old != null)
            {
                if (transform.Find("CrewModel") == null)
                {
                    old.name = "CrewModel";
                    old.gameObject.SetActive(false);
                }
                else DestroyImmediate(old.gameObject);
            }
            model.SetParent(transform, false);
            model.SetAsFirstSibling();
            model.name = "Model";
            model.gameObject.SetActive(true);
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child == model) continue;
                if (child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                    child.gameObject.SetActive(false);
            }
            var keep = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                bool mine = false;
                for (int k = 0; k < keep.Length; k++) if (keep[k] == all[i]) mine = true;
                all[i].enabled = mine;
                if (mine)
                {
                    all[i].gameObject.SetActive(true);
                    all[i].updateWhenOffscreen = true;   // worn NPC bodies stay on the player skinning path
                }
            }
            Wire(model.GetComponentInChildren<Animator>(true));
            if (inst != null && model.parent != inst.transform) DestroyImmediate(inst);
            LastMiss = "";
            return ActiveRenderer() != null;
        }

        bool RestoreCrew()
        {
            var crew = transform.Find("CrewModel");
            if (crew == null) return false;
            var worn = transform.Find("Model");
            if (worn != null) DestroyImmediate(worn.gameObject);
            crew.name = "Model";
            crew.gameObject.SetActive(true);
            foreach (var r in crew.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
            Wire(crew.GetComponentInChildren<Animator>(true));
            return false;
        }

        SkinnedMeshRenderer ActiveRenderer() => GetComponentInChildren<SkinnedMeshRenderer>();

        void Wire(Animator anim)
        {
            if (anim == null) return;
            var motor = GetComponent<PlayerMotor>();
            if (motor != null) motor.animator = anim;
            var hit = GetComponent<HitReaction>();
            if (hit != null) hit.animator = anim;
            var upright = GetComponent<UprightBody>();
            if (upright != null) upright.animator = anim;
        }

        void Awake() => Apply();

        void Start() => Apply();
    }
}
