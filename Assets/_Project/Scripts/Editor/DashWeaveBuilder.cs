using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Writes the five humanoid clips of the Manopla dash. The body is posed on the project's reference armature (feet
/// planted by IK, trunk bent under the punch, fists on the chin) and stored as muscles, so another humanoid model plays
/// the same movement. Running it again keeps the GUIDs and the colours tuned in the material.
/// </summary>
public static class DashWeaveBuilder
{
    private const string Rig = "Assets/_Project/Art/Character/Models/Armature.fbx";
    private const string Stand = "Assets/_Project/Art/Character/Animations/PunchLeftA.anim"; // Starts standing; the contact has closed fists.
    private const string ClipFolder = "Assets/_Project/Art/Character/Animations/DashWeave";
    private const string LookFolder = "Assets/_Project/Art/Vfx/DashWeave";
    private const string DashPath = "Assets/_Project/ScriptableObjects/Abilities/Dash/Dash.asset";
    private const string SetPath = "Assets/_Project/ScriptableObjects/Abilities/Dash/DashWeave.asset";
    private const float ClipLength = .34f; // Only the preview speed: the game samples it over the dash time.
    private const int Samples = 24;

    private struct Key
    {
        public float At, Drop, Side, Ahead, Pitch, Lean, Turn, Guard;
        public Key(float at, float drop, float side, float ahead, float pitch, float lean, float turn, float guard)
        { At = at; Drop = drop; Side = side; Ahead = ahead; Pitch = pitch; Lean = lean; Turn = turn; Guard = guard; }
        public float this[int i] => i == 0 ? Drop : i == 1 ? Side : i == 2 ? Ahead : i == 3 ? Pitch : i == 4 ? Lean : i == 5 ? Turn : Guard;
    }

    // Metres and degrees; positive side, lean and turn go to the right and are mirrored for the left.
    private static readonly Key[] Weave =
    {
        new Key(0f, .07f, 0f, 0f, 8f, 0f, 0f, .75f), new Key(.12f, .13f, -.10f, -.02f, 12f, -12f, -14f, 1f),
        new Key(.36f, .50f, -.04f, .05f, 48f, -4f, 0f, 1f), new Key(.56f, .44f, .26f, .05f, 38f, 26f, 24f, 1f),
        new Key(DashWeave.ArrivalPhase, .23f, .22f, .03f, 18f, 15f, 24f, 1f), new Key(.87f, .10f, .07f, 0f, 9f, 4f, 8f, 1f),
        new Key(1f, .07f, 0f, 0f, 8f, 0f, 0f, .75f)
    };
    private static readonly Key[] Slip =
    {
        new Key(0f, .07f, 0f, 0f, 8f, 0f, 0f, .75f), new Key(.12f, .14f, -.06f, 0f, 10f, -8f, -6f, 1f),
        new Key(.40f, .36f, .26f, .02f, 24f, 34f, 20f, 1f), new Key(.60f, .30f, .24f, .02f, 20f, 24f, 18f, 1f),
        new Key(DashWeave.ArrivalPhase, .18f, .12f, .02f, 13f, 10f, 12f, 1f), new Key(.87f, .10f, .04f, 0f, 9f, 3f, 4f, 1f),
        new Key(1f, .07f, 0f, 0f, 8f, 0f, 0f, .75f)
    };
    private static readonly Key[] PullBack =
    {
        new Key(0f, .07f, 0f, 0f, 8f, 0f, 0f, .75f), new Key(.12f, .13f, 0f, .03f, 14f, 0f, 0f, 1f),
        new Key(.38f, .27f, 0f, -.22f, -26f, 0f, -10f, 1f), new Key(.58f, .25f, 0f, -.18f, -16f, 0f, -8f, 1f),
        new Key(DashWeave.ArrivalPhase, .19f, 0f, -.05f, 8f, 0f, -3f, 1f), new Key(.87f, .11f, 0f, 0f, 11f, 0f, 0f, 1f),
        new Key(1f, .07f, 0f, 0f, 8f, 0f, 0f, .75f)
    };

    [MenuItem("Tech Guy/Manopla/Gerar weave do dash")]
    public static void BuildFromMenu() => Debug.Log(Build());

    /// <summary>Creates or refreshes clips, material and set, links the dash, and returns the measured errors.</summary>
    public static string Build()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Rig);
        var stand = AssetDatabase.LoadAssetAtPath<AnimationClip>(Stand);
        var dash = AssetDatabase.LoadAssetAtPath<DashScript>(DashPath);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(LookFolder + "/DashWeaveGhost.shader");
        if (!model || !stand || !dash || !shader) throw new InvalidOperationException("Weave: falta o modelo, o clipe de base, o dash ou o shader.");
        Directory.CreateDirectory(ClipFolder);
        AssetDatabase.Refresh();

        var report = new StringBuilder("Weave da Manopla gerado.");
        var clips = new AnimationClip[5];
        GameObject body = Object.Instantiate(model);
        body.hideFlags = HideFlags.HideAndDontSave;
        body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        try
        {
            using (var poser = new Poser(body, stand))
            {
                clips[0] = Bake(poser, "DashWeaveLeft", Weave, -1f, report);
                clips[1] = Bake(poser, "DashWeaveRight", Weave, 1f, report);
                clips[2] = Bake(poser, "DashSlipLeft", Slip, -1f, report);
                clips[3] = Bake(poser, "DashSlipRight", Slip, 1f, report);
                clips[4] = Bake(poser, "DashPullBack", PullBack, 1f, report);
            }
        }
        finally { Object.DestroyImmediate(body); }

        string materialPath = LookFolder + "/DashWeaveGhost.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }

        var set = AssetDatabase.LoadAssetAtPath<DashWeaveSet>(SetPath);
        if (!set) { set = ScriptableObject.CreateInstance<DashWeaveSet>(); AssetDatabase.CreateAsset(set, SetPath); }
        var data = new SerializedObject(set);
        string[] fields = { "_weaveLeft", "_weaveRight", "_slipLeft", "_slipRight", "_pullBack" };
        for (int i = 0; i < fields.Length; i++)
        {
            SerializedProperty entry = data.FindProperty(fields[i]);
            entry.FindPropertyRelative("motion").intValue = (int)SkillMotion.DashWeave;
            entry.FindPropertyRelative("clip").objectReferenceValue = clips[i];
            entry.FindPropertyRelative("contact").floatValue = DashWeave.ArrivalPhase;
        }
        data.FindProperty("_ghostMaterial").objectReferenceValue = material;
        data.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(set);

        var dashData = new SerializedObject(dash);
        dashData.FindProperty("_weave").objectReferenceValue = set;
        dashData.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(dash);
        // Only what this tool owns: a plain SaveAssets would also write someone else's unsaved work.
        foreach (AnimationClip clip in clips) AssetDatabase.SaveAssetIfDirty(clip);
        AssetDatabase.SaveAssetIfDirty(material); AssetDatabase.SaveAssetIfDirty(set); AssetDatabase.SaveAssetIfDirty(dash);
        return report.ToString();
    }

    private static AnimationClip Bake(Poser poser, string name, Key[] keys, float side, StringBuilder report)
    {
        int muscles = HumanTrait.MuscleCount;
        var curves = new Keyframe[muscles + 7][];
        for (int i = 0; i < curves.Length; i++) curves[i] = new Keyframe[Samples + 1];
        Quaternion previous = Quaternion.identity; float footError = 0f, lowest = 9f, highest = 0f;
        for (int s = 0; s <= Samples; s++)
        {
            float phase = s / (float)Samples, time = phase * ClipLength;
            HumanPose pose = poser.Solve(keys, phase, side, out float error, out float head);
            footError = Mathf.Max(footError, error); lowest = Mathf.Min(lowest, head); highest = Mathf.Max(highest, head);
            Quaternion turn = pose.bodyRotation;
            if (s > 0 && Quaternion.Dot(turn, previous) < 0f) turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w);
            previous = turn;
            for (int i = 0; i < 3; i++) curves[i][s] = new Keyframe(time, pose.bodyPosition[i]);
            for (int i = 0; i < 4; i++) curves[3 + i][s] = new Keyframe(time, turn[i]);
            for (int i = 0; i < muscles; i++) curves[7 + i][s] = new Keyframe(time, pose.muscles[i]);
        }
        var clip = new AnimationClip { name = name, frameRate = 60f };
        var bindings = new EditorCurveBinding[curves.Length]; var values = new AnimationCurve[curves.Length];
        for (int i = 0; i < curves.Length; i++)
        {
            string property = i < 3 ? "RootT." + "xyz"[i] : i < 7 ? "RootQ." + "xyzw"[i - 3] : CurveName(HumanTrait.MuscleName[i - 7]);
            bindings[i] = EditorCurveBinding.FloatCurve("", typeof(Animator), property);
            values[i] = new AnimationCurve(curves[i]);
            for (int k = 0; k <= Samples; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(values[i], k, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(values[i], k, AnimationUtility.TangentMode.ClampedAuto);
            }
        }
        AnimationUtility.SetEditorCurves(clip, bindings, values);
        // The movement of the hips stays in the pose: the dash owns the displacement.
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false; settings.heightFromFeet = false;
        settings.loopBlendOrientation = settings.loopBlendPositionY = settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = settings.keepOriginalPositionY = settings.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        string path = ClipFolder + "/" + name + ".anim";
        var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (saved) { EditorUtility.CopySerialized(clip, saved); saved.name = name; Object.DestroyImmediate(clip); EditorUtility.SetDirty(saved); }
        else { AssetDatabase.CreateAsset(clip, path); saved = clip; }
        report.Append($"\n{name}: humano={saved.isHumanMotion}, cabeça de {lowest:F2} a {highest:F2} m, erro máximo do pé {footError * 100f:F1} cm");
        return saved;
    }

    // Clips name the finger muscles differently from HumanTrait.
    private static string CurveName(string muscle) =>
        Regex.Replace(muscle, "^(Left|Right) (Thumb|Index|Middle|Ring|Little) (1|2|3|Spread)", "$1Hand.$2.$3");

    private sealed class Poser : IDisposable
    {
        private readonly Animator _animator;
        private readonly HumanPoseHandler _handler;
        private readonly HumanPose _stand;
        private readonly Dictionary<HumanBodyBones, Quaternion> _rotations = new Dictionary<HumanBodyBones, Quaternion>();

        private static readonly HumanBodyBones[] Trunk =
            { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head };
        // Share of the bend each bone has reached; the head keeps looking ahead.
        private static readonly float[] Share = { .3f, .55f, .8f, 1f, .8f, .4f };

        public Poser(GameObject body, AnimationClip stand)
        {
            _animator = body.GetComponent<Animator>();
            if (!_animator || !_animator.isHuman) throw new InvalidOperationException("Weave: o modelo de referência não é humanoide.");
            _handler = new HumanPoseHandler(_animator.avatar, body.transform);
            float contact = stand.length / 3f;
            _stand = new HumanPose
            {
                bodyPosition = new Vector3(Read(stand, "RootT.x", 0f), Read(stand, "RootT.y", 0f), Read(stand, "RootT.z", 0f)),
                bodyRotation = new Quaternion(Read(stand, "RootQ.x", 0f), Read(stand, "RootQ.y", 0f), Read(stand, "RootQ.z", 0f), Read(stand, "RootQ.w", 0f)).normalized,
                muscles = new float[HumanTrait.MuscleCount]
            };
            for (int i = 0; i < _stand.muscles.Length; i++)
            {
                string curve = CurveName(HumanTrait.MuscleName[i]);
                _stand.muscles[i] = Read(stand, curve, curve.Contains("Hand.") ? contact : 0f);
            }
        }

        private static float Read(AnimationClip clip, string property, float time)
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property));
            if (curve == null) throw new InvalidOperationException("Weave: curva ausente no clipe de base: " + property);
            return curve.Evaluate(time);
        }

        private Transform Bone(HumanBodyBones bone) => _animator.GetBoneTransform(bone);

        public HumanPose Solve(Key[] keys, float phase, float mirror, out float footError, out float headHeight)
        {
            float drop = Evaluate(keys, phase, 0), side = Evaluate(keys, phase, 1) * mirror, ahead = Evaluate(keys, phase, 2);
            float pitch = Evaluate(keys, phase, 3), lean = Evaluate(keys, phase, 4) * mirror, turn = Evaluate(keys, phase, 5) * mirror;
            float guard = Evaluate(keys, phase, 6);
            HumanPose stand = _stand;
            _handler.SetHumanPose(ref stand);

            Transform leftFoot = Bone(HumanBodyBones.LeftFoot), rightFoot = Bone(HumanBodyBones.RightFoot);
            Quaternion leftFlat = Quaternion.AngleAxis(-8f, Vector3.up) * leftFoot.rotation, rightFlat = Quaternion.AngleAxis(38f, Vector3.up) * rightFoot.rotation;
            // Orthodox stance: left foot in front, heels on the floor.
            Vector3 leftTarget = new Vector3(-.17f, leftFoot.position.y, .20f), rightTarget = new Vector3(.19f, rightFoot.position.y, -.20f);

            Quaternion bend = Quaternion.AngleAxis(turn, Vector3.up) * Quaternion.AngleAxis(-lean, Vector3.forward) * Quaternion.AngleAxis(pitch, Vector3.right);
            _rotations.Clear();
            foreach (HumanBodyBones bone in Trunk) if (Bone(bone)) _rotations[bone] = Bone(bone).rotation;
            Bone(HumanBodyBones.Hips).position += new Vector3(side, -drop, ahead);
            for (int i = 0; i < Trunk.Length; i++)
                if (Bone(Trunk[i])) Bone(Trunk[i]).rotation = Quaternion.Slerp(Quaternion.identity, bend, Share[i]) * _rotations[Trunk[i]];

            Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, leftFoot, leftTarget, leftFlat, -8f, -1f);
            Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, rightFoot, rightTarget, rightFlat, 38f, 1f);

            HumanBodyBones top = Bone(HumanBodyBones.UpperChest) ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            Quaternion trunk = Bone(top).rotation * Quaternion.Inverse(_rotations[top]);
            Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, trunk, guard, -1f, new Vector3(-.13f, -.02f, .27f));
            Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, trunk, guard, 1f, new Vector3(.13f, -.05f, .19f));

            var result = new HumanPose();
            _handler.GetHumanPose(ref result);
            // Muscles cannot hold every rotation: play the stored pose back and measure the feet.
            var stored = new HumanPose { bodyPosition = result.bodyPosition, bodyRotation = result.bodyRotation, muscles = (float[])result.muscles.Clone() };
            _handler.SetHumanPose(ref stored);
            footError = Mathf.Max(Vector3.Distance(leftFoot.position, leftTarget), Vector3.Distance(rightFoot.position, rightTarget));
            headHeight = Bone(HumanBodyBones.Head).position.y;
            return result;
        }

        private void Leg(HumanBodyBones upper, HumanBodyBones lower, Transform foot, Vector3 target, Quaternion flat, float yaw, float side)
        {
            Reach(Bone(upper), Bone(lower), foot, target, Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.forward + Vector3.right * (side * .25f));
            foot.rotation = flat;
        }

        private void Arm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Quaternion trunk, float guard, float side, Vector3 fromHead)
        {
            Vector3 low = Bone(upper).position + trunk * new Vector3(side * .10f, -.30f, .24f);
            Vector3 high = Bone(HumanBodyBones.Head).position + trunk * fromHead;
            Reach(Bone(upper), Bone(lower), Bone(hand), Vector3.Lerp(low, high, guard), trunk * new Vector3(side * .45f, -1f, -.1f));
        }

        // Bends the joint on its own hinge, aims the limb, then swings it to the pole: only motions muscles can store.
        private static void Reach(Transform root, Transform joint, Transform tip, Vector3 target, Vector3 pole)
        {
            Vector3 upper = joint.position - root.position, lower = tip.position - joint.position;
            float a = upper.magnitude, b = lower.magnitude;
            float distance = Mathf.Clamp(Vector3.Distance(root.position, target), Mathf.Abs(a - b) + .01f, a + b - .004f);
            Vector3 hinge = Vector3.Cross(upper, lower).normalized;
            float wanted = 180f - Mathf.Acos(Mathf.Clamp((a * a + b * b - distance * distance) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            joint.rotation = Quaternion.AngleAxis(wanted - Vector3.Angle(upper, lower), hinge) * joint.rotation;
            root.rotation = Quaternion.FromToRotation(tip.position - root.position, target - root.position) * root.rotation;
            Vector3 axis = (target - root.position).normalized;
            float swing = Vector3.SignedAngle(Vector3.ProjectOnPlane(joint.position - root.position, axis), Vector3.ProjectOnPlane(pole, axis), axis);
            root.rotation = Quaternion.AngleAxis(swing, axis) * root.rotation;
        }

        // Monotone cubic between keys: smooth, with no overshoot past an authored pose.
        private static float Evaluate(Key[] keys, float phase, int value)
        {
            int i = 0;
            while (i < keys.Length - 2 && phase > keys[i + 1].At) i++;
            float h = keys[i + 1].At - keys[i].At, t = (phase - keys[i].At) / h, t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * keys[i][value] + (t3 - 2f * t2 + t) * h * Slope(keys, i, value) +
                (3f * t2 - 2f * t3) * keys[i + 1][value] + (t3 - t2) * h * Slope(keys, i + 1, value);
        }

        private static float Slope(Key[] keys, int i, int value)
        {
            if (i == 0 || i == keys.Length - 1) return 0f;
            float before = (keys[i][value] - keys[i - 1][value]) / (keys[i].At - keys[i - 1].At);
            float after = (keys[i + 1][value] - keys[i][value]) / (keys[i + 1].At - keys[i].At);
            return before * after <= 0f ? 0f : 2f * before * after / (before + after);
        }

        public void Dispose() => _handler.Dispose();
    }
}
