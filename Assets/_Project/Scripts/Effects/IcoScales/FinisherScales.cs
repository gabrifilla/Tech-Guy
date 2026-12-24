using UnityEngine;

/// <summary>
/// The common language of every finisher: the scales of the previous blows run back to the arm (charge), one or two
/// frames of white line around what strikes and what is struck, a star in two stages, the scales of the arm thrown back and chips that fly away. It has to weigh with the camera still.
/// It is weight and not area: only <see cref="RingWave"/> touches the floor, for blows that really hit in a circle. Each strike keeps its own silhouette and its own clock; this decides no instant.
/// </summary>
public sealed class FinisherScales : IIcoScaleMotion
{
    private const int Sources = 8, Stream = 18;
    private readonly IcoScaleField _field;
    private readonly Vector3[] _sources = new Vector3[Sources];
    private int _known, _next;
    private float _contrast, _burst;
    private Vector3 _point;

    public FinisherScales(IcoScaleField field) => _field = field;
    public bool IsLive => _contrast > 0f;

    /// <summary>True only for the one or two frames of white line: whatever strikes keeps its colours and turns its outline white.</summary>
    public bool Contrast => _contrast > 0f;
    /// <summary>Flash of the blow that has just landed.</summary>
    public float ImpactFlash => Contrast ? IcoScaleField.WhiteLine : _field.Look.impactFlash;

    // ------------------------------------------------------------------ charge

    public void Forget() => _known = _next = 0;

    /// <summary>A previous blow landed here: its scales are the ones that come back for the last one.</summary>
    public void Remember(Vector3 point) { _sources[_next] = point; _next = (_next + 1) % Sources; _known = Mathf.Min(Sources, _known + 1); }

    /// <summary>Quick scales converge on <paramref name="to"/>. 0 nobody has left yet, 1 everything is in.</summary>
    public void DrawStream(Vector3 to, float progress, int count = Stream, float size = 1f)
    {
        if (progress <= 0f || progress >= 1f) return;
        Vector3 feet = _field.Feet, forward = _field.Forward;
        for (int i = 0; i < count; i++)
        {
            float leaves = .62f * i / count, t = (progress - leaves) / .38f;
            if (t <= 0f || t >= 1f) continue;
            float turn = i * 2.4f; var around = new Vector3(Mathf.Cos(turn), .35f + .3f * Mathf.Sin(i * 1.7f), Mathf.Sin(turn));
            Vector3 from = _known > 0 ? _sources[i % _known] + around * .35f : feet + forward * .4f + new Vector3(around.x * 1.7f, .1f, around.z * 1.7f);
            // They swing out before they rush in, so the arrival is the fast part.
            float way = t * t * t; Vector3 straight = to - from, side = Vector3.Cross(Vector3.up, straight);
            Vector3 bend = (side.sqrMagnitude > .01f ? side.normalized : Vector3.right) * ((i % 2 == 0 ? 1f : -1f) * .5f) + Vector3.up * .45f;
            Vector3 position = from + straight * way + bend * (4f * way * (1f - way)), travel = straight * (3f * t * t) + bend * (4f * (1f - 2f * way) * 3f * t * t) + around * .2f;
            float grown = Mathf.Min(1f, t * 5f) * size * (1f - .35f * way);
            _field.Draw(IcoShape.Scale, position, Quaternion.LookRotation(travel, _field.CameraNormal), new Vector3(.24f, .09f, .5f + .35f * t) * grown, i % 3 == 0 ? IcoTone.Bright : IcoTone.Main, .3f * t);
        }
    }

    /// <summary>Shake of something under strain, in metres: grows with the charge and stops in the silence.</summary>
    public Vector3 Tremble(float charge, float clock)
    {
        if (charge <= 0f || charge >= 1f) return Vector3.zero;
        float amount = _field.Look.chargeTremble * charge * charge;
        return new Vector3(Mathf.Sin(clock * 97f), Mathf.Sin(clock * 121f + 1f), Mathf.Sin(clock * 83f + 2f)) * amount;
    }

    /// <summary>The glow rises with the charge and is gone in the silence, so the blow is the next bright thing.</summary>
    public float Glow(float charge, float clock) => charge >= 1f ? 0f : _field.Look.chargeGlow * charge * charge * (.8f + .2f * Mathf.Sin(clock * 60f));

    // ------------------------------------------------------------------ impact

    /// <param name="power">1 for the skills; the Asura is above it.</param>
    /// <param name="behindPlayer">The shape that strikes is drawn behind the player: its stars too.</param>
    public void Strike(Vector3 point, Vector3 direction, bool hit, float power = 1f, int shards = 12, bool firstStar = true, bool behindPlayer = false)
    {
        var look = _field.Look;
        if (hit)
        {
            _point = point; _contrast = look.contrastSeconds; _burst = look.contrastBurst * power;
            float back = behindPlayer ? IcoScaleField.StarBehindPlayer : 0f;
            if (firstStar) _field.StarAt(point, look.finisherStar * .62f * power, back);
            // The hit-stop holds the first one; the second opens as soon as time runs again.
            _field.Add(StarPiece(point, look.finisherStar * power, .03f, back));
        }
        Recoil(direction, power);
        Shards(point, direction, hit ? shards : shards / 2, look.shardSpeed * Mathf.Sqrt(power), behindPlayer);
        _field.Kick(direction, look.finisherKick * power * (hit ? 1f : .4f), hit ? look.finisherZoom * power : 0f);
    }

    // The arm takes the blow too: its scales are thrown back and snap home.
    private void Recoil(Vector3 direction, float power)
    {
        Vector3 fist = _field.Fist; direction.y = 0f; Quaternion facing = Quaternion.LookRotation(direction.sqrMagnitude > .001f ? direction : _field.Forward);
        for (int i = 0; i < 7; i++)
        {
            float angle = (i + .5f) * Mathf.PI * 2f / 7f; Vector3 around = facing * new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f), way = (around - facing * Vector3.forward * .9f).normalized;
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = IcoExit.Return, Tone = i % 2 == 0 ? IcoTone.Bright : IcoTone.Main, Position = fist + around * .16f, Rotation = Quaternion.LookRotation(way, _field.CameraNormal),
                Size = new Vector3(.17f, .06f, .4f) * Mathf.Sqrt(power), Velocity = way * 5f, Age = .03f, Grow = .05f, Hold = .02f, Leave = .26f, Overshoot = 2.5f
            });
        }
    }

    private IcoPiece StarPiece(Vector3 position, float radius, float wait, float behind)
    {
        var view = _field.View; Quaternion rotation = view ? view.transform.rotation : Quaternion.LookRotation(-_field.CameraNormal);
        return new IcoPiece
        {
            Shape = IcoShape.Star, Exit = IcoExit.Shrink, Position = position + _field.CameraNormal * .95f, Rotation = rotation * Quaternion.Euler(0f, 0f, 24f + _field.Range(-8f, 8f)),
            Size = new Vector3(radius, radius, 1f), Wait = wait, Grow = .05f, Hold = .05f, Leave = .11f, Overshoot = 3f, Behind = behind
        };
    }

    public void Shards(Vector3 point, Vector3 direction, int count, float speed, bool behindPlayer = false)
    {
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        for (int i = 0; i < count; i++)
        {
            float across = count > 1 ? (i / (count - 1f) - .5f) * 2f : 0f;
            Vector3 way = (direction * _field.Range(.35f, 1f) + side * (across * 1.1f) + Vector3.up * _field.Range(.25f, .85f)).normalized; float length = _field.Range(.3f, .62f);
            _field.Add(new IcoPiece
            {
                Shape = IcoShape.Scale, Exit = IcoExit.Fall, Tone = i % 3 == 0 ? IcoTone.Bright : i % 3 == 1 ? IcoTone.Main : IcoTone.Deep, Position = point + way * .3f, Rotation = Quaternion.LookRotation(way, _field.CameraNormal),
                Size = new Vector3(length * .42f, length * .15f, length), Velocity = way * (speed * _field.Range(.7f, 1.15f)), Age = .03f, Grow = .04f, Leave = _field.Range(.38f, .52f), Overshoot = 1.5f, Behind = behindPlayer ? IcoScaleField.StarBehindPlayer : 0f
            });
        }
    }

    /// <summary>A crest of scales that runs out to the real <paramref name="radius"/> of a blow that hits all around.</summary>
    public void RingWave(Vector3 center, float start, float radius, float height, bool crack = true)
    {
        int rows = Mathf.Clamp(Mathf.RoundToInt((radius - start) / .62f), 2, 5);
        if (crack) _field.Add(new IcoPiece { Shape = IcoShape.CrackRing, Exit = IcoExit.Shrink, Position = center + Vector3.up * .024f, Rotation = Quaternion.identity, Size = new Vector3(radius, 1f, radius), Age = .02f, Grow = rows * _field.Look.waveDelay + .04f, Hold = .12f, Leave = .01f });
        for (int row = 0; row < rows; row++)
        {
            float far = row / (rows - 1f), tall = height * Mathf.Lerp(.6f, 1f, far), distance = Mathf.Lerp(start, radius - tall * .4f, far); int count = Mathf.Min(24, Mathf.RoundToInt(distance * 5.4f)); float turn = _field.Next();
            for (int i = 0; i < count; i++)
            {
                float angle = (i + turn) * Mathf.PI * 2f / count; var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Crest(center + outward * distance, Vector3.up + outward * .6f, tall * (i % 2 == 0 ? 1f : .72f), .34f, far > .9f, row);
            }
        }
    }

    private void Crest(Vector3 root, Vector3 direction, float length, float thick, bool bright, int row)
    {
        var look = _field.Look; Vector3 keel = _field.TowardsCamera; if (Mathf.Abs(Vector3.Dot(keel, direction.normalized)) > .95f) keel = Vector3.up;
        // Up and gone behind the next row: it reads as something that runs, not as a carpet.
        _field.Add(new IcoPiece
        {
            Shape = IcoShape.Scale, Exit = IcoExit.Sink, Tone = bright ? IcoTone.BrightGround : IcoTone.Ground, Position = root - Vector3.up * .08f, Rotation = Quaternion.LookRotation(direction, keel + Vector3.up * .15f),
            Size = new Vector3(thick, thick * .36f, length + .08f), Age = .04f, Wait = row * look.waveDelay, Grow = .06f, Hold = look.waveHold, Leave = look.waveSink, Overshoot = 2.4f
        });
    }

    public void Clear() { _contrast = 0f; Forget(); }

    public void Tick(float delta)
    {
        var view = _field.View; Quaternion rotation = view ? view.transform.rotation : Quaternion.LookRotation(-_field.CameraNormal);
        // Behind the fist and over the floor. Bodies in front of it stay whole.
        _field.Draw(IcoShape.Burst, _point + _field.CameraNormal * .12f, rotation, new Vector3(_burst, _burst, 1f), IcoTone.Main);
        // The only clock that ignores the hit-stop: these frames would otherwise stay on screen for as long as it lasts.
        _contrast -= Time.unscaledDeltaTime;
    }
}
