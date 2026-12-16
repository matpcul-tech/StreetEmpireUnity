// The Mechanic at work (playtest v76z31, Dec 15: "make it where we can tell we are fixing the car", and "if we need to
// do animations with the actual game charactors maybe we should"). The UAL pack has no repair clip. RepairClipAuthor
// writes two humanoid clips (a low stroke at the wheel, a higher one at the panel) and this plays them on the worn
// body's Animator, blended by how far the job has gone, so the same character is visibly working and the motion
// climbs the car with the bar. His feet are planted on the ground after the clip. If the clips are missing, the
// older posed crouch still runs. Sparks come off the panel, and a bar over the car fills with the percent, then
// reads REPAIRED. ShiftDirector raises the car's health with the work, so its smoke thins and stops and the burnt
// tint lifts as he goes.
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

        /// <summary>How deep he crouches (m) and how far his back bends over the car (degrees) at full pose.</summary>
        public const float Crouch = 0.24f, Lean = 30f;
        /// <summary>How the pose follows the repair (Matthew, Dec 15: "there is no way to tell how far along it is but with
        /// the animation it should be fine"). Early he is down low with the wrench at the wheel arch; by the middle his hand is
        /// on the panel; near the end he rises, his back straightens and the wrench works the top of the body, so the body
        /// itself shows where the job is. Pose only: nothing here touches lights, shadows or the ground.</summary>
        public static float HandRise(float k) => Mathf.Lerp(-0.3f, 0.2f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, k)));
        public static float CrouchShare(float k) => 1f - 0.65f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, k));
        public static float LeanShare(float k) => 1f - 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, k));
        /// <summary>The repair share the pose was last drawn at (0 to 1).</summary>
        public float PoseProgress { get; private set; }
        /// <summary>True while the repair clips are playing on his Animator. False when the posed fallback is all he has.</summary>
        public bool ClipOn { get; private set; }
        /// <summary>Where he is in the wrench stroke, 0 to 1, looping.</summary>
        public float StrokePhase { get; private set; }
        /// <summary>From the car body to his middle while he works.</summary>
        public const float Reach = 0.62f;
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
        Transform hips, spine, chest, head, thL, thR, shL, shR, ftL, ftR, upL, upR, loL, loR, handL, handR;
        Transform wrench; Material wrenchMat;
        RectTransform bar, fill; Text label; Image back;
        float nextSpark, workT;
        bool stepping;
        // a culled Animator leaves last frame's posed bones: posing them again would add up
        Vector3 posedHips; bool posed;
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
            hips = null; posed = false;
            if (anim != null && anim.isHuman)
            {
                Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
                hips = B(HumanBodyBones.Hips); spine = B(HumanBodyBones.Spine); chest = B(HumanBodyBones.Chest); head = B(HumanBodyBones.Head);
                thL = B(HumanBodyBones.LeftUpperLeg); thR = B(HumanBodyBones.RightUpperLeg); shL = B(HumanBodyBones.LeftLowerLeg); shR = B(HumanBodyBones.RightLowerLeg);
                ftL = B(HumanBodyBones.LeftFoot); ftR = B(HumanBodyBones.RightFoot);
                upL = B(HumanBodyBones.LeftUpperArm); upR = B(HumanBodyBones.RightUpperArm); loL = B(HumanBodyBones.LeftLowerArm); loR = B(HumanBodyBones.RightLowerArm);
                handL = B(HumanBodyBones.LeftHand); handR = B(HumanBodyBones.RightHand);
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

        // The clips are the work: a low stroke and a high one, blended by the job. The controller stays underneath
        // so the walk still plays while he steps up to the car, then gives way as the stroke takes over.
        void DriveClip()
        {
            if (motor != null && motor.animator != null && motor.animator != anim) { StopClip(); Bones(); }
            bool want = (ShiftDirector.Wrenching || Weight > 0.02f) && hips != null;
            Cull(want);
            if (want && !ClipOn) StartClip();
            if (!ClipOn) return;
            float w = Mathf.SmoothStep(0f, 1f, Weight);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, PoseProgress));
            if (mixer.IsValid())
            {
                if (ctrlPlay.IsValid())
                {
                    mixer.SetInputWeight(0, 1f - w);
                    mixer.SetInputWeight(1, w * (1f - k));
                    mixer.SetInputWeight(2, w * k);
                    ctrlPlay.SetFloat(SpeedId, stepping ? 1.7f : (motor != null ? motor.PlanarSpeed : 0f));
                    ctrlPlay.SetBool(GroundedId, motor == null || motor.Grounded);
                }
                else
                {
                    mixer.SetInputWeight(0, 1f - k);
                    mixer.SetInputWeight(1, k);
                }
            }
            float len = lowClip != null && lowClip.length > 0.05f ? lowClip.length : 1f;
            double t = workT % len;
            StrokePhase = (float)(t / len);
            if (lowPlay.IsValid()) { lowPlay.SetTime(t); lowPlay.SetSpeed(0); }
            if (highPlay.IsValid()) { highPlay.SetTime(t); highPlay.SetSpeed(0); }
            // the walk still stands him up. Once the stroke has hold of him, leave the clip's back and arms alone.
            if (upright == null) upright = GetComponent<UprightBody>();
            if (upright != null)
            {
                if (!uprightHeld) { uprightWasOn = upright.enabled; uprightHeld = true; }
                upright.enabled = uprightWasOn && Weight < 0.35f;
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
            ctrlPlay = default;
            lowPlay = default;
            highPlay = default;
        }

        void LateUpdate()
        {
            if (bar != null && bar.gameObject.activeSelf) PlaceBar();
            if (motor != null && motor.animator != null && motor.animator != anim) { StopClip(); Cull(false); Bones(); }
            ShowWrench(false);
            Cull(Weight > 0.001f);
            if (Weight <= 0.001f || hips == null) { posed = false; return; }
            if (ClipOn)
            {
                // the clip already posed the stroke. Do not write the arms again or the clip disappears.
                // Plant the feet. If the clip left the legs straight, use the old crouch on the legs only.
                if (!(posed && hips.localPosition == posedHips))
                {
                    if (KneeBend() < 45f) CrouchLegs();
                    else Plant();
                }
                ShowWrench(Weight > 0.5f);
                return;
            }
            if (posed && hips.localPosition == posedHips) { ShowWrench(Weight > 0.5f); return; }
            float w = Mathf.SmoothStep(0f, 1f, Weight);
            Vector3 right = transform.right, up = Vector3.up;
            float prog = ShiftDirector.Wrenching ? Mathf.Clamp01(ShiftDirector.WrenchProgress) : 1f;
            PoseProgress = prog;
            CrouchLegs();
            // the back over the car, the head down at the work. Fallback only: the clip owns this when it is playing.
            float lean = Lean * LeanShare(prog);
            Turn(spine, lean * 0.6f * w, right); Turn(chest != null ? chest : spine, lean * 0.4f * w, right);
            Turn(head, Mathf.Lerp(18f, 8f, prog) * w, right);
            // hands on the panel: the right one works the wrench in a small circle, the left braces beside it
            float k = workT * Mathf.PI * 2f * 1.6f;
            Vector3 at = WorkPoint + up * HandRise(prog);
            Vector3 workR = at + right * 0.06f + (right * Mathf.Sin(k) * 0.07f + up * Mathf.Cos(k) * 0.06f);
            Vector3 workL = at - right * 0.22f + up * 0.04f;
            Arm(upR, loR, handR, workR, right, w);
            Arm(upL, loL, handL, workL, -right, w);
            ShowWrench(w > 0.5f);
            posedHips = hips.localPosition; posed = true;
        }

        /// <summary>Knee bend in degrees, 0 when the leg is straight. Used to see if the clip already crouched.</summary>
        float KneeBend()
        {
            if (thR == null || shR == null || ftR == null) return 0f;
            return Vector3.Angle(shR.position - thR.position, ftR.position - shR.position);
        }

        /// <summary>The old crouch, legs only: knees forward, shins back, feet flat, hips down. Shallower near the end of the job.</summary>
        void CrouchLegs()
        {
            float w = Mathf.SmoothStep(0f, 1f, Weight);
            Vector3 right = transform.right;
            float drop = Crouch * CrouchShare(PoseProgress) * w;
            float len = (thL != null && shL != null && ftL != null) ? Vector3.Distance(thL.position, shL.position) + Vector3.Distance(shL.position, ftL.position) : 0.85f;
            float a = Mathf.Acos(Mathf.Clamp(1f - drop / Mathf.Max(0.3f, len), 0.2f, 1f)) * Mathf.Rad2Deg;
            Turn(thL, -a, right); Turn(thR, -a, right); Turn(shL, 2f * a, right); Turn(shR, 2f * a, right); Turn(ftL, -a, right); Turn(ftR, -a, right);
            hips.position -= Vector3.up * drop;
            posedHips = hips.localPosition; posed = true;
        }

        /// <summary>Drops or lifts the hips so the lower foot meets the ground. The clip keeps the leg bend.</summary>
        void Plant()
        {
            float ground = transform.position.y + 0.03f;
            float foot = ftL != null ? ftL.position.y : ground;
            if (ftR != null) foot = ftL != null ? Mathf.Min(foot, ftR.position.y) : ftR.position.y;
            float drop = Mathf.Clamp(foot - ground, -0.2f, 0.5f);
            if (Mathf.Abs(drop) > 0.005f) hips.position -= Vector3.up * drop;
            posedHips = hips.localPosition; posed = true;
        }

        static void Turn(Transform b, float deg, Vector3 axis)
        {
            if (b == null || Mathf.Abs(deg) < 0.01f) return;
            b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
        }

        /// <summary>Upper arm toward an elbow point bent out and down, then the forearm to the hand point.</summary>
        static void Arm(Transform sh, Transform el, Transform hand, Vector3 target, Vector3 outward, float w)
        {
            if (sh == null || el == null) return;
            Vector3 elbow = Vector3.Lerp(sh.position, target, 0.5f) + outward * 0.1f + Vector3.down * 0.12f;
            Aim(sh, el.position, elbow, w);
            if (hand != null) Aim(el, hand.position, target, w);
        }

        static void Aim(Transform bone, Vector3 tip, Vector3 want, float w)
        {
            Vector3 limb = tip - bone.position, to = want - bone.position;
            if (limb.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(limb, to), w) * bone.rotation;
        }

        void ShowWrench(bool show)
        {
            if (!show) { if (wrench != null && wrench.gameObject.activeSelf) wrench.gameObject.SetActive(false); return; }
            if (handR == null || loR == null) return;
            if (wrench == null && !MakeWrench()) return;
            if (!wrench.gameObject.activeSelf) wrench.gameObject.SetActive(true);
            Vector3 along = handR.position - loR.position; if (along.sqrMagnitude < 1e-6f) along = transform.forward;
            along.Normalize();
            float twist = Mathf.Sin(StrokePhase * Mathf.PI * 2f) * 70f;
            wrench.SetPositionAndRotation(handR.position + along * 0.05f, Quaternion.LookRotation(along, transform.right) * Quaternion.AngleAxis(twist, Vector3.forward));
        }

        /// <summary>A plain steel wrench, a handle and an open head, made here (nothing ships as an asset).</summary>
        bool MakeWrench()
        {
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return false;
            wrenchMat = new Material(fx.particleMat) { name = "Wrench" };
            wrenchMat.SetTexture("_BaseMap", Texture2D.whiteTexture); wrenchMat.SetColor("_BaseColor", new Color(0.3f, 0.32f, 0.36f, 1f));
            wrenchMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            var go = new GameObject("Wrench"); wrench = go.transform;
            var mesh = new Mesh { name = "Wrench" };
            var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            Box(v, t, new Vector3(0f, 0f, 0.1f), new Vector3(0.022f, 0.012f, 0.22f));
            Box(v, t, new Vector3(0f, 0f, 0.235f), new Vector3(0.06f, 0.014f, 0.05f));
            Box(v, t, new Vector3(0f, 0f, -0.02f), new Vector3(0.04f, 0.014f, 0.04f));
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
