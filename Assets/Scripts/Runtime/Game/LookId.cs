// Marks a parked body with the character slug. Material names are a backup.
using UnityEngine;

namespace StreetEmpire.Game
{
    public class LookId : MonoBehaviour
    {
        public string slug = "";

        /// <summary>The character slug of a body: its LookId, else its material name.</summary>
        public static string Of(GameObject body)
        {
            if (body == null) return "";
            var id = body.GetComponent<LookId>();
            if (id != null && !string.IsNullOrEmpty(id.slug)) return id.slug;
            var r = body.GetComponentInChildren<SkinnedMeshRenderer>(true);
            return r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "";
        }
    }
}
