using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The bar and what a blow sets off in the drawn rooms: which room gets which, and where each piece stands.</summary>
public sealed partial class NoirRunPlan
{
    private const int WantedInteractions = 2;

    /// <summary>What a blow can set off in a room of this family. Nothing new in the roundabout nor the avenue.</summary>
    public static IReadOnlyList<NoirRoomContent> InteractionsOf(RoomFamily family)
    {
        switch (family)
        {
            // Square rooms are the best place for a bar: the sign is asked there first.
            case RoomFamily.Rectangle: return new[] { NoirRoomContent.Bar, NoirRoomContent.Bar, NoirRoomContent.Car };
            case RoomFamily.LShape: return new[] { NoirRoomContent.Bar };
            case RoomFamily.BentStreet: case RoomFamily.Corner: return new[] { NoirRoomContent.Car, NoirRoomContent.Car, NoirRoomContent.Sign };
            case RoomFamily.Crossing: case RoomFamily.Plaza: return new[] { NoirRoomContent.Hydrant, NoirRoomContent.Hydrant, NoirRoomContent.Sign };
            default: return new[] { NoirRoomContent.Sign };
        }
    }

    private static string NameOf(NoirRoomContent content)
    {
        switch (content)
        {
            case NoirRoomContent.Fight: return "Rua";
            case NoirRoomContent.Bar: return "Bar";
            case NoirRoomContent.Hydrant: return "Hidrante";
            case NoirRoomContent.Car: return "Carro";
            default: return null;
        }
    }

    private sealed partial class Planner
    {
        private readonly HashSet<(int, NoirRoomContent)> _refused = new HashSet<(int, NoirRoomContent)>();

        /// <summary>
        /// Every avenue left has its trams. About half of the others have something to bring down or push, never the same twice in a row;
        /// the rest a puddle or only enemies. A path with fewer than two then gets more where they fit.
        /// </summary>
        private void PlaceOrdinary()
        {
            var left = _map.Nodes.Where(n => IsOrdinary(n.Id) && _rooms[n.Id].Data == null).Select(n => n.Id).ToList();
            foreach (int id in left)
            {
                if (_map.Nodes[id].Family == RoomFamily.Avenue && Try(id, NoirRoomContent.Tram)) continue;
                double roll = _rng.NextDouble(); // always the same number of draws
                if (roll < _tuning.interactionShare) { if (TryInteraction(id)) continue; }
                else if (roll < _tuning.interactionShare + .2 && !Beside(id).Contains(NoirRoomContent.Puddle) && Try(id, NoirRoomContent.Puddle)) continue;
                if (!Try(id, NoirRoomContent.Fight)) throw Fail(id, "enemies");
            }
            foreach (var path in _map.Paths.OrderBy(Count))
            {
                // Plain fights first, a puddle only if that is not enough.
                foreach (int id in path.Where(left.Contains).Where(id => !_rooms[id].HasInteraction && _rooms[id].Content != NoirRoomContent.Tram).OrderBy(id => _rooms[id].Content == NoirRoomContent.Puddle ? 1 : 0).ThenBy(_ => _rng.NextDouble()).ToList())
                { if (Count(path) >= WantedInteractions) break; TryInteraction(id); }
                if (Count(path) == 0 && !path.Any(id => _rooms[id].Content == NoirRoomContent.Tram)) throw new RunMapException("Nothing to set off on a path of seed " + _seed + ".");
            }
            int Count(int[] path) => path.Count(id => _rooms[id].HasInteraction);
        }

        /// <summary>What the rooms right before and after hold so far.</summary>
        private List<NoirRoomContent> Beside(int id) => _map.Connections.Where(e => e.To == id || e.From == id).Select(e => _rooms[e.To == id ? e.From : e.To]).Where(r => r.Data != null).Select(r => r.Content).ToList();

        private bool TryInteraction(int id)
        {
            var beside = Beside(id); var options = InteractionsOf(_map.Nodes[id].Family).Where(c => !beside.Contains(c)).ToList();
            while (options.Count > 0)
            {
                var content = options[_rng.NextInt(0, options.Count)]; options.RemoveAll(c => c == content);
                if (_refused.Contains((id, content))) continue;
                if (Try(id, content)) return true;
                _refused.Add((id, content));
            }
            return false;
        }
    }

    private sealed partial class Builder
    {
        private const float CounterWidth = 9.6f, CounterDepth = 2.75f, CounterHeight = 1.6f, StageWidth = 6.9f, StageDepth = 3.9f, StageHeight = 1.2f, TableWidth = 1.25f, ChandelierHeight = 3.6f;
        private const float Aisle = 1.7f, OffWall = .02f;
        private readonly List<Vector2> _hydrants = new List<Vector2>(); private readonly List<NoirRoomData.Piece> _cars = new List<NoirRoomData.Piece>();
        private NoirRoomData.Bar _bar;

        private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        private static float YawOf(Vector2 way) => Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
        private static NoirRoomData.Piece PieceOf(in RoomCover box, float height) => new NoirRoomData.Piece { point = V3(box.Center), yaw = box.Yaw, size = new Vector3(box.Size.x, height, box.Size.y) };

        /// <summary>The floor of the car after it slid <paramref name="along"/>.</summary>
        private RoomCover Moved(in NoirRoomData.Piece car, float along)
            => new RoomCover(Flat(car.point) + RoomShape.Rotate(new Vector2(0f, along), car.yaw), new Vector2(_tuning.car.size.x, _tuning.car.size.z), car.yaw);
        /// <summary>From behind the tail, where Dante strikes, to the end of the slide.</summary>
        private RoomCover Strip(in NoirRoomData.Piece car)
        {
            const float behind = 1.6f; float length = behind + _tuning.car.size.z + _tuning.car.lane.y;
            return new RoomCover(Flat(car.point) + RoomShape.Rotate(new Vector2(0f, length * .5f - behind - _tuning.car.size.z * .5f), car.yaw), new Vector2(_tuning.car.lane.x, length), car.yaw);
        }

        private bool OffProps(Vector2 p, float margin)
        {
            foreach (var h in _hydrants) if ((h - p).magnitude < _tuning.hydrant.radius + margin) return false;
            foreach (var c in _cars) if (Strip(c).Blocks(p, margin)) return false;
            if (_bar == null) return true;
            if ((Flat(_bar.chandelier.point) - p).magnitude < _tuning.chandelier.radius + margin || (Flat(_bar.winch.point) - p).magnitude < .5f + margin) return false;
            foreach (var t in _bar.tables) if ((Flat(t.point) - p).magnitude < TableWidth * .5f + margin) return false;
            return true;
        }

        /// <summary>The whole circle lies on free floor, so the stripes never lie about the danger.</summary>
        public bool Hydrant()
        {
            float radius = _tuning.hydrant.radius;
            for (int attempt = 0; attempt < 160; attempt++)
            {
                var at = Anywhere(); if (at.magnitude > 10f || !_shape.Contains(V3(at), radius + .1f) || ToDoor(at) < DoorClearance + radius) continue;
                _hydrants.Add(at); return true;
            }
            return false;
        }

        public bool Car()
        {
            for (int attempt = 0; attempt < 700; attempt++)
            {
                var car = new NoirRoomData.Piece { point = V3(Anywhere()), yaw = R(0f, 360f), size = _tuning.car.size }; var strip = Strip(car);
                if (strip.Center.magnitude > 9f || !Inside(strip, 1.4f) || _shape.Ports.Any(p => strip.Blocks(p.Point - p.Normal * 2f, DoorClearance - .5f))) continue;
                _cars.Add(car); if (Connected()) return true;
                _cars.Clear();
            }
            return false;
        }

        // ---------------- bar
        /// <summary>Everything stands by the walls, whatever the angle of the room. The outline of the room does not change.</summary>
        public bool Bar()
        {
            if (!TryCounter(out var counter)) return false;
            _covers.Add(counter); bool staged = TryStage(counter, out var stage); if (staged) _covers.Add(stage);
            var bar = new NoirRoomData.Bar
            {
                counter = PieceOf(counter, CounterHeight), stage = staged ? PieceOf(stage, StageHeight) : default,
                doors = _shape.Ports.Select(p => new NoirRoomData.Piece { point = V3(p.Point + p.Normal * RunMapGeometry.GateOffset), yaw = YawOf(-p.Normal), size = new Vector3(RoomShape.DoorWidth, 2.7f, RunMapGeometry.GateThickness) }).ToArray()
            };
            for (int attempt = 0; attempt < 12; attempt++)
            {
                _bar = null; if (!TryChandelier(bar)) continue;
                _bar = bar; bar.tables = System.Array.Empty<NoirRoomData.Piece>(); if (!Connected()) continue;
                int wanted = 5 + Rng.NextInt(0, 3); var tables = Tables(wanted); if (tables.Count < 5) continue;
                bar.tables = tables.Select(at => new NoirRoomData.Piece { point = V3(at), yaw = R(0f, 360f), size = new Vector3(TableWidth, .78f, TableWidth) }).ToArray(); return true;
            }
            _bar = null; return false;
        }

        /// <summary>
        /// Against the wall that the camera sees whole (its outside looks away from the camera), the longest one without a door first; a
        /// narrower counter before a wall with a door.
        /// </summary>
        private bool TryCounter(out RoomCover counter)
        {
            bool HasDoor(in RoomWall wall)
            {
                foreach (var port in _shape.Ports)
                { Vector2 off = port.Point - wall.A; float along = Vector2.Dot(off, (wall.B - wall.A).normalized); if (Vector2.Dot(port.Normal, wall.Outward) > .7f && Mathf.Abs(Vector2.Dot(off, wall.Outward)) < 5f && along > -3f && along < wall.Length + 3f) return true; }
                return false;
            }
            var walls = _shape.Walls.Where(w => !w.AroundHole && w.Outward.y > .45f && w.Length >= 6.1f).OrderBy(w => HasDoor(w) ? 1 : 0).ThenByDescending(w => w.Length + w.Outward.y * 5f).ToList();
            foreach (bool withDoor in new[] { false, true })
                foreach (float width in new[] { CounterWidth, 8.4f, 7.2f, 6f })
                    foreach (var wall in walls)
                    {
                        float free = wall.Length - width - .1f; if (free < 0f || HasDoor(wall) != withDoor) continue;
                        Vector2 along = (wall.B - wall.A).normalized;
                        for (int step = 0; step <= 12; step++)
                        {
                            // From the middle outwards.
                            float shift = free * .5f * ((step + 1) / 2) / 6f * (step % 2 == 0 ? 1f : -1f);
                            counter = new RoomCover((wall.A + wall.B) * .5f + along * shift - wall.Outward * (CounterDepth * .5f + OffWall), new Vector2(width, CounterDepth), YawOf(-wall.Outward));
                            if (Stands(counter, Aisle)) return true;
                        }
                    }
            counter = default; return false;
        }

        /// <summary>On the floor, clear of the doors and of what stands already.</summary>
        private bool Stands(in RoomCover box, float aisle)
        {
            if (!Inside(box, 0f)) return false;
            foreach (var port in _shape.Ports) if (box.Blocks(port.Point - port.Normal * 2f, 2.6f) || box.Blocks(port.Point - port.Normal * 4f, 1.4f)) return false;
            for (int x = -4; x <= 4; x++) for (int y = -2; y <= 2; y++) if (!OffCovers(box.Center + RoomShape.Rotate(new Vector2(box.Size.x * x * .125f, box.Size.y * y * .25f), box.Yaw), aisle)) return false;
            return true;
        }

        /// <summary>In a square corner at the back, the farthest one from the counter: in an L that is its other leg.</summary>
        private bool TryStage(in RoomCover counter, out RoomCover stage)
        {
            var walls = _shape.Walls.Where(w => !w.AroundHole).ToList(); var found = new List<(RoomCover box, float score)>(); var bar = counter;
            foreach (float scale in new[] { 1f, .82f })
            {
                for (int i = 0; i < walls.Count; i++)
                {
                    var a = walls[i]; var b = walls[(i + 1) % walls.Count];
                    if ((a.B - b.A).sqrMagnitude > .01f || Mathf.Abs(Vector2.Dot(a.Outward, b.Outward)) > .1f || Vector2.SignedAngle(a.Outward, b.Outward) < 0f || Mathf.Max(a.Outward.y, b.Outward.y) < .45f) continue;
                    foreach (bool first in new[] { true, false })
                    {
                        var back = first ? a : b; var side = first ? b : a; if (back.Outward.y < .25f) continue;
                        float width = StageWidth * scale, depth = StageDepth * scale;
                        var box = new RoomCover(a.B - side.Outward * (width * .5f + OffWall) - back.Outward * (depth * .5f + OffWall), new Vector2(width, depth), YawOf(-back.Outward));
                        if (box.Blocks(Vector2.zero, 3f) || !Stands(box, Aisle)) continue;
                        found.Add((box, back.Outward.y * 4f + (box.Center - bar.Center).magnitude * (_shape.Family == RoomFamily.LShape ? 1f : .15f)));
                    }
                }
                if (found.Count > 0) break;
            }
            stage = found.OrderByDescending(f => f.score).FirstOrDefault().box; return found.Count > 0;
        }

        /// <summary>Over the middle of the fight, with the winch to one side, 6 to 8 m away.</summary>
        private bool TryChandelier(NoirRoomData.Bar bar)
        {
            float radius = _tuning.chandelier.radius;
            for (int attempt = 0; attempt < 240; attempt++)
            {
                Vector2 at = Anywhere(), winch = at + RoomShape.Rotate(new Vector2(0f, R(6f, 8f)), R(0f, 360f)); float edge = _shape.EdgeDistance(V3(winch));
                if (at.magnitude > 7f || !_shape.Contains(V3(at), radius + .8f) || !OffCovers(at, radius + .3f) || ToDoor(at) < DoorClearance + radius || edge < 1.2f || edge > 4f || !OffCovers(winch, 1.3f) || ToDoor(winch) < DoorClearance + 1f) continue;
                bar.chandelier = new NoirRoomData.Piece { point = V3(at), size = new Vector3(radius * 2f, ChandelierHeight, radius * 2f) };
                bar.winch = new NoirRoomData.Piece { point = V3(winch), yaw = YawOf(at - winch), size = new Vector3(.8f, 1.2f, .8f) }; return true;
            }
            return false;
        }

        private List<Vector2> Tables(int wanted)
        {
            var best = new List<Vector2>();
            for (int round = 0; round < 8 && best.Count < wanted; round++)
            {
                var tables = new List<Vector2>();
                for (int attempt = 0; attempt < 220 && tables.Count < wanted; attempt++)
                {
                    var at = Anywhere(); float edge = _shape.EdgeDistance(V3(at));
                    if (edge < 1.4f || edge > 2.5f || !_shape.InHall(V3(at), 1.3f) || at.magnitude < 5f || ToDoor(at) < DoorClearance + 1f || !OffHazards(at, TableWidth * .5f + .4f) || !OffCovers(at, TableWidth * .5f + .7f) || tables.Any(t => (t - at).magnitude < 2.8f)) continue;
                    tables.Add(at);
                }
                if (tables.Count > best.Count) best = tables;
            }
            return best;
        }
    }
}
