using System.Collections.Generic;
using UnityEngine;

/// <summary>Validated copies of authoring lists and values. Unity asset references retain their identity.</summary>
public sealed class ManualRouteSnapshot
{
    private readonly Dictionary<int, ManualNodeDefinition> _nodes = new Dictionary<int, ManualNodeDefinition>();
    private readonly List<ManualConnectionDefinition> _connections = new List<ManualConnectionDefinition>();
    private readonly List<ManualExclusiveGroup> _groups = new List<ManualExclusiveGroup>();
    private readonly List<int[]> _paths = new List<int[]>();
    public string DefinitionId { get; }
    public int StartNode { get; }
    public int BossNode { get; }
    // Seed for reward draws is independent of session identity and world/decorative RNG.
    public ulong? RewardSeed { get; }
    internal bool TitanicConductorPlaytest { get; }
    public IReadOnlyCollection<ManualNodeDefinition> Nodes => _nodes.Values;
    public IReadOnlyList<ManualConnectionDefinition> Connections => _connections.AsReadOnly();
    public IReadOnlyList<ManualExclusiveGroup> Groups => _groups.AsReadOnly();
    /// <summary>Passages of a generated map, in world coordinates; empty on the authored route.</summary>
    public IReadOnlyList<RunCorridor> Corridors { get; private set; } = System.Array.Empty<RunCorridor>();
    /// <summary>Generated map: the code of each path's sequence of rooms (<see cref="RunMap.PathCodes"/>).</summary>
    public IReadOnlyList<string> PathCodes { get; private set; } = System.Array.Empty<string>();
    public ManualNodeDefinition Node(int id) => _nodes.TryGetValue(id, out var node) ? node : null;
    public IReadOnlyList<int[]> Paths
    {
        get { var result = new List<int[]>(); foreach (var path in _paths) result.Add((int[])path.Clone()); return result.AsReadOnly(); }
    }
    internal ManualRouteSnapshot(ManualRunDefinition definition, List<int[]> paths)
    {
        DefinitionId = definition.DefinitionId; StartNode = definition.StartNode; BossNode = definition.BossNode;
        foreach (var node in definition.Nodes) _nodes.Add(node.Id, node.Copy());
        foreach (var edge in definition.Connections) _connections.Add(new ManualConnectionDefinition(edge.Id, edge.From, edge.To));
        foreach (var group in definition.Groups) _groups.Add(new ManualExclusiveGroup(group.Id, group.DecisionNode, group.FirstBranch, group.SecondBranch));
        foreach (var path in paths) _paths.Add((int[])path.Clone());
    }

    /// <summary>
    /// A generated map: its own rooms, passages and forks. <paramref name="nodes"/> carry the content and the shapes. With
    /// <paramref name="firstId"/> every id of the map moves up by it (the nodes come with theirs already moved): what a run keeps per
    /// room, such as reward tickets, must not meet the same id in two universes.
    /// </summary>
    internal ManualRouteSnapshot(string definitionId, RunMap map, IEnumerable<ManualNodeDefinition> nodes, Vector3 origin, int firstId = 0)
    {
        DefinitionId = definitionId; StartNode = map.StartNode + firstId; BossNode = map.BossNode + firstId; RewardSeed = map.Seed;
        int[] Moved(IEnumerable<int> ids) { var list = new List<int>(); foreach (int id in ids) list.Add(id + firstId); return list.ToArray(); }
        foreach (var node in nodes) _nodes.Add(node.Id, node.Copy());
        foreach (var edge in map.Connections) _connections.Add(new ManualConnectionDefinition(edge.Id + firstId, edge.From + firstId, edge.To + firstId));
        foreach (var group in map.Groups) _groups.Add(new ManualExclusiveGroup(group.Id, group.DecisionNode + firstId, Moved(group.FirstBranch), Moved(group.SecondBranch)));
        foreach (var path in map.Paths) _paths.Add(Moved(path));
        var corridors = new List<RunCorridor>();
        foreach (var c in map.Corridors) corridors.Add(new RunCorridor(c.EdgeId + firstId, c.From + origin, c.To + origin, c.Width));
        Corridors = corridors.AsReadOnly(); PathCodes = map.PathCodes.AsReadOnly();
    }

    internal ManualRouteSnapshot(ManualRouteSnapshot source, IEnumerable<ManualNodeDefinition> nodes, ulong? rewardSeed = null,
        bool titanicConductorPlaytest = false)
    {
        TitanicConductorPlaytest = source.TitanicConductorPlaytest || titanicConductorPlaytest;
        DefinitionId = source.DefinitionId; StartNode = source.StartNode; BossNode = source.BossNode;
        RewardSeed = rewardSeed ?? source.RewardSeed; Corridors = source.Corridors; PathCodes = source.PathCodes;
        foreach (var node in nodes) _nodes.Add(node.Id, node.Copy());
        foreach (var edge in source.Connections) _connections.Add(new ManualConnectionDefinition(edge.Id, edge.From, edge.To));
        foreach (var group in source.Groups) _groups.Add(new ManualExclusiveGroup(group.Id, group.DecisionNode, group.FirstBranch, group.SecondBranch));
        foreach (var path in source.Paths) _paths.Add((int[])path.Clone());
    }
}
