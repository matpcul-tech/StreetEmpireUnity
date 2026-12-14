// One character at a time, drawn into a texture for the shift menu. Dragging spins them.
using UnityEngine;

namespace StreetEmpire.Boot
{
    public class LookStage : MonoBehaviour
    {
        public static LookStage Instance { get; private set; }
        public RenderTexture Plate;
        public Transform Anchor;
        public float Yaw;
        string current = "";
        Transform shown;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Show(string slug)
        {
            if (Anchor == null) return;
            if (slug == current) return;
            current = slug ?? "";
            Yaw = 0f;
            shown = null;
            for (int i = 0; i < Anchor.childCount; i++)
            {
                var child = Anchor.GetChild(i);
                bool on = !string.IsNullOrEmpty(current) && child.name == current;
                child.gameObject.SetActive(on);
                if (on) shown = child;
            }
        }

        public void Spin(float pixels) => Yaw += pixels * 0.45f;

        void LateUpdate()
        {
            if (shown != null) shown.localRotation = Quaternion.Euler(0f, Yaw, 0f);
        }
    }
}
