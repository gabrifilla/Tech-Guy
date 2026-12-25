using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Room packs (enemy review 10/11/2026; approved after playtest 11/11/2026 and made the default): normal combat rooms get
/// a role "pack" instead of the uniform draw. On in builds; in the Editor it can be switched off to compare
/// (menu: Tech Guy ▸ Protótipo ▸ Salas-pacote). <see cref="RoomPackPlan"/> draws them per run (21/12/2026; before, they
/// followed the room id and every run was the same). Elite and Boss rooms are untouched. Swarm and
/// Rush attack outside the melee token cap in pack rooms.
/// </summary>
public sealed partial class ProgressionDirector
{
    public const string RoomPacksPrefKey = "TechGuy.Prototype.RoomPacks";
    private static readonly ArchetypeId[] PackFodder = { ArchetypeId.Swarm, ArchetypeId.Rush };

    private readonly Dictionary<int, string> _roomPackByNode = new Dictionary<int, string>();

    private static bool RoomPacksEnabled
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool(RoomPacksPrefKey, true);
#else
            return true;
#endif
        }
    }

    /// <summary>Name of the pack in <paramref name="nodeId"/> this run, or null.</summary>
    public string RoomPackFor(int nodeId) => _roomPackByNode.TryGetValue(nodeId, out var pack) ? pack : null;

    private void ApplyPrototypeRoomPacks(ManualRouteSnapshot route)
    {
        _roomPackByNode.Clear();
        if (!RoomPacksEnabled || route == null) return;
        var packs = RoomPackPlan.Assign(route);
        foreach (var node in route.Nodes)
        {
            if (node.Kind != ManualNodeKind.Combat) continue;
            string packName = packs[node.Id];
            var roster = Pack(RoomPackPlan.Roster(packName));
            if (roster == null) { Debug.LogWarning("[Salas-pacote] Prefab de arquétipo ausente; sala " + node.Id + " mantida.", this); continue; }
            var placed = PlacePack(node, roster);
            if (placed == null) { Debug.LogWarning("[Salas-pacote] Sem posições seguras na sala " + node.Id + "; mantida.", this); continue; }
            node.ConfigurePrototypeSpawns(placed);
            _roomPackByNode[node.Id] = packName;
        }

    }

    private List<ManualEnemySpawn> Pack(IReadOnlyList<(ArchetypeId id, int count)> entries)
    {
        var result = new List<ManualEnemySpawn>();
        foreach (var (id, count) in entries)
        {
            var variant = _archetypePrefabs?.FirstOrDefault(v => v && v.ArchetypeId == id);
            if (!variant) return null;
            for (int i = 0; i < count; i++) result.Add(new ManualEnemySpawn(variant.gameObject, Vector3.zero, EnemyRank.Normal));
        }
        return result;
    }

    /// <summary>Spatial rooms reuse their own safe-slot arrangement; rectangles use a 3×4 grid kept off the covers.</summary>
    internal static List<ManualEnemySpawn> PlacePack(ManualNodeDefinition node, List<ManualEnemySpawn> roster)
    {
        if (node.Shape != null) return node.Shape.Arrange(roster, FirstSectorEncounterLayout.IsBackline);
        if (node.SpatialLayout != null)
        {
            try { return node.SpatialLayout.Arrange(roster); }
            catch (System.InvalidOperationException) { return null; }
        }
        float halfX = node.ArenaSize.x * .5f - 3f, halfZ = node.ArenaSize.y * .5f - 3f;
        var slots = new List<Vector3>();
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 4; column++)
                slots.Add(new Vector3(-halfX + (column + .5f) * halfX * .5f, 0f, -halfZ + (row + .5f) * halfZ * (2f / 3f)));
        // Backline roles take the far rows, pressure roles the near ones.
        var ordered = roster.OrderBy(s => FirstSectorEncounterLayout.IsBackline(s.Prefab) ? 1 : 0).ToList();
        if (ordered.Count > slots.Count) return null;
        var result = new List<ManualEnemySpawn>();
        for (int i = 0; i < ordered.Count; i++)
        {
            int row = FirstSectorEncounterLayout.IsBackline(ordered[i].Prefab) ? 2 : i / 4;
            var slot = slots.Where(p => !result.Any(r => (r.Offset - p).sqrMagnitude < .01f))
                .OrderBy(p => Mathf.Abs(p.z - slots[row * 4].z)).First();
            result.Add(new ManualEnemySpawn(ordered[i].Prefab, slot, ordered[i].Rank));
        }
        return FirstSectorContentDefinition.SafeSpawns(result, node.ArenaSize);
    }

    private void ConfigurePackCoordinator(SwarmAttackCoordinator coordinator, int nodeId)
    {
        if (coordinator && _roomPackByNode.ContainsKey(nodeId)) coordinator.ConfigureUncapped(PackFodder);
    }
}
