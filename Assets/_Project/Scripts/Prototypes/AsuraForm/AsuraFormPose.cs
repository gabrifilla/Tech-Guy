using UnityEngine;

/// <summary>
/// Adds a gather-and-roar pose on top of whatever the Animator wrote this frame. Only bone transforms at run time:
/// no model, clip, controller or material is touched, and weight 0 leaves the pose exactly as animated.
/// </summary>
public sealed class AsuraFormPose
{
    private struct Bone { public Transform Joint; public Quaternion Animated, Written; public bool Owned; }

    private static readonly HumanBodyBones[] Joints =
    {
        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
        HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm
    };

    private readonly Bone[] _bones = new Bone[Joints.Length];
    private readonly Transform _hips, _facing;
    private Vector3 _hipsAnimated, _hipsWritten;
    private bool _hipsOwned;

    public AsuraFormPose(Transform facing)
    {
        _facing = facing;
        var animator = facing.GetComponentInChildren<Animator>();
        if (!animator || !animator.isHuman) return;
        _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        for (int i = 0; i < Joints.Length; i++) _bones[i].Joint = animator.GetBoneTransform(Joints[i]);
    }

    /// <param name="gather">Curled over himself, arms closing.</param>
    /// <param name="roar">Chest open to the sky, arms thrown back.</param>
    /// <param name="lift">Metres off the ground.</param>
    public void Apply(float gather, float roar, float lift)
    {
        bool active = gather > .001f || roar > .001f || lift > .001f;
        for (int i = 0; i < _bones.Length; i++)
        {
            ref var bone = ref _bones[i];
            if (!bone.Joint) continue;
            // A bone the Animator did not rewrite still holds our pose: start again from what it had animated.
            if (!bone.Owned || bone.Joint.localRotation != bone.Written) bone.Animated = bone.Joint.localRotation;
            else bone.Joint.localRotation = bone.Animated;
            if (!active) { bone.Owned = false; continue; }
            bone.Joint.rotation = Offset(i, gather, roar) * bone.Joint.rotation;
            bone.Written = bone.Joint.localRotation; bone.Owned = true;
        }
        if (!_hips) return;
        if (!_hipsOwned || _hips.localPosition != _hipsWritten) _hipsAnimated = _hips.localPosition;
        else _hips.localPosition = _hipsAnimated;
        _hipsOwned = active;
        if (!active) return;
        _hips.position += Vector3.up * lift;
        _hipsWritten = _hips.localPosition;
    }

    private Quaternion Offset(int joint, float gather, float roar)
    {
        Vector3 right = _facing.right, forward = _facing.forward;
        switch (joint)
        {
            case 0: return Quaternion.AngleAxis(gather * 24f - roar * 14f, right);
            case 1: return Quaternion.AngleAxis(gather * 20f - roar * 18f, right);
            case 2: return Quaternion.AngleAxis(gather * 18f - roar * 26f, right);
            case 3: return Quaternion.AngleAxis(gather * 18f - roar * 52f, forward) * Quaternion.AngleAxis(roar * 28f - gather * 20f, right);
            case 4: return Quaternion.AngleAxis(roar * 52f - gather * 18f, forward) * Quaternion.AngleAxis(roar * 28f - gather * 20f, right);
            default: return Quaternion.AngleAxis(-gather * 45f - roar * 22f, right);
        }
    }
}
