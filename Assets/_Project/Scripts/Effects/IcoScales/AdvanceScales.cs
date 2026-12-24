using UnityEngine;

/// <summary>
/// Avanço (Q): a spearhead of scales closes in front of the fist, chips stay along the path really walked, a star marks
/// the contact. Cards: the chain keeps the path and ties a node of scales on each enemy; the electric trail hands the
/// chips over to <see cref="TrailScales"/>.
/// </summary>
public sealed class AdvanceScales : IIcoScaleMotion
{
    private struct Plate { public Vector3 Around; public float Ahead, Radius, Length, Width, Open; public IcoTone Tone; public int Crown; }

    private const int Plates = 20;
    private readonly IcoScaleField _field;
    private readonly Plate[] _plates = new Plate[Plates];
    private bool _lance, _strong, _trailing, _chain, _linked;
    private float _progress, _stretch, _stretchAge, _breakIn, _size = 1f;
    private int _trailGroup, _chainGroup, _chips;
    private float _planned, _walked, _step;
    private Vector3 _trailStart, _lastChip, _linkPoint;

    public AdvanceScales(IcoScaleField field)
    {
        _field = field;
        // Three crowns that close into a beak. Measures for a 1.4 m spearhead of radius 1.
        int index = 0;
        Crown(8, -.02f, 1f, .72f, .36f, -6f, IcoTone.Deep, 0); Crown(7, .28f, .75f, .70f, .32f, -13f, IcoTone.Main, 1); Crown(5, .60f, .42f, .80f, .27f, -10f, IcoTone.Bright, 2);
        void Crown(int count, float ahead, float radius, float length, float width, float open, IcoTone tone, int crown)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.PI * 2f * (i + .5f) / count;
                _plates[index++] = new Plate { Around = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f), Ahead = ahead / 1.4f, Radius = radius, Length = length / 1.4f, Width = width, Open = open, Tone = tone, Crown = crown };
            }
        }
    }

    public bool IsLive => _lance || _trailing;

    public void Begin(float distance, bool chain, bool continues)
    {
        if (_lance) Break(true);
        _lance = true; _strong = false; _size = 1f; _progress = 0f; _stretch = 0f; _stretchAge = 0f; _breakIn = float.MaxValue;
        _chain = chain;
        bool linked = chain && continues && _linked;
        if (linked) _field.HoldFor(_chainGroup, float.PositiveInfinity);
        else { ReleaseChain(); _chainGroup = chain ? _field.NewGroup() : 0; }
        _trailGroup = chain ? _chainGroup : _field.NewGroup();
        Vector3 feet = _field.Feet;
        _trailStart = linked ? _linkPoint : feet;
        _trailing = true; _lastChip = _trailStart; _chips = 0; _walked = 0f;
        _planned = Mathf.Max(.5f, distance + Flat(feet - _trailStart).magnitude);
        // A 7 m chained hop does not cost more chips than twice the native advance.
        _step = Mathf.Max(_field.Look.trailStep, _planned / 16f);
    }

    /// <summary>0 when the cast starts, 1 on the first contact.</summary>
    public void Follow(float progress) => _progress = progress;

    public void Impact(float range, float width, bool strong, bool hit, Vector3 point)
    {
        if (!_lance) return;
        Vector3 forward = _field.Forward, feet = _field.Feet, fist = _field.Fist;
        _progress = 1f; _stretchAge = 0f;
        // On contact the point touches the far side of the real damage box.
        float rest = _field.Look.lanceLength, reach = range - Vector3.Dot(fist - feet, forward) - _field.Look.lanceAhead;
        // The strong one is a larger spearhead, but never past the real reach.
        if (strong) _size = Mathf.Clamp(reach / rest, 1f, _field.Look.lanceFinal);
        _stretch = Mathf.Clamp(reach / (rest * _size), 1f, 2f) - 1f; point.y = fist.y;
        if (!strong) { if (hit) _field.StarAt(point, _field.Look.lightStar); return; }
        _strong = true; _breakIn = _field.Look.lanceFinalHold; _field.Finisher.Strike(point + forward * (.45f * _field.FacingCamera), forward, hit, behindPlayer: true);
        // Chips thrown to both sides of the box: its real width can be read on the impact.
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        for (int i = 0; i < 8; i++)
        {
            int sign = i % 2 == 0 ? -1 : 1; float along = Mathf.Lerp(.45f, .92f, (i / 2) / 3f), length = width * _field.Range(.3f, .38f);
            Vector3 direction = (side * sign + forward * .35f + Vector3.up * _field.Range(-.15f, .3f)).normalized;
            Vector3 root = feet + forward * (range * along) + side * (sign * (width * .5f - length * .9f)) + Vector3.up * (fist.y - feet.y + _field.Range(-.25f, .2f));
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = IcoExit.Fall, Tone = i % 3 == 0 ? IcoTone.Bright : IcoTone.Main, Position = root, Rotation = Quaternion.LookRotation(direction, _field.CameraNormal),
                Size = new Vector3(.22f, .08f, length), Velocity = direction * 1.4f, Age = .03f, Grow = .06f, Hold = .06f, Leave = .26f, Overshoot = 2.5f, Behind = IcoScaleField.StarBehindPlayer
            });
        }
    }

    /// <summary>Avanço em Cadeia: carries the path on to the struck enemy and ties a node of scales around it.</summary>
    public void Link(Vector3 enemy)
    {
        if (!_chain || !_trailing) return;
        LayChips(enemy);
        _linkPoint = Flat(enemy) + Vector3.up * _trailStart.y; _linked = true;
        Ribbon(_linkPoint); _trailing = false;
        Vector3 middle = _linkPoint + Vector3.up * Height;
        for (int i = 0; i < 5; i++)
        {
            float angle = (i + .28f) * Mathf.PI * 2f / 5f; var direction = new Vector3(Mathf.Cos(angle), .22f, Mathf.Sin(angle)).normalized;
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = IcoExit.Fall, Tone = i % 2 == 0 ? IcoTone.Main : IcoTone.Bright, Group = _chainGroup, Position = middle + direction * .38f, Rotation = Quaternion.LookRotation(direction, Keel),
                Size = new Vector3(.27f, .1f, .52f), Velocity = direction * 1.2f, Age = .03f, Grow = .1f, Hold = float.PositiveInfinity, Leave = .4f, Overshoot = 3f
            });
        }
    }

    /// <param name="finished">False when the cast was cancelled before its strong impact.</param>
    /// <param name="chainSeconds">How long the chain can still be continued.</param>
    /// <param name="keepTrail">The electric trail takes over: the chips drop onto it instead of flying back.</param>
    public void End(bool finished, float chainSeconds, bool keepTrail)
    {
        if (_lance) Break(!finished);
        if (_trailing) { LayChips(_field.Feet); Ribbon(_field.Feet); _trailing = false; if (!_chain) ReleaseTrail(finished ? _field.Look.trailReturn : .22f, keepTrail); }
        if (_chain) { _field.HoldFor(_chainGroup, chainSeconds, .1f); if (chainSeconds <= 0f || !finished) _linked = false; }
    }

    public void ReleaseChain()
    {
        if (_chainGroup != 0) _field.HoldFor(_chainGroup, 0f, .1f);
        _chainGroup = 0; _linked = false;
    }

    public void Clear() { _lance = _trailing = _linked = _strong = false; _size = 1f; _chainGroup = _trailGroup = 0; _breakIn = float.MaxValue; }

    public void Tick(float delta)
    {
        if (_trailing)
        {
            LayChips(_field.Feet);
            DrawRibbon(_field.Feet);
        }
        if (!_lance) return;
        _stretchAge += delta;
        Vector3 forward = _field.Forward, fist = _field.Fist; Quaternion facing = Quaternion.LookRotation(forward);
        // Contact: over the mark and back, thinner while longer.
        float swing = _stretch * Mathf.Exp(-_stretchAge * 16f) * Mathf.Cos(_stretchAge * 26f), long_ = Mathf.Max(.55f, 1f + swing), thin = 1f / Mathf.Sqrt(long_);
        float wide = _strong ? _field.Look.lanceFinalWidth : 1f, length = _field.Look.lanceLength * long_ * _size, radius = _field.Look.lanceRadius * thin * wide;
        float behind = _strong ? IcoScaleField.BehindPlayer : 0f;
        for (int i = 0; i < Plates; i++)
        {
            ref readonly var plate = ref _plates[i];
            float closed = Closed(plate.Crown); if (closed <= 0f) continue;
            Pose(in plate, facing, fist, length, radius, closed, out Vector3 position, out Quaternion rotation, out Vector3 size);
            size.x *= thin * wide; size.y *= thin * wide;
            _field.Draw(IcoShape.Scale, position, rotation, size, plate.Tone, !_strong ? 0f : _field.Finisher.Contrast ? IcoScaleField.WhiteLine : _stretchAge < .03f ? _field.Look.impactFlash : 0f, behind);
        }
        if (_strong && (_breakIn -= delta) <= 0f) Break(false);
    }

    private float Closed(int crown) => IcoScaleField.Pop(Mathf.InverseLerp(.18f * crown, .64f + .18f * crown, _progress), 2.2f);

    // The large spearhead struck at the camera opens from the fist on and not around the body; its point stays on the real reach.
    private float Ahead => _strong ? .5f * _field.FacingCamera : 0f;

    private void Pose(in Plate plate, Quaternion facing, Vector3 fist, float length, float radius, float closed, out Vector3 position, out Quaternion rotation, out Vector3 size)
    {
        Vector3 around = facing * plate.Around, forward = facing * Vector3.forward;
        float ahead = Ahead; length = Mathf.Max(length * .6f, length - ahead); if (plate.Crown == 0) radius *= 1f - .5f * ahead;
        // They come off the forearm, wide, and close forward.
        float early = 1f - Mathf.Min(1f, closed), angle = (plate.Open + 55f * early) * Mathf.Deg2Rad;
        position = fist + forward * (_field.Look.lanceAhead + ahead + plate.Ahead * length - .55f * early) + around * (radius * plate.Radius * (1f + .8f * early));
        rotation = Quaternion.LookRotation(forward * Mathf.Cos(angle) + around * Mathf.Sin(angle), around);
        size = new Vector3(plate.Width, .11f, plate.Length * length * closed);
    }

    private void Break(bool cancelled)
    {
        _lance = false; float wide = _strong ? _field.Look.lanceFinalWidth : 1f;
        Vector3 forward = _field.Forward, fist = _field.Fist; Quaternion facing = Quaternion.LookRotation(forward);
        float behind = _strong ? IcoScaleField.BehindPlayer : 0f;
        for (int i = 0; i < Plates; i++)
        {
            ref readonly var plate = ref _plates[i];
            float closed = Closed(plate.Crown); if (closed <= .05f) continue;
            Pose(in plate, facing, fist, _field.Look.lanceLength * _size, _field.Look.lanceRadius * wide, closed, out Vector3 position, out Quaternion rotation, out Vector3 size); size.x *= wide; size.y *= wide;
            bool thrown = !cancelled && plate.Crown == 2; Vector3 around = facing * plate.Around;
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = thrown ? IcoExit.Fall : IcoExit.Return, Tone = plate.Tone, Position = position, Rotation = rotation, Size = size,
                Velocity = around * (thrown ? 2.6f : 2f) + forward * (thrown ? 1.6f : .4f), Age = .01f, Hold = cancelled ? 0f : .012f * i % .07f, Leave = cancelled ? .16f : thrown ? .3f : .34f, Behind = behind
            });
        }
        // The chips leave with the strong blow and not with the end of the recovery.
        if (_trailing && !_chain && !cancelled && _strong && !KeepsTrail) { Ribbon(_field.Feet); _trailing = false; ReleaseTrail(_field.Look.trailReturn, false); }
    }

    /// <summary>Set by the cast when the electric trail will take the chips over at its end.</summary>
    public bool KeepsTrail { get; set; }

    private Vector3 Keel => (Vector3.up + _field.TowardsCamera * .6f).normalized;
    private const float Height = 1f;
    private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);

    private void LayChips(Vector3 to)
    {
        for (int guard = 0; guard < 40; guard++)
        {
            Vector3 way = Flat(to - _lastChip); float left = way.magnitude;
            if (left < _step) return;
            Vector3 direction = way / left; _lastChip += direction * _step; _walked += _step;
            float grown = Mathf.Clamp01(_walked / _planned), scale = .4f + .7f * grown; int sign = _chips % 2 == 0 ? -1 : 1;
            float aside = sign * (.1f + .17f * grown) * _field.Range(.55f, 1.35f); Vector3 side = Vector3.Cross(Vector3.up, direction);
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = _chain || KeepsTrail || _chips % 3 == 2 ? IcoExit.Fall : IcoExit.Return, Tone = _chips % 3 == 0 ? IcoTone.Bright : IcoTone.Main, Group = _trailGroup,
                Position = _lastChip + side * (aside * .7f) + Vector3.up * (Height + aside * .9f), Rotation = Quaternion.LookRotation(direction + side * (aside * .25f) + Vector3.up * (aside * .3f), Keel),
                Size = new Vector3(.4f * scale, .14f * scale, .78f * scale * _field.Range(.85f, 1.25f)), Velocity = side * (sign * 1.6f) + Vector3.up * 1.1f,
                Grow = .07f, Hold = float.PositiveInfinity, Leave = .3f, Overshoot = 2f
            });
            _chips++;
        }
    }

    private void ReleaseTrail(float within, bool drop) { _field.HoldFor(_trailGroup, 0f, drop ? .05f : Mathf.Max(0f, within - .3f)); _trailGroup = 0; }

    private bool RibbonPose(Vector3 to, out Vector3 from, out Quaternion rotation, out Vector3 size)
    {
        from = _trailStart + Vector3.up * Height; Vector3 way = Flat(to - _trailStart); float length = way.magnitude;
        rotation = Quaternion.identity; size = new Vector3(.09f, 1f, length);
        if (length < .2f) return false;
        rotation = Quaternion.LookRotation(way, _field.CameraNormal);
        return true;
    }

    private void DrawRibbon(Vector3 to) { if (RibbonPose(to, out var from, out var rotation, out var size)) _field.Draw(IcoShape.Streak, from, rotation, size, IcoTone.Main); }

    private void Ribbon(Vector3 to)
    {
        if (!RibbonPose(to, out var from, out var rotation, out var size)) return;
        _field.Add(new IcoPiece { Shape = IcoShape.Streak, Exit = IcoExit.Shrink, Group = _trailGroup, Position = from, Rotation = rotation, Size = size, Hold = float.PositiveInfinity, Leave = .16f });
    }
}
