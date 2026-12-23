using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Scenery hazards over 500 published routes with their real rosters: seeded, in the right rooms and with room around them.</summary>
    public sealed class RoomHazardPlanTests
    {
        [Test]
        public void HazardsAreSeededKeepTheirDistancesAndSkipCalmRooms()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ManualRunDefinition>("Assets/_Project/ScriptableObjects/Run/FirstSectorManual.asset");
            var content = AssetDatabase.LoadAssetAtPath<FirstSectorContentDefinition>("Assets/_Project/ScriptableObjects/Run/FirstSectorContent.asset");
            Assert.IsTrue(ManualRouteValidator.TrySnapshot(definition, Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]), out var source, out string error), error);
            var variants = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p && p.GetComponent<EnemyVariant>() && p.GetComponent<EnemyAI>() && !p.GetComponent<SectorBoss>() && p.GetComponent<EnemyVariant>().ArchetypeId != null)
                .GroupBy(p => p.GetComponent<EnemyVariant>().ArchetypeId).ToDictionary(g => g.Key, g => g.First());
            int fights = 0, withHazard = 0, strips = 0, capacitors = 0; var families = new Dictionary<string, int[]>(); var perRun = new int[12]; var amounts = new int[3];
            for (ulong seed = 1; seed <= 500; seed++)
            {
                var route = ManualRunRandomizer.Generate(source, seed, variants.Values.ToList(), content, true, true, true);
                foreach (var pack in RoomPackPlan.Assign(route))
                {
                    var roster = RoomPackPlan.Roster(pack.Value).SelectMany(e => Enumerable.Range(0, e.count).Select(_ => new ManualEnemySpawn(variants[e.id], Vector3.zero, EnemyRank.Normal))).ToList();
                    var placed = ProgressionDirector.PlacePack(route.Node(pack.Key), roster); if (placed != null) route.Node(pack.Key).ConfigurePrototypeSpawns(placed);
                }
                foreach (var elite in route.Nodes.Where(n => n.Kind == ManualNodeKind.Elite))
                    elite.ConfigurePrototypeSpawns(MaestroRoomPlan.Apply(elite.Spawns, variants[ArchetypeId.Grunt]));
                var taken = new List<int>(); var calm = SereneRoomPlan.Candidates(route);
                if (seed % 2 == 0 && calm.Count > 0) { route.Node(calm[0]).ConvertToSerene(.15f); taken.Add(calm[0]); }
                int shop = SpecialRoomPlan.Plan(route, taken).ShopNode; if (shop >= 0) route.Node(shop).ConvertToShop();

                bool Covered(ManualNodeDefinition n) => content.HasCover(seed, n);
                var plan = RoomHazardPlan.Plan(route, Covered);
                if (seed <= 20) CollectionAssert.AreEqual(Flat(plan), Flat(RoomHazardPlan.Plan(route, Covered)), "Seeded.");
                var openings = route.Connections.Where(c => c.From == route.StartNode).Select(c => c.To).ToList();
                var corridors = ProceduralRunGeometryPlan.Create(route);
                foreach (var node in route.Nodes)
                {
                    bool has = plan.TryGetValue(node.Id, out var hazards);
                    if (!node.IsEncounter || node.Kind == ManualNodeKind.Boss || openings.Contains(node.Id)) { Assert.IsFalse(has, "seed " + seed + " calm room " + node.Id); continue; }
                    string family = node.SpatialLayout?.Family.ToString() ?? "Rectangle"; fights++;
                    if (!families.TryGetValue(family, out var tally)) families[family] = tally = new int[2];
                    tally[0]++; amounts[has ? hazards.Count : 0]++;
                    if (!has) continue;
                    withHazard++; tally[1]++; string where = "seed " + seed + " room " + node.Id + " " + family;
                    Assert.LessOrEqual(hazards.Count, 2, where);
                    var doors = RoomHazardPlan.Doors(route, corridors, node.Id); Assert.IsNotEmpty(doors);
                    foreach (var hazard in hazards)
                    {
                        if (hazard.Kind == RoomHazardKind.Strip) strips++; else capacitors++;
                        foreach (var p in hazard.Samples())
                        {
                            Assert.IsTrue(Floor(node, Covered(node), p), where + " off the floor");
                            Assert.IsTrue(doors.All(d => (d - p).magnitude >= 3.99f), where + " door");
                            Assert.IsTrue(node.Spawns.All(s => new Vector2(s.Offset.x - p.x, s.Offset.z - p.z).magnitude >= .75f), where + " spawn");
                            Assert.GreaterOrEqual(p.magnitude, 1.45f, where + " reward anchor");
                        }
                    }
                    if (hazards.Count == 2) Assert.IsTrue(hazards[0].Samples().All(a => hazards[1].Samples().All(b => (a - b).magnitude > 1.4f)), where + " overlap");
                }
                perRun[plan.Count]++;
            }
            float share = withHazard / (float)fights;
            Debug.Log("ROOM_HAZARDS seeds=500 fights=" + fights + " with=" + share.ToString("P1") + " none/one/two=" + string.Join("/", amounts) + " strips=" + strips + " capacitors=" + capacitors +
                " perRun=" + string.Join(",", perRun) + " " + string.Join(" ", families.Select(f => f.Key + "=" + (f.Value[1] / (float)f.Value[0]).ToString("P0"))));
            Assert.That(share, Is.InRange(.5f, .75f)); Assert.Greater(strips, 200); Assert.Greater(capacitors, 200);
        }

        private static List<string> Flat(Dictionary<int, List<RoomHazard>> plan) =>
            plan.SelectMany(p => p.Value.Select(h => p.Key + h.Kind.ToString() + h.Point.ToString("F3") + h.Yaw + "/" + h.Length + "/" + h.Offset)).ToList();

        // Written apart from the plan's own test: real floor cells, covers and the ring's solid middle.
        private static bool Floor(ManualNodeDefinition node, bool covered, Vector3 p)
        {
            var layout = node.SpatialLayout; var point = new Vector2(p.x, p.z);
            if (layout != null)
                return layout.Floors.Any(r => r.Contains(point)) && !layout.Covers.Any(r => r.Contains(point)) && !(layout.CentralStructure.HasValue && layout.CentralStructure.Value.Contains(point));
            if (Mathf.Abs(p.x) > node.ArenaSize.x * .5f - .5f || Mathf.Abs(p.z) > node.ArenaSize.y * .5f - .5f) return false;
            for (int i = 0; covered && i < 2; i++)
            {
                Vector3 c = FirstSectorContentDefinition.CoverCenter(i), s = FirstSectorContentDefinition.CoverSize;
                if (Mathf.Abs(p.x - c.x) < s.x * .5f && Mathf.Abs(p.z - c.z) < s.z * .5f) return false;
            }
            return true;
        }
    }
}
