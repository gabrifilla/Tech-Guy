using UnityEngine;

/// <summary>Stores the humanoid pose of a body and blends from it to whatever the bones hold now. Presentation only.</summary>
internal sealed class BodyPose
{
    private Avatar _bonesOf;
    private Transform[] _bones = new Transform[0];
    private Quaternion[] _from, _last;
    private Vector3 _fromHips, _lastHips;

    /// <summary>False when the body has no live humanoid avatar.</summary>
    public bool Bind(Animator animator)
    {
        if (!animator || !animator.isActiveAndEnabled || !animator.isHuman) return false;
        if (_bonesOf == animator.avatar && _bones.Length > 0 && _bones[0]) return true;
        var found = new System.Collections.Generic.List<Transform>((int)HumanBodyBones.LastBone);
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++) // Hips come first.
        {
            Transform bone = animator.GetBoneTransform((HumanBodyBones)i);
            if (bone) found.Add(bone);
        }
        _bones = found.ToArray(); _from = new Quaternion[_bones.Length]; _last = new Quaternion[_bones.Length];
        _bonesOf = animator.avatar;
        return _bones.Length > 0;
    }

    public void CaptureFrom() => Capture(_from, out _fromHips);
    public void CaptureLast() => Capture(_last, out _lastHips);
    public void BlendFromLast() { (_from, _last) = (_last, _from); _fromHips = _lastHips; }

    /// <summary>0 is the stored pose, 1 the pose the bones have now.</summary>
    public void Blend(float weight)
    {
        weight = Mathf.SmoothStep(0f, 1f, weight);
        for (int i = 0; i < _bones.Length; i++)
            if (_bones[i]) _bones[i].localRotation = Quaternion.Slerp(_from[i], _bones[i].localRotation, weight);
        if (_bones.Length > 0 && _bones[0]) _bones[0].localPosition = Vector3.Lerp(_fromHips, _bones[0].localPosition, weight);
    }

    private void Capture(Quaternion[] pose, out Vector3 hips)
    {
        for (int i = 0; i < _bones.Length; i++) if (_bones[i]) pose[i] = _bones[i].localRotation;
        hips = _bones.Length > 0 && _bones[0] ? _bones[0].localPosition : Vector3.zero;
    }
}
