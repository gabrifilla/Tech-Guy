using UnityEngine;

/// <summary>
/// Carries the last pose of a Manopla blow into the next one, or into locomotion, so no other pose shows in between.
/// Presentation only: it owns no input, movement or timing. It runs after every pose writer and before the
/// <see cref="DashWeave"/>, which takes the body over by itself. Its clock stops with the pause and with hit-stop.
/// </summary>
[DefaultExecutionOrder(390)]
public sealed class PunchCarry : MonoBehaviour
{
    private const float PunchFade = .04f, MoveFade = .1f, RestHold = .04f, RestFade = .16f;

    private readonly BodyPose _pose = new BodyPose();
    private Animator _animator;
    private SkillAnimationPlayer _poses;
    private PlayerActor _player;
    private CharControlScript _controls;
    private DashWeave _weave;
    private WeaponScript _weapon;
    private SkillAnimationLibrary.Entry _entry;
    private bool _gauntlet, _fading;
    private float _phase, _held, _weight;

    internal bool IsFading => _fading;

    public static void Ensure(GameObject body) { if (!body.TryGetComponent(out PunchCarry _)) body.AddComponent<PunchCarry>(); }

    private void Awake()
    { _animator = GetComponent<Animator>(); _player = GetComponent<PlayerActor>(); _controls = GetComponent<CharControlScript>(); }

    private void LateUpdate()
    {
        if (!_player || _player.IsDead || !IsGauntlet() || !_pose.Bind(_animator)) { Forget(); return; }
        if (!_poses && !TryGetComponent(out _poses)) return;
        if (!_weave) TryGetComponent(out _weave);
        if (_weave && _weave.IsPlaying) { Forget(); return; }

        var entry = _poses.CurrentEntry; float phase = entry != null ? _poses.NormalizedTime : 0f;
        bool started = entry != _entry || entry != null && phase < _phase - .01f;
        if (started && (_entry != null || _fading)) { _pose.BlendFromLast(); _fading = true; _held = _weight = 0f; }
        _entry = entry; _phase = phase;
        if (_fading)
        {
            if (!started) Advance(_player.IsCombatHitStopped ? 0f : Time.deltaTime);
            // The clip is whole well before its contact, whatever the attack speed: the damage always shows the real punch.
            float weight = entry != null ? Mathf.Max(_weight, phase / (entry.contact * .75f)) : _weight;
            if (weight >= 1f) _fading = false; else _pose.Blend(weight);
        }
        if (_entry != null || _fading) _pose.CaptureLast();
    }

    private void Advance(float delta)
    {
        if (_entry != null) { _weight += delta / PunchFade; return; }
        if (_controls && _controls.ConfiguredMovementDirection.sqrMagnitude > .0001f) { _weight += delta / MoveFade; return; }
        // Standing still, the fist waits an instant for the next punch before it comes down.
        if (_held < RestHold) _held += delta; else _weight += delta / RestFade;
    }

    private bool IsGauntlet()
    {
        if (_weapon == _player.CurrentWeapon) return _gauntlet;
        _weapon = _player.CurrentWeapon;
        return _gauntlet = _weapon && WeaponRunModifiers.Identify(_weapon) == RunWeaponFamily.Gauntlet;
    }

    private void Forget() { _entry = null; _fading = false; }
    private void OnDisable() => Forget();
}
