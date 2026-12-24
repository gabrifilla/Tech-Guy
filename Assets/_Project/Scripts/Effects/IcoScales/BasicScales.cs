using UnityEngine;

/// <summary>
/// Basic combo: each punch throws a fist of Ico, larger from one to the next. The first two are short and small; the third
/// is put together with their scales, rises with the uppercut and bursts over its real radius.
/// </summary>
public sealed class BasicScales : IIcoScaleMotion
{
    private struct Landed { public bool Live, Rising; public Vector3 Point; public Quaternion Rotation; public float Size, Age; }

    private const int MaximumLanded = 3;
    private readonly IcoScaleField _field;
    private readonly Landed[] _landed = new Landed[MaximumLanded];
    private readonly Vector3[] _spent = new Vector3[2];
    private int _spentCount, _nextLanded, _index, _side;
    private bool _flying;
    private float _elapsed, _contact, _range, _sinceLast;

    public BasicScales(IcoScaleField field) => _field = field;
    public bool IsLive { get { if (_flying) return true; for (int i = 0; i < MaximumLanded; i++) if (_landed[i].Live) return true; return false; } }

    /// <param name="index">0 jab, 1 cruzado, 2 uppercut.</param>
    /// <param name="contact">Seconds from now to the damage.</param>
    /// <param name="side">Hand that strikes: -1 left, 1 right.</param>
    public void Begin(int index, float contact, float range, int side)
    {
        // A combo that stopped for a while has no scales left to gather.
        if (index == 0 || _sinceLast > 1.2f) _spentCount = 0;
        _index = index; _contact = Mathf.Max(.02f, contact); _range = range; _side = side; _elapsed = 0f; _sinceLast = 0f; _flying = true;
    }

    /// <param name="radius">Real radius of the burst; 0 when this punch has none.</param>
    public void Impact(bool hit, Vector3 center, float radius)
    {
        if (!_flying) return;
        _flying = false; var look = _field.Look; Mark(1f, out Vector3 knuckles, out Quaternion rotation); bool last = _index >= 2;
        _landed[_nextLanded] = new Landed { Live = true, Rising = last, Point = knuckles, Rotation = rotation, Size = Size }; _nextLanded = (_nextLanded + 1) % MaximumLanded;
        if (!last)
        {
            _spent[_index % 2] = knuckles; _spentCount = Mathf.Min(2, _spentCount + 1);
            if (hit) _field.StarAt(knuckles, look.basicStar * (_index == 0 ? .8f : 1f));
            return;
        }
        _spentCount = 0;
        if (hit) { _field.StarAt(knuckles, look.basicFinalStar, IcoScaleField.StarBehindPlayer); _field.Finisher.Shards(knuckles, _field.Forward, 6, look.shardSpeed * .6f, true); _field.Kick(_field.Forward * .3f, look.basicKick); }
        if (radius <= 0f) return;
        center.y = _field.Feet.y;
        _field.Finisher.RingWave(center, radius * .5f, radius, look.basicWave);
    }

    public void Cancel()
    {
        _spentCount = 0;
        if (!_flying) return;
        _flying = false; float progress = Progress; if (progress <= .15f) return;
        Mark(progress, out Vector3 knuckles, out Quaternion rotation); IcoFist.Crumble(_field, knuckles, rotation, Size * .7f, .14f, true, 3, _index >= 2);
    }

    public void Clear() { _flying = false; _spentCount = 0; for (int i = 0; i < MaximumLanded; i++) _landed[i].Live = false; }

    public void Tick(float delta)
    {
        _elapsed += delta; _sinceLast += delta;
        if (_flying)
        {
            float progress = Mathf.Min(Progress, .97f);
            if (_index >= 2) TickLast(progress);
            else if (progress > 0f)
            {
                Mark(1f, out Vector3 knuckles, out Quaternion rotation);
                IcoFist.DrawFlight(_field, Shoulder, knuckles, rotation * Vector3.forward, progress, Size, false, Large);
            }
            // The attack ended without an impact and nobody said so.
            if (_elapsed > _contact + .25f) _flying = false;
        }
        for (int i = 0; i < MaximumLanded; i++)
        {
            ref var fist = ref _landed[i]; if (!fist.Live) continue;
            float hold = fist.Rising ? .09f : _field.Look.basicHold, before = fist.Age; fist.Age += delta;
            Vector3 point = fist.Point + (fist.Rising ? Vector3.up * (Mathf.Lerp(.55f, .2f, _field.FacingCamera) * Mathf.Clamp01(fist.Age / hold) * (2f - Mathf.Clamp01(fist.Age / hold))) : Vector3.zero);
            if (before < hold && fist.Age >= hold) IcoFist.Crumble(_field, point, fist.Rotation, fist.Size, fist.Rising ? .24f : .16f, !fist.Rising, fist.Rising ? 7 : 3, fist.Rising || fist.Size > LargeFist);
            float left = 1f - Mathf.Clamp01((fist.Age - hold) / .05f); if (left <= 0f) { fist.Live = false; continue; }
            IcoFist.Draw(_field, point, fist.Rotation, fist.Size * left, false, fist.Age < .03f ? _field.Look.impactFlash : 0f, 1f - .2f * Mathf.Exp(-fist.Age * 34f) * Mathf.Cos(fist.Age * 50f), IcoTone.Main, fist.Rising || fist.Size > LargeFist);
        }
    }

    // The first two are small enough beside Dante; a larger look puts them behind him like the third.
    private const float LargeFist = .66f;
    private bool Large => Size > LargeFist;
    private float Size => _index == 0 ? _field.Look.basicFist : _index == 1 ? _field.Look.basicCross : _field.Look.basicFinal;
    private float Flight => Mathf.Min(_contact, _index >= 2 ? _field.Look.basicFinalFlight : _field.Look.basicFlight);
    private float Progress => Mathf.Clamp01((_elapsed - (_contact - Flight)) / Flight);
    private Vector3 Shoulder { get { Vector3 forward = _field.Forward; return _field.Feet + Vector3.up * 1.25f + forward * .4f + Vector3.Cross(Vector3.up, forward) * (_side * .24f); } }

    // The rest of the scales of both punches meets low, beside Dante, and goes up as one fist.
    private void TickLast(float progress)
    {
        Mark(progress, out Vector3 knuckles, out Quaternion rotation);
        float load = Mathf.Clamp01(_elapsed / Mathf.Max(.01f, _contact - Flight * .5f));
        for (int i = 0; i < 6 && _spentCount > 0; i++)
        {
            float t = Mathf.Clamp01(load * 1.5f - i * .08f); if (t <= 0f || t >= 1f) continue;
            Vector3 from = _spent[i % _spentCount], way = knuckles - from; float gone = t * t;
            _field.Draw(IcoShape.Scale, from + way * gone + Vector3.up * (Mathf.Sin(t * Mathf.PI) * (i % 2 == 0 ? .3f : -.2f)), Quaternion.LookRotation(way + Vector3.up * .01f, _field.CameraNormal), new Vector3(.2f, .08f, .46f), i % 2 == 0 ? IcoTone.Bright : IcoTone.Main);
        }
        float grown = Mathf.Lerp(.25f, 1f, IcoScaleField.Pop(Mathf.Clamp01(load * 1.1f), 1.2f));
        IcoFist.Draw(_field, knuckles, rotation, Size * grown * Mathf.Lerp(.42f, 1f, progress), false, 0f, 1f + .22f * progress, IcoTone.Main, true);
    }

    private void Mark(float progress, out Vector3 knuckles, out Quaternion rotation)
    {
        Vector3 forward = _field.Forward, side = Vector3.Cross(Vector3.up, forward), feet = _field.Feet;
        if (_index < 2)
        {
            knuckles = feet + forward * (_range * .86f) + side * (_side * .2f) + Vector3.up * (_index == 0 ? 1.35f : 1.15f);
            rotation = IcoFist.Facing(_field, (forward - side * (_side * (_index == 0 ? .08f : .3f))).normalized);
            return;
        }
        // From beside the knee to the middle of the real area. Striking at the camera it stays low, or it would rise over Dante.
        float up = progress * progress, facing = _field.FacingCamera;
        knuckles = feet + forward * Mathf.Lerp(1.15f, 1.4f, up) + side * (_side * .3f * (1f - up)) - _field.TowardsCamera * (Mathf.Lerp(.75f, .2f, up) * (1f - facing)) + Vector3.up * Mathf.Lerp(.7f, Mathf.Lerp(1.75f, 1.3f, facing), up);
        rotation = IcoFist.Facing(_field, (forward * Mathf.Lerp(1f, .42f, up) + Vector3.up * Mathf.Lerp(.1f, 1f, up)).normalized);
    }
}
