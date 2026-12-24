using System;
using UnityEngine;

/// <summary>
/// Asura (right mouse): the Ico blooms on the arm, one thread of scales finds each enemy, everything pulls tight and holds,
/// and one punch lands a fist on each of them in the same frame. The spare fists close on the principal like a fan.
/// Cards: three salvos (Cadenciado), the same fists again and paler (Bis), a ring on the principal (Timing Perfeito) and
/// the colossal fist with the eye. It draws what the rule announces and decides nothing.
/// </summary>
public sealed class AsuraScales : IIcoScaleMotion
{
    private const int MaximumFan = 9, OuterPetals = 8, InnerPetals = 5;
    private readonly IcoScaleField _field;
    private readonly int[] _handles = new int[TargetScales.MaximumThreads];
    private readonly float[] _lockedAt = new float[TargetScales.MaximumThreads];
    private readonly Transform[] _targets = new Transform[TargetScales.MaximumThreads];
    private readonly float[] _radii = new float[TargetScales.MaximumThreads];
    private bool _open, _aiming, _last;
    private int _minimum, _locks;
    private float _elapsed, _lockStart, _lockEnd, _impact, _power, _bloom, _petalFlash, _turn;
    private Transform _principal;
    private Vector3? _struck;
    // Spare fists around the principal.
    private int _fan;
    private float _fanAge, _fanRadius;
    private bool _fanLanded;
    private Vector3 _fanPoint, _fanDirection;
    // Colossal.
    private Func<Vector3> _colossal;
    private float _colossalAge, _colossalSeconds;
    private bool _colossalLanded;
    private Vector3 _colossalPoint;

    public AsuraScales(IcoScaleField field) { _field = field; Forget(); }
    public bool IsLive => _open || _bloom > 0f || _fan > 0 || _colossal != null;

    // ------------------------------------------------------------------ the salvo

    /// <param name="minimum">Fists that always leave, however few enemies there are.</param>
    /// <param name="last">Biggest salvo: the only one of the plain Asura, the third of the Cadenciado.</param>
    public void Open(int salvo, bool last, float lockStart, float lockEnd, float impact, int minimum)
    {
        ReleaseLocks();
        _open = _aiming = true; _last = last; _elapsed = 0f; _lockStart = lockStart; _lockEnd = lockEnd; _impact = impact; _minimum = minimum;
        _power = last ? salvo > 0 ? 1.18f : 1f : .8f;
        if (_fan > 0) CrumbleFan();
        _principal = null; _struck = null;
    }

    public void Lock(int scale, Transform target, float at, float height, float radius, bool held)
    {
        if (!_aiming || scale < 0 || scale >= _handles.Length) return;
        Unlock(scale);
        int handle = _field.Targets.Attach(target, height, (scale % 2 == 0 ? 1f : -1f) * (.35f + .12f * (scale % 4)), radius, held);
        if (handle < 0) return;
        _handles[scale] = handle; _lockedAt[scale] = at; _targets[scale] = target; _radii[scale] = radius; _locks++;
        _petalFlash = .5f;
    }

    public void Unlock(int scale)
    {
        if (scale < 0 || scale >= _handles.Length || _handles[scale] < 0) return;
        _field.Targets.Release(_handles[scale]); _handles[scale] = -1; _targets[scale] = null; _locks--;
    }

    public void Principal(Transform target) { if (_aiming) _principal = target; }

    /// <summary>Called every frame with the clock of the salvo, which stands still in pause and hit-stop.</summary>
    public void Follow(float elapsed)
    {
        _elapsed = elapsed;
        if (!_aiming) return;
        float flight = Flight, leaves = _impact - flight, strike = (elapsed - leaves) / flight, tension = Mathf.Clamp01((elapsed - _lockEnd) / Mathf.Max(.01f, Mathf.Min(.07f, leaves - _lockEnd)));
        Vector3 hub = Hub;
        for (int i = 0; i < _handles.Length; i++)
        {
            int handle = _handles[i]; if (handle < 0) continue;
            // The last scales lock at the very end of the phase and still arrive before the silence.
            float reach = Mathf.Clamp(leaves - _lockedAt[i], .02f, .075f);
            _field.Targets.Thread(handle, (elapsed - _lockedAt[i]) / reach); _field.Targets.Tension(handle, tension);
            if (strike > 0f) _field.Targets.Strike(handle, hub, strike, Size(i), false);
        }
        int spare = Mathf.Min(MaximumFan, _minimum - _locks);
        if (elapsed >= _lockEnd && _locks > 0 && spare > 0 && _principal)
        {
            if (_fan == 0) _fanAge = 0f;
            _fan = spare; _fanLanded = false; AimFan(_principal, hub);
        }
    }

    private float Flight => Mathf.Max(.02f, Mathf.Min(_field.Look.asuraFlight, _impact - _lockEnd));
    private Vector3 Hub => _field.Fist + (Vector3.up - _field.Forward) * .16f;

    private float Size(int scale)
    {
        var look = _field.Look; float crowd = Mathf.InverseLerp(6f, 16f, _locks), size = Mathf.Lerp(look.asuraFist, look.asuraFistCrowd, crowd) * _power, room = .55f;
        if (_targets[scale] == _principal) { size *= _locks == 1 ? 1.3f : 1.12f; room = _locks == 1 ? .75f : .6f; }
        Vector3 way = _targets[scale] ? _targets[scale].position - _field.Feet : Vector3.forward * 9f; way.y = 0f;
        // Next to Dante there is no room for a large one: it would cover him.
        return Mathf.Clamp((way.magnitude - _radii[scale] + .3f) * room, .5f, size);
    }

    // ------------------------------------------------------------------ the punch

    /// <summary>Everything below happens in the frame of the damage: <see cref="Land"/> once per target, then <see cref="Finish"/>.</summary>
    public void Land(Transform target, Vector3 point, int fists, bool principal, int again, float delay)
    {
        int scale = Find(target), handle = scale >= 0 ? _handles[scale] : -1; Vector3 hub = Hub; var look = _field.Look;
        float size = scale >= 0 ? Size(scale) : look.asuraFistCrowd * _power;
        if (handle < 0) handle = _field.Targets.AttachPoint(point); else _handles[scale] = -1;
        _field.Targets.Strike(handle, hub, 1f, size, false);
        _field.Targets.Impact(handle, (principal ? look.asuraStar * 1.3f : Mathf.Lerp(look.asuraStar, look.asuraStar * .72f, Mathf.InverseLerp(6f, 16f, _locks))) * Mathf.Min(1f, _power), true, again, delay, principal);
        if (!principal) return;
        _struck = point;
        int spare = Mathf.Min(MaximumFan, fists - 1);
        if (spare <= 0) { _fan = 0; return; }
        _fan = spare; if (target) AimFan(target, hub);
        _fanLanded = true; _fanAge = 0f;
    }

    public void Finish(bool hit)
    {
        Vector3 forward = _field.Forward;
        if (!hit)
        {
            // Nobody left: one fist in the air.
            int handle = _field.Targets.AttachPoint(_field.Feet + forward * 2.8f + Vector3.up * 1.1f);
            _field.Targets.Strike(handle, Hub, 1f, _field.Look.asuraFist * _power, false); _field.Targets.Impact(handle, 0f, true); _fan = 0;
        }
        ReleaseLocks(); _aiming = false; _petalFlash = 1f; _principal = null;
        // The flower gives its scales to the fists: on the punch only a small one stays on the arm.
        _bloom = Mathf.Min(_bloom, .3f);
        float strength = (_last ? _field.Look.asuraKick : _field.Look.asuraKick * .5f) * (hit ? 1f : .4f);
        if (_last)
        {
            Vector3 centre = _struck ?? _field.Feet + forward * 2.8f + Vector3.up * 1.1f;
            _field.Finisher.Strike(centre, forward, hit, _field.Look.asuraPower, 14, false); // Its first star is already on the principal.
        }
        _field.Kick(forward, strength, _last && hit ? _field.Look.asuraZoom : 0f);
    }

    /// <summary>Bis: a repetition really hit this target.</summary>
    public void LandAgain(Transform target, Vector3 point)
    {
        if (target && _field.Targets.ImpactAgain(target, _field.Look.asuraStar * .7f)) return;
        int handle = _field.Targets.AttachPoint(point); _field.Targets.Strike(handle, Hub, 1f, _field.Look.asuraFistCrowd, false);
        _field.Targets.Impact(handle, _field.Look.asuraStar * .7f, true);
    }
    public void FinishAgain() => _field.Kick(_field.Forward, .6f, 0f);

    /// <summary>Timing Perfeito: two rings of scales around the principal, the outer one on the real radius.</summary>
    public void Rhythm(Vector3 point, float radius) { _field.Shock.Ring(point, radius * .55f, false); _field.Shock.Ring(point, radius, true); }

    // ------------------------------------------------------------------ Punho Colossal

    public void DropColossal(Func<Vector3> point, float seconds)
    {
        if (_colossal != null && _colossalLanded) CrumbleColossal();
        _colossal = point; _colossalSeconds = Mathf.Max(.05f, seconds); _colossalAge = 0f; _colossalLanded = false;
    }

    public void LandColossal(Vector3 point, float radius)
    {
        _colossal ??= () => point; _colossalPoint = point; _colossalLanded = true; _colossalAge = 0f;
        _field.Shock.Bloom(point, radius, true, false); _field.Kick(_field.Forward, 1.6f, 0f);
    }

    private void TickColossal(float delta)
    {
        if (_colossal == null) return;
        float before = _colossalAge; _colossalAge += delta; float size = _field.Look.colossalFist; const float hold = .16f;
        if (_colossalLanded)
        {
            if (before < hold && _colossalAge >= hold) { CrumbleColossal(); return; }
            IcoFist.Draw(_field, _colossalPoint + Vector3.up * .05f, ColossalFacing, size, true, _colossalAge < .03f ? _field.Look.impactFlash : 0f, 1f - .2f * Mathf.Exp(-_colossalAge * 26f) * Mathf.Cos(_colossalAge * 40f));
            return;
        }
        if (_colossalAge > _colossalSeconds + .15f) { _colossal = null; return; }
        float t = Mathf.Min(1f, _colossalAge / _colossalSeconds); _colossalPoint = _colossal();
        IcoFist.Draw(_field, _colossalPoint + Vector3.up * Mathf.Lerp(7.5f, .2f, t * t), ColossalFacing, size * Mathf.Clamp01(.3f + t * 3f), true, 0f, 1f + .15f * t);
    }

    // Straight down, with the back of the hand and the eye to the camera.
    private Quaternion ColossalFacing => Quaternion.LookRotation(Vector3.down - _field.TowardsCamera * .25f, _field.TowardsCamera);
    private void CrumbleColossal() { IcoFist.Crumble(_field, _colossalPoint + Vector3.up * .05f, ColossalFacing, _field.Look.colossalFist * .8f, .32f, false, 10); _colossal = null; }

    // ------------------------------------------------------------------ the fan

    private void AimFan(Transform target, Vector3 hub)
    {
        int scale = Find(target); _fanRadius = scale >= 0 ? _radii[scale] : .3f;
        _fanPoint = target.position + Vector3.up * 1.1f; Vector3 way = _fanPoint - hub; way.y = 0f;
        _fanDirection = way.sqrMagnitude > .01f ? way.normalized : _field.Forward;
    }

    private void FanPose(int index, float apart, out Vector3 knuckles, out Vector3 direction)
    {
        int sign = index % 2 == 0 ? 1 : -1, row = index / 2;
        direction = Quaternion.AngleAxis(sign * (42f + 27f * row), Vector3.up) * _fanDirection; direction = (direction + Vector3.down * (row % 2 == 0 ? .25f : -.05f)).normalized;
        knuckles = _fanPoint - direction * (_fanRadius + apart);
    }

    private void TickFan(float delta)
    {
        if (_fan <= 0) return;
        float before = _fanAge; _fanAge += delta; const float hold = .1f; float size = _field.Look.asuraSpareFist * Mathf.Min(1f, _power);
        if (_fanLanded && before < hold && _fanAge >= hold) { CrumbleFan(); return; }
        // They take shape around the enemy while everything holds, and close with the punch.
        float drive = _fanLanded ? 1f : Mathf.Clamp01((_elapsed - (_impact - Flight)) / Flight), formed = _fanLanded ? 1f : IcoScaleField.Pop(Mathf.Clamp01(_fanAge / .07f), 1.6f);
        for (int i = 0; i < _fan; i++)
        {
            FanPose(i, _fanLanded ? 0f : Mathf.Lerp(1.15f, .06f, drive * drive), out Vector3 knuckles, out Vector3 direction);
            float squash = _fanLanded ? 1f - .22f * Mathf.Exp(-_fanAge * 30f) * Mathf.Cos(_fanAge * 45f) : 1f + .15f * drive;
            IcoFist.Draw(_field, knuckles, IcoFist.Facing(_field, direction), size * formed, false, _fanLanded && _field.Finisher.Contrast ? IcoScaleField.WhiteLine : _fanLanded && _fanAge < .03f ? _field.Look.impactFlash : 0f, squash);
        }
    }

    private void CrumbleFan()
    {
        for (int i = 0; i < _fan; i++) { FanPose(i, _fanLanded ? 0f : 1.15f, out Vector3 knuckles, out Vector3 direction); IcoFist.Crumble(_field, knuckles, IcoFist.Facing(_field, direction), _field.Look.asuraSpareFist, _field.Look.fistReturn, true, 3); }
        _fan = 0;
    }

    // ------------------------------------------------------------------ petals

    private void TickPetals(float delta)
    {
        // Open while the salvo aims, half shut between the salvos of the Cadenciado, gone at the end.
        float goal = !_open ? 0f : _aiming ? 1f : .3f, speed = _open ? 1f / Mathf.Max(.05f, _aiming ? _lockStart * .8f : .2f) : 5f;
        _bloom = Mathf.MoveTowards(_bloom, goal, delta * speed); _petalFlash = Mathf.MoveTowards(_petalFlash, 0f, delta * 7f);
        if (_bloom <= 0f) return;
        bool holding = _aiming && _elapsed > _lockEnd; if (!holding) _turn += delta * 40f;
        Vector3 hub = Hub, axis = (Vector3.up * .8f + _field.TowardsCamera * .7f - _field.Forward * .3f).normalized; Quaternion facing = Quaternion.LookRotation(axis, _field.Forward);
        float open = IcoScaleField.Pop(_bloom, 1.6f), strain = _aiming ? Mathf.Clamp01((_elapsed - _lockEnd) / .07f) : 0f;
        Crown(OuterPetals, _field.Look.asuraPetal, Mathf.Lerp(8f, 78f + 10f * strain, open), .1f, IcoTone.Main, 0f);
        Crown(InnerPetals, _field.Look.asuraPetal * .62f, Mathf.Lerp(4f, 44f + 14f * strain, open), .06f, IcoTone.Bright, 30f);
        void Crown(int count, float length, float angle, float radius, IcoTone tone, float offset)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 around = facing * (Quaternion.AngleAxis(i * 360f / count + offset + _turn, Vector3.forward) * Vector3.up); float lean = angle * Mathf.Deg2Rad;
                _field.Draw(IcoShape.Scale, hub + around * radius, Quaternion.LookRotation(axis * Mathf.Cos(lean) + around * Mathf.Sin(lean), axis), new Vector3(length * .42f, length * .16f, length) * Mathf.Min(1f, open * 1.4f), i % 2 == 0 ? tone : IcoTone.Bright, _petalFlash * .18f);
            }
        }
    }

    // ------------------------------------------------------------------ ends

    /// <summary>The Asura is over, or was cut: what did not hit falls, what already hit finishes by itself.</summary>
    public void End()
    {
        ReleaseLocks(); _open = _aiming = false; _principal = null;
        if (_fan > 0 && !_fanLanded) CrumbleFan();
    }

    /// <summary>The repetitions and the colossal will not happen any more.</summary>
    public void CancelPending() { _field.Targets.CancelRepeats(); if (_colossal != null && !_colossalLanded) CrumbleColossal(); }

    public void Clear() { _open = _aiming = false; _bloom = _petalFlash = 0f; _fan = 0; _colossal = null; _principal = null; _struck = null; Forget(); }

    public void Tick(float delta) { TickPetals(delta); TickFan(delta); TickColossal(delta); }

    private void ReleaseLocks() { for (int i = 0; i < _handles.Length; i++) Unlock(i); Forget(); }
    private void Forget() { for (int i = 0; i < _handles.Length; i++) { _handles[i] = -1; _targets[i] = null; } _locks = 0; }
    private int Find(Transform target) { if (!target) return -1; for (int i = 0; i < _targets.Length; i++) if (ReferenceEquals(_targets[i], target)) return i; return -1; }
}
