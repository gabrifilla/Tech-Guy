using System.Collections.Generic;
using UnityEngine;

/// <summary>Hands the run over to a noir map: from here on its rooms, passages and gates are this environment's.</summary>
public sealed partial class ManualStageEnvironment
{
    // How far past the door Dante is inside the room. The noir also closes a gate behind him, so it asks for more.
    private float _entryDepth = .55f;

    /// <summary>
    /// <paramref name="route"/> has the ids of the map moved up by <paramref name="firstId"/>. Call with the old rooms off
    /// (<see cref="SetActive"/>): they are destroyed here.
    /// </summary>
    public void Adopt(NoirRunStage stage, ManualRouteSnapshot route, int firstId)
    {
        Destroy(_geometryRoot); ReleaseGenerated();
        _geometryRoot = stage.Root.gameObject; _navigation = stage.Navigation; RoomArt = null; Corridors = route.Corridors; _entryDepth = 1f;
        _nodes = new List<ManualNodeBinding>(); _connections = new List<ManualConnectionBinding>(); _spatialLayouts.Clear(); _shapes.Clear();
        var bindings = new GameObject("Ligações da run").transform; bindings.SetParent(_geometryRoot.transform, false);
        foreach (var node in route.Nodes)
        {
            var arena = new GameObject(node.Label).transform; arena.SetParent(bindings, false); arena.position = node.Center;
            var entry = arena.gameObject.AddComponent<BoxCollider>(); entry.isTrigger = true; var bounds = node.Shape.Bounds;
            entry.center = new Vector3(bounds.center.x, 1.5f, bounds.center.y); entry.size = new Vector3(bounds.width, 5f, bounds.height);
            _shapes.Add(node.Id, node.Shape); _nodes.Add(new ManualNodeBinding(node.Id, arena, entry, arena));
        }
        foreach (var passage in stage.Passages)
        {
            // The door marker and the touch measure the collider, which is under the gate.
            var solid = passage.Exit.GetComponentInChildren<BoxCollider>(true).gameObject;
            solid.AddComponent<EncounterGates>().ConfigureAuthoredBarrier(passage.Exit, passage.Entrance);
            _connections.Add(new ManualConnectionBinding(passage.Edge.Id + firstId, solid, GeneratedAnchor(bindings, passage.Corridor.From), GeneratedAnchor(bindings, passage.Corridor.To)));
        }
        Physics.SyncTransforms();
    }
}
