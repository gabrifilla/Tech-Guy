using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Silhouette of a room. <see cref="Round"/> is only used by the start and the boss.</summary>
public enum RoomFamily
{
    Round, Rectangle, LShape,
    Reactor, Crescent, Hourglass, Fan, Clover, Islands, Diamond, Crater,
    BentStreet, Corner, Plaza, Roundabout, Crossing, Avenue
}

/// <summary>Families one universe may draw. The id also separates each universe's memory of past runs.</summary>
public sealed class RoomFamilySet
{
    public string UniverseId { get; }
    public IReadOnlyList<RoomFamily> Families { get; }
    public RoomFamilySet(string universeId, params RoomFamily[] families) { UniverseId = universeId; Families = Array.AsReadOnly(families); }

    public static readonly RoomFamilySet Universe1 = new RoomFamilySet(MetaProgressStore.Universe1,
        RoomFamily.Reactor, RoomFamily.Crescent, RoomFamily.Hourglass, RoomFamily.Fan, RoomFamily.Clover, RoomFamily.Islands,
        RoomFamily.Diamond, RoomFamily.Crater, RoomFamily.Rectangle, RoomFamily.LShape);
    /// <summary>The noir. Its avenue is the only room where a tram runs (<see cref="RoomShape.Street"/>).</summary>
    public static readonly RoomFamilySet Noir = new RoomFamilySet("universe-noir",
        RoomFamily.BentStreet, RoomFamily.Corner, RoomFamily.Plaza, RoomFamily.Roundabout, RoomFamily.Crossing, RoomFamily.Avenue,
        RoomFamily.Rectangle, RoomFamily.LShape);

    public static bool IsSquare(RoomFamily family) => family == RoomFamily.Rectangle || family == RoomFamily.LShape;
}

/// <summary>
/// Bare contour of a room before its doors: outer loop counter-clockwise, holes clockwise (the floor is always on the left),
/// in metres around the centre of its floor area. Drawn from a family with random proportions, any angle and mirroring.
/// </summary>
internal sealed class RoomOutline
{
    public const float DoorHalf = RoomShape.DoorWidth * .5f, NeckMargin = .6f, MaxNeck = 5f;
    private const float Band = DoorHalf + .8f;

    public readonly struct Neck
    {
        public readonly Vector2 Direction, Right, RightEnd, LeftEnd, Left; public readonly float Reach; public readonly int RightEdge, LeftEdge;
        public Neck(Vector2 direction, float reach, Vector2 right, Vector2 left, int rightEdge, int leftEdge)
        {
            Direction = direction; Reach = reach; Right = right; Left = left; RightEdge = rightEdge; LeftEdge = leftEdge;
            var n = new Vector2(-direction.y, direction.x); RightEnd = direction * reach - n * DoorHalf; LeftEnd = direction * reach + n * DoorHalf;
        }
    }

    public RoomFamily Family { get; }
    public Vector2[] Outer { get; }
    public IReadOnlyList<Vector2[]> Holes { get; }
    public float Radius { get; }
    /// <summary>Middle of both ends of the straight street that crosses the room from wall to wall; null in the other families.</summary>
    public Vector2[] Street { get; }
    public const float StreetWidth = 11f, StreetDoorMargin = 1f;

    public RoomOutline(RoomFamily family, Vector2[] outer, IReadOnlyList<Vector2[]> holes, Vector2[] street = null)
    {
        Family = family; Outer = outer; Holes = holes; Street = street;
        foreach (var p in outer) Radius = Mathf.Max(Radius, p.magnitude);
    }

    /// <summary>The same room turned around its centre.</summary>
    public RoomOutline Turned(float degrees)
    {
        var holes = new List<Vector2[]>(); foreach (var hole in Holes) holes.Add(Array.ConvertAll(hole, p => RoomShape.Rotate(p, degrees)));
        return new RoomOutline(Family, Array.ConvertAll(Outer, p => RoomShape.Rotate(p, degrees)), holes, Street == null ? null : Array.ConvertAll(Street, p => RoomShape.Rotate(p, degrees))) { _doors = Doors, _turned = _turned + degrees };
    }

    // Where a clean door fits, every few degrees, measured once and shared by the turned copies: laying a map asks this thousands of times.
    private const int DoorSteps = 180;
    private bool[] _doors; private float _turned;
    private bool[] Doors
    {
        get
        {
            if (_doors != null) return _doors;
            _doors = new bool[DoorSteps];
            for (int i = 0; i < DoorSteps; i++)
            { float a = 2f * Mathf.PI * i / DoorSteps; _doors[i] = TryNeck(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0f, out var neck) && IsCleanDoor(neck); }
            return _doors;
        }
    }
    /// <summary>Quick answer, to the nearest step, for this outline turned by <paramref name="extra"/> degrees.</summary>
    public bool MayHaveDoor(Vector2 direction, float extra = 0f)
    {
        var doors = Doors; float a = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + _turned + extra; // Rotate turns clockwise on (x, y)
        return doors[Mathf.RoundToInt(Mathf.Repeat(a, 360f) * DoorSteps / 360f) % DoorSteps];
    }

    public float FloorArea { get { float area = SignedArea(Outer); foreach (var hole in Holes) area += SignedArea(hole); return area; } }

    // ---------------------------------------------------------------- drawing
    public static RoomOutline Draw(RoomFamily family, SeededRng rng)
    {
        // Simplifying a sharp tip (the crescent has two) can make its sides cross: such a contour has no valid floor, so draw another.
        List<Vector2[]> loops = Loops(family, rng);
        for (int i = 0; i < 50 && !loops.TrueForAll(IsSimple); i++) loops = Loops(family, rng);
        float angle = U(rng, 0f, 360f) * Mathf.Deg2Rad; bool mirror = rng.Roll(.5);
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle); Vector2[] street = null;
        if (family == RoomFamily.Avenue) loops.Add(street = new[] { new Vector2(-20f, -.5f), new Vector2(20f, -.5f) }); // turned with the walls below
        for (int i = 0; i < loops.Count; i++)
        {
            var loop = loops[i];
            for (int j = 0; j < loop.Length; j++)
            { var p = loop[j]; if (mirror) p.x = -p.x; loop[j] = new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos); }
        }
        if (street != null) loops.RemoveAt(loops.Count - 1);
        return Centered(family, loops, street);
    }

    public static RoomOutline Circle(float radius, int sides = 24)
    { return Centered(RoomFamily.Round, new List<Vector2[]> { Ngon(sides, radius, Mathf.PI / sides) }); }

    private static RoomOutline Centered(RoomFamily family, List<Vector2[]> loops, Vector2[] street = null)
    {
        // The first loop is the outer one. Normalise the winding, then move the origin to the centroid of the floor.
        float total = 0f; Vector2 centroid = Vector2.zero;
        for (int i = 0; i < loops.Count; i++)
        {
            if (SignedArea(loops[i]) > 0f != (i == 0)) Array.Reverse(loops[i]);
            var loop = loops[i];
            for (int a = loop.Length - 1, b = 0; b < loop.Length; a = b++)
            { float cross = loop[a].x * loop[b].y - loop[b].x * loop[a].y; total += cross; centroid += (loop[a] + loop[b]) * cross; }
        }
        centroid /= 3f * total;
        foreach (var loop in loops) for (int i = 0; i < loop.Length; i++) loop[i] -= centroid;
        if (street != null) for (int i = 0; i < street.Length; i++) street[i] -= centroid;
        return new RoomOutline(family, loops[0], loops.GetRange(1, loops.Count - 1), street);
    }

    private static List<Vector2[]> Loops(RoomFamily family, SeededRng rng)
    {
        float R(float a, float b) => U(rng, a, b);
        List<Vector2[]> One(params Vector2[] points) => new List<Vector2[]> { points };
        switch (family)
        {
            case RoomFamily.Rectangle:
            {
                float x = R(12.5f, 15.5f), y = R(9.5f, 12f);
                return One(new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, y), new Vector2(-x, y));
            }
            case RoomFamily.LShape:
            {
                float x = R(14f, 15.5f), y = R(13f, 14.5f), cx = x - R(13f, 15f), cy = y - R(11f, 13f);
                return One(new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, cy), new Vector2(cx, cy), new Vector2(cx, y), new Vector2(-x, y));
            }
            case RoomFamily.Reactor: return Trace(Cut(Disc(0, 0, R(13f, 14.5f)), Disc(R(-2, 2), R(-2, 2), R(3, 4))));
            case RoomFamily.Crescent: return Trace(Cut(Disc(0, 0, R(16f, 17.2f)), Disc(0, R(9, 11), R(9, 10.5f))));
            case RoomFamily.Hourglass:
            {
                float w = R(5f, 6.5f), l = R(15f, 17f), x = R(11f, 13f);
                return One(new Vector2(-x, -l), new Vector2(x, -l), new Vector2(x, -l + 5), new Vector2(w, 0), new Vector2(x, l - 5),
                    new Vector2(x, l), new Vector2(-x, l), new Vector2(-x, l - 5), new Vector2(-w, 0), new Vector2(-x, -l + 5));
            }
            case RoomFamily.Fan:
            {
                float a = R(.95f, 1.15f) * .85f, q = R(24f, 26f);
                var points = new List<Vector2> { new Vector2(-5, -11), new Vector2(5, -11) };
                for (int i = 0; i <= 9; i++) { float t = a * (1 - 2f * i / 9f); points.Add(new Vector2(q * Mathf.Sin(t), -14 + q * Mathf.Cos(t))); }
                return One(points.ToArray());
            }
            case RoomFamily.Clover:
            {
                float d = R(8f, 9.5f), q = R(7.5f, 8.5f), turn = R(-.2f, .2f); var c = Ngon(3, d, turn);
                return Trace(Join(Disc(c[0].x, c[0].y, q), Disc(c[1].x, c[1].y, q), Disc(c[2].x, c[2].y, q), Disc(0, 0, 6.5f)));
            }
            case RoomFamily.Islands:
            {
                float d = R(10.5f, 12f), y = R(6.4f, 7f);
                return Trace(Join(Disc(-d, 0, R(8.5f, 10f)), Disc(d, 0, R(8.5f, 10f)), Capsule(-d, y, d, y, 2.7f), Capsule(-d, -y, d, -y, 2.7f)));
            }
            case RoomFamily.Diamond:
            {
                var v = Ngon(6, R(13.5f, 14.7f), 0f, R(1.15f, 1.3f)); v[1] = new Vector2(v[1].x * .6f, v[1].y * 1.05f);
                return new List<Vector2[]> { v };
            }
            case RoomFamily.Crater:
            {
                float q = R(14f, 15.5f), t = R(0f, 2f * Mathf.PI);
                return Trace(Cut(Polygon(Ngon(8, q, Mathf.PI / 8f)), Disc(q * Mathf.Cos(t), q * Mathf.Sin(t), R(5f, 6.5f))));
            }
            case RoomFamily.BentStreet:
            {
                float b = R(7f, 9f);
                return Trace(Join(Capsule(-13, -b, 0, -b + 2, 5.5f), Capsule(0, -b + 2, 0, b - 2, 5.8f), Capsule(0, b - 2, 13, b, 5.5f)));
            }
            case RoomFamily.Corner: { float a = R(15f, 17f), b = R(8f, 10f); return Trace(Join(Capsule(-a, -b, 0, b, 6f), Capsule(0, b, a, -b, 6f))); }
            case RoomFamily.Plaza:
            {
                var v = Ngon(3, R(19.7f, 21.5f), Mathf.PI * .5f); var points = new List<Vector2>();
                for (int i = 0; i < 3; i++) { points.Add(Vector2.Lerp(v[i], v[(i + 2) % 3], .18f)); points.Add(Vector2.Lerp(v[i], v[(i + 1) % 3], .18f)); }
                return new List<Vector2[]> { points.ToArray() };
            }
            case RoomFamily.Roundabout:
            {
                float q = R(13f, 14f), t = R(0f, .5f); var arms = Ngon(3, 17f, t);
                return Trace(Cut(Join(Disc(0, 0, q), Capsule(0, 0, arms[0].x, arms[0].y, 3.5f), Capsule(0, 0, arms[1].x, arms[1].y, 3.5f), Capsule(0, 0, arms[2].x, arms[2].y, 3.5f)), Disc(0, 0, R(3f, 4f))));
            }
            case RoomFamily.Crossing:
            {
                float a = R(.45f, .7f), l = R(12f, 13.5f), x = l * Mathf.Cos(a), y = l * Mathf.Sin(a);
                return Trace(Join(Capsule(-x, -y, x, y, 5.6f), Capsule(-x, y, x, -y, 5.6f)));
            }
            case RoomFamily.Avenue:
                return Trace(Join(Polygon(new Vector2(-20, -6), new Vector2(20, -6), new Vector2(20, 5), new Vector2(-20, 5)),
                    Disc(R(-6f, 6f), R(5f, 7f), R(7.5f, 9f)), Disc(R(-8f, 8f), -7f, R(5f, 6f))));
            default: throw new ArgumentOutOfRangeException(nameof(family), family, "This family has no drawn outline.");
        }
    }

    private static float U(SeededRng rng, float a, float b) => a + rng.NextFloat() * (b - a);
    private static Vector2[] Ngon(int sides, float radius, float phase, float stretch = 1f)
    {
        var points = new Vector2[sides];
        for (int i = 0; i < sides; i++) { float t = phase + 2f * Mathf.PI * i / sides; points[i] = new Vector2(stretch * radius * Mathf.Cos(t), radius * Mathf.Sin(t)); }
        return points;
    }

    // ---------------------------------------------------------------- signed distance fields (negative inside)
    private static Func<Vector2, float> Disc(float x, float y, float r) => p => Mathf.Sqrt((p.x - x) * (p.x - x) + (p.y - y) * (p.y - y)) - r;
    private static Func<Vector2, float> Capsule(float ax, float ay, float bx, float by, float r)
    { Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by); return p => SegmentDistance(p, a, b) - r; }
    private static Func<Vector2, float> Polygon(params Vector2[] v) => p => -SignedDistance(p, v);
    private static Func<Vector2, float> Join(params Func<Vector2, float>[] parts) => p => { float d = float.PositiveInfinity; foreach (var f in parts) d = Mathf.Min(d, f(p)); return d; };
    private static Func<Vector2, float> Cut(Func<Vector2, float> body, Func<Vector2, float> hole) => p => Mathf.Max(body(p), -hole(p));

    /// <summary>Contour of a field by marching triangles, simplified. The largest loop comes first.</summary>
    private static List<Vector2[]> Trace(Func<Vector2, float> field)
    {
        const float half = 26f, step = .5f; const int n = (int)(2 * half / step);
        var v = new float[n + 1, n + 1];
        for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++) v[i, j] = field(new Vector2(-half + i * step, -half + j * step));
        var points = new Dictionary<long, Vector2>(); var next = new Dictionary<long, long>(); var starts = new List<long>();
        long Cross(int a, int b)
        {
            long key = (long)Math.Min(a, b) * 1000003L + Math.Max(a, b);
            if (!points.ContainsKey(key))
            {
                int ai = a / (n + 1), aj = a % (n + 1), bi = b / (n + 1), bj = b % (n + 1); float va = v[ai, aj], vb = v[bi, bj], t = va / (va - vb);
                points[key] = new Vector2(-half + (ai + t * (bi - ai)) * step, -half + (aj + t * (bj - aj)) * step);
            }
            return key;
        }
        var tri = new int[3];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) for (int side = 0; side < 2; side++)
        {
            tri[0] = i * (n + 1) + j; tri[1] = side == 0 ? (i + 1) * (n + 1) + j : (i + 1) * (n + 1) + j + 1; tri[2] = side == 0 ? (i + 1) * (n + 1) + j + 1 : i * (n + 1) + j + 1;
            bool In(int k) => v[tri[k] / (n + 1), tri[k] % (n + 1)] < 0f;
            bool a = In(0), b = In(1), c = In(2);
            if (a == b && b == c) continue;
            int odd = a != b && a != c ? 0 : b != a && b != c ? 1 : 2;
            long p = Cross(tri[odd], tri[(odd + 1) % 3]), q = Cross(tri[odd], tri[(odd + 2) % 3]);
            if (!In(odd)) (p, q) = (q, p);
            next[p] = q; starts.Add(p);
        }
        var loops = new List<Vector2[]>();
        foreach (long start in starts)
        {
            if (!next.ContainsKey(start)) continue;
            var loop = new List<Vector2>(); long current = start;
            while (next.TryGetValue(current, out long following)) { loop.Add(points[current]); next.Remove(current); current = following; }
            if (loop.Count > 5 && Mathf.Abs(SignedArea(loop)) > 2f) loops.Add(Simplify(loop, .22f));
        }
        loops.Sort((x, y) => Mathf.Abs(SignedArea(y)).CompareTo(Mathf.Abs(SignedArea(x))));
        return loops;
    }

    /// <summary>Ramer–Douglas–Peucker on a closed loop, cut at its first point and the one farthest from it.</summary>
    private static Vector2[] Simplify(List<Vector2> loop, float tolerance)
    {
        int far = 0;
        for (int i = 1; i < loop.Count; i++) if ((loop[i] - loop[0]).sqrMagnitude > (loop[far] - loop[0]).sqrMagnitude) far = i;
        var result = new List<Vector2>(); loop.Add(loop[0]);
        Go(0, far); Go(far, loop.Count - 1);
        return result.ToArray();
        void Go(int a, int b) // adds a and what stays between a and b, never b
        {
            int worst = -1; float distance = tolerance;
            for (int i = a + 1; i < b; i++) { float d = SegmentDistance(loop[i], loop[a], loop[b]); if (d > distance) { distance = d; worst = i; } }
            if (worst < 0) { result.Add(loop[a]); return; }
            Go(a, worst); Go(worst, b);
        }
    }

    // ---------------------------------------------------------------- doors
    /// <summary>
    /// A door towards <paramref name="direction"/> on the ray from the origin: a straight neck as wide as the corridor, welded to the
    /// outermost wall on that side. Refused when the wall there is too slanted, or leads into a spot too narrow to walk through.
    /// </summary>
    public bool TryNeck(Vector2 direction, float reserve, out Neck neck)
    {
        neck = default; int count = Outer.Length; var n = new Vector2(-direction.y, direction.x);
        float top = float.NegativeInfinity, right = float.NegativeInfinity, left = float.NegativeInfinity; int rightEdge = -1, leftEdge = -1;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = Outer[i], b = Outer[(i + 1) % count]; float ao = Vector2.Dot(a, n), at = Vector2.Dot(a, direction), bo = Vector2.Dot(b, n), bt = Vector2.Dot(b, direction);
            if (Mathf.Max(ao, bo) >= -Band && Mathf.Min(ao, bo) <= Band)
            {
                float At(float offset) => Mathf.Abs(bo - ao) < 1e-5f ? Mathf.Max(at, bt) : Mathf.LerpUnclamped(at, bt, (offset - ao) / (bo - ao));
                top = Mathf.Max(top, At(Mathf.Clamp(ao, -Band, Band)), At(Mathf.Clamp(bo, -Band, Band)));
            }
            Crossing(-DoorHalf, ref right, ref rightEdge); Crossing(DoorHalf, ref left, ref leftEdge);
            void Crossing(float offset, ref float best, ref int edge)
            {
                if (ao > offset == bo > offset) return;
                float t = Mathf.Lerp(at, bt, (offset - ao) / (bo - ao)); if (t > best) { best = t; edge = i; }
            }
        }
        if (rightEdge < 0 || leftEdge < 0) return false;
        float reach = Mathf.Max(top + NeckMargin, reserve), foot = Mathf.Min(right, left);
        if (foot <= 0f || reserve <= 0f && reach - foot > MaxNeck) return false;
        for (int i = (rightEdge + 1) % count, steps = (leftEdge - rightEdge + count) % count; steps > 0; steps--, i = (i + 1) % count)
            if (Mathf.Abs(Vector2.Dot(Outer[i], n)) > DoorHalf + .01f) return false;
        if (EdgeDistance(direction * (foot - 2f)) < 1.95f) return false;
        neck = new Neck(direction, reach, direction * right - n * DoorHalf, direction * left + n * DoorHalf, rightEdge, leftEdge);
        return true;
    }

    /// <summary>
    /// True when the wall runs on plainly at both sides of the door: no corner beside the opening and no wall leaning along the neck,
    /// which would leave a thin tip of floor or of void next to it.
    /// </summary>
    public bool IsCleanDoor(in Neck neck)
    {
        int count = Outer.Length; var n = new Vector2(-neck.Direction.y, neck.Direction.x);
        float foot = Mathf.Min(Vector2.Dot(neck.Right, neck.Direction), Vector2.Dot(neck.Left, neck.Direction));
        for (int i = 0; i < count; i++)
        {
            Vector2 at = Outer[i], before = at - Outer[(i + count - 1) % count], after = Outer[(i + 1) % count] - at;
            float turn = Mathf.Abs(Vector2.SignedAngle(before, after)), margin = turn < 40f ? 0f : turn < 75f ? GentleCorner : SharpCorner; if (margin <= 0f) continue;
            float aside = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(at, n)) - DoorHalf), behind = Mathf.Max(0f, foot - Vector2.Dot(at, neck.Direction));
            if (aside * aside + behind * behind < margin * margin) return false;
        }
        if (Street != null)
        {
            // Never at the ends of the street: that is where the tram comes out of the wall.
            Vector2 middle = (Street[0] + Street[1]) * .5f, along = (Street[1] - Street[0]).normalized; float free = (Street[1] - Street[0]).magnitude * .5f - StreetDoorMargin;
            foreach (var p in new[] { neck.Right, neck.Left, neck.RightEnd, neck.LeftEnd }) if (Mathf.Abs(Vector2.Dot(p - middle, along)) > free) return false;
        }
        return Runs(neck.Right, neck.RightEdge, -1, neck.Direction) && Runs(neck.Left, (neck.LeftEdge + 1) % count, 1, neck.Direction);

        // The wall leaving the door, at its first stretch and seen over a few metres.
        bool Runs(Vector2 from, int next, int step, Vector2 direction)
        {
            Vector2 at = from; float left = WallAside; bool first = true;
            for (int guard = 0; guard < count; guard++, next = (next + step + count) % count)
            {
                Vector2 side = Outer[next] - at; float length = side.magnitude; if (length < .05f) continue;
                if (first && Vector2.Dot(side / length, direction) > FirstLean) return false; first = false;
                if (length >= left) { at += side * (left / length); break; }
                left -= length; at = Outer[next];
            }
            return Vector2.Dot((at - from).normalized, direction) <= WallLean;
        }
    }
    private const float GentleCorner = 1f, SharpCorner = 2.5f, WallAside = 2.5f, WallLean = .57f, FirstLean = .68f;

    public RoomOutline With(in Neck neck)
    {
        int count = Outer.Length; var points = new List<Vector2>();
        for (int i = (neck.LeftEdge + 1) % count, steps = (neck.RightEdge - neck.LeftEdge - 1 + count) % count + 1; steps > 0; steps--, i = (i + 1) % count) points.Add(Outer[i]);
        points.Add(neck.Right); points.Add(neck.RightEnd); points.Add(neck.LeftEnd); points.Add(neck.Left);
        for (int i = points.Count - 1; i >= 0 && points.Count > 3; i--)
            if ((points[i] - points[(i + 1) % points.Count]).sqrMagnitude < .0004f) points.RemoveAt(i);
        return new RoomOutline(Family, points.ToArray(), Holes, Street);
    }

    // ---------------------------------------------------------------- measures
    /// <summary>Distance to the nearest wall: positive on the floor, negative outside or in a hole.</summary>
    public float EdgeDistance(Vector2 p) => EdgeDistance(p, Outer, Holes);
    public static float EdgeDistance(Vector2 p, Vector2[] outer, IReadOnlyList<Vector2[]> holes)
    {
        float d = SignedDistance(p, outer);
        foreach (var hole in holes) d = Mathf.Min(d, -SignedDistance(p, hole));
        return d;
    }

    /// <summary>Positive inside the loop, whatever its winding.</summary>
    public static float SignedDistance(Vector2 p, Vector2[] loop)
    {
        float best = float.PositiveInfinity; bool inside = false;
        for (int i = 0, j = loop.Length - 1; i < loop.Length; j = i++)
        {
            Vector2 a = loop[i], b = loop[j]; float ex = b.x - a.x, ey = b.y - a.y, wx = p.x - a.x, wy = p.y - a.y;
            float t = Mathf.Clamp01((wx * ex + wy * ey) / Mathf.Max(1e-9f, ex * ex + ey * ey)), dx = wx - ex * t, dy = wy - ey * t; best = Mathf.Min(best, dx * dx + dy * dy);
            if (a.y > p.y != b.y > p.y && p.x < ex * (p.y - a.y) / ey + a.x) inside = !inside;
        }
        return inside ? Mathf.Sqrt(best) : -Mathf.Sqrt(best);
    }

    /// <summary>True when no two sides of the loop touch, apart from neighbours at their shared corner.</summary>
    public static bool IsSimple(Vector2[] loop)
    {
        int count = loop.Length;
        for (int i = 0; i < count; i++) for (int j = i + 2; j < count; j++)
            if ((i != 0 || j != count - 1) && SegmentDistance(loop[i], loop[i + 1], loop[j], loop[(j + 1) % count]) < .01f) return false;
        return true;
    }

    public static float SignedArea(IReadOnlyList<Vector2> loop)
    {
        float area = 0f;
        for (int i = 0, j = loop.Count - 1; i < loop.Count; j = i++) area += loop[j].x * loop[i].y - loop[i].x * loop[j].y;
        return area * .5f;
    }

    public static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    { Vector2 e = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-9f, e.sqrMagnitude)); return (a + e * t - p).magnitude; }

    public static float SegmentDistance(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float Side(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
        if (Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f) return 0f;
        return Mathf.Min(Mathf.Min(SegmentDistance(a, c, d), SegmentDistance(b, c, d)), Mathf.Min(SegmentDistance(c, a, b), SegmentDistance(d, a, b)));
    }

    /// <summary>Gap between this contour at <paramref name="at"/> and a segment; zero when the segment touches or lies inside.</summary>
    public float Gap(Vector2 at, Vector2 a, Vector2 b)
    {
        a -= at; b -= at; if (SignedDistance(a, Outer) >= 0f) return 0f;
        float best = float.PositiveInfinity;
        for (int i = 0, j = Outer.Length - 1; i < Outer.Length; j = i++) best = Mathf.Min(best, SegmentDistance(Outer[i], Outer[j], a, b));
        return best;
    }

    public float Gap(Vector2 at, RoomOutline other, Vector2 otherAt)
    {
        if (SignedDistance(otherAt + other.Outer[0] - at, Outer) >= 0f || SignedDistance(at + Outer[0] - otherAt, other.Outer) >= 0f) return 0f;
        float best = float.PositiveInfinity; Vector2 shift = otherAt - at;
        for (int i = 0, j = Outer.Length - 1; i < Outer.Length; j = i++) for (int k = 0, l = other.Outer.Length - 1; k < other.Outer.Length; l = k++)
            best = Mathf.Min(best, SegmentDistance(Outer[i], Outer[j], other.Outer[k] + shift, other.Outer[l] + shift));
        return best;
    }
}
