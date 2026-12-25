using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Solid pieces of a generated map, for any universe: floor, walls, covers, passages and gates. Colliders have the full height; the
/// plain meshes are low so the camera sees the floor. Without a material only the collider is made and somebody else draws the room.
/// </summary>
public static class RunMapGeometry
{
    public const float WallHeight = 4f, GateHeight = 6f, PlainWallHeight = 1f, PlainGateHeight = 2f, GateOffset = 1f, GateThickness = .6f;

    /// <summary>The floor under <paramref name="arena"/>, which stands at the room's centre. Whoever builds the map destroys the mesh.</summary>
    public static Mesh Floor(Transform arena, RoomShape shape, Material floor)
    {
        var ground = new GameObject("Walkable floor") { layer = LayerMask.NameToLayer("Ground") }; ground.transform.SetParent(arena, false);
        var mesh = shape.FloorMesh();
        if (floor) { ground.AddComponent<MeshFilter>().sharedMesh = mesh; ground.AddComponent<MeshRenderer>().sharedMaterial = floor; }
        ground.AddComponent<MeshCollider>().sharedMesh = mesh;
        return mesh;
    }

    public static void Walls(Transform arena, RoomShape shape, Vector3 centre, Material wall)
    {
        foreach (var stretch in shape.Walls)
        {
            Vector2 along = (stretch.B - stretch.A).normalized, a = stretch.A - along * stretch.ExtendA, b = stretch.B + along * stretch.ExtendB, mid = (a + b) * .5f + stretch.Outward * RoomShape.WallThickness * .5f;
            Upright(arena, "Room wall", centre + new Vector3(mid.x, 0f, mid.y), new Vector3(along.x, 0f, along.y), (b - a).magnitude, RoomShape.WallThickness, PlainWallHeight, WallHeight, wall);
        }
    }

    /// <summary>Floor and side walls between two doors.</summary>
    public static void Passage(Transform root, Vector3 from, Vector3 to, Material floor, Material wall)
    {
        const float width = RoomShape.DoorWidth, thickness = RoomShape.WallThickness;
        Vector3 direction = (to - from).normalized, side = Vector3.Cross(Vector3.up, direction), middle = (from + to) * .5f; float length = (to - from).magnitude;
        // The floor reaches a little into both rooms, so the navigation has no seam at the doors.
        var deck = Box(root, "Corridor floor", middle + Vector3.down * .25f, new Vector3(width, .5f, length + .5f), floor);
        deck.transform.rotation = Quaternion.LookRotation(direction); deck.layer = LayerMask.NameToLayer("Ground");
        foreach (int sign in new[] { -1, 1 })
            Upright(root, "Corridor wall", middle + side * sign * (width + thickness) * .5f, direction, length, thickness, PlainWallHeight, WallHeight, wall);
    }

    /// <summary>A barrier across the passage at <paramref name="foot"/>, which also cuts the navigation while it is active.</summary>
    public static GameObject Gate(Transform root, Vector3 foot, Vector3 across, Material wall)
    {
        var barrier = Upright(root, "Encounter gate", foot, across, RoomShape.DoorWidth, GateThickness, PlainGateHeight, GateHeight, wall);
        var obstacle = barrier.AddComponent<NavMeshObstacle>(); var box = barrier.GetComponent<BoxCollider>();
        obstacle.shape = NavMeshObstacleShape.Box; obstacle.center = box.center; obstacle.size = box.size; obstacle.carving = true; obstacle.carveOnlyStationary = false;
        return barrier;
    }

    /// <summary>A box standing on the floor, its x axis along <paramref name="along"/>, whose collider can be taller than its mesh.</summary>
    public static GameObject Upright(Transform root, string label, Vector3 foot, Vector3 along, float length, float thickness, float seen, float solid, Material material)
    {
        var go = Box(root, label, foot + Vector3.up * seen * .5f, new Vector3(length, seen, thickness), material);
        go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
        var box = go.GetComponent<BoxCollider>(); box.size = new Vector3(1f, solid / seen, 1f); box.center = Vector3.up * (solid / seen - 1f) * .5f;
        return go;
    }

    public static GameObject Box(Transform root, string label, Vector3 position, Vector3 size, Material material)
    {
        GameObject go;
        if (material) { go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = label; go.GetComponent<Renderer>().sharedMaterial = material; }
        else { go = new GameObject(label); go.AddComponent<BoxCollider>(); }
        go.transform.SetParent(root, false); go.transform.position = position; go.transform.localScale = size;
        return go;
    }
}
