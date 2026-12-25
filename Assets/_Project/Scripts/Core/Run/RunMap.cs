using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>A straight passage between two rooms, in world coordinates: from door to door, as wide as a door.</summary>
public readonly struct RunCorridor
{
    public readonly int EdgeId; public readonly Vector3 From, To; public readonly float Width;
    public RunCorridor(int edgeId, Vector3 from, Vector3 to, float width) { EdgeId = edgeId; From = from; To = to; Width = width; }
    public float Length => (To - From).magnitude;
    public Vector3 Direction => (To - From).normalized;
}

/// <summary>The boss arena, apart from the other rooms while its art is being designed. Doors only at multiples of <see cref="DoorStep"/> degrees.</summary>
public sealed class BossArenaSpec
{
    public float FloorRadius = 14f, ReserveRadius = 17f, DoorStep = 45f;
}

public sealed class RunMapNode
{
    public int Id { get; internal set; }
    public ManualNodeKind Kind { get; internal set; }
    public RoomFamily Family { get; internal set; }
    public RoomShape Shape { get; internal set; }
    /// <summary>World position of the room's centre (free floor).</summary>
    public Vector3 Center { get; internal set; }
}

/// <summary>
/// The whole map of one universe, drawn from a seed: where the two forks are, how long each branch is, the shape of every room and
/// where each one stands. No scene. <see cref="RunMapGenerator"/> builds it.
/// </summary>
public sealed class RunMap
{
    public ulong Seed { get; internal set; }
    public int StartNode => 0;
    public int BossNode => Nodes.Count - 1;
    public List<RunMapNode> Nodes { get; } = new List<RunMapNode>();
    public List<ManualConnectionDefinition> Connections { get; } = new List<ManualConnectionDefinition>();
    public List<ManualExclusiveGroup> Groups { get; } = new List<ManualExclusiveGroup>();
    public List<int[]> Paths { get; } = new List<int[]>();
    public List<RunCorridor> Corridors { get; } = new List<RunCorridor>();
    /// <summary>One code per path: its sequence of room families. Two runs that share a code play the same sequence of rooms.</summary>
    public List<string> PathCodes { get; } = new List<string>();
    /// <summary>Placements tried before this one fitted.</summary>
    public int Attempts { get; internal set; }
}

/// <summary>This seed gives no valid map: another seed may.</summary>
public sealed class RunMapException : InvalidOperationException { public RunMapException(string message) : base(message) { } }

/// <summary>Draws a <see cref="RunMap"/>. Same seed, same map. Every rule of the run's rhythm lives here.</summary>
public static class RunMapGenerator
{
    private const ulong Stream = 0x4D41_5000_0000_0010UL;
    /// <summary>Encounters per path, the boss included (as the authored route counted them: 6, 7, 7 and 8).</summary>
    public const int MinEncounters = 6, MaxEncounters = 8;
    /// <summary>Rooms per path between the start and the boss, the repair room included.</summary>
    public const int MinRooms = 6, MaxRooms = 8;
    public const int MinFightsBeforeElite = 3, MaxSquaresPerPath = 2;
    public const float MinCorridor = 7f, MaxCorridor = 15f;
    private const float RoomGap = 4f, NeighbourGap = 3f, CorridorRoomGap = 4.5f, CorridorGap = 5.4f, StartRadius = 8.5f, TunnelGap = 1.5f;
    private const int LargestPack = 11, Draws = 60, Contours = 3, Placements = 6;

    public static RunMap Generate(ulong seed, RoomFamilySet families, float coverChance = 0f, BossArenaSpec boss = null)
    {
        if (families == null) throw new ArgumentNullException(nameof(families));
        boss ??= new BossArenaSpec(); var rng = new SeededRng(SeedDerivation.SplitMix64(seed ^ Stream)); int attempts = 0;
        for (int draw = 0; draw < Draws; draw++)
        {
            var map = DrawTopology(rng); map.Seed = seed;
            if (!DrawFamilies(map, families, rng)) continue;
            // Some sets of contours cannot be laid at all: few tries each, and new contours before a new route.
            for (int contours = 0; contours < Contours; contours++)
            {
                var outlines = map.Nodes.Select(n => n.Kind == ManualNodeKind.Start ? RoomOutline.Circle(StartRadius) :
                    n.Kind == ManualNodeKind.Boss ? RoomOutline.Circle(boss.FloorRadius, 32) : RoomOutline.Draw(n.Family, rng)).ToArray();
                for (int placement = 0; placement < Placements; placement++)
                {
                    attempts++;
                    var layout = new Layout(map, outlines, boss, rng);
                    if (!layout.TryPlace() || !Finish(map, layout.Outlines, layout, boss, coverChance) || !IsPlayable(map)) continue;
                    map.Attempts = attempts; Encode(map, families.UniverseId); return map;
                }
            }
        }
        throw new RunMapException("No room map fits seed " + seed + ".");
    }

    // ---------------------------------------------------------------- forks and lengths
    private static RunMap DrawTopology(SeededRng rng)
    {
        while (true)
        {
            var map = new RunMap(); int trunk = rng.NextInt(3, 6), firstFork = rng.NextInt(1, trunk - 1), secondFork = rng.NextInt(firstFork + 1, trunk);
            // The repair room is on one fork and the elite on the other, on either side and at any step of the branch.
            int repairFork = rng.NextInt(0, 2), repairSide = rng.NextInt(0, 2), eliteSide = rng.NextInt(0, 2), forks = 0;
            Add(ManualNodeKind.Start); var tail = new List<int> { 0 };
            for (int room = 1; room <= trunk; room++)
            {
                tail = new List<int> { Add(ManualNodeKind.Combat, tail) };
                if (room != firstFork && room != secondFork) continue;
                int decision = tail[0]; var branches = new List<int>[2];
                for (int side = 0; side < 2; side++)
                {
                    int length = rng.NextInt(1, 3), special = side == (forks == repairFork ? repairSide : eliteSide) ? rng.NextInt(0, length) : -1, from = decision;
                    branches[side] = new List<int>();
                    for (int i = 0; i < length; i++)
                        branches[side].Add(from = Add(i != special ? ManualNodeKind.Combat : forks == repairFork ? ManualNodeKind.Repair : ManualNodeKind.Elite, new List<int> { from }));
                }
                map.Groups.Add(new ManualExclusiveGroup(forks == 0 ? "A" : "B", decision, branches[0], branches[1])); forks++;
                tail = new List<int> { branches[0].Last(), branches[1].Last() };
            }
            Add(ManualNodeKind.Boss, tail);
            Enumerate(new List<int> { 0 });
            if (Accept()) return map;

            int Add(ManualNodeKind kind, List<int> from = null)
            {
                int id = map.Nodes.Count; map.Nodes.Add(new RunMapNode { Id = id, Kind = kind });
                if (from != null) foreach (int f in from) map.Connections.Add(new ManualConnectionDefinition(map.Connections.Count, f, id));
                return id;
            }
            void Enumerate(List<int> path)
            {
                int last = path[path.Count - 1];
                if (last == map.BossNode) { map.Paths.Add(path.ToArray()); return; }
                foreach (var edge in map.Connections) if (edge.From == last) Enumerate(new List<int>(path) { edge.To });
            }
            bool Accept()
            {
                foreach (var path in map.Paths)
                {
                    int rooms = path.Length - 2, encounters = 0;
                    foreach (int id in path)
                    {
                        var kind = map.Nodes[id].Kind;
                        if (kind == ManualNodeKind.Elite && encounters < MinFightsBeforeElite) return false;
                        if (kind != ManualNodeKind.Start && kind != ManualNodeKind.Repair) encounters++;
                    }
                    if (rooms < MinRooms || rooms > MaxRooms || encounters < MinEncounters || encounters > MaxEncounters) return false;
                }
                return true;
            }
        }
    }

    // ---------------------------------------------------------------- families
    private static bool DrawFamilies(RunMap map, RoomFamilySet set, SeededRng rng)
    {
        var chosen = new Dictionary<int, RoomFamily>();
        foreach (var node in map.Nodes)
        {
            if (node.Kind == ManualNodeKind.Start || node.Kind == ManualNodeKind.Boss) { node.Family = RoomFamily.Round; continue; }
            var banned = new HashSet<RoomFamily>(); var parents = map.Connections.Where(e => e.To == node.Id).Select(e => e.From).ToList();
            // Neighbours, and the other option of the same fork: the choice should look like a choice.
            foreach (var edge in map.Connections)
                if ((parents.Contains(edge.From) && edge.To != node.Id || edge.To == node.Id) && chosen.TryGetValue(edge.To == node.Id ? edge.From : edge.To, out var near)) banned.Add(near);
            bool square = map.Paths.Where(p => p.Contains(node.Id)).All(p => p.Count(id => chosen.TryGetValue(id, out var f) && RoomFamilySet.IsSquare(f)) < MaxSquaresPerPath);
            var seen = new HashSet<RoomFamily>(map.Paths.Where(p => p.Contains(node.Id)).SelectMany(p => p.TakeWhile(id => id != node.Id)).Where(chosen.ContainsKey).Select(id => chosen[id]));
            var options = set.Families.Where(f => !banned.Contains(f) && (square || !RoomFamilySet.IsSquare(f))).ToList();
            if (options.Count == 0) return false;
            // A family already met on the way is four times rarer.
            int pick = rng.WeightedChoice(options.Select(f => seen.Contains(f) ? .25 : 1.0).ToList());
            node.Family = options[pick]; chosen.Add(node.Id, node.Family);
        }
        return true;
    }

    // ---------------------------------------------------------------- placement
    /// <summary>One try at laying the rooms on the plane. Positions are those of each outline's own origin.</summary>
    private sealed class Layout
    {
        public readonly Vector2[] At; public readonly Vector2[] Direction, From, To; // per node; per connection
        /// <summary>The rooms as this layout turned them.</summary>
        public RoomOutline[] Outlines => _outlines;
        private readonly RunMap _map; private readonly RoomOutline[] _outlines; private readonly BossArenaSpec _boss; private readonly SeededRng _rng;
        private readonly bool[] _placed, _linked; private readonly float[] _heading;

        public Layout(RunMap map, RoomOutline[] outlines, BossArenaSpec boss, SeededRng rng)
        {
            _map = map; _outlines = (RoomOutline[])outlines.Clone(); _boss = boss; _rng = rng; int nodes = map.Nodes.Count, edges = map.Connections.Count;
            At = new Vector2[nodes]; _placed = new bool[nodes]; _heading = new float[nodes]; Direction = new Vector2[edges]; From = new Vector2[edges]; To = new Vector2[edges]; _linked = new bool[edges];
        }

        private float R(float a, float b) => a + _rng.NextFloat() * (b - a);
        private static Vector2 Unit(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        private static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        private bool IsBoss(int node) => node == _map.BossNode;
        private bool Reach(int node, Vector2 direction, out float reach)
        {
            reach = 0f; if (!IsBoss(node) && !_outlines[node].MayHaveDoor(direction)) return false;
            bool ok = _outlines[node].TryNeck(direction, IsBoss(node) ? _boss.ReserveRadius : 0f, out var neck) && _outlines[node].IsCleanDoor(neck); reach = neck.Reach; return ok;
        }

        public bool TryPlace()
        {
            _placed[0] = true; _heading[0] = R(0f, 360f); int current = 0;
            while (current != _map.BossNode)
            {
                var group = _map.Groups.Find(g => g.DecisionNode == current);
                if (group != null) { int merge = _map.Connections.Find(e => e.From == group.FirstBranch.Last()).To; if (!TryFork(current, group, merge)) return false; current = merge; continue; }
                int next = _map.Connections.Find(e => e.From == current).To; bool ok = false;
                for (int attempt = 0; attempt < 30 && !ok; attempt++) ok = TryStep(current, next, _heading[current] + R(-75f, 75f), R(8f, 13f));
                if (!ok) return false;
                current = next;
            }
            return true;
        }

        /// <summary>Turns a room that has no fixed door yet so that it can open one towards every direction given.</summary>
        private bool Turn(int id, Vector2 door, Vector2? second = null)
        {
            for (int i = 0; i < 60; i++)
            {
                float turn = R(0f, 360f); if (!_outlines[id].MayHaveDoor(door, turn) || second.HasValue && !_outlines[id].MayHaveDoor(second.Value, turn)) continue;
                _outlines[id] = _outlines[id].Turned(turn); return true;
            }
            return false;
        }

        private bool TryStep(int from, int to, float angle, float length)
        {
            if (IsBoss(to)) angle = Mathf.Round(angle / _boss.DoorStep) * _boss.DoorStep;
            var direction = Unit(angle); float a = 0f, b = 0f;
            // The room behind is fixed: look for a good stretch of its wall nearby. The new one can still turn.
            bool found = Reach(from, direction, out a);
            for (int i = 0; i < 6 && !found && !IsBoss(to); i++) { float bent = angle + R(-14f, 14f); direction = Unit(bent); found = Reach(from, direction, out a); if (found) angle = bent; }
            if (!found) return false;
            found = Reach(to, -direction, out b);
            for (int i = 0; i < 4 && !found && Turn(to, -direction); i++) { found = Reach(to, -direction, out b); }
            if (!found) return false;
            At[to] = At[from] + direction * (a + length + b); _heading[to] = angle;
            return TryCommit(to);
        }

        /// <summary>
        /// Both branches walk along the sides of a loop with as many sides as passages, bent a little, and the room where they
        /// meet stands where both last passages have the right length.
        /// </summary>
        private bool TryFork(int decision, ManualExclusiveGroup group, int merge)
        {
            var branches = new[] { group.FirstBranch, group.SecondBranch }; int sides = branches[0].Count + branches[1].Count + 2;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float turn = 360f / sides, open = (180f - turn) * .5f, tilt = _heading[decision] + R(-35f, 35f); bool ok = true, mirrored = _rng.Roll(.5);
                for (int side = 0; side < 2 && ok; side++)
                {
                    int from = decision; float sign = side == 0 != mirrored ? 1f : -1f, angle = tilt + sign * open;
                    foreach (int id in branches[side])
                    { ok = TryStep(from, id, angle + R(-14f, 14f), R(8f, 13f)); if (!ok) break; from = id; angle -= sign * turn; }
                }
                if (ok && TryMerge(decision, branches[0].Last(), branches[1].Last(), merge)) return true;
                foreach (var branch in branches) foreach (int id in branch) Remove(id);
            }
            return false;
        }

        private bool TryMerge(int decision, int first, int second, int merge)
        {
            Vector2 a = At[first], b = At[second], between = b - a; float gap = between.magnitude;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float la = R(7.5f, 14.5f), lb = R(7.5f, 14.5f), ra = _outlines[first].Radius + la + _outlines[merge].Radius, rb = _outlines[second].Radius + lb + _outlines[merge].Radius;
                Vector2 at = default; bool ok = true; float fa = 0f, fb = 0f, ma = 0f, mb = 0f;
                for (int step = 0; step < 6 && ok; step++)
                {
                    // Where circles around both rooms cross, on the side away from the fork. Reaches depend on the direction: refine.
                    float x = (gap * gap + ra * ra - rb * rb) / (2f * gap), h = ra * ra - x * x; if (h <= 0f) { ok = false; break; }
                    var along = between / gap; var across = new Vector2(-along.y, along.x) * Mathf.Sqrt(h);
                    at = a + along * x + (Vector2.Dot(across, At[decision] - a) > 0f ? -across : across);
                    Vector2 da = (at - a).normalized, db = (at - b).normalized;
                    ok = Reach(first, da, out fa) && Reach(second, db, out fb);
                    if (ok && !(_outlines[merge].MayHaveDoor(-da) && _outlines[merge].MayHaveDoor(-db))) ok = Turn(merge, -da, -db);
                    ok = ok && Reach(merge, -da, out ma) && Reach(merge, -db, out mb);
                    if (!ok) break;
                    if (Mathf.Abs(fa + la + ma - ra) < .5f && Mathf.Abs(fb + lb + mb - rb) < .5f) break;
                    ra = fa + la + ma; rb = fb + lb + mb;
                }
                if (!ok) continue;
                At[merge] = at; _heading[merge] = Angle(at - (a + b) * .5f);
                if (TryCommit(merge)) return true;
            }
            return false;
        }

        private void Remove(int id) { _placed[id] = false; foreach (var edge in _map.Connections) if (edge.To == id) _linked[edge.Id] = false; }

        /// <summary>Accepts the room and its incoming passages only if nothing touches anything else.</summary>
        private bool TryCommit(int id)
        {
            var incoming = _map.Connections.FindAll(e => e.To == id); var outline = _outlines[id]; float radius = Radius(id);
            foreach (var edge in incoming)
            {
                Vector2 d = At[id] - At[edge.From]; float distance = d.magnitude; d /= distance;
                if (!Reach(edge.From, d, out float a) || !Reach(id, -d, out float b)) return false;
                float length = distance - a - b; if (length < MinCorridor || length > MaxCorridor) return false;
                Direction[edge.Id] = d; From[edge.Id] = At[edge.From] + d * a; To[edge.Id] = At[id] - d * b;
            }
            for (int other = 0; other < _placed.Length; other++)
            {
                if (!_placed[other] || other == id) continue;
                bool neighbour = incoming.Exists(e => e.From == other); float needed = neighbour ? NeighbourGap : RoomGap;
                if (IsBoss(id)) needed += _boss.ReserveRadius - _boss.FloorRadius;
                if ((At[id] - At[other]).magnitude <= radius + Radius(other) + needed && outline.Gap(At[id], _outlines[other], At[other]) < needed) return false;
                foreach (var edge in incoming) if (edge.From != other && _outlines[other].Gap(At[other], From[edge.Id], To[edge.Id]) < CorridorRoomGap) return false;
            }
            foreach (var edge in _map.Connections)
            {
                if (!_linked[edge.Id]) continue;
                if (outline.Gap(At[id], From[edge.Id], To[edge.Id]) < CorridorRoomGap) return false;
                foreach (var mine in incoming) if (RoomOutline.SegmentDistance(From[mine.Id], To[mine.Id], From[edge.Id], To[edge.Id]) < CorridorGap) return false;
            }
            for (int i = 0; i < incoming.Count; i++) for (int j = i + 1; j < incoming.Count; j++)
                if (RoomOutline.SegmentDistance(From[incoming[i].Id], To[incoming[i].Id], From[incoming[j].Id], To[incoming[j].Id]) < CorridorGap) return false;
            if (!TunnelsFit(id, incoming)) return false;
            _placed[id] = true; foreach (var edge in incoming) _linked[edge.Id] = true;
            return true;
        }

        /// <summary>Beyond both ends of a street the tram is still inside its tunnel: no room and no passage there.</summary>
        private bool TunnelsFit(int id, List<ManualConnectionDefinition> incoming)
        {
            const float half = RoomOutline.StreetWidth * .5f;
            for (int owner = 0; owner < _placed.Length; owner++)
            {
                var street = _outlines[owner].Street; if (street == null || owner != id && !_placed[owner]) continue;
                Vector2 out0 = (street[0] - street[1]).normalized * RoomShape.TunnelLength;
                for (int end = 0; end < 2; end++)
                {
                    Vector2 a = At[owner] + street[end], b = a + (end == 0 ? out0 : -out0);
                    for (int other = 0; other < _placed.Length; other++)
                        if (other != owner && (owner == id ? _placed[other] : other == id) && _outlines[other].Gap(At[other], a, b) < half + TunnelGap) return false;
                    foreach (var edge in _map.Connections)
                        if ((owner == id && _linked[edge.Id] || incoming.Contains(edge)) && RoomOutline.SegmentDistance(a, b, From[edge.Id], To[edge.Id]) < half + RoomShape.DoorWidth * .5f + TunnelGap) return false;
                }
            }
            return true;
        }

        private float Radius(int id) => _outlines[id].Radius;
    }

    private static bool Finish(RunMap map, RoomOutline[] outlines, Layout layout, BossArenaSpec boss, float coverChance)
    {
        map.Corridors.Clear();
        foreach (var node in map.Nodes)
        {
            var doors = map.Connections.Where(e => e.From == node.Id || e.To == node.Id)
                .Select(e => (e.Id, e.From == node.Id ? layout.Direction[e.Id] : -layout.Direction[e.Id], e.To == node.Id)).ToList();
            var own = new SeededRng(SeedDerivation.SplitMix64(SeedDerivation.SplitMix64(map.Seed ^ Stream) ^ unchecked((ulong)node.Id)));
            int covers = node.Kind == ManualNodeKind.Combat && own.Roll(coverChance) ? own.NextInt(1, 4) : 0;
            node.Shape = RoomShape.Build(outlines[node.Id], doors, node.Kind == ManualNodeKind.Boss ? boss.ReserveRadius : 0f, covers, own.NextULong(), out Vector2 anchor);
            if (node.Shape == null) return false;
            Vector2 centre = layout.At[node.Id] + anchor; node.Center = new Vector3(centre.x, 0f, centre.y);
        }
        // The start stands at the origin of the plane.
        Vector3 origin = map.Nodes[0].Center; foreach (var node in map.Nodes) node.Center -= origin;
        foreach (var edge in map.Connections)
        {
            Vector3 from = new Vector3(layout.From[edge.Id].x, 0f, layout.From[edge.Id].y) - origin, to = new Vector3(layout.To[edge.Id].x, 0f, layout.To[edge.Id].y) - origin;
            map.Corridors.Add(new RunCorridor(edge.Id, from, to, RoomShape.DoorWidth));
        }
        return true;
    }

    /// <summary>Last check on the finished rooms, doors included: whole floor, free centre, space for the largest pack, no room on another.</summary>
    private static bool IsPlayable(RunMap map)
    {
        var pack = new List<ManualEnemySpawn>(); for (int i = 0; i < LargestPack; i++) pack.Add(new ManualEnemySpawn(null, Vector3.zero));
        foreach (var node in map.Nodes)
        {
            if (!node.Shape.Clear(Vector3.zero, 2.4f) || !node.Shape.HasWholeFloor()) return false;
            int turn = 0; if ((node.Kind == ManualNodeKind.Combat || node.Kind == ManualNodeKind.Elite) && node.Shape.Arrange(pack, _ => turn++ % 3 == 0) == null) return false;
            foreach (var other in map.Nodes)
            {
                if (other == node || (other.Center - node.Center).magnitude > 80f) continue;
                foreach (var p in node.Shape.Outline) if (other.Shape.EdgeDistance(node.Center + new Vector3(p.x, 0f, p.y) - other.Center) > -1.5f) return false;
            }
        }
        return true;
    }

    // ---------------------------------------------------------------- memory of past runs
    private static void Encode(RunMap map, string universeId)
    { foreach (var path in map.Paths) map.PathCodes.Add(PathCode(universeId, path.Skip(1).Take(path.Length - 2).Select(id => map.Nodes[id].Family))); }

    /// <summary>48 bits of the family sequence as 8 characters. The enum's numbers are part of the saved code: add families at the end.</summary>
    public static string PathCode(string universeId, IEnumerable<RoomFamily> families)
    {
        ulong hash = 0x5345_5155_454E_4345UL;
        foreach (char c in universeId ?? "") hash = SeedDerivation.SplitMix64(hash ^ c);
        foreach (var family in families) hash = SeedDerivation.SplitMix64(hash ^ (ulong)(family + 1));
        return Convert.ToBase64String(BitConverter.GetBytes(hash), 0, 6).Replace('+', '-').Replace('/', '_');
    }
}
