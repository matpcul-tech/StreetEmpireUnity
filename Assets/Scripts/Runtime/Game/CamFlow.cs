// Keeps the picture moving when a shot or a scene takes the game camera and when it gives it back (Matthew, Dec 28:
// the animations should feel "like the game play never stopped"). Two ways:
//   Glide     the shot ended near the player: the game camera is live again at once, and what you see eases from where
//             the shot left it to where the game camera is.
//   Dissolve  the scene is somewhere else (JobStage and ChopRoom are sets under the town), so no move can join them:
//             the last look at the old place melts into the new one, with no black in between. The HUD stays on top.
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    public class CamFlow : MonoBehaviour
    {
        public const float GlideSeconds = 0.55f, DissolveSeconds = 0.4f;
        static CamFlow instance;
        static bool quitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot() { instance = null; quitting = false; Application.quitting -= Quit; Application.quitting += Quit; }
        static void Quit() => quitting = true;

        static CamFlow Ensure()
        {
            if (instance == null) instance = new GameObject("Camera Flow").AddComponent<CamFlow>();
            return instance;
        }

        void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(OnCamera);
        void OnDisable() { CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCamera); Drop(); }

        // ---------------------------------------------------------------- glide

        Camera glideCam; Transform glideWith; Vector3 fromAt; Quaternion fromTurn; float fromLens, glideStart = -99f;

        /// <summary>Ease from the camera's pose now to the game camera's. Call it as the brain is switched back on.
        /// The old pose rides along with "with", so a player who runs off at once is not left behind.</summary>
        public static void Glide(Camera cam, Transform with)
        {
            if (cam == null || quitting || !cam.gameObject.scene.isLoaded) return;
            var f = Ensure();
            f.glideCam = cam; f.glideWith = with;
            f.fromAt = with != null ? cam.transform.position - with.position : cam.transform.position;
            f.fromTurn = cam.transform.rotation; f.fromLens = cam.fieldOfView; f.glideStart = Time.unscaledTime;
        }

        // Cinemachine has just written the game camera's own pose; it writes a fresh one every frame, so this never adds up
        void OnCamera(CinemachineBrain brain)
        {
            float t = (Time.unscaledTime - glideStart) / GlideSeconds;
            if (t >= 1f || glideCam == null || brain == null || brain.gameObject != glideCam.gameObject) return;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            var tr = glideCam.transform;
            Vector3 from = glideWith != null ? glideWith.position + fromAt : fromAt;
            tr.SetPositionAndRotation(Vector3.Lerp(from, tr.position, k), Quaternion.Slerp(fromTurn, tr.rotation, k));
            glideCam.fieldOfView = Mathf.Lerp(fromLens, glideCam.fieldOfView, k);
        }

        // ---------------------------------------------------------------- dissolve

        RenderTexture held; RawImage picture; GameObject canvas; float melt; int heldFrame = -1;

        /// <summary>Hold what the camera sees now and melt it away over what comes next. Call it before anything moves.
        /// False when there is no picture to hold (a batch run, a scene going away): the caller keeps its own fade.</summary>
        public static bool Dissolve()
        {
            if (quitting || Application.isBatchMode) return false;
            var cam = Camera.main;
            if (cam == null || !cam.isActiveAndEnabled || !cam.gameObject.scene.isLoaded) return false;
            var f = Ensure();
            if (f.heldFrame == Time.frameCount) return true;   // one scene straight into the next: the first look is the one to keep
            f.Drop();
            f.BuildUi();
            // half size is plenty for a picture that is gone in under half a second
            f.held = RenderTexture.GetTemporary(Mathf.Max(16, Screen.width / 2), Mathf.Max(16, Screen.height / 2), 24, RenderTextureFormat.Default);
            var was = cam.targetTexture;
            cam.targetTexture = f.held;
            cam.Render();
            cam.targetTexture = was;
            f.picture.texture = f.held; f.heldFrame = Time.frameCount; f.melt = 0f;
            f.Paint();
            f.canvas.SetActive(true);
            return true;
        }

        void Update()
        {
            if (held == null || heldFrame == Time.frameCount) return;
            melt += Mathf.Min(0.05f, Time.unscaledDeltaTime) / DissolveSeconds;   // the frame that built the set is a long one
            if (melt >= 1f) { Drop(); return; }
            Paint();
        }

        // it leans in as it goes, so the move carries through the join
        void Paint()
        {
            picture.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, melt));
            picture.rectTransform.localScale = Vector3.one * (1f + 0.07f * melt);
        }

        void Drop()
        {
            if (canvas != null) canvas.SetActive(false);
            if (picture != null) picture.texture = null;
            if (held != null) RenderTexture.ReleaseTemporary(held);
            held = null;
        }

        void BuildUi()
        {
            if (canvas != null) return;
            canvas = new GameObject("Camera Flow UI");
            canvas.transform.SetParent(transform, false);
            var c = canvas.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 4;   // under the scenes' text (5) and the HUD
            var go = new GameObject("Last look", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            picture = go.AddComponent<RawImage>(); picture.raycastTarget = false;
            canvas.SetActive(false);
        }
    }
}
