using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The one place that draws the drawn rooms and passages of the noir, with the pieces of <see cref="NoirRoomArt"/>: buildings at the back
/// and at the sides, wherever they hide no floor, and only a kerb with bollards towards the camera. The rule, the colliders and the pieces
/// that already have a look (lamps, tram, sign, puddle) are made elsewhere. Nothing here may have a collider.
/// </summary>
public static class NoirRunArt
{
    private const float Lowest = 3.4f, Parapet = .35f, NearRoof = 5f, CityEdge = 16f, TunnelHeight = 3.2f, TunnelDepth = RoomShape.TunnelLength - .3f;
    private static readonly float[] Depths = { 5f, 3f, 1.5f, .5f };

    private struct Lot { public NoirRoomArt.Stretch Front; public float Depth, Height; public bool Follows; }

    /// <summary>
    /// One room. <paramref name="shape"/> has the contour, walls, holes, doors (Ports) and the street of the avenue;
    /// <paramref name="data"/> has lamps, tracks, puddles, signs, covers and the box that holds the floor. Returns the component that
    /// darkens the city, which every fight needs.
    /// </summary>
    public static NoirRoomArt DressRoom(Transform root, RoomShape shape, NoirRoomData data, float trackWidth)
    {
        var art = new GameObject("Arte da sala noir").AddComponent<NoirRoomArt>(); art.transform.SetParent(root, false); art.SetContour(shape);
        var style = NoirStyle.Load(); if (!style) return art;
        Add(art.transform, "Piso", shape.FloorMesh(), style.materials.floor, false);
        Vector2 centre = Flat(root.position); var map = NoirCityMap.Of(root); var city = new NoirRoomArt.City(style, centre + shape.Bounds.size);
        // The street goes on past the kerb and between the buildings.
        city.Ground(centre + shape.Bounds.center, shape.Bounds.size + Vector2.one * CityEdge * 2f);

        var walls = new List<RoomWall>(); var island = new List<RoomWall>(); foreach (var wall in shape.Walls) (wall.AroundHole ? island : walls).Add(wall);
        var ends = new HashSet<int>(); if (data.trams.Length > 0 && shape.Street is RoomStreet street) for (int i = 0; i < walls.Count; i++) if (IsEnd(street, walls[i])) ends.Add(i);
        foreach (int i in ends)
        {
            var end = new NoirRoomArt.Stretch(centre + walls[i].A, centre + walls[i].B, walls[i].Outward, walls[i].Outward, walls[i].Outward);
            Terminus(city, map, end, data.trams, centre, trackWidth);
        }
        var lots = new List<Lot>(); float walked = 1.3f;
        for (int i = 0; i < walls.Count; i++)
        {
            if (ends.Contains(i)) continue;
            int before = (i + walls.Count - 1) % walls.Count, after = (i + 1) % walls.Count; var wall = walls[i];
            bool follows = !ends.Contains(before) && Meets(walls[before], wall);
            Split(lots, city, centre + wall.A, centre + wall.B, Meets(walls[before], wall) ? Mitre(walls[before].Outward, wall.Outward) : wall.Outward, Meets(wall, walls[after]) ? Mitre(wall.Outward, walls[after].Outward) : wall.Outward, wall.Outward, follows);
        }
        Build(city, map, lots, ref walked); Skyline(city, map, lots);

        if (island.Count > 2)
        {
            Vector2 middle = Vector2.zero; foreach (var wall in island) middle += wall.A; middle /= island.Count; float radius = float.PositiveInfinity;
            for (int i = 0; i < island.Count; i++)
            {
                var wall = island[i]; var before = island[(i + island.Count - 1) % island.Count]; var after = island[(i + 1) % island.Count]; radius = Mathf.Min(radius, Vector2.Dot(wall.A - middle, -wall.Outward));
                city.Kerb(new NoirRoomArt.Stretch(centre + wall.A, centre + wall.B, Mitre(before.Outward, wall.Outward), Mitre(wall.Outward, after.Outward), wall.Outward), ref walked);
            }
            radius -= .7f; var foot = centre + middle; var tips = new[] { foot, foot + Vector2.up * .3f, foot + Vector2.left * .3f, foot + Vector2.right * .3f };
            if (radius > .8f) city.Fountain(foot, radius, Mathf.Clamp(map.TallestOver(tips, 2.4f), 1.3f, 2.4f));
        }
        city.Flush(art.transform, "Cidade em volta");

        foreach (var cover in data.covers)
        {
            // Under its collider, as in the fixed rooms, so the camera can fade it when Dante stands behind.
            var piece = new GameObject("Cobertura noir").transform; piece.SetParent(art.transform, false); piece.localPosition = cover.point + Vector3.up * cover.size.y * .5f; piece.localRotation = Quaternion.Euler(0f, cover.yaw, 0f);
            foreach (var solid in Physics.OverlapSphere(piece.position, .05f, Physics.AllLayers, QueryTriggerInteraction.Ignore)) if (solid is BoxCollider && (solid.transform.position - piece.position).sqrMagnitude < .01f) { piece.SetParent(solid.transform, true); break; }
            NoirRoomArt.Cover(piece, Vector3.zero, cover.size);
        }
        var rain = new GameObject("Chuva da sala").transform; rain.SetParent(root, false); rain.localPosition = new Vector3(shape.Bounds.center.x, 0f, shape.Bounds.center.y);
        NoirRoomArt.Rain(rain, shape.Bounds.size);
        return art;
    }

    /// <summary>One passage, from door to door. <paramref name="root"/> stands in its middle with local z along it.</summary>
    public static void DressPassage(Transform root, float width, float length)
    {
        var style = NoirStyle.Load(); if (!style) return;
        var floor = new Mesh { name = "Piso da passagem" }; float x = width * .5f, z = length * .5f;
        floor.vertices = new[] { new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z) }; floor.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        floor.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; floor.RecalculateBounds(); Add(root, "Piso", floor, style.materials.floor, false);
        var map = NoirCityMap.Of(root); var city = new NoirRoomArt.City(style, Flat(root.position));
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 outward = Flat(root.right) * s, middle = Flat(root.position) + outward * x, along = Flat(root.forward) * z; var lots = new List<Lot>(); float walked = 1.3f;
            Split(lots, city, middle - along, middle + along, outward, outward, outward, false); Build(city, map, lots, ref walked); Skyline(city, map, lots);
        }
        city.Flush(root, "Beco");
    }

    /// <summary>One closed gate, as tall as it can be. <paramref name="root"/> stands on the floor, local x across the passage; it is hidden while the gate is open.</summary>
    public static void DressGate(Transform root, float width, float thickness)
    {
        Vector2 foot = Flat(root.position), side = Flat(root.right) * width * .5f; float height = Mathf.Clamp(NoirCityMap.Of(root).TallestOver(new[] { foot - side * .8f, foot, foot + side * .8f }, 2.8f, true), 1.4f, 2.8f);
        NoirRoomArt.Gate(root, Vector3.up * height * .5f, new Vector3(width, height, thickness * .6f));
    }

    // ------------------------------------------------------------------ what stands where

    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
    private static bool Meets(in RoomWall a, in RoomWall b) => (a.B - b.A).sqrMagnitude < 1e-4f;
    private static Vector2 Mitre(Vector2 a, Vector2 b) => (a + b) / Mathf.Max(1f + Vector2.Dot(a, b), .4f);

    /// <summary>The wall where the rails leave the room.</summary>
    private static bool IsEnd(RoomStreet street, in RoomWall wall)
    {
        Vector2 along = RoomShape.Rotate(Vector2.up, street.Yaw), at = (wall.A + wall.B) * .5f - street.Center;
        return Mathf.Abs(Vector2.Dot(along, wall.Outward)) > .98f && Mathf.Abs(Mathf.Abs(Vector2.Dot(at, along)) - street.Length * .5f) < .6f && Mathf.Abs(Vector2.Dot(at, wall.A - wall.B)) < street.Width * .5f * wall.Length;
    }

    /// <summary>A long wall becomes several fronts of 5 to 8 m; a short one, as in a curve, stays whole.</summary>
    private static void Split(List<Lot> lots, NoirRoomArt.City city, Vector2 a, Vector2 b, Vector2 outA, Vector2 outB, Vector2 normal, bool follows)
    {
        float length = (b - a).magnitude; Vector2 along = (b - a) / length;
        for (float at = 0f; at < length - .01f;)
        {
            float width = Mathf.Min(city.Range(5f, 8f), length - at); if (length - at - width < 2.8f) width = length - at;
            bool first = at <= 0f, last = at + width >= length - .01f;
            lots.Add(new Lot { Front = new NoirRoomArt.Stretch(a + along * at, a + along * (at + width), first ? outA : normal, last ? outB : normal, normal), Follows = !first || follows }); at += width;
        }
    }

    /// <summary>Side walls may be tall, because the camera looks along them; the far side stays lower so its roof is still on the screen.</summary>
    private static Vector2 Wanted(Vector2 normal) { float far = Mathf.InverseLerp(.35f, .8f, normal.y); return new Vector2(Mathf.Lerp(6.5f, 4.9f, far), Mathf.Lerp(11.5f, 5.9f, far)); }

    private static void Build(NoirRoomArt.City city, NoirCityMap map, List<Lot> lots, ref float walked)
    {
        for (int i = 0; i < lots.Count; i++) { var lot = lots[i]; Measure(map, ref lot); lots[i] = lot; }
        // The list closes on itself: start where a building starts.
        int start = 0; for (int i = 0; i < lots.Count; i++) if (Breaks(lots[(i + lots.Count - 1) % lots.Count], lots[i])) { start = i; break; }
        for (int k = 0; k < lots.Count;)
        {
            var lot = lots[(start + k) % lots.Count];
            if (lot.Height <= 0f) { city.Kerb(lot.Front, ref walked); k++; continue; }
            var front = new List<NoirRoomArt.Stretch>(); float length = 0f, allowed = lot.Height, depth = lot.Depth, facing = 0f; int first = k; var previous = lots[(start + k + lots.Count - 1) % lots.Count];
            do
            {
                lot = lots[(start + k) % lots.Count]; front.Add(lot.Front); length += lot.Front.Length; allowed = Mathf.Min(allowed, lot.Height); depth = Mathf.Min(depth, lot.Depth); facing += lot.Front.Normal.y * lot.Front.Length; k++;
            }
            while (k < lots.Count && length + lots[(start + k) % lots.Count].Front.Length < 8.5f && !Breaks(lot, lots[(start + k) % lots.Count]));
            var next = lots[(start + k) % lots.Count]; var wanted = Wanted(new Vector2(0f, facing / length)); float height = Mathf.Min(city.Range(wanted.x, wanted.y), allowed);
            bool Beside(in Lot a, in Lot b) => b.Follows && a.Height > 0f && b.Height > 0f && Vector2.Dot(a.Front.Normal, b.Front.Normal) > .77f;
            bool Touches(in Lot a, in Lot b) => b.Follows && a.Height > 0f && b.Height > 0f;
            city.Building(front, new NoirRoomArt.BuildingLook { Depth = depth, Height = height, FirstOpen = !Touches(previous, lots[(start + first) % lots.Count]), LastOpen = !Touches(lot, next), LastLine = !Beside(lot, next), Roof = allowed - height > 1.6f });
            for (int i = first; i < k; i++) { var built = lots[(start + i) % lots.Count]; built.Height = height; built.Depth = depth; lots[(start + i) % lots.Count] = built; }
            walked = 1.3f;
        }
    }

    /// <summary>These two are not the same building: a corner, a gap, or a kerb between them.</summary>
    private static bool Breaks(in Lot a, in Lot b) => !b.Follows || a.Height <= 0f || b.Height <= 0f || Vector2.Dot(a.Front.Normal, b.Front.Normal) < .77f || Mathf.Abs(a.Height - b.Height) > 3f;

    /// <summary>Depth and height that this lot can carry; height 0 leaves only the kerb.</summary>
    private static void Measure(NoirCityMap map, ref Lot lot)
    {
        lot.Height = 0f; var s = lot.Front; if (s.Normal.y < -.15f) return; // its back would face the camera
        var wanted = Wanted(s.Normal); Vector2 along = (s.B - s.A).normalized; var points = new Vector2[6];
        // With a place up the screen from here, this roof stands between it and the camera: small, or it fills the corner of the screen.
        bool near = !map.IsBehindAll(new[] { s.A + s.Normal * 6f, s.B + s.Normal * 6f }, 14f); if (near) wanted = Vector2.Min(wanted, new Vector2(Lowest, NearRoof));
        foreach (float depth in Depths)
        {
            if (near && depth > 1.5f) continue;
            Vector2 backA = s.A + s.OutA * depth, backB = s.B + s.OutB * depth; if (Vector2.Dot(backB - backA, along) < .3f || !map.IsFree(s.A, s.B, backB, backA)) continue;
            points[0] = s.A + s.OutA * .05f; points[1] = s.B + s.OutB * .05f; points[2] = (points[0] + points[1]) * .5f; points[3] = backA; points[4] = backB; points[5] = (backA + backB) * .5f;
            float height = map.TallestOver(points, wanted.y + Parapet) - Parapet; if (height <= lot.Height) continue;
            lot.Height = height; lot.Depth = depth; if (height >= wanted.x) break;
        }
        if (lot.Height < Lowest) { lot.Height = 0f; return; }
        map.Take(s.A, s.B, s.B + s.OutB * lot.Depth, s.A + s.OutA * lot.Depth);
    }

    /// <summary>Taller and darker buildings behind the first row, where the camera can afford them.</summary>
    private static void Skyline(NoirRoomArt.City city, NoirCityMap map, List<Lot> lots)
    {
        foreach (var lot in lots)
        {
            var s = lot.Front; if (lot.Height <= 0f || s.Length < 4f || s.Normal.y < -.1f) continue;
            const float depth = 5f; Vector2 along = (s.B - s.A).normalized * (s.Length * .5f + .8f), foot = s.Middle + s.Normal * 9f, back = foot + s.Normal * depth;
            var points = new[] { foot - along, foot, foot + along, back - along, back + along }; if (!map.IsFree(foot - along, foot + along, back + along, back - along, 5f) || !map.IsBehindAll(points, 15f)) continue;
            float height = Mathf.Min(city.Range(12.5f, 15f), map.TallestOver(points, 15.2f) - Parapet); if (height < lot.Height + 1f) continue;
            map.Take(foot - along, foot + along, back + along, back - along);
            city.Building(new[] { new NoirRoomArt.Stretch(foot - along, foot + along, s.Normal, s.Normal, s.Normal) }, new NoirRoomArt.BuildingLook { Depth = depth, Height = height, FirstOpen = true, LastOpen = true, Plain = true });
        }
    }

    /// <summary>Where the trams leave: a building over both mouths when the camera allows it, or a low vault over each track.</summary>
    private static void Terminus(NoirRoomArt.City city, NoirCityMap map, NoirRoomArt.Stretch end, NoirRoomData.Track[] tracks, Vector2 centre, float trackWidth)
    {
        Vector2 backA = end.A + end.OutA * TunnelDepth, backB = end.B + end.OutB * TunnelDepth; var points = new[] { end.A, end.Middle, end.B, backA, (backA + backB) * .5f, backB };
        float height = end.Normal.y < -.15f ? 0f : map.TallestOver(points, 9f) - Parapet; map.Take(end.A, end.B, backB, backA);
        if (height >= 4.4f) { city.Building(new[] { end }, new NoirRoomArt.BuildingLook { Depth = TunnelDepth, Height = Mathf.Min(height, city.Range(6.6f, 8.6f)), FirstOpen = true, LastOpen = true, FirstStorey = 1 }); return; }
        float walked = 1.3f; city.Kerb(end, ref walked);
        foreach (var track in tracks)
        {
            Vector2 at = centre + Flat(track.point); at += end.Normal * Vector2.Dot(end.A - at, end.Normal);
            // The vault starts as far out as the camera needs to keep the last metres of the street in sight.
            Vector2 half = new Vector2(end.Normal.y, -end.Normal.x) * (trackWidth + .3f) * .5f; float back = 0f; var arch = new Vector2[6];
            for (; back < TunnelDepth - 2.5f; back += .5f)
            {
                for (int i = 0; i < 6; i++) arch[i] = at + end.Normal * (i < 3 ? back : back + 2f) + half * (i % 3 - 1);
                if (map.TallestOver(arch, TunnelHeight) >= TunnelHeight - .3f) break;
            }
            if (back > 0f) city.Cutting(at, end.Normal, trackWidth + .3f, back);
            city.Tunnel(at + end.Normal * back, end.Normal, trackWidth + .3f, TunnelHeight, TunnelDepth - back);
        }
    }

    // ------------------------------------------------------------------ pieces

    private static void Add(Transform parent, string label, Mesh mesh, Material material, bool shadow)
    {
        var piece = new GameObject(label); piece.transform.SetParent(parent, false); piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }
}
