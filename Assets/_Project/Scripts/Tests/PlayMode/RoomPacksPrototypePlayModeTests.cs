using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Room packs (default since 11/11/2026): rosters per pack, fodder outside the melee cap, Editor switch to compare.</summary>
    public sealed class RoomPacksPrototypePlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private bool _previous;

        [SetUp] public void Remember() => _previous = EditorPrefs.GetBool(ProgressionDirector.RoomPacksPrefKey, true);
        [TearDown] public void Restore() => EditorPrefs.SetBool(ProgressionDirector.RoomPacksPrefKey, _previous);

        private static IEnumerator LoadFirstSector(bool packs, ulong seed = 7)
        {
            EditorPrefs.SetBool(ProgressionDirector.RoomPacksPrefKey, packs);
            SessionState.SetString(RunSeedSource.NextEditorSeedKey, seed.ToString());
            yield return SceneManager.LoadSceneAsync("FirstSector");
            for (int frame = 0; frame < 4; frame++) yield return null;
        }

        private static string Roster(ManualNodeDefinition node) =>
            string.Join(",", node.Spawns.Select(s => s.Prefab.GetComponent<EnemyVariant>().ArchetypeId).OrderBy(id => id));

        [UnityTest]
        public IEnumerator PacksReplaceNormalCombatRostersUnlessSwitchedOff()
        {
            yield return LoadFirstSector(false);
            var director = Object.FindFirstObjectByType<ProgressionDirector>();
            Assert.IsNotNull(director.ManualSession);
            Assert.IsTrue(director.ManualSession.Route.Nodes.All(n => director.RoomPackFor(n.Id) == null), "Switched off: the old uniform draw, no pack.");

            yield return LoadFirstSector(true);
            director = Object.FindFirstObjectByType<ProgressionDirector>();
            var combat = director.ManualSession.Route.Nodes.Where(n => n.Kind == ManualNodeKind.Combat).ToList();
            Assert.IsNotEmpty(combat);
            CollectionAssert.AllItemsAreUnique(combat.Select(n => director.RoomPackFor(n.Id)), "No pack repeats in a run.");
            foreach (var node in combat)
            {
                string pack = director.RoomPackFor(node.Id);
                CollectionAssert.Contains(RoomPackPlan.Names, pack, "Room " + node.Id);
                Assert.AreEqual(string.Join(",", RoomPackPlan.Roster(pack).SelectMany(e => Enumerable.Repeat(e.id, e.count)).OrderBy(id => id)),
                    Roster(node), "Roster of " + pack);
                if (pack == "Mira")
                    Assert.AreEqual("Leque,None,Rajada", string.Join(",", node.Spawns.Where(s => s.Prefab.GetComponent<EnemyVariant>().ArchetypeId == ArchetypeId.Shooter)
                        .Select(s => s.Modifier.ToString()).OrderBy(m => m)), "Mira always has one Leque and one Rajada Shooter.");
                Assert.IsTrue(node.Spawns.All(s => s.Rank == EnemyRank.Normal));
                if (node.SpatialLayout != null) Assert.IsTrue(node.Spawns.All(s => node.SpatialLayout.Clear(s.Offset, 1f)), "Safe slots in room " + node.Id);
            }
            Assert.IsTrue(director.ManualSession.Route.Nodes.Where(n => n.Kind != ManualNodeKind.Combat).All(n => director.RoomPackFor(n.Id) == null),
                "Elite, boss and other rooms are untouched.");
        }

        /// <summary>Every pack is fought and cleared in real runs: all enemies spawn, reach the NavMesh and the room closes.</summary>
        [UnityTest]
        public IEnumerator EveryPackSpawnsAndClearsInPublishedRuns()
        {
            int weapon = PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey, 0);
            PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, 0);
            var pending = new System.Collections.Generic.HashSet<string>(RoomPackPlan.Names);
            // Another fixture can leave the shared mouse pressed, and a card needs a released button first.
            if (UnityEngine.InputSystem.Mouse.current != null)
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current, new UnityEngine.InputSystem.LowLevel.MouseState());
            try
            {
                for (ulong seed = 201; seed < 213 && pending.Count > 0; seed++)
                {
                    yield return LoadFirstSector(true, seed);
                    var director = Object.FindFirstObjectByType<ProgressionDirector>();
                    var player = Object.FindFirstObjectByType<PlayerActor>();
                    var session = director.ManualSession; var run = player.GetComponent<RunBoons>();
                    player.AddDamageImmunity(director);
                    var path = session.Route.Paths.OrderByDescending(p => p.Count(id => director.RoomPackFor(id) is string pack && pending.Contains(pack))).First();
                    foreach (int id in path.Skip(1).TakeWhile(id => id != session.Route.BossNode))
                    {
                        Assert.IsTrue(director.TryCommitDestination(session.Id, id), "Commit " + id);
                        Assert.IsTrue(player.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(StandingPoint(director, id)));
                        Assert.IsTrue(director.TryEnterNode(session.Id, id), "Enter " + id);
                        yield return null;
                        if (session.Phase == RunPhase.RepairPending) { Assert.IsTrue(director.TryResolveRepair(session.Id, id, false)); yield return null; continue; }
                        string pack = director.RoomPackFor(id);
                        if (session.Phase == RunPhase.Encounter)
                        {
                            Assert.GreaterOrEqual(director.ManualEnemiesRemaining, session.Route.Node(id).Spawns.Count, "All of " + pack + " spawned.");
                            float fight = Time.realtimeSinceStartup + 1.5f; // long enough for supports, casters and spawners to act
                            while (pack != null && pending.Contains(pack) && Time.realtimeSinceStartup < fight) yield return null;
                        }
                        float end = Time.realtimeSinceStartup + 8f;
                        while (session.Phase == RunPhase.Encounter)
                        {
                            EncounterTestKill.All(director, player);
                            Assert.Less(Time.realtimeSinceStartup, end, "Room " + id + " (" + pack + ") did not close.");
                            yield return null;
                        }
                        end = Time.realtimeSinceStartup + 8f;
                        while (session.Phase == RunPhase.RewardPending)
                        {
                            if (!run.IsChoosing) director.TryOpenManualReward(session.Id, id, session.RewardOrdinal);
                            yield return null;
                            if (run.IsChoosing && run.Choices.Count > 0) run.Choose(0);
                            Assert.Less(Time.realtimeSinceStartup, end, "Reward of room " + id + " (" + pack + ") did not resolve.");
                        }
                        if (pack != null) pending.Remove(pack);
                    }
                }
                Assert.IsEmpty(pending, "Packs never fought.");
            }
            finally { PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, weapon); Time.timeScale = 1f; }
        }

        private static Vector3 StandingPoint(ProgressionDirector director, int room)
        {
            var center = director.ManualSession.Route.Node(room).Center; var layout = director.ManualEnvironment.NodeLayout(room);
            if (layout == null || layout.Clear(Vector3.zero, 1.5f)) return center;
            for (int r = 1; r < 12; r++) for (int x = -r; x <= r; x++) for (int z = -r; z <= r; z++)
                if (layout.Clear(new Vector3(x, 0, z), 1.5f)) return center + new Vector3(x, 0, z);
            return center;
        }

        [Test]
        public void FodderAttacksOutsideTheMeleeCapOnlyWhenConfigured()
        {
            var room = new GameObject("Pack coordinator");
            try
            {
                var coordinator = room.AddComponent<SwarmAttackCoordinator>();
                coordinator.ConfigureCapacity(3);
                var swarm = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/EnemyArchetypes/Swarm.prefab");
                var grunt = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/EnemyArchetypes/Grunt.prefab");
                var swarmAi = swarm.GetComponent<EnemyAI>(); var gruntAi = grunt.GetComponent<EnemyAI>();
                Assert.IsFalse(coordinator.IsUncapped(swarmAi), "Capped by default.");
                coordinator.ConfigureUncapped(new[] { ArchetypeId.Swarm, ArchetypeId.Rush });
                Assert.IsTrue(coordinator.IsUncapped(swarmAi));
                Assert.IsFalse(coordinator.IsUncapped(gruntAi), "Anchors and line still use tokens.");
            }
            finally { Object.DestroyImmediate(room); }
        }

        [Test]
        public void ChargerEngagesFromItsChargeBand()
        {
            Assert.AreEqual(EnemyAttackPatterns.ChargerEngagementRange,
                EnemyAttackPatterns.EngagementRange(EnemyAttackTraits.None, 0, 1.8f, ArchetypeId.Charger));
            Assert.Greater(EnemyAttackPatterns.ChargerEngagementRange, 5f, "The charge opens from a distance, not in contact.");
        }
    }
}
