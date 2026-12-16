// The repair stroke (Matthew, Dec 15: he still is not animated and working on the car). The UAL pack has no
// crouch, kneel, or repair clip, and the posed crouch does not read as work. This writes two humanoid clips
// on the mechanic's own avatar: a low looping stroke at the wheel, and a higher one at the panel. Muscle
// signs are measured on that rig, then the same curves retarget onto any body that does the repair.
// RepairWork plays the clips. Nothing here touches lights, shadows, or the ground.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class RepairClipAuthor
    {
        public const int Version = 2;
        public const string LowAsset = "Assets/Resources/Repair/RepairLow.anim";
        public const string HighAsset = "Assets/Resources/Repair/RepairHigh.anim";
        const string MechFbx = "Assets/Art/Models/Characters/Peds/mech-m-1.fbx";
        const string VersionFile = "Assets/Art/Animations/repair-clip-version.txt";
        const float ClipLength = 1f;

        public static float MeasuredStroke, MeasuredRise, MeasuredHipDrop;
        public static string LastError = "";

        static bool busy, done;

        [InitializeOnLoadMethod]
        static void Boot() => EditorApplication.update += Tick;

        static void Tick()
        {
            if (done || busy) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MechFbx) == null) return;
            busy = true;
            try { done = Ensure(); }
            finally { busy = false; }
            if (done) EditorApplication.update -= Tick;
        }

        public static bool Ensure()
        {
            if (UpToDate()) return true;
            LastError = "";
            try
            {
                if (!Build()) return false;
                return UpToDate();
            }
            catch (System.Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Debug.LogError("[RepairClip] " + LastError);
                return false;
            }
        }

        static bool UpToDate()
        {
            if (!File.Exists(VersionFile) || !File.Exists(LowAsset) || !File.Exists(HighAsset)) return false;
            var lines = File.ReadAllText(VersionFile).Replace("\r", "").Split('\n');
            if (lines.Length < 4 || lines[0].Trim() != Version.ToString()) return false;
            if (!float.TryParse(lines[1], NumberStyles.Float, CultureInfo.InvariantCulture, out MeasuredStroke)) return false;
            if (!float.TryParse(lines[2], NumberStyles.Float, CultureInfo.InvariantCulture, out MeasuredRise)) return false;
            if (!float.TryParse(lines[3], NumberStyles.Float, CultureInfo.InvariantCulture, out MeasuredHipDrop)) return false;
            return MeasuredStroke > 0.28f && MeasuredRise > 0.06f && MeasuredHipDrop > 0.14f;
        }

        static bool Build()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MechFbx);
            if (fbx == null) { LastError = "missing " + MechFbx; Debug.LogError("[RepairClip] " + LastError); return false; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            HumanPoseHandler handler = null;
            try
            {
                var anim = go.GetComponentInChildren<Animator>();
                if (anim == null || anim.avatar == null || !anim.avatar.isHuman)
                {
                    LastError = "mechanic avatar is not a humanoid";
                    Debug.LogError("[RepairClip] " + LastError);
                    return false;
                }
                go.SetActive(true);
                anim.enabled = true;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.Update(0f);
                handler = new HumanPoseHandler(anim.avatar, anim.transform);
                var pose = new HumanPose { muscles = new float[HumanTrait.MuscleCount] };
                handler.GetHumanPose(ref pose);
                if (pose.muscles == null || pose.muscles.Length == 0)
                {
                    LastError = "no muscles on the mechanic";
                    Debug.LogError("[RepairClip] " + LastError);
                    return false;
                }
                if (pose.bodyRotation == new Quaternion(0f, 0f, 0f, 0f)) pose.bodyRotation = Quaternion.identity;
                var job = new Job(anim, handler, pose);
                if (!job.Probe()) { LastError = job.Error; Debug.LogError("[RepairClip] " + LastError); return false; }
                job.Tune();
                if (job.Stroke <= 0.28f || job.Rise <= 0.06f || job.HipDrop <= 0.14f)
                    LastError = "pose too small, stroke " + job.Stroke.ToString("F3", CultureInfo.InvariantCulture)
                        + " rise " + job.Rise.ToString("F3", CultureInfo.InvariantCulture)
                        + " hip " + job.HipDrop.ToString("F3", CultureInfo.InvariantCulture);
                var low = job.Bake("RepairLow", false);
                var high = job.Bake("RepairHigh", true);
                Directory.CreateDirectory("Assets/Resources/Repair");
                Directory.CreateDirectory("Assets/Art/Animations");
                Write(low, LowAsset);
                Write(high, HighAsset);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(LowAsset, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(HighAsset, ImportAssetOptions.ForceUpdate);
                MeasuredStroke = job.Stroke;
                MeasuredRise = job.Rise;
                MeasuredHipDrop = job.HipDrop;
                File.WriteAllText(VersionFile,
                    Version.ToString(CultureInfo.InvariantCulture) + "\n"
                    + MeasuredStroke.ToString("F4", CultureInfo.InvariantCulture) + "\n"
                    + MeasuredRise.ToString("F4", CultureInfo.InvariantCulture) + "\n"
                    + MeasuredHipDrop.ToString("F4", CultureInfo.InvariantCulture) + "\n");
                Debug.Log($"[RepairClip] {job.Report} stroke {MeasuredStroke:F3} m, rise {MeasuredRise:F3} m, hip drop {MeasuredHipDrop:F3} m");
                return true;
            }
            finally
            {
                handler?.Dispose();
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        static void Write(AnimationClip clip, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
        }

        sealed class Job
        {
            readonly Animator anim;
            readonly HumanPoseHandler handler;
            readonly Vector3 bodyPos;
            readonly Quaternion bodyRot;
            readonly float[] baseline;
            readonly Dictionary<string, int> index = new Dictionary<string, int>();
            readonly Tune tune = new Tune();
            Signs signs;
            float bodyScale = 1f;
            public float Stroke, Rise, HipDrop;
            public string Report = "", Error = "";

            public Job(Animator anim, HumanPoseHandler handler, HumanPose pose)
            {
                this.anim = anim;
                this.handler = handler;
                bodyPos = pose.bodyPosition;
                bodyRot = pose.bodyRotation;
                int n = HumanTrait.MuscleCount;
                baseline = new float[n];
                int have = pose.muscles == null ? 0 : pose.muscles.Length;
                for (int i = 0; i < n && i < have; i++) baseline[i] = pose.muscles[i];
                var names = HumanTrait.MuscleName;
                for (int i = 0; i < names.Length && i < n; i++) index[names[i]] = i;
            }

            int Id(string muscle) => index.TryGetValue(muscle, out var i) ? i : -1;

            Transform Bone(HumanBodyBones b) => anim.GetBoneTransform(b);

            void Apply(float[] muscles)
            {
                var p = new HumanPose { bodyPosition = bodyPos, bodyRotation = bodyRot, muscles = (float[])muscles.Clone() };
                handler.SetHumanPose(ref p);
            }

            float Toward(int muscle, Transform bone, Vector3 axis)
            {
                if (muscle < 0 || bone == null) return 1f;
                Apply(baseline);
                Vector3 p0 = bone.position;
                var m = (float[])baseline.Clone();
                m[muscle] = Mathf.Clamp(baseline[muscle] + 0.6f, -1.2f, 1.2f);
                Apply(m);
                return Mathf.Sign(Vector3.Dot(bone.position - p0, axis));
            }

            float Shorten(int muscle, System.Func<float> length)
            {
                if (muscle < 0) return -1f;
                var m = (float[])baseline.Clone();
                m[muscle] = Mathf.Clamp(baseline[muscle] + 0.6f, -1.2f, 1.2f);
                Apply(m);
                float plus = length();
                m[muscle] = Mathf.Clamp(baseline[muscle] - 0.6f, -1.2f, 1.2f);
                Apply(m);
                float minus = length();
                return plus <= minus ? 1f : -1f;
            }

            float BendMore(int muscle, System.Func<float> bend)
            {
                if (muscle < 0) return -1f;
                var m = (float[])baseline.Clone();
                m[muscle] = Mathf.Clamp(baseline[muscle] + 0.6f, -1.2f, 1.2f);
                Apply(m);
                float plus = bend();
                m[muscle] = Mathf.Clamp(baseline[muscle] - 0.6f, -1.2f, 1.2f);
                Apply(m);
                float minus = bend();
                return plus >= minus ? 1f : -1f;
            }

            float FlatFoot(int muscle, Transform foot, float[] crouched)
            {
                if (muscle < 0 || foot == null) return 1f;
                var plus = (float[])crouched.Clone();
                plus[muscle] = Mathf.Clamp(plus[muscle] + 0.45f, -1.2f, 1.2f);
                Apply(plus);
                float upPlus = Vector3.Dot(foot.up, Vector3.up);
                var minus = (float[])crouched.Clone();
                minus[muscle] = Mathf.Clamp(minus[muscle] - 0.45f, -1.2f, 1.2f);
                Apply(minus);
                float upMinus = Vector3.Dot(foot.up, Vector3.up);
                return upPlus >= upMinus ? 1f : -1f;
            }

            static float KneeAngle(Transform hip, Transform knee, Transform foot)
            {
                if (hip == null || knee == null || foot == null) return 0f;
                return Vector3.Angle(knee.position - hip.position, foot.position - knee.position);
            }

            public bool Probe()
            {
                var handR = Bone(HumanBodyBones.RightHand);
                var handL = Bone(HumanBodyBones.LeftHand);
                var head = Bone(HumanBodyBones.Head);
                var hip = Bone(HumanBodyBones.Hips);
                if (handR == null || head == null || hip == null) { Error = "mechanic rig is missing a hand, head, or hips"; return false; }
                Apply(baseline);
                float height = head.position.y - anim.transform.position.y;
                if (height > 0.4f) bodyScale = height / 1.75f;
                Vector3 fwd = anim.transform.forward;
                Vector3 up = Vector3.up;
                var shR = Bone(HumanBodyBones.RightUpperArm);
                var shL = Bone(HumanBodyBones.LeftUpperArm);
                var kneeR = Bone(HumanBodyBones.RightLowerLeg);
                var kneeL = Bone(HumanBodyBones.LeftLowerLeg);
                var hipR = Bone(HumanBodyBones.RightUpperLeg);
                var hipL = Bone(HumanBodyBones.LeftUpperLeg);
                var ftR = Bone(HumanBodyBones.RightFoot);
                var ftL = Bone(HumanBodyBones.LeftFoot);
                signs = new Signs
                {
                    armFwd = Toward(Id("Right Arm Front-Back"), handR, fwd),
                    armUp = Toward(Id("Right Arm Down-Up"), handR, up),
                    bend = Shorten(Id("Right Forearm Stretch"), () => shR == null ? 1f : Vector3.Distance(handR.position, shR.position)),
                    twist = 1f,
                    leftFwd = Toward(Id("Left Arm Front-Back"), handL != null ? handL : handR, fwd),
                    leftUp = Toward(Id("Left Arm Down-Up"), handL != null ? handL : handR, up),
                    leftBend = Shorten(Id("Left Forearm Stretch"), () => handL == null || shL == null ? 1f : Vector3.Distance(handL.position, shL.position)),
                    lean = Toward(Id("Spine Front-Back"), head, fwd),
                    nod = Toward(Id("Head Nod Down-Up"), head, -up),
                    kneeR = Toward(Id("Right Upper Leg Front-Back"), kneeR, fwd),
                    kneeL = Toward(Id("Left Upper Leg Front-Back"), kneeL != null ? kneeL : kneeR, fwd),
                    shinR = BendMore(Id("Right Lower Leg Stretch"), () => KneeAngle(hipR, kneeR, ftR)),
                    shinL = BendMore(Id("Left Lower Leg Stretch"), () => KneeAngle(hipL, kneeL, ftL)),
                };
                signs.chest = signs.lean;
                signs.upper = signs.lean;
                signs.neck = signs.nod;
                // feet: whichever muscle value plants the sole after the crouch
                var crouched = Muscles(false, 0f);
                signs.footR = FlatFoot(Id("Right Foot Up-Down"), ftR, crouched);
                signs.footL = FlatFoot(Id("Left Foot Up-Down"), ftL, crouched);
                Report = $"scale {bodyScale:F2}, fwd {signs.armFwd:F0}, up {signs.armUp:F0}, bend {signs.bend:F0}, lean {signs.lean:F0}, nod {signs.nod:F0}, knee {signs.kneeR:F0}, shin {signs.shinR:F0}, foot {signs.footR:F0}";
                return true;
            }

            public void Tune()
            {
                // The first pass aimed both poses overhead, so the hand only moved 0.25 m and the game view showed
                // arms in the air. Keep the pull down and bent, the push forward and open, and do not lift both.
                float needStroke = 0.30f, needRise = 0.08f, needHip = 0.16f;
                for (int pass = 0; pass < 8; pass++)
                {
                    Sample();
                    var low = Local(false, 0.5f);
                    var high = Local(true, 0.5f);
                    bool ok = Stroke >= needStroke && Rise >= needRise && HipDrop >= needHip
                        && low.z > 0.08f * bodyScale && low.y > 0.35f * bodyScale && low.y < 0.85f * bodyScale
                        && high.y > low.y + needRise && high.y < 1.15f * bodyScale;
                    if (ok) break;
                    if (Stroke < needStroke) { tune.fwdPush += 0.06f; tune.bendPull += 0.05f; tune.swing += 0.06f; tune.upStroke += 0.04f; }
                    if (Rise < needRise || high.y < low.y + needRise) { tune.upHigh += 0.06f; tune.upStroke += 0.03f; }
                    if (low.z < 0.08f * bodyScale) tune.fwdPush += 0.08f;
                    if (low.y > 0.85f * bodyScale) { tune.upLow -= 0.1f; tune.upHigh -= 0.08f; }
                    if (low.y < 0.35f * bodyScale) { tune.upLow += 0.06f; tune.upHigh += 0.04f; }
                    if (high.y > 1.15f * bodyScale) tune.upHigh -= 0.08f;
                    if (HipDrop < needHip) { tune.crouchLow += 0.1f; tune.crouchHigh += 0.04f; }
                    tune.Clamp();
                }
                Sample();
            }

            void Sample()
            {
                Apply(baseline);
                float baseHip = Bone(HumanBodyBones.Hips).position.y;
                float baseFoot = FootY();
                Apply(Muscles(false, 0f));
                Vector3 pull = Bone(HumanBodyBones.RightHand).position;
                float crouchHip = Bone(HumanBodyBones.Hips).position.y;
                float crouchFoot = FootY();
                Apply(Muscles(false, 0.5f));
                Vector3 push = Bone(HumanBodyBones.RightHand).position;
                float lowY = push.y;
                Apply(Muscles(true, 0.5f));
                float highY = Bone(HumanBodyBones.RightHand).position.y;
                Stroke = Vector3.Distance(pull, push);
                Rise = highY - lowY;
                float plant = crouchFoot - baseFoot;
                HipDrop = (baseHip - crouchHip) + Mathf.Max(0f, plant);
            }

            Vector3 Local(bool high, float t)
            {
                Apply(Muscles(high, t));
                return anim.transform.InverseTransformPoint(Bone(HumanBodyBones.RightHand).position);
            }

            float FootY()
            {
                var a = Bone(HumanBodyBones.LeftFoot);
                var b = Bone(HumanBodyBones.RightFoot);
                float y = a != null ? a.position.y : 0f;
                if (b != null) y = a != null ? Mathf.Min(y, b.position.y) : b.position.y;
                return y;
            }

            float Wave(float t) => 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);

            float[] Muscles(bool high, float t)
            {
                var m = (float[])baseline.Clone();
                float push = Wave(t);
                // pull is down and bent (the wheel). push is forward and open (into the panel). Neither is overhead.
                float up = (high ? tune.upHigh : tune.upLow) + tune.upStroke * (push - 0.35f);
                float lean = (high ? tune.leanHigh : tune.leanLow) + tune.leanStroke * push;
                float crouch = high ? tune.crouchHigh : tune.crouchLow;
                float swing = Mathf.Lerp(-tune.swing, tune.swing, push);
                Add(m, "Right Arm Front-Back", Mathf.Lerp(tune.fwdPull, tune.fwdPush, push) * signs.armFwd);
                Add(m, "Right Arm Down-Up", up * signs.armUp);
                Add(m, "Right Forearm Stretch", Mathf.Lerp(tune.bendPull, tune.bendPush, push) * signs.bend);
                Add(m, "Right Forearm Twist In-Out", Mathf.Lerp(-tune.twist, tune.twist, push));
                Add(m, "Right Shoulder Down-Up", up * 0.25f * signs.armUp);
                Add(m, "Right Shoulder Front-Back", Mathf.Lerp(tune.fwdPull, tune.fwdPush, push) * 0.2f * signs.armFwd);
                Add(m, "Spine Twist Left-Right", swing);
                Add(m, "Chest Twist Left-Right", swing * 0.55f);
                Add(m, "Right Hand Down-Up", Mathf.Lerp(0.15f, -0.1f, push) * signs.armUp);
                float brace = 1f - push * 0.25f;
                Add(m, "Left Arm Front-Back", Mathf.Lerp(tune.fwdPull + 0.15f, tune.fwdPush * 0.55f, brace) * signs.leftFwd);
                Add(m, "Left Arm Down-Up", (high ? tune.upHigh * 0.75f : tune.upLow * 0.85f) * signs.leftUp);
                Add(m, "Left Forearm Stretch", tune.bendPull * 0.55f * signs.leftBend);
                Add(m, "Left Shoulder Down-Up", (high ? tune.upHigh : tune.upLow) * 0.25f * signs.leftUp);
                Add(m, "Spine Front-Back", lean * signs.lean);
                Add(m, "Chest Front-Back", lean * 0.65f * signs.chest);
                Add(m, "UpperChest Front-Back", lean * 0.4f * signs.upper);
                Add(m, "Head Nod Down-Up", (0.22f + lean) * signs.nod);
                Add(m, "Neck Nod Down-Up", lean * 0.35f * signs.neck);
                Add(m, "Head Turn Left-Right", Mathf.Lerp(0.05f, 0.16f, push));
                Add(m, "Right Upper Leg Front-Back", crouch * signs.kneeR);
                Add(m, "Left Upper Leg Front-Back", crouch * signs.kneeL);
                Add(m, "Right Lower Leg Stretch", crouch * 1.05f * signs.shinR);
                Add(m, "Left Lower Leg Stretch", crouch * 1.05f * signs.shinL);
                Add(m, "Right Foot Up-Down", crouch * 0.55f * signs.footR);
                Add(m, "Left Foot Up-Down", crouch * 0.55f * signs.footL);
                return m;
            }

            void Add(float[] m, string muscle, float delta)
            {
                int i = Id(muscle);
                if (i < 0 || i >= m.Length) return;
                m[i] = Mathf.Clamp(m[i] + delta, -1.35f, 1.35f);
            }

            public AnimationClip Bake(string name, bool high)
            {
                var clip = new AnimationClip { name = name, frameRate = 30f, legacy = false };
                int n = baseline.Length;
                var samples = new float[5][];
                for (int s = 0; s < 5; s++) samples[s] = Muscles(high, s / 4f);
                var names = HumanTrait.MuscleName;
                for (int i = 0; i < n; i++)
                {
                    var keys = new Keyframe[5];
                    for (int s = 0; s < 5; s++) keys[s] = new Keyframe(s / 4f, samples[s][i]);
                    var curve = new AnimationCurve(keys) { preWrapMode = WrapMode.Loop, postWrapMode = WrapMode.Loop };
                    for (int s = 0; s < curve.length; s++) curve.SmoothTangents(s, 1f);
                    if (curve.length >= 2)
                    {
                        var a = curve[0];
                        var b = curve[curve.length - 1];
                        a.inTangent = b.inTangent;
                        b.outTangent = a.outTangent;
                        curve.MoveKey(0, a);
                        curve.MoveKey(curve.length - 1, b);
                    }
                    string prop = i < names.Length ? names[i] : null;
                    if (string.IsNullOrEmpty(prop)) continue;
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), prop), curve);
                }
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                settings.loopBlend = true;
                settings.keepOriginalOrientation = true;
                settings.keepOriginalPositionY = true;
                settings.keepOriginalPositionXZ = true;
                settings.heightFromFeet = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                return clip;
            }
        }

        sealed class Tune
        {
            public float fwdPull = 0.02f, fwdPush = 1.3f;
            public float upLow = -0.35f, upHigh = 0.15f, upStroke = 0.28f;
            public float bendPull = 1.2f, bendPush = 0.02f, twist = 0.75f, swing = 0.32f;
            public float leanLow = 0.4f, leanHigh = 0.16f, leanStroke = 0.1f;
            public float crouchLow = 0.7f, crouchHigh = 0.32f;

            public void Clamp()
            {
                fwdPull = Mathf.Clamp(fwdPull, -0.2f, 0.35f);
                fwdPush = Mathf.Clamp(fwdPush, 0.9f, 1.45f);
                upLow = Mathf.Clamp(upLow, -0.85f, 0.2f);
                upHigh = Mathf.Clamp(upHigh, -0.1f, 0.55f);
                upStroke = Mathf.Clamp(upStroke, 0.1f, 0.5f);
                bendPull = Mathf.Clamp(bendPull, 0.6f, 1.4f);
                bendPush = Mathf.Clamp(bendPush, 0f, 0.25f);
                twist = Mathf.Clamp(twist, 0.2f, 1.1f);
                swing = Mathf.Clamp(swing, 0.1f, 0.7f);
                leanLow = Mathf.Clamp(leanLow, 0.05f, 1f);
                leanHigh = Mathf.Clamp(leanHigh, 0.02f, leanLow);
                leanStroke = Mathf.Clamp(leanStroke, 0f, 0.3f);
                crouchLow = Mathf.Clamp(crouchLow, 0.2f, 1.3f);
                crouchHigh = Mathf.Clamp(crouchHigh, 0.08f, crouchLow);
            }
        }

        struct Signs
        {
            public float armFwd, armUp, bend, twist, leftFwd, leftUp, leftBend;
            public float lean, chest, upper, nod, neck;
            public float kneeL, kneeR, shinL, shinR, footL, footR;
        }
    }
}
