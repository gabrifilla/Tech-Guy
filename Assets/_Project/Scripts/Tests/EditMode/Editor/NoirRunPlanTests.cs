using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>The drawn noir: what each room holds, on every path. And the first universe still draws the maps it drew before.</summary>
    public sealed class NoirRunPlanTests
    {
        private const int Seeds = 100;

        [Test]
        public void EveryPathFollowsTheRules()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<NoirTuning>("Assets/_Project/Scenes/Review/NoirTest/NoirTuning.asset"); int refused = 0, trams = 0; int short_ = 0, paths = 0, eligible = 0, given = 0, stages = 0, narrow = 0; double worst = 0, total = 0; var counts = new Dictionary<NoirRoomContent, int>(); var problems = new List<string>();
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                NoirRunPlan plan = null; var timer = System.Diagnostics.Stopwatch.StartNew();
                for (ulong at = seed; plan == null; at = ProgressionDirector.NextMapSeed(at)) try { plan = NoirRunPlan.Draw(at, tuning); } catch (RunMapException) { Assert.Less(++refused, Seeds); }
                worst = Math.Max(worst, timer.Elapsed.TotalMilliseconds); total += timer.Elapsed.TotalMilliseconds;
                void Check(bool ok, string what) { if (!ok) problems.Add("seed " + seed + " (" + plan.Seed + "): " + what); }
                foreach (var path in plan.Map.Paths)
                {
                    var rooms = path.Select(id => plan.Rooms[id]).ToList();
                    Check(rooms.Count(r => r.IsBlackout) == 2, "blackouts on a path"); Check(!rooms[1].IsBlackout, "first fight in the dark");
                    for (int i = 1; i < rooms.Count; i++) Check(!(rooms[i].IsBlackout && rooms[i - 1].IsBlackout), "two blackouts in a row");
                    Check(rooms.Where(r => r.IsBlackout).Select(r => r.Content).SequenceEqual(new[] { NoirRoomContent.Blackout, NoirRoomContent.BlackoutHelper }), "helper in the second blackout");
                    Check(rooms.Any(r => r.Content == NoirRoomContent.Tram || r.HasInteraction), "path with nothing to set off"); paths++; if (rooms.Count(r => r.HasInteraction) < 2) short_++;
                    for (int i = 1; i < rooms.Count; i++) Check(!rooms[i].HasInteraction || rooms[i].Content != rooms[i - 1].Content, "the same interaction twice in a row: " + rooms[i].Content); Check(rooms.Last().Content == NoirRoomContent.Boss, "no boss at the end");
                }
                foreach (var room in plan.Rooms)
                {
                    var data = room.Data; var shape = room.Shape; string label = "room " + room.Id + " " + room.Content + " " + shape.Family; counts[room.Content] = counts.TryGetValue(room.Content, out int n) ? n + 1 : 1;
                    int kinds = (data.puddles.Length > 0 ? 1 : 0) + (data.trams.Length > 0 ? 1 : 0) + (data.signs.Length > 0 ? 1 : 0) + data.hydrants.Length + data.cars.Length + (data.bar != null ? 1 : 0); var spots = data.enemies.SelectMany(g => g.spots).ToList();
                    Check(kinds <= (data.kind == NoirRoomKind.Ordinary ? 1 : 0), label + ": hazards"); Check(spots.Count > 0 == room.IsFight, label + ": enemies"); Check(spots.All(p => shape.Clear(p, .8f)), label + ": enemy off the floor");
                    foreach (var lamp in data.lamps) { Check(shape.Contains(lamp, 1f), label + ": lamp off the floor"); Check(shape.Ports.All(p => (p.Point3 - lamp).magnitude > 4f), label + ": lamp at a door"); }
                    if (data.kind != NoirRoomKind.Ordinary)
                    {
                        Check(data.lamps.Length == (room.Content == NoirRoomContent.Blackout ? 3 : 4), label + ": lamps");
                        for (int i = 0; i < data.lamps.Length; i++) for (int j = 0; j < i; j++) Check((data.lamps[i] - data.lamps[j]).magnitude > 8.99f, label + ": lights touch");
                        if (room.Content == NoirRoomContent.Boss) Check(data.lamps.All(l => shape.Contains(l, tuning.lampRadius + 1.5f)), label + ": no space around a lamp");
                    }
                    foreach (var cover in data.covers) Check(shape.Ports.All(p => (p.Point3 - cover.point).magnitude > 4.5f), label + ": cover at a door");
                    foreach (var puddle in data.puddles) Check(shape.Ports.All(p => !new RoomCover(Flat(puddle.point), new Vector2(puddle.width, puddle.length), puddle.yaw).Blocks(p.Point, 2f)), label + ": puddle at a door");
                    foreach (var sign in data.signs) Check(shape.Contains(sign.point + sign.landing, tuning.sign.radius), label + ": sign falls on a wall");
                    if (data.kind == NoirRoomKind.Ordinary && room.IsFight && shape.Family != RoomFamily.Avenue && shape.Family != RoomFamily.Roundabout) { eligible++; if (room.HasInteraction) given++; }
                    CheckProps(plan, room, tuning, spots, (ok, what) => Check(ok, label + ": " + what)); if (data.bar != null) { if (data.bar.HasStage) stages++; if (data.bar.counter.size.x < 9.5f) narrow++; }
                    if (data.trams.Length == 0) continue;
                    trams++; Check(shape.Family == RoomFamily.Avenue && data.trams.Length == 2, label + ": tram"); var tracks = data.trams.Select(t => new RoomCover(Flat(t.point), new Vector2(tuning.tram.width, t.length), t.yaw)).ToList();
                    Check(Mathf.Abs(Mathf.Abs(tracks[0].Local(tracks[1].Center).x) - 6f) < .01f, label + ": 3 m between the tracks"); Check(Mathf.Abs(Mathf.DeltaAngle(tracks[0].Yaw, tracks[1].Yaw)) > 179.9f, label + ": there and back");
                    Check(data.trams[0].firstWarning != data.trams[1].firstWarning && data.trams[0].interval != data.trams[1].interval, label + ": same clocks");
                    foreach (var track in tracks)
                    {
                        Check(spots.All(p => !track.Blocks(Flat(p), .9f)), label + ": enemy on a track"); Check(data.lamps.All(p => !track.Blocks(Flat(p), .5f)), label + ": lamp on a track"); float half = track.Size.y * .5f;
                        for (float z = -half + 1f; z <= half - 1f; z += 1f) foreach (int side in new[] { -1, 1 })
                            Check(shape.Contains(Raise(track.Center + RoomShape.Rotate(new Vector2(side * (track.Size.x * .5f + .9f), z), track.Yaw))), label + ": no floor beside the track");
                        foreach (int end in new[] { -1, 1 })
                        {
                            var mouth = track.Center + RoomShape.Rotate(new Vector2(0f, end * half), track.Yaw); var tunnel = track.Center + RoomShape.Rotate(new Vector2(0f, end * (half + RoomShape.TunnelLength)), track.Yaw);
                            Check(shape.EdgeDistance(Raise(mouth)) < .6f && shape.EdgeDistance(Raise(mouth)) > -.6f, label + ": track does not end at the wall"); Check(shape.Ports.All(p => (p.Point - mouth).magnitude > 3.5f), label + ": door at the mouth");
                            foreach (var other in plan.Rooms) for (int i = 1; i <= 10; i++) Check(other == room || other.Shape.EdgeDistance(room.Node.Center + Raise(Vector2.Lerp(mouth, tunnel, i * .1f)) - other.Node.Center) < -1.5f, label + ": tunnel under room " + other.Id);
                        }
                    }
                }
            }
            Debug.Log("NoirRunPlan: refused " + refused + ", mean " + (total / Seeds).ToString("0") + " ms, worst " + worst.ToString("0") + " ms, tram rooms " + trams + ", paths with fewer than two interactions " + short_ + "/" + paths + ", eligible rooms with one " + given + "/" + eligible + ", bars with stage " + stages + ", with a narrower counter " + narrow + ", " + string.Join(" ", counts.Select(p => p.Key + "=" + p.Value)));
            Assert.IsEmpty(problems, problems.Count + " problems: " + string.Join("\n", problems.Take(20)));
            Assert.Greater(trams, 0); foreach (var content in new[] { NoirRoomContent.Bar, NoirRoomContent.Hydrant, NoirRoomContent.Car, NoirRoomContent.Sign }) Assert.IsTrue(counts.ContainsKey(content), content + " never appears"); Assert.Less(short_, paths * .15f);
            string Print(NoirRunPlan p) => string.Join("|", p.Rooms.Select(r => r.Content + JsonUtility.ToJson(r.Data) + (r.Data.bar != null ? JsonUtility.ToJson(r.Data.bar) : "") + string.Concat(r.Data.hydrants.Select(h => h.ToString("F4"))) + string.Concat(r.Data.cars.Select(c => JsonUtility.ToJson(c)))));
            ulong good = NoirRunPlan.DrawFresh(null, 5, tuning, true, out _).Seed; Assert.AreEqual(Print(NoirRunPlan.Draw(good, tuning)), Print(NoirRunPlan.Draw(good, tuning)), "same seed, same run");
        }

        private static void CheckProps(NoirRunPlan plan, NoirRunRoom room, NoirTuning tuning, List<Vector3> spots, Action<bool, string> check)
        {
            var data = room.Data; var shape = room.Shape; var family = shape.Family;
            RoomCover Box(NoirRoomData.Piece p, float ahead = 0f) => new RoomCover(Flat(p.point) + RoomShape.Rotate(new Vector2(0f, ahead), p.yaw), new Vector2(p.size.x, p.size.z), p.yaw);
            IEnumerable<Vector2> Points(RoomCover b) { for (int x = -4; x <= 4; x++) for (int y = -4; y <= 4; y++) yield return b.Center + RoomShape.Rotate(new Vector2(b.Size.x * x, b.Size.y * y) * .125f, b.Yaw); }
            check(!room.HasInteraction || NoirRunPlan.InteractionsOf(family).Contains(room.Content), "interaction not for this family"); check((room.Content == NoirRoomContent.Bar) == (data.bar != null) && (room.Content == NoirRoomContent.Car) == (data.cars.Length == 1) && (room.Content == NoirRoomContent.Hydrant) == (data.hydrants.Length == 1), "data and content differ");
            if (family == RoomFamily.Rectangle || family == RoomFamily.LShape) check(data.signs.Length == 0, "falling sign in a square room");
            foreach (var hydrant in data.hydrants)
            { check(shape.Contains(hydrant, tuning.hydrant.radius), "jet through a wall"); check(shape.Ports.All(p => (p.Point3 - hydrant).magnitude > tuning.hydrant.radius + 3f), "hydrant at a door"); check(spots.Concat(data.lamps).All(p => (p - hydrant).magnitude > 1.2f), "hydrant on somebody"); check(Walks(shape, data, null, spots), "hydrant closes the way"); }
            foreach (var car in data.cars)
            {
                var lane = new RoomCover(Flat(car.point) + RoomShape.Rotate(new Vector2(0f, (car.size.z + tuning.car.lane.y) * .5f), car.yaw), tuning.car.lane, car.yaw); check(Points(lane).All(p => shape.Contains(Raise(p), 1f)), "lane off the floor");
                foreach (float ahead in new[] { 0f, tuning.car.lane.y })
                {
                    var box = Box(car, ahead); string where = ahead > 0f ? " (after)" : " (before)"; check(Points(box).All(p => shape.Contains(Raise(p), 1f)), "car at a wall" + where); check(shape.Ports.All(p => !box.Blocks(p.Point - p.Normal, 2.4f)), "car at a door" + where);
                    check(spots.All(p => !box.Blocks(Flat(p), .9f)), "enemy in the car" + where); check(data.lamps.All(p => !box.Blocks(Flat(p), .7f)), "lamp in the car" + where); check(!box.Blocks(Flat(room.EntryPoint), .5f), "Dante in the car" + where); check(data.covers.All(c => !box.Blocks(Flat(c.point), .8f)), "cover in the car" + where); check(Walks(shape, data, box, spots), "nobody can walk through" + where);
                }
            }
            if (data.bar == null) return;
            var bar = data.bar; var counter = Box(bar.counter); var solids = new List<RoomCover> { counter }; if (bar.HasStage) solids.Add(Box(bar.stage)); Vector2 back = RoomShape.Rotate(Vector2.down, bar.counter.yaw), behind = counter.Center + back * (counter.Size.y * .5f + .2f);
            check(family == RoomFamily.Rectangle || family == RoomFamily.LShape, "bar in this family"); check(back.y > .4f, "counter with its back to the camera"); check(shape.EdgeDistance(Raise(behind)) < 0f, "counter off the wall"); check(data.lamps.Length == 0 && data.covers.Length == 0, "street things in the bar");
            foreach (var solid in solids) { check(Points(solid).All(p => shape.Contains(Raise(p))), "counter or stage off the floor"); check(shape.Ports.All(p => !solid.Blocks(p.Point - p.Normal, 2.4f)), "counter or stage at a door"); check(spots.All(p => !solid.Blocks(Flat(p), .9f)), "enemy in the counter or stage"); check(!solid.Blocks(Flat(room.EntryPoint), .5f), "Dante in the counter or stage"); }
            if (bar.HasStage) check(Points(solids[1]).All(p => !counter.Blocks(p, 1.6f)), "no way between counter and stage");
            Vector3 fall = bar.chandelier.point; float reach = (fall - bar.winch.point).magnitude; check(reach > 5.99f && reach < 8.01f, "winch at " + reach + " m"); check(shape.Contains(fall, tuning.chandelier.radius), "chandelier on a wall"); check(solids.All(s => !s.Blocks(Flat(fall), tuning.chandelier.radius)), "chandelier over a solid"); check(solids.All(s => !s.Blocks(Flat(bar.winch.point), .9f)), "winch in a solid");
            check(bar.tables.Length >= 5 && bar.tables.Length <= 7, "tables " + bar.tables.Length); check(bar.doors.Length == shape.Ports.Count, "doors"); check(bar.tables.All(t => shape.Contains(t.point, .7f) && solids.All(s => !s.Blocks(Flat(t.point), .65f)) && shape.Ports.All(p => (p.Point3 - t.point).magnitude > 4f)), "table in the way"); check(Walks(shape, data, null, spots), "nobody can walk through the bar");
        }

        /// <summary>Written apart from the planner: every door, every enemy and the point to strike on foot from the first door, with a body of .5 m.</summary>
        private static bool Walks(RoomShape shape, NoirRoomData data, RoomCover? car, List<Vector3> spots)
        {
            const float step = .4f; var solids = data.covers.Select(c => new RoomCover(Flat(c.point), new Vector2(c.size.x, c.size.z), c.yaw)).ToList(); if (car.HasValue) solids.Add(car.Value); var posts = data.lamps.Concat(data.hydrants).Select(Flat).ToList();
            if (data.bar != null) { posts.Add(Flat(data.bar.winch.point)); foreach (var p in new[] { data.bar.counter, data.bar.stage }) if (p.size.x > 0f) solids.Add(new RoomCover(Flat(p.point), new Vector2(p.size.x, p.size.z), p.yaw)); }
            bool Free(Vector2 p) => shape.Contains(Raise(p), .5f) && solids.All(s => !s.Blocks(p, .5f)) && posts.All(q => (q - p).magnitude > .8f);
            Vector2Int Cell(Vector2 p) => Vector2Int.RoundToInt(p / step); var seen = new HashSet<Vector2Int>(); var queue = new Queue<Vector2Int>(); void Go(Vector2Int c) { if (!seen.Contains(c) && Free((Vector2)c * step)) { seen.Add(c); queue.Enqueue(c); } }
            Go(Cell(shape.Ports[0].Point - shape.Ports[0].Normal * 1.2f)); while (queue.Count > 0) { var c = queue.Dequeue(); Go(c + Vector2Int.up); Go(c + Vector2Int.down); Go(c + Vector2Int.left); Go(c + Vector2Int.right); }
            bool Near(Vector2 p, float far) => seen.Any(c => ((Vector2)c * step - p).magnitude < far);
            return shape.Ports.All(p => Near(p.Point - p.Normal * 1.2f, .7f)) && spots.All(p => Near(Flat(p), .7f)) && data.hydrants.All(h => Near(Flat(h), 1.3f)) && data.cars.All(c => Near(Flat(c.point) - RoomShape.Rotate(new Vector2(0f, c.size.z * .5f + .8f), c.yaw), .7f)) && (data.bar == null || Near(Flat(data.bar.winch.point), 1.4f));
        }

        private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        private static Vector3 Raise(Vector2 p) => new Vector3(p.x, 0f, p.y);

        /// <summary>Fingerprints taken before the generator learned the noir (25/12/2026).</summary>
        [TestCase(1UL, 8041192616882142856UL)]
        [TestCase(2026UL, 9530710179985144547UL)]
        [TestCase(987654321UL, 12885302729288813155UL)]
        public void FirstUniverseDrawsTheSameMaps(ulong seed, ulong expected)
        {
            var map = RunMapGenerator.Generate(seed, RoomFamilySet.Universe1, .5f); var text = new StringBuilder(); string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
            foreach (var n in map.Nodes)
            {
                text.Append(n.Kind).Append(n.Family).Append(F(n.Center.x)).Append(',').Append(F(n.Center.z));
                foreach (var p in n.Shape.Outline) text.Append(F(p.x)).Append(',').Append(F(p.y)).Append(';');
                foreach (var c in n.Shape.Covers) text.Append(F(c.Center.x)).Append(F(c.Yaw));
            }
            foreach (var c in map.Corridors) text.Append(F(c.From.x)).Append(F(c.To.z));
            foreach (string code in map.PathCodes) text.Append(code);
            ulong hash = 14695981039346656037UL; foreach (char ch in text.ToString()) { hash ^= ch; hash = unchecked(hash * 1099511628211UL); }
            Assert.AreEqual(expected, hash);
        }
    }
}
