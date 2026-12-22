using System;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

/// <summary>
/// Etapa 5N · N1 (14/11/2026): rebuilds the NexusBlockout floor as one compact island for the fixed camera (gray-box).
/// Keeps every existing station (pedestals, portal, archive, dummy, terminal, cabinet, player, camera, UI) and only moves
/// them; replaces the old platforms and signs. Re-bakes the NavMesh into the existing asset so its GUID is kept.
/// Layout (camera looks north, +z): plaza in the middle (arrival + results), portal to the north, Ico's workshop to the
/// west, the Desconhecido's corner to the east, training to the south-west, corrupted slots for future rescued NPCs to
/// the south-east. Tall things stay in the north half; the south edge is open to the camera.
/// </summary>
public static class NexusIslandBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/NexusBlockout.unity";
    private const string Menu = "Tech Guy/Nexus/Construir ilha (Etapa 5N · N1)";
    public const float HalfWidth = 15f, HalfDepth = 9f;
    public static readonly Vector3 Spawn = new Vector3(0f, .1f, -4.5f);
    public static readonly Vector3 PortalPosition = new Vector3(0f, 0f, 6.6f);
    public static readonly Vector3 ArchivePosition = new Vector3(3.6f, 0f, -6.2f);
    public static readonly Vector3 TerminalPosition = new Vector3(11.5f, 0f, 3f);
    public static readonly Vector3 CabinetPosition = new Vector3(-8.5f, 0f, 6.6f);
    public static readonly Vector3 DummyPosition = new Vector3(-9.5f, 0f, -5.8f);
    public static readonly float[] PedestalZ = { -4.4f, -.4f, 3.6f };

    private static Transform _geometry;
    private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/NexusLobby/Materials/" + name + ".mat");

    [MenuItem(Menu)]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Saia do Play Mode primeiro.");
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty && active.path != ScenePath) throw new InvalidOperationException("Salve a cena aberta antes.");
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var root = scene.GetRootGameObjects().Single(o => o.GetComponent<NavMeshSurface>()).transform;
        var surface = root.GetComponent<NavMeshSurface>();
        _geometry = root.Find("Geometry - Revised footprint") ?? root.Find("Geometry - Island (5N)");
        var stations = root.Find("Stations - Existing gameplay");
        if (!_geometry || !stations) throw new InvalidOperationException("Estrutura do NexusBlockout não reconhecida.");

        // 1. Old platforms, workbench and signs go; the stations stay.
        for (int i = _geometry.childCount - 1; i >= 0; i--) Object.DestroyImmediate(_geometry.GetChild(i).gameObject);
        _geometry.name = "Geometry - Island (5N)";

        // 2. One island. Walls only north and on the sides; the south edge (camera side) gets a low lip.
        Box("Island floor", new Vector3(0f, -.17f, 0f), new Vector3(HalfWidth * 2f, .34f, HalfDepth * 2f), "Midnight Deck", true);
        Box("North wall", new Vector3(0f, 1.5f, HalfDepth + .2f), new Vector3(HalfWidth * 2f + .8f, 3f, .4f), "Obsidian Alloy", true);
        Box("West wall", new Vector3(-HalfWidth - .2f, .6f, 0f), new Vector3(.4f, 1.2f, HalfDepth * 2f), "Obsidian Alloy", true);
        Box("East wall", new Vector3(HalfWidth + .2f, .6f, 0f), new Vector3(.4f, 1.2f, HalfDepth * 2f), "Obsidian Alloy", true);
        Box("South lip", new Vector3(0f, .15f, -HalfDepth - .15f), new Vector3(HalfWidth * 2f, .3f, .3f), "Blue Steel", true);
        // Zones read by floor and shape, not by signs.
        Box("Plaza ring", new Vector3(0f, .015f, -3.5f), new Vector3(8f, .02f, 7f), "Blue Steel", false);
        Box("Portal dais", new Vector3(PortalPosition.x, .02f, PortalPosition.z - .3f), new Vector3(7f, .02f, 3.4f), "Signal Cyan", false);
        Box("Portal path", new Vector3(0f, .018f, 1.6f), new Vector3(.12f, .02f, 7f), "Signal Cyan", false);
        Box("Workshop floor", new Vector3(-11.5f, .015f, 0f), new Vector3(7f, .02f, 11f), "Blue Steel", false);
        Box("Workshop bench", new Vector3(-14.1f, .4f, -.4f), new Vector3(1.2f, .8f, 10f), "Obsidian Alloy", true);
        for (int i = 0; i < PedestalZ.Length; i++)
            Box("Weapon support " + i, new Vector3(-13.5f, .86f, PedestalZ[i]), new Vector3(1.1f, .08f, 1.2f), "Gauntlet Amber", false);
        Box("Unknown corner floor", new Vector3(11.5f, .015f, 2f), new Vector3(7f, .02f, 7f), "Blue Steel", false);
        Box("Unknown corner backdrop", new Vector3(13.6f, 1.1f, 3f), new Vector3(.3f, 2.2f, 4.5f), "Obsidian Alloy", true);
        Box("Training floor", new Vector3(-10f, .015f, -5.8f), new Vector3(8f, .02f, 5.5f), "Midnight Deck", false);
        for (int i = 0; i < 4; i++)
            Box("Training range mark " + i, new Vector3(-10f, .025f, -7.6f + i * 1.2f), new Vector3(6f, .02f, .04f), "Glitch Magenta", false);
        // Corrupted slots: where rescued NPCs will settle (visual only, walkable).
        Vector3[] slots = { new Vector3(8.5f, 0f, -6.5f), new Vector3(11.5f, 0f, -6.5f), new Vector3(12.8f, 0f, -3.2f) };
        for (int i = 0; i < slots.Length; i++)
        {
            Box("Corrupted slot " + i, slots[i] + Vector3.up * .02f, new Vector3(2.2f, .02f, 2.2f), "Glitch Magenta", false);
            Box("Corrupted shard " + i + "a", slots[i] + new Vector3(-.5f, .5f, .3f), new Vector3(.3f, .3f, .3f), "Glitch Magenta", false);
            Box("Corrupted shard " + i + "b", slots[i] + new Vector3(.6f, .9f, -.4f), new Vector3(.2f, .2f, .2f), "Signal Cyan", false);
        }

        // 3. Stations move; their references, interactions and GUIDs stay.
        for (int i = 0; i < PedestalZ.Length; i++)
        {
            var pedestal = stations.Find("Pedestal " + i);
            if (pedestal) pedestal.position = new Vector3(pedestal.position.x, pedestal.position.y, PedestalZ[i]);
        }
        // Transform.Find reads "/" as a path separator: look the portal up by its exact name.
        Move(stations.Cast<Transform>().FirstOrDefault(t => t.name == "01 / INCURSAO"), PortalPosition, null);
        Move(stations.Find("05 - System archive"), ArchivePosition, null);
        Move(stations.Find("08 - Training dummy"), DummyPosition, null);
        Move(GameObject.Find("Terminal de Melhorias")?.transform, TerminalPosition, Quaternion.Euler(0f, 270f, 0f));
        Move(GameObject.Find("Armário de Artefatos")?.transform, CabinetPosition, Quaternion.identity);
        var player = Object.FindFirstObjectByType<PlayerActor>();
        player.transform.SetPositionAndRotation(Spawn, Quaternion.identity);
        var cam = Object.FindFirstObjectByType<TechGuy.Cameras.TG_TopDown_Camera>();
        if (cam) { cam.transform.position = Spawn + new Vector3(0f, 9.9f, -10f); cam.transform.LookAt(Spawn); }

        // 4. Bake into the existing NavMesh asset (same GUID).
        var existing = surface.navMeshData;
        surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Falha no bake do NavMesh.");
        if (existing && existing != surface.navMeshData)
        {
            EditorUtility.CopySerialized(surface.navMeshData, existing);
            surface.navMeshData = existing;
            EditorUtility.SetDirty(existing);
        }
        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        Debug.Log("NEXUS_ISLAND_BUILT: ilha 5N (N1) montada; estações movidas, NavMesh refeito no mesmo asset.");
    }

    private static void Move(Transform target, Vector3 position, Quaternion? rotation)
    {
        if (!target) { Debug.LogWarning("NexusIslandBuilder: estação não encontrada."); return; }
        if (rotation.HasValue) target.SetPositionAndRotation(position, rotation.Value); else target.position = position;
    }

    private static void Box(string name, Vector3 position, Vector3 size, string material, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(_geometry);
        go.transform.position = position; go.transform.localScale = size;
        var mat = Mat(material); if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        else { int ground = LayerMask.NameToLayer("Ground"); if (ground >= 0) go.layer = ground; go.isStatic = true; }
    }
}
