using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Physical rooms of a generated map: one floor mesh per <see cref="RoomShape"/>, one turned box per stretch of wall. Colliders have the
/// full height; the plain meshes are low so the camera sees the floor. Room art should read <see cref="NodeShape"/> and
/// <see cref="Corridors"/>, not these objects.
/// </summary>
public sealed partial class ManualStageEnvironment
{
    private const float WallHeight = 4f, GateHeight = 6f, PlainWallHeight = 1f, PlainGateHeight = 2f, GateOffset = 1f;
    private readonly List<Mesh> _floorMeshes = new List<Mesh>();

    private void BuildShapeArena(Transform arena, ManualNodeDefinition node, Material floor, Material wall)
    {
        var shape = node.Shape; _shapes.Add(node.Id, shape);
        var ground = new GameObject("Walkable floor") { layer = LayerMask.NameToLayer("Ground") }; ground.transform.SetParent(arena, false);
        var mesh = shape.FloorMesh(); _floorMeshes.Add(mesh);
        ground.AddComponent<MeshFilter>().sharedMesh = mesh; ground.AddComponent<MeshRenderer>().sharedMaterial = floor; ground.AddComponent<MeshCollider>().sharedMesh = mesh;
        foreach (var stretch in shape.Walls)
        {
            Vector2 along = (stretch.B - stretch.A).normalized, a = stretch.A - along * stretch.ExtendA, b = stretch.B + along * stretch.ExtendB, mid = (a + b) * .5f + stretch.Outward * RoomShape.WallThickness * .5f;
            Upright(arena, "Room wall", node.Center + new Vector3(mid.x, 0f, mid.y), new Vector3(along.x, 0f, along.y), (b - a).magnitude, RoomShape.WallThickness, PlainWallHeight, WallHeight, wall);
        }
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
        const float width = RoomShape.DoorWidth, thickness = RoomShape.WallThickness;
        Vector3 direction = (to - from).normalized, side = Vector3.Cross(Vector3.up, direction), middle = (from + to) * .5f; float length = (to - from).magnitude;
        // The floor reaches a little into both rooms, so the navigation has no seam at the doors.
        var deck = GeneratedBox(root, "Corridor floor", middle + Vector3.down * .25f, new Vector3(width, .5f, length + .5f), floor);
        deck.transform.rotation = Quaternion.LookRotation(direction); deck.layer = LayerMask.NameToLayer("Ground");
        foreach (int sign in new[] { -1, 1 })
            Upright(root, "Corridor wall", middle + side * sign * (width + thickness) * .5f, direction, length, thickness, PlainWallHeight, WallHeight, wall);
        var barrier = Upright(root, "Encounter gate", from + direction * GateOffset, side, width, .6f, PlainGateHeight, GateHeight, wall);
        var obstacle = barrier.AddComponent<NavMeshObstacle>(); var box = barrier.GetComponent<BoxCollider>();
        obstacle.shape = NavMeshObstacleShape.Box; obstacle.center = box.center; obstacle.size = box.size; obstacle.carving = true; obstacle.carveOnlyStationary = false;
        barrier.AddComponent<EncounterGates>().ConfigureAuthoredBarrier(barrier); barrier.SetActive(false);
        _connections.Add(new ManualConnectionBinding(edgeId, barrier, GeneratedAnchor(root, from), GeneratedAnchor(root, to)));
    }

    /// <summary>A box standing on the floor, its x axis along <paramref name="along"/>, whose collider can be taller than its mesh.</summary>
    private static GameObject Upright(Transform root, string label, Vector3 foot, Vector3 along, float length, float thickness, float seen, float solid, Material material)
    {
        var go = GeneratedBox(root, label, foot + Vector3.up * seen * .5f, new Vector3(length, seen, thickness), material);
        go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
        var box = go.GetComponent<BoxCollider>(); box.size = new Vector3(1f, solid / seen, 1f); box.center = Vector3.up * (solid / seen - 1f) * .5f;
        return go;
    }

    private void ReleaseGenerated()
    {
        if (_generatedNavigation) Destroy(_generatedNavigation); _generatedNavigation = null;
        foreach (var mesh in _floorMeshes) if (mesh) Destroy(mesh);
        _floorMeshes.Clear();
    }
}
