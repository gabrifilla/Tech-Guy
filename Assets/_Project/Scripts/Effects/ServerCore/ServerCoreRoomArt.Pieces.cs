using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Floor, limits, covers, bridges and void of <see cref="ServerCoreRoomArt"/>. World coordinates, floor at y = 0.</summary>
public sealed partial class ServerCoreRoomArt
{
    // ---------------------------------------------------------------- floor
    private void BuildFloor(Room room)
    {
        var layout = room.Node.SpatialLayout;
        if (layout == null)
        {
            var r = room.Floors[0]; int nx = Mathf.RoundToInt(r.width / 2), nz = Mathf.RoundToInt(r.height / 2);
            float w = r.width / nx, d = r.height / nz;
            for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++) Tile(room, r.xMin + (x + .5f) * w, r.yMin + (z + .5f) * d, w, d);
        }
        else
        {
            Vector3 c = room.Node.Center;
            for (int x = 0; x < layout.Width; x += 2)
                for (int z = 0; z < layout.Depth; z += 2)
                {
                    float px = c.x + layout.MinX + x, pz = c.z + layout.MinZ + z;
                    if (layout.Cell(x, z) && layout.Cell(x + 1, z) && layout.Cell(x, z + 1) && layout.Cell(x + 1, z + 1)) { Tile(room, px + 1, pz + 1, 2, 2); continue; }
                    // Odd contours finish in half plates, so the drawn edge is the real edge.
                    for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) if (layout.Cell(x + i, z + j)) Tile(room, px + i + .5f, pz + j + .5f, 1, 1);
                }
        }
        foreach (var r in room.Floors) Underside(r);
        if (layout != null && layout.CentralStructure is Rect hole) // floor under the archive: it shows when the archive fades
            _kit.Box(_style.Materials.FloorB, room.Node.Center + new Vector3(hole.center.x, -.22f, hole.center.y), new Vector3(hole.width, .4f, hole.height), .03f);
    }

    private void Tile(Room room, float x, float z, float width, float depth)
    {
        var m = _style.Materials; int edge = 4;
        for (int d = 1; d < 4 && edge == 4; d++)
            if (!Inside(room.Floors, x + d * 2, z) || !Inside(room.Floors, x - d * 2, z) || !Inside(room.Floors, x, z + d * 2) || !Inside(room.Floors, x, z - d * 2)) edge = d;
        // Quiet and lighter in the middle, where the fight has to be read; darker and busier at the edges.
        var tile = edge > 2 ? (_kit.Chance(.07f) ? m.FloorC : m.FloorFight) : edge == 2 ? (_kit.Chance(.14f) ? m.FloorA : m.FloorC) : _kit.Chance(.3f) ? m.FloorB : m.FloorA;
        var centre = new Vector3(x, 0, z);
        _kit.Box(tile, centre + Vector3.down * .2f, new Vector3(width - .06f, .4f, depth - .06f), .05f);
        if (edge != 1 || width < 1.5f) return;
        if (_kit.Chance(.6f)) _kit.Box(m.Slab, centre + new Vector3(_kit.Range(-.4f, .4f), _kit.Range(-2.4f, -1.6f), _kit.Range(-.4f, .4f)), Vector3.one * _kit.Range(.5f, 1.1f), .05f);
        if (_kit.Chance(.09f)) // service grille, flush with the plate
            for (int i = -2; i <= 2; i++) _kit.Box(m.Slab, centre + new Vector3(0, .004f, i * .2f), new Vector3(.9f, .014f, .07f), .004f);
    }

    /// <summary>One dark mass under the plates: closes the joints and gives the floor thickness.</summary>
    private void Underside(Rect r)
        => _kit.Box(_style.Materials.Slab, new Vector3(r.center.x, -.8f, r.center.y), new Vector3(Mathf.Max(.1f, r.width - .3f), 1f, Mathf.Max(.1f, r.height - .3f)), .05f);

    // ---------------------------------------------------------------- limits
    private void BuildLimits(Room room)
    {
        foreach (Transform child in room.Arena)
        {
            if (child.name != "Arena wall") continue;
            var r = Footprint(child); bool horizontal = r.width > r.height; float length = horizontal ? r.width : r.height;
            var middle = new Vector3(r.center.x, 0, r.center.y); Vector3 outward = horizontal ? Vector3.forward : Vector3.right;
            if (Inside(room.Floors, middle.x + outward.x * .6f, middle.z + outward.z * .6f)) outward = -outward;
            Vector3 along = horizontal ? Vector3.right : Vector3.forward;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 2.2f)); float width = length / count;
            for (int i = 0; i < count; i++)
            {
                var point = middle + along * ((i + .5f) * width - length * .5f);
                float height = RackHeight(room, point, outward, width);
                if (height > 0f)
                    _kit.RackBody(point + outward * .425f + Vector3.up * height * .5f, new Vector3(width - .06f, height, 1.35f), Quaternion.LookRotation(outward), room.Corruption * (NearLandmark(room, point, 9f) ? 2f : 1f));
                else Curb(point, along, width, .5f, .36f);
                if (room.Corruption > .12f && outward.z > -.5f && _kit.Chance(room.Corruption * 1.6f)) Infection(room, point + outward * (height > 0f ? 1.2f : .4f), along, outward, height);
                // The broken light line follows every limit, racks included.
                float line = height > 0f ? -.36f : -.31f;
                for (float t = -width * .5f; t < width * .5f - .1f; t += width / 2)
                    if (_kit.Chance(.88f)) LightLine(point + along * (t + width * .25f) + outward * line, along, width * .5f - .16f);
            }
        }
    }

    /// <summary>Tall racks only at the back; never where they would hide floor, a neighbour or the landmark. Zero means a low curb.</summary>
    private float RackHeight(Room room, Vector3 point, Vector3 outward, float width)
    {
        bool back = outward.z > .5f, side = Mathf.Abs(outward.x) > .5f && point.z > room.Bounds.center.y + room.Bounds.height * .12f;
        if (width < 1.1f || !back && !side) return 0f;
        if (room.HasLandmark)
        {
            // Leave the line of sight from the room to its landmark open.
            Vector3 l = room.LandmarkPoint; float reach = 3f * room.LandmarkScale + .6f;
            if (back && l.z > point.z && Mathf.Abs(point.x - l.x) < reach) return 0f;
            if (side && Mathf.Sign(l.x - point.x) == Mathf.Sign(outward.x) && point.z > l.z - reach - 4f && point.z < l.z + reach) return 0f;
        }
        float height = back ? _kit.Range(3.5f, 4.9f) : _kit.Range(2.7f, 3.6f);
        if (_kit.Chance(.1f)) height *= .5f;
        Vector3 rack = point + outward * .5f;
        for (float d = .8f; d < 5.5f; d += .4f)
            for (int s = -1; s <= 1; s++) if (Inside(room.Near, rack.x + s * width * .4f, rack.z + d)) { height = Mathf.Min(height, d - .9f); d = 9f; break; }
        // The rack is deeper than the wall it stands for: nothing may enter a neighbour.
        if (Inside(room.Near, point.x + outward.x * 1.3f, point.z + outward.z * 1.3f)) return 0f;
        return height < 1.1f ? 0f : height;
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

    private void Curb(Vector3 point, Vector3 along, float length, float depth, float height)
    {
        var m = _style.Materials; bool x = Mathf.Abs(along.x) > .5f; float h = height * _kit.Range(.85f, 1.15f);
        Vector3 Size(float l, float y, float d) => x ? new Vector3(l, y, d) : new Vector3(d, y, l);
        _kit.Box(m.Rack, point + Vector3.up * (h * .5f - .1f), Size(length - .05f, h + .2f, depth), .05f);
        _kit.Box(m.Trim, point + Vector3.up * (h + .01f), Size(length - .25f, .05f, depth * .34f), .02f);
    }

    private void LightLine(Vector3 point, Vector3 along, float length)
        => _kit.Box(_style.Materials.CyanDim, point + Vector3.up * .008f, Mathf.Abs(along.x) > .5f ? new Vector3(length, .024f, .09f) : new Vector3(.09f, .024f, length), .008f);

    /// <summary>The deck keeps going as loose blocks that shrink, sink and scatter with distance.</summary>
    private void BuildLooseBlocks(Room room)
    {
        var m = _style.Materials; var area = Expand(room.Bounds, 7f);
        for (float x = area.xMin + 1; x < area.xMax; x += 2)
            for (float z = area.yMin + 1; z < area.yMax; z += 2)
            {
                float distance = Distance(room.Floors, x, z);
                if (room.Node.SpatialLayout?.CentralStructure is Rect hole && hole.Contains(new Vector2(x - room.Node.Center.x, z - room.Node.Center.z))) continue;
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

    // ---------------------------------------------------------------- covers and central mass
    private void BuildSolids(Room room)
    {
        var floor = _kit; // the pieces that must fade when they hide the player live under their own collider
        foreach (Transform child in room.Arena)
        {
            bool mass = child.name == "Central archive mass / ring";
            if (!mass && !child.name.StartsWith("Cobertura deslocada")) continue;
            _kit = new ServerCoreKit(_style.Materials, new System.Random(floor.Next(0, int.MaxValue)), true, Keep) { Layer = SceneryLayer };
            var size = child.lossyScale;
            if (mass) CentralRacks(size, room.Corruption); else ToppledRacks(size, room.Corruption);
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

    /// <summary>The archive in the middle of the ring: racks facing out all around, a lit well inside.</summary>
    private void CentralRacks(Vector3 box, float corruption)
    {
        var m = _style.Materials; const float deep = 1.4f;
        _kit.Box(m.Slab, new Vector3(0, 1.05f, 0), new Vector3(box.x - deep, 2.1f, box.z - deep), .08f);
        for (int side = 0; side < 4; side++)
        {
            var turn = Quaternion.Euler(0, side * 90, 0); bool wide = side % 2 == 0;
            float length = (wide ? box.x : box.z) - (wide ? 0 : deep * 2), reach = (wide ? box.z : box.x) * .5f; int count = Mathf.Max(1, Mathf.RoundToInt(length / 2.2f)); float width = length / count;
            for (int i = 0; i < count; i++)
            {
                // Low towards the camera (side 0 faces south), so the well and what is behind stay in view.
                float height = side == 0 ? _kit.Range(2.2f, 2.7f) : side == 2 ? _kit.Range(2.9f, 3.45f) : _kit.Range(2.4f, 3.2f);
                _kit.RackBody(turn * new Vector3((i + .5f) * width - length * .5f, 0, -reach + deep * .5f + .04f) + Vector3.up * height * .5f, new Vector3(width - .05f, height, deep - .05f), turn, corruption);
            }
        }
        _kit.Box(m.CyanDim, new Vector3(0, 2.14f, 0), new Vector3(box.x - deep * 2 - 1.2f, .06f, box.z - deep * 2 - 1.2f), .02f);
        for (float z = -box.z * .5f + deep + .5f; z < box.z * .5f - deep; z += .8f) _kit.Box(m.Rack, new Vector3(0, 2.25f, z), new Vector3(box.x - deep * 2, .22f, .34f), .04f);
    }

    // ---------------------------------------------------------------- bridges and gates
    private void BuildBridges(ManualRouteSnapshot route)
    {
        var m = _style.Materials; var all = _rooms.SelectMany(r => r.Floors).Concat(_bridges).ToList();
        var used = new HashSet<Rect>();
        foreach (var binding in _environment.Connections)
        {
            var root = NewRoot("Ponte " + binding.ConnectionId); Transform source = binding.Barrier.transform.parent; Rect? area = null;
            foreach (Transform child in source)
            {
                if (child.name != "Corridor floor") continue;
                var full = Footprint(child); area = area.HasValue ? Union(area.Value, full) : full;
                foreach (var piece in _bridges)
                {
                    if (!full.Overlaps(piece) || !used.Add(piece)) continue;
                    int nx = Mathf.Max(1, Mathf.RoundToInt(piece.width / 2)), nz = Mathf.Max(1, Mathf.RoundToInt(piece.height / 2)); float w = piece.width / nx, d = piece.height / nz;
                    for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++)
                        _kit.Box(_kit.Chance(.3f) ? m.FloorA : m.FloorB, new Vector3(piece.xMin + (x + .5f) * w, -.2f, piece.yMin + (z + .5f) * d), new Vector3(w - .06f, .4f, d - .06f), .05f);
                    Underside(piece);
                    BridgeEdge(all, new Vector3(piece.xMin, 0, piece.yMin), Vector3.right, piece.width, Vector3.back); BridgeEdge(all, new Vector3(piece.xMin, 0, piece.yMax), Vector3.right, piece.width, Vector3.forward);
                    BridgeEdge(all, new Vector3(piece.xMin, 0, piece.yMin), Vector3.forward, piece.height, Vector3.left); BridgeEdge(all, new Vector3(piece.xMax, 0, piece.yMin), Vector3.forward, piece.height, Vector3.right);
                }
            }
            Gate(binding);
            _kit.Flush(root); QuietShadows(root);
            if (area.HasValue) _chunks.Add(new Chunk { Root = root.gameObject, Area = area.Value });
        }
    }

    private void BridgeEdge(List<Rect> all, Vector3 from, Vector3 along, float length, Vector3 outward)
    {
        const float step = .25f; float start = -1;
        for (float t = step * .5f; ; t += step)
        {
            var p = from + along * t + outward * .1f; bool open = t < length && !Inside(all, p.x, p.z);
            if (open && start < 0) start = t - step * .5f;
            if (!open && start >= 0)
            {
                float end = Mathf.Min(length, t - step * .5f), run = end - start; int count = Mathf.Max(1, Mathf.RoundToInt(run / 2f)); float w = run / count;
                if (run > .2f)
                    for (int i = 0; i < count; i++)
                    {
                        var point = from + along * (start + (i + .5f) * w);
                        Curb(point + outward * .22f, along, w, .4f, .26f); LightLine(point - outward * .1f, along, w - .2f);
                    }
                start = -1;
            }
            if (t >= length) break;
        }
    }

    /// <summary>Posts that stay, and an energy sheet that belongs to the barrier: it vanishes with it.</summary>
    private void Gate(ManualConnectionBinding binding)
    {
        var m = _style.Materials; var barrier = binding.Barrier.transform; var size = barrier.lossyScale; bool alongX = size.x > size.z;
        var foot = new Vector3(barrier.position.x, 0, barrier.position.z); float half = (alongX ? size.x : size.z) * .5f; Vector3 along = alongX ? Vector3.right : Vector3.forward;
        for (int side = -1; side <= 1; side += 2)
        {
            var p = foot + along * side * (half + .3f);
            _kit.Box(m.Rack, p + Vector3.up * 1.1f, new Vector3(.62f, 2.7f, .62f), .08f); _kit.Box(m.Trim, p + Vector3.up * 2.48f, new Vector3(.74f, .14f, .74f), .04f);
            _kit.Box(m.Cyan, p + Vector3.up * 1.15f + along * -side * .3f, alongX ? new Vector3(.05f, 1.9f, .16f) : new Vector3(.16f, 1.9f, .05f), .01f);
        }
        var kit = new ServerCoreKit(m, new System.Random(binding.ConnectionId), true, Keep) { Layer = SceneryLayer };
        float width = half * 2;
        kit.Box(m.Barrier, new Vector3(0, 1.1f, 0), new Vector3(width, 2.1f, .08f), .01f);
        for (int i = 0; i < 4; i++) kit.Box(m.Cyan, new Vector3(0, .2f + i * .6f, 0), new Vector3(width, .1f, .16f), .02f);
        kit.Box(m.Rack, new Vector3(0, 1.1f, 0), new Vector3(.95f, .95f, .34f), .06f, Quaternion.Euler(0, 0, 45)); // a closed bolt reads as "locked"
        kit.Box(m.CoreInner, new Vector3(0, 1.1f, 0), new Vector3(.3f, .3f, .42f), .02f, Quaternion.Euler(0, 0, 45));
        var root = new GameObject("Barreira de dados").transform; root.SetParent(barrier, false);
        root.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z); root.position = foot;
        var sheet = new GameObject("Folha").transform; sheet.SetParent(root, false); sheet.localRotation = Quaternion.Euler(0, alongX ? 0 : 90, 0);
        kit.Flush(sheet, false);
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
                if (Inside(pair.Key.Floors, p.x, p.y)) continue;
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
