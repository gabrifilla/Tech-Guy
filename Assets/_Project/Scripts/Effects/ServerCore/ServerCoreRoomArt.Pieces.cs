using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Floor, limits, covers, bridges and void of <see cref="ServerCoreRoomArt"/>. World coordinates, floor at y = 0.</summary>
public sealed partial class ServerCoreRoomArt
{
    // ---------------------------------------------------------------- floor
    private const float Plate = 2f, Joint = .045f;
    private readonly List<Vector2> _cut = new List<Vector2>(), _next = new List<Vector2>();

    /// <summary>Whole plates in the middle; the ones on the contour are cut by it, so the drawn edge is the real edge.</summary>
    private void BuildFloor(Room room)
    {
        var shape = room.Shape; var m = _style.Materials;
        var longest = shape.Walls.Where(w => !w.AroundHole).OrderByDescending(w => w.Length).First();
        Vector2 u = (longest.B - longest.A).normalized, v = new Vector2(-u.y, u.x), origin = longest.A, cell = Vector2.one * Plate;
        if (shape.Family == RoomFamily.Rectangle) // straight on both axes: the plates fit exactly
        {
            float west = Reach(shape, -u), south = Reach(shape, -v), width = west + Reach(shape, u), depth = south + Reach(shape, v);
            origin = -u * west - v * south; cell = new Vector2(width / Mathf.RoundToInt(width / Plate), depth / Mathf.RoundToInt(depth / Plate));
        }
        float yaw = -Mathf.Atan2(u.y, u.x) * Mathf.Rad2Deg; var turn = Quaternion.Euler(0, yaw, 0);
        var triangles = shape.Triangulate(out var points); var centre = Flat(room.Centre);
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (var p in shape.Outline) { var q = new Vector2(Vector2.Dot(p - origin, u), Vector2.Dot(p - origin, v)); min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
        for (int x = Mathf.FloorToInt(min.x / cell.x); x * cell.x < max.x; x++)
            for (int z = Mathf.FloorToInt(min.y / cell.y); z * cell.y < max.y; z++)
            {
                Vector2 at = origin + u * (x + .5f) * cell.x + v * (z + .5f) * cell.y; float edge = shape.EdgeDistance(Ground(at));
                if (edge < -cell.magnitude * .5f) continue;
                if (edge > cell.magnitude * .5f) { Tile(edge, at + centre, turn, cell); continue; }
                Vector2 a = u * (cell.x * .5f - Joint), b = v * (cell.y * .5f - Joint); var square = new[] { at - a - b, at + a - b, at + a + b, at - a + b };
                CutTile(room, square, triangles, points, centre);
            }
        // One dark mass under the plates: closes the joints and gives the floor thickness.
        var under = _kit.Batch(m.Slab);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            _cut.Clear(); for (int k = 0; k < 3; k++) _cut.Add(points[triangles[i + k]] + centre);
            under.Plate(_cut, -.32f, -.42f, 0f);
        }
        foreach (var edge in Edges(room))
            if (!edge.Wall.AroundHole) under.Sweep(edge.A, edge.OutAt(0, 1f), edge.B, edge.OutAt(edge.Length, 1f), new Vector2(-.6f, -.32f), new Vector2(-.08f, -.32f), new Vector2(-.08f, -1.3f), new Vector2(-.6f, -1.3f));
    }

    /// <summary>Metres of floor from the room's centre along <paramref name="direction"/>, door necks left out.</summary>
    private static float Reach(RoomShape shape, Vector2 direction)
    {
        // A door in the way only makes the reading longer by its neck: read beside the centre as well and keep the shortest.
        float best = float.PositiveInfinity; var side = new Vector2(-direction.y, direction.x);
        foreach (float shift in new[] { 0f, -2.5f, 2.5f, -4.5f, 4.5f })
        {
            float near = 0f, far = 40f; if (!shape.InHall(Ground(side * shift))) continue;
            for (int i = 0; i < 16; i++) { float middle = (near + far) * .5f; if (shape.InHall(Ground(side * shift + direction * middle))) near = middle; else far = middle; }
            best = Mathf.Min(best, near);
        }
        return best;
    }

    private void Tile(float edge, Vector2 at, Quaternion turn, Vector2 size)
    {
        var m = _style.Materials;
        // Quiet and lighter in the middle, where the fight has to be read; darker and busier at the edges.
        var tile = edge > 3.6f ? (_kit.Chance(.07f) ? m.FloorC : m.FloorFight) : edge > 2f ? (_kit.Chance(.14f) ? m.FloorA : m.FloorC) : _kit.Chance(.3f) ? m.FloorB : m.FloorA;
        var centre = Ground(at);
        _kit.Box(tile, centre + Vector3.down * .2f, new Vector3(size.x - Joint * 2, .4f, size.y - Joint * 2), .05f, turn);
        if (edge < 2f && _kit.Chance(.16f)) // service grille, flush with the plate
            for (int i = -2; i <= 2; i++) _kit.Box(m.Slab, centre + turn * new Vector3(0, .004f, i * .2f), new Vector3(.9f, .014f, .07f), .004f, turn);
    }

    /// <summary>The part of a plate that is on the floor. A single convex piece keeps the chamfer; a notch is made of flush pieces.</summary>
    private void CutTile(Room room, Vector2[] square, int[] triangles, Vector2[] points, Vector2 centre)
    {
        var pieces = new List<Vector2[]>(); float area = 0f;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            _cut.Clear(); _cut.AddRange(square);
            for (int k = 0; k < 3; k++) Clip(points[triangles[i + k]], points[triangles[i + (k + 2) % 3]]); // the triangles are clockwise
            if (_cut.Count < 3 || Size(_cut) < .0004f) continue;
            area += Size(_cut); pieces.Add(_cut.ToArray());
        }
        if (area < .01f) return;
        var geometry = _kit.Batch(area > 2.4f && _kit.Chance(.3f) ? _style.Materials.FloorB : _style.Materials.FloorA);
        _cut.Clear(); _cut.AddRange(square);
        foreach (var wall in room.Shape.Walls)
            if (Crosses(wall.A, wall.B, square)) Clip(wall.A, wall.B);
        bool convex = _cut.Count >= 3 && Mathf.Abs(Size(_cut) - area) < .02f;
        if (convex) { Shift(_cut); geometry.Plate(_cut, 0f, -.4f, .05f); }
        else foreach (var piece in pieces) { _cut.Clear(); _cut.AddRange(piece); Shift(_cut); geometry.Plate(_cut, 0f, -.4f, 0f); }

        void Shift(List<Vector2> loop) { for (int i = 0; i < loop.Count; i++) loop[i] += centre; }
    }

    /// <summary>Keeps what is on the left of the line from <paramref name="a"/> to <paramref name="b"/>.</summary>
    private void Clip(Vector2 a, Vector2 b)
    {
        _next.Clear(); Vector2 along = b - a;
        for (int i = 0; i < _cut.Count; i++)
        {
            Vector2 p = _cut[i], q = _cut[(i + 1) % _cut.Count]; float dp = along.x * (p.y - a.y) - along.y * (p.x - a.x), dq = along.x * (q.y - a.y) - along.y * (q.x - a.x);
            if (dp >= 0) Add(p);
            if (dp >= 0 != dq >= 0) Add(Vector2.Lerp(p, q, dp / (dp - dq)));
        }
        if (_next.Count > 1 && (_next[0] - _next[_next.Count - 1]).sqrMagnitude < 1e-6f) _next.RemoveAt(_next.Count - 1);
        _cut.Clear(); _cut.AddRange(_next);
        void Add(Vector2 p) { if (_next.Count == 0 || (_next[_next.Count - 1] - p).sqrMagnitude > 1e-6f) _next.Add(p); }
    }

    private static float Size(List<Vector2> loop)
    { float sum = 0; for (int i = 0, j = loop.Count - 1; i < loop.Count; j = i++) sum += loop[j].x * loop[i].y - loop[j].y * loop[i].x; return Mathf.Abs(sum) * .5f; }

    private static bool Crosses(Vector2 a, Vector2 b, Vector2[] square)
    {
        float from = 0f, to = 1f;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = square[i], along = square[(i + 1) % 4] - p; float da = along.x * (a.y - p.y) - along.y * (a.x - p.x), db = along.x * (b.y - p.y) - along.y * (b.x - p.x);
            if (da < 0 && db < 0) return false;
            if (da < 0) from = Mathf.Max(from, da / (da - db)); else if (db < 0) to = Mathf.Min(to, da / (da - db));
        }
        return from < to;
    }

    // ---------------------------------------------------------------- limits
    /// <summary>One stretch of the contour in the world. MitreA and MitreB lean its ends so they meet the next stretch: metres along per metre outward.</summary>
    private struct Edge
    {
        public RoomWall Wall; public Vector3 A, B, Out, Along; public float Length, MitreA, MitreB;
        /// <summary>The corner turns away from the floor: something deep standing there would enter the next stretch.</summary>
        public bool NotchA, NotchB;
        public Vector3 OutAt(float t, float limit) => Out + Along * Mathf.Clamp(t < .01f ? MitreA : t > Length - .01f ? MitreB : 0f, -limit, limit);
    }

    private static IEnumerable<Edge> Edges(Room room)
    {
        var walls = room.Shape.Walls;
        foreach (var wall in walls)
        {
            var edge = new Edge { Wall = wall, A = room.Centre + Ground(wall.A), B = room.Centre + Ground(wall.B), Out = Ground(wall.Outward), Length = wall.Length };
            edge.Along = (edge.B - edge.A) / edge.Length;
            foreach (var other in walls) // no neighbour at a door: the passage goes on in the same direction
            {
                if (other.B == wall.A) { float turn = Turn(other, wall); edge.MitreA = -Lean(turn); edge.NotchA = turn < -25f; }
                if (other.A == wall.B) { float turn = Turn(wall, other); edge.MitreB = Lean(turn); edge.NotchB = turn < -25f; }
            }
            yield return edge;
        }
        float Turn(RoomWall a, RoomWall b) => Vector2.SignedAngle(a.B - a.A, b.B - b.A);
        float Lean(float turn) => Mathf.Tan(Mathf.Clamp(turn, -160f, 160f) * .5f * Mathf.Deg2Rad);
    }

    private void BuildLimits(Room room)
    {
        foreach (var edge in Edges(room))
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(edge.Length / 2.2f)); float width = edge.Length / count;
            for (int i = 0; i < count; i++)
            {
                float from = i * width, to = from + width; var point = edge.A + edge.Along * (from + width * .5f) + edge.Out * .25f;
                bool notch = i == 0 && edge.NotchA || i == count - 1 && edge.NotchB;
                float height = edge.Wall.AroundHole || notch ? 0f : RackHeight(room, point, edge.Along, edge.Out, width);
                if (height > 0f)
                    _kit.RackBody(point + edge.Out * .425f + Vector3.up * height * .5f, new Vector3(width - .06f, height, 1.35f), Quaternion.LookRotation(edge.Out), room.Corruption * (NearLandmark(room, point, 9f) ? 2f : 1f));
                else Curb(edge, from, to, .5f, .36f);
                if (room.Corruption > .12f && !edge.Wall.AroundHole && edge.Out.z > -.5f && _kit.Chance(room.Corruption * 1.6f)) Infection(room, point + edge.Out * (height > 0f ? 1.2f : .4f), edge.Along, edge.Out, height);
                // Lumps hanging from the broken edge of the deck.
                if (!edge.Wall.AroundHole && _kit.Chance(.45f)) _kit.Box(_style.Materials.Slab, point + edge.Along * _kit.Range(-.4f, .4f) * width - edge.Out * _kit.Range(.3f, .9f) + Vector3.up * _kit.Range(-2.2f, -1.4f), Vector3.one * _kit.Range(.5f, 1.1f), .05f, Quaternion.LookRotation(edge.Out));
                // The broken light line follows every limit, racks included: it is what draws the shape of the room from afar.
                int parts = width > 1.6f ? 2 : 1; float part = width / parts;
                for (int k = 0; k < parts; k++) if (_kit.Chance(.9f)) LightLine(edge, from + k * part, from + (k + 1) * part, -.06f);
            }
        }
    }

    /// <summary>Tall racks only at the back; never where they would hide floor, a neighbour or the landmark. Zero means a low curb.</summary>
    private float RackHeight(Room room, Vector3 point, Vector3 along, Vector3 outward, float width)
    {
        bool back = outward.z > .45f, side = !back && outward.z > -.3f && point.z > room.Bounds.center.y + room.Bounds.height * .08f;
        if (width < 1f || !back && !side) return 0f;
        if (room.HasLandmark)
        {
            // Leave the line of sight from the room to its landmark open.
            Vector3 l = room.LandmarkPoint; float reach = 3f * room.LandmarkScale + .6f;
            if (back && l.z > point.z && Mathf.Abs(point.x - l.x) < reach) return 0f;
            if (side && Mathf.Sign(l.x - point.x) == Mathf.Sign(outward.x) && point.z > l.z - reach - 4f && point.z < l.z + reach) return 0f;
        }
        float height = back ? _kit.Range(3.5f, 4.9f) : _kit.Range(2.7f, 3.6f);
        if (_kit.Chance(.1f)) height *= .5f;
        // The rack is deeper than the wall it stands for: nothing may enter a neighbour or the next stretch of floor.
        for (int s = -1; s <= 1; s++) { var p = point + outward * 1.3f + along * s * width * .5f; if (Inside(room.Near, p.x, p.z)) return 0f; }
        const float slope = 1.3f; // floor hidden per metre of height, a little more than straight behind the player
        for (float d = .6f; d < 7.4f; d += .4f)
            for (int s = -1; s <= 1; s++)
                foreach (float deep in new[] { .1f, .9f })
                {
                    var p = point + outward * deep + along * s * width * .5f;
                    if (Inside(room.Near, p.x, p.z + d)) return d - .9f < 1.1f * slope ? 0f : Mathf.Min(height, (d - .9f) / slope);
                }
        return height;
    }

    private static bool NearLandmark(Room room, Vector3 point, float distance) => room.HasLandmark && (room.LandmarkPoint - point).sqrMagnitude < distance * distance;

    /// <summary>Corrupted pixels climbing the outside of the limit (or the top of a rack). Never on the walkable side.</summary>
    private void Infection(Room room, Vector3 point, Vector3 along, Vector3 outward, float height)
    {
        var m = _style.Materials;
        for (int i = _kit.Next(6, 12); i > 0; i--)
        {
            float size = _kit.Range(.22f, .7f), away = height > 0f ? _kit.Range(-.7f, 0f) : _kit.Range(.1f, 1.4f);
            var p = point + along * _kit.Range(-1f, 1f) + outward * away + Vector3.up * (height > 0f ? height + _kit.Range(0, .7f) : _kit.Range(-.8f, .8f) - away * .3f);
            p = new Vector3(Mathf.Round(p.x * 4) * .25f, Mathf.Round(p.y * 4) * .25f, Mathf.Round(p.z * 4) * .25f);
            if (height > 0f || Distance(room.Near, p.x, p.z) > size * .5f + .2f) _kit.Box(_kit.Chance(.3f) ? m.Magenta : m.MagentaDark, p, Vector3.one * size, .02f);
        }
    }

    private void Curb(Edge edge, float from, float to, float depth, float height)
    {
        const float gap = .025f; float h = height * _kit.Range(.85f, 1.15f), far = depth * .67f, near = depth * .33f;
        float limit = Mathf.Min(1.9f, (to - from) * .42f / depth); // two leaning ends never cross
        Vector3 a = edge.A + edge.Along * (from + gap), b = edge.A + edge.Along * (to - gap), outA = edge.OutAt(from, limit), outB = edge.OutAt(to, limit);
        _kit.Batch(_style.Materials.Rack).Sweep(a, outA, b, outB, new Vector2(0, -.2f), new Vector2(0, h - .05f), new Vector2(.05f, h), new Vector2(depth - .05f, h), new Vector2(depth, h - .05f), new Vector2(depth, -.2f));
        a += edge.Along * .1f; b -= edge.Along * .1f;
        _kit.Batch(_style.Materials.Trim).Sweep(a, outA, b, outB, new Vector2(near, h - .02f), new Vector2(near, h + .035f), new Vector2(far, h + .035f), new Vector2(far, h - .02f));
    }

    private void LightLine(Edge edge, float from, float to, float near)
        => _kit.Batch(_style.Materials.CyanDim).Sweep(edge.A + edge.Along * (from + .06f), edge.OutAt(from, .8f), edge.A + edge.Along * (to - .06f), edge.OutAt(to, .8f), // no spike at a sharp corner
            new Vector2(near, .001f), new Vector2(near, .02f), new Vector2(near - .1f, .02f), new Vector2(near - .1f, .001f));

    /// <summary>Openings in the floor: lit walls going down to a glowing bottom, so a hole never reads as dark floor.</summary>
    private void BuildWells(Room room)
    {
        var m = _style.Materials; var centre = Flat(room.Centre); bool corrupted = room.Corruption > .12f;
        foreach (var hole in room.Shape.Holes)
        {
            Vector2 middle = Vector2.zero; foreach (var p in hole) middle += p; middle /= hole.Count;
            for (int ring = 0; ring < 3; ring++) // steps that close in on the bottom
            {
                float depth = -1.5f - ring * 1.5f, scale = 1f - ring * .13f, next = scale - .13f;
                for (int i = 0; i < hole.Count; i++)
                {
                    // Clockwise around the hole: the inside is on the right.
                    Vector2 a = (hole[i] - middle) * scale + middle + centre, b = (hole[(i + 1) % hole.Count] - middle) * scale + middle + centre, along = (b - a).normalized, into = new Vector2(along.y, -along.x);
                    float length = (b - a).magnitude; if (length < .15f) continue;
                    var turn = Quaternion.LookRotation(Ground(into)); var at = Ground((a + b) * .5f);
                    _kit.Box(ring == 0 ? m.Rack : m.Slab, at - Ground(into) * .2f + Vector3.up * (depth + .75f - .1f), new Vector3(length + .1f, 1.6f, .5f), .05f, turn);
                    _kit.Box(corrupted && _kit.Chance(.3f) ? m.Magenta : ring == 0 ? m.Cyan : m.CyanDim, at + Ground(into) * .07f + Vector3.up * (depth + .5f), new Vector3(length * .72f, .09f, .06f), .01f, turn);
                    if (ring == 0 && length > .8f) for (int k = -1; k <= 1; k += 2) _kit.Box(m.Blade, at + Ground(into) * .06f + Ground(along) * k * length * .24f + Vector3.up * (depth + .95f), new Vector3(length * .36f, .3f, .08f), .02f, turn);
                }
            }
            // What still runs down there lights the bottom, behind a grate.
            for (int i = 0; i < hole.Count; i++)
            {
                _cut.Clear(); _cut.Add(middle + centre); _cut.Add((hole[(i + 1) % hole.Count] - middle) * .66f + middle + centre); _cut.Add((hole[i] - middle) * .66f + middle + centre);
                _kit.Batch(corrupted && i % 3 == 0 ? m.MagentaDark : m.Core).Plate(_cut, -5.1f, -5.2f, 0f);
                Vector2 spoke = (hole[i] - middle) * .62f; if (spoke.magnitude > .4f) _kit.Box(m.Rack, Ground(middle + centre + spoke * .5f) + Vector3.down * 4.95f, new Vector3(.24f, .2f, spoke.magnitude), .04f, Quaternion.LookRotation(Ground(spoke)));
            }
            for (int i = _kit.Next(7, 12); i > 0; i--) // blocks caught in the shaft
            {
                var p = Vector2.Lerp(middle, hole[_kit.Next(0, hole.Count)], _kit.Range(.05f, .6f)) + centre; float size = _kit.Range(.25f, .7f);
                var turn = Quaternion.Euler(_kit.Range(-30, 30), _kit.Range(0, 90), _kit.Range(-30, 30)); var at = Ground(p) + Vector3.down * _kit.Range(1.6f, 4.2f);
                _kit.Box(_kit.Chance(.5f) ? m.FloorB : m.Slab, at, Vector3.one * size, .05f, turn);
                if (_kit.Chance(.5f)) _kit.Box(m.CyanDim, at + turn * Vector3.up * size * .51f, new Vector3(size * .6f, .04f, .07f), .01f, turn);
            }
        }
    }

    /// <summary>The deck keeps going as loose blocks that shrink, sink and scatter with distance.</summary>
    private void BuildLooseBlocks(Room room)
    {
        var m = _style.Materials; var area = Expand(room.Bounds, 7f);
        for (float x = area.xMin + 1; x < area.xMax; x += 2)
            for (float z = area.yMin + 1; z < area.yMax; z += 2)
            {
                float distance = room.Floor.Distance(x, z);
                if (InHole(room, x, z)) continue;
                if (distance <= .2f || distance > 7f || !_kit.Chance(.95f - distance * .14f)) continue;
                float size = Mathf.Lerp(1.25f, .3f, distance / 7f) * _kit.Range(.6f, 1.1f);
                var point = new Vector3(x + _kit.Range(-.6f, .6f), -.65f - distance * _kit.Range(.15f, .6f), z + _kit.Range(-.6f, .6f));
                if (Distance(room.Near, point.x, point.z) < .1f || room.HasLandmark && NearLandmark(room, point + Vector3.up * -point.y, 2.6f * room.LandmarkScale)) continue;
                var turn = Quaternion.Euler(_kit.Range(-9, 9) * distance, _kit.Range(-8, 8) * distance, _kit.Range(-9, 9) * distance);
                bool infected = room.Corruption > .12f && _kit.Chance(room.Corruption * .7f);
                _kit.Box(infected ? m.MagentaDark : _kit.Chance(.5f) ? m.FloorB : m.Slab, point, new Vector3(size, size * .6f, size), .05f, turn);
                if (_kit.Chance(.16f)) _kit.Box(infected ? m.Magenta : m.CyanDim, point + turn * Vector3.up * size * .31f, new Vector3(size * .55f, .03f, .06f), .01f, turn);
            }
    }

    private static bool InHole(Room room, float x, float z)
    {
        var p = new Vector2(x, z) - Flat(room.Centre);
        foreach (var hole in room.Shape.Holes)
        {
            bool inside = false;
            for (int i = 0, j = hole.Count - 1; i < hole.Count; j = i++)
                if (hole[i].y > p.y != hole[j].y > p.y && p.x < (hole[j].x - hole[i].x) * (p.y - hole[i].y) / (hole[j].y - hole[i].y) + hole[i].x) inside = !inside;
            if (inside) return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- covers
    private void BuildSolids(Room room)
    {
        var floor = _kit; // the pieces that must fade when they hide the player live under their own collider
        foreach (Transform child in room.Arena)
        {
            if (!child.name.StartsWith("Cobertura deslocada")) continue;
            _kit = new ServerCoreKit(_style.Materials, new System.Random(floor.Next(0, int.MaxValue)), true, Keep) { Layer = SceneryLayer };
            var size = child.localScale;
            ToppledRacks(size, room.Corruption);
            var root = new GameObject("Arte do volume").transform; root.SetParent(child, false);
            // The collider's box is centred on this transform and scaled: draw in metres from its foot.
            root.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z); root.localPosition = Vector3.down * .5f;
            _kit.Flush(root); QuietShadows(root);
        }
        _kit = floor;
    }

    /// <summary>Fallen racks, blades up, filling the box of the cover.</summary>
    private void ToppledRacks(Vector3 box, float corruption)
    {
        bool turned = _kit.Chance(.5f); float across = turned ? box.z : box.x, length = turned ? box.x : box.z;
        var yaw = Quaternion.Euler(0, turned ? 90 : 0, 0); var lying = yaw * Quaternion.Euler(90, 0, 0);
        const float bottom = 1.3f; float top = box.y - bottom;
        for (int side = -1; side <= 1; side += 2)
            _kit.RackBody(yaw * new Vector3(side * across * .25f, 0, 0) + Vector3.up * bottom * .5f, new Vector3(across * .5f - .04f, length, bottom), lying, Mathf.Max(corruption, .06f));
        // The one on top fell crosswise.
        float shift = _kit.Range(-.12f, .12f) * length;
        _kit.RackBody(yaw * new Vector3(0, 0, shift) + Vector3.up * (bottom + top * .5f - .03f), new Vector3(length * .62f, across * .96f, top - .06f), yaw * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(90, 0, 0), Mathf.Max(corruption, .06f));
    }

    // ---------------------------------------------------------------- bridges and gates
    private void BuildBridges()
    {
        var m = _style.Materials;
        foreach (var corridor in _environment.Corridors)
        {
            var root = NewRoot("Ponte " + corridor.EdgeId); Vector3 along = corridor.Direction, side = Vector3.Cross(Vector3.up, along); var turn = Quaternion.LookRotation(along);
            float half = corridor.Width * .5f; int nx = Mathf.Max(1, Mathf.RoundToInt(corridor.Width / Plate)), nz = Mathf.Max(1, Mathf.RoundToInt(corridor.Length / Plate)); float w = corridor.Width / nx, d = corridor.Length / nz;
            for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++)
                _kit.Box(_kit.Chance(.3f) ? m.FloorA : m.FloorB, corridor.From + side * ((x + .5f) * w - half) + along * (z + .5f) * d + Vector3.down * .2f, new Vector3(w - Joint * 2, .4f, d - Joint * 2), .05f, turn);
            _kit.Box(m.Slab, (corridor.From + corridor.To) * .5f + Vector3.down * .8f, new Vector3(corridor.Width - .16f, 1f, corridor.Length + .3f), .05f, turn);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var edge = new Edge { A = corridor.From + side * sign * half, B = corridor.To + side * sign * half, Along = along, Out = side * sign, Length = corridor.Length };
                for (int z = 0; z < nz; z++) { Curb(edge, z * d, (z + 1) * d, .4f, .26f); LightLine(edge, z * d, (z + 1) * d, -.06f); }
            }
            Gate(_environment.Connections.First(c => c.ConnectionId == corridor.EdgeId));
            _kit.Flush(root); QuietShadows(root);
            Vector3 reach = new Vector3(Mathf.Abs(along.x) * corridor.Length + Mathf.Abs(side.x) * corridor.Width, 0, Mathf.Abs(along.z) * corridor.Length + Mathf.Abs(side.z) * corridor.Width), corner = (corridor.From + corridor.To - reach) * .5f;
            _chunks.Add(new Chunk { Root = root.gameObject, Area = new Rect(corner.x, corner.z, reach.x, reach.z) });
        }
    }

    /// <summary>Posts that stay, and an energy sheet that belongs to the barrier: it vanishes with it.</summary>
    private void Gate(ManualConnectionBinding binding)
    {
        // The barrier's x axis runs across the passage, whatever its direction.
        var m = _style.Materials; var barrier = binding.Barrier.transform; var size = barrier.localScale; var turn = barrier.rotation;
        var foot = new Vector3(barrier.position.x, 0, barrier.position.z); float half = size.x * .5f;
        for (int side = -1; side <= 1; side += 2)
        {
            var p = foot + turn * Vector3.right * side * (half + .3f);
            _kit.Box(m.Rack, p + Vector3.up * 1.1f, new Vector3(.62f, 2.7f, .62f), .08f, turn); _kit.Box(m.Trim, p + Vector3.up * 2.48f, new Vector3(.74f, .14f, .74f), .04f, turn);
            _kit.Box(m.Cyan, p + Vector3.up * 1.15f + turn * Vector3.right * -side * .3f, new Vector3(.05f, 1.9f, .16f), .01f, turn);
        }
        var kit = new ServerCoreKit(m, new System.Random(binding.ConnectionId), true, Keep) { Layer = SceneryLayer };
        float width = half * 2;
        kit.Box(m.Barrier, new Vector3(0, 1.1f, 0), new Vector3(width, 2.1f, .08f), .01f);
        for (int i = 0; i < 4; i++) kit.Box(m.Cyan, new Vector3(0, .2f + i * .6f, 0), new Vector3(width, .1f, .16f), .02f);
        kit.Box(m.Rack, new Vector3(0, 1.1f, 0), new Vector3(.95f, .95f, .34f), .06f, Quaternion.Euler(0, 0, 45)); // a closed bolt reads as "locked"
        kit.Box(m.CoreInner, new Vector3(0, 1.1f, 0), new Vector3(.3f, .3f, .42f), .02f, Quaternion.Euler(0, 0, 45));
        var root = new GameObject("Barreira de dados").transform; root.SetParent(barrier, false);
        root.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z); root.position = foot;
        kit.Flush(root, false);
    }

    // ---------------------------------------------------------------- the void
    private void BuildVoid()
    {
        const float cell = 9.2f, margin = 34f; var m = _style.Materials;
        var area = Expand(_rooms.Select(r => r.Bounds).Aggregate(Union), margin);
        var perRoom = _rooms.ToDictionary(r => r, r => new List<Vector2>());
        for (float x = area.xMin; x < area.xMax; x += cell)
            for (float z = area.yMin; z < area.yMax; z += cell)
            {
                var p = new Vector2(x + _kit.Range(0, cell), z + _kit.Range(0, cell)); Room nearest = null; float best = margin;
                foreach (var room in _rooms) { float d = Distance(room.Bounds, p.x, p.y); if (d < best) { best = d; nearest = room; } }
                if (nearest != null) perRoom[nearest].Add(p);
            }
        foreach (var pair in perRoom)
        {
            foreach (var p in pair.Value)
            {
                // Right under a floor nobody sees it.
                if (pair.Key.Floor.Contains(p.x, p.y)) continue;
                float top = _kit.Range(-26, -9), width = _kit.Range(2.2f, 5f);
                _kit.Batch(m.Tower).Block(new Vector3(p.x, top - 14, p.y), new Vector3(width, 28, width), Quaternion.identity);
                for (int j = _kit.Next(2, 6); j > 0; j--)
                    _kit.Box(_kit.Chance(1f - pair.Key.Corruption * 2f) ? m.CyanDim : m.MagentaDark, new Vector3(p.x + _kit.Range(-.35f, .35f) * width, top + .02f, p.y + _kit.Range(-.35f, .35f) * width), new Vector3(_kit.Range(.2f, .9f), .06f, .14f), .01f);
                for (int j = 0; j < 4; j++)
                    _kit.Box(m.CyanDim, new Vector3(p.x + _kit.Range(-.3f, .3f) * width, top - _kit.Range(1, 9), p.y - width * .5f), new Vector3(.12f, _kit.Range(.4f, 1.6f), .08f), .01f);
            }
            var root = new GameObject("Vazio").transform; root.SetParent(pair.Key.Art, false); _kit.Flush(root, false);
        }
    }
}
