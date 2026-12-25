using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum NoirRoomContent { Start, Rest, Fight, Puddle, Tram, Sign, Blackout, BlackoutHelper, Boss, Bar, Hydrant, Car }

public sealed class NoirRunRoom
{
    public int Id { get; internal set; }
    public RunMapNode Node { get; internal set; }
    public RoomShape Shape => Node.Shape;
    public NoirRoomContent Content { get; internal set; }
    /// <summary>Same data as the fixed rooms, in metres from the room's centre; the size is a box around the whole floor.</summary>
    public NoirRoomData Data { get; internal set; }
    /// <summary>Free floor just inside the first entrance.</summary>
    public Vector3 EntryPoint { get; internal set; }
    public bool IsFight => Content != NoirRoomContent.Start && Content != NoirRoomContent.Rest;
    /// <summary>It has something that a blow brings down or pushes onto whoever is near.</summary>
    public bool HasInteraction => Content == NoirRoomContent.Sign || Content == NoirRoomContent.Bar || Content == NoirRoomContent.Hydrant || Content == NoirRoomContent.Car;
    public bool IsBlackout => Content == NoirRoomContent.Blackout || Content == NoirRoomContent.BlackoutHelper;
}

/// <summary>
/// What each room of a drawn noir map holds. Enemy groups, lamps, clocks and sizes come from the fixed rooms of <see cref="NoirTuning"/>;
/// this only chooses and places them. Same seed and same tuning, same plan. No scene.
/// </summary>
public sealed partial class NoirRunPlan
{
    private const ulong Stream = 0x4E4F_4952_0000_0001UL;
    private const int LargestPack = 11, FreshAttempts = 40;
    public const float TrackGap = 3f, TrackEdge = .9f, LampGap = 9f;
    /// <summary>Clear floor asked around the doors.</summary>
    public const float DoorClearance = 3.5f;

    public RunMap Map { get; private set; }
    public IReadOnlyList<NoirRunRoom> Rooms { get; private set; }
    /// <summary>The seed this run really used.</summary>
    public ulong Seed { get; private set; }

    /// <summary>Round arena with the same floor area as the fixed one.</summary>
    public static BossArenaSpec Arena(NoirTuning tuning)
    {
        var size = tuning.rooms.First(r => r.kind == NoirRoomKind.Boss).size; float radius = Mathf.Sqrt(size.x * size.y / Mathf.PI);
        return new BossArenaSpec { FloorRadius = radius, ReserveRadius = radius + 1f };
    }

    /// <exception cref="RunMapException">This seed gives no valid run: another may.</exception>
    public static NoirRunPlan Draw(ulong seed, NoirTuning tuning)
        => new Planner(RunMapGenerator.Generate(seed, RoomFamilySet.Noir, 0f, Arena(tuning)), tuning, seed).Plan();

    /// <summary>
    /// First run of the chain of <paramref name="seed"/> whose paths are all new to <paramref name="profile"/>, or any valid one after the
    /// limit. <paramref name="requested"/>: the first valid one, seen or not.
    /// </summary>
    public static NoirRunPlan DrawFresh(MetaProgressProfile profile, ulong seed, NoirTuning tuning, bool requested, out bool fresh)
    {
        NoirRunPlan last = null; RunMapException failure = null; fresh = false;
        for (int attempt = 0; attempt < FreshAttempts; attempt++, seed = ProgressionDirector.NextMapSeed(seed))
        {
            try { last = Draw(seed, tuning); } catch (RunMapException exception) { failure = exception; continue; }
            fresh = profile == null || !last.Map.PathCodes.Any(code => profile.HasRoomSequence(RoomFamilySet.Noir.UniverseId, code));
            if (fresh || requested) return last;
        }
        return last ?? throw new RunMapException("No noir run could be drawn: " + failure?.Message);
    }

    public static string FamilyName(RoomFamily family)
    {
        switch (family)
        {
            case RoomFamily.BentStreet: return "rua em curva";
            case RoomFamily.Corner: return "esquina";
            case RoomFamily.Plaza: return "largo";
            case RoomFamily.Roundabout: return "rotatória";
            case RoomFamily.Crossing: return "cruzamento";
            case RoomFamily.Avenue: return "avenida";
            case RoomFamily.Rectangle: return "quadra";
            case RoomFamily.LShape: return "quadra em L";
            default: return "arena";
        }
    }

    // ------------------------------------------------------------------ choice

    private sealed partial class Planner
    {
        private readonly RunMap _map; private readonly NoirTuning _tuning; private readonly ulong _seed; private readonly SeededRng _rng;
        private readonly NoirRunRoom[] _rooms; private readonly NoirRoomData _puddle, _tram, _sign, _dark, _darkHelper, _boss;
        private readonly List<GameObject> _pressure, _backline;

        public Planner(RunMap map, NoirTuning tuning, ulong seed)
        {
            _map = map; _tuning = tuning; _seed = seed; _rng = new SeededRng(SeedDerivation.SplitMix64(seed ^ Stream));
            _rooms = map.Nodes.Select(n => new NoirRunRoom { Id = n.Id, Node = n }).ToArray();
            NoirRoomData Find(string label, Func<NoirRoomData, bool> match) => tuning.rooms.FirstOrDefault(match) ?? throw new InvalidOperationException("NoirTuning has no room to copy: " + label);
            bool Helped(NoirRoomData r) => r.enemies.Any(g => g.role == NoirEnemyRole.LampHelper);
            _puddle = Find("puddle", r => r.puddles.Length > 0); _tram = Find("tram", r => r.trams.Length > 1); _sign = Find("sign", r => r.signs.Length > 0);
            _dark = Find("blackout", r => r.kind == NoirRoomKind.Blackout && !Helped(r)); _darkHelper = Find("blackout with helper", r => r.kind == NoirRoomKind.Blackout && Helped(r));
            _boss = Find("boss", r => r.kind == NoirRoomKind.Boss);
            var pool = tuning.rooms.Where(r => r.kind != NoirRoomKind.Boss).SelectMany(r => r.enemies).Select(g => g.prefab).Distinct().ToList();
            _pressure = pool.Where(p => !FirstSectorEncounterLayout.IsBackline(p)).ToList(); _backline = pool.Where(FirstSectorEncounterLayout.IsBackline).ToList();
        }

        public NoirRunPlan Plan()
        {
            PlaceQuiet(_map.StartNode, NoirRoomContent.Start, "Rua de chegada");
            foreach (var node in _map.Nodes) if (node.Kind == ManualNodeKind.Repair) PlaceQuiet(node.Id, NoirRoomContent.Rest, "Trégua");
            PlaceBoss(); PlaceBlackouts(); PlaceOrdinary();
            return new NoirRunPlan { Map = _map, Rooms = _rooms, Seed = _seed };
        }

        private bool IsOrdinary(int id) => _map.Nodes[id].Kind == ManualNodeKind.Combat || _map.Nodes[id].Kind == ManualNodeKind.Elite;
        private Builder Begin(int id, int salt) => new Builder(_map.Nodes[id], new SeededRng(SeedDerivation.SplitMix64(SeedDerivation.SplitMix64(_seed ^ Stream ^ unchecked((ulong)id)) ^ (ulong)salt)), _tuning);

        private void Accept(int id, NoirRoomContent content, Builder builder, string name, NoirRoomKind kind)
        {
            var room = _rooms[id]; room.Content = content; room.EntryPoint = builder.Entry();
            string where = room.Shape.Family == RoomFamily.Round ? "" : " · " + FamilyName(room.Shape.Family);
            room.Data = builder.ToData(name + where, kind);
        }

        private void PlaceQuiet(int id, NoirRoomContent content, string name)
        {
            var builder = Begin(id, 1);
            if (!builder.Scenery(content == NoirRoomContent.Start ? 2 : 4) || !builder.Connected()) throw Fail(id, "lamps");
            Accept(id, content, builder, name, NoirRoomKind.Ordinary);
        }

        private void PlaceBoss()
        {
            var builder = Begin(_map.BossNode, 1);
            if (!builder.Arena(_boss)) throw Fail(_map.BossNode, "boss lamps");
            Accept(_map.BossNode, NoirRoomContent.Boss, builder, _boss.name, NoirRoomKind.Boss);
        }

        /// <summary>Exactly two on every path, never in a row nor as the first fight, and only the second has the helper.</summary>
        private void PlaceBlackouts()
        {
            int first = _map.Paths[0][1];
            var nodes = _map.Nodes.Where(n => n.Kind == ManualNodeKind.Combat && n.Id != first).Select(n => n.Id).ToList(); var choices = new List<(HashSet<int> set, double order)>();
            for (int mask = 1; mask < 1 << nodes.Count; mask++)
            {
                var set = new HashSet<int>(); for (int i = 0; i < nodes.Count; i++) if ((mask >> i & 1) != 0) set.Add(nodes[i]);
                bool valid = set.Count <= 6;
                foreach (var path in _map.Paths)
                {
                    if (!valid) break;
                    int count = 0; for (int i = 1; i < path.Length; i++) if (set.Contains(path[i])) { count++; valid &= !set.Contains(path[i - 1]); }
                    valid &= count == 2;
                }
                // An avenue in the dark is one tram less: only when nothing else is left.
                if (valid) choices.Add((set, _rng.NextDouble() + set.Count(id => _map.Nodes[id].Family == RoomFamily.Avenue)));
            }
            var tried = new Dictionary<int, Builder>();
            foreach (var (set, _) in choices.OrderBy(c => c.order))
            {
                bool fits = true;
                foreach (int id in set)
                {
                    bool helper = _map.Paths.First(p => p.Contains(id)).First(set.Contains) != id; int key = id * 2 + (helper ? 1 : 0);
                    if (!tried.TryGetValue(key, out var builder))
                    {
                        builder = Begin(id, helper ? 3 : 2); var template = helper ? _darkHelper : _dark;
                        if (!builder.Blackout(template.lamps) || !builder.Enemies(Vary(template, id, _dark.enemies.Concat(_darkHelper.enemies))) || !builder.Connected()) builder = null;
                        tried.Add(key, builder);
                    }
                    if (!(fits = builder != null)) break;
                }
                if (!fits) continue;
                foreach (int id in set)
                {
                    bool helper = _map.Paths.First(p => p.Contains(id)).First(set.Contains) != id;
                    Accept(id, helper ? NoirRoomContent.BlackoutHelper : NoirRoomContent.Blackout, tried[id * 2 + (helper ? 1 : 0)], (helper ? _darkHelper : _dark).name, NoirRoomKind.Blackout);
                }
                return;
            }
            throw new RunMapException("No pair of blackout rooms fits seed " + _seed + ".");
        }

        private bool Try(int id, NoirRoomContent content)
        {
            var builder = Begin(id, 10 + (int)content); bool elite = _map.Nodes[id].Kind == ManualNodeKind.Elite; NoirRoomData template; int extra = elite ? 2 : 0;
            switch (content)
            {
                case NoirRoomContent.Tram: template = _tram; if (!builder.Trams(_tram.trams)) return false; break;
                case NoirRoomContent.Sign: template = _sign; if (!builder.Sign(_sign.signs[0])) return false; break;
                case NoirRoomContent.Bar: template = _sign; if (!builder.Bar()) return false; break;
                case NoirRoomContent.Hydrant: template = Any(); if (!builder.Hydrant()) return false; break;
                case NoirRoomContent.Car: template = Any(); if (!builder.Car()) return false; break;
                case NoirRoomContent.Puddle: template = _puddle; if (!builder.Puddle(_puddle.puddles[0])) return false; break;
                default: template = Any(); break;
            }
            NoirRoomData Any() => new[] { _puddle, _tram, _sign }[builder.Rng.NextInt(0, 3)];
            // The counter, the stage and the car are cover already.
            bool bar = content == NoirRoomContent.Bar; if (!bar) builder.Covers(content == NoirRoomContent.Car ? template.covers.Take(1) : template.covers);
            if (!builder.Enemies(Vary(template, id, _puddle.enemies.Concat(_tram.enemies).Concat(_sign.enemies), extra)) || !bar && !builder.Scenery(4) || !builder.Connected()) return false;
            string name = NameOf(content) ?? template.name;
            Accept(id, content, builder, elite ? name + " (reforçada)" : name, NoirRoomKind.Ordinary); return true;
        }

        private RunMapException Fail(int id, string what) => new RunMapException("No room for the " + what + " of room " + id + " (" + _map.Nodes[id].Family + ") of seed " + _seed + ".");

        /// <summary>The enemies of a fixed room, each small group sometimes swapped for another of the same line. Helper and packs stay.</summary>
        private List<(GameObject prefab, NoirEnemyRole role)> Vary(NoirRoomData template, int id, IEnumerable<NoirRoomData.EnemyGroup> source, int extra = 0)
        {
            var rng = new SeededRng(SeedDerivation.SplitMix64(_seed ^ Stream ^ ((ulong)id << 32))); var allowed = new HashSet<GameObject>(source.Select(g => g.prefab)); var result = new List<(GameObject, NoirEnemyRole)>();
            GameObject Other(GameObject prefab)
            {
                var line = (FirstSectorEncounterLayout.IsBackline(prefab) ? _backline : _pressure).Where(p => p != prefab && allowed.Contains(p) && !IsPack(p)).ToList();
                return line.Count > 0 ? line[rng.NextInt(0, line.Count)] : prefab;
            }
            foreach (var group in template.enemies)
            {
                bool swap = group.role == NoirEnemyRole.Common && !IsPack(group.prefab) && rng.Roll(.4); var prefab = swap ? Other(group.prefab) : group.prefab;
                foreach (var _ in group.spots) result.Add((prefab, group.role));
            }
            var singles = _pressure.Where(p => allowed.Contains(p) && !IsPack(p)).ToList();
            for (int i = 0; i < extra && result.Count < LargestPack && singles.Count > 0; i++) result.Add((singles[rng.NextInt(0, singles.Count)], NoirEnemyRole.Common));
            return result;
        }

        private static bool IsPack(GameObject prefab) => prefab && prefab.TryGetComponent(out EnemyVariant variant) && variant.ArchetypeId == ArchetypeId.Swarm;
    }

    // ------------------------------------------------------------------ placing in one room

    private sealed partial class Builder
    {
        public readonly SeededRng Rng;
        private readonly RoomShape _shape; private readonly NoirTuning _tuning;
        private readonly List<Vector2> _lamps = new List<Vector2>(); private readonly List<NoirRoomData.Cover> _coverData = new List<NoirRoomData.Cover>(); private readonly List<RoomCover> _covers = new List<RoomCover>();
        private readonly List<NoirRoomData.Track> _tracks = new List<NoirRoomData.Track>(); private readonly List<NoirRoomData.Puddle> _puddles = new List<NoirRoomData.Puddle>(); private readonly List<NoirRoomData.Sign> _signs = new List<NoirRoomData.Sign>();
        private readonly List<(GameObject prefab, NoirEnemyRole role, Vector3 at)> _enemies = new List<(GameObject, NoirEnemyRole, Vector3)>();

        public Builder(RunMapNode node, SeededRng rng, NoirTuning tuning) { _shape = node.Shape; Rng = rng; _tuning = tuning; }

        private float R(float a, float b) => a + Rng.NextFloat() * (b - a);
        private Vector2 Anywhere() => new Vector2(R(_shape.Bounds.xMin, _shape.Bounds.xMax), R(_shape.Bounds.yMin, _shape.Bounds.yMax));
        private static Vector3 V3(Vector2 p) => new Vector3(p.x, 0f, p.y);
        private float ToDoor(Vector2 p) => _shape.Ports.Count == 0 ? float.PositiveInfinity : _shape.Ports.Min(port => (port.Point - p).magnitude);

        // ---------------- hazards
        /// <summary>One track each way along the street, with the clocks of the fixed room and safe floor between and beside them.</summary>
        public bool Trams(NoirRoomData.Track[] clocks)
        {
            if (!(_shape.Street is RoomStreet street)) return false;
            float width = _tuning.tram.width, aside = (width + TrackGap) * .5f; if (aside + width * .5f + TrackEdge > street.Width * .5f + .01f) return false;
            int early = Rng.NextInt(0, 2);
            for (int i = 0; i < 2; i++)
            {
                var at = street.Center + RoomShape.Rotate(new Vector2(i == 0 ? -aside : aside, 0f), street.Yaw); var clock = clocks[(i + early) % 2];
                _tracks.Add(new NoirRoomData.Track { point = V3(at), yaw = street.Yaw + i * 180f, length = street.Length, firstWarning = clock.firstWarning, interval = clock.interval });
            }
            return true;
        }

        public bool Puddle(NoirRoomData.Puddle source)
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                Vector2 at = Anywhere(); float yaw = R(0f, 180f); var area = new RoomCover(at, new Vector2(source.width, source.length), yaw);
                if (at.magnitude > 10f || !Inside(area, .4f) || _shape.Ports.Any(p => area.Blocks(p.Point - p.Normal * 2f, DoorClearance))) continue;
                _puddles.Add(new NoirRoomData.Puddle { point = V3(at), yaw = yaw, width = source.width, length = source.length, startOffset = source.startOffset });
                if (Connected()) return true;
                _puddles.Clear();
            }
            return false;
        }

        public bool Sign(NoirRoomData.Sign source)
        {
            float reach = new Vector2(source.landing.x, source.landing.z).magnitude, radius = _tuning.sign.radius;
            for (int attempt = 0; attempt < 120; attempt++)
            {
                Vector2 at = Anywhere(), way = RoomShape.Rotate(new Vector2(0f, reach), R(0f, 360f)), landing = at + way;
                if ((at + way * .5f).magnitude > 9f || !_shape.Contains(V3(at), 1.5f) || !_shape.Contains(V3(landing), radius + .1f) || ToDoor(at) < DoorClearance + 1f || ToDoor(landing) < DoorClearance + radius) continue;
                _signs.Add(new NoirRoomData.Sign { point = V3(at), landing = V3(way) }); return true;
            }
            return false;
        }

        private bool Inside(in RoomCover area, float margin)
        {
            for (int x = -2; x <= 2; x++) for (int y = -4; y <= 4; y++)
                if (!_shape.Contains(V3(area.Center + RoomShape.Rotate(new Vector2(area.Size.x * x * .25f, area.Size.y * y * .125f), area.Yaw)), margin)) return false;
            return true;
        }

        private RoomCover Area(in NoirRoomData.Track t) => new RoomCover(new Vector2(t.point.x, t.point.z), new Vector2(_tuning.tram.width, t.length), t.yaw);
        private static RoomCover Area(in NoirRoomData.Puddle p) => new RoomCover(new Vector2(p.point.x, p.point.z), new Vector2(p.width, p.length), p.yaw);

        /// <summary>Not on a track, a puddle or under a sign, with this much floor to spare.</summary>
        private bool OffHazards(Vector2 p, float margin)
        {
            foreach (var t in _tracks) if (Area(t).Blocks(p, margin)) return false;
            foreach (var t in _puddles) if (Area(t).Blocks(p, margin)) return false;
            foreach (var s in _signs) if ((new Vector2(s.point.x, s.point.z) - p).magnitude < margin + .3f || (new Vector2(s.point.x + s.landing.x, s.point.z + s.landing.z) - p).magnitude < _tuning.sign.radius + margin) return false;
            return OffProps(p, margin);
        }

        // ---------------- covers
        /// <summary>As many as fit: a room is still good without them.</summary>
        public void Covers(IEnumerable<NoirRoomData.Cover> source)
        {
            foreach (var model in source)
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    Vector2 at = Anywhere(), size = new Vector2(model.size.x, model.size.z); float yaw = _shape.Street is RoomStreet street ? street.Yaw + 90f : R(0f, 180f), half = size.magnitude * .5f;
                    var cover = new RoomCover(at, size, yaw);
                    if (at.magnitude < 3.5f || !Inside(cover, 1.8f) || ToDoor(at) < half + 4.5f || !OffHazards(at, half + TrackEdge) || _covers.Any(c => (c.Center - at).magnitude < half + c.Size.magnitude * .5f + 3f)) continue;
                    _covers.Add(cover); _coverData.Add(new NoirRoomData.Cover { point = V3(at), size = model.size, yaw = yaw });
                    if (Connected()) break;
                    _covers.RemoveAt(_covers.Count - 1); _coverData.RemoveAt(_coverData.Count - 1);
                }
        }

        private bool OffCovers(Vector2 p, float margin) { foreach (var cover in _covers) if (cover.Blocks(p, margin)) return false; return true; }

        // ---------------- lamps
        /// <summary>As many as the fixed room and as far apart, so there is always shadow between two lights.</summary>
        public bool Blackout(Vector3[] source)
        {
            float gap = float.PositiveInfinity;
            for (int i = 0; i < source.Length; i++) for (int j = i + 1; j < source.Length; j++) gap = Mathf.Min(gap, (source[i] - source[j]).magnitude);
            // Never nearer than the fixed rooms; 3 m of floor behind each one so he can fight all around it.
            return Scatter(source.Length, gap, 3f, 60) || Scatter(source.Length, LampGap, 2.5f, 60);
        }

        /// <summary>Only scenery: near the walls, out of the way.</summary>
        public bool Scenery(int wanted)
        {
            for (int count = wanted; count >= 2; count--) if (Scatter(count, 8f, 1.1f, 30, 3.2f)) return true;
            return Scatter(2, 5f, 1.1f, 60, 4f);
        }

        private bool Scatter(int count, float gap, float wall, int rounds, float farthest = float.PositiveInfinity)
        {
            for (int round = 0; round < rounds; round++)
            {
                _lamps.Clear();
                for (int attempt = 0; attempt < 40 * count && _lamps.Count < count; attempt++)
                {
                    var p = Anywhere(); float edge = _shape.EdgeDistance(V3(p));
                    if (edge < wall || edge > farthest || ToDoor(p) < DoorClearance + 1f || !OffHazards(p, 1f) || !OffCovers(p, 1.2f) || _lamps.Any(l => (l - p).magnitude < gap) || _enemies.Any(e => (new Vector2(e.at.x, e.at.z) - p).magnitude < 1f)) continue;
                    _lamps.Add(p);
                }
                if (_lamps.Count == count) return true;
            }
            _lamps.Clear(); return false;
        }

        // ---------------- fighters
        public bool Enemies(List<(GameObject prefab, NoirEnemyRole role)> roster)
        {
            // Beside a track counts as on it: the shove of a tram ends there.
            var spots = _shape.Arrange(roster.Select(r => new ManualEnemySpawn(r.prefab, Vector3.zero)).ToList(), FirstSectorEncounterLayout.IsBackline,
                p => { var at = new Vector2(p.x, p.z); return OffHazards(at, TrackEdge + .1f) && OffCovers(at, 1.2f) && _lamps.All(l => (l - at).magnitude > 1f); });
            if (spots == null) return false;
            for (int i = 0; i < spots.Count; i++) _enemies.Add((roster[i].prefab, roster[i].role, spots[i].Offset));
            return true;
        }

        /// <summary>The approved arrangement of the arena, turned so that its near side is where Dante comes in.</summary>
        public bool Arena(NoirRoomData source)
        {
            var side = Vector2.zero; foreach (var port in _shape.Ports) side += port.Normal; if (side.sqrMagnitude < .01f) side = _shape.Ports[0].Normal;
            float yaw = Mathf.Atan2(-side.x, -side.y) * Mathf.Rad2Deg; Vector2 Turn(Vector3 p) => RoomShape.Rotate(new Vector2(p.x, p.z), yaw);
            foreach (var lamp in source.lamps)
            {
                var at = Turn(lamp); if (!_shape.Contains(V3(at), _tuning.lampRadius + 1.5f) || ToDoor(at) < DoorClearance + 1f) return false;
                _lamps.Add(at);
            }
            foreach (var group in source.enemies) foreach (var spot in group.spots) _enemies.Add((group.prefab, group.role, V3(Turn(spot))));
            return Connected();
        }

        // ---------------- checks
        /// <summary>
        /// Every door and every enemy can be reached on foot without stepping on a puddle: nothing closes a door or splits the room. Trams
        /// do split it, on purpose, only while they pass.
        /// </summary>
        public bool Connected()
        {
            // A car is a wall where it stands and where it stops.
            foreach (var car in _cars) if (!Connected(Moved(car, 0f)) || !Connected(Moved(car, _tuning.car.lane.y))) return false;
            return _cars.Count > 0 || Connected(null);
        }

        private bool Connected(RoomCover? car)
        {
            if (_shape.Ports.Count == 0) return true;
            const float step = .5f; int w = Mathf.CeilToInt(_shape.Bounds.width / step) + 1, h = Mathf.CeilToInt(_shape.Bounds.height / step) + 1; var state = new byte[w * h]; // 0 unknown, 1 walked, 2 blocked
            int Cell(Vector2 p) => Mathf.Clamp(Mathf.RoundToInt((p.x - _shape.Bounds.xMin) / step), 0, w - 1) + w * Mathf.Clamp(Mathf.RoundToInt((p.y - _shape.Bounds.yMin) / step), 0, h - 1);
            Vector2 Point(int cell) => new Vector2(_shape.Bounds.xMin + cell % w * step, _shape.Bounds.yMin + cell / w * step);
            bool Walkable(Vector2 p)
            {
                if (!_shape.Contains(V3(p), .55f) || !OffCovers(p, .55f)) return false;
                foreach (var t in _puddles) if (Area(t).Blocks(p, .8f)) return false;
                foreach (var s in _signs) if ((new Vector2(s.point.x, s.point.z) - p).magnitude < .85f) return false;
                foreach (var l in _lamps) if ((l - p).magnitude < .75f) return false;
                foreach (var h in _hydrants) if ((h - p).magnitude < .85f) return false;
                if (car is RoomCover solid && solid.Blocks(p, .55f) || _bar != null && (Flat(_bar.winch.point) - p).magnitude < .95f) return false;
                return true;
            }
            var queue = new Queue<int>(); int first = Cell(_shape.Ports[0].Point - _shape.Ports[0].Normal * 1.2f); state[first] = 1; queue.Enqueue(first);
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue(), x = cell % w, y = cell / w;
                for (int side = 0; side < 4; side++)
                {
                    int nx = x + (side == 0 ? 1 : side == 1 ? -1 : 0), ny = y + (side == 2 ? 1 : side == 3 ? -1 : 0); if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int next = nx + ny * w; if (state[next] != 0) continue;
                    state[next] = (byte)(Walkable(Point(next)) ? 1 : 2); if (state[next] == 1) queue.Enqueue(next);
                }
            }
            bool Reached(Vector2 p) { for (int x = -2; x <= 2; x++) for (int y = -2; y <= 2; y++) if (state[Cell(p + new Vector2(x, y) * step)] == 1) return true; return false; }
            return _shape.Ports.All(p => Reached(p.Point - p.Normal * 1.2f)) && _enemies.All(e => Reached(new Vector2(e.at.x, e.at.z)));
        }

        /// <summary>First free floor inward from the first entrance; the centre of the starting room.</summary>
        public Vector3 Entry()
        {
            foreach (var port in _shape.Ports)
            {
                if (!port.Incoming) continue;
                for (float d = 1f; d < 16f; d += .5f)
                {
                    var p = port.Point - port.Normal * d;
                    if (_shape.InHall(V3(p), 1.2f) && OffHazards(p, .6f) && OffCovers(p, .8f) && _lamps.All(l => (l - p).magnitude > 1f)) return V3(p);
                }
            }
            return Vector3.zero;
        }

        public NoirRoomData ToData(string name, NoirRoomKind kind) => new NoirRoomData
        {
            name = name, kind = kind, size = _shape.CenteredSize, lamps = _lamps.Select(V3).ToArray(), puddles = _puddles.ToArray(), trams = _tracks.ToArray(), signs = _signs.ToArray(), covers = _coverData.ToArray(), bar = _bar, hydrants = _hydrants.Select(V3).ToArray(), cars = _cars.ToArray(),
            enemies = _enemies.GroupBy(e => (e.prefab, e.role)).Select(g => new NoirRoomData.EnemyGroup { prefab = g.Key.prefab, role = g.Key.role, spots = g.Select(e => e.at).ToArray() }).ToArray()
        };
    }
}
