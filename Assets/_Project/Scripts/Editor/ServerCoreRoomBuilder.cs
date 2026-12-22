using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the visual reference room of Universe 1, "Núcleo do Servidor" (21/12/2026), in its own review scene: a cracked
/// data core over the void, toppled racks and a floor that breaks into blocks. It is a proposal for approval and is not
/// part of any run. Rebuilding replaces the scene content; player and camera are copies from FirstSector.
/// </summary>
public static class ServerCoreRoomBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/ServerCoreRoom.unity";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string Art = "Assets/_Project/Art/ServerCore";
    private const string Archetypes = "Assets/_Project/Prefabs/EnemyArchetypes";
    private static readonly string[] Packs = { RoomPackPlan.Matilha, RoomPackPlan.Mira, RoomPackPlan.Fornalha, RoomPackPlan.Fortaleza };

    // Walkable footprint (x0, z0, x1, z1): main deck, narrower south part and the bridge the player arrives on.
    private static readonly Vector4[] Deck = { new Vector4(-14, -6, 14, 10), new Vector4(-10, -12, 10, -6), new Vector4(-2, -20, 2, -12) };
    private static readonly Vector3 CorePoint = new Vector3(0, 0, 6);

    private static ServerCoreKit _kit;
    private static Mesh _meshes;

    [MenuItem("Tech Guy/Protótipo/Sala de referência/Abrir Núcleo do Servidor")]
    public static void Open()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    [MenuItem("Tech Guy/Protótipo/Sala de referência/Reconstruir Núcleo do Servidor")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Art); AssetDatabase.Refresh();
        _meshes = null;

        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.MoveGameObjectToScene(player, scene); SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);
        SetUpPlayer(player, camera);

        var m = CreatePalette(); _kit = new ServerCoreKit(m, new System.Random(2112), false, SaveMesh);
        var room = new GameObject("Núcleo do Servidor").transform;
        BuildFloor(m); BuildVoid(m); BuildRacks(room, m); BuildCorruption(m); BuildCables(m);
        ServerCoreLandmarks.Core(_kit, room, CorePoint, false, true);
        var scenery = new GameObject("Cenário").transform; scenery.SetParent(room, false); _kit.Flush(scenery);
        BuildColliders(room);
        BuildStrips(room);
        BakeNavigation(room, player.transform.position);
        BuildLight(room, camera);
        BuildEncounter(room, player.GetComponent<PlayerActor>());
        new GameObject("Revelação da sala").AddComponent<RoomRevealCamera>()
            .Configure(camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>(), player.transform, CorePoint + Vector3.back * 2.5f);

        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("SERVER_CORE_ROOM_BUILT: " + ScenePath);
    }

    private static void SetUpPlayer(GameObject player, Camera camera)
    {
        player.name = "Player - Dante"; player.SetActive(true);
        player.transform.SetPositionAndRotation(new Vector3(0, .1f, -17), Quaternion.identity);
        var actor = player.GetComponent<PlayerActor>(); actor.healthBar = actor.manaBar = null;
        camera.name = "Reference Camera";
        camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>().m_Target = player.transform;
        camera.transform.position = player.transform.position + new Vector3(0, 16, -16); camera.transform.LookAt(player.transform);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = VoidColor; camera.farClipPlane = 160;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var controls = new SerializedObject(player.GetComponent<CharControlScript>());
        controls.FindProperty("mainCamera").objectReferenceValue = camera;
        controls.FindProperty("_directKeyboardMovement").boolValue = true;
        controls.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- the room
    private static readonly Color VoidColor = new Color(.008f, .022f, .042f);

    /// <summary>Creates or refreshes the shared materials (also used by the run's rooms through <see cref="ServerCoreStyle"/>).</summary>
    private static ServerCorePalette CreatePalette() => new ServerCorePalette
    {
        FloorA = Toon("Piso A", new Color(.17f, .235f, .3f)),
        FloorB = Toon("Piso B", new Color(.135f, .19f, .25f)),
        FloorC = Toon("Piso C", new Color(.215f, .29f, .36f)),
        FloorFight = Toon("Piso de luta", new Color(.262f, .35f, .43f)),
        Slab = Toon("Laje", new Color(.07f, .105f, .145f)),
        Rack = Toon("Rack", new Color(.09f, .135f, .19f), outline: .03f),
        Blade = Toon("Lâmina", new Color(.2f, .29f, .38f)),
        Trim = Toon("Friso", new Color(.42f, .56f, .64f)),
        Cable = Toon("Cabo", new Color(.045f, .065f, .09f), outline: .015f),
        Tower = Toon("Torre do vazio", new Color(.04f, .075f, .115f)),
        Cyan = Toon("Sinal ciano", new Color(.1f, .5f, .6f), new Color(.1f, 1.35f, 1.8f)),
        CyanDim = Toon("Trilha ciano", new Color(.07f, .3f, .38f), new Color(.02f, .3f, .42f)),
        Magenta = Toon("Corrupção", new Color(.55f, .05f, .4f), new Color(1.5f, .06f, .95f)),
        MagentaDark = Toon("Corrupção escura", new Color(.2f, .03f, .19f), new Color(.12f, 0f, .1f), .02f),
        Core = Toon("Núcleo", new Color(.2f, .66f, .84f), new Color(.01f, .2f, .32f), .035f),
        CoreInner = Toon("Núcleo interno", Color.white, new Color(1.3f, 3f, 3.4f)),
        Strip = Toon("Faixa elétrica", new Color(.1f, .15f, .19f), new Color(0f, .05f, .07f)),
        Arc = Unlit("Arco elétrico", new Color(1.6f, 2.8f, 3.2f)),
        Barrier = Toon("Barreira de energia", new Color(.05f, .3f, .4f), new Color(.02f, .34f, .5f), opacity: .45f)
    };

    private static bool Walkable(float x, float z) => Deck.Any(r => x > r.x && x < r.z && z > r.y && z < r.w);

    /// <summary>Metres from a walkable point to the nearest edge of the footprint, sampled on the tile grid.</summary>
    private static int EdgeDistance(float x, float z)
    {
        for (int d = 1; d < 4; d++)
            for (int i = -d; i <= d; i++)
                if (!Walkable(x + i * 2, z + d * 2) || !Walkable(x + i * 2, z - d * 2) || !Walkable(x + d * 2, z + i * 2) || !Walkable(x - d * 2, z + i * 2)) return d;
        return 4;
    }

    private static void BuildFloor(ServerCorePalette m)
    {
        for (int x = -19; x <= 19; x += 2)
            for (int z = -25; z <= 17; z += 2)
            {
                var centre = new Vector3(x, 0, z);
                if (Walkable(x, z))
                {
                    // Quiet in the middle, more variation near the edges.
                    int edge = EdgeDistance(x, z);
                    var tile = Chance(edge > 2 ? .12f : .4f) ? (Chance(.5f) ? m.FloorC : m.FloorB) : m.FloorA;
                    Box(tile, centre + Vector3.down * .2f, new Vector3(1.94f, .4f, 1.94f), .05f);
                    Box(m.Slab, centre + Vector3.down * .85f, new Vector3(edge == 1 ? 1.7f : 2f, 1f, edge == 1 ? 1.7f : 2f), .05f);
                    if (edge == 1 && Chance(.6f)) Box(m.Slab, centre + new Vector3(Range(-.4f, .4f), Range(-2.4f, -1.6f), Range(-.4f, .4f)), Vector3.one * Range(.5f, 1.1f), .05f);
                    if (edge <= 2 && Chance(.3f)) // bolted service plate
                    {
                        Box(m.FloorB, centre + new Vector3(0, .012f, 0), new Vector3(1.2f, .03f, 1.2f), .012f);
                        for (int i = -2; i <= 2; i++) Box(m.Slab, centre + new Vector3(0, .03f, i * .2f), new Vector3(.9f, .012f, .07f), .004f);
                    }
                    continue;
                }
                // The deck keeps going as loose blocks that shrink, sink and scatter with distance.
                float distance = DistanceToDeck(x, z);
                if (distance > 7f || !Chance(1.02f - distance * .15f)) continue;
                int pieces = distance < 2f ? 2 : 1;
                for (int i = 0; i < pieces; i++)
                {
                    float size = Mathf.Lerp(1.25f, .3f, distance / 7f) * Range(.6f, 1.1f);
                    var point = centre + new Vector3(Range(-.6f, .6f), -.55f - distance * Range(.15f, .6f), Range(-.6f, .6f));
                    var turn = Quaternion.Euler(Range(-9, 9) * distance, Range(-8, 8) * distance, Range(-9, 9) * distance);
                    Box(Chance(.5f) ? m.FloorB : m.Slab, point, new Vector3(size, size * .6f, size), .05f, turn);
                    if (Chance(.16f)) Box(m.CyanDim, point + turn * Vector3.up * size * .31f, new Vector3(size * .55f, .03f, .06f), .01f, turn);
                }
            }

        // Edge light: broken line that draws the safe limit of the floor.
        foreach (var (a, b) in Outline())
        {
            float length = Vector3.Distance(a, b); Vector3 along = (b - a) / length;
            for (float t = .3f; t < length - .3f; t += 1f)
                if (Chance(.82f)) Box(m.CyanDim, a + along * (t + .4f) + Vector3.up * .015f, Mathf.Abs(along.x) > .5f ? new Vector3(.8f, .03f, .09f) : new Vector3(.09f, .03f, .8f), .01f);
        }

        // Circuit traces lead the eye from the bridge to the core and leave the combat floor quiet.
        foreach (float x in new[] { -.55f, .55f })
        {
            Box(m.CyanDim, new Vector3(x, .012f, -13.2f), new Vector3(.08f, .025f, 13f), .008f);
            Box(m.CyanDim, new Vector3(x * 1.9f, .012f, -6.7f), new Vector3(Mathf.Abs(x) * 1.9f + .04f, .025f, .08f), .008f);
        }
        Ring(m.CyanDim, CorePoint + Vector3.up * .014f, 4.3f, 48, .1f, .55f);
        Ring(m.Trim, CorePoint + Vector3.up * .03f, 3f, 40, .28f, 1f);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f + 22.5f;
            var direction = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            Box(m.CyanDim, CorePoint + direction * 3.65f + Vector3.up * .014f, new Vector3(.09f, .025f, 1f), .008f, Quaternion.Euler(0, angle, 0));
        }
    }

    private static void BuildVoid(ServerCorePalette m)
    {
        // Data towers far below: scale and depth without competing with the fight.
        for (int i = 0; i < 90; i++)
        {
            var point = new Vector3(Range(-46, 46), 0, Range(-30, 52));
            if (DistanceToDeck(point.x, point.z) < 2.5f && Chance(.7f)) continue;
            float top = Range(-26, -9), width = Range(2.2f, 5f);
            Box(m.Tower, new Vector3(point.x, top - 14, point.z), new Vector3(width, 28, width), .12f);
            int lights = _kit.Next(2, 6);
            for (int j = 0; j < lights; j++)
                Box(Chance(.9f) ? m.CyanDim : m.MagentaDark, new Vector3(point.x + Range(-.35f, .35f) * width, top + .02f, point.z + Range(-.35f, .35f) * width), new Vector3(Range(.2f, .9f), .06f, .14f), .01f);
            for (int j = 0; j < 4; j++)
                Box(m.CyanDim, new Vector3(point.x + Range(-.3f, .3f) * width, top - Range(1, 9), point.z - width * .5f), new Vector3(.12f, Range(.4f, 1.6f), .08f), .01f);
        }
    }

    private static readonly List<(Vector3 centre, Vector3 size, Quaternion turn)> Solids = new List<(Vector3, Vector3, Quaternion)>();

    private static void BuildRacks(Transform room, ServerCorePalette m)
    {
        Solids.Clear();
        // Back wall: the server hall, broken in the middle so the core stands against the void.
        for (int i = 0; i < 12; i++)
        {
            float x = -13.2f + i * 2.4f;
            if (Mathf.Abs(x) < 3.2f) continue;
            float height = 4.4f + (i % 3) * .55f + Range(-.2f, .2f);
            Rack(new Vector3(x, 0, 9.2f), Quaternion.Euler(0, Range(-2, 2), 0), height, x > 7 ? .5f : .03f);
        }
        // Sides: shorter and with gaps, so the frame stays open.
        foreach (float z in new[] { 6.4f, 3.9f, -1.2f }) Rack(new Vector3(-13.2f, 0, z), Quaternion.Euler(0, -90, 0), 3.4f + Range(-.3f, .5f), .02f);
        foreach (float z in new[] { 6.4f, 1.4f, -1.1f }) Rack(new Vector3(13.2f, 0, z), Quaternion.Euler(0, 90, 0), 3.4f + Range(-.3f, .5f), z > 5 ? .6f : .1f);
        // Toppled racks are the cover of the fight.
        Rack(new Vector3(-7.6f, .72f, 1.6f), Quaternion.Euler(90, 24, 0), 4.4f, .03f);
        Rack(new Vector3(7.8f, .72f, -1.2f), Quaternion.Euler(90, -38, 0), 4.4f, .22f);
        Debris(m, new Vector3(-6.2f, 0, 3.6f), 9, 1.7f); Debris(m, new Vector3(9.6f, 0, .8f), 9, 1.6f);
        Debris(m, new Vector3(-11.6f, 0, 1.4f), 7, 1.2f); Debris(m, new Vector3(8.6f, 0, -8.6f), 6, 1.1f);
    }

    private static void Rack(Vector3 foot, Quaternion turn, float height, float corrupted) => Solids.Add(_kit.Rack(foot, turn, height, corrupted));

    private static void Debris(ServerCorePalette m, Vector3 around, int count, float spread)
    {
        for (int i = 0; i < count; i++)
        {
            var offset = new Vector3(Range(-spread, spread), 0, Range(-spread, spread)); float size = Range(.12f, .42f);
            var point = around + offset; if (!Walkable(point.x, point.z)) continue;
            Box(Chance(.5f) ? m.Blade : m.Rack, point + Vector3.up * size * .35f, new Vector3(size * Range(.8f, 1.8f), size * .7f, size), .03f, Quaternion.Euler(Range(-14, 14), Range(0, 360), Range(-14, 14)));
        }
    }

    private static void BuildCorruption(ServerCorePalette m)
    {
        // Magenta only here: one infected corner, plus the crack in the core and a few blades.
        var origin = new Vector3(12.2f, 0, 8.2f);
        for (int i = 0; i < 46; i++)
        {
            float reach = Mathf.Pow(Range(0, 1), 1.6f) * 5f, angle = Range(170, 285) * Mathf.Deg2Rad;
            var point = origin + new Vector3(Mathf.Cos(angle) * reach, 0, Mathf.Sin(angle) * reach);
            if (Vector3.Distance(point, CorePoint) < 5f) continue;
            float size = Mathf.Lerp(1.1f, .22f, reach / 5f) * Range(.6f, 1.15f);
            float height = size * Mathf.Lerp(1.7f, .4f, reach / 5f);
            if (reach > 2.6f) height = .06f; // flat pixels on the floor where people walk
            Box(Chance(reach > 2.6f ? .3f : .22f) ? m.Magenta : m.MagentaDark, new Vector3(Snap(point.x, .25f), height * .5f, Snap(point.z, .25f)), new Vector3(size, height, size), .02f);
        }
        for (int i = 0; i < 14; i++) // pixels lifting off the infected racks
            Box(Chance(.5f) ? m.Magenta : m.MagentaDark, new Vector3(Range(8.5f, 13.5f), Range(4.4f, 7.2f), Range(8.6f, 9.8f)), Vector3.one * Range(.12f, .42f), .02f);
    }

    private static void BuildCables(ServerCorePalette m)
    {
        Vector3 c = CorePoint;
        Tube(m.Cable, .13f, c + new Vector3(-1.6f, .1f, .6f), c + new Vector3(-4, .1f, 2.2f), new Vector3(-6.8f, .1f, 6.4f), new Vector3(-8.4f, .3f, 8.6f));
        Tube(m.Cable, .1f, c + new Vector3(-1.7f, .08f, .1f), c + new Vector3(-4.4f, .08f, .8f), new Vector3(-9.4f, .08f, 5.6f), new Vector3(-12.6f, .3f, 6.2f));
        Tube(m.Cable, .13f, c + new Vector3(1.6f, .1f, .7f), c + new Vector3(3.6f, .1f, 2.4f), new Vector3(5.4f, .1f, 7.2f), new Vector3(6f, .4f, 8.6f));
        Tube(m.Cable, .1f, c + new Vector3(-1.4f, .08f, -.6f), c + new Vector3(-3.6f, .08f, -1.4f), new Vector3(-6f, .08f, 3.2f), new Vector3(-6.6f, .5f, 2.4f));
        // Hanging cables tie the core to the back wall.
        foreach (var (x, y) in new[] { (-9.2f, 4.9f), (-4.4f, 5.4f), (4.6f, 5.2f), (8.2f, 4.8f) })
        {
            Vector3 a = c + new Vector3(Mathf.Sign(x) * .7f, 5.7f, .3f), b = new Vector3(x, y, 9.1f);
            Tube(m.Cable, .07f, a, Vector3.Lerp(a, b, .35f) + Vector3.down * .9f, Vector3.Lerp(a, b, .7f) + Vector3.down * .8f, b);
        }
        // Torn ends over the broken edge.
        Tube(m.Cable, .1f, new Vector3(-9.2f, .1f, -9.4f), new Vector3(-10.4f, .1f, -9.8f), new Vector3(-11.2f, -1.2f, -10.2f), new Vector3(-11.4f, -3.2f, -10.4f));
        Tube(m.Cable, .1f, new Vector3(12.6f, .1f, -4.4f), new Vector3(14f, .1f, -4.8f), new Vector3(14.9f, -1f, -5.2f), new Vector3(15f, -3f, -5.4f));
    }

    private static void BuildColliders(Transform room)
    {
        var root = new GameObject("Colisão").transform; root.SetParent(room, false);
        foreach (var r in Deck)
            Solid(root, "Piso", new Vector3((r.x + r.z) * .5f, -.5f, (r.y + r.w) * .5f), new Vector3(r.z - r.x, 1f, r.w - r.y), Quaternion.identity);
        foreach (var (centre, size, turn) in Solids) Solid(root, "Rack", centre, size, turn);
        var core = new GameObject("Base do núcleo") { layer = LayerMask.NameToLayer("Ground") }; core.transform.SetParent(root, false); core.transform.position = CorePoint + Vector3.up * 2;
        var capsule = core.AddComponent<CapsuleCollider>(); capsule.radius = 2.05f; capsule.height = 8f;
        // Invisible rail: a dash or knockback never crosses into the void.
        foreach (var (a, b) in Outline())
        {
            var along = b - a; bool horizontal = Mathf.Abs(along.x) > .1f; var outward = Vector3.Cross(Vector3.up, along.normalized) * .25f;
            if (Walkable((a.x + b.x) * .5f + outward.x, (a.z + b.z) * .5f + outward.z)) outward = -outward;
            Solid(root, "Limite", (a + b) * .5f + outward + Vector3.up, horizontal ? new Vector3(along.magnitude + .5f, 2f, .5f) : new Vector3(.5f, 2f, along.magnitude + .5f), Quaternion.identity);
        }
    }

    private static void BuildStrips(Transform room)
    {
        _kit.ElectricStrip(room, new Vector3(-3.9f, 0, -3.4f), 0f, 7f, 0f);
        _kit.ElectricStrip(room, new Vector3(3.9f, 0, -3.4f), 0f, 7f, 1.7f);
        _kit.ElectricStrip(room, new Vector3(0, 0, -9.6f), 90f, 13f, 3.3f);
    }

    private static void BakeNavigation(Transform room, Vector3 start)
    {
        var surface = room.gameObject.AddComponent<NavMeshSurface>(); surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Reference room navigation bake failed.");
        string path = Art + "/Navigation.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        FirstSectorBuilder.ValidatePaths(start, SpawnSpots);
    }

    private static readonly Vector3[] SpawnSpots =
    {
        new Vector3(-5, 0, 3.2f), new Vector3(5, 0, 3.2f), new Vector3(0, 0, 1), new Vector3(-10.6f, 0, 4.6f), new Vector3(10.4f, 0, 3.4f), new Vector3(-10.4f, 0, -2.6f),
        new Vector3(11, 0, -3.4f), new Vector3(-6.4f, 0, -2.2f), new Vector3(5.6f, 0, 1), new Vector3(-1.6f, 0, -1), new Vector3(1.8f, 0, -1.2f)
    };

    private static void BuildEncounter(Transform room, PlayerActor player)
    {
        var points = SpawnSpots.Select((p, i) => { var t = new GameObject("Nascimento " + i).transform; t.SetParent(room, false); t.position = p; return t; }).ToArray();
        var needed = new HashSet<ArchetypeId>(Packs.SelectMany(p => RoomPackPlan.Roster(p)).Select(e => e.id));
        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { Archetypes }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)).GetComponent<EnemyVariant>())
            .Where(v => v && v.ArchetypeId is ArchetypeId id && needed.Contains(id)).ToArray();
        new GameObject("Lutas da sala de referência").AddComponent<ReferenceRoomEncounter>()
            .Configure(player, prefabs, points, Packs, new Vector3(0, 0, -1), new Vector2(28, 22));
    }

    private static void BuildLight(Transform room, Camera camera)
    {
        var key = new GameObject("Luz principal").AddComponent<Light>(); key.transform.SetParent(room, false); key.type = LightType.Directional;
        key.transform.rotation = Quaternion.Euler(52, -38, 0); key.color = new Color(.66f, .88f, 1f); key.intensity = 1.05f; key.shadows = LightShadows.Soft; key.shadowStrength = .85f;
        ServerCoreKit.PointLight(room, "Luz da corrupção", new Vector3(11, 2.2f, 6.4f), new Color(1f, .16f, .7f), 16f, 8f);
        ServerCoreKit.PointLight(room, "Luz da ponte", new Vector3(0, 3f, -15f), new Color(.4f, .85f, 1f), 7f, 9f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.26f, .38f, .5f); RenderSettings.ambientEquatorColor = new Color(.1f, .17f, .24f); RenderSettings.ambientGroundColor = new Color(.02f, .05f, .08f);
        RenderSettings.skybox = null;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = VoidColor; RenderSettings.fogStartDistance = 31; RenderSettings.fogEndDistance = 74;

        string path = Art + "/Atmosfera.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
        foreach (var component in profile.components.ToArray()) if (component) Object.DestroyImmediate(component, true);
        profile.components.Clear();
        var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(.55f); bloom.threshold.Override(1.05f); bloom.scatter.Override(.62f);
        var vignette = profile.Add<Vignette>(true); vignette.intensity.Override(.27f); vignette.smoothness.Override(.5f);
        var grade = profile.Add<ColorAdjustments>(true); grade.contrast.Override(12f); grade.saturation.Override(10f); grade.postExposure.Override(.15f);
        foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
        EditorUtility.SetDirty(profile);
        var volume = new GameObject("Atmosfera").AddComponent<Volume>(); volume.transform.SetParent(room, false); volume.isGlobal = true; volume.sharedProfile = profile;
        volume.gameObject.layer = 0; _ = camera;
    }

    // ---------------------------------------------------------------- helpers
    private static float Range(float a, float b) => _kit.Range(a, b);
    private static bool Chance(float p) => _kit.Chance(p);
    private static float Snap(float v, float step) => Mathf.Round(v / step) * step;

    private static float DistanceToDeck(float x, float z) => Deck.Min(r =>
        new Vector2(Mathf.Max(r.x - x, 0, x - r.z), Mathf.Max(r.y - z, 0, z - r.w)).magnitude);

    /// <summary>Outer edges of the footprint, merged along the 2 m grid.</summary>
    private static IEnumerable<(Vector3 a, Vector3 b)> Outline()
    {
        foreach (bool horizontal in new[] { true, false })
            for (int line = -20; line <= 14; line += 2)
            {
                float? from = null;
                for (int t = -21; t <= 21; t += 2)
                {
                    bool edge = horizontal ? Walkable(t, line - 1) != Walkable(t, line + 1) : Walkable(line - 1, t) != Walkable(line + 1, t);
                    if (edge && from == null) from = t - 1;
                    if (!edge && from != null)
                    {
                        yield return horizontal ? (new Vector3(from.Value, 0, line), new Vector3(t - 1, 0, line)) : (new Vector3(line, 0, from.Value), new Vector3(line, 0, t - 1));
                        from = null;
                    }
                }
            }
    }

    private static void Solid(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion turn)
    {
        var solid = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") }; solid.transform.SetParent(parent, false);
        solid.transform.SetPositionAndRotation(centre, turn); solid.AddComponent<BoxCollider>().size = size;
    }

    private static Material Toon(string name, Color color, Color emission = default, float outline = 0f, float opacity = 1f)
    {
        var material = Load(name, "Tech Guy/Illustrated Toon");
        material.SetColor("_BaseColor", color); material.SetColor("_EmissionColor", emission); material.SetFloat("_OutlineWidth", outline);
        material.SetColor("_ShadowColor", new Color(.36f, .5f, .66f)); material.SetColor("_HighlightColor", new Color(.98f, 1.05f, 1.08f));
        material.SetColor("_OutlineColor", new Color(.008f, .02f, .035f)); material.SetFloat("_PigmentStrength", .1f); material.SetFloat("_OcclusionOpacity", opacity);
        material.enableInstancing = true; EditorUtility.SetDirty(material); return material;
    }

    private static Material Unlit(string name, Color color)
    { var material = Load(name, "Universal Render Pipeline/Unlit"); material.SetColor("_BaseColor", color); EditorUtility.SetDirty(material); return material; }

    private static Material Load(string name, string shader)
    {
        string path = Art + "/" + name + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(material, path); return material;
    }

    private static void Box(Material material, Vector3 centre, Vector3 size, float bevel, Quaternion? turn = null) => _kit.Box(material, centre, size, bevel, turn);
    private static void Ring(Material material, Vector3 centre, float radius, int segments, float width, float fill) => _kit.Ring(material, centre, radius, segments, width, fill);
    private static void Tube(Material material, float radius, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => _kit.Tube(material, radius, a, b, c, d);

    /// <summary>All meshes live in one asset file, replaced on every rebuild.</summary>
    private static Mesh SaveMesh(Mesh mesh)
    {
        string path = Art + "/Malhas.asset";
        if (!_meshes)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path); _meshes = mesh;
        }
        else AssetDatabase.AddObjectToAsset(mesh, path);
        return mesh;
    }
}
