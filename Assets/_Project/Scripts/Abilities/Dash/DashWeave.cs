using UnityEngine;

/// <summary>
/// Boxing weave of the Manopla dash. Presentation only: <see cref="DashScript"/> owns distance, time and i-frames.
/// It runs after every pose writer of the body, so it can blend from the running pose into the weave and from the
/// weave into whatever comes next, a punch included. Its clock stops with the pause and with hit-stop.
/// </summary>
[DefaultExecutionOrder(400)]
public sealed class DashWeave : MonoBehaviour
{
    /// <summary>Point of the clips where the feet stop and the guard is loaded; the generator uses the same value.</summary>
    public const float ArrivalPhase = .735f;
    private const float EntryFade = .035f, PunchFade = .06f, MoveFade = .11f, RestFade = .14f, LostDashGrace = .25f;

    private enum Stage { None, Weaving, HandingOff }

    private Animator _animator;
    private Avatar _bonesOf;
    private SkillAnimationPlayer _poses;
    private PlayerActor _player;
    private CharControlScript _controls;
    private DashWeaveTrail _trail;
    private SkillAnimationLibrary.Entry _entry;
    private Transform[] _bones = new Transform[0];
    private Quaternion[] _from, _last;
    private Vector3 _fromHips, _lastHips;
    private Stage _stage;
    private float _elapsed, _dashTime, _fade, _fadeLength;
    private bool _dashing, _right;

    public bool IsPlaying => _stage != Stage.None;

    public static bool Applies(GameObject owner, DashWeaveSet set) => set && set.IsComplete && owner &&
        owner.TryGetComponent(out PlayerActor player) && player.CurrentWeapon &&
        WeaponRunModifiers.Identify(player.CurrentWeapon) == RunWeaponFamily.Gauntlet;

    /// <summary>Null when the weapon is another one or the body has no humanoid avatar: the caller plays the roll.</summary>
    public static DashWeave TryBegin(GameObject owner, DashWeaveSet set, Vector3 direction, float dashTime)
    {
        if (!Applies(owner, set)) return null;
        if (!owner.TryGetComponent(out DashWeave weave)) weave = owner.AddComponent<DashWeave>();
        return weave.Begin(set, direction, dashTime) ? weave : null;
    }

    private bool Begin(DashWeaveSet set, Vector3 direction, float dashTime)
    {
        if (!isActiveAndEnabled || !FindBody()) return false;
        Capture(_from, out _fromHips);
        _entry = set.Pick(Vector3.SignedAngle(transform.forward, direction, Vector3.up), _right);
        if (!_poses.Pose(_entry, 0f)) return false;
        _right = !_right;
        _elapsed = 0f; _dashTime = Mathf.Max(.01f, dashTime); _dashing = true; _stage = Stage.Weaving;
        Blend(0f); Capture(_last, out _lastHips);
        if (set.GhostMaterial) (_trail ??= new DashWeaveTrail()).Begin(set.GhostMaterial, transform.position, direction, _dashTime);
        return true;
    }

    /// <summary>The displacement ended. Interrupted (pull, lost focus): the body goes back at once.</summary>
    public void EndDash(bool completed)
    {
        if (!_dashing) return;
        _dashing = false;
        if (_trail != null) _trail.EndSlide(transform.position);
        if (_stage != Stage.Weaving) return;
        _elapsed = Mathf.Max(_elapsed, _dashTime);
        if (!completed || IsMoving) HandOff(completed ? MoveFade : PunchFade);
    }

    private bool IsMoving => _controls && (_controls.DirectMovementEnabled
        ? _controls.ConfiguredMovementDirection.sqrMagnitude > .0001f : _controls.ActualMovementVelocity.sqrMagnitude > .04f);

    private void LateUpdate()
    {
        float delta = _player && _player.IsCombatHitStopped ? 0f : Time.deltaTime;
        if (_stage == Stage.Weaving) Weave(delta);
        if (_stage == Stage.HandingOff)
        {
            _fade += delta;
            if (_fade >= _fadeLength || !_animator || !_animator.isActiveAndEnabled) _stage = Stage.None;
            else Blend(_fade / _fadeLength);
        }
        if (_trail == null) return;
        if (_dashing) _trail.Follow(transform.position, _elapsed, _animator);
        _trail.Draw(delta, gameObject.layer);
    }

    private void Weave(float delta)
    {
        // A punch or a skill already owns the body: hand it over from the last weave pose.
        if (_poses.IsPlaying && !_poses.IsPlayingEntry(_entry)) { HandOff(PunchFade); return; }
        _elapsed += delta;
        float phase = _elapsed / _dashTime * ArrivalPhase;
        if (_dashing) phase = Mathf.Min(phase, ArrivalPhase);
        bool lost = _dashing && _elapsed > _dashTime + LostDashGrace;
        if (lost) EndTrail();
        if (lost || phase >= 1f || !_player || _player.IsDead) { HandOff(RestFade); return; }
        // Sampled every frame, paused ones too: the controller writes its own pose first.
        if (!_poses.Pose(_entry, phase)) { EndTrail(); _stage = Stage.None; return; }
        _poses.ReapplyPose();
        if (_elapsed < EntryFade) Blend(_elapsed / EntryFade);
        Capture(_last, out _lastHips);
    }

    private void EndTrail()
    {
        _dashing = false;
        if (_trail != null) _trail.EndSlide(transform.position);
    }

    private void HandOff(float seconds)
    {
        // The controller never left locomotion, so it is not sent to Idle: that would stutter a run.
        if (_poses.IsPlayingEntry(_entry)) _poses.Release(false);
        (_from, _last) = (_last, _from); _fromHips = _lastHips;
        _fade = 0f; _fadeLength = seconds; _stage = Stage.HandingOff;
    }

    // Blends from the stored pose to the pose the bones have now.
    private void Blend(float weight)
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

    private bool FindBody()
    {
        if (!_animator) _animator = GetComponent<Animator>();
        if (!_player) _player = GetComponent<PlayerActor>();
        if (!_controls) _controls = GetComponent<CharControlScript>();
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.isHuman) return false;
        if (!_poses && !TryGetComponent(out _poses)) _poses = gameObject.AddComponent<SkillAnimationPlayer>();
        if (_bonesOf == _animator.avatar && _bones.Length > 0 && _bones[0]) return true;
        var found = new System.Collections.Generic.List<Transform>((int)HumanBodyBones.LastBone);
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++) // Hips come first.
        {
            Transform bone = _animator.GetBoneTransform((HumanBodyBones)i);
            if (bone) found.Add(bone);
        }
        _bones = found.ToArray(); _from = new Quaternion[_bones.Length]; _last = new Quaternion[_bones.Length];
        _bonesOf = _animator.avatar;
        return _bones.Length > 0;
    }

    private void OnDisable()
    {
        if (_poses && _stage == Stage.Weaving && _poses.IsPlayingEntry(_entry)) _poses.Release(false);
        _stage = Stage.None; _dashing = false;
        if (_trail != null) _trail.Clear();
    }

    private void OnDestroy() { if (_trail != null) _trail.Dispose(); }
}
