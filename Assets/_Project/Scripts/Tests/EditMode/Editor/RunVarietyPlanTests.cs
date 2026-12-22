using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>21/12/2026: runs differ in enemy packs and in where the second transformation is, on the published route.</summary>
    public sealed class RunVarietyPlanTests
    {
        private const int Runs = 200;
        private ManualRouteSnapshot _source;

        [SetUp] public void Load()
        {
            var definition = AssetDatabase.LoadAssetAtPath<ManualRunDefinition>("Assets/_Project/ScriptableObjects/Run/FirstSectorManual.asset");
            Assert.IsTrue(ManualRouteValidator.TrySnapshot(definition, Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]), out _source, out string error), error);
        }

        private ManualRouteSnapshot Generate(ulong seed) => ManualRunRandomizer.Generate(_source, seed, Array.Empty<GameObject>());

        [Test]
        public void PacksAreSeededNeverRepeatAndRespectTheEarlyRooms()
        {
            var orders = new HashSet<string>(); var openings = new HashSet<string>(); var seen = new HashSet<string>();
            for (ulong seed = 1; seed <= Runs; seed++)
            {
                var route = Generate(seed);
                var packs = RoomPackPlan.Assign(route);
                CollectionAssert.AreEqual(packs, RoomPackPlan.Assign(Generate(seed)), "Same seed, same packs.");
                CollectionAssert.AreEquivalent(route.Nodes.Where(n => n.Kind == ManualNodeKind.Combat).Select(n => n.Id), packs.Keys);
                CollectionAssert.AllItemsAreUnique(packs.Values);
                CollectionAssert.Contains(RoomPackPlan.Opening, packs[1]);
                foreach (int early in new[] { 1, 2, 4 }) Assert.AreNotEqual(RoomPackPlan.CampoMinado, packs[early]);
                orders.Add(string.Join(",", packs.OrderBy(p => p.Key).Select(p => p.Value)));
                openings.Add(packs[1]); seen.UnionWith(packs.Values);
            }
            Assert.Greater(orders.Count, Runs * .9f, "Almost every run has its own order.");
            CollectionAssert.AreEquivalent(RoomPackPlan.Opening, openings);
            CollectionAssert.AreEquivalent(RoomPackPlan.Names, seen);
        }

        [Test]
        public void EveryPackHasItsPrefabsAndFitsAnyRoom()
        {
            var archetypes = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/EnemyArchetypes" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponent<EnemyVariant>())
                .Where(v => v).Select(v => v.ArchetypeId).ToList();
            foreach (string pack in RoomPackPlan.Names)
            {
                Assert.That(RoomPackPlan.Roster(pack).Sum(e => e.count), Is.InRange(4, 11), pack);
                foreach (var (id, _) in RoomPackPlan.Roster(pack)) CollectionAssert.Contains(archetypes, id, pack);
            }
        }

        [Test]
        public void SecondTransformationMovesButTheTotalAndTheFixedOnesStay()
        {
            var places = new Dictionary<int, int>();
            for (ulong seed = 1; seed <= Runs; seed++)
            {
                var route = Generate(seed);
                int chosen = RewardVarietyPlan.Apply(route);
                CollectionAssert.AreEquivalent(new[] { 1, 7, chosen },
                    route.Nodes.Where(n => n.RewardAt(0) == RunRewardKind.Mutation).Select(n => n.Id), "Opening, elite and one more.");
                Assert.IsTrue(route.Nodes.All(n => n.TotalAcquisitions == (n.IsEncounter && n.Kind != ManualNodeKind.Boss ? 1 : 0)));
                Assert.AreEqual(RunRewardKind.Mutation, route.Node(chosen).Reward, "The map reads the same reward.");
                var again = Generate(seed); Assert.AreEqual(chosen, RewardVarietyPlan.Apply(again), "Seeded.");
                places.TryGetValue(chosen, out int count); places[chosen] = count + 1;
            }
            CollectionAssert.AreEquivalent(new[] { 2, 5, 9 }, places.Keys);
            Assert.IsTrue(places.Values.All(count => count > Runs * .2f), "No place dominates.");
        }
    }
}
