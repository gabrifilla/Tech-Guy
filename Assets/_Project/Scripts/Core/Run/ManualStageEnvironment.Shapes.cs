using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// Physical rooms of a generated map: one floor mesh per <see cref="RoomShape"/>, one turned box per stretch of wall. Colliders have the
/// full height; the plain meshes are low so the camera sees the floor. Room art should read <see cref="NodeShape"/> and
/// <see cref="Corridors"/>, not these objects.
/// </summary>
public sealed partial class ManualStageEnvironment
{
    private readonly List<Mesh> _floorMeshes = new List<Mesh>();

    private void BuildShapeArena(Transform arena, ManualNodeDefinition node, Material floor, Material wall)
    {
        var shape = node.Shape; _shapes.Add(node.Id, shape);
        _floorMeshes.Add(RunMapGeometry.Floor(arena, shape, floor));
        RunMapGeometry.Walls(arena, shape, node.Center, wall);
        for (int i = 0; i < shape.Covers.Count; i++)
        {
            var cover = shape.Covers[i];
            var box = GeneratedBox(arena, "Cobertura deslocada " + i, node.Center + new Vector3(cover.Center.x, 1.1f, cover.Center.y), new Vector3(cover.Size.x, 2.2f, cover.Size.y), wall);
            box.transform.rotation = Quaternion.Euler(0f, cover.Yaw, 0f);
            var modifier = box.AddComponent<NavMeshModifier>(); modifier.overrideArea = true; modifier.area = 1;
        }
        var entry = new GameObject("Entry volume").AddComponent<BoxCollider>(); entry.transform.SetParent(arena, false); entry.isTrigger = true;
        entry.center = new Vector3(shape.Bounds.center.x, 1.5f, shape.Bounds.center.y); entry.size = new Vector3(shape.Bounds.width, 5f, shape.Bounds.height);
        var reward = new GameObject("Reward anchor").transform; reward.SetParent(arena, false);
        _nodes.Add(new ManualNodeBinding(node.Id, arena, entry, reward));
    }

    private void BuildShapeCorridor(Transform root, int edgeId, Vector3 from, Vector3 to, Material floor, Material wall)
    {
        Vector3 direction = (to - from).normalized, side = Vector3.Cross(Vector3.up, direction);
        RunMapGeometry.Passage(root, from, to, floor, wall);
        var barrier = RunMapGeometry.Gate(root, from + direction * RunMapGeometry.GateOffset, side, wall);
        barrier.AddComponent<EncounterGates>().ConfigureAuthoredBarrier(barrier); barrier.SetActive(false);
        _connections.Add(new ManualConnectionBinding(edgeId, barrier, GeneratedAnchor(root, from), GeneratedAnchor(root, to)));
    }

    private void ReleaseGenerated()
    {
        if (_generatedNavigation) Destroy(_generatedNavigation); _generatedNavigation = null;
        foreach (var mesh in _floorMeshes) if (mesh) Destroy(mesh);
        _floorMeshes.Clear();
    }
}
