// The Mechanic at work (playtest v76z31, Dec 15: "make it where we can tell we are fixing the car", and "if we need to
// do animations with the actual game charactors maybe we should"). The clip set on Player.controller (Quaternius UAL,
// ual-clips.fbx) has no kneel, crouch, or repair clip, so the pose is made here on the real rig after the Animator runs:
// he turns to the car, steps in to arm's reach, drops into a crouch with his back bent over the body, and works a
// wrench at it with his right hand while the left braces on the panel. Sparks come off the panel, and a bar over the
// car fills with the percent, then reads REPAIRED. ShiftDirector raises the car's health with the work, so its smoke
// thins and stops and the burnt tint lifts as he goes.
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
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
        /// <summary>The hood, not the nearest panel. ClosestPoint put him at the tail or the flank, crouched
        /// back from the engine with the wrench in the air.</summary>
        public static Vector3 HoodPoint(CarController car, BoxCollider box)
        {
            if (car == null) return Vector3.zero;
            float nose = box != null ? box.center.z + box.size.z * 0.38f : 1.6f;
            var p = car.transform.TransformPoint(new Vector3(box != null ? box.center.x : 0f, 0.78f, nose));
            return p;
        }

        /// <summary>Where he stands to reach the hood: a step out from the front wing on the side he is already on.</summary>
        public static Vector3 StandPoint(CarController car, BoxCollider box, Vector3 from)
        {
            if (car == null) return from;
            float side = car.transform.InverseTransformPoint(from).x >= 0f ? 1f : -1f;
            float nose = box != null ? box.center.z + box.size.z * 0.32f : 1.4f;
            float outX = (box != null ? box.center.x : 0f) + side * ((box != null ? box.size.x * 0.5f : 0.9f) + Reach);
            var p = car.transform.TransformPoint(new Vector3(outX, 0f, nose));
            p.y = from.y;
            return p;
        }
        public Animator Rig => anim;

        PlayerMotor motor; CharacterController cc; Animator anim;
        Transform hips, spine, chest, head, thL, thR, shL, shR, ftL, ftR, upL, upR, loL, loR, handL, handR;
        Transform wrench; Material wrenchMat;
        RectTransform bar, fill; Text label; Image back;
        float nextSpark, workT;
        // a culled Animator leaves last frame's posed bones: posing them again would add up
        Vector3 posedHips; bool posed;
        static readonly int SpeedId = Animator.StringToHash("Speed");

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
            Cull(false);
            if (bar != null) Destroy(bar.gameObject);
            if (wrench != null) Destroy(wrench.gameObject);
            if (wrenchMat != null) Destroy(wrenchMat);
        }

        void Update()
        {
            bool on = ShiftDirector.Wrenching;
            var car = on ? ShiftDirector.WrenchCar : null;
            float gap = 9f;
            if (car != null)
            {
                var box = car.GetComponent<BoxCollider>();
                WorkPoint = HoodPoint(car, box);
                // stand beside the hood, then the wrench works the engine. Walking to the hood itself kept him
                // moving for the whole repair, so the crouch never started (PlaytestV76z31).
                var stand = StandPoint(car, box, transform.position);
                var d = stand - transform.position; d.y = 0f; gap = d.magnitude;
                // Reach is the stand-off from the wing, already built into StandPoint. Stopping Reach short of
                // the stand left him about 2.2 m from the hood (PlaytestV76z31).
                const float arrived = 0.08f;
                var face = gap > arrived ? d : WorkPoint - transform.position;
                face.y = 0f;
                if (face.sqrMagnitude > 0.0025f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 540f * Time.deltaTime);
                // he stopped short (Use works up to 2.6 m off the body): step onto the hood stand unless he is steering
                var c = PlayerControls.Instance; bool steering = c != null && c.Move.sqrMagnitude > 0.04f;
                if (!steering && gap > arrived && cc != null && cc.enabled)
                {
                    // on past the arrival line, not up to it: stopping at 0.08 exactly left him a rounding error short
                    // some runs, still turned to the stand and not the hood for the whole repair (CI, 91009c7: 42 degrees off)
                    float step = Mathf.Min(gap - arrived * 0.5f, 1.7f * Time.deltaTime);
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
            Weight = Mathf.MoveTowards(Weight, car != null && still && gap < 0.35f ? 1f : 0f, Time.deltaTime / 0.25f);
            Bar(car);
        }

        void LateUpdate()
        {
            if (bar != null && bar.gameObject.activeSelf) PlaceBar();
            if (motor != null && motor.animator != null && motor.animator != anim) { Cull(false); Bones(); }
            ShowWrench(false);
            Cull(Weight > 0.001f);
            if (Weight <= 0.001f || hips == null) { posed = false; return; }
            if (posed && hips.localPosition == posedHips) { ShowWrench(Weight > 0.5f); return; }
            float w = Mathf.SmoothStep(0f, 1f, Weight);
            Vector3 right = transform.right, up = Vector3.up;
            float prog = ShiftDirector.Wrenching ? Mathf.Clamp01(ShiftDirector.WrenchProgress) : 1f;
            PoseProgress = prog;
            // crouch: knees forward, shins back, feet flat, hips down; bent so the feet stay where they were. Shallower near the end.
            float drop = Crouch * CrouchShare(prog) * w;
            float len = (thL != null && shL != null && ftL != null) ? Vector3.Distance(thL.position, shL.position) + Vector3.Distance(shL.position, ftL.position) : 0.85f;
            float a = Mathf.Acos(Mathf.Clamp(1f - drop / Mathf.Max(0.3f, len), 0.2f, 1f)) * Mathf.Rad2Deg;
            Turn(thL, -a, right); Turn(thR, -a, right); Turn(shL, 2f * a, right); Turn(shR, 2f * a, right); Turn(ftL, -a, right); Turn(ftR, -a, right);
            hips.position -= up * drop;
            // the back over the car, the head down at the work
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

        internal static void Turn(Transform b, float deg, Vector3 axis)
        {
            if (b == null || Mathf.Abs(deg) < 0.01f) return;
            b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
        }

        /// <summary>Upper arm toward an elbow point bent out and down, then the forearm to the hand point.</summary>
        internal static void Arm(Transform sh, Transform el, Transform hand, Vector3 target, Vector3 outward, float w)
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
            wrench.SetPositionAndRotation(handR.position + along * 0.05f, Quaternion.LookRotation(along, transform.right));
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
