// The Mechanic at work. The UAL pack has no repair clip. RepairClipAuthor bakes two humanoid clips from a crouch
// and a wrench stroke, and this plays them on the worn Animator at a real pose weight. The low clip is the wheel,
// the high clip is the panel, and the blend follows the repair. Nothing here poses the bones after the Animator.
// The wrench mesh follows the hand the clip already posed. Sparks come off the panel, and the bar fills, then
// reads REPAIRED. ShiftDirector raises the car's health with the work.
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(960)]
    public class RepairWork : MonoBehaviour
    {
        public static RepairWork On(PlayerMotor p)
        {
            if (p == null) return null;
            return p.GetComponent<RepairWork>() ?? p.gameObject.AddComponent<RepairWork>();
        }

        /// <summary>The repair share the pose was last drawn at (0 to 1).</summary>
        public float PoseProgress { get; private set; }
        /// <summary>True while the repair clips are playing on his Animator.</summary>
        public bool ClipOn { get; private set; }
        /// <summary>How much of the visible pose is the repair clip (0 to 1). 0 means the clip is not posing him.</summary>
        public float ClipWeight { get; private set; }
        /// <summary>True only if LateUpdate is posing the body instead of the clip. The repair does not do that.</summary>
        public bool ProceduralPose => false;
        /// <summary>Where he is in the wrench stroke, 0 to 1, looping.</summary>
        public float StrokePhase { get; private set; }
        /// <summary>From the car body to his middle while he works. The clip reaches about 0.4 m in front of him,
        /// so he has to stand in close or the stroke never meets the panel.</summary>
        public const float Reach = 0.40f;
        /// <summary>0 standing, 1 fully in the work pose.</summary>
        public float Weight { get; private set; }
        /// <summary>Where the wrench is on the car body.</summary>
        public Vector3 WorkPoint { get; private set; }
        public bool BarShown => bar != null && bar.gameObject.activeSelf;
        public string BarText => label != null ? label.text : "";
        public float BarFill { get; private set; }
        public Transform Wrench => wrench;
        /// <summary>The bones he is posed on (tests read it against the drawn body).</summary>
        public Transform Hips => hips;
        public Animator Rig => anim;

        PlayerMotor motor; CharacterController cc; Animator anim;
        Transform hips, loR, handR;
        Transform wrench; Material wrenchMat;
        RectTransform bar, fill; Text label; Image back;
        float nextSpark, workT;
        bool stepping;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static AnimationClip lowClip, highClip;
        static bool clipsTried;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable lowPlay, highPlay;
        AnimatorControllerPlayable ctrlPlay;
        RuntimeAnimatorController savedController;
        UprightBody upright;
        bool uprightWasOn, uprightHeld;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>(); cc = GetComponent<CharacterController>();
            Bones();
        }

        /// <summary>The bones of the body he wears now (RoleWear swaps the body and hands PlayerMotor its Animator).</summary>
        void Bones()
        {
            anim = motor != null && motor.animator != null ? motor.animator : GetComponentInChildren<Animator>();
            hips = null;
            if (anim != null && anim.isHuman)
            {
                Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
                hips = B(HumanBodyBones.Hips);
                loR = B(HumanBodyBones.RightLowerArm); handR = B(HumanBodyBones.RightHand);
            }
        }

        // The worn bodies come with Cull Update Transforms on their Animator, the crew body with Always Animate. Photographed at the
        // wreck, the crew body showed the crouch and the worn Mechanic stood upright with the same bones moved under him, so while
        // he works his Animator keeps Always Animate and goes back to what it had after.
        AnimatorCullingMode heldCull; bool cullHeld;
        void Cull(bool hold)
        {
            if (anim == null) { cullHeld = false; return; }
            if (hold && !cullHeld) { heldCull = anim.cullingMode; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; cullHeld = true; }
            else if (!hold && cullHeld) { anim.cullingMode = heldCull; cullHeld = false; }
        }

        void OnDestroy()
        {
            StopClip();
            Cull(false);
            if (bar != null) Destroy(bar.gameObject);
            if (wrench != null) Destroy(wrench.gameObject);
            if (wrenchMat != null) Destroy(wrenchMat);
        }

        void Update()
        {
            stepping = false;
            bool on = ShiftDirector.Wrenching;
            var car = on ? ShiftDirector.WrenchCar : null;
            float gap = 9f;
            if (car != null)
            {
                var box = car.GetComponent<BoxCollider>();
                Vector3 mid = transform.position + Vector3.up * 0.75f;
                WorkPoint = box != null && box.enabled ? box.ClosestPoint(mid) : car.transform.position + Vector3.up * 0.75f;
                var d = WorkPoint - transform.position; d.y = 0f; gap = d.magnitude;
                if (d.sqrMagnitude > 0.0025f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 540f * Time.deltaTime);
                // he stopped short (Use works up to 2.6 m off the body): step in to arm's reach unless he is steering
                var c = PlayerControls.Instance; bool steering = c != null && c.Move.sqrMagnitude > 0.04f;
                stepping = !steering && gap > Reach + 0.08f && cc != null && cc.enabled;
                if (stepping)
                {
                    float step = Mathf.Min(gap - Reach, 1.7f * Time.deltaTime);
                    cc.Move(d.normalized * step + Vector3.down * 0.5f * Time.deltaTime);
                    if (anim != null) anim.SetFloat(SpeedId, 1.7f);
                    gap -= step;
                }
                workT += Time.deltaTime;
                LoadClips();
                float strokeLen = lowClip != null && lowClip.length > 0.05f ? lowClip.length : 1f;
                StrokePhase = (workT % strokeLen) / strokeLen;
                if (Weight > 0.8f && Time.time >= nextSpark)
                {
                    nextSpark = Time.time + Random.Range(0.25f, 0.5f);
                    CombatFx.Sparks(WorkPoint + Vector3.up * 0.05f, Random.Range(3, 7));
                }
            }
            bool still = motor == null || motor.PlanarSpeed < 0.8f;
            Weight = Mathf.MoveTowards(Weight, car != null && still && gap < Reach + 0.25f ? 1f : 0f, Time.deltaTime / 0.25f);
            if (on) PoseProgress = Mathf.Clamp01(ShiftDirector.WrenchProgress);
            DriveClip();
            Bar(car);
        }

        // The clip is the body. Weight 1 on the low or high stroke, 0 on the walk, blended by how far the job has gone.
        void DriveClip()
        {
            if (motor != null && motor.animator != null && motor.animator != anim) { StopClip(); Bones(); }
            bool want = (ShiftDirector.Wrenching || Weight > 0.02f) && hips != null;
            Cull(want);
            if (want && !ClipOn) StartClip();
            if (!ClipOn) { ClipWeight = 0f; return; }
            float w = Mathf.SmoothStep(0f, 1f, Weight);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, PoseProgress));
            float lowW = w * (1f - k), highW = w * k;
            ClipWeight = lowW + highW;
            if (mixer.IsValid())
            {
                if (ctrlPlay.IsValid())
                {
                    mixer.SetInputWeight(0, 1f - w);
                    mixer.SetInputWeight(1, lowW);
                    mixer.SetInputWeight(2, highW);
                    ctrlPlay.SetFloat(SpeedId, stepping ? 1.7f : (motor != null ? motor.PlanarSpeed : 0f));
                    ctrlPlay.SetBool(GroundedId, motor == null || motor.Grounded);
                }
                else
                {
                    float sum = Mathf.Max(0.001f, lowW + highW);
                    mixer.SetInputWeight(0, lowW / sum);
                    mixer.SetInputWeight(1, highW / sum);
                    ClipWeight = w > 0.5f ? 1f : w;
                }
            }
            float len = lowClip != null && lowClip.length > 0.05f ? lowClip.length : 1f;
            double t = workT % len;
            StrokePhase = (float)(t / len);
            if (lowPlay.IsValid()) { lowPlay.SetTime(t); lowPlay.SetSpeed(0); }
            if (highPlay.IsValid()) { highPlay.SetTime(t); highPlay.SetSpeed(0); }
            // The idle correction straightens the back and hangs the arms. Leave it off while the clip is the pose.
            if (upright == null) upright = GetComponent<UprightBody>();
            if (upright != null)
            {
                if (!uprightHeld) { uprightWasOn = upright.enabled; uprightHeld = true; }
                upright.enabled = uprightWasOn && ClipWeight < 0.2f;
            }
            if (!ShiftDirector.Wrenching && Weight <= 0.001f) StopClip();
        }

        static void LoadClips()
        {
            if (clipsTried && lowClip != null && highClip != null) return;
            clipsTried = true;
            lowClip = Resources.Load<AnimationClip>("Repair/RepairLow");
            highClip = Resources.Load<AnimationClip>("Repair/RepairHigh");
        }

        bool StartClip()
        {
            LoadClips();
            if (anim == null || lowClip == null || highClip == null) return false;
            StopClip();
            savedController = anim.runtimeAnimatorController;
            anim.applyRootMotion = false;
            graph = PlayableGraph.Create("RepairWork");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            bool hasBase = savedController != null;
            mixer = AnimationMixerPlayable.Create(graph, hasBase ? 3 : 2);
            if (hasBase)
            {
                ctrlPlay = AnimatorControllerPlayable.Create(graph, savedController);
                graph.Connect(ctrlPlay, 0, mixer, 0);
                mixer.SetInputWeight(0, 1f);
            }
            lowPlay = AnimationClipPlayable.Create(graph, lowClip);
            highPlay = AnimationClipPlayable.Create(graph, highClip);
            lowPlay.SetApplyFootIK(false);
            highPlay.SetApplyFootIK(false);
            lowPlay.SetSpeed(0);
            highPlay.SetSpeed(0);
            int at = hasBase ? 1 : 0;
            graph.Connect(lowPlay, 0, mixer, at);
            graph.Connect(highPlay, 0, mixer, at + 1);
            mixer.SetInputWeight(at, 0f);
            mixer.SetInputWeight(at + 1, 0f);
            var output = AnimationPlayableOutput.Create(graph, "Repair", anim);
            output.SetSourcePlayable(mixer);
            anim.runtimeAnimatorController = null;
            graph.Play();
            ClipOn = true;
            return true;
        }

        void StopClip()
        {
            if (graph.IsValid()) graph.Destroy();
            if (anim != null && savedController != null) anim.runtimeAnimatorController = savedController;
            savedController = null;
            if (upright != null && uprightHeld) upright.enabled = uprightWasOn;
            uprightHeld = false;
            upright = null;
            ClipOn = false;
            ClipWeight = 0f;
            ctrlPlay = default;
            lowPlay = default;
            highPlay = default;
        }

        void LateUpdate()
        {
            if (bar != null && bar.gameObject.activeSelf) PlaceBar();
            if (motor != null && motor.animator != null && motor.animator != anim) { StopClip(); Cull(false); Bones(); }
            // the wrench mesh only. The body is whatever the clip posed.
            ShowWrench(Weight > 0.5f);
            Cull(Weight > 0.001f);
        }

        void ShowWrench(bool show)
        {
            if (!show) { if (wrench != null && wrench.gameObject.activeSelf) wrench.gameObject.SetActive(false); return; }
            if (handR == null || loR == null) return;
            if (wrench == null && !MakeWrench()) return;
            if (!wrench.gameObject.activeSelf) wrench.gameObject.SetActive(true);
            Vector3 along = handR.position - loR.position; if (along.sqrMagnitude < 1e-6f) along = transform.forward;
            along.Normalize();
            // the head points at the panel from the hand, so the pull still reads as work on the car
            Vector3 toWork = WorkPoint - handR.position;
            if (toWork.sqrMagnitude > 0.04f) along = Vector3.Slerp(along, toWork.normalized, 0.8f).normalized;
            // a small rock. A 110 degree twist turned the thin head edge-on and it disappeared in the frame.
            float twist = Mathf.Sin(StrokePhase * Mathf.PI * 2f) * 25f;
            wrench.SetPositionAndRotation(handR.position + along * 0.02f, Quaternion.LookRotation(along, Vector3.up) * Quaternion.AngleAxis(twist, Vector3.forward));
        }

        /// <summary>A yellow wrench, a handle and an open head, made here (nothing ships as an asset).</summary>
        bool MakeWrench()
        {
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return false;
            wrenchMat = new Material(fx.particleMat) { name = "Wrench" };
            wrenchMat.SetTexture("_BaseMap", Texture2D.whiteTexture); wrenchMat.SetColor("_BaseColor", new Color(0.95f, 0.72f, 0.08f, 1f));
            wrenchMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            var go = new GameObject("Wrench"); wrench = go.transform;
            var mesh = new Mesh { name = "Wrench" };
            var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            Box(v, t, new Vector3(0f, 0f, 0.14f), new Vector3(0.045f, 0.028f, 0.28f));
            Box(v, t, new Vector3(0f, 0f, 0.32f), new Vector3(0.12f, 0.045f, 0.08f));
            Box(v, t, new Vector3(0f, 0f, -0.02f), new Vector3(0.06f, 0.03f, 0.05f));
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = wrenchMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return true;
        }

        static void Box(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<int> t, Vector3 c, Vector3 s)
        {
            int o = v.Count; Vector3 h = s * 0.5f;
            for (int i = 0; i < 8; i++) v.Add(c + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z));
            int[] q = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };
            for (int f = 0; f < 6; f++) { int a = o + q[f * 4], b = o + q[f * 4 + 1], cc = o + q[f * 4 + 2], d = o + q[f * 4 + 3]; t.Add(a); t.Add(b); t.Add(cc); t.Add(a); t.Add(cc); t.Add(d); }
        }

        // ---------------------------------------------------------------- the bar over the car

        void Bar(CarController working)
        {
            var done = ShiftDirector.WrenchDoneCar;
            bool showDone = working == null && done != null && Time.unscaledTime - ShiftDirector.WrenchDoneAt < 1.6f;
            var car = working != null ? working : showDone ? done : null;
            if (car == null) { if (bar != null && bar.gameObject.activeSelf) bar.gameObject.SetActive(false); return; }
            if (bar == null && !MakeBar()) return;
            barCar = car; barWorking = working;
            PlaceBar();
            float k = working != null ? ShiftDirector.WrenchProgress : 1f;
            BarFill = k;
            fill.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);
            fill.GetComponent<Image>().color = working != null ? new Color(0f, 0.83f, 0.72f, 1f) : new Color(0.83f, 0.66f, 0.26f, 1f);
            label.text = working != null ? "REPAIRING " + Mathf.Clamp(Mathf.RoundToInt(k * 100f), 1, 99) + "%" : "REPAIRED";
        }

        CarController barCar, barWorking;

        /// <summary>Puts the bar over the roof as the camera sees it now. Run again in LateUpdate, after the camera has followed
        /// him this frame, and by a test that renders into a picture of another shape.</summary>
        public void PlaceBar()
        {
            if (bar == null || barCar == null || !bar.gameObject.activeSelf && barWorking == null && ShiftDirector.WrenchDoneCar != barCar) return;
            var car = barCar; var working = barWorking;
            var cam = Camera.main; var canvas = CombatFx.Instance != null ? CombatFx.Instance.canvas : null;
            if (cam == null || canvas == null) return;
            var box = car.GetComponent<BoxCollider>();
            // over the roof right where he works, not over the middle of the car: a long car's middle can sit off the edge of the
            // frame or under the shift panel (photo test, 9ca7f6b: the bar sat on the panel at the top left)
            Vector3 top = box != null ? box.bounds.center + Vector3.up * (box.bounds.extents.y + RoofGap) : car.transform.position + Vector3.up * 1.5f;
            if (box != null && working != null) { Vector3 near = box.ClosestPoint(transform.position + Vector3.up * 0.75f); top = new Vector3(Mathf.Lerp(top.x, near.x, 0.8f), top.y, Mathf.Lerp(top.z, near.z, 0.8f)); }
            // pinned by the viewport, not by screen pixels: the same spot over the roof at any screen size or canvas scale,
            // and held inside the frame when the roof is near an edge
            var vp = cam.WorldToViewportPoint(top);
            if (vp.z < 0f) { bar.gameObject.SetActive(false); return; }
            if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);
            var at = new Vector2(Mathf.Clamp(vp.x, 0.22f, 0.78f), Mathf.Clamp(vp.y, 0.12f, 0.8f));
            bar.anchorMin = at; bar.anchorMax = at; bar.anchoredPosition = Vector2.zero;
            BarAt = at; BarOver = top;
        }

        /// <summary>How far over the top of the car's box the bar's lower edge sits (m). 0.55 to its middle put it a third of the
        /// screen up over the lot behind (photo test, c9bbaa6); now its lower edge sits just over the roof.</summary>
        public const float RoofGap = 0.12f;
        /// <summary>Where the bar was put last, in viewport terms, and the point over the roof it marks (tests read them).</summary>
        public Vector2 BarAt { get; private set; }
        public Vector3 BarOver { get; private set; }

        bool MakeBar()
        {
            var fx = CombatFx.Instance; if (fx == null || fx.canvas == null || fx.font == null) return false;
            var root = new GameObject("Repair Bar", typeof(RectTransform)); bar = (RectTransform)root.transform;
            bar.SetParent(fx.canvas, false); bar.sizeDelta = new Vector2(250f, 66f); bar.pivot = new Vector2(0.5f, 0f);   // its lower edge on the point over the roof
            var frame = new GameObject("Frame", typeof(RectTransform)); var fr = (RectTransform)frame.transform; fr.SetParent(bar, false);
            fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(1f, 0f); fr.pivot = new Vector2(0.5f, 0f); fr.sizeDelta = new Vector2(0f, 22f); fr.anchoredPosition = Vector2.zero;
            back = frame.AddComponent<Image>(); back.color = new Color(0.03f, 0.06f, 0.12f, 0.85f); back.raycastTarget = false;
            var f = new GameObject("Fill", typeof(RectTransform)); fill = (RectTransform)f.transform; fill.SetParent(fr, false);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.offsetMin = new Vector2(3f, 3f); fill.offsetMax = new Vector2(-3f, -3f);
            var fi = f.AddComponent<Image>(); fi.raycastTarget = false;
            var l = new GameObject("Label", typeof(RectTransform)); var lr = (RectTransform)l.transform; lr.SetParent(bar, false);
            lr.anchorMin = new Vector2(0f, 1f); lr.anchorMax = new Vector2(1f, 1f); lr.pivot = new Vector2(0.5f, 1f); lr.sizeDelta = new Vector2(0f, 40f); lr.anchoredPosition = Vector2.zero;
            label = l.AddComponent<Text>(); label.font = fx.font; label.fontSize = 26; label.fontStyle = FontStyle.Bold; label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.91f, 0.89f, 0.85f, 1f); label.raycastTarget = false; label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sh = l.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            root.SetActive(false);
            return true;
        }
    }
}
