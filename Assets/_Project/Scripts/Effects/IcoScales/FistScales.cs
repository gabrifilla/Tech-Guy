using UnityEngine;

/// <summary>How any fist of Ico is drawn and how it falls apart. Shared by the Sequência, the Furacão and the fists sent to targets.</summary>
public static class IcoFist
{
    /// <summary>Knuckles ahead of the origin of the mesh, for a fist 1 m wide.</summary>
    public const float Knuckles = .585f;

    /// <summary>The back of the hand leans to the camera, so the four fingers read from any direction.</summary>
    public static Quaternion Facing(IcoScaleField field, Vector3 direction) => Quaternion.LookRotation(direction, Vector3.up + field.TowardsCamera * .45f);

    /// <param name="knuckles">Point touched by the front of the fist.</param>
    public static void Draw(IcoScaleField field, Vector3 knuckles, Quaternion rotation, float size, bool eye, float flash = 0f, float stretch = 1f, IcoTone tone = IcoTone.Main, bool behind = false)
    {
        if (size <= .02f) return;
        var measures = new Vector3(size / Mathf.Sqrt(stretch), size / Mathf.Sqrt(stretch), size * stretch);
        field.Draw(eye ? IcoShape.FistEye : IcoShape.Fist, knuckles - rotation * Vector3.forward * (Knuckles * measures.z), rotation, measures, tone, flash, behind ? IcoScaleField.BehindPlayer : 0f);
    }

    /// <summary>Out of the arm and onto the mark: it grows as it gets away, so its cuff never covers the player.</summary>
    public static void DrawFlight(IcoScaleField field, Vector3 from, Vector3 knuckles, Vector3 direction, float progress, float size, bool eye, bool behind = false)
    {
        progress = Mathf.Clamp01(progress); if (progress <= 0f) return;
        float way = progress * progress * (1.6f - .6f * progress), reach = (knuckles - from).magnitude;
        float grown = Mathf.Min(size, .16f + reach * way * .8f);
        // Whatever is missing on a very short punch appears on the last stretch.
        grown = Mathf.Lerp(grown, size, (progress - .75f) * 4f);
        Vector3 now = from + (knuckles - from) * way;
        Draw(field, now, Facing(field, direction), grown, eye, 0f, 1f + .18f * progress, IcoTone.Main, behind);
        Vector3 tail = now - direction * (grown * 1.45f), back = from - tail; float length = Mathf.Min(back.magnitude, size * 1.5f);
        if (length > .12f && Vector3.Dot(back, direction) < 0f)
            field.Draw(IcoShape.Streak, tail + back.normalized * length, Quaternion.LookRotation(-back, field.CameraNormal), new Vector3(size * .26f, 1f, length), IcoTone.Main);
    }

    /// <summary>The fist comes apart into scales that fly back to the arm or drop.</summary>
    public static void Crumble(IcoScaleField field, Vector3 knuckles, Quaternion rotation, float size, float seconds, bool home, int count, bool behind = false)
    {
        Vector3 forward = rotation * Vector3.forward, middle = knuckles - forward * (size * .75f);
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.PI * 2f * (i + field.Range(-.2f, .2f)) / count; Vector3 around = rotation * new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
            field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = home ? IcoExit.Return : IcoExit.Fall, Tone = i % 3 == 0 ? IcoTone.Bright : i % 3 == 1 ? IcoTone.Main : IcoTone.Deep,
                Position = middle + around * (size * .3f), Rotation = Quaternion.LookRotation(around + forward * .7f, field.CameraNormal), Size = new Vector3(.34f, .12f, .62f) * size,
                Velocity = around * (home ? 3f : 1.8f), Age = .02f, Grow = .05f, Leave = Mathf.Max(.05f, seconds - .05f), Overshoot = 1.5f, Behind = behind ? IcoScaleField.BehindPlayer : 0f
            });
        }
    }
}

/// <summary>
/// Sequência (E key): one fist of Ico per punch, on alternate sides, touching its mark on the impact; the last one is the
/// large fist with the eye. Card Furacão: six fists orbit with their outer edge on the real radius.
/// It stores no flight: where a fist is comes from the clock of the cast and from the contacts of its steps.
/// </summary>
public sealed class FistScales : IIcoScaleMotion
{
    private struct Punch { public float Contact, Range, Width, Offset; public int Side; }
    private struct Landed { public bool Live, Eye; public Vector3 Point; public Quaternion Rotation; public float Size, Age; }

    private const int MaximumPunches = 16, MaximumLanded = 8, Orbit = 6;
    private readonly IcoScaleField _field;
    private readonly Punch[] _punches = new Punch[MaximumPunches];
    private readonly Landed[] _landed = new Landed[MaximumLanded];
    private int _count, _next, _nextLanded;
    private float _elapsed, _reach, _lastContact, _chargeFrom;
    private bool _casting, _orbiting;
    private float _radius, _turn, _beat, _grown;

    public FistScales(IcoScaleField field) => _field = field;

    public bool IsLive
    {
        get { if (_casting || _orbiting) return true; for (int i = 0; i < MaximumLanded; i++) if (_landed[i].Live) return true; return false; }
    }

    public void Begin() { _casting = true; _orbiting = false; _count = _next = 0; _elapsed = _lastContact = 0f; _chargeFrom = -1f; _reach = -1f; _field.Finisher.Forget(); }

    /// <summary>One call per punch, in order. <paramref name="offset"/> is how far to the side its real box is; <paramref name="side"/> is the hand that strikes (-1 left, 1 right).</summary>
    public void Plan(float contact, float range, float width, float offset, int side)
    {
        if (_count < MaximumPunches) _punches[_count++] = new Punch { Contact = contact, Range = range, Width = width, Offset = offset, Side = side };
    }

    public void BeginOrbit(float radius) { _orbiting = true; _radius = radius; _turn = 0f; _beat = 0f; _grown = 0f; }

    public void Follow(float elapsed) => _elapsed = elapsed;

    /// <summary>True once, in the silence before the large fist leaves: the cast answers with <see cref="Aim"/>.</summary>
    public bool WantsAim => _casting && !_orbiting && _reach < 0f && _count > 0 && _next == _count - 1 && _elapsed >= ChargeEnd;

    /// <summary>The large fist stops in front of the nearest enemy instead of covering it.</summary>
    public void Aim(float distance) => _reach = Mathf.Clamp(distance + .1f, 1.4f, _punches[_count - 1].Range);

    public void Impact(bool strong, bool hit, Vector3 point)
    {
        if (!_casting) return;
        if (_orbiting)
        {
            _beat = 1f;
            if (hit) { point.y = _field.Feet.y + Height; _field.StarAt(point, strong ? _field.Look.strongStar : _field.Look.lightStar); if (strong) _field.Finisher.Strike(point, (point - _field.Feet).normalized, true, .9f); }
            _next++;
            return;
        }
        if (_next >= _count) return;
        int index = _next++; bool last = index == _count - 1;
        Mark(index, out Vector3 knuckles, out Vector3 direction);
        _landed[_nextLanded] = new Landed { Live = true, Eye = last, Point = knuckles, Rotation = IcoFist.Facing(_field, direction), Size = last ? Room(knuckles) : Size(false) };
        _nextLanded = (_nextLanded + 1) % MaximumLanded;
        if (!strong)
        {
            _lastContact = _elapsed; _field.Finisher.Remember(knuckles);
            if (hit) _field.StarAt(knuckles, _field.Look.lightStar);
            return;
        }
        point.y = knuckles.y; _field.Finisher.Strike(Vector3.Lerp(knuckles, point, .4f * (1f - _field.FacingCamera)), _field.Forward, hit, behindPlayer: true);
    }

    /// <summary>End or cancel: a fist still on its way comes apart where it is.</summary>
    public void End(bool finished)
    {
        if (!_casting) return;
        _casting = false;
        if (_orbiting)
        {
            _orbiting = false;
            for (int i = 0; i < Orbit; i++) { OrbitPose(i, out Vector3 knuckles, out Quaternion rotation, out _); IcoFist.Crumble(_field, knuckles, rotation, _field.Look.orbitFist * _grown, .24f, true, 4); }
            return;
        }
        if (finished || _next >= _count) return;
        if (_next == _count - 1 && _elapsed <= Leaves)
        {
            float load = Charge; if (load <= .1f) return;
            ChargedPose(load, out Vector3 held, out Quaternion turned, out float loaded); IcoFist.Crumble(_field, held, turned, loaded, .18f, true, 5, true);
            return;
        }
        bool last = _next == _count - 1; float progress = Progress(_next, last);
        if (progress <= .15f) return;
        Mark(_next, out Vector3 mark, out Vector3 direction); Vector3 from = _field.Fist;
        IcoFist.Crumble(_field, from + (mark - from) * (progress * progress), IcoFist.Facing(_field, direction), Size(last) * .8f, .18f, true, 4);
    }

    public void Clear() { _casting = _orbiting = false; for (int i = 0; i < MaximumLanded; i++) _landed[i].Live = false; }

    public void Tick(float delta)
    {
        if (_casting && _orbiting) TickOrbit(delta);
        else if (_casting)
            for (int i = _next; i < _count; i++)
            {
                bool last = i == _count - 1;
                if (last) { TickLast(delta); break; }
                float progress = Progress(i, last);
                if (progress <= 0f) break;
                Mark(i, out Vector3 knuckles, out Vector3 direction);
                // Never on the mark before the authority confirmed the impact.
                IcoFist.DrawFlight(_field, _field.Fist, knuckles, direction, Mathf.Min(progress, .96f), Size(false), false);
            }
        for (int i = 0; i < MaximumLanded; i++)
        {
            ref var fist = ref _landed[i];
            if (!fist.Live) continue;
            float hold = fist.Eye ? .14f : _field.Look.fistHold, before = fist.Age; fist.Age += delta;
            // It drives in, squashes and comes back before it breaks.
            float squash = 1f - (fist.Eye ? _field.Look.finisherSquash : .22f) * Mathf.Exp(-fist.Age * (fist.Eye ? 22f : 30f)) * Mathf.Cos(fist.Age * 45f), left = 1f - Mathf.Clamp01((fist.Age - hold) / .07f);
            if (before < hold && fist.Age >= hold) IcoFist.Crumble(_field, fist.Point, fist.Rotation, fist.Size, _field.Look.fistReturn, !fist.Eye, fist.Eye ? 8 : 4, fist.Eye);
            if (left <= 0f) { fist.Live = false; continue; }
            IcoFist.Draw(_field, fist.Point, fist.Rotation, fist.Size * left, fist.Eye, fist.Eye && _field.Finisher.Contrast ? IcoScaleField.WhiteLine : fist.Age < .03f ? _field.Look.impactFlash : 0f, squash, IcoTone.Main, fist.Eye);
        }
    }

    // ------------------------------------------------------------------ the last one: charge, silence, blow

    private float Leaves => _punches[_count - 1].Contact - Mathf.Min(_field.Look.strongFlight, Gap * .4f);
    private float ChargeEnd => Leaves - Mathf.Min(_field.Look.silence, Gap * .2f);
    private float Gap => Mathf.Max(.02f, _punches[_count - 1].Contact - (_count > 1 ? _punches[_count - 2].Contact : 0f));
    // Everything between the last quick punch and the silence is charge: a longer pause in the rule gives a longer one here.
    private float Charge => _next < _count - 1 ? 0f : Mathf.InverseLerp(_chargeFrom >= 0f ? _chargeFrom : _lastContact + Mathf.Min(.04f, Gap * .1f), ChargeEnd, _elapsed);

    /// <summary>The rule announced its charge: exact instants instead of the gap between the punches.</summary>
    public void PlanCharge(float from, float strike) { if (!_casting || _count == 0) return; _chargeFrom = from; _punches[_count - 1].Contact = strike; }

    private void ChargedPose(float load, out Vector3 knuckles, out Quaternion rotation, out float size)
    {
        Vector3 forward = _field.Forward; var finisher = _field.Finisher; bool still = load >= 1f;
        // Every bunch of scales that arrives adds a step; in the silence it packs a little tighter.
        float steps = (Mathf.Floor(load * 5f) + IcoScaleField.Pop(Mathf.Clamp01((load * 5f - Mathf.Floor(load * 5f)) * 2.5f), 2f)) / 6f;
        size = _field.Look.strongFist * _field.Look.chargedFist * (still ? .92f : Mathf.Lerp(.2f, 1f, Mathf.Min(1f, steps * 1.1f)));
        // Drawn back and behind the body as seen by the camera: Dante stays in front of it.
        Vector3 hand = _field.Fist - forward * (.3f * load) + Vector3.up * (.35f * load) - _field.TowardsCamera * (.42f * load);
        rotation = IcoFist.Facing(_field, (forward + Vector3.up * .12f).normalized); knuckles = hand + rotation * Vector3.forward * (size * .35f) + finisher.Tremble(load, _elapsed);
    }

    private void TickLast(float delta)
    {
        float load = Charge; if (load <= 0f) return;
        ChargedPose(load, out Vector3 held, out Quaternion turned, out float size);
        if (_elapsed <= Leaves)
        {
            _field.Finisher.DrawStream(held - turned * Vector3.forward * (size * .5f), load);
            IcoFist.Draw(_field, held, turned, size, true, _field.Finisher.Glow(load, _elapsed), load >= 1f ? .9f : 1f, IcoTone.Main, true);
            return;
        }
        Mark(_count - 1, out Vector3 knuckles, out Vector3 direction);
        float t = Mathf.Min(.97f, Mathf.InverseLerp(Leaves, _punches[_count - 1].Contact, _elapsed)), way = t * t;
        Vector3 now = Vector3.Lerp(held, knuckles, way);
        IcoFist.Draw(_field, now, Quaternion.Slerp(turned, IcoFist.Facing(_field, direction), way), Mathf.Lerp(size, Room(knuckles), way), true, 0f, 1f + .3f * t, IcoTone.Main, true);
    }

    // Point blank there is no room for the whole fist: its cuff would cover the player.
    private float Room(Vector3 knuckles) { Vector3 way = knuckles - _field.Feet; way.y = 0f; return Mathf.Clamp(way.magnitude * _field.Look.fistRoom, .9f, Mathf.Max(.9f, _field.Look.strongFist)); }

    private float Size(bool last) => last ? _field.Look.strongFist : _field.Look.fist;

    private float Progress(int index, bool last)
    {
        float flight = last ? _field.Look.strongFlight : _field.Look.fistFlight;
        return (_elapsed - (_punches[index].Contact - flight)) / Mathf.Max(.01f, flight);
    }

    // The small ones walk both sides of the real box, from near to its full reach, and leave the middle to the enemy.
    private void Mark(int index, out Vector3 knuckles, out Vector3 direction)
    {
        ref readonly var punch = ref _punches[index]; bool last = index == _count - 1; Vector3 forward = _field.Forward, side = Vector3.Cross(Vector3.up, forward), feet = _field.Feet;
        if (last)
        {
            knuckles = feet + side * punch.Offset + forward * (_reach > 0f ? _reach : punch.Range) + Vector3.up * 1.05f - _field.TowardsCamera * (.6f * (1f - _field.FacingCamera)); // Striking at the camera, going back would put it on top of Dante.
            // Coming down on it: the cuff of a fist this long passes over the shoulder and not through the body.
            direction = (forward + Vector3.down * .38f).normalized;
            return;
        }
        int sign = punch.Side;
        float far = (index / 2) / Mathf.Max(1f, (_count - 2) / 2);
        float across = punch.Offset + sign * (punch.Width * .5f - _field.Look.fist * .5f);
        knuckles = feet + side * across + forward * (punch.Range * Mathf.Lerp(.72f, 1f, far)) + Vector3.up * (sign < 0 ? 1.4f : .85f);
        direction = (forward - side * (sign * .1f)).normalized;
    }

    // ------------------------------------------------------------------ Furacão

    private const float Height = 1.05f;

    private void OrbitPose(int index, out Vector3 knuckles, out Quaternion rotation, out float angle)
    {
        angle = _turn + index * 360f / Orbit; Quaternion yaw = Quaternion.AngleAxis(angle, Vector3.up); Vector3 outwards = yaw * Vector3.forward, along = yaw * Vector3.right;
        float size = _field.Look.orbitFist * _grown;
        // The outer side of the hand, and not its middle, is on the radius that really hits.
        knuckles = _field.Feet + Vector3.up * Height + outwards * (_radius - size * .56f) + along * (size * IcoFist.Knuckles);
        rotation = IcoFist.Facing(_field, (along - outwards * .1f).normalized);
    }

    private void TickOrbit(float delta)
    {
        _turn += _field.Look.orbitDegrees * delta; _beat = Mathf.MoveTowards(_beat, 0f, delta * 9f);
        _grown = IcoScaleField.Pop(Mathf.Clamp01(_elapsed / Mathf.Max(.02f, _count > 0 ? _punches[0].Contact : .14f)), 1.4f);
        for (int i = 0; i < Orbit; i++)
        {
            OrbitPose(i, out Vector3 knuckles, out Quaternion rotation, out float angle);
            IcoFist.Draw(_field, knuckles, rotation, _field.Look.orbitFist * _grown, false, _beat * _field.Look.impactFlash, 1f + .16f * _beat);
            _field.Draw(IcoShape.Arc, _field.Feet + Vector3.up * Height, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(_radius, 1f, _radius), IcoTone.Main);
        }
    }
}
