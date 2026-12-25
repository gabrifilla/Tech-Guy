using System;
using System.Collections.Generic;
using UnityEngine;

public enum RoomHazardKind { Strip, Capacitor }

/// <summary>One scenery hazard of a room. <see cref="Point"/> is relative to the room's centre; strips run along z turned by the yaw.</summary>
public readonly struct RoomHazard
{
    public readonly RoomHazardKind Kind; public readonly Vector3 Point; public readonly float Yaw, Length, Offset;
    public RoomHazard(RoomHazardKind kind, Vector3 point, float yaw = 0f, float length = 0f, float offset = 0f)
    { Kind = kind; Point = point; Yaw = yaw; Length = length; Offset = offset; }

    /// <summary>Half extents of a strip across and along itself.</summary>
    private Vector2 Half => new Vector2(RoomHazardPlan.StripWidth, Length) * .5f;

    /// <summary>Distance from <paramref name="point"/> to the edge of the hazard; zero inside it.</summary>
    public float Distance(Vector3 point)
    {
        var local = RoomShape.Rotate(new Vector2(point.x - Point.x, point.z - Point.z), -Yaw);
        float x = Mathf.Abs(local.x), z = Mathf.Abs(local.y);
        if (Kind == RoomHazardKind.Capacitor) return Mathf.Max(0f, Mathf.Sqrt(x * x + z * z) - RoomHazardPlan.CapacitorRadius);
        x = Mathf.Max(0f, x - Half.x); z = Mathf.Max(0f, z - Half.y); return Mathf.Sqrt(x * x + z * z);
    }

    /// <summary>Points covering the hazard, its edge included.</summary>
    public IEnumerable<Vector3> Samples()
    {
        if (Kind == RoomHazardKind.Capacitor)
        {
            yield return Point;
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < 16; i++)
                    yield return Point + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * RoomHazardPlan.CapacitorRadius * ring * .5f;
            yield break;
        }
        int nx = Mathf.CeilToInt(Half.x * 4f), nz = Mathf.CeilToInt(Half.y * 4f);
        for (int x = 0; x <= nx; x++) for (int z = 0; z <= nz; z++)
        {
            var at = RoomShape.Rotate(new Vector2(Mathf.Lerp(-Half.x, Half.x, x / (float)nx), Mathf.Lerp(-Half.y, Half.y, z / (float)nz)), Yaw);
            yield return Point + new Vector3(at.x, 0f, at.y);
        }
    }
}

/// <summary>
/// Scenery hazards of the run's fights (22/12/2026), with their own seed: electric strips and capacitors, at most
/// <see cref="MaxPerRoom"/> per room and never in the opening fight or the boss room. Runs after every other plan and only
/// reads the route, so no other draw changes. A room without space simply gets fewer. Numbers are provisional.
/// </summary>
public static class RoomHazardPlan
{
    public const ulong Stream = 0x4841_5A41_5244_000AUL;
    public const double RoomChance = .7;
    public const int MaxPerRoom = 2;
    public const float StripWidth = 1.5f, CapacitorRadius = 2.2f, MaxStripOffset = 2f;
    public const float DoorDistance = 4f, SolidDistance = .7f, SpawnDistance = .8f, AnchorDistance = 1.5f, HazardDistance = 1.5f;
    private static readonly float[] StripLengths = { 5f, 6.5f, 8f };
    private const float Cell = .5f, Body = .5f;
    /// <summary>Floor a hazard may cut off from the rest (cells of 0.25 m²): slivers against a wall, never a passage.</summary>
    private const int SliverCells = 12;

    public static bool CanHaveHazards(ManualRouteSnapshot route, ManualNodeDefinition node) =>
        node.IsEncounter && node.Kind != ManualNodeKind.Boss && SpecialRoomPlan.EncountersBefore(route, node.Id) > 0;

    /// <param name="hasCover">Whether a rectangular room has its two covers (spatial rooms carry their own).</param>
    public static Dictionary<int, List<RoomHazard>> Plan(ManualRouteSnapshot route, Func<ManualNodeDefinition, bool> hasCover)
    {
        var result = new Dictionary<int, List<RoomHazard>>();
        if (route == null) return result;
        var corridors = ProceduralRunGeometryPlan.Create(route);
        foreach (var node in route.Nodes)
        {
            if (!CanHaveHazards(route, node)) continue;
            var rng = new SeededRng(SeedDerivation.SplitMix64(SeedDerivation.SplitMix64((route.RewardSeed ?? 0UL) ^ Stream) ^ unchecked((ulong)node.Id)));
            if (!rng.Roll(RoomChance)) continue;
            int mix = rng.NextInt(0, 3), count = mix == 2 ? MaxPerRoom : rng.NextInt(1, MaxPerRoom + 1);
            var room = new Room(node, Doors(route, corridors, node.Id), hasCover != null && hasCover(node));
            for (int i = 0; i < count; i++)
                room.TryPlace(mix == 0 || mix == 2 && i == 0 ? RoomHazardKind.Strip : RoomHazardKind.Capacitor, rng);
            if (room.Placed.Count > 0) result.Add(node.Id, room.Placed);
        }
        return result;
    }

    /// <summary>Doorways of a room, relative to its centre.</summary>
    public static List<Vector3> Doors(ManualRouteSnapshot route, Dictionary<int, Vector3[]> corridors, int nodeId)
    {
        var doors = new List<Vector3>(); Vector3 centre = route.Node(nodeId).Center;
        foreach (var edge in route.Connections)
        {
            var points = corridors[edge.Id];
            if (edge.From == nodeId) doors.Add(points[0] - centre);
            if (edge.To == nodeId) doors.Add(points[points.Length - 1] - centre);
        }
        return doors;
    }

    /// <summary>Floor at least <paramref name="margin"/> from walls, covers and the central structure.</summary>
    public static bool IsFloor(ManualNodeDefinition node, bool covered, Vector3 point, float margin)
    {
        if (node.Shape != null) return node.Shape.Clear(point, margin);
        if (node.SpatialLayout != null) return node.SpatialLayout.Clear(point, margin);
        return Mathf.Abs(point.x) <= node.ArenaSize.x * .5f - margin && Mathf.Abs(point.z) <= node.ArenaSize.y * .5f - margin &&
            (!covered || FirstSectorContentDefinition.IsClear(point, margin));
    }

    /// <summary>Where the captive NPC may stand: the same search as the director's CapsulePosition, without the NavMesh.</summary>
    public static Vector3 CapsulePoint(ManualNodeDefinition node, bool covered)
    {
        foreach (float radius in new[] { 3.5f, 4.5f, 2.5f, 5.5f })
            for (int step = 0; step < 8; step++)
            {
                var point = Quaternion.Euler(0f, step * 45f, 0f) * Vector3.forward * radius;
                if (IsFloor(node, covered, point, node.Shape != null || node.SpatialLayout != null ? 1.6f : .5f)) return point;
            }
        return Vector3.zero;
    }

    private sealed class Room
    {
        public readonly List<RoomHazard> Placed = new List<RoomHazard>();
        private readonly ManualNodeDefinition _node; private readonly List<Vector3> _doors; private readonly bool _covered;
        private readonly Vector3 _capsule; private readonly int _width, _depth; private readonly bool[] _floor; private int _start = -1;

        public Room(ManualNodeDefinition node, List<Vector3> doors, bool covered)
        {
            _node = node; _doors = doors; _covered = covered; _capsule = CapsulePoint(node, covered);
            _width = Mathf.FloorToInt(node.ArenaSize.x / Cell); _depth = Mathf.FloorToInt(node.ArenaSize.y / Cell);
            _floor = new bool[_width * _depth]; float nearest = float.PositiveInfinity;
            for (int i = 0; i < _floor.Length; i++)
            {
                _floor[i] = IsFloor(node, covered, At(i), Body);
                float distance = doors.Count > 0 ? (At(i) - doors[0]).sqrMagnitude : At(i).sqrMagnitude;
                if (_floor[i] && distance < nearest) { nearest = distance; _start = i; }
            }
        }

        private Vector3 At(int cell) => new Vector3((cell % _width + .5f) * Cell - _node.ArenaSize.x * .5f, 0f, (cell / _width + .5f) * Cell - _node.ArenaSize.y * .5f);

        public void TryPlace(RoomHazardKind kind, SeededRng rng)
        {
            // Every draw happens before the search, so a crowded room does not shift the next hazard's numbers.
            int longest = rng.NextInt(0, StripLengths.Length); float offset = rng.NextFloat() * MaxStripOffset;
            float turn = _node.Shape != null && kind == RoomHazardKind.Strip ? rng.NextFloat() * 90f : 0f; // drawn rooms have no main axis
            var spots = new List<(Vector3 point, float yaw)>();
            float halfX = Mathf.Floor(_node.ArenaSize.x * .5f), halfZ = Mathf.Floor(_node.ArenaSize.y * .5f);
            for (float x = -halfX; x <= halfX; x++) for (float z = -halfZ; z <= halfZ; z++)
            {
                spots.Add((new Vector3(x, 0f, z), turn));
                if (kind == RoomHazardKind.Strip) spots.Add((new Vector3(x, 0f, z), turn + 90f));
            }
            for (int i = spots.Count - 1; i > 0; i--) { int j = rng.NextInt(0, i + 1); (spots[i], spots[j]) = (spots[j], spots[i]); }
            for (int length = kind == RoomHazardKind.Strip ? longest : 0; length >= 0; length--)
                foreach (var (point, yaw) in spots)
                {
                    var hazard = kind == RoomHazardKind.Strip ? new RoomHazard(kind, point, yaw, StripLengths[length], offset) : new RoomHazard(kind, point);
                    if (!Fits(hazard)) continue;
                    Placed.Add(hazard); return;
                }
        }

        private bool Fits(RoomHazard hazard)
        {
            if (!IsFloor(_node, _covered, hazard.Point, SolidDistance) || hazard.Distance(Vector3.zero) < AnchorDistance || hazard.Distance(_capsule) < AnchorDistance) return false;
            foreach (var door in _doors) if (hazard.Distance(door) < DoorDistance) return false;
            foreach (var spawn in _node.Spawns) if (hazard.Distance(spawn.Offset) < SpawnDistance) return false;
            foreach (var sample in hazard.Samples())
            {
                if (!IsFloor(_node, _covered, sample, SolidDistance)) return false;
                foreach (var other in Placed) if (other.Distance(sample) < HazardDistance) return false;
            }
            return LeavesAWayAround(hazard);
        }

        /// <summary>Walking around every hazard still reaches the whole room.</summary>
        private bool LeavesAWayAround(RoomHazard hazard)
        {
            if (_start < 0) return false;
            var blocked = new bool[_floor.Length];
            for (int i = 0; i < blocked.Length; i++)
            {
                if (!_floor[i]) continue;
                Vector3 p = At(i); blocked[i] = hazard.Distance(p) < Body;
                foreach (var other in Placed) blocked[i] |= other.Distance(p) < Body;
            }
            var all = Reach(null); var free = Reach(blocked); int cut = 0;
            for (int i = 0; i < all.Length; i++) if (all[i] && !blocked[i] && !free[i]) cut++;
            return cut <= SliverCells;
        }

        private bool[] Reach(bool[] blocked)
        {
            var seen = new bool[_floor.Length]; var open = new Stack<int>(); Visit(_start);
            while (open.Count > 0)
            {
                int i = open.Pop(), x = i % _width;
                if (x > 0) Visit(i - 1);
                if (x < _width - 1) Visit(i + 1);
                if (i >= _width) Visit(i - _width);
                if (i < _floor.Length - _width) Visit(i + _width);
            }
            return seen;
            void Visit(int i) { if (seen[i] || !_floor[i] || blocked != null && blocked[i]) return; seen[i] = true; open.Push(i); }
        }
    }
}
