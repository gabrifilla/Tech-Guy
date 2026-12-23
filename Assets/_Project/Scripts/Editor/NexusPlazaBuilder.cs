using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// First playable slice of the new Nexus (22/12/2026), "praça com docas": a calm plaza over the void in the language of the
/// "Núcleo do Servidor", the crossing to the north and one dock that assembles itself. Own review scene, outside the Build
/// Settings; rebuilding replaces its content. A new dock is one more <see cref="DockSpec"/>: the plaza is not touched.
/// </summary>
public static partial class NexusPlazaBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/NexusPlaza.unity";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string StylePath = "Assets/_Project/Art/ServerCore/Estilo do Universo 1.asset";
    private const string Art = "Assets/_Project/Art/NexusPlaza";
    private const string FontPath = "Assets/_ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    private const float CameraHeight = 13f, CameraDistance = 16f; // shows the foot of the portal from the arrival

    // World rectangles as (x, z, width, depth).
    private static readonly Rect Plaza = new Rect(-12, -9, 24, 18), Crossing = new Rect(-7, 7, 14, 8);
    private static readonly Rect[] Deck = { Plaza, Crossing };
    private static readonly Vector3 Arrival = new Vector3(0, .1f, -5), PortalPoint = new Vector3(0, 0, 10);

    /// <summary>A dock that can be mounted. <see cref="Furnish"/> adds its content in dock space (origin at the dock's centre).</summary>
    private sealed class DockSpec
    {
        public string Name, Resident; public Rect Floor, Bridge; public Vector3 Return; public Color Light; public Action<DockBuild> Furnish;
        public Vector3 Centre => new Vector3(Floor.center.x, 0, Floor.center.y);
    }

    /// <summary>What a dock gathers while it is being built.</summary>
    private sealed class DockBuild
    {
        public Transform Root, Ground; public ServerCoreKit Kit; public ServerCorePalette M;
        public readonly List<NexusDockPiece> Pieces = new List<NexusDockPiece>();
        public float FurnishFrom, FurnishTo; // player's advance that calls the first and the last piece of furniture
        /// <summary>Turn of a piece of furniture: 0 comes right after the floor, 1 is the resident.</summary>
        public float Turn(float t) => Mathf.Lerp(FurnishFrom, FurnishTo, t);
    }

    private static readonly DockSpec[] Docks =
    {
        new DockSpec
        {
            Name = "Doca do Desconhecido", Resident = "Desconhecido", Floor = new Rect(20, -4.5f, 10, 9), Bridge = new Rect(12, -1.5f, 8, 3),
            Return = new Vector3(9.5f, .1f, 0), Light = new Color(.42f, .86f, 1f), Furnish = FurnishUnknown
        }
    };

    // At 5 m/s a block's flight (.6 s) costs 3 m, plus the player's radius and the carving's delay: with this lead whoever
    // walks finds the ground settled about a metre before needing it, and still sees it being laid.
    private const float PathLead = 4.8f;

    // Docks still to come: only sleeping blocks for now.
    private static readonly (Vector3 centre, float spread, bool grey)[] Sleeping =
    {
        (new Vector3(18, 0, 14), 5f, true), (new Vector3(-18, 0, 14), 5f, false), (new Vector3(18, 0, -14), 5f, false),
        (new Vector3(0, 0, -16.5f), 4f, false)
    };

    private static ServerCoreStyle _style;
    private static ServerCoreKit _kit;
    private static ServerCorePalette _m;
    private static Material _tile, _tileLight, _tileWarm, _seat, _warm, _leaf, _leafDark, _asleep, _asleepGrey, _membrane, _ripple;
    private static Mesh _meshes;
    private static readonly List<(string name, Vector3 centre, Vector3 size, Quaternion turn)> Solids = new List<(string, Vector3, Vector3, Quaternion)>();

    [MenuItem("Tech Guy/Protótipo/Nexus novo/Abrir praça com docas")]
    public static void Open()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ScenePath)) { Build(); return; }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    [MenuItem("Tech Guy/Protótipo/Nexus novo/Reconstruir praça com docas")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        _style = AssetDatabase.LoadAssetAtPath<ServerCoreStyle>(StylePath);
        if (!_style || !_style.IsComplete) throw new InvalidOperationException("Style of Universe 1 is missing or incomplete: " + StylePath);
        Directory.CreateDirectory(Art); AssetDatabase.Refresh();
        _meshes = null; Solids.Clear();

        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.MoveGameObjectToScene(player, scene); SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);
        SetUpPlayer(player, camera); var dummy = CopyDummy(scene);

        CreateMaterials(); CreateAreaMaterials(); _m = _style.Materials;
        _kit = new ServerCoreKit(_m, new System.Random(2212), true, SaveMesh) { Layer = 2 }; // same layer as the run's scenery: the rim light skips it
        var room = new GameObject("Nexus - praça com docas").transform;
        var fall = Child(room, "Cascata de dados"); fall.position = new Vector3(0, 0, 16.4f); ServerCoreLandmarks.Build(ServerCoreLandmark.DataFall, _kit, fall);
        BuildDeck(); BuildLooseEdge(); BuildVoid(); BuildSleepingDocks(); BuildPlazaFurniture(); BuildCrossing(room); BuildPylons(room);
        _kit.Flush(Child(room, "Cenário"));
        var stations = new GameObject("Estações").transform;
        BuildWorkshop(room, stations, player.transform); BuildBedroom(room); BuildTraining(room, stations, dummy); BuildArchive(room, stations); BuildRooms();
        BuildColliders(room);
        var agent = player.GetComponent<NavMeshAgent>();
        var docks = Docks.Select(spec => BuildDock(room, spec, agent)).ToArray();
        BuildTerminal(stations, docks[0], player.transform);
        BakeNavigation(room);
        foreach (var dock in docks) dock.SetState(NexusDockState.Absent, false); // baked mounted, saved absent
        BuildLight(room);
        new GameObject("Revelação do portal").AddComponent<RoomRevealCamera>()
            .Configure(camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>(), player.transform, PortalPoint + Vector3.back * .5f);
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        BuildTestKey(docks[0], Docks[0].Resident);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("NEXUS_PLAZA_BUILT: " + ScenePath);
    }

    private static void SetUpPlayer(GameObject player, Camera camera)
    {
        player.name = "Player - Dante"; player.SetActive(true);
        player.transform.SetPositionAndRotation(Arrival, Quaternion.identity);
        var actor = player.GetComponent<PlayerActor>(); actor.healthBar = actor.manaBar = null;
        camera.name = "Nexus Camera";
        var follow = camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>(); follow.m_Target = player.transform;
        var framing = new SerializedObject(follow);
        framing.FindProperty("m_Height").floatValue = CameraHeight; framing.FindProperty("m_Distance").floatValue = CameraDistance;
        framing.ApplyModifiedPropertiesWithoutUndo();
        camera.fieldOfView = 40f;
        camera.transform.position = Arrival + new Vector3(0, CameraHeight, -CameraDistance); camera.transform.LookAt(player.transform);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = _style.Fog; camera.farClipPlane = 160;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var controls = new SerializedObject(player.GetComponent<CharControlScript>());
        controls.FindProperty("mainCamera").objectReferenceValue = camera;
        controls.FindProperty("_directKeyboardMovement").boolValue = true;
        controls.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- the plaza
    private static void BuildDeck()
    {
        var m = _m;
        foreach (var (centre, inCrossing) in Tiles())
        {
            float edge = EdgeDistance(centre.x, centre.z); bool border = edge < 1.5f, near = edge < 3.5f;
            // The middle stays quiet: one stone, hardly any variation.
            var tile = !near ? Chance(.1f) ? _tileLight : _tile : Chance(.32f) ? (Chance(.5f) ? m.FloorC : m.FloorA) : _tile;
            Box(tile, centre + Vector3.down * .2f, new Vector3(1.94f, .4f, 1.94f), .05f);
            Box(m.Slab, centre + Vector3.down * .85f, new Vector3(border ? 1.7f : 2f, 1f, border ? 1.7f : 2f), .05f);
            if (border && Chance(.6f)) Box(m.Slab, centre + new Vector3(Range(-.4f, .4f), Range(-2.4f, -1.6f), Range(-.4f, .4f)), Vector3.one * Range(.5f, 1.1f), .05f);
            if (!border || !Chance(.22f) || inCrossing || Docks.Select(k => k.Bridge).Append(WorkshopBridge).Any(k => Distance(k, centre.x, centre.z) < 2.5f)) continue; // keeps the traces clean
            Box(m.FloorB, centre + new Vector3(0, .012f, 0), new Vector3(1.2f, .03f, 1.2f), .012f);
            for (int i = -2; i <= 2; i++) Box(m.Slab, centre + new Vector3(0, .03f, i * .2f), new Vector3(.9f, .012f, .07f), .004f);
        }
        foreach (var (a, b) in Edges(Deck, Fixed)) EdgeLight(_kit, m.CyanDim, a, b);

        // Arrival: a pale ring the player wakes up in; the traces start there and end at the portal.
        var start = new Vector3(Arrival.x, 0, Arrival.z);
        _kit.Prism(_tileWarm, start + Vector3.up * .012f, 2.3f, 2.28f, .024f, 16);
        _kit.Ring(_warm, start + Vector3.up * .02f, 2.42f, 40, .07f, .5f);
        _kit.Ring(m.Slab, start + Vector3.up * .014f, 1.5f, 32, .05f, 1f);
        foreach (float x in new[] { -.55f, .55f }) Box(m.CyanDim, new Vector3(x, .012f, 2.6f), new Vector3(.08f, .025f, 10.8f), .008f);
        // Side traces: where docks connect.
        foreach (var dock in Docks)
        {
            float z = dock.Bridge.center.y;
            foreach (float side in new[] { -.55f, .55f }) Box(m.CyanDim, new Vector3(6.3f, .012f, z + side), new Vector3(11.3f, .025f, .06f), .008f);
        }
        foreach (float side in new[] { -.55f, .55f }) Box(m.CyanDim, new Vector3(-6.3f, .012f, side), new Vector3(11.3f, .025f, .06f), .008f); // to the workshop
        _kit.Ring(m.Trim, new Vector3(0, .012f, 0), 2.6f, 48, .1f, 1f);
        _kit.Ring(m.CyanDim, new Vector3(0, .012f, 0), 2.85f, 48, .05f, .5f);
    }

    private static IEnumerable<(Vector3 centre, bool crossing)> Tiles()
    {
        for (float x = -11; x <= 11; x += 2) for (float z = -8; z <= 8; z += 2) yield return (new Vector3(x, 0, z), false);
        for (float x = -6; x <= 6; x += 2) for (float z = 10; z <= 14; z += 2) yield return (new Vector3(x, 0, z), true);
    }

    private static void BuildLooseEdge()
    {
        for (float x = -19; x <= 19; x += 2)
            for (float z = -16; z <= 22; z += 2)
            {
                float distance = Deck.Min(r => Distance(r, x, z));
                if (distance <= .1f || distance > 7f || !Chance(.98f - distance * .16f) || ReservedForDocks(x, z, 1.4f)) continue;
                int pieces = distance < 2f ? 2 : 1;
                for (int i = 0; i < pieces; i++)
                {
                    float size = Mathf.Lerp(1.25f, .3f, distance / 7f) * Range(.6f, 1.1f);
                    var point = new Vector3(x + Range(-.6f, .6f), -.6f - distance * Range(.15f, .6f), z + Range(-.6f, .6f));
                    var turn = Quaternion.Euler(Range(-9, 9) * distance, Range(-8, 8) * distance, Range(-9, 9) * distance);
                    Box(Chance(.5f) ? _m.FloorB : _m.Slab, point, new Vector3(size, size * .6f, size), .05f, turn);
                    if (Chance(.16f)) Box(_m.CyanDim, point + turn * Vector3.up * size * .31f, new Vector3(size * .55f, .03f, .06f), .01f, turn);
                }
            }
    }

    private static void BuildVoid()
    {
        for (int i = 0; i < 130; i++)
        {
            var point = new Vector3(Range(-62, 62), 0, Range(-34, 54));
            if (Deck.Min(r => Distance(r, point.x, point.z)) < 2.5f && Chance(.7f)) continue;
            float top = Range(-26, -9), width = Range(2.2f, 5f);
            Box(_m.Tower, new Vector3(point.x, top - 14, point.z), new Vector3(width, 28, width), .12f);
            for (int j = _kit.Next(2, 6); j > 0; j--)
                Box(_m.CyanDim, new Vector3(point.x + Range(-.35f, .35f) * width, top + .02f, point.z + Range(-.35f, .35f) * width), new Vector3(Range(.2f, .9f), .06f, .14f), .01f);
            for (int j = 0; j < 4; j++)
                Box(_m.CyanDim, new Vector3(point.x + Range(-.3f, .3f) * width, top - Range(1, 9), point.z - width * .5f), new Vector3(.12f, Range(.4f, 1.6f), .08f), .01f);
        }
    }

    private static void BuildSleepingDocks()
    {
        foreach (var (centre, spread, grey) in Sleeping)
        {
            var stone = grey ? _asleepGrey : _asleep;
            for (int i = 0; i < 20; i++)
            {
                float reach = Mathf.Sqrt(Range(0, 1)) * spread, angle = Range(0, 360); var turn = Quaternion.Euler(Range(-24, 24), Range(-30, 30), Range(-24, 24));
                var point = centre + Quaternion.Euler(0, angle, 0) * Vector3.forward * reach + Vector3.down * (1.6f + reach * Range(.1f, .7f));
                if (Deck.Min(r => Distance(r, point.x, point.z)) < 1.6f || ReservedForDocks(point.x, point.z, 1.6f)) continue;
                float size = Range(1.1f, 1.95f);
                Box(stone, point, new Vector3(size, .4f, size), .05f, turn); Box(_m.Slab, point + turn * Vector3.down * .55f, new Vector3(size * .86f, .7f, size * .86f), .05f, turn);
            }
            for (int i = 0; i < 3; i++) // what will furnish it, asleep too
            {
                var turn = Quaternion.Euler(Range(-40, 40), Range(0, 90), Range(-40, 40));
                Box(stone, centre + new Vector3(Range(-2.5f, 2.5f), Range(-1.4f, .2f), Range(-2.5f, 2.5f)), new Vector3(.8f, Range(1.4f, 2.4f), .7f), .06f, turn);
            }
        }
    }

    private static void BuildPlazaFurniture()
    {
        var m = _m;
        // Low racks close the north corners; nothing tall stands between the arrival and the portal.
        foreach (float side in new[] { -1f, 1f })
        {
            Rack(new Vector3(side * 10.7f, 0, 8.1f), Quaternion.Euler(0, side * 4f, 0), 2.5f);
            Rack(new Vector3(side * 8.35f, 0, 8.25f), Quaternion.Euler(0, side * -2f, 0), 1.9f);
            Bench(new Vector3(side * 4.5f, 0, -5f), side * 90f);
            Lantern(_kit, new Vector3(side * 4.4f, 0, -7.4f)); Lantern(_kit, new Vector3(side * 4.4f, 0, -2.6f));
            Lantern(_kit, new Vector3(side * 5.6f, 0, 6.4f));
        }
        DataTree(new Vector3(-8.6f, 0, 2.4f), 1.25f); DataTree(new Vector3(8.8f, 0, -6f), .9f); DataTree(new Vector3(-9.2f, 0, -5.8f), .8f);
        _kit.Tube(m.Cable, .1f, new Vector3(-9.6f, .1f, 7.4f), new Vector3(-9f, .1f, 6f), new Vector3(-10.4f, .1f, 5f), new Vector3(-9.4f, .15f, 3.4f));
        _kit.Tube(m.Cable, .1f, new Vector3(9.4f, .1f, 7.6f), new Vector3(8.4f, .1f, 6.8f), new Vector3(7.6f, .1f, 8.2f), new Vector3(6.4f, .1f, 8.8f));
    }

    private static void Rack(Vector3 foot, Quaternion turn, float height)
    { var (centre, size, facing) = _kit.Rack(foot, turn, height, 0f); Solids.Add(("Rack", centre, size, facing)); }

    private static void Bench(Vector3 at, float yaw)
    {
        var turn = Quaternion.Euler(0, yaw, 0);
        Box(_seat, at + Vector3.up * .46f, new Vector3(2.4f, .14f, .7f), .04f, turn);
        for (int side = -1; side <= 1; side += 2) Box(_m.Rack, at + turn * new Vector3(side * .85f, .2f, 0), new Vector3(.22f, .4f, .6f), .04f, turn);
        Box(_warm, at + turn * new Vector3(0, .37f, -.3f), new Vector3(1.9f, .04f, .04f), .01f, turn); Box(_warm, at + turn * new Vector3(0, .37f, .3f), new Vector3(1.9f, .04f, .04f), .01f, turn);
        Solids.Add(("Banco", at + Vector3.up * .3f, new Vector3(2.4f, .6f, .7f), turn));
    }

    private static void Lantern(ServerCoreKit kit, Vector3 at, bool solid = true)
    {
        kit.Box(kit.M.Rack, at + Vector3.up * .1f, new Vector3(.5f, .2f, .5f), .05f); kit.Box(kit.M.Rack, at + Vector3.up * .6f, new Vector3(.12f, .9f, .12f), .03f);
        kit.Box(_warm, at + Vector3.up * 1.22f, new Vector3(.26f, .36f, .26f), .05f); kit.Box(kit.M.Trim, at + Vector3.up * 1.44f, new Vector3(.36f, .07f, .36f), .02f);
        kit.Prism(_tileWarm, at + Vector3.up * .01f, .62f, .6f, .02f, 12);
        if (solid) Solids.Add(("Luminária", at + Vector3.up * .7f, new Vector3(.45f, 1.4f, .45f), Quaternion.identity));
    }

    /// <summary>Something alive in the plaza: a small tree whose leaves are cubes of data.</summary>
    private static void DataTree(Vector3 at, float scale)
    {
        Box(_m.Rack, at + Vector3.up * .22f, new Vector3(1.7f, .44f, 1.7f), .08f); Box(_m.Trim, at + Vector3.up * .45f, new Vector3(1.78f, .06f, 1.78f), .02f);
        Box(_leafDark, at + Vector3.up * .47f, new Vector3(1.5f, .08f, 1.5f), .03f);
        Vector3 foot = at + Vector3.up * .45f, crown = at + new Vector3(.12f, 2.3f, 0) * scale + Vector3.up * .3f;
        _kit.Tube(_m.Blade, .13f * scale, foot, foot + new Vector3(-.16f, .7f, .05f) * scale, crown + new Vector3(.1f, -.8f, 0) * scale, crown);
        for (int i = 0; i < 3; i++)
        {
            var arm = Quaternion.Euler(0, i * 120 + 20, 0) * Vector3.forward * .75f * scale;
            _kit.Tube(_m.Blade, .06f * scale, crown + Vector3.down * .7f * scale, crown + arm * .4f + Vector3.down * .4f * scale, crown + arm * .8f, crown + arm + Vector3.up * .15f * scale);
        }
        for (int i = 0; i < 46; i++)
        {
            float around = Range(0, 360), reach = Mathf.Sqrt(Range(0, 1)), height = Range(-.5f, .75f); float size = Range(.2f, .46f) * scale;
            var point = crown + (Quaternion.Euler(0, around, 0) * Vector3.forward * reach * 1.15f * Mathf.Sqrt(Mathf.Max(.1f, 1f - height * height)) + Vector3.up * height) * scale;
            Box(Chance(.38f) ? _leaf : _leafDark, new Vector3(Snap(point.x), Snap(point.y), Snap(point.z)), Vector3.one * size, .04f);
        }
        Solids.Add(("Canteiro", at + Vector3.up * .7f, new Vector3(1.75f, 1.4f, 1.75f), Quaternion.identity));
    }

    // ---------------------------------------------------------------- the crossing
    private static void BuildCrossing(Transform room)
    {
        var m = _m; Vector3 p = PortalPoint; const float radius = 2.45f, height = 3f; Vector3 heart = p + Vector3.up * height;
        // Two low steps and the shoulders that hold the ring.
        Box(m.Slab, p + new Vector3(0, .06f, 0), new Vector3(6.6f, .12f, 1.9f), .04f); Box(m.Blade, p + new Vector3(0, .17f, .1f), new Vector3(5.6f, .14f, 1.4f), .04f);
        Box(m.Cyan, p + new Vector3(0, .125f, -.93f), new Vector3(5.8f, .05f, .05f), .01f);
        foreach (float side in new[] { -1f, 1f })
        {
            var lean = Quaternion.Euler(0, 0, side * 9f);
            Box(m.Rack, p + new Vector3(side * 2.95f, 1.35f, .1f), new Vector3(.95f, 2.7f, 1.2f), .1f, lean); Box(m.Trim, p + new Vector3(side * 2.75f, 2.75f, .1f), new Vector3(1.05f, .12f, 1.3f), .03f, lean);
            Box(m.Cyan, p + new Vector3(side * 2.95f, 1.4f, -.53f), new Vector3(.16f, 1.9f, .05f), .01f, lean);
            _kit.Tube(m.Cable, .14f, p + new Vector3(side * 3f, .3f, .7f), p + new Vector3(side * 3.6f, .1f, 1.6f), p + new Vector3(side * 5.2f, .1f, 1.2f), p + new Vector3(side * 5.6f, .4f, 2.3f));
            // The hall behind it steps up toward the ring, so everything points at the portal.
            Rack(new Vector3(side * 5.7f, 0, 13.2f), Quaternion.Euler(0, side * 14f, 0), 2.7f); Rack(new Vector3(side * 3.35f, 0, 13.7f), Quaternion.Euler(0, side * 6f, 0), 3.7f);
        }
        Solids.Add(("Portal", p + new Vector3(0, 2f, .1f), new Vector3(6.9f, 4f, 1.5f), Quaternion.identity));
        Solids.Add(("Fundo da travessia", new Vector3(0, 1.5f, 13.2f), new Vector3(14f, 3f, 3.6f), Quaternion.identity));

        var root = Child(room, "Portal"); root.position = heart; root.gameObject.SetActive(false);
        var upright = Quaternion.Euler(90, 0, 0);
        _kit.Part("Aro fixo", root, m.Trim, g => Hoop(g, radius + .34f, .55f, .3f, 40, 0), Vector3.zero, upright);
        _kit.Part("Aro de sustentação", root, m.Rack, g => Hoop(g, radius + .62f, .75f, .34f, 40, 0), Vector3.zero, upright);
        _kit.Part("Membrana", root, _membrane, g => g.Loft(Vector3.zero, Quaternion.identity, 16, (-.03f, radius + .1f), (.03f, radius + .1f)), new Vector3(0, 0, .12f), upright);
        var rings = new[]
        {
            _kit.Part("Anel de luz", Axis(root, "Eixo do anel de luz", upright), m.Cyan, g => Hoop(g, radius + .06f, .2f, .12f, 40, 8), Vector3.zero, Quaternion.identity).transform,
            _kit.Part("Anel externo", Axis(root, "Eixo do anel externo", upright), m.Cyan, g => Hoop(g, radius + .98f, .12f, .1f, 48, 6), Vector3.zero, Quaternion.identity).transform
        };
        var ripples = new Renderer[3];
        for (int i = 0; i < ripples.Length; i++) ripples[i] = _kit.Part("Onda " + i, root, _ripple, g => Hoop(g, .5f, .012f, .014f, 48, 0), new Vector3(0, 0, .02f - i * .02f), upright);
        _kit.Part("Cristal da travessia", root, m.CoreInner, g => ServerCoreKit.Crystal(g, .1f, .34f, 0f, .2f, .95f), new Vector3(0, radius + .75f, 0), Quaternion.identity);
        var charges = new Transform[2];
        for (int i = 0; i < 2; i++) charges[i] = _kit.Part("Carga " + i, root, m.Cyan, g => g.Block(Vector3.zero, new Vector3(.12f, .04f, 1.6f), Quaternion.identity), new Vector3(i == 0 ? -.55f : .55f, .03f - height, 0), Quaternion.identity).transform;
        var glow = ServerCoreKit.PointLight(root, "Luz do portal", new Vector3(0, .4f, -2.6f), new Color(.38f, .9f, 1f), 30f, 15f);
        root.gameObject.AddComponent<NexusPortalVisual>().Configure(rings, ripples, radius, charges, new Vector3(0, .03f - height, -2f), new Vector3(0, .03f - height, -12.6f), glow);
        root.gameObject.SetActive(true);
    }

    private static Transform Axis(Transform parent, string name, Quaternion turn) { var axis = Child(parent, name); axis.localRotation = turn; return axis; }

    /// <summary>Ring of boxes around local Y. <paramref name="gap"/>: every so many boxes one is missing (0: whole).</summary>
    private static void Hoop(ServerCoreGeometry g, float radius, float depth, float width, int segments, int gap)
    {
        for (int i = 0; i < segments; i++)
        {
            if (gap > 0 && i % gap == gap - 1) continue;
            var turn = Quaternion.Euler(0, i * 360f / segments, 0); var size = new Vector3(2f * Mathf.PI * (radius + width * .5f) / segments * 1.02f, depth, width);
            if (width > .15f) g.Box(turn * Vector3.forward * radius, size, .03f, turn); else g.Block(turn * Vector3.forward * radius, size, turn);
        }
    }

    // ---------------------------------------------------------------- pylons and arcs
    private static void BuildPylons(Transform room)
    {
        Vector3 Pylon(float x, float z, float top)
        {
            Box(_m.Tower, new Vector3(x, top * .5f - 9.6f, z), new Vector3(1.1f, top + 16f, 1.1f), .1f); // shoulder, well below the coils
            Box(_m.Rack, new Vector3(x, top - 1.2f, z), new Vector3(.34f, 2.4f, .34f), .05f);
            for (int i = 0; i < 4; i++) _kit.Prism(_m.Blade, new Vector3(x, top - .5f - i * .3f, z), .5f - i * .02f, .44f - i * .02f, .16f, 8);
            _kit.Prism(_m.CyanDim, new Vector3(x, top - 1.68f, z), .5f, .5f, .07f, 8);
            Box(_m.CoreInner, new Vector3(x, top - .1f, z), Vector3.one * .3f, .06f); return new Vector3(x, top, z);
        }
        Vector3 west = Pylon(-13.5f, 5.4f, 3f), south = Pylon(-13.5f, -4.8f, 1.4f), north = Pylon(-9.2f, 13.6f, 4.2f), farWest = Pylon(-21.6f, 9.6f, 1.6f), farSouth = Pylon(-11.2f, -11.6f, .4f); // no arc crosses the bridge to the workshop
        Vector3 east = Pylon(14.4f, 7f, 3f), northEast = Pylon(9.2f, 13.6f, 4.2f), southEast = Pylon(14.8f, -8.4f, .8f), farEast = Pylon(22f, -8.6f, .8f);
        var ends = new[] { south, farSouth, west, north, west, farWest, east, northEast, southEast, farEast };
        var root = Child(room, "Arcos do ambiente"); var arcs = new LineRenderer[2];
        for (int i = 0; i < arcs.Length; i++) arcs[i] = Arc(root, "Arco " + i, 18, .08f);
        root.gameObject.AddComponent<NexusAmbientArcs>().Configure(ends, arcs);
    }

    private static LineRenderer Arc(Transform parent, string name, int points, float width)
    {
        var arc = Child(parent, name).gameObject.AddComponent<LineRenderer>(); arc.useWorldSpace = false; arc.positionCount = points; arc.widthMultiplier = width;
        arc.sharedMaterial = _m.Arc; arc.shadowCastingMode = ShadowCastingMode.Off; arc.enabled = false; return arc;
    }

    // ---------------------------------------------------------------- docks
    private static NexusDock BuildDock(Transform room, DockSpec spec, NavMeshAgent agent)
    {
        var root = Child(room, spec.Name); root.position = spec.Centre;
        // Its lights are its own materials, so the dock can sleep and wake without touching anything else.
        string id = spec.Name; var signal = Toon(id + " - sinal", new Color(.1f, .5f, .6f), new Color(.1f, 1.35f, 1.8f)); var trail = Toon(id + " - trilha", new Color(.07f, .3f, .38f), new Color(.02f, .3f, .42f));
        var build = new DockBuild { Root = root, Ground = Child(root, "Colisão da doca"), M = WithGlow(_m, signal, trail) };
        build.Kit = new ServerCoreKit(build.M, new System.Random(id.Length * 977 + 11), true, SaveMesh) { Layer = 2 };
        Rect floor = Local(spec.Floor, spec.Centre), bridge = Local(spec.Bridge, spec.Centre); var kit = build.Kit; var m = build.M;
        Vector3 mouth = new Vector3(Mathf.Clamp(bridge.center.x, floor.xMin, floor.xMax), 0, Mathf.Clamp(bridge.center.y, floor.yMin, floor.yMax));
        bool eastWest = Mathf.Abs(mouth.x - bridge.center.x) > .1f; Vector3 outward = (mouth - Flat(bridge.center)).normalized;

        // Bridge: planks laid from the plaza outwards. In Signal they hang loose along the way, a broken line to follow.
        int planks = Mathf.Max(1, Mathf.RoundToInt(eastWest ? bridge.width : bridge.height)); float length = (eastWest ? bridge.width : bridge.height) / planks, across = eastWest ? bridge.height : bridge.width;
        var ends = new List<float>(); float bridgeLength = planks * length; Vector3 lateral = Vector3.Cross(Vector3.up, outward);
        for (int i = 0; i < planks; i++)
        {
            Vector3 home = Flat(bridge.center) + outward * ((i + .5f) * length - planks * length * .5f); var turn = Quaternion.LookRotation(outward);
            ends.Add((i + 1) * length);
            var piece = Piece(build, "Ponte " + i, home, turn, i * length - PathLead, i, k =>
            {
                k.Box(m.FloorC, new Vector3(0, -.15f, 0), new Vector3(across, .3f, length - .06f), .04f); k.Box(m.Slab, new Vector3(0, -.5f, 0), new Vector3(across - .6f, .4f, length - .1f), .05f);
                foreach (float side in new[] { -1f, 1f }) { k.Box(m.Trim, new Vector3(side * (across * .5f - .1f), .03f, 0), new Vector3(.14f, .1f, length - .06f), .02f); k.Box(m.CyanDim, new Vector3(side * (across * .5f - .32f), .012f, 0), new Vector3(.07f, .03f, length - .1f), .008f); }
            });
            piece.Signal = new NexusDockPose(home + outward * kit.Range(0f, .7f) + lateral * kit.Range(-1f, 1f) + Vector3.down * kit.Range(.8f, 1.7f), turn * Quaternion.Euler(kit.Range(-13, 13), kit.Range(-18, 18), kit.Range(-13, 13)));
        }

        // Floor blocks, row by row from the bridge outwards, the middle of each row first. Their lead grows, so the floor is
        // whole when the player reaches it and the furniture comes down as he steps in; the resident is last.
        int nx = Mathf.Max(1, Mathf.RoundToInt(floor.width / 2f)), nz = Mathf.Max(1, Mathf.RoundToInt(floor.height / 2.2f)); float w = floor.width / nx, d = floor.height / nz;
        int rows = eastWest ? nx : nz; float row = eastWest ? w : d, wide = (eastWest ? floor.height : floor.width) * .5f; Vector3 threshold = Flat(bridge.center) + outward * bridgeLength * .5f;
        float floorFrom = bridgeLength - PathLead - .8f /* a whole row must settle, not one block */, floorTo = bridgeLength - 1f; build.FurnishFrom = floorTo; build.FurnishTo = bridgeLength + .8f;
        for (int i = 0; i < rows; i++) ends.Add(bridgeLength + (i + 1) * row);
        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                var home = new Vector3(floor.xMin + (ix + .5f) * w, 0, floor.yMin + (iz + .5f) * d); bool border = ix == 0 || iz == 0 || ix == nx - 1 || iz == nz - 1;
                int x = ix, z = iz, order = Mathf.Clamp(Mathf.FloorToInt(Vector3.Dot(home - threshold, outward) / row), 0, rows - 1);
                float reach = Mathf.Lerp(floorFrom, floorTo, (order + .9f * Mathf.Abs(Vector3.Dot(home - threshold, lateral)) / wide) / rows);
                Piece(build, $"Piso {ix}-{iz}", home, Quaternion.identity, reach, planks + order, k =>
                {
                    k.Box(k.Chance(.3f) ? m.FloorC : _tile, new Vector3(0, -.2f, 0), new Vector3(w - .06f, .4f, d - .06f), .05f); k.Box(m.Slab, new Vector3(0, -.85f, 0), new Vector3(w - (border ? .35f : .05f), 1f, d - (border ? .35f : .05f)), .05f);
                    if (border && k.Chance(.7f)) k.Box(m.Slab, new Vector3(k.Range(-.3f, .3f), k.Range(-2.2f, -1.6f), k.Range(-.3f, .3f)), Vector3.one * k.Range(.6f, 1.1f), .05f);
                    if (x == 0) k.Box(m.CyanDim, new Vector3(-w * .5f + .08f, .015f, 0), new Vector3(.09f, .03f, d * .8f), .01f); if (x == nx - 1) k.Box(m.CyanDim, new Vector3(w * .5f - .08f, .015f, 0), new Vector3(.09f, .03f, d * .8f), .01f);
                    if (z == 0) k.Box(m.CyanDim, new Vector3(0, .015f, -d * .5f + .08f), new Vector3(w * .8f, .03f, .09f), .01f); if (z == nz - 1) k.Box(m.CyanDim, new Vector3(0, .015f, d * .5f - .08f), new Vector3(w * .8f, .03f, .09f), .01f);
                });
            }

        // Gate posts belong to the dock but always stand on the plaza side: dark while it sleeps.
        Vector3 sideways = Vector3.Cross(Vector3.up, outward), gate = Flat(bridge.center) - outward * (planks * length * .5f + .35f);
        foreach (float side in new[] { -1f, 1f })
        {
            var at = gate + sideways * side * (across * .5f + .45f);
            kit.Box(m.Rack, at + Vector3.up * .55f, new Vector3(.5f, 1.1f, .5f), .07f); kit.Box(m.Trim, at + Vector3.up * 1.12f, new Vector3(.58f, .08f, .58f), .02f); kit.Box(m.Cyan, at + Vector3.up * 1.24f, new Vector3(.3f, .16f, .3f), .04f);
            foreach (float face in new[] { -1f, 1f }) kit.Box(m.Cyan, at + new Vector3(0, .6f, face * .26f), new Vector3(.1f, .6f, .03f), .01f);
            Solid(root, "Poste da passagem", root.position + at + Vector3.up * .6f, new Vector3(.5f, 1.2f, .5f), Quaternion.identity);
        }
        kit.Flush(Child(root, "Passagem"));
        spec.Furnish?.Invoke(build);

        // Ground of the dock and its own rail, all under one object the dock switches on when the last block lands.
        foreach (var r in new[] { spec.Floor, spec.Bridge }) Solid(build.Ground, "Piso", new Vector3(r.center.x, -.5f, r.center.y), new Vector3(r.width, 1f, r.height), Quaternion.identity);
        foreach (var (a, b) in Edges(new[] { spec.Floor, spec.Bridge }, new[] { spec.Floor, spec.Bridge }.Concat(Deck).ToArray())) Rail(build.Ground, a, b);
        Vector3 entry = Flat(bridge.center) - outward * (bridgeLength * .5f);
        var barrier = Child(root, "Barreira"); float span = Mathf.Max(across, wide * 2f) + .1f;
        Solid(barrier, "Parede da ponta", root.position + entry + outward * .25f + Vector3.up, eastWest ? new Vector3(.5f, 2f, span) : new Vector3(span, 2f, .5f), Quaternion.identity);
        var wall = barrier.GetChild(0); var footprint = new[] { floor, bridge };
        var cuts = footprint.Select(r =>
        {
            var cut = Child(barrier, "Recorte do NavMesh").gameObject.AddComponent<NavMeshObstacle>(); cut.shape = NavMeshObstacleShape.Box;
            cut.carving = true; cut.carveOnlyStationary = false; cut.gameObject.SetActive(false); return cut; // the dock sizes them; open while baking
        }).ToArray();
        wall.gameObject.SetActive(false);
        var back = Child(root, "Ponto de volta"); back.position = spec.Return;

        var glow = ServerCoreKit.PointLight(root, "Luz da doca", Vector3.zero, spec.Light, 0f, 13f);
        var pulse = Child(root, "Pulso elétrico"); var head = _kit.Part("Cabeça do pulso", pulse, _m.CoreInner, g => ServerCoreKit.Crystal(g, .1f, .3f, 0f, .18f, .6f), Vector3.zero, Quaternion.identity).transform;
        head.gameObject.SetActive(false); var arc = Arc(pulse, "Arco do pulso", 14, .11f);
        var path = new[] { -spec.Centre + Vector3.up * .5f, entry + Vector3.up * .5f };

        var dock = root.gameObject.AddComponent<NexusDock>();
        dock.Configure(build.Pieces.OrderBy(p => p.Reach).ToArray(), build.Ground.gameObject, wall, footprint, cuts, ends.ToArray(), agent, back);
        dock.ConfigurePath(entry, outward, across * .5f);
        dock.ConfigureLook(glow, entry + outward * 1.5f + Vector3.up * 3f, new Vector3(0, 3.4f, -.6f), new[] { signal, trail }, path, head, arc);
        return dock;
    }

    /// <summary>The Desconhecido's corner: a console he keeps awake, low racks and a lantern.</summary>
    private static void FurnishUnknown(DockBuild dock)
    {
        var m = dock.M; Quaternion north = Quaternion.identity, east = Quaternion.Euler(0, 90, 0);
        void RackPiece(string name, Vector3 at, Quaternion turn, float height, float order)
        { Piece(dock, name, at, turn, dock.Turn(order), -1, k => k.Rack(Vector3.zero, Quaternion.identity, height, 0f)); Furniture(dock, name, at + Vector3.up * height * .5f, new Vector3(2.15f, height, 1.35f), turn); }
        RackPiece("Rack baixo A", new Vector3(-2.6f, 0, 3.5f), north, 1.5f, .2f); RackPiece("Rack baixo B", new Vector3(-.3f, 0, 3.6f), north, 2f, .35f); RackPiece("Rack baixo C", new Vector3(4.1f, 0, .9f), east, 1.6f, .6f);
        var console = new Vector3(1.7f, 0, 1.5f); var facing = Quaternion.Euler(0, 24, 0);
        Piece(dock, "Console", console, facing, dock.Turn(.75f), -1, k =>
        {
            k.Box(m.Rack, new Vector3(0, .45f, 0), new Vector3(2.2f, .9f, .8f), .08f); k.Box(m.Trim, new Vector3(0, .93f, -.05f), new Vector3(2.35f, .08f, .95f), .03f);
            k.Box(m.Blade, new Vector3(0, 1.03f, -.2f), new Vector3(1.8f, .08f, .5f), .02f, Quaternion.Euler(-14, 0, 0));
            for (int i = 0; i < 9; i++) k.Box(i % 3 == 0 ? m.Cyan : m.CyanDim, new Vector3(-.75f + i * .19f, 1.09f, -.22f), new Vector3(.12f, .04f, .26f), .01f, Quaternion.Euler(-14, 0, 0));
            for (int i = -1; i <= 1; i++) // three screens in an arc
            {
                var turn = Quaternion.Euler(-8, i * 24, 0); var at = new Vector3(i * .82f, 1.75f + (i == 0 ? .14f : 0), .3f - Mathf.Abs(i) * .14f);
                k.Box(m.Rack, at, new Vector3(.8f, .66f, .07f), .03f, turn); k.Box(m.CyanDim, at + turn * new Vector3(0, 0, -.045f), new Vector3(.7f, .56f, .02f), .008f, turn);
                for (int line = 0; line < 4; line++) k.Box(m.Cyan, at + turn * new Vector3(-.3f + (line * .07f + .2f) * .8f, .19f - line * .12f, -.06f), new Vector3(.3f - line % 2 * .1f, .035f, .015f), .005f, turn);
                k.Box(m.Rack, new Vector3(i * .8f, 1.2f, .32f), new Vector3(.07f, .6f, .07f), .02f);
            }
            for (int side = -1; side <= 1; side += 2) k.Box(m.Cyan, new Vector3(side * .95f, .45f, -.41f), new Vector3(.06f, .6f, .03f), .01f);
        });
        Furniture(dock, "Console", console + Vector3.up * .6f, new Vector3(2.3f, 1.2f, .95f), facing);
        Hidden(Piece(dock, "Cabos", Vector3.zero, Quaternion.identity, dock.Turn(.85f), -1, k =>
        {
            k.Tube(m.Cable, .09f, new Vector3(1.2f, .2f, 1.9f), new Vector3(.8f, .08f, 2.9f), new Vector3(.2f, .08f, 2.4f), new Vector3(-.2f, .3f, 3f));
            k.Tube(m.Cable, .08f, new Vector3(2.2f, .2f, 1.8f), new Vector3(2.6f, .08f, 3f), new Vector3(3.6f, .08f, 2.8f), new Vector3(3.8f, .3f, 1.8f));
            k.Tube(m.Cable, .08f, new Vector3(2.4f, .2f, 1.2f), new Vector3(3.2f, .08f, -.6f), new Vector3(1.4f, .08f, -2.6f), new Vector3(3.2f, .08f, -4.2f));
        }));
        var lantern = new Vector3(-3.9f, 0, -3.4f); Piece(dock, "Luminária", lantern, Quaternion.identity, dock.Turn(0f), -1, k => Lantern(k, Vector3.zero, false)); Furniture(dock, "Luminária", lantern + Vector3.up * .7f, new Vector3(.45f, 1.4f, .45f), Quaternion.identity);
        var crate = new Vector3(3.5f, 0, -3f); var askew = Quaternion.Euler(0, 18, 0);
        Piece(dock, "Caixas", crate, askew, dock.Turn(.5f), -1, k =>
        {
            k.Box(m.Blade, new Vector3(0, .4f, 0), new Vector3(1.1f, .8f, .9f), .06f); k.Box(m.Rack, new Vector3(-.1f, 1f, .05f), new Vector3(.7f, .4f, .6f), .05f, Quaternion.Euler(0, 20, 0)); k.Box(m.CyanDim, new Vector3(0, .5f, -.46f), new Vector3(.6f, .06f, .03f), .01f);
        });
        Furniture(dock, "Caixas", crate + Vector3.up * .5f, new Vector3(1.1f, 1f, .9f), askew);
        // He arrives last, on his own lit plate, turned to the bridge and to the camera.
        var spot = new Vector3(-1.1f, 0, .5f);
        Hidden(Piece(dock, "Lugar do Desconhecido", spot, Quaternion.Euler(0, 40, 0), dock.Turn(1f), -1, k => { k.Prism(m.Blade, new Vector3(0, .03f, 0), .82f, .76f, .06f, 8); k.Ring(m.Cyan, new Vector3(0, .062f, 0), .62f, 24, .05f, 1f); }));
        Furniture(dock, "Desconhecido", spot + Vector3.up, new Vector3(.8f, 2f, .8f), Quaternion.identity);
        // Terminal on: a shard turning over the console. The dock brings the emitter; NexusUpgradeTerminal lights the shard.
        var emitter = Hidden(Piece(dock, "Projeção do terminal", console, facing, dock.Turn(1f), -1, k => { k.Box(m.Rack, new Vector3(0, 2.24f, .36f), new Vector3(.5f, .16f, .3f), .04f); k.Box(m.Cyan, new Vector3(0, 2.33f, .36f), new Vector3(.34f, .04f, .18f), .01f); }));
        var shard = Prop("Terminal ligado", emitter.Part, new Vector3(0, 2.62f, .36f), Quaternion.identity, () =>
        {
            _kit.Batch(m.Cyan).Loft(new Vector3(0, .16f, 0), Quaternion.identity, 4, (-.26f, .02f), (0f, .2f), (.34f, .02f)); _kit.Ring(m.Cyan, new Vector3(0, .16f, 0), .38f, 16, .04f, .5f);
        });
        Floats(shard, 40f, .05f); ServerCoreKit.PointLight(shard, "Luz do terminal", new Vector3(0, .1f, -.8f), new Color(.3f, .92f, 1f), 1.2f, 3f);
    }

    private static NexusDockPiece Piece(DockBuild dock, string name, Vector3 home, Quaternion turn, float reach, int stretch, Action<ServerCoreKit> draw)
    {
        var kit = dock.Kit; draw(kit);
        var (mesh, materials) = Combine(kit, name);
        var block = Child(dock.Root, name); block.gameObject.layer = 2; block.localPosition = home; block.localRotation = turn;
        block.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; block.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
        // Absent: a slow cloud beyond the dock. Signal: almost in place, sunk and crooked.
        Vector3 away = dock.Root.position.normalized; float drop = kit.Range(1.8f, 5.5f);
        var cloud = away * kit.Range(-1.5f, 5.5f) + Vector3.Cross(Vector3.up, away) * kit.Range(-6f, 6f) + Vector3.down * drop;
        // Furniture waits above its place, so it comes down onto the floor instead of rising through it.
        var near = home * 1.22f + away * kit.Range(.3f, .9f) + Vector3.up * (stretch < 0 ? kit.Range(.3f, 1f) : -kit.Range(.5f, 1.5f));
        var piece = new NexusDockPiece
        {
            Part = block, Reach = reach, Stretch = stretch, Mounted = new NexusDockPose(home, turn),
            Absent = new NexusDockPose(cloud, turn * Quaternion.Euler(kit.Range(-38, 38), kit.Range(-60, 60), kit.Range(-38, 38)), .85f),
            Signal = new NexusDockPose(near, turn * Quaternion.Euler(kit.Range(-13, 13), kit.Range(-14, 14), kit.Range(-13, 13)))
        };
        dock.Pieces.Add(piece); return piece;
    }

    /// <summary>What the kit holds as one saved mesh, one submesh per material: dozens of transforms to move, not hundreds. Empties the kit.</summary>
    private static (Mesh mesh, Material[] materials) Combine(ServerCoreKit kit, string name)
    {
        var materials = kit.Batches.Keys.ToArray(); var parts = kit.Batches.Values.Select(g => new CombineInstance { mesh = g.ToMesh(name), transform = Matrix4x4.identity }).ToArray();
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(parts, false, false);
        foreach (var part in parts) Object.DestroyImmediate(part.mesh);
        ((Dictionary<Material, ServerCoreGeometry>)kit.Batches).Clear(); return (SaveMesh(mesh), materials);
    }

    private static NexusDockPiece Hidden(NexusDockPiece piece) { piece.Absent = piece.Signal = new NexusDockPose(piece.Mounted.Position, piece.Mounted.Rotation, 0f); return piece; }

    private static void Furniture(DockBuild dock, string name, Vector3 local, Vector3 size, Quaternion turn) => Solid(dock.Ground, name, dock.Root.position + local, size, turn);

    private static ServerCorePalette WithGlow(ServerCorePalette from, Material signal, Material trail) => new ServerCorePalette
    {
        FloorA = from.FloorA, FloorB = from.FloorB, FloorC = from.FloorC, FloorFight = from.FloorFight, Slab = from.Slab, Rack = from.Rack, Blade = from.Blade, Trim = from.Trim, Cable = from.Cable, Tower = from.Tower,
        Cyan = signal, CyanDim = trail, Magenta = from.Magenta, MagentaDark = from.MagentaDark, Core = from.Core, CoreInner = from.CoreInner, Strip = from.Strip, Arc = from.Arc, Barrier = from.Barrier
    };

    // ---------------------------------------------------------------- collision, navigation, light
    private static void BuildColliders(Transform room)
    {
        var root = Child(room, "Colisão");
        Solid(root, "Piso da praça", new Vector3(Plaza.center.x, -.5f, Plaza.center.y), new Vector3(Plaza.width, 1f, Plaza.height), Quaternion.identity);
        Solid(root, "Piso da travessia", new Vector3(0, -.5f, (Plaza.yMax + Crossing.yMax) * .5f), new Vector3(Crossing.width, 1f, Crossing.yMax - Plaza.yMax), Quaternion.identity);
        foreach (var r in Annexes) Solid(root, "Piso", new Vector3(r.center.x, -.5f, r.center.y), new Vector3(r.width, 1f, r.height), Quaternion.identity);
        foreach (var (name, centre, size, turn) in Solids) Solid(root, name, centre, size, turn);
        // Invisible rail all around, open only where a dock connects; there the dock's own barrier takes over.
        foreach (var (a, b) in Edges(Fixed, Fixed.Concat(Docks.Select(d => d.Bridge)).ToArray())) Rail(root, a, b);
    }

    private static void Rail(Transform parent, Vector3 a, Vector3 b)
    {
        // Edges() lists each side with the void on the left of a -> b.
        Vector3 along = (b - a).normalized, outward = Vector3.Cross(along, Vector3.up) * .25f; float length = Vector3.Distance(a, b);
        Solid(parent, "Limite", (a + b) * .5f + outward + Vector3.up, Mathf.Abs(along.x) > .5f ? new Vector3(length, 2f, .5f) : new Vector3(.5f, 2f, length), Quaternion.identity);
    }

    private static void BakeNavigation(Transform room)
    {
        Physics.SyncTransforms();
        // Tiles are cut from the surface's own origin, and a tile corner is a vertex the player's NavMesh ray stops at
        // (edge with zero normal). With the origin far outside and one big tile, no seam crosses the plaza.
        var surface = Child(room, "Navegação").gameObject.AddComponent<NavMeshSurface>(); surface.transform.position = NavigationOrigin;
        surface.collectObjects = CollectObjects.All; surface.layerMask = 1 << LayerMask.NameToLayer("Ground");
        surface.overrideTileSize = true; surface.tileSize = NavigationTile;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.ignoreNavMeshObstacle = true; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Nexus plaza navigation bake failed.");
        string path = Art + "/Navegação.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        FirstSectorBuilder.ValidatePaths(Arrival, new[] { PortalPoint + Vector3.back * 1.8f, new Vector3(-10, 0, -8), new Vector3(10.5f, 0, 5), new Vector3(-22, 0, .2f), new Vector3(-17, 0, 3.6f), new Vector3(-29, 0, 10), new Vector3(-28, 0, 7), new Vector3(-14.5f, 0, -13.4f), new Vector3(-18.6f, 0, -16.5f), TerminalAt }.Concat(Docks.Select(d => d.Centre + new Vector3(-2.5f, 0, -1.5f))).ToArray());
        var broken = FindFalseEdges(out int rays);
        if (broken.Count > 0) throw new InvalidOperationException($"Nexus plaza NavMesh has {broken.Count} false edges in {rays} rays: " + string.Join("; ", broken.Take(8)));
        Debug.Log("NEXUS_PLAZA_NAVIGATION_CLEAN: " + rays + " rays");
    }

    private static readonly Vector3 NavigationOrigin = new Vector3(-41.3f, 0, -37.7f);
    private const int NavigationTile = 1024; // voxels: about 170 m

    /// <summary>
    /// Sweeps the walkable area with 1 m rays from a 0.25 m grid (so whole and half coordinates are crossed) in eight
    /// directions. A ray that stops away from any real border, with its destination on the NavMesh, is a false edge.
    /// Works on the NavMesh as it is now, so it can also be called in Play Mode with a dock absent.
    /// </summary>
    public static List<string> FindFalseEdges(out int rays)
    {
        rays = 0; var broken = new List<string>(); const float step = .25f;
        foreach (var area in Fixed.Concat(Docks.SelectMany(d => new[] { d.Floor, d.Bridge })))
            for (float x = area.xMin; x <= area.xMax; x += step)
                for (float z = area.yMin; z <= area.yMax; z += step)
                {
                    if (!OnNavMesh(new Vector3(x, 0, z), out var from)) continue;
                    for (int i = 0; i < 8; i++)
                    {
                        var way = new Vector3(i % 4 == 2 ? 0 : i > 2 && i < 6 ? -1 : 1, 0, i % 4 == 0 ? 0 : i < 4 ? 1 : -1);
                        if (!OnNavMesh(from + way, out var to)) continue;
                        rays++;
                        if (!NavMesh.Raycast(from, to, out var hit, NavMesh.AllAreas)) continue;
                        bool border = NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) && edge.distance < .05f;
                        if (!border) broken.Add($"{from:F2} -> {to:F2} at {hit.position:F3}");
                    }
                }
        return broken;
    }

    private static bool OnNavMesh(Vector3 point, out Vector3 on)
    {
        bool found = NavMesh.SamplePosition(point, out var hit, .3f, NavMesh.AllAreas); on = hit.position;
        return found && new Vector2(on.x - point.x, on.z - point.z).sqrMagnitude < .0001f;
    }

    private static void BuildLight(Transform room)
    {
        var key = Sun(room, "Luz principal", _style.KeyAngles, _style.KeyColor, _style.KeyIntensity); key.shadows = LightShadows.Soft; key.shadowStrength = _style.KeyShadow;
        Sun(room, "Luz de recorte", _style.RimAngles, _style.RimColor, _style.RimIntensity).cullingMask = ~(1 << 2);
        ServerCoreKit.PointLight(room, "Luz da chegada", new Vector3(0, 4.2f, -5.4f), new Color(1f, .87f, .78f), 34f, 11f);
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.skybox = null;
        RenderSettings.ambientSkyColor = _style.Sky; RenderSettings.ambientEquatorColor = _style.Equator; RenderSettings.ambientGroundColor = _style.Ground;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = _style.Fog; RenderSettings.fogStartDistance = _style.FogRange.x; RenderSettings.fogEndDistance = _style.FogRange.y;
        ((GameObject)PrefabUtility.InstantiatePrefab(_style.Atmosphere, room.gameObject.scene)).transform.SetParent(room, false);
    }

    private static Light Sun(Transform parent, string name, Vector3 angles, Color color, float intensity)
    { var light = Child(parent, name).gameObject.AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(angles); light.color = color; light.intensity = intensity; return light; }

    private static void BuildTestKey(NexusDock dock, string resident)
    {
        var canvas = new GameObject("Protótipo - tecla da doca", typeof(Canvas), typeof(CanvasScaler)); canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; canvas.GetComponent<Canvas>().sortingOrder = 40;
        var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        var plate = new GameObject("Fundo", typeof(RectTransform)).AddComponent<Image>(); plate.transform.SetParent(canvas.transform, false); plate.raycastTarget = false; plate.color = new Color(.01f, .025f, .045f, .78f);
        var back = plate.rectTransform; back.anchorMin = back.anchorMax = back.pivot = new Vector2(0, 1); back.anchoredPosition = new Vector2(20, -20); back.sizeDelta = new Vector2(690, 52);
        var label = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>(); label.transform.SetParent(canvas.transform, false);
        var rect = label.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(36, -32); rect.sizeDelta = new Vector2(720, 40);
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath); label.fontSize = 24; label.color = new Color(.8f, .93f, 1f, .92f); label.raycastTarget = false; label.text = "T";
        canvas.AddComponent<NexusDockTestKey>().Configure(dock, resident, label);
    }

    // ---------------------------------------------------------------- helpers
    private static float Range(float a, float b) => _kit.Range(a, b);
    private static bool Chance(float p) => _kit.Chance(p);
    private static float Snap(float v) => Mathf.Round(v / .12f) * .12f;
    private static void Box(Material material, Vector3 centre, Vector3 size, float bevel, Quaternion? turn = null) => _kit.Box(material, centre, size, bevel, turn);
    private static Vector3 Flat(Vector2 p) => new Vector3(p.x, 0, p.y);
    private static Rect Local(Rect r, Vector3 origin) => new Rect(r.x - origin.x, r.y - origin.z, r.width, r.height);
    private static float Distance(Rect r, float x, float z) => new Vector2(Mathf.Max(r.xMin - x, 0, x - r.xMax), Mathf.Max(r.yMin - z, 0, z - r.yMax)).magnitude;
    private static bool ReservedForDocks(float x, float z, float margin) => Docks.Any(d => Distance(d.Floor, x, z) < margin || Distance(d.Bridge, x, z) < margin) || Annexes.Any(r => Distance(r, x, z) < margin);
    private static float EdgeDistance(float x, float z) => Edges(Deck, Deck).Min(e => { var ab = e.b - e.a; var p = new Vector3(x, 0, z); return Vector3.Distance(p, e.a + ab * Mathf.Clamp01(Vector3.Dot(p - e.a, ab) / ab.sqrMagnitude)); });

    private static Transform Child(Transform parent, string name) { var child = new GameObject(name).transform; child.SetParent(parent, false); return child; }

    private static void EdgeLight(ServerCoreKit kit, Material material, Vector3 a, Vector3 b)
    {
        float length = Vector3.Distance(a, b); Vector3 along = (b - a) / length;
        for (float t = .3f; t < length - .3f; t += 1f)
            if (kit.Chance(.85f)) kit.Box(material, a + along * (t + .4f) + Vector3.up * .015f, Mathf.Abs(along.x) > .5f ? new Vector3(.8f, .03f, .09f) : new Vector3(.09f, .03f, .8f), .01f);
    }

    /// <summary>Sides of <paramref name="of"/> that do not touch another rectangle of <paramref name="joined"/>, clockwise seen from above.</summary>
    private static List<(Vector3 a, Vector3 b)> Edges(Rect[] of, Rect[] joined)
    {
        var edges = new List<(Vector3, Vector3)>(); const float step = .5f;
        foreach (var r in of)
        {
            var corners = new[] { new Vector3(r.xMin, 0, r.yMin), new Vector3(r.xMin, 0, r.yMax), new Vector3(r.xMax, 0, r.yMax), new Vector3(r.xMax, 0, r.yMin) };
            for (int side = 0; side < 4; side++)
            {
                Vector3 a = corners[side], b = corners[(side + 1) % 4], along = (b - a).normalized, outward = Vector3.Cross(along, Vector3.up); float length = Vector3.Distance(a, b), from = -1;
                for (float t = 0; t <= length + .01f; t += step)
                {
                    var probe = a + along * (t + step * .5f) + outward * .05f;
                    bool open = t < length - .01f && !joined.Any(j => probe.x > j.xMin && probe.x < j.xMax && probe.z > j.yMin && probe.z < j.yMax);
                    if (open && from < 0) from = t;
                    if (!open && from >= 0) { edges.Add((a + along * from, a + along * t)); from = -1; }
                }
            }
        }
        return edges;
    }

    private static void Solid(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion turn)
    {
        var solid = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") }; solid.transform.SetParent(parent, false);
        solid.transform.SetPositionAndRotation(centre, turn); solid.AddComponent<BoxCollider>().size = size;
    }

    private static void CreateMaterials()
    {
        _tile = Toon("Piso da praça", new Color(.235f, .3f, .355f)); _tileLight = Toon("Piso claro", new Color(.29f, .36f, .41f));
        _tileWarm = Toon("Piso da chegada", new Color(.47f, .42f, .4f)); _seat = Toon("Assento", new Color(.52f, .4f, .38f));
        _warm = Toon("Luz de leitura", new Color(.95f, .9f, .84f), new Color(1.15f, 1.02f, .9f));
        _leaf = Toon("Folha de dados", new Color(.3f, .74f, .6f), new Color(.05f, .34f, .24f)); _leafDark = Toon("Folha de dados escura", new Color(.12f, .4f, .36f), new Color(0f, .05f, .04f));
        _asleep = Toon("Bloco adormecido", new Color(.1f, .145f, .19f)); _asleepGrey = Toon("Bloco adormecido cinza", new Color(.17f, .17f, .175f));
        _membrane = Toon("Membrana do portal", new Color(.05f, .26f, .36f), new Color(.02f, .3f, .46f), opacity: .72f); _ripple = Toon("Onda do portal", new Color(.1f, .4f, .5f), new Color(.2f, 1.4f, 1.8f));
    }

    private static Material Toon(string name, Color color, Color emission = default, float outline = 0f, float opacity = 1f)
    {
        string path = Art + "/" + name + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = new Material(Shader.Find("Tech Guy/Illustrated Toon")); AssetDatabase.CreateAsset(material, path); }
        material.SetColor("_BaseColor", color); material.SetColor("_EmissionColor", emission); material.SetFloat("_OutlineWidth", outline);
        material.SetColor("_ShadowColor", new Color(.36f, .5f, .66f)); material.SetColor("_HighlightColor", new Color(.98f, 1.05f, 1.08f));
        material.SetColor("_OutlineColor", new Color(.008f, .02f, .035f)); material.SetFloat("_PigmentStrength", .1f); material.SetFloat("_OcclusionOpacity", opacity);
        material.enableInstancing = true; EditorUtility.SetDirty(material); return material;
    }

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
