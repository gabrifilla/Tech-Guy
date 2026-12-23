using UnityEngine;

/// <summary>
/// Abalo (R key): scales sprout from the floor inside the real damage area, near to far. A box grows as a widening strip
/// (native), a sphere as a round bloom (Abalo Aéreo, Epicentro). Cards: full rings at the real radii (Réplicas) and
/// scales that lean in while they drag the enemies (Abalo Magnético).
/// </summary>
public sealed class ShockScales : IIcoScaleMotion
{
    private const int Gathered = 7, Magnets = 22;
    private readonly IcoScaleField _field;
    private bool _gathering, _magnet;
    private float _progress, _pull, _reach, _near, _turn;
    private int _pending;

    public ShockScales(IcoScaleField field) => _field = field;
    public bool IsLive => _gathering || _magnet;

    public void Begin() { _gathering = true; _progress = 0f; _turn = 0f; }
    /// <summary>0 when a blow starts to load, 1 on its contact.</summary>
    public void Follow(float progress) => _progress = progress;

    public void BeginMagnet(float radius, float nearRadius)
    {
        _magnet = true; _reach = radius; _near = nearRadius; _pull = 0f; _pending = _field.NewGroup();
        // The ring stays at the radius that really pulls; only the scales travel.
        Crack(IcoShape.CrackRing, _field.Feet, Quaternion.identity, new Vector3(radius, 1f, radius), .06f, float.PositiveInfinity, _pending);
    }
    public void FollowMagnet(float progress) { _pull = Mathf.Clamp01(progress); if (_magnet && progress >= 1f) EndMagnet(); }

    public void Strip(Vector3 origin, Vector3 forward, float range, float width, bool strong)
    {
        Quaternion facing = Quaternion.LookRotation(forward); var look = _field.Look; Vector3 side = Vector3.Cross(Vector3.up, forward);
        Star(origin, forward, strong);
        Crack(IcoShape.CrackStrip, origin, facing, new Vector3(width, 1f, range), .07f, strong ? look.sproutHold + .3f : .1f, 0);
        int rows = Mathf.Clamp(Mathf.RoundToInt(range / .62f), 2, 8);
        for (int row = 0; row < rows; row++)
        {
            float far = row / (float)(rows - 1), length = strong ? Mathf.Lerp(look.nearHeight, look.farHeight, far) : look.lightHeight;
            // The tips of the last row, and not its roots, end at the real reach.
            float ahead = Mathf.Lerp(.55f, range - (strong ? length * .4f : .15f), far), open = Mathf.Lerp(.62f, 1f, Mathf.Clamp01(far * 1.6f)) * width;
            int count = strong ? Mathf.Max(2, Mathf.RoundToInt(open / .55f)) : 2; float thick = strong ? Mathf.Lerp(.42f, .62f, far) : .24f;
            for (int i = 0; i < count; i++)
            {
                float across = ((i + .5f) / count - .5f) * (open - thick * .5f) + (strong ? 0f : _field.Range(-.12f, .12f));
                Vector3 root = origin + forward * (ahead + _field.Range(-.07f, .07f)) + side * across;
                Sprout(root, Vector3.up + forward * .42f + side * (across * .16f), length * _field.Range(.88f, 1.08f), thick, far > .9f && strong, row * look.rowDelay, strong);
            }
        }
        if (strong) _field.Kick(forward);
    }

    /// <param name="fromHand">False when the blow did not come from the arm: no star in the hand and no kick of its own.</param>
    public void Bloom(Vector3 center, float radius, bool strong, bool fromHand = true)
    {
        var look = _field.Look; if (fromHand) Star(center, _field.Forward, strong);
        Crack(IcoShape.CrackDisc, center, Quaternion.Euler(0f, _field.Range(0f, 9f), 0f), new Vector3(radius, 1f, radius), .08f, strong ? look.sproutHold + .3f : .1f, 0);
        int rows = Mathf.Clamp(Mathf.RoundToInt(radius / .85f), 2, 5);
        for (int row = 0; row < rows; row++)
        {
            float far = row / (float)(rows - 1), length = strong ? Mathf.Lerp(look.nearHeight, look.farHeight * .85f, far) : look.lightHeight;
            float distance = Mathf.Lerp(.75f, radius - (strong ? length * .4f : .15f), far), thick = strong ? Mathf.Lerp(.4f, .6f, far) : .24f;
            Around(center, distance, Mathf.Min(24, Mathf.RoundToInt(distance * (strong ? 5.6f : 3f))), length, thick, .42f, far > .9f && strong, row * look.rowDelay, strong);
        }
        if (strong && fromHand) _field.Kick(_field.Forward * .3f);
    }

    /// <summary>Réplicas: the crack runs out to the real radius while the real delay passes.</summary>
    public void RingWarning(Vector3 center, float radius, float delay)
    {
        if (_pending == 0) _pending = _field.NewGroup();
        _field.Add(new IcoPiece
        {
            Shape = IcoShape.CrackRing, Exit = IcoExit.Shrink, Group = _pending, Position = center + Vector3.up * .022f, Rotation = Quaternion.identity,
            Size = new Vector3(radius, 1f, radius), Grow = delay, Hold = _field.Look.sproutHold + .2f, Leave = .01f
        });
    }

    public void Ring(Vector3 center, float radius, bool outer)
    {
        float length = _field.Look.ringHeight * (outer ? 1.15f : .85f);
        Around(center, radius - length * .3f, Mathf.Min(34, Mathf.RoundToInt(radius * 6.2f)), length, outer ? .6f : .52f, .3f, outer, 0f, true);
    }

    public void EndCast() { _gathering = false; EndMagnet(); }

    /// <summary>The pending hits were cancelled, so nothing may announce them any more.</summary>
    public void CancelPending() { _field.Dismiss(_pending); _pending = 0; }

    public void Clear() { _gathering = _magnet = false; _pending = 0; }

    public void Tick(float delta)
    {
        _turn += delta;
        if (_gathering && _progress < 1f)
        {
            // A handful of scales spirals into the fist: the short anticipation of each blow.
            float close = _progress * _progress; Vector3 fist = _field.Fist;
            for (int i = 0; i < Gathered; i++)
            {
                float angle = i * Mathf.PI * 2f / Gathered + _turn * 7f; var around = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle * 1.7f) * .55f, Mathf.Sin(angle));
                Vector3 position = fist + around * Mathf.Lerp(.75f, .16f, close); float size = Mathf.Lerp(.12f, .3f, _progress);
                _field.Draw(IcoShape.Scale, position, Quaternion.LookRotation(fist - position + Vector3.down * .02f, _field.CameraNormal), new Vector3(size * .55f, size * .2f, size), i % 3 == 0 ? IcoTone.Bright : IcoTone.Main);
            }
        }
        if (!_magnet) return;
        Vector3 center = _field.Feet; float radius = Mathf.Lerp(_reach, _near, _pull * _pull), shown = Mathf.Clamp01(_pull * 6f), length = _field.Look.ringHeight * .85f * shown;
        for (int i = 0; i < Magnets; i++)
        {
            float angle = (i + .5f) * Mathf.PI * 2f / Magnets; var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            // Leaning in, more and more, like teeth that close.
            Vector3 direction = Vector3.up - outward * Mathf.Lerp(.7f, 1.5f, _pull);
            _field.Draw(IcoShape.Scale, center + outward * radius - Vector3.up * .08f, Quaternion.LookRotation(direction, Keel(direction)),
                new Vector3(Mathf.Lerp(.5f, .24f, _pull), .16f, length), i % 2 == 0 ? IcoTone.Ground : IcoTone.BrightGround);
        }
    }

    private void EndMagnet() { if (!_magnet) return; _magnet = false; CancelPending(); }

    private void Star(Vector3 origin, Vector3 forward, bool strong)
    {
        Vector3 fist = _field.Fist, at = strong ? new Vector3(fist.x, origin.y + .15f, fist.z) : origin + forward * .55f + Vector3.up * .15f;
        _field.StarAt(at, strong ? _field.Look.strongStar : _field.Look.lightStar);
    }

    private void Around(Vector3 center, float distance, int count, float length, float thick, float lean, bool bright, float wait, bool strong)
    {
        float turn = _field.Range(0f, 1f);
        for (int i = 0; i < count; i++)
        {
            float angle = (i + turn) * Mathf.PI * 2f / Mathf.Max(1, count); var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Sprout(center + outward * distance, Vector3.up + outward * lean, length * (i % 2 == 0 ? 1f : .78f), thick, bright, wait, strong);
        }
    }

    private Vector3 Keel(Vector3 direction) { Vector3 keel = _field.TowardsCamera; return Mathf.Abs(Vector3.Dot(keel, direction.normalized)) > .95f ? Vector3.up : keel + Vector3.up * .15f; }

    private void Sprout(Vector3 root, Vector3 direction, float length, float thick, bool bright, float wait, bool strong)
    {
        var look = _field.Look;
        _field.Add(new IcoPiece
        {
            Shape = IcoShape.Scale, Exit = IcoExit.Sink, Tone = bright ? IcoTone.BrightGround : IcoTone.Ground, Position = root - Vector3.up * .1f, Rotation = Quaternion.LookRotation(direction, Keel(direction)),
            Size = new Vector3(thick, thick * .36f, length + .1f), Age = look.sproutSeconds * .6f, Wait = wait, Grow = look.sproutSeconds,
            Hold = strong ? look.sproutHold : .05f, Leave = strong ? look.sinkSeconds : .12f, Overshoot = strong ? 2.6f : 1.5f
        });
    }

    private void Crack(IcoShape shape, Vector3 position, Quaternion rotation, Vector3 size, float grow, float hold, int group)
        => _field.Add(new IcoPiece { Shape = shape, Exit = IcoExit.Shrink, Group = group, Position = position + Vector3.up * .022f, Rotation = rotation, Size = size, Age = grow * .5f, Grow = grow, Hold = hold, Leave = .14f });
}
