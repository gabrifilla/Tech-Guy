using UnityEngine;

/// <summary>
/// Scales stuck in the floor along both edges of a persistent damage strip, with discharges between them (Rastro
/// Elétrico). It lasts exactly as long as the strip and flashes when a pulse really happens.
/// </summary>
public sealed class TrailScales : IIcoScaleMotion
{
    private const int Maximum = 6, Bolts = 3;
    private struct Strip { public Vector3 Start, Forward; public float Length, Width, Left, Lit; public int Group, Id, Seed; }

    private readonly IcoScaleField _field;
    private readonly Strip[] _strips = new Strip[Maximum];
    private int _count, _nextId;
    private float _clock;

    public TrailScales(IcoScaleField field) => _field = field;
    public bool IsLive => _count > 0;

    /// <summary>Returns the id for <see cref="Pulse"/>.</summary>
    public int Add(Vector3 start, Vector3 end, float width, float seconds)
    {
        Vector3 way = end - start; way.y = 0f; float length = way.magnitude;
        if (length < .1f) return 0;
        if (_count == Maximum) Remove(0);
        Vector3 forward = way / length, side = Vector3.Cross(Vector3.up, forward);
        var strip = new Strip { Start = start, Forward = forward, Length = length, Width = width, Left = seconds, Group = _field.NewGroup(), Id = ++_nextId, Seed = _nextId * 17 };
        const float leave = .2f;
        _field.Add(new IcoPiece
        {
            Shape = IcoShape.CrackStrip, Exit = IcoExit.Shrink, Group = strip.Group, Position = start + Vector3.up * .02f, Rotation = Quaternion.LookRotation(forward), Size = new Vector3(width * .3f, 1f, length),
            Grow = .1f, Hold = Mathf.Max(0f, seconds - .1f - leave), Leave = leave
        });
        int pairs = Mathf.Clamp(Mathf.RoundToInt(length / .6f), 2, 10);
        for (int i = 0; i < pairs * 2; i++)
        {
            int sign = i % 2 == 0 ? -1 : 1; float tall = _field.Range(.52f, .76f), wait = _field.Range(0f, .06f);
            Vector3 root = start + forward * (length * (i / 2 + .5f) / pairs) + side * (sign * (width * .5f - .12f)), direction = Vector3.up - side * (sign * .3f) + forward * _field.Range(-.25f, .25f);
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = IcoExit.Sink, Tone = i % 3 == 0 ? IcoTone.BrightGround : IcoTone.Ground, Group = strip.Group, Position = root - Vector3.up * .06f,
                Rotation = Quaternion.LookRotation(direction, _field.TowardsCamera), Size = new Vector3(.32f, .12f, tall), Wait = wait, Grow = .1f, Hold = Mathf.Max(0f, seconds - .1f - wait - leave), Leave = leave, Overshoot = 2.4f
            });
        }
        _strips[_count++] = strip;
        return strip.Id;
    }

    public void Pulse(int id)
    {
        for (int i = 0; i < _count; i++) if (_strips[i].Id == id) { _strips[i].Lit = .16f; _field.Flash(_strips[i].Group, .85f); }
    }

    /// <summary>The damage was cancelled: every strip leaves now.</summary>
    public void Stop() { while (_count > 0) Remove(0); }
    public void Clear() => _count = 0;

    private void Remove(int index) { _field.Dismiss(_strips[index].Group); _strips[index] = _strips[--_count]; }

    public void Tick(float delta)
    {
        _clock += delta;
        int step = (int)(_clock * 11f);
        for (int i = _count - 1; i >= 0; i--)
        {
            ref var strip = ref _strips[i];
            strip.Left -= delta; strip.Lit -= delta;
            if (strip.Left <= 0f) { _strips[i] = _strips[--_count]; continue; }
            bool pulse = strip.Lit > 0f; Vector3 side = Vector3.Cross(Vector3.up, strip.Forward);
            int pairs = Mathf.Clamp(Mathf.RoundToInt(strip.Length / .6f), 2, 10);
            for (int bolt = 0; bolt < Bolts; bolt++)
            {
                // Between pulses one short discharge now and then; on a pulse, three that cross the whole strip.
                int roll = Hash(strip.Seed + step * 31 + bolt * 7);
                if (!pulse && (bolt > 0 || roll % 3 == 0)) continue;
                int from = roll % pairs, to = Mathf.Clamp(from + (roll / 16) % 3 - 1, 0, pairs - 1);
                Vector3 a = Point(in strip, side, from, pairs, -1), b = Point(in strip, side, to, pairs, 1), way = b - a;
                _field.Draw(IcoShape.Bolt, a, Quaternion.LookRotation(way, _field.CameraNormal), new Vector3((roll & 64) == 0 ? .26f : .18f, 1f, way.magnitude), IcoTone.Main);
            }
        }
    }

    private static Vector3 Point(in Strip strip, Vector3 side, int index, int pairs, int sign)
        => strip.Start + strip.Forward * (strip.Length * (index + .5f) / pairs) + side * (sign * (strip.Width * .5f - .2f)) + Vector3.up * .38f;
    private static int Hash(int value) { unchecked { uint h = (uint)value * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h & 0x7FFFFFF); } }
}
