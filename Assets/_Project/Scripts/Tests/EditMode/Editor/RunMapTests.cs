using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>The drawn maps: shapes, forks, passages, enemies, and the memory that stops a run from repeating a sequence of rooms.</summary>
    public sealed class RunMapTests
    {
        private const int Seeds = 300;

        [Test]
        public void EverySeedDrawsAValidMap()
        {
            var timer = new System.Diagnostics.Stopwatch(); double worst = 0; int attempts = 0; var codes = new HashSet<string>(); var layouts = new HashSet<string>(); var areas = new Dictionary<RoomFamily, (float min, float max)>();
            for (ulong seed = 0; seed < Seeds; seed++)
            {
                timer.Restart(); var map = RunMapGenerator.Generate(seed, RoomFamilySet.Universe1, .45f); double took = timer.Elapsed.TotalMilliseconds; if (seed > 0) worst = Math.Max(worst, took);
                attempts = Math.Max(attempts, map.Attempts); foreach (string code in map.PathCodes) { Assert.AreEqual(MetaRoomSequences.CodeLength, code.Length); codes.Add(code); }
                layouts.Add(string.Join(",", map.Connections.Select(e => e.From + ">" + e.To)));
                Check(map, "seed " + seed);
                foreach (var node in map.Nodes) { float a = node.Shape.Area; areas[node.Family] = areas.TryGetValue(node.Family, out var r) ? (Mathf.Min(r.min, a), Mathf.Max(r.max, a)) : (a, a); }
            }
            Debug.Log("RunMap: worst draw " + worst.ToString("0") + " ms, most attempts " + attempts + ", topologies " + layouts.Count + ", path codes " + codes.Count + "/" + Seeds * 4 + ", areas " +
                string.Join(" ", areas.Select(p => p.Key + " " + p.Value.min.ToString("0") + "-" + p.Value.max.ToString("0"))));
            var again = RunMapGenerator.Generate(7, RoomFamilySet.Universe1, .45f); var once = RunMapGenerator.Generate(7, RoomFamilySet.Universe1, .45f);
            CollectionAssert.AreEqual(once.Nodes.Select(n => n.Center), again.Nodes.Select(n => n.Center), "Same seed, same map."); CollectionAssert.AreEqual(once.PathCodes, again.PathCodes);
            for (ulong seed = 0; seed < 25; seed++) Check(RunMapGenerator.Generate(seed, RoomFamilySet.Noir, .45f), "noir seed " + seed);
        }

        private static void Check(RunMap map, string label)
        {
            Assert.AreEqual(2, map.Groups.Count, label); Assert.AreEqual(4, map.Paths.Count, label);
            Assert.AreEqual(1, map.Nodes.Count(n => n.Kind == ManualNodeKind.Elite), label); Assert.AreEqual(1, map.Nodes.Count(n => n.Kind == ManualNodeKind.Repair), label);
            foreach (var path in map.Paths)
            {
                var nodes = path.Select(id => map.Nodes[id]).ToList();
                Assert.That(nodes.Count - 2, Is.InRange(6, 8), label + ": rooms before the boss");
                Assert.That(nodes.Count(n => n.Kind != ManualNodeKind.Start && n.Kind != ManualNodeKind.Repair), Is.InRange(6, 8), label + ": encounters, boss included");
                Assert.AreEqual(ManualNodeKind.Combat, nodes[1].Kind, label); Assert.IsFalse(map.Groups.Any(g => g.DecisionNode == 0), label);
                Assert.LessOrEqual(nodes.Count(n => RoomFamilySet.IsSquare(n.Family)), 2, label + ": squares");
                for (int i = 1; i < nodes.Count; i++) Assert.AreNotEqual(nodes[i - 1].Family, nodes[i].Family, label + ": neighbours look alike");
            }
            foreach (var node in map.Nodes)
            {
                var shape = node.Shape; string room = label + " room " + node.Id + " " + node.Family;
                Assert.IsTrue(shape.Clear(Vector3.zero, 2.4f), room + ": centre is not free floor (" + shape.EdgeDistance(Vector3.zero) + ")");
                if (node.Kind != ManualNodeKind.Start && node.Kind != ManualNodeKind.Boss) Assert.That(shape.Area, Is.InRange(430f, 780f), room);
                var triangles = shape.Triangulate(out var points); float covered = 0f;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float area = RoomOutline.SignedArea(new[] { points[triangles[i]], points[triangles[i + 2]], points[triangles[i + 1]] }); Assert.GreaterOrEqual(area, -1e-4f, room + ": flipped floor"); covered += area;
                }
                float floor = RoomOutline.SignedArea(shape.Outline.ToArray()) + shape.Holes.Sum(h => RoomOutline.SignedArea(h.ToArray()));
                Assert.AreEqual(floor, covered, .3f, room + ": floor mesh");
                Assert.AreEqual(map.Connections.Count(e => e.From == node.Id || e.To == node.Id), shape.Ports.Count, room);
                foreach (var port in shape.Ports)
                {
                    Assert.IsTrue(shape.Contains(port.Point3 - port.Normal3 * .1f), room + ": door off the floor"); Assert.IsFalse(shape.Contains(port.Point3 + port.Normal3 * .1f), room + ": door inside the room");
                    var corridor = map.Corridors[port.EdgeId]; Vector3 end = port.Incoming ? corridor.To : corridor.From;
                    Assert.Less((node.Center + port.Point3 - end).magnitude, .05f, room + ": passage misses its door"); Assert.Greater(Vector3.Dot(port.Normal3, port.Incoming ? -corridor.Direction : corridor.Direction), .9999f, room);
                    CleanDoor(shape, port, room);
                    if (node.Kind == ManualNodeKind.Boss) { float yaw = Mathf.Atan2(port.Normal.x, port.Normal.y) * Mathf.Rad2Deg / 45f; Assert.AreEqual(Mathf.Round(yaw), yaw, .001f, room); }
                }
                if (node.Kind != ManualNodeKind.Combat && node.Kind != ManualNodeKind.Elite) continue;
                var roster = Enumerable.Range(0, 11).Select(_ => new ManualEnemySpawn(null, Vector3.zero)).ToList(); int index = 0;
                var placed = shape.Arrange(roster, _ => index++ % 3 == 0); Assert.IsNotNull(placed, room + ": eleven enemies do not fit");
                for (int i = 0; i < placed.Count; i++)
                {
                    Assert.IsTrue(shape.Clear(placed[i].Offset, 1.2f), room + ": enemy in a wall"); Assert.IsTrue(shape.Ports.All(p => (p.Point3 - placed[i].Offset).magnitude >= 5f), room + ": enemy at a door");
                    for (int j = 0; j < i; j++) Assert.GreaterOrEqual((placed[i].Offset - placed[j].Offset).magnitude, 1.79f, room + ": enemies overlap");
                }
            }
            for (int i = 0; i < map.Nodes.Count; i++) for (int j = i + 1; j < map.Nodes.Count; j++)
            {
                // Sampled independently of the generator: no floor of one room inside another, with space for both walls.
                var a = map.Nodes[i]; var b = map.Nodes[j]; if ((a.Center - b.Center).magnitude > 60f) continue;
                foreach (var p in a.Shape.Outline) Assert.Less(b.Shape.EdgeDistance(a.Center + new Vector3(p.x, 0f, p.y) - b.Center), -1.2f, label + ": rooms " + i + " and " + j + " overlap");
            }
            foreach (var corridor in map.Corridors)
            {
                Assert.That(corridor.Length, Is.InRange(6.9f, 15.1f), label); var edge = map.Connections[corridor.EdgeId];
                for (float t = 0f; t <= 1f; t += .1f)
                    foreach (var node in map.Nodes)
                        if (node.Id != edge.From && node.Id != edge.To) Assert.Less(node.Shape.EdgeDistance(Vector3.Lerp(corridor.From, corridor.To, t) - node.Center), -2.6f, label + ": passage " + corridor.EdgeId + " runs into room " + node.Id);
                foreach (var other in map.Corridors)
                    if (other.EdgeId > corridor.EdgeId) Assert.Greater(RoomOutline.SegmentDistance(Flat(corridor.From), Flat(corridor.To), Flat(other.From), Flat(other.To)), 5f, label + ": passages touch");
            }
        }
        /// <summary>Read from the final contour: a 4 m opening, and no thin tip of floor or void on either side of it.</summary>
        private static void CleanDoor(RoomShape shape, RoomPort port, string room)
        {
            var loop = shape.Outline; int n = loop.Count; var across = new Vector2(-port.Normal.y, port.Normal.x) * 2f;
            foreach (int side in new[] { -1, 1 })
            {
                int end = Enumerable.Range(0, n).OrderBy(i => (loop[i] - port.Point - across * side).sqrMagnitude).First(); Assert.Less((loop[end] - port.Point - across * side).magnitude, .03f, room + ": the opening is not 4 m wide");
                Vector2 weld = loop[(end + side + n) % n], next = loop[(end + 2 * side + 2 * n) % n], after = loop[(end + 3 * side + 3 * n) % n];
                Assert.Greater(Vector2.Angle(port.Normal, next - weld), 45f, room + ": thin gap beside the door");
                if ((next - weld).magnitude < 2.3f) Assert.Greater(Vector2.Angle(weld - next, after - next), 100f, room + ": thin tip beside the door");
            }
        }
        private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

        [Test]
        public void ContentRulesHoldOnDrawnRoutes()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ManualRunDefinition>("Assets/_Project/ScriptableObjects/Run/FirstSectorManual.asset");
            Assert.IsTrue(ManualRouteValidator.Validate(definition, out var paths, out string error), error); var authored = new ManualRouteSnapshot(definition, paths);
            int hazards = 0, serene = 0, hazardRooms = 0; double slowest = 0; var timer = new System.Diagnostics.Stopwatch();
            for (ulong seed = 0; seed < 40; seed++)
            {
                var route = ManualRunRandomizer.GenerateMap(authored, seed, null, RoomFamilySet.Universe1, .45f); string label = "seed " + seed;
                Assert.Greater(RewardVarietyPlan.Apply(route), 0, label);
                foreach (var path in route.Paths)
                {
                    int transformations = path.Count(id => route.Node(id).RewardAt(0) == RunRewardKind.Mutation && route.Node(id).Kind == ManualNodeKind.Combat);
                    Assert.AreEqual(2, transformations, label); Assert.AreEqual(RunRewardKind.Mutation, route.Node(path[1]).RewardAt(0), label);
                }
                var packs = RoomPackPlan.Assign(route);
                foreach (var path in route.Paths) { var met = path.Where(packs.ContainsKey).Select(id => packs[id]).ToList(); CollectionAssert.AllItemsAreUnique(met, label); }
                Assert.GreaterOrEqual(SpecialRoomPlan.Plan(route, null).ShopNode, 0, label + ": no place for the shop");
                var candidates = SereneRoomPlan.Candidates(route).FindAll(id => SpecialRoomPlan.Plan(route, new[] { id }).ShopNode >= 0); if (candidates.Count > 0) serene++; if (candidates.Count > 0) route.Node(candidates[0]).ConvertToSerene(.15f);
                var special = SpecialRoomPlan.Plan(route, candidates.Take(1).ToList()); Assert.GreaterOrEqual(special.ShopNode, 0, label); route.Node(special.ShopNode).ConvertToShop();
                Assert.GreaterOrEqual(route.Paths.Min(p => p.Count(id => route.Node(id).IsEncounter)), 4, label + ": too few fights left");
                timer.Restart(); var plan = RoomHazardPlan.Plan(route, null); slowest = Math.Max(slowest, timer.Elapsed.TotalMilliseconds); hazardRooms += route.Nodes.Count(n => RoomHazardPlan.CanHaveHazards(route, n));
                foreach (var pair in plan) foreach (var hazard in pair.Value) { hazards++; foreach (var p in hazard.Samples()) Assert.IsTrue(route.Node(pair.Key).Shape.Clear(p, RoomHazardPlan.SolidDistance - .01f), label + ": hazard in a wall"); }
            }
            Debug.Log("RunMap content: hazards " + hazards + " in " + hazardRooms + " eligible rooms, runs that can have a serene room " + serene + "/40, slowest hazard plan " + slowest.ToString("0") + " ms"); Assert.Greater(hazards, 40);
        }

        [Test]
        public void ASequenceOfRoomsNeverComesBack()
        {
            string folder = Path.Combine(Path.GetTempPath(), "TechGuyTests", "RunMap-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            try
            {
                var store = new MetaProgressStore(Path.Combine(folder, MetaProgressStore.FileName));
                File.WriteAllText(store.FilePath, "{\"schemaVersion\":2,\"runsStarted\":4,\"fragments\":30,\"upgrades\":[\"reroll\"],\"rescuedAllies\":[\"a\"],\"gifts\":2,\"equippedArtifact\":\"\"}");
                var old = store.Load(); Assert.AreEqual(3, old.schemaVersion); Assert.AreEqual(4, old.runsStarted); Assert.AreEqual(30, old.fragments); Assert.AreEqual(2, old.gifts); Assert.IsTrue(old.HasUpgrade("reroll")); Assert.IsTrue(old.HasAlly("a")); Assert.IsEmpty(old.roomSequences);

                var definition = AssetDatabase.LoadAssetAtPath<ManualRunDefinition>("Assets/_Project/ScriptableObjects/Run/FirstSectorManual.asset");
                Assert.IsTrue(ManualRouteValidator.Validate(definition, out var paths, out _)); var authored = new ManualRouteSnapshot(definition, paths);
                Func<ulong, ManualRouteSnapshot> draw = s => ManualRunRandomizer.GenerateMap(authored, s, null, RoomFamilySet.Universe1);
                ulong first = 11, second = 11, third = 11;
                var one = ProgressionDirector.DrawFreshMap(old, "u", ref first, draw, out bool fresh); Assert.IsTrue(fresh); Assert.AreEqual(11UL, first); Assert.AreEqual(4, one.PathCodes.Count);
                var saved = store.RecordRunStarted("run", "u", one.PathCodes); Assert.AreEqual(5, saved.runsStarted); saved = store.Load();
                Assert.IsTrue(one.PathCodes.All(c => saved.HasRoomSequence("u", c))); Assert.IsFalse(saved.HasRoomSequence("other", one.PathCodes[0])); Assert.AreEqual(30, saved.fragments);
                var two = ProgressionDirector.DrawFreshMap(saved, "u", ref second, draw, out fresh); Assert.IsTrue(fresh); Assert.AreNotEqual(11UL, second, "The same seed gives another map after its first run."); Assert.IsEmpty(one.PathCodes.Intersect(two.PathCodes)); Assert.AreEqual(second, two.RewardSeed);
                // A seed asked for by hand is kept, seen or not; only when it has no map does the chain move on.
                ulong asked = 11; var same = ProgressionDirector.DrawFreshMap(saved, "u", ref asked, draw, out fresh, true); Assert.IsFalse(fresh); Assert.AreEqual(11UL, asked); CollectionAssert.AreEqual(one.PathCodes, same.PathCodes);
                asked = 11; var moved = ProgressionDirector.DrawFreshMap(saved, "u", ref asked, s => s == 11 ? throw new InvalidOperationException("refused") : draw(s), out _, true); Assert.AreEqual(ProgressionDirector.NextMapSeed(11), asked); Assert.IsNotNull(moved);
                // A single repeated path is enough to draw again; an exhausted chain still gives a map.
                var stuck = ProgressionDirector.DrawFreshMap(saved, "u", ref third, _ => one, out fresh); Assert.IsFalse(fresh); Assert.AreSame(one, stuck);
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
