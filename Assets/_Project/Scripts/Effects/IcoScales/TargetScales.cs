using UnityEngine;

/// <summary>
/// Links between the player and moving targets, one slot each: a curved thread of scales that reaches the target, a scale
/// stuck in it with three claws around its feet, and a fist that lands on it, more than once if asked. The caller owns
/// every instant and says how far each part is; this only draws. A target that disappears keeps its last position.
/// </summary>
public sealed class TargetScales : IIcoScaleMotion
{
    /// <summary>Links with a thread at the same time; the other slots are fists that are still leaving.</summary>
    public const int MaximumThreads = 16;
    public const int MaximumLinks = 32;
    /// <summary>Scales one thread can draw in a frame.</summary>
    public const int ScalesPerLink = Chips + 1 + Claws;
    private const int Chips = 8, Claws = 3;
    private const float LandedHold = .09f, Leave = .07f, Recoil = .95f, Drive = .06f;

    private struct Link
    {
        public bool Live, Pinned, Held, Eye, Landed, Home, Pale, Bold;
        public Transform Target; public Vector3 Point, From;
        public float Height, Bend, Radius, Thread, Tension, Strike, Size, PinAge, Age, Delay; public int Again;
    }

    private readonly IcoScaleField _field;
    private readonly Link[] _links = new Link[MaximumLinks];

    public TargetScales(IcoScaleField field) => _field = field;
    public bool IsLive { get { for (int i = 0; i < MaximumLinks; i++) if (_links[i].Live) return true; return false; } }

    /// <param name="height">Where it is hit, in metres above its origin.</param>
    /// <param name="bend">Sideways arc of the thread in metres; alternate the sign between targets.</param>
    /// <param name="radius">Half the width of the body: scale and knuckles stay on its surface.</param>
    /// <param name="held">The target cannot move: the claws close on it.</param>
    /// <returns>Handle of the link, or -1 when all are taken.</returns>
    public int Attach(Transform target, float height, float bend, float radius = .3f, bool held = false)
        => target ? Take(new Link { Live = true, Target = target, Height = height, Bend = bend, Radius = radius, Held = held, Point = target.position + Vector3.up * height }) : -1;

    /// <summary>A fist with no body to follow, such as a punch in the air.</summary>
    public int AttachPoint(Vector3 point) => Take(new Link { Live = true, Point = point });

    private int Take(in Link link)
    {
        for (int i = 0; i < MaximumLinks; i++) if (!_links[i].Live) { _links[i] = link; return i; }
        return -1;
    }

    /// <summary>0 nothing, 1 the thread is on the target and its scale sticks in.</summary>
    public void Thread(int handle, float progress)
    {
        if (!Valid(handle)) return;
        _links[handle].Thread = Mathf.Clamp01(progress);
        if (progress >= 1f) _links[handle].Pinned = true;
    }

    /// <summary>1 pulls the thread straight and lights it: everything holds its breath before the punch.</summary>
    public void Tension(int handle, float amount) { if (Valid(handle)) _links[handle].Tension = Mathf.Clamp01(amount); }

    /// <summary>0 the fist leaves <paramref name="from"/>, 1 it is about to land.</summary>
    public void Strike(int handle, Vector3 from, float progress, float size, bool eye)
    {
        if (!Valid(handle) || _links[handle].Landed) return;
        ref var link = ref _links[handle]; link.From = from; link.Strike = Mathf.Clamp01(progress); link.Size = size; link.Eye = eye;
    }

    /// <summary>The fist is on the target in this frame. The link ends by itself after it comes apart.</summary>
    /// <param name="again">Times it will hit again, <paramref name="delay"/> seconds apart: it pulls back, paler, and waits.</param>
    /// <param name="bold">The main one: it turns white in the contrast frames of a finisher.</param>
    public void Impact(int handle, float star, bool home, int again = 0, float delay = 0f, bool bold = false)
    {
        if (!Valid(handle)) return;
        ref var link = ref _links[handle]; if (link.Landed || link.Size <= 0f) return;
        Follow(ref link); link.Landed = true; link.Age = 0f; link.Home = home; link.Again = again; link.Delay = delay; link.Bold = bold;
        if (star > 0f) { Aim(in link, out Vector3 knuckles, out _); _field.StarAt(knuckles + _field.CameraNormal * .7f, star); }
    }

    /// <summary>One of the announced repetitions really happened. False when no fist was waiting for that target.</summary>
    public bool ImpactAgain(Transform target, float star)
    {
        for (int i = 0; i < MaximumLinks; i++)
        {
            ref var link = ref _links[i];
            if (!link.Live || !link.Landed || link.Again <= 0 || !ReferenceEquals(link.Target, target)) continue;
            Follow(ref link); link.Age = 0f; link.Again--; link.Pale = true;
            Aim(in link, out Vector3 knuckles, out _); _field.StarAt(knuckles + _field.CameraNormal * .7f, star);
            return true;
        }
        return false;
    }

    /// <summary>The repetitions were cancelled: the waiting fists come apart.</summary>
    public void CancelRepeats()
    {
        for (int i = 0; i < MaximumLinks; i++)
        {
            ref var link = ref _links[i];
            if (link.Live && link.Landed && link.Again > 0) { if (link.Age > LandedHold) Break(ref link); else link.Again = 0; }
        }
    }

    /// <summary>No strike any more: thread and scale drop.</summary>
    public void Release(int handle)
    {
        if (!Valid(handle) || _links[handle].Landed) return;
        ref var link = ref _links[handle]; link.Live = false; Vector3 away = Away(in link);
        if (link.Pinned) _field.Add(new IcoPiece { Shape = IcoShape.Scale, Exit = IcoExit.Fall, Tone = IcoTone.Bright, Position = link.Point + away * link.Radius, Rotation = Quaternion.LookRotation(away, _field.CameraNormal), Size = PinSize, Velocity = away, Age = .01f, Leave = .22f });
    }

    public void Clear() { for (int i = 0; i < MaximumLinks; i++) _links[i] = default; }

    public void Tick(float delta)
    {
        Vector3 fist = _field.Fist;
        for (int i = 0; i < MaximumLinks; i++)
        {
            ref var link = ref _links[i];
            if (!link.Live) continue;
            if (link.Landed) { TickLanded(ref link, delta); continue; }
            Follow(ref link);
            DrawThread(in link, fist);
            if (link.Pinned) { link.PinAge += delta; DrawMark(in link); }
            if (link.Strike > 0f)
            {
                Aim(in link, out Vector3 knuckles, out Vector3 direction);
                IcoFist.DrawFlight(_field, link.From, knuckles, direction, Mathf.Min(link.Strike, .96f), link.Size, link.Eye);
            }
        }
    }

    private void TickLanded(ref Link link, float delta)
    {
        float before = link.Age; link.Age += delta;
        if (link.Again > 0)
        {
            Follow(ref link);
            // The announced hit never came: the target died or the budget ran out.
            if (link.Age > link.Delay + .1f) { Break(ref link); return; }
        }
        Aim(in link, out Vector3 knuckles, out Vector3 direction); Quaternion rotation = IcoFist.Facing(_field, direction);
        float squash = 1f - .22f * Mathf.Exp(-link.Age * 30f) * Mathf.Cos(link.Age * 45f), flash = link.Bold && _field.Finisher.Contrast ? IcoScaleField.WhiteLine : link.Age < .03f ? _field.Look.impactFlash : 0f;
        if (link.Again > 0)
        {
            float back = Mathf.Clamp01((link.Age - LandedHold) / .1f), drive = Mathf.Clamp01((link.Age - link.Delay + Drive) / Drive);
            back = back * (2f - back) * (1f - drive * drive);
            IcoFist.Draw(_field, knuckles - direction * (Room(in link) * back), rotation, link.Size * Mathf.Lerp(1f, .72f, back), link.Eye, flash, squash, link.Pale || link.Age > LandedHold ? IcoTone.Bright : IcoTone.Main, Behind(knuckles));
            return;
        }
        if (before < LandedHold && link.Age >= LandedHold) IcoFist.Crumble(_field, knuckles, rotation, link.Size, _field.Look.fistReturn, link.Home, 5, Behind(knuckles));
        float left = 1f - Mathf.Clamp01((link.Age - LandedHold) / Leave);
        if (left <= 0f) { link = default; return; }
        IcoFist.Draw(_field, knuckles, rotation, link.Size * left, link.Eye, flash, squash, link.Pale ? IcoTone.Bright : IcoTone.Main, Behind(knuckles));
    }

    // A close enemy leaves less room: the waiting fist never backs into Dante.
    private static float Room(in Link link) { Vector3 way = link.Point - link.From; way.y = 0f; return Mathf.Clamp(way.magnitude - link.Radius - link.Size * 1.15f, .15f, Recoil); }

    private void Break(ref Link link)
    {
        Aim(in link, out Vector3 knuckles, out Vector3 direction);
        IcoFist.Crumble(_field, knuckles - direction * Room(in link), IcoFist.Facing(_field, direction), link.Size, .2f, true, 4, Behind(knuckles)); link = default;
    }

    // The mark of the lock: one broad scale stuck in the chest and three claws that close around the feet.
    private void DrawMark(in Link link)
    {
        Vector3 away = Away(in link);
        float grown = IcoScaleField.Pop(Mathf.Clamp01(link.PinAge / .08f), 2.5f), flash = link.PinAge < .05f ? .5f : 0f; Vector3 size = PinSize * (grown * (1f + .12f * link.Tension));
        _field.Draw(IcoShape.Scale, link.Point + away * (link.Radius + size.z * .55f), Quaternion.LookRotation(-away, _field.CameraNormal), size, IcoTone.Bright, flash);
        float close = Mathf.Clamp01(link.PinAge / .1f), distance = link.Radius + Mathf.Lerp(.75f, link.Held ? .22f : .42f, close); Vector3 feet = link.Point - Vector3.up * link.Height;
        for (int i = 0; i < Claws; i++)
        {
            Vector3 outward = Quaternion.AngleAxis(60f + i * 120f, Vector3.up) * _field.TowardsCamera, direction = Vector3.up * 1.2f - outward * (link.Held ? .75f : .35f);
            _field.Draw(IcoShape.Scale, feet + outward * distance - Vector3.up * .05f, Quaternion.LookRotation(direction, outward + _field.TowardsCamera * .6f), new Vector3(.24f, .1f, .52f * grown), IcoTone.Main, flash);
        }
    }

    private static readonly Vector3 PinSize = new Vector3(.3f, .12f, .5f);
    private bool Valid(int handle) => handle >= 0 && handle < MaximumLinks && _links[handle].Live;
    private static void Follow(ref Link link) { if (link.Target) link.Point = link.Target.position + Vector3.up * link.Height; }

    private Vector3 Away(in Link link)
    {
        Vector3 way = _field.Fist - link.Point; way.y = 0f;
        return ((way.sqrMagnitude > .01f ? way.normalized : -_field.Forward) + Vector3.up * .7f + _field.TowardsCamera * .5f).normalized;
    }

    // Only a look with larger fists asks for it: they would cover Dante.
    private bool Behind(Vector3 knuckles) { Vector3 way = knuckles - _field.Feet; way.y = 0f; return way.sqrMagnitude < _field.Look.asuraBehind * _field.Look.asuraBehind; }

    // It stops at the near side of the body, so the enemy stays visible behind the knuckles.
    private void Aim(in Link link, out Vector3 knuckles, out Vector3 direction)
    {
        Vector3 way = link.Point - link.From; way.y *= .5f; direction = way.sqrMagnitude > .01f ? way.normalized : _field.Forward;
        knuckles = link.Point - direction * link.Radius;
    }

    private void DrawThread(in Link link, Vector3 from)
    {
        if (link.Thread <= 0f) return;
        Vector3 to = link.Point, way = to - from, side = Vector3.Cross(Vector3.up, way); side = side.sqrMagnitude > .001f ? side.normalized : Vector3.right;
        float slack = 1f - link.Tension; Vector3 bend = (from + to) * .5f + (side * link.Bend + Vector3.up * .55f) * slack; float gap = way.magnitude / Chips;
        if (link.Tension > .5f && link.Strike <= 0f && way.sqrMagnitude > .1f)
            _field.Draw(IcoShape.Streak, from, Quaternion.LookRotation(way, _field.CameraNormal), new Vector3(.07f * link.Tension, 1f, way.magnitude), IcoTone.Main);
        for (int i = 0; i < Chips; i++)
        {
            float t = (i + .5f) / Chips;
            // The fist swallows the thread as it goes along it.
            float shown = Mathf.Clamp01((link.Thread - t) * Chips + .5f); if (shown <= 0f || t < link.Strike) continue;
            Vector3 position = from * ((1f - t) * (1f - t)) + bend * (2f * t * (1f - t)) + to * (t * t), along = (bend - from) * (1f - t) + (to - bend) * t;
            if (along.sqrMagnitude < .0001f) continue;
            float length = Mathf.Clamp(gap * .95f, .16f, .75f) * shown;
            _field.Draw(IcoShape.Scale, position - along.normalized * (length * .5f), Quaternion.LookRotation(along, _field.CameraNormal), new Vector3(.17f, .07f, length), i % 2 == 0 ? IcoTone.Main : IcoTone.Bright, link.Tension * .25f);
        }
    }
}
