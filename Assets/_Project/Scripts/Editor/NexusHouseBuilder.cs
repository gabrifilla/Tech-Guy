using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Etapa 5N · N1b (14/11/2026): the Nexus as "Dante's unfinished hub" — five rooms joined by short passages, each framed
/// by the camera on its own (<see cref="NexusRoomFraming"/>), with its title, floor tone and light. Replaces the single
/// island from N1 in the same NexusBlockout scene. Every gameplay station keeps its object (moved only); the NavMesh is
/// re-baked into the existing asset (same GUID). Gray-box: the painted 2.5D pass comes next.
/// Camera looks north (+z). Saguão in the middle; Pátio da Travessia (exit) to the north; Oficina da Ico to the west;
/// Laboratório do Desconhecido to the east; Quarto do Dante north of the Laboratório; two sealed doors for rooms the
/// rescued NPCs will open later.
/// </summary>
public static class NexusHouseBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/NexusBlockout.unity";
    private const string Menu = "Tech Guy/Nexus/Construir casa em salas (Etapa 5N · N1b)";
    public const float DoorWidth = 3f;

    public struct RoomSpec
    {
        public string Name, Title, Subtitle, Floor; public Vector3 Center; public Vector2 Size; public Color Accent;
        public RoomSpec(string name, string title, string subtitle, Vector3 center, Vector2 size, string floor, Color accent)
        { Name = name; Title = title; Subtitle = subtitle; Center = center; Size = size; Floor = floor; Accent = accent; }
    }

    public static readonly RoomSpec Saguao = new RoomSpec("Saguão de Reconexão", "Saguão de Reconexão", "onde toda tentativa recomeça",
        new Vector3(0f, 0f, 0f), new Vector2(22f, 16f), "Blue Steel", new Color(.55f, .8f, 1f));
    public static readonly RoomSpec Patio = new RoomSpec("Pátio da Travessia", "Pátio da Travessia", "a única saída",
        new Vector3(0f, 0f, 19f), new Vector2(18f, 14f), "Midnight Deck", new Color(.3f, .95f, 1f));
    public static readonly RoomSpec Oficina = new RoomSpec("Oficina da Ico", "Oficina da Ico", "armas, artefatos e opiniões demais",
        new Vector3(-22f, 0f, 0f), new Vector2(16f, 12f), "Midnight Deck", new Color(1f, .7f, .3f));
    public static readonly RoomSpec Laboratorio = new RoomSpec("Laboratório do Desconhecido", "Laboratório do Desconhecido", "um NPC que você nunca terminou",
        new Vector3(20f, 0f, 0f), new Vector2(14f, 12f), "Obsidian Alloy", new Color(.6f, .55f, 1f));
    public static readonly RoomSpec Quarto = new RoomSpec("Quarto do Dante", "Quarto do Dante", "a mesa onde tudo começou",
        new Vector3(20f, 0f, 14f), new Vector2(10f, 10f), "Blue Steel", new Color(1f, .45f, .7f));
    public static RoomSpec[] Rooms => new[] { Saguao, Patio, Oficina, Laboratorio, Quarto };

    public static readonly Vector3 Spawn = new Vector3(0f, .1f, -3f);
    public static readonly Vector3 PortalPosition = new Vector3(0f, 0f, 22.6f);
    public static readonly Vector3 DummyPosition = new Vector3(-5f, 0f, 16f);
    public static readonly Vector3 ArchivePosition = new Vector3(5.5f, 0f, -5f);
    public static readonly Vector3 TerminalPosition = new Vector3(24f, 0f, 1f);
    public static readonly Vector3 CabinetPosition = new Vector3(-17f, 0f, 4.4f);
    public const float PedestalX = -28.5f;
    public static readonly float[] PedestalZ = { -4f, 0f, 4f };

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
        _geometry = root.Find("Geometry - Revised footprint") ?? root.Find("Geometry - Island (5N)") ?? root.Find("Geometry - House (5N)");
        var stations = root.Find("Stations - Existing gameplay");
        if (!_geometry || !stations) throw new InvalidOperationException("Estrutura do NexusBlockout não reconhecida.");
        for (int i = _geometry.childCount - 1; i >= 0; i--) Object.DestroyImmediate(_geometry.GetChild(i).gameObject);
        _geometry.name = "Geometry - House (5N)";

        // Rooms: floor, walls with door gaps (tall on the north, low elsewhere so the camera sees in), light, title.
        var doors = new Dictionary<string, List<(char side, float offset, bool sealedDoor)>>
        {
            [Saguao.Name] = new List<(char, float, bool)> { ('N', 0f, false), ('W', 0f, false), ('E', 0f, false) },
            [Patio.Name] = new List<(char, float, bool)> { ('S', 0f, false), ('W', 0f, true) },
            [Oficina.Name] = new List<(char, float, bool)> { ('E', 0f, false), ('N', 0f, true) },
            [Laboratorio.Name] = new List<(char, float, bool)> { ('W', 0f, false), ('N', 0f, false) },
            [Quarto.Name] = new List<(char, float, bool)> { ('S', 0f, false) },
        };
        var rooms = new List<NexusRoom>();
        foreach (var spec in Rooms) rooms.Add(BuildRoom(spec, doors[spec.Name]));
        // Passages between rooms (floor only; the rooms' walls already frame the doorways).
        Passage("Saguão ↔ Pátio", new Vector3(0f, 0f, 10f), new Vector2(DoorWidth, 4f));
        Passage("Saguão ↔ Oficina", new Vector3(-12.5f, 0f, 0f), new Vector2(3f, DoorWidth));
        Passage("Saguão ↔ Laboratório", new Vector3(12f, 0f, 0f), new Vector2(2f, DoorWidth));
        Passage("Laboratório ↔ Quarto", new Vector3(20f, 0f, 7.5f), new Vector2(DoorWidth, 3f));

        // Room dressing (gray-box focal pieces).
        Box("Portal dais", PortalPosition + new Vector3(0f, .02f, -.3f), new Vector3(7f, .02f, 3.4f), "Signal Cyan", false);
        Box("Exit path", new Vector3(0f, .018f, 8f), new Vector3(.12f, .02f, 26f), "Signal Cyan", false);
        Box("Workshop bench", new Vector3(PedestalX, .4f, 0f), new Vector3(1.3f, .8f, 10f), "Obsidian Alloy", true);
        for (int i = 0; i < PedestalZ.Length; i++)
            Box("Weapon support " + i, new Vector3(PedestalX, .86f, PedestalZ[i]), new Vector3(1.1f, .08f, 1.2f), "Gauntlet Amber", false);
        Box("Lab console wall", new Vector3(26.6f, 1.1f, 1f), new Vector3(.3f, 2.2f, 5f), "Obsidian Alloy", true);
        Box("Dante's desk", new Vector3(20f, .45f, 17.2f), new Vector3(3.2f, .9f, 1.2f), "Obsidian Alloy", true);
        Box("Dante's monitor", new Vector3(20f, 1.35f, 17.5f), new Vector3(1.4f, .9f, .1f), "Signal Cyan", false);
        Box("Dante's chair", new Vector3(20f, .3f, 15.8f), new Vector3(.8f, .6f, .8f), "Blue Steel", true);
        for (int i = 0; i < 4; i++)
            Box("Training mark " + i, new Vector3(-5f, .025f, 14.2f + i * 1.2f), new Vector3(5f, .02f, .04f), "Glitch Magenta", false);

        // Stations move; their references, interactions and GUIDs stay.
        for (int i = 0; i < PedestalZ.Length; i++)
        {
            var pedestal = stations.Find("Pedestal " + i);
            if (pedestal) pedestal.position = new Vector3(PedestalX, pedestal.position.y, PedestalZ[i]);
        }
        Move(stations.Cast<Transform>().FirstOrDefault(t => t.name == "01 / INCURSAO"), PortalPosition, null);
        Move(stations.Find("05 - System archive"), ArchivePosition, null);
        Move(stations.Find("08 - Training dummy"), DummyPosition, null);
        Move(GameObject.Find("Terminal de Melhorias")?.transform, TerminalPosition, Quaternion.Euler(0f, 270f, 0f));
        Move(GameObject.Find("Armário de Artefatos")?.transform, CabinetPosition, Quaternion.identity);
        var player = Object.FindAnyObjectByType<PlayerActor>();
        player.transform.SetPositionAndRotation(Spawn, Quaternion.identity);

        // Camera frames the room the player is in.
        var cam = Object.FindAnyObjectByType<TechGuy.Cameras.TG_TopDown_Camera>();
        if (cam)
        {
            cam.transform.position = Spawn + new Vector3(0f, 9.9f, -10f); cam.transform.LookAt(Spawn);
            var framing = cam.GetComponent<NexusRoomFraming>() ?? cam.gameObject.AddComponent<NexusRoomFraming>();
            framing.Configure(player.transform, rooms.ToArray());
            EditorUtility.SetDirty(framing);
        }

        var existing = surface.navMeshData;
        surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Falha no bake do NavMesh.");
        if (existing && existing != surface.navMeshData)
        { EditorUtility.CopySerialized(surface.navMeshData, existing); surface.navMeshData = existing; EditorUtility.SetDirty(existing); }
        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        Debug.Log("NEXUS_HOUSE_BUILT: casa em 5 salas; estações movidas, NavMesh refeito no mesmo asset.");
    }

    private static NexusRoom BuildRoom(RoomSpec spec, List<(char side, float offset, bool sealedDoor)> doors)
    {
        var room = new GameObject("Sala - " + spec.Name).transform;
        room.SetParent(_geometry); room.position = spec.Center;
        var component = room.gameObject.AddComponent<NexusRoom>();
        component.Configure(spec.Title, spec.Subtitle, spec.Size, spec.Accent);
        float hx = spec.Size.x * .5f, hz = spec.Size.y * .5f;
        Box(spec.Name + " floor", spec.Center + new Vector3(0f, -.17f, 0f), new Vector3(spec.Size.x, .34f, spec.Size.y), spec.Floor, true, room);
        Box(spec.Name + " trim", spec.Center + new Vector3(0f, .012f, hz - .6f), new Vector3(spec.Size.x - 1f, .02f, .12f), "Gauntlet Amber", false, room);
        foreach (char side in new[] { 'N', 'S', 'W', 'E' })
        {
            bool horizontal = side == 'N' || side == 'S';
            float length = horizontal ? spec.Size.x : spec.Size.y;
            float height = side == 'N' ? 3f : side == 'S' ? .35f : 1.2f;
            Vector3 mid = spec.Center + (side == 'N' ? new Vector3(0f, 0f, hz + .2f) : side == 'S' ? new Vector3(0f, 0f, -hz - .2f) :
                side == 'W' ? new Vector3(-hx - .2f, 0f, 0f) : new Vector3(hx + .2f, 0f, 0f));
            var gaps = doors.Where(d => d.side == side).ToList();
            // Wall segments around each door gap.
            float start = -length * .5f;
            foreach (var gap in gaps.OrderBy(g => g.offset))
            {
                float a = gap.offset - DoorWidth * .5f, b = gap.offset + DoorWidth * .5f;
                Segment(room, spec.Name + " wall " + side, mid, horizontal, start, a, height);
                Vector3 doorCenter = mid + (horizontal ? Vector3.right : Vector3.forward) * gap.offset;
                DoorFrame(room, spec.Name + " door " + side, doorCenter, horizontal, Mathf.Max(height, 2.2f), spec.Accent, gap.sealedDoor);
                start = b;
            }
            Segment(room, spec.Name + " wall " + side, mid, horizontal, start, length * .5f, height);
        }
        var lightObject = new GameObject(spec.Name + " light"); lightObject.transform.SetParent(room);
        lightObject.transform.position = spec.Center + new Vector3(0f, 5f, 0f);
        var light = lightObject.AddComponent<Light>(); light.type = LightType.Point; light.color = spec.Accent;
        light.range = Mathf.Max(spec.Size.x, spec.Size.y) * .9f; light.intensity = 2.2f; light.shadows = LightShadows.None;
        return component;
    }

    private static void Segment(Transform parent, string name, Vector3 mid, bool horizontal, float from, float to, float height)
    {
        float length = to - from; if (length < .05f) return;
        Vector3 axis = horizontal ? Vector3.right : Vector3.forward;
        Vector3 center = mid + axis * ((from + to) * .5f) + Vector3.up * height * .5f;
        Box(name, center, horizontal ? new Vector3(length, height, .4f) : new Vector3(.4f, height, length), "Obsidian Alloy", true, parent);
    }

    private static void DoorFrame(Transform parent, string name, Vector3 center, bool horizontal, float height, Color accent, bool sealedDoor)
    {
        Vector3 axis = horizontal ? Vector3.right : Vector3.forward;
        foreach (int sign in new[] { -1, 1 })
            Box(name + " jamb", center + axis * (DoorWidth * .5f + .2f) * sign + Vector3.up * height * .5f, new Vector3(.4f, height, .4f), "Blue Steel", true, parent);
        Box(name + " lintel", center + Vector3.up * (height + .1f), horizontal ? new Vector3(DoorWidth + .8f, .2f, .4f) : new Vector3(.4f, .2f, DoorWidth + .8f),
            sealedDoor ? "Glitch Magenta" : "Signal Cyan", false, parent);
        if (sealedDoor)
            Box(name + " sealed (future room)", center + Vector3.up * 1.1f, horizontal ? new Vector3(DoorWidth, 2.2f, .2f) : new Vector3(.2f, 2.2f, DoorWidth),
                "Glitch Magenta", true, parent);
    }

    private static void Passage(string name, Vector3 center, Vector2 size) =>
        Box("Passagem " + name, center + new Vector3(0f, -.17f, 0f), new Vector3(size.x, .34f, size.y), "Blue Steel", true);

    private static void Move(Transform target, Vector3 position, Quaternion? rotation)
    {
        if (!target) { Debug.LogWarning("NexusHouseBuilder: estação não encontrada."); return; }
        if (rotation.HasValue) target.SetPositionAndRotation(position, rotation.Value); else target.position = position;
    }

    private static void Box(string name, Vector3 position, Vector3 size, string material, bool collider, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent ? parent : _geometry);
        go.transform.position = position; go.transform.localScale = size;
        var mat = Mat(material); if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        else { int ground = LayerMask.NameToLayer("Ground"); if (ground >= 0) go.layer = ground; go.isStatic = true; }
    }
}
