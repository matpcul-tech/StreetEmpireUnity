// Bakes the repair clips from a crouch and a wrench stroke on the mechanic, then plays those clips back
// through an Animator and keeps them only if that playback is a crouch with the hand in front, stroking,
// and the root still on the ground. Guessed muscle deltas stood him up with both arms overhead.
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace StreetEmpire.EditorTools
{
    public static class RepairClipAuthor
    {
        public const int Version = 6;
        public const string LowAsset = "Assets/Resources/Repair/RepairLow.anim";
        public const string HighAsset = "Assets/Resources/Repair/RepairHigh.anim";
        const string MechFbx = "Assets/Art/Models/Characters/Peds/mech-m-1.fbx";
        const string VersionFile = "Assets/Art/Animations/repair-clip-version.txt";

        public static float MeasuredStroke, MeasuredRise, MeasuredHipDrop, MeasuredHandY, MeasuredHandZ, MeasuredBackZ, MeasuredHighHip;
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
            if (lines.Length < 8 || lines[0].Trim() != Version.ToString()) return false;
            if (!F(lines[1], out MeasuredStroke) || !F(lines[2], out MeasuredRise) || !F(lines[3], out MeasuredHipDrop)) return false;
            if (!F(lines[4], out MeasuredHandY) || !F(lines[5], out MeasuredHandZ)) return false;
            if (!F(lines[6], out MeasuredBackZ) || !F(lines[7], out MeasuredHighHip)) return false;
            return Good(MeasuredStroke, MeasuredRise, MeasuredHipDrop, MeasuredHandY, MeasuredHandZ)
                && MeasuredBackZ > 0.22f && MeasuredHighHip > 0.14f && MeasuredHighHip < 0.36f;
        }

        static bool F(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        static bool Good(float stroke, float rise, float hip, float handY, float handZ) =>
            stroke > 0.28f && rise > 0.06f && hip > 0.14f && hip < 0.36f && handY < 1.0f && handY > 0.25f && handZ > 0.10f;

        static bool Build()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MechFbx);
            if (fbx == null) { LastError = "missing " + MechFbx; Debug.LogError("[RepairClip] " + LastError); return false; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            HumanPoseHandler handler = null;
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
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
                anim.applyRootMotion = false;
                anim.Update(0f);
                handler = new HumanPoseHandler(anim.avatar, anim.transform);
                var job = new Job(anim, handler);
                if (!job.BakeBest(out var low, out var high))
                {
                    LastError = job.Error;
                    Debug.LogError("[RepairClip] " + LastError);
                    return false;
                }
                Directory.CreateDirectory("Assets/Resources/Repair");
                Directory.CreateDirectory("Assets/Art/Animations");
                Write(low, LowAsset);
                Write(high, HighAsset);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(LowAsset, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(HighAsset, ImportAssetOptions.ForceUpdate);
                MeasuredStroke = job.Stroke; MeasuredRise = job.Rise; MeasuredHipDrop = job.HipDrop;
                MeasuredHandY = job.HandY; MeasuredHandZ = job.HandZ;
                File.WriteAllText(VersionFile, Version + "\n"
                    + Num(MeasuredStroke) + "\n" + Num(MeasuredRise) + "\n" + Num(MeasuredHipDrop) + "\n"
                    + Num(MeasuredHandY) + "\n" + Num(MeasuredHandZ) + "\n"
                    + Num(MeasuredBackZ) + "\n" + Num(MeasuredHighHip) + "\n");
                Debug.Log($"[RepairClip] playback {job.Report} stroke {MeasuredStroke:F3} rise {MeasuredRise:F3} hip {MeasuredHipDrop:F3} highHip {MeasuredHighHip:F3} hand y {MeasuredHandY:F2} z {MeasuredHandZ:F2} backZ {MeasuredBackZ:F2}");
                return true;
            }
            finally
            {
                handler?.Dispose();
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        static string Num(float v) => v.ToString("F4", CultureInfo.InvariantCulture);

        static void Write(AnimationClip clip, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
        }

        sealed class Job
        {
            readonly Animator anim;
            readonly HumanPoseHandler handler;
            readonly HumanPose stand;
            readonly float standHip, standRoot;
            readonly Vector3 originPos;
            readonly Quaternion originRot;
            public float Stroke, Rise, HipDrop, HandY, HandZ;
            public string Error = "", Report = "";

            public Job(Animator anim, HumanPoseHandler handler)
            {
                this.anim = anim;
                this.handler = handler;
                stand = new HumanPose { muscles = new float[HumanTrait.MuscleCount] };
                handler.GetHumanPose(ref stand);
                if (stand.muscles == null || stand.muscles.Length == 0) stand.muscles = new float[HumanTrait.MuscleCount];
                else stand.muscles = (float[])stand.muscles.Clone();
                if (stand.bodyRotation == new Quaternion(0f, 0f, 0f, 0f)) stand.bodyRotation = Quaternion.identity;
                var hips = Bone(HumanBodyBones.Hips);
                standHip = hips != null ? hips.position.y - anim.transform.position.y : 0.9f;
                standRoot = anim.transform.position.y;
                originPos = anim.transform.position;
                originRot = anim.transform.rotation;
            }

            Transform Bone(HumanBodyBones b) => anim.GetBoneTransform(b);

            void Apply(HumanPose pose)
            {
                var copy = pose;
                copy.muscles = pose.muscles != null ? (float[])pose.muscles.Clone() : new float[HumanTrait.MuscleCount];
                handler.SetHumanPose(ref copy);
            }

            HumanPose Capture(bool high, float t)
            {
                Apply(stand);
                PoseBody(high, t);
                var pose = new HumanPose { muscles = new float[HumanTrait.MuscleCount] };
                handler.GetHumanPose(ref pose);
                if (pose.muscles == null) pose.muscles = new float[HumanTrait.MuscleCount];
                else pose.muscles = (float[])pose.muscles.Clone();
                if (pose.bodyRotation == new Quaternion(0f, 0f, 0f, 0f)) pose.bodyRotation = Quaternion.identity;
                return pose;
            }

            // Both clips stay crouched and leaned at the car. The high one only lifts the hand up the panel.
            // The stroke slides along the panel. The short end stays in front of him, so the wrench does not drop to the knee.
            void PoseBody(bool high, float t)
            {
                // s is +1 at a quarter turn (arm pressed into the panel) and -1 at three quarters (a short pull, still on the panel).
                float s = Mathf.Sin(t * Mathf.PI * 2f);
                float reach = 0.5f + 0.5f * s;
                float drop = high ? 0.24f : 0.30f;
                float lean = high ? 30f : 36f;
                float nod = high ? 22f : 28f;
                Vector3 right = anim.transform.right;
                var thL = Bone(HumanBodyBones.LeftUpperLeg); var thR = Bone(HumanBodyBones.RightUpperLeg);
                var shL = Bone(HumanBodyBones.LeftLowerLeg); var shR = Bone(HumanBodyBones.RightLowerLeg);
                var ftL = Bone(HumanBodyBones.LeftFoot); var ftR = Bone(HumanBodyBones.RightFoot);
                var hips = Bone(HumanBodyBones.Hips);
                var spine = Bone(HumanBodyBones.Spine); var chest = Bone(HumanBodyBones.Chest); var head = Bone(HumanBodyBones.Head);
                float len = (thL != null && shL != null && ftL != null) ? Vector3.Distance(thL.position, shL.position) + Vector3.Distance(shL.position, ftL.position) : 0.85f;
                float a = Mathf.Acos(Mathf.Clamp(1f - drop / Mathf.Max(0.3f, len), 0.2f, 1f)) * Mathf.Rad2Deg;
                Turn(thL, -a, right); Turn(thR, -a, right); Turn(shL, 2f * a, right); Turn(shR, 2f * a, right); Turn(ftL, -a, right); Turn(ftR, -a, right);
                if (hips != null) hips.position -= Vector3.up * drop;
                Turn(spine, lean * 0.6f, right);
                Turn(chest != null ? chest : spine, lean * 0.4f, right);
                Turn(head, nod, right);
                float y = (high ? 0.72f : 0.52f) + Mathf.Lerp(-0.16f, 0.10f, reach);
                float z = Mathf.Lerp(0.42f, 0.70f, reach);
                float x = Mathf.Lerp(-0.10f, 0.28f, reach);
                var at = anim.transform.TransformPoint(new Vector3(x, y, z));
                var brace = anim.transform.TransformPoint(new Vector3(-0.18f, y + 0.04f, 0.34f));
                Arm(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand), at, right);
                Arm(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand), brace, -right);
            }

            static void Turn(Transform b, float deg, Vector3 axis)
            {
                if (b == null || Mathf.Abs(deg) < 0.01f) return;
                b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
            }

            static void Arm(Transform sh, Transform el, Transform hand, Vector3 target, Vector3 outward)
            {
                if (sh == null || el == null) return;
                Vector3 elbow = Vector3.Lerp(sh.position, target, 0.5f) + outward * 0.1f + Vector3.down * 0.12f;
                Aim(sh, el.position, elbow);
                if (hand != null) Aim(el, hand.position, target);
            }

            static void Aim(Transform bone, Vector3 tip, Vector3 want)
            {
                Vector3 limb = tip - bone.position, to = want - bone.position;
                if (limb.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
                bone.rotation = Quaternion.FromToRotation(limb, to) * bone.rotation;
            }

            public bool BakeBest(out AnimationClip low, out AnimationClip high)
            {
                low = high = null;
                var keysL = new HumanPose[5];
                var keysH = new HumanPose[5];
                for (int i = 0; i < 5; i++) { keysL[i] = Capture(false, i / 4f); keysH[i] = Capture(true, i / 4f); }
                string best = "";
                foreach (var mode in new[] { Mode.Muscles, Mode.RootKeepY, Mode.RootUseY })
                {
                    var lo = Clip("RepairLow", keysL, mode);
                    var hi = Clip("RepairHigh", keysH, mode);
                    if (!Play(lo, hi, mode.ToString(), out var note)) { if (best.Length < 400) best += note + " "; Object.DestroyImmediate(lo); Object.DestroyImmediate(hi); continue; }
                    low = lo; high = hi; Report = note; return true;
                }
                Error = "no playback put him on the car. " + best;
                return false;
            }

            enum Mode { Muscles, RootKeepY, RootUseY }

            AnimationClip Clip(string name, HumanPose[] keys, Mode mode)
            {
                var clip = new AnimationClip { name = name, frameRate = 30f, legacy = false };
                int n = HumanTrait.MuscleCount;
                var names = HumanTrait.MuscleName;
                for (int i = 0; i < n; i++)
                {
                    var k = new Keyframe[5];
                    for (int s = 0; s < 5; s++)
                    {
                        float v = keys[s].muscles != null && i < keys[s].muscles.Length ? keys[s].muscles[i] : 0f;
                        k[s] = new Keyframe(s / 4f, v);
                    }
                    SetLoop(clip, i < names.Length ? names[i] : null, k);
                }
                if (mode != Mode.Muscles)
                {
                    SetLoop(clip, "RootT.x", Root(keys, p => p.bodyPosition.x));
                    SetLoop(clip, "RootT.y", Root(keys, p => p.bodyPosition.y));
                    SetLoop(clip, "RootT.z", Root(keys, p => p.bodyPosition.z));
                    SetLoop(clip, "RootQ.x", Root(keys, p => p.bodyRotation.x));
                    SetLoop(clip, "RootQ.y", Root(keys, p => p.bodyRotation.y));
                    SetLoop(clip, "RootQ.z", Root(keys, p => p.bodyRotation.z));
                    SetLoop(clip, "RootQ.w", Root(keys, p => p.bodyRotation.w));
                }
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                settings.loopBlend = true;
                settings.keepOriginalOrientation = true;
                settings.keepOriginalPositionXZ = true;
                settings.keepOriginalPositionY = mode != Mode.RootUseY;
                settings.heightFromFeet = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                return clip;
            }

            static Keyframe[] Root(HumanPose[] keys, System.Func<HumanPose, float> pick)
            {
                var k = new Keyframe[5];
                for (int s = 0; s < 5; s++) k[s] = new Keyframe(s / 4f, pick(keys[s]));
                return k;
            }

            static void SetLoop(AnimationClip clip, string prop, Keyframe[] keys)
            {
                if (string.IsNullOrEmpty(prop)) return;
                var curve = new AnimationCurve(keys) { preWrapMode = WrapMode.Loop, postWrapMode = WrapMode.Loop };
                for (int s = 0; s < curve.length; s++) curve.SmoothTangents(s, 1f);
                if (curve.length >= 2)
                {
                    var a = curve[0]; var b = curve[curve.length - 1];
                    a.inTangent = b.inTangent; b.outTangent = a.outTangent;
                    curve.MoveKey(0, a); curve.MoveKey(curve.length - 1, b);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), prop), curve);
            }

            bool Play(AnimationClip low, AnimationClip high, string mode, out string note)
            {
                note = "";
                anim.runtimeAnimatorController = null;
                anim.applyRootMotion = false;
                var graph = PlayableGraph.Create("RepairBake");
                try
                {
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var play = AnimationClipPlayable.Create(graph, low);
                    play.SetApplyFootIK(false);
                    play.SetSpeed(0);
                    var output = AnimationPlayableOutput.Create(graph, "b", anim);
                    output.SetSourcePlayable(play);
                    graph.Play();
                    var atLow = Sample(graph, play, 0.25f);
                    var atOther = Sample(graph, play, 0.75f);
                    var highPlay = AnimationClipPlayable.Create(graph, high);
                    highPlay.SetApplyFootIK(false);
                    highPlay.SetSpeed(0);
                    output.SetSourcePlayable(highPlay);
                    var atHigh = Sample(graph, highPlay, 0.25f);
                    Stroke = Vector3.Distance(atLow.hand, atOther.hand);
                    Rise = atHigh.hand.y - atLow.hand.y;
                    HipDrop = atLow.hipDrop;
                    HandY = atLow.local.y;
                    HandZ = atLow.local.z;
                    float backZ = atOther.local.z;
                    float highHip = atHigh.hipDrop;
                    note = $"{mode} stroke {Stroke:F3} rise {Rise:F3} hip {HipDrop:F3} highHip {highHip:F3} root {atLow.rootDrop:F3} hand ({atLow.local.x:F2},{atLow.local.y:F2},{atLow.local.z:F2}) backZ {backZ:F2} knee {atLow.knee:F0}";
                    bool rootOk = atLow.rootDrop < 0.05f && atLow.rootDrop > -0.05f;
                    bool kneeOk = atLow.knee > 25f;
                    bool backOnCar = backZ > 0.22f;
                    bool stayedDown = highHip > 0.14f && highHip < 0.36f;
                    if (rootOk && kneeOk && backOnCar && stayedDown && Good(Stroke, Rise, HipDrop, HandY, HandZ))
                    {
                        MeasuredBackZ = backZ;
                        MeasuredHighHip = highHip;
                        return true;
                    }
                    return false;
                }
                finally { if (graph.IsValid()) graph.Destroy(); }
            }

            struct Sampled { public Vector3 hand, local; public float hipDrop, rootDrop, knee; }

            Sampled Sample(PlayableGraph graph, AnimationClipPlayable play, float time)
            {
                anim.transform.SetPositionAndRotation(originPos, originRot);
                play.SetTime(time);
                graph.Evaluate(0f);
                graph.Evaluate(0f);
                var hand = Bone(HumanBodyBones.RightHand);
                var hips = Bone(HumanBodyBones.Hips);
                var knee = Bone(HumanBodyBones.RightLowerLeg);
                var foot = Bone(HumanBodyBones.RightFoot);
                var hipB = Bone(HumanBodyBones.RightUpperLeg);
                var s = new Sampled();
                if (hand != null) { s.hand = hand.position; s.local = anim.transform.InverseTransformPoint(hand.position); }
                float hip = hips != null ? hips.position.y - anim.transform.position.y : standHip;
                s.hipDrop = standHip - hip;
                s.rootDrop = standRoot - anim.transform.position.y;
                if (hipB != null && knee != null && foot != null) s.knee = Vector3.Angle(knee.position - hipB.position, foot.position - knee.position);
                return s;
            }
        }
    }
}
