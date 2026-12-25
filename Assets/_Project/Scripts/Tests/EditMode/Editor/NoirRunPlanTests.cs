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
            var tuning = AssetDatabase.LoadAssetAtPath<NoirTuning>("Assets/_Project/Scenes/Review/NoirTest/NoirTuning.asset"); int refused = 0, trams = 0; double worst = 0, total = 0; var counts = new Dictionary<NoirRoomContent, int>(); var problems = new List<string>();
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
                    Check(rooms.Any(r => r.Content == NoirRoomContent.Tram || r.Content == NoirRoomContent.Sign), "path without tram or sign"); Check(rooms.Last().Content == NoirRoomContent.Boss, "no boss at the end");
                }
                foreach (var room in plan.Rooms)
                {
                    var data = room.Data; var shape = room.Shape; string label = "room " + room.Id + " " + room.Content + " " + shape.Family; counts[room.Content] = counts.TryGetValue(room.Content, out int n) ? n + 1 : 1;
                    int kinds = (data.puddles.Length > 0 ? 1 : 0) + (data.trams.Length > 0 ? 1 : 0) + (data.signs.Length > 0 ? 1 : 0); var spots = data.enemies.SelectMany(g => g.spots).ToList();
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
            Debug.Log("NoirRunPlan: refused " + refused + ", mean " + (total / Seeds).ToString("0") + " ms, worst " + worst.ToString("0") + " ms, tram rooms " + trams + ", " + string.Join(" ", counts.Select(p => p.Key + "=" + p.Value)));
            Assert.IsEmpty(problems, problems.Count + " problems: " + string.Join("\n", problems.Take(20)));
            Assert.Greater(trams, 0);
            string Print(NoirRunPlan p) => string.Join("|", p.Rooms.Select(r => r.Content + JsonUtility.ToJson(r.Data)));
            ulong good = NoirRunPlan.DrawFresh(null, 5, tuning, true, out _).Seed; Assert.AreEqual(Print(NoirRunPlan.Draw(good, tuning)), Print(NoirRunPlan.Draw(good, tuning)), "same seed, same run");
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
