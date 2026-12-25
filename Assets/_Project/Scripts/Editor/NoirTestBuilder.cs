using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Review scene of the noir (Etapa 8): the rooms listed in <see cref="NoirTuning"/>, one after the other along z. Player and
/// camera are copies from FirstSector; the scene never enters the build list and no shipped asset is edited.
/// </summary>
public static class NoirTestBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/NoirTest.unity";
    private const string Support = "Assets/_Project/Scenes/Review/NoirTest";
    private const string TuningPath = Support + "/NoirTuning.asset";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string Archetypes = "Assets/_Project/Prefabs/EnemyArchetypes/";
    private const string Menu = "Tech Guy/Protótipo/Noir/";
    private const float WallHeight = 3f;
    private const string ArtMenu = "Tech Guy/Noir/Gerar arte";

    [MenuItem(Menu + "Jogar teste", priority = 0)]
    public static void Play()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ScenePath)) Build();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(Menu + "Ajustar números", priority = 1)]
    public static void SelectTuning() { Selection.activeObject = Tuning(); EditorGUIUtility.PingObject(Selection.activeObject); }

    [MenuItem(Menu + "Reconstruir cena", priority = 20)]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var tuning = Tuning();
        if (tuning.rooms.Length == 0) throw new InvalidOperationException("NoirTuning has no rooms.");
        if (!Resources.Load<NoirStyle>(NoirStyle.ResourcePath)) EditorApplication.ExecuteMenuItem(ArtMenu);
        if (!Resources.Load<NoirStyle>(NoirStyle.ResourcePath)) throw new InvalidOperationException("Noir art is missing. Run " + ArtMenu + ".");

        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        foreach (var moved in new[] { player, camera.gameObject }) SceneManager.MoveGameObjectToScene(moved, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);
        // Opening a scene unloads assets that only this method still holds: read them again, or the rooms keep a dead reference.
        tuning = Tuning();
        // Sky, moon and volume; the ambient goes to the active scene, so only after it is this one.
        NoirRoomArt.Atmosphere(null, camera);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        var actor = player.GetComponent<PlayerActor>();
        var centres = Centres(tuning);
        Vector3 start = centres[0] + Vector3.back * (tuning.rooms[0].size.y * .5f - tuning.entranceDepth - .5f);
        SetUpPlayer(player, camera, start);
        BuildGround(tuning, centres, start);
        var encounters = new NoirRoomEncounter[centres.Length];
        for (int i = 0; i < centres.Length; i++) encounters[i] = BuildRoom(tuning, i, centres[i], actor);
        new GameObject("Teste do noir").AddComponent<NoirTest>().Configure(actor, encounters);
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // what plays is what was saved
        Debug.Log("NOIR_TEST_BUILT: " + ScenePath);
    }

    // ------------------------------------------------------------------ data

    internal static NoirTuning Tuning()
    {
        var tuning = AssetDatabase.LoadAssetAtPath<NoirTuning>(TuningPath);
        if (tuning) return tuning; // Keeps what was tuned in the Inspector.
        Directory.CreateDirectory(Support); AssetDatabase.Refresh();
        tuning = ScriptableObject.CreateInstance<NoirTuning>();
        tuning.enemySettings = Require<NoirEnemySettings>("Assets/_Project/ScriptableObjects/Enemies/NoirEnemySettings.asset");
        tuning.bossSettings = Require<AcendedorSettings>("Assets/_Project/ScriptableObjects/Enemies/AcendedorSettings.asset");
        tuning.rooms = new[]
        {
            new NoirRoomData
            {
                name = "Fio na poça", kind = NoirRoomKind.Ordinary, size = new Vector2(30, 24),
                lamps = new[] { new Vector3(-11, 0, 7), new Vector3(11, 0, 7), new Vector3(-11, 0, -7), new Vector3(11, 0, -7) },
                puddles = new[] { new NoirRoomData.Puddle { point = new Vector3(0, 0, 1), yaw = 90, width = 4, length = 9, startOffset = 0 } },
                covers = new[]
                {
                    new NoirRoomData.Cover { point = new Vector3(-8, 0, 1), size = new Vector3(2, 2, 2) },
                    new NoirRoomData.Cover { point = new Vector3(8, 0, 1), size = new Vector3(2, 2, 2) }
                },
                enemies = new[]
                {
                    Group("Heavy", new Vector3(0, 0, 8)), Group("Charger", new Vector3(-6, 0, 7)),
                    Group("Grunt", new Vector3(-3, 0, 5), new Vector3(3, 0, 5)), Group("Shooter", new Vector3(9, 0, 9)),
                    Group("Swarm", new Vector3(5, 0, 7), new Vector3(6.2f, 0, 6), new Vector3(6.2f, 0, 8))
                }
            },
            new NoirRoomData
            {
                name = "Blecaute", kind = NoirRoomKind.Blackout, size = new Vector2(30, 24),
                // 9 m or more apart: the lights never touch, so there is always shadow between two lamps.
                lamps = new[] { new Vector3(-7, 0, -2), new Vector3(7, 0, -2), new Vector3(0, 0, 6) },
                enemies = new[]
                {
                    Group("Grunt", new Vector3(-6, 0, 4), new Vector3(0, 0, 2), new Vector3(6, 0, 4)),
                    Group("Shooter", new Vector3(-10, 0, 9), new Vector3(10, 0, 9)),
                    Group("Swarm", new Vector3(-2, 0, 9.5f), new Vector3(-1, 0, 10.5f), new Vector3(0, 0, 9.5f), new Vector3(1, 0, 10.5f), new Vector3(2, 0, 9.5f))
                }
            },
            new NoirRoomData
            {
                // One tram each way between the door and the enemies: both sides have to cross them. 3 m of safe floor lie
                // between the tracks, and the clocks differ so the gaps to cross keep changing.
                name = "Bonde", kind = NoirRoomKind.Ordinary, size = new Vector2(30, 24), lamps = Corners(11, 8),
                trams = new[]
                {
                    new NoirRoomData.Track { point = new Vector3(0, 0, -4), yaw = 90, length = 30, firstWarning = 5, interval = 13 },
                    new NoirRoomData.Track { point = new Vector3(0, 0, 2), yaw = 270, length = 30, firstWarning = 9, interval = 9.5f }
                },
                covers = new[]
                {
                    new NoirRoomData.Cover { point = new Vector3(-7, 0, 6.5f), size = new Vector3(3, 1.6f, 1.5f) },
                    new NoirRoomData.Cover { point = new Vector3(7, 0, -8.5f), size = new Vector3(3, 1.6f, 1.5f) }
                },
                enemies = new[]
                {
                    Group("Rush", new Vector3(-3, 0, 6), new Vector3(0, 0, 7), new Vector3(3, 0, 6)),
                    Group("Grunt", new Vector3(-10.5f, 0, 5.5f), new Vector3(10.5f, 0, 5.5f)),
                    Group("Bomber", new Vector3(5, 0, 9)), Group("SpreadShooter", new Vector3(-5, 0, 9))
                }
            },
            new NoirRoomData
            {
                // Falls along x over the middle of the room, away from who strikes the base.
                name = "Letreiro", kind = NoirRoomKind.Ordinary, size = new Vector2(28, 24), lamps = Corners(10, 7),
                signs = new[] { new NoirRoomData.Sign { point = new Vector3(-4.5f, 0, 0), landing = new Vector3(4, 0, 0) } },
                covers = new[] { new NoirRoomData.Cover { point = new Vector3(6, 0, -2), size = new Vector3(2, 2, 2) } },
                enemies = new[]
                {
                    Group("ShieldSupport", new Vector3(0, 0, 8)), Group("Sniper", new Vector3(9, 0, 9)), Group("Charger", new Vector3(-7, 0, 7)),
                    Group("Rush", new Vector3(3, 0, 6)),
                    Group("Swarm", new Vector3(-2, 0, 4), new Vector3(-1, 0, 5), new Vector3(0, 0, 4), new Vector3(1, 0, 5), new Vector3(2, 0, 4))
                }
            },
            new NoirRoomData
            {
                name = "Blecaute 2", kind = NoirRoomKind.Blackout, size = new Vector2(32, 24), lamps = Corners(8, 4.5f),
                enemies = new[]
                {
                    Group("Grunt", NoirEnemyRole.LampHelper, new Vector3(0, 0, 8)), Group("Grunt", new Vector3(-4, 0, 1)),
                    Group("Shooter", new Vector3(-12, 0, 9), new Vector3(12, 0, 9)), Group("SpreadShooter", new Vector3(0, 0, 10.5f)),
                    Group("Rush", new Vector3(4, 0, 1), new Vector3(0, 0, 3))
                }
            },
            new NoirRoomData
            {
                name = "O Acendedor", kind = NoirRoomKind.Boss, size = new Vector2(34, 28), lamps = Corners(9, 6),
                enemies = new[] { Group("Heavy", NoirEnemyRole.Boss, new Vector3(0, 0, 5)) }
            }
        };
        AssetDatabase.CreateAsset(tuning, TuningPath);
        return tuning;
    }

    private static Vector3[] Corners(float x, float z) => new[] { new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(-x, 0, -z), new Vector3(x, 0, -z) };

    private static NoirRoomData.EnemyGroup Group(string archetype, params Vector3[] spots) => Group(archetype, NoirEnemyRole.Common, spots);

    private static NoirRoomData.EnemyGroup Group(string archetype, NoirEnemyRole role, params Vector3[] spots)
        => new NoirRoomData.EnemyGroup { role = role, prefab = Require<GameObject>(Archetypes + archetype + ".prefab"), spots = spots };

    private static Vector3[] Centres(NoirTuning tuning)
    {
        var centres = new Vector3[tuning.rooms.Length]; float z = 0f;
        for (int i = 1; i < centres.Length; i++)
        {
            z += tuning.rooms[i - 1].size.y * .5f + tuning.passageLength + tuning.rooms[i].size.y * .5f;
            centres[i] = Vector3.forward * z;
        }
        return centres;
    }

    // ------------------------------------------------------------------ scene

    internal static void SetUpPlayer(GameObject player, Camera camera, Vector3 start)
    {
        player.name = "Player - Dante"; player.SetActive(true);
        player.transform.SetPositionAndRotation(start + Vector3.up * .1f, Quaternion.identity);
        var actor = player.GetComponent<PlayerActor>(); actor.healthBar = actor.manaBar = null;
        camera.name = "Câmera do teste";
        camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>().m_Target = player.transform;
        camera.transform.position = player.transform.position + new Vector3(0, 16, -16); camera.transform.LookAt(player.transform);
        var controls = new SerializedObject(player.GetComponent<CharControlScript>());
        controls.FindProperty("mainCamera").objectReferenceValue = camera;
        controls.FindProperty("_directKeyboardMovement").boolValue = true;
        controls.ApplyModifiedPropertiesWithoutUndo();
    }

    // Everything solid of every room under one surface; the doors stay outside it and cut it at runtime.
    private static void BuildGround(NoirTuning tuning, Vector3[] centres, Vector3 start)
    {
        var ground = new GameObject("Colisores").transform;
        var targets = new List<Vector3>();
        for (int i = 0; i < centres.Length; i++)
        {
            var data = tuning.rooms[i]; Vector3 c = centres[i]; float x = data.size.x * .5f, z = data.size.y * .5f;
            Solid(ground, "Piso", c + Vector3.down * .25f, new Vector3(data.size.x, .5f, data.size.y));
            foreach (int side in new[] { -1, 1 })
            {
                Solid(ground, "Parede", c + new Vector3(side * (x + .25f), WallHeight * .5f, 0), new Vector3(.5f, WallHeight, data.size.y + 1f));
                bool open = side < 0 ? i > 0 : i < centres.Length - 1;
                float edge = side * (z + .25f);
                if (!open) { Solid(ground, "Parede", c + new Vector3(0, WallHeight * .5f, edge), new Vector3(data.size.x, WallHeight, .5f)); continue; }
                float piece = x - tuning.doorWidth * .5f;
                foreach (int half in new[] { -1, 1 })
                    Solid(ground, "Parede", c + new Vector3(half * (x - piece * .5f), WallHeight * .5f, edge), new Vector3(piece, WallHeight, .5f));
            }
            foreach (var cover in data.covers)
                NoirRoomArt.Cover(Solid(ground, "Cobertura", c + cover.point + Vector3.up * cover.size.y * .5f, cover.size).transform, Vector3.zero, cover.size);
            // Thin enough for the lamplighter's helper to stand beside it.
            foreach (var lamp in data.lamps) { Post(ground, "Base do poste", c + lamp, .2f); targets.Add(c + lamp + Vector3.back * 1.2f); }
            foreach (var sign in data.signs) Post(ground, "Base do letreiro", c + sign.point, .3f);
            targets.AddRange(data.enemies.SelectMany(g => g.spots).Select(spot => c + spot));
            if (i == 0) continue;
            targets.Add(c + Vector3.back * (z - tuning.entranceDepth - .5f));
            Vector3 middle = c + Vector3.back * (z + tuning.passageLength * .5f);
            Solid(ground, "Piso da passagem", middle + Vector3.down * .25f, new Vector3(tuning.doorWidth, .5f, tuning.passageLength));
            foreach (int side in new[] { -1, 1 })
                Solid(ground, "Parede", middle + new Vector3(side * (tuning.doorWidth * .5f + .25f), WallHeight * .5f, 0), new Vector3(.5f, WallHeight, tuning.passageLength));
        }
        // Tiles start at the surface's own position. Where four of them met on x = 0 Dante stopped dead walking straight
        // through a door, so the tiles are large and their corners stay outside the rooms.
        var navigation = new GameObject("Navegação").transform; navigation.position = new Vector3(-80f, 0f, -16f);
        ground.SetParent(navigation, true);
        var surface = navigation.gameObject.AddComponent<NavMeshSurface>(); surface.overrideTileSize = true; surface.tileSize = 1024;
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Noir test navigation bake failed.");
        string path = Support + "/Navigation.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        FirstSectorBuilder.ValidatePaths(start, targets.ToArray());
    }

    private static NoirRoomEncounter BuildRoom(NoirTuning tuning, int index, Vector3 centre, PlayerActor player)
    {
        var data = tuning.rooms[index];
        var root = new GameObject(data.name).transform; root.position = centre;
        var lamps = data.lamps.Select((point, i) =>
        {
            var lamp = new GameObject("Poste " + (i + 1)).AddComponent<NoirLamp>(); lamp.transform.SetParent(root, false); lamp.transform.localPosition = point;
            lamp.Configure(tuning.lampRadius); lamp.gameObject.AddComponent<NoirLampVisual>().Configure(lamp); return lamp;
        }).ToArray();
        // Same warning, damage and clock as the electric strip of the server core: 1 s, 30 on Dante, 60 on enemies.
        var hazards = new List<MonoBehaviour>();
        hazards.AddRange(data.puddles.Select(p => NoirRoomArt.Puddle(root, p.point, p.yaw, p.width, p.length, p.startOffset)));
        hazards.AddRange(data.trams.Select(track => Tram(root, tuning, track)));
        hazards.AddRange(data.signs.Select(sign => Sign(root, tuning, sign)));
        int kinds = (data.puddles.Length > 0 ? 1 : 0) + (data.trams.Length > 0 ? 1 : 0) + (data.signs.Length > 0 ? 1 : 0);
        if (kinds > (data.kind == NoirRoomKind.Ordinary ? 1 : 0)) Debug.LogWarning("Noir room with too many hazards: " + data.name);
        WarnAboutTracks(tuning, data);
        float z = data.size.y * .5f + .25f;
        bool first = index == 0, last = index == tuning.rooms.Length - 1;
        // The near door stays low: it stands between the camera and Dante.
        var entrance = first ? null : Door(root, "Porta de entrada", -z, tuning.doorWidth, 1.1f);
        var exit = last ? null : Door(root, "Porta de saída", z, tuning.doorWidth, WallHeight);
        var art = NoirRoomArt.Dress(root, data.size, first ? 0f : tuning.doorWidth, last ? 0f : tuning.doorWidth);
        NoirRoomArt.Rain(root, data.size);
        if (!first)
        {
            var passage = new GameObject("Passagem").transform; passage.SetParent(root, false);
            passage.localPosition = Vector3.back * (data.size.y + tuning.passageLength) * .5f;
            NoirRoomArt.Passage(passage, new Vector2(tuning.doorWidth, tuning.passageLength - 1.2f)); // each room paves .6 m past its edge
        }
        var encounter = root.gameObject.AddComponent<NoirRoomEncounter>();
        encounter.Configure(player, tuning, index, lamps, hazards.ToArray(), entrance, exit, art);
        return encounter;
    }

    // ------------------------------------------------------------------ tram and sign: rule plus its look

    private static NoirTram Tram(Transform root, NoirTuning tuning, NoirRoomData.Track data)
    {
        var tram = new GameObject("Bonde").AddComponent<NoirTram>(); tram.transform.SetParent(root, false);
        tram.transform.localPosition = data.point; tram.transform.localRotation = Quaternion.Euler(0, data.yaw, 0);
        tram.Configure(tuning, data.length, data.firstWarning, data.interval);
        tram.gameObject.AddComponent<NoirTramLook>().Configure(tram);
        return tram;
    }

    // For any point, angle and length: nobody starts on a track and the shove of one tram never ends on another track.
    private static void WarnAboutTracks(NoirTuning tuning, NoirRoomData data)
    {
        float side = tuning.tram.width * .5f, landing = side + tuning.tram.pushMargin;
        Vector3 start = Vector3.back * (data.size.y * .5f - tuning.entranceDepth - .5f);
        for (int i = 0; i < data.trams.Length; i++)
        {
            var track = data.trams[i]; var turn = Quaternion.Euler(0, track.yaw, 0);
            if (data.enemies.SelectMany(g => g.spots).Append(start).Any(spot => OnTrack(track, spot, landing)))
                Debug.LogWarning($"Noir room {data.name}: somebody starts on tram track {i + 1} or right beside it.");
            for (int other = 0; other < data.trams.Length; other++)
            {
                if (other == i) continue;
                bool meets = false;
                for (float z = -track.length * .5f; z <= track.length * .5f && !meets; z += .5f)
                    foreach (int s in new[] { -1, 1 }) meets |= OnTrack(data.trams[other], track.point + turn * new Vector3(s * landing, 0, z), side);
                if (meets) Debug.LogWarning($"Noir room {data.name}: the shove of tram {i + 1} ends on track {other + 1}.");
            }
        }
    }

    private static bool OnTrack(NoirRoomData.Track track, Vector3 point, float side)
    {
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(0, track.yaw, 0)) * (point - track.point);
        return Mathf.Abs(local.x) <= side && Mathf.Abs(local.z) <= track.length * .5f;
    }

    private static NoirSign Sign(Transform root, NoirTuning tuning, NoirRoomData.Sign data)
    {
        var sign = new GameObject("Letreiro").AddComponent<NoirSign>(); sign.transform.SetParent(root, false); sign.transform.localPosition = data.point;
        sign.Configure(tuning, data.landing);
        sign.gameObject.AddComponent<NoirSignLook>().Configure(sign);
        return sign;
    }

    private static void Post(Transform parent, string name, Vector3 position, float radius)
    {
        var post = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") }; post.transform.SetParent(parent, false); post.transform.position = position;
        var collider = post.AddComponent<CapsuleCollider>(); collider.radius = radius; collider.height = 3f; collider.center = Vector3.up * 1.5f;
    }

    private static GameObject Door(Transform root, string name, float z, float width, float shownHeight)
    {
        var size = new Vector3(width, WallHeight, .5f);
        var door = Solid(root, name, new Vector3(0, WallHeight * .5f, z), size);
        NoirRoomArt.Gate(door.transform, Vector3.up * (shownHeight - WallHeight) * .5f, new Vector3(width, shownHeight, .3f));
        var obstacle = door.AddComponent<NavMeshObstacle>(); obstacle.shape = NavMeshObstacleShape.Box; obstacle.size = size;
        obstacle.carving = true; obstacle.carveOnlyStationary = false;
        return door;
    }

    // Collider only: what is seen comes from NoirRoomArt.
    private static GameObject Solid(Transform parent, string name, Vector3 position, Vector3 size)
    {
        var solid = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") }; solid.transform.SetParent(parent, false);
        solid.transform.localPosition = position; solid.AddComponent<BoxCollider>().size = size;
        return solid;
    }

    private static T Require<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset ? asset : throw new InvalidOperationException("Missing asset: " + path);
    }
}
