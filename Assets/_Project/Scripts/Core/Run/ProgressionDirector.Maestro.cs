using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Etapa 5d (14/11/2026): elite rooms become the Maestro das Marionetes. After the draw and the enemy variety, an
/// elite room's common enemies are replaced by <see cref="MaestroOfPuppets.PuppetCount"/> Grunts at the drawn
/// positions (the draw itself, its seeds and the tested 09/09B rooms are untouched). At spawn time the elite gets
/// the <see cref="MaestroOfPuppets"/> component and the Grunts become its puppets.
/// </summary>
public sealed partial class ProgressionDirector
{
    private void ApplyMaestroRooms(ManualRouteSnapshot route)
    {
        GameObject puppet = ArchetypePrefab(ArchetypeId.Grunt);
        if (route == null || !puppet) return;
        foreach (var node in route.Nodes)
        {
            if (node.Kind != ManualNodeKind.Elite || node.Spawns == null) continue;
            var roster = MaestroRoomPlan.Apply(node.Spawns, puppet);
            if (roster != null) node.ConfigurePrototypeSpawns(roster);
        }
    }

    private void AttachMaestro(ManualNodeDefinition node, Actor elite, List<Actor> puppets)
    {
        if (node == null || node.Kind != ManualNodeKind.Elite || !elite || !_player) return;
        GameObject prefab = ArchetypePrefab(ArchetypeId.Grunt);
        int seed = unchecked((int)SeedDerivation.SplitMix64((ManualSession.Route.RewardSeed ?? 0UL) ^ (ulong)node.Id ^ 0x4D41_4553UL));
        MaestroOfPuppets.Attach(elite, puppets, _player.transform, position => SpawnPuppet(prefab, position), seed);
    }

    private Actor SpawnPuppet(GameObject prefab, Vector3 position)
    {
        if (!prefab || !_manualEncounterRoot || ManualSession == null || ManualSession.Phase != RunPhase.Encounter) return null;
        var instance = Instantiate(prefab, position, Quaternion.identity, _manualEncounterRoot.transform);
        var reaction = instance.GetComponent<CombatReactionController>() ?? instance.AddComponent<CombatReactionController>();
        reaction.ConfigureRank(EnemyRank.Normal);
        var actor = instance.GetComponent<Actor>();
        OnManualEnemyProduced(actor);
        return actor;
    }
}

/// <summary>Pure roster change behind the Maestro rooms (testable).</summary>
public static class MaestroRoomPlan
{
    /// <summary>Elite stays; the commons become exactly five puppets at the drawn positions. Null when no elite.</summary>
    public static List<ManualEnemySpawn> Apply(IReadOnlyList<ManualEnemySpawn> spawns, GameObject puppet)
    {
        ManualEnemySpawn elite = null;
        var offsets = new List<Vector3>();
        foreach (var spawn in spawns)
        {
            if (spawn == null) continue;
            if (spawn.Rank == EnemyRank.Elite && elite == null) elite = spawn;
            else if (spawn.Rank == EnemyRank.Normal) offsets.Add(spawn.Offset);
        }
        if (elite == null || !puppet) return null;
        var result = new List<ManualEnemySpawn> { elite };
        for (int i = 0; i < MaestroOfPuppets.PuppetCount; i++)
        {
            Vector3 offset = offsets.Count > 0 ? offsets[i % offsets.Count] : elite.Offset;
            if (i >= offsets.Count) offset += Quaternion.Euler(0f, 72f * i, 0f) * Vector3.forward * 1.5f;
            result.Add(new ManualEnemySpawn(puppet, offset, EnemyRank.Normal));
        }
        return result;
    }
}
