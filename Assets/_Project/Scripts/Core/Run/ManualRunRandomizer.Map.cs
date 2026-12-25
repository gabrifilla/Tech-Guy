using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The run on a generated map (<see cref="RunMapGenerator"/>). The authored definition only supplies the content: enemy pool, elite,
/// boss, repair amount and names. Rooms, forks, passages and positions come from the seed.
/// </summary>
public static partial class ManualRunRandomizer
{
    private const int MapSeeds = 8;

    /// <summary>
    /// The run of <paramref name="runSeed"/>. If that seed has no valid map, the one of the next seed derived from it, always the same:
    /// <see cref="ManualRouteSnapshot.RewardSeed"/> tells which was used.
    /// </summary>
    public static ManualRouteSnapshot GenerateMap(ManualRouteSnapshot source, ulong runSeed, IReadOnlyList<GameObject> enemyPrefabs,
        RoomFamilySet families, float coverChance = 0f, BossArenaSpec bossArena = null)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        for (int attempt = 1; ; attempt++, runSeed = ProgressionDirector.NextMapSeed(runSeed))
        {
            try { return DrawMap(source, runSeed, enemyPrefabs, families, coverChance, bossArena); }
            catch (RunMapException) when (attempt < MapSeeds) { }
        }
    }

    private static ManualRouteSnapshot DrawMap(ManualRouteSnapshot source, ulong runSeed, IReadOnlyList<GameObject> enemyPrefabs,
        RoomFamilySet families, float coverChance, BossArenaSpec bossArena)
    {
        var map = RunMapGenerator.Generate(runSeed, families, coverChance, bossArena);
        var authored = source.Nodes.OrderBy(node => node.Id).ToList();
        var pool = BuildPool(source, enemyPrefabs); pool.RemoveAll(IsRetiredFromDraw);
        var fighters = pool.Where(prefab => !IsSupport(prefab)).ToList();
        if (fighters.Count == 0) throw new InvalidOperationException("Procedural run needs at least one combat-capable enemy prefab.");
        var content = new Dictionary<ManualNodeKind, ManualNodeDefinition>();
        foreach (var node in authored) if (!content.ContainsKey(node.Kind)) content.Add(node.Kind, node);
        var depths = new Dictionary<int, int>();
        foreach (var path in map.Paths) for (int i = 0; i < path.Length; i++) if (!depths.TryGetValue(path[i], out int depth) || depth < i) depths[path[i]] = i;
        // Transformations: the opening room, the elite and one fight on the trunk (RewardVarietyPlan then draws which one).
        int opening = map.Paths[0][1], second = map.Nodes.First(n => n.Id != opening && n.Kind == ManualNodeKind.Combat && map.Paths.All(p => p.Contains(n.Id))).Id;
        Vector3 origin = source.Node(source.StartNode).Center;
        var generated = new List<ManualNodeDefinition>(); int fights = 0;
        foreach (var room in map.Nodes)
        {
            if (!content.TryGetValue(room.Kind, out var template)) throw new InvalidOperationException("The authored run has no room of kind " + room.Kind + ".");
            var rng = new SeededRng(SeedDerivation.SplitMix64(SeedDerivation.SplitMix64(runSeed ^ unchecked((ulong)room.Id)) ^ EnemyStream));
            Vector2 size = room.Shape.CenteredSize;
            var spawns = PlanEnemies(template, size, depths[room.Id], pool, fighters, rng);
            if (room.Kind == ManualNodeKind.Combat || room.Kind == ManualNodeKind.Elite)
                spawns = room.Shape.Arrange(spawns, FirstSectorEncounterLayout.IsBackline) ?? throw new RunMapException("No room for the enemies of room " + room.Id + " (" + room.Family + ").");
            bool fight = room.Kind == ManualNodeKind.Combat || room.Kind == ManualNodeKind.Elite;
            var reward = !fight ? RunRewardKind.None : room.Id == opening || room.Id == second || room.Kind == ManualNodeKind.Elite ? RunRewardKind.Mutation : RunRewardKind.Technique;
            string label = room.Kind == ManualNodeKind.Combat ? "C" + ++fights : template.Label;
            var node = new ManualNodeDefinition(room.Id, label, room.Kind, reward, fight ? 1 : 0, origin + room.Center, size, template.RepairFraction, spawns);
            if (fight) node.ConfigureSingleReward(reward);
            node.ConfigureShape(room.Shape);
            generated.Add(node);
        }
        return new ManualRouteSnapshot(source.DefinitionId, map, generated, origin);
    }
}
