using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A doorway: the middle of its 4 m opening and the direction out of the room, relative to the room's centre.</summary>
public readonly struct RoomPort
{
    public readonly int EdgeId; public readonly Vector2 Point, Normal; public readonly bool Incoming;
    public RoomPort(int edgeId, Vector2 point, Vector2 normal, bool incoming) { EdgeId = edgeId; Point = point; Normal = normal; Incoming = incoming; }
    public Vector3 Point3 => new Vector3(Point.x, 0f, Point.y);
    public Vector3 Normal3 => new Vector3(Normal.x, 0f, Normal.y);
}

/// <summary>
/// One straight stretch of wall on the edge of the floor. <see cref="Outward"/> points away from the floor.
/// The extensions close the outer corner with the next stretch, for a wall of <see cref="RoomShape.WallThickness"/>.
/// </summary>
public readonly struct RoomWall
{
    public readonly Vector2 A, B, Outward; public readonly float ExtendA, ExtendB; public readonly bool AroundHole;
    public RoomWall(Vector2 a, Vector2 b, float extendA, float extendB, bool aroundHole)
    {
        A = a; B = b; ExtendA = extendA; ExtendB = extendB; AroundHole = aroundHole;
        Vector2 along = (b - a).normalized; Outward = new Vector2(along.y, -along.x);
    }
    public float Length => (B - A).magnitude;
}

/// <summary>A solid box on the floor. Yaw as in Quaternion.Euler(0, yaw, 0).</summary>
public readonly struct RoomCover
{
    public readonly Vector2 Center, Size; public readonly float Yaw;
    public RoomCover(Vector2 center, Vector2 size, float yaw) { Center = center; Size = size; Yaw = yaw; }
    public Vector2 Local(Vector2 point) => RoomShape.Rotate(point - Center, -Yaw);
    public bool Blocks(Vector2 point, float margin)
    { var p = Local(point); return Mathf.Abs(p.x) < Size.x * .5f + margin && Mathf.Abs(p.y) < Size.y * .5f + margin; }
}

/// <summary>
/// Straight band of floor that crosses a room from wall to wall. Its length runs along local z of Quaternion.Euler(0, yaw, 0). No door
/// ever opens at its ends, and nothing else of the map stands within <see cref="RoomShape.TunnelLength"/> beyond them.
/// </summary>
public readonly struct RoomStreet
{
    public readonly Vector2 Center; public readonly float Yaw, Length, Width;
    public RoomStreet(Vector2 center, float yaw, float length, float width) { Center = center; Yaw = yaw; Length = length; Width = width; }
}

/// <summary>
/// The floor of one room, for any universe: a polygon with holes, its doorways and its covers. Metres, relative to the room's
/// centre, which is always free floor. Immutable; no scene, no random state. Points use x and z.
/// </summary>
public sealed class RoomShape
{
    public const float DoorWidth = 4f, WallThickness = .5f, TunnelLength = 10f;
    private readonly Vector2[] _outer, _hall; private readonly List<Vector2[]> _holes; private readonly ulong _seed;
    private readonly List<RoomPort> _ports; private readonly List<RoomCover> _covers = new List<RoomCover>(); private readonly List<RoomWall> _walls = new List<RoomWall>();

    public RoomFamily Family { get; }
    /// <summary>Outer contour, counter-clockwise, with the door necks.</summary>
    public IReadOnlyList<Vector2> Outline => _outer;
    /// <summary>Openings in the floor, clockwise.</summary>
    public IReadOnlyList<IReadOnlyList<Vector2>> Holes => _holes;
    public IReadOnlyList<RoomPort> Ports => _ports;
    public IReadOnlyList<RoomCover> Covers => _covers;
    public IReadOnlyList<RoomWall> Walls => _walls;
    /// <summary>Box around the floor. The room's centre is not its middle.</summary>
    public Rect Bounds { get; }
    /// <summary>Smallest box centred on the room's centre that holds the floor.</summary>
    public Vector2 CenteredSize => new Vector2(Mathf.Max(-Bounds.xMin, Bounds.xMax), Mathf.Max(-Bounds.yMin, Bounds.yMax)) * 2f;
    /// <summary>Floor area without the door necks, in m².</summary>
    public float Area { get; }
    /// <summary>Only the avenue has one.</summary>
    public RoomStreet? Street { get; }

    private RoomShape(RoomOutline hall, RoomOutline full, Vector2 anchor, List<RoomPort> ports, ulong seed)
    {
        Family = hall.Family; Area = hall.FloorArea; _seed = seed; _ports = ports;
        _hall = Shift(hall.Outer, anchor); _outer = Shift(full.Outer, anchor); _holes = new List<Vector2[]>();
        foreach (var hole in hall.Holes) _holes.Add(Shift(hole, anchor));
        Vector2 min = _outer[0], max = _outer[0];
        foreach (var p in _outer) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        if (hall.Street != null)
        {
            Vector2 a = hall.Street[0] - anchor, b = hall.Street[1] - anchor, along = b - a;
            Street = new RoomStreet((a + b) * .5f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, along.magnitude, RoomOutline.StreetWidth);
        }
        BuildWalls(_outer, false); foreach (var hole in _holes) BuildWalls(hole, true);
    }

    private static Vector2[] Shift(Vector2[] loop, Vector2 origin) { var result = new Vector2[loop.Length]; for (int i = 0; i < loop.Length; i++) result[i] = loop[i] - origin; return result; }

    /// <summary>
    /// Welds the doors to <paramref name="outline"/> and moves the origin to free floor (<paramref name="anchor"/>, relative to the
    /// outline). Null when two doors do not fit together.
    /// </summary>
    internal static RoomShape Build(RoomOutline outline, IReadOnlyList<(int edge, Vector2 direction, bool incoming)> doors, float reserve, int covers, ulong seed, out Vector2 anchor)
    {
        var full = outline; var ports = new List<RoomPort>(); anchor = FreeCentre(outline);
        foreach (var (edge, direction, incoming) in doors)
        {
            if (!outline.TryNeck(direction, reserve, out var planned) || !full.TryNeck(direction, reserve, out var neck) || Mathf.Abs(neck.Reach - planned.Reach) > .05f || !outline.IsCleanDoor(planned)) return null;
            full = full.With(neck);
            foreach (var other in ports) if ((other.Point + anchor - direction * neck.Reach).magnitude < DoorWidth + 3f) return null;
            ports.Add(new RoomPort(edge, direction * neck.Reach - anchor, direction, incoming));
        }
        if (!RoomOutline.IsSimple(full.Outer)) return null;
        var shape = new RoomShape(outline, full, anchor, ports, seed);
        if (covers > 0) shape.PlaceCovers(covers, new SeededRng(SeedDerivation.SplitMix64(seed ^ 0x434F_5645_5253UL)));
        return shape;
    }

    /// <summary>The point nearest the middle with room around it: the middle itself can be a hole or a bay.</summary>
    private static Vector2 FreeCentre(RoomOutline outline)
    {
        float widest = 0f; int reach = Mathf.CeilToInt(outline.Radius);
        if (outline.EdgeDistance(Vector2.zero) >= 5.5f) return Vector2.zero;
        for (int x = -reach; x <= reach; x++) for (int y = -reach; y <= reach; y++) widest = Mathf.Max(widest, outline.EdgeDistance(new Vector2(x, y)));
        float needed = Mathf.Min(5.5f, widest * .85f), best = float.PositiveInfinity; Vector2 chosen = Vector2.zero;
        for (int x = -reach; x <= reach; x++) for (int y = -reach; y <= reach; y++)
        { var p = new Vector2(x, y); if (p.sqrMagnitude < best && outline.EdgeDistance(p) >= needed) { best = p.sqrMagnitude; chosen = p; } }
        return chosen;
    }

    // ---------------------------------------------------------------- queries
    /// <summary>Distance from a point to the nearest wall line: positive on the floor, negative off it. Covers do not count.</summary>
    public float EdgeDistance(Vector3 point) => RoomOutline.EdgeDistance(new Vector2(point.x, point.z), _outer, _holes);
    /// <summary>On the floor, at least <paramref name="inset"/> from every wall. The door necks count as floor.</summary>
    public bool Contains(Vector3 point, float inset = 0f)
    {
        if (point.x < Bounds.xMin || point.x > Bounds.xMax || point.z < Bounds.yMin || point.z > Bounds.yMax) return false;
        return EdgeDistance(point) >= inset;
    }
    /// <summary>Same as <see cref="Contains"/> without the door necks: whoever is here has really entered the room.</summary>
    public bool InHall(Vector3 point, float inset = 0f) => RoomOutline.EdgeDistance(new Vector2(point.x, point.z), _hall, _holes) >= inset;
    /// <summary>Free floor: at least <paramref name="margin"/> from walls and covers.</summary>
    public bool Clear(Vector3 point, float margin)
    {
        foreach (var cover in _covers) if (cover.Blocks(new Vector2(point.x, point.z), margin)) return false;
        return Contains(point, margin);
    }

    /// <summary>Free floor <paramref name="distance"/> from the centre, as near <paramref name="preferred"/> as possible, away from the doors.</summary>
    public Vector3 PointAwayFromDoors(Vector3 preferred, float distance, float margin, float doorDistance)
    {
        for (int step = 0; step <= 8; step++)
            foreach (int side in new[] { 1, -1 })
            {
                var point = Quaternion.Euler(0f, step * 22.5f * side, 0f) * preferred.normalized * distance; bool free = Clear(point, margin);
                foreach (var port in _ports) free &= (port.Point3 - point).magnitude >= doorDistance;
                if (free) return point;
            }
        return Vector3.zero;
    }

    /// <summary>Turns a vector (x, z) like Quaternion.Euler(0, yaw, 0).</summary>
    public static Vector2 Rotate(Vector2 v, float yaw)
    { float r = yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c + v.y * s, -v.x * s + v.y * c); }

    // ---------------------------------------------------------------- walls
    private void BuildWalls(Vector2[] loop, bool hole)
    {
        int n = loop.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = loop[i], b = loop[(i + 1) % n];
            if (!hole && _ports.Exists(p => ((a + b) * .5f - p.Point).sqrMagnitude < .01f && Mathf.Abs((b - a).magnitude - DoorWidth) < .05f)) continue;
            _walls.Add(new RoomWall(a, b, Corner(loop[(i + n - 1) % n], a, b), Corner(a, b, loop[(i + 2) % n]), hole));
        }
        // Only a corner that turns towards the floor leaves a wedge outside; at the others an extension would enter the room.
        float Corner(Vector2 before, Vector2 at, Vector2 after)
        {
            float turn = Vector2.SignedAngle(at - before, after - at);
            return turn <= 0f ? 0f : Mathf.Min(WallThickness, WallThickness * Mathf.Tan(Mathf.Min(turn, 170f) * .5f * Mathf.Deg2Rad));
        }
    }

    // ---------------------------------------------------------------- covers
    private void PlaceCovers(int wanted, SeededRng rng)
    {
        for (int attempt = 0; attempt < 160 && _covers.Count < wanted; attempt++)
        {
            var size = new Vector2(2.6f + rng.NextFloat() * 1.8f, 2.6f + rng.NextFloat() * 1.8f); float yaw = rng.NextFloat() * 180f, half = size.magnitude * .5f;
            var at = new Vector2(Mathf.Lerp(Bounds.xMin, Bounds.xMax, rng.NextFloat()), Mathf.Lerp(Bounds.yMin, Bounds.yMax, rng.NextFloat()));
            var cover = new RoomCover(at, size, yaw);
            if (cover.Blocks(Vector2.zero, 2.6f) || EdgeDistance(new Vector3(at.x, 0f, at.y)) < 3f) continue;
            bool fits = true;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            {
                var edge = Rotate(new Vector2(x * size.x, y * size.y) * .5f, yaw) + at;
                fits = fits && EdgeDistance(new Vector3(edge.x, 0f, edge.y)) >= 3f;
            }
            foreach (var port in _ports) fits &= (port.Point - at).magnitude > half + 5f;
            foreach (var other in _covers) fits &= (other.Center - at).magnitude > half + other.Size.magnitude * .5f + 3f;
            if (fits) _covers.Add(cover);
        }
    }

    // ---------------------------------------------------------------- enemies
    /// <summary>
    /// Places a roster on free floor: apart from each other, away from doors and centre. Pressure roles wait in the middle distance from
    /// the entrance; <paramref name="isBackline"/> roles take the far end, together or split to the sides. Null when it does not fit.
    /// <paramref name="allowed"/> refuses points the shape knows nothing about, such as the track of a tram.
    /// </summary>
    public List<ManualEnemySpawn> Arrange(IReadOnlyList<ManualEnemySpawn> roster, Func<GameObject, bool> isBackline, Func<Vector3, bool> allowed = null)
        => Arrange(roster, isBackline, 6f, 2.4f, allowed) ?? Arrange(roster, isBackline, 5f, 1.8f, allowed);

    private List<ManualEnemySpawn> Arrange(IReadOnlyList<ManualEnemySpawn> roster, Func<GameObject, bool> isBackline, float doorDistance, float spacing, Func<Vector3, bool> allowed)
    {
        var slots = new List<(Vector3 point, float entry, float noise)>(); ulong noise = _seed;
        for (float x = Bounds.xMin + 1.3f; x < Bounds.xMax; x += 1.6f)
            for (float z = Bounds.yMin + 1.3f; z < Bounds.yMax; z += 1.6f)
            {
                noise = SeedDerivation.SplitMix64(noise); var p = new Vector3(x, 0f, z);
                if (p.sqrMagnitude <= 16f || !InHall(p, 1.25f) || !Clear(p, 1.25f) || allowed != null && !allowed(p)) continue;
                float entry = float.PositiveInfinity; bool free = true;
                foreach (var port in _ports)
                { float d = (port.Point3 - p).magnitude; free &= d >= doorDistance; if (port.Incoming) entry = Mathf.Min(entry, d); }
                if (free) slots.Add((p, float.IsPositiveInfinity(entry) ? p.magnitude : entry, noise % 1000 * .001f));
            }
        int formation = (int)(SeedDerivation.SplitMix64(_seed ^ 0x464F_524DUL) % 3); // depth, crossfire, pocket
        var result = new List<ManualEnemySpawn>(); var backline = new List<Vector3>();
        foreach (var spawn in roster)
        {
            bool ranged = isBackline != null && isBackline(spawn.Prefab); float best = float.PositiveInfinity; Vector3 chosen = default;
            foreach (var slot in slots)
            {
                bool free = true; foreach (var used in result) if ((used.Offset - slot.point).sqrMagnitude < spacing * spacing) { free = false; break; }
                if (!free) continue;
                float cost = ranged ? -slot.entry + slot.noise * 2f : Mathf.Abs(slot.entry - 11f) + slot.noise * 5f;
                if (ranged && formation > 0 && backline.Count > 0)
                {
                    float near = float.PositiveInfinity; foreach (var other in backline) near = Mathf.Min(near, (other - slot.point).magnitude);
                    cost += formation == 1 ? -Mathf.Min(near, 14f) * .8f : near * .8f;
                }
                if (cost < best) { best = cost; chosen = slot.point; }
            }
            if (float.IsPositiveInfinity(best)) return null;
            if (ranged) backline.Add(chosen);
            result.Add(new ManualEnemySpawn(spawn.Prefab, chosen, spawn.Rank, spawn.Modifier));
        }
        return result;
    }

    // ---------------------------------------------------------------- floor mesh
    /// <summary>Triangles of the floor facing up, over <paramref name="vertices"/> (x, z).</summary>
    public int[] Triangulate(out Vector2[] vertices)
    {
        var points = new List<Vector2>(_outer); var ring = new List<int>(); for (int i = 0; i < _outer.Length; i++) ring.Add(i);
        foreach (var hole in _holes)
        {
            // Cut the ring open towards the hole at the shortest free bridge.
            int bestRing = -1, bestHole = -1; float best = float.PositiveInfinity;
            for (int r = 0; r < ring.Count; r++) for (int h = 0; h < hole.Length; h++)
            {
                float d = (points[ring[r]] - hole[h]).sqrMagnitude;
                if (d < best && Free(points[ring[r]], hole[h])) { best = d; bestRing = r; bestHole = h; }
            }
            if (bestRing < 0) throw new InvalidOperationException("Room hole cannot be reached: " + Family);
            int first = points.Count; points.AddRange(hole); var bridge = new List<int>();
            for (int i = 0; i <= hole.Length; i++) bridge.Add(first + (bestHole + i) % hole.Length);
            bridge.Add(ring[bestRing]); ring.InsertRange(bestRing + 1, bridge);
        }
        var triangles = new List<int>();
        while (ring.Count > 3)
        {
            int ear = -1; float best = float.NegativeInfinity;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = points[ring[(i + ring.Count - 1) % ring.Count]], b = points[ring[i]], c = points[ring[(i + 1) % ring.Count]];
                float area = Side(a, b, c); if (area <= 1e-6f) continue;
                bool empty = true;
                foreach (int k in ring)
                {
                    Vector2 p = points[k]; if (p == a || p == b || p == c) continue;
                    if (Side(a, b, p) >= -1e-6f && Side(b, c, p) >= -1e-6f && Side(c, a, p) >= -1e-6f) { empty = false; break; }
                }
                if (!empty) continue;
                float quality = area / Mathf.Max((a - b).sqrMagnitude, Mathf.Max((b - c).sqrMagnitude, (c - a).sqrMagnitude));
                if (quality > best) { best = quality; ear = i; }
            }
            if (ear < 0)
            {
                // Only points on one line are left: drop the flattest one.
                float flattest = float.PositiveInfinity;
                for (int i = 0; i < ring.Count; i++)
                { float area = Mathf.Abs(Side(points[ring[(i + ring.Count - 1) % ring.Count]], points[ring[i]], points[ring[(i + 1) % ring.Count]])); if (area < flattest) { flattest = area; ear = i; } }
                if (flattest > .01f) throw new InvalidOperationException("Room floor cannot be triangulated: " + Family);
                ring.RemoveAt(ear); continue;
            }
            Add(ring[(ear + ring.Count - 1) % ring.Count], ring[ear], ring[(ear + 1) % ring.Count]); ring.RemoveAt(ear);
        }
        Add(ring[0], ring[1], ring[2]); vertices = points.ToArray(); return triangles.ToArray();

        void Add(int a, int b, int c) { triangles.Add(a); triangles.Add(c); triangles.Add(b); }
        float Side(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        bool Free(Vector2 a, Vector2 b)
        {
            bool Crosses(Vector2[] loop)
            {
                for (int i = 0, j = loop.Length - 1; i < loop.Length; j = i++)
                {
                    if (loop[i] == a || loop[j] == a || loop[i] == b || loop[j] == b) continue;
                    if (RoomOutline.SegmentDistance(a, b, loop[i], loop[j]) < .001f) return true;
                }
                return false;
            }
            if (Crosses(_outer)) return false; foreach (var hole in _holes) if (Crosses(hole)) return false;
            return true;
        }
    }

    /// <summary>False when the contour folds over itself, so that its triangles do not cover it exactly once.</summary>
    internal bool HasWholeFloor()
    {
        float covered = 0f, floor = RoomOutline.SignedArea(_outer); foreach (var hole in _holes) floor += RoomOutline.SignedArea(hole);
        try
        {
            var triangles = Triangulate(out var points);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                float area = RoomOutline.SignedArea(new[] { points[triangles[i]], points[triangles[i + 2]], points[triangles[i + 1]] });
                if (area < -1e-4f) return false; covered += area;
            }
        }
        catch (InvalidOperationException) { return false; }
        return Mathf.Abs(covered - floor) < .2f;
    }

    /// <summary>Flat floor at y = 0 around the room's centre, with metre UVs in world scale.</summary>
    public Mesh FloorMesh()
    {
        var triangles = Triangulate(out var flat); var vertices = new Vector3[flat.Length]; var normals = new Vector3[flat.Length];
        for (int i = 0; i < flat.Length; i++) { vertices[i] = new Vector3(flat[i].x, 0f, flat[i].y); normals[i] = Vector3.up; }
        var mesh = new Mesh { name = "Piso — " + Family, vertices = vertices, normals = normals, uv = flat, triangles = triangles }; mesh.RecalculateBounds(); return mesh;
    }
}
