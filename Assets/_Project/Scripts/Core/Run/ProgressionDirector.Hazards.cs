using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scenery hazards (<see cref="RoomHazardPlan"/>): built with the room art, switched on only during the fight of the
/// current room. Without a room style there are none.
/// </summary>
public sealed partial class ProgressionDirector
{
    private readonly Dictionary<int, List<IRoomHazard>> _roomHazards = new Dictionary<int, List<IRoomHazard>>();
    private int _poweredHazardNode = -1;

    /// <summary>Hazards standing in <paramref name="nodeId"/>, or null.</summary>
    public IReadOnlyList<IRoomHazard> RoomHazards(int nodeId) => _roomHazards.TryGetValue(nodeId, out var hazards) ? hazards : null;

    private void BuildRoomHazards(ManualRouteSnapshot route)
    {
        _roomHazards.Clear(); _poweredHazardNode = -1;
        var art = _manualEnvironment.RoomArt;
        if (!art) return; // the pieces come from the room style, even while its art cannot dress these rooms
        ulong seed = route.RewardSeed ?? 0UL;
        var plan = RoomHazardPlan.Plan(route, node => _firstSectorContent && _firstSectorContent.HasCover(seed, node));
        var kit = art.CreateKit(unchecked((int)seed));
        foreach (var pair in plan)
        {
            var root = art.RoomRoot(pair.Key) ?? _manualEnvironment.Node(pair.Key).Arena; Vector3 centre = route.Node(pair.Key).Center;
            if (!root) continue;
            var built = new List<IRoomHazard>();
            foreach (var hazard in pair.Value)
                built.Add(hazard.Kind == RoomHazardKind.Strip
                    ? kit.ElectricStrip(root, centre + hazard.Point, hazard.Yaw, hazard.Length, hazard.Offset, RoomHazardPlan.StripWidth)
                    : (IRoomHazard)kit.Capacitor(root, centre + hazard.Point, RoomHazardPlan.CapacitorRadius));
            foreach (var hazard in built) hazard.SetPowered(false);
            _roomHazards.Add(pair.Key, built);
        }
    }

    /// <summary>On while the current room still has a fight; off from the last enemy's death, and in every other room.</summary>
    private void UpdateHazardPower()
    {
        int live = ManualSession != null && !ManualSession.IsClosed && ManualSession.Phase == RunPhase.Encounter && !_manualCompletionCandidate
            ? ManualSession.CurrentNode : -1;
        if (live == _poweredHazardNode) return;
        PowerHazards(_poweredHazardNode, false); PowerHazards(live, true);
        _poweredHazardNode = live;
    }

    private void PowerHazards(int nodeId, bool powered)
    {
        if (_roomHazards.TryGetValue(nodeId, out var hazards))
            foreach (var hazard in hazards) if (hazard as Object) hazard.SetPowered(powered);
    }
}
