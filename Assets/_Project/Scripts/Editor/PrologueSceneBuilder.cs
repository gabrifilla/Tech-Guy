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
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the narrative prologue scene (Etapa 4c, Docs/plano/ROTEIRO_PROLOGO.md) in gray-box. Rebuilding replaces
/// the scene content but keeps the scene asset (and its GUID). The player and camera are copied from FirstSector,
/// the most current gameplay scene. The old PrologueTutorial scene is left untouched (it is still a combat test bench)
/// but leaves the build flow.
/// </summary>
public static class PrologueSceneBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Prologue.unity";
    public const string SceneName = "Prologue";
    public const string OldTutorialPath = "Assets/_Project/Scenes/PrologueTutorial.unity";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string ArtPath = "Assets/_Project/Art/Prologue";
    private const string ArchetypePath = "Assets/_Project/Prefabs/EnemyArchetypes/";
    private const float Tile = 2f;

    [MenuItem("Tech Guy/Prólogo/Construir cena do prólogo")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();

        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.MoveGameObjectToScene(player, scene); SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);

        player.name = "Player - Dante"; player.SetActive(true);
        player.transform.SetPositionAndRotation(new Vector3(0, .1f, -9), Quaternion.identity);
        var actor = player.GetComponent<PlayerActor>(); actor.healthBar = actor.manaBar = null;
        camera.name = "Prologue Camera";
        var follow = camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>(); follow.m_Target = player.transform;
        camera.transform.position = player.transform.position + new Vector3(0, 9, -10); camera.transform.LookAt(player.transform);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.01f, .015f, .025f);
        var controls = new SerializedObject(player.GetComponent<CharControlScript>());
        controls.FindProperty("mainCamera").objectReferenceValue = camera;
        controls.FindProperty("_directKeyboardMovement").boolValue = true;
        controls.ApplyModifiedPropertiesWithoutUndo();

        Material deck = Mat("Deck", new Color(.12f, .19f, .24f));
        Material greybox = Mat("Greybox", new Color(.42f, .44f, .46f));
        Material wall = Mat("Wall", new Color(.05f, .075f, .1f));
        Material magenta = Mat("Missing texture", new Color(1f, 0f, 1f), true);
        Material cyan = Mat("Signal", new Color(.08f, .75f, 1f), true);
        Material gold = Mat("Portal", new Color(1f, .63f, .18f), true);
        Material voidMat = Mat("Void", new Color(.0f, .0f, .01f), true);
        Material erased = Mat("Erased grid", new Color(.05f, .16f, .26f), true);
        Material fragment = Mat("Fragment", new Color(.75f, .9f, 1f), true);
        Material shadow = Mat("Silhouette", new Color(.0f, .0f, .0f), true);

        var environment = new GameObject("Prologue - environment").transform;
        var erasable = new GameObject("Erasable floor").transform; erasable.SetParent(environment, false);
        var fixedPart = new GameObject("Chamber").transform; fixedPart.SetParent(environment, false);

        // Cena 1 — area A, the broken test room (x -8..8, z -12..6). Some tiles are missing: unfinished floor.
        var holes = new HashSet<Vector2Int> { new Vector2Int(2, 1), new Vector2Int(3, 1), new Vector2Int(3, 0), new Vector2Int(-3, -5), new Vector2Int(-2, -5), new Vector2Int(-3, -4) };
        FloorGrid(erasable, -8, 8, -12, 6, (x, z) => (Mathf.FloorToInt(x / Tile) + Mathf.FloorToInt(z / Tile)) % 3 == 0 ? greybox : deck, holes);
        Box(environment, "Void below", new Vector3(0, -4, -3), new Vector3(16, .1f, 18), voidMat, false);
        Walls(erasable, -8, 8, -12, 6, wall, new[] { (Side.North, 0f, 4f) });
        Box(erasable, "Missing texture wall", new Vector3(-7.6f, 1.4f, -4), new Vector3(.5f, 2.8f, 5), magenta, true);
        Transform magentaPoint = Marker("Magenta wall bark", new Vector3(-6, 0, -4));
        Transform spawnLabel = Label(erasable, "spawn_point_03", new Vector3(-3, .05f, 0), 90, 9f, cyan).transform;
        Label(erasable, "// TODO: colisão", new Vector3(5, 2.2f, -6), 45, 7f, cyan);
        Label(erasable, "// FIXME: iluminação", new Vector3(-4, 2.4f, -10), 45, 7f, cyan);
        Transform brokenFloor = Marker("Broken floor bark", new Vector3(5, 0, 2));

        // Door 1 (z 7) and arena B (x -9..9, z 8..30).
        FloorGrid(erasable, -2, 2, 6, 8, (x, z) => deck, null);
        Box(erasable, "Wall", new Vector3(-2.2f, .8f, 7), new Vector3(.4f, 1.6f, 2), wall, true);
        Box(erasable, "Wall", new Vector3(2.2f, .8f, 7), new Vector3(.4f, 1.6f, 2), wall, true);
        // Door 1 is created after the bake (see below): an obstacle present during the bake leaves a permanent hole.
        FloorGrid(erasable, -9, 9, 8, 30, (x, z) => deck, null);
        Walls(erasable, -9, 9, 8, 30, wall, new[] { (Side.South, 0f, 4f), (Side.North, 0f, 6f), (Side.West, 20f, 6f) });
        foreach (var cover in new[] { new Vector3(-5, .9f, 15), new Vector3(5, .9f, 15), new Vector3(0, .9f, 21) })
            Box(erasable, "Cover", cover, new Vector3(2.2f, 1.8f, 1.2f), greybox, true);
        Transform[] arenaSpawns = new[] { new Vector3(0, 0, 27), new Vector3(-5, 0, 26), new Vector3(5, 0, 26), new Vector3(-6, 0, 22), new Vector3(6, 0, 22), new Vector3(0, 0, 24) }
            .Select((p, i) => Marker("Arena spawn " + i, p)).ToArray();

        // West passage and chamber C (x -19..-11, z 14..26): the object waits here.
        FloorGrid(fixedPart, -11, -9, 17, 23, (x, z) => deck, null);
        Box(fixedPart, "Wall", new Vector3(-10, .8f, 17), new Vector3(2, 1.6f, .4f), wall, true);
        Box(fixedPart, "Wall", new Vector3(-10, .8f, 23), new Vector3(2, 1.6f, .4f), wall, true);
        FloorGrid(fixedPart, -19, -11, 14, 26, (x, z) => wall, null);
        Walls(fixedPart, -19, -11, 14, 26, wall, new[] { (Side.East, 20f, 6f) });
        GameObject chamberLight = new GameObject("Chamber light");
        chamberLight.transform.position = new Vector3(-10, 0, 20);
        Ring(chamberLight.transform, new Vector3(-10, .05f, 20), 1.6f, cyan);
        var glow = new GameObject("Glow").AddComponent<Light>(); glow.transform.SetParent(chamberLight.transform, false);
        glow.transform.position = new Vector3(-15, 3, 20); glow.type = LightType.Point; glow.range = 12; glow.intensity = 6; glow.color = new Color(.4f, .85f, 1f);
        var objectRoot = new GameObject("Mystery object"); objectRoot.transform.position = new Vector3(-15, 1.3f, 20);
        var mystery = objectRoot.AddComponent<PrologueMysteryObject>(); mystery.Configure(fragment, cyan);

        // Door 2 (z 31) and the escape corridor (x -3..3, z 31..70) with the portal at the end.
        // Door 2 likewise is created after the bake.
        FloorGrid(erasable, -3, 3, 30, 70, (x, z) => deck, null);
        Walls(erasable, -3, 3, 30, 70, wall, new[] { (Side.South, 0f, 6f) });
        Transform[] corridorSpawns = new[] { new Vector3(-1, 0, 40), new Vector3(1, 0, 46), new Vector3(0, 0, 52), new Vector3(-1.5f, 0, 58) }
            .Select((p, i) => Marker("Corridor spawn " + i, p)).ToArray();
        var portal = new GameObject("Portal to Nexus").transform; portal.position = new Vector3(0, 0, 66);
        Ring(portal, portal.position + Vector3.up * .05f, 1.5f, gold);
        for (int side = -1; side <= 1; side += 2) Box(portal, "Portal pylon", portal.position + new Vector3(side * 2, 2, 0), new Vector3(.5f, 4, .7f), gold, false);

        // The eraser's silhouette rises from the void behind area A.
        // Playtest 14/11: the primitive figure (capsules and claws) looked ugly. Placeholder until the villain has its
        // own model: the player's own mesh, giant, in flat unlit black, hunched with one arm reaching out. Only the
        // outline shows, so it cannot be recognised as Dante.
        var silhouette = new GameObject("Eraser silhouette");
        silhouette.transform.position = new Vector3(0, -2, -16);
        Transform s = silhouette.transform;
        DarkFigure(s, player.transform.Find("TG_Rigged_Visual").gameObject, new Vector3(1.2f, -3.5f, -16f), 8.5f, shadow);
        Material halo = Mat("Eraser halo", new Color(.95f, .16f, .2f), true);
        Material shard = Mat("Erased shard", new Color(.85f, .92f, 1f), true);
        var haloRoot = new GameObject("Halo").transform; haloRoot.SetParent(s, false);
        Ring(haloRoot, new Vector3(1.2f, 11.5f, -19f), 6.5f, halo, vertical: true, segmentSize: .55f);
        // A dim round glow (an eclipse, not a rectangle) so the black body still reads against the black void.
        Shape(s, "Eclipse glow", PrimitiveType.Cylinder, new Vector3(1.2f, 9f, -20.5f), new Vector3(17, .05f, 17), new Vector3(90, 0, 0),
            Mat("Eclipse glow", new Color(.28f, .04f, .07f), true));
        var random = new System.Random(404);
        for (int i = 0; i < 26; i++) // pieces of the world it already deleted, drifting around it
        {
            var p = new Vector3((float)(random.NextDouble() * 22 - 11), (float)(random.NextDouble() * 18 - 2), -17f - (float)random.NextDouble() * 4);
            if (Mathf.Abs(p.x) < 4f && p.y > 0 && p.y < 13) p.x += Mathf.Sign(p.x == 0 ? 1 : p.x) * 4f; // keep the outline clean
            float size = .25f + (float)random.NextDouble() * .6f;
            Shape(s, "Shard", PrimitiveType.Cube, p, Vector3.one * size, new Vector3((float)random.NextDouble() * 90, (float)random.NextDouble() * 90, 0), i % 3 == 0 ? halo : shard);
        }

        // Navigation: only the environment (doors stay outside and carve while closed).
        var surface = environment.gameObject.AddComponent<NavMeshSurface>(); surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Prologue navigation bake failed.");
        string navPath = ArtPath + "/Navigation.asset";
        if (File.Exists(navPath)) AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);
        // Door obstacles also carve in edit mode: validate the baked layout with both doors open.
        GameObject door1 = null, door2 = null;
        FirstSectorBuilder.ValidatePaths(player.transform.position, new[] { new Vector3(0, 0, 5), new Vector3(-4, 0, 18), new Vector3(-15, 0, 18), new Vector3(0, 0, 60) });
        door1 = Door("Door 1", new Vector3(0, 1.25f, 7.2f), 4.2f, wall); door2 = Door("Door 2", new Vector3(0, 1.25f, 30.8f), 6.2f, wall);

        var light = new GameObject("Prologue key light").AddComponent<Light>(); light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(55, -25, 0); light.intensity = 1.1f; light.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.3f, .34f, .42f);

        var flow = new GameObject("Prologue flow");
        var director = flow.AddComponent<PrologueDirector>();
        director.Configure(actor, follow, magentaPoint, spawnLabel, brokenFloor, door1, arenaSpawns, chamberLight, mystery, door2,
            erasable, erased, silhouette, corridorSpawns, portal,
            Prefab("Swarm"), Prefab("Grunt"), Prefab("Heavy"));
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        RegisterInFlow();
        AssetDatabase.SaveAssets();
        Debug.Log("PROLOGUE_BUILD_SUCCESS: gray-box prologue, navigation, HUD and main-menu route.");
    }

    /// <summary>Prologue right after the main menu; the old tutorial scene leaves the build flow (kept as a test bench).</summary>
    private static void RegisterInFlow()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        foreach (var entry in scenes) if (entry.path == OldTutorialPath) entry.enabled = false;
        int menu = scenes.FindIndex(s => s.path == MainMenuSceneBuilder.ScenePath);
        scenes.Insert(menu >= 0 ? menu + 1 : 0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();

        Scene menuScene = EditorSceneManager.OpenScene(MainMenuSceneBuilder.ScenePath, OpenSceneMode.Single);
        foreach (var menuUi in menuScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenuUI>(true)))
        {
            var data = new SerializedObject(menuUi);
            data.FindProperty("_tutorialScene").stringValue = SceneName;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.SaveScene(menuScene);
    }

    // ---------------------------------------------------------------- geometry helpers
    private enum Side { North, South, East, West }

    private static void FloorGrid(Transform parent, float minX, float maxX, float minZ, float maxZ, Func<float, float, Material> material, HashSet<Vector2Int> holes)
    {
        for (float x = minX; x < maxX - .01f; x += Tile)
            for (float z = minZ; z < maxZ - .01f; z += Tile)
            {
                var cell = new Vector2Int(Mathf.FloorToInt(x / Tile), Mathf.FloorToInt(z / Tile));
                if (holes != null && holes.Contains(cell)) continue;
                Box(parent, "Floor tile", new Vector3(x + Tile * .5f, -.3f, z + Tile * .5f), new Vector3(Tile, .6f, Tile), material(x, z), true);
            }
    }

    /// <summary>Perimeter walls with openings given as (side, centre along the side, width).</summary>
    private static void Walls(Transform parent, float minX, float maxX, float minZ, float maxZ, Material material,
        (Side side, float centre, float width)[] openings)
    {
        const float height = 1.6f, thick = .4f;
        foreach (Side side in Enum.GetValues(typeof(Side)))
        {
            bool horizontal = side == Side.North || side == Side.South;
            float from = horizontal ? minX : minZ, to = horizontal ? maxX : maxZ;
            var cuts = openings.Where(o => o.side == side).Select(o => (o.centre - o.width * .5f, o.centre + o.width * .5f)).OrderBy(c => c.Item1).ToList();
            float cursor = from;
            foreach (var cut in cuts.Append((to, to)))
            {
                float end = Mathf.Min(cut.Item1, to);
                if (end - cursor > .05f)
                {
                    float mid = (cursor + end) * .5f, length = end - cursor;
                    Vector3 position = side == Side.North ? new Vector3(mid, height * .5f, maxZ) : side == Side.South ? new Vector3(mid, height * .5f, minZ)
                        : side == Side.East ? new Vector3(maxX, height * .5f, mid) : new Vector3(minX, height * .5f, mid);
                    Vector3 scale = horizontal ? new Vector3(length, height, thick) : new Vector3(thick, height, length);
                    Box(parent, "Wall", position, scale, material, true);
                }
                cursor = Mathf.Max(cursor, cut.Item2);
            }
        }
    }

    private static GameObject Door(string name, Vector3 position, float width, Material material)
    {
        var door = GameObject.CreatePrimitive(PrimitiveType.Cube); door.name = name;
        door.transform.position = position; door.transform.localScale = new Vector3(width, 2.5f, .5f);
        door.GetComponent<Renderer>().sharedMaterial = material;
        var obstacle = door.AddComponent<NavMeshObstacle>(); obstacle.carving = true; obstacle.shape = NavMeshObstacleShape.Box; obstacle.size = Vector3.one;
        return door;
    }

    private static void Box(Transform parent, string name, Vector3 point, Vector3 scale, Material material, bool collider)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(parent, true);
        obj.transform.position = point; obj.transform.localScale = scale; obj.GetComponent<Renderer>().sharedMaterial = material;
        if (collider) obj.layer = LayerMask.NameToLayer("Ground"); else Object.DestroyImmediate(obj.GetComponent<Collider>());
    }

    private static void Ring(Transform parent, Vector3 centre, float radius, Material material, bool vertical = false, float segmentSize = .22f)
    {
        int count = vertical ? 48 : 28;
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2 / count;
            Vector3 offset = vertical ? new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0) : new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
            Vector3 scale = vertical ? Vector3.one * segmentSize : new Vector3(segmentSize, .06f, segmentSize);
            Box(parent, "Ring segment", centre + offset, scale, material, false);
        }
    }

    /// <summary>A posed, all-black copy of a rigged visual (skinned meshes follow the bones without an Animator).</summary>
    private static void DarkFigure(Transform parent, GameObject rig, Vector3 position, float scale, Material shadow)
    {
        if (!rig) throw new InvalidOperationException("Player rig 'TG_Rigged_Visual' not found for the eraser silhouette.");
        var body = Object.Instantiate(rig, parent); body.name = "Eraser body (placeholder)";
        body.transform.SetPositionAndRotation(position, Quaternion.identity); body.transform.localScale = Vector3.one * scale;
        foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
        {
            renderer.sharedMaterials = Enumerable.Repeat(shadow, renderer.sharedMaterials.Length).ToArray();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }
        var bones = body.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        void Turn(string bone, Vector3 axis, float degrees) { if (bones.TryGetValue(bone, out var t)) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation; }
        Turn("Spine", Vector3.right, 10f);            // hunched toward the camera
        Turn("Neck", Vector3.right, 14f);
        Turn("Head", Vector3.forward, -18f);          // crooked head
        Turn("LeftUpperArm", Vector3.forward, 78f);   // hanging arm
        Turn("LeftLowerArm", Vector3.right, 10f);
        Turn("RightUpperArm", Vector3.forward, 35f);  // reaching out and up, kept in the outline
        Turn("RightUpperArm", Vector3.up, -30f);
        Turn("RightLowerArm", Vector3.forward, 25f);
    }

    private static void Shape(Transform parent, string name, PrimitiveType type, Vector3 point, Vector3 scale, Vector3 euler, Material material)
    {
        var obj = GameObject.CreatePrimitive(type); obj.name = name; obj.transform.SetParent(parent, true);
        obj.transform.SetPositionAndRotation(point, Quaternion.Euler(euler)); obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
    }

    private static Transform Marker(string name, Vector3 position)
    { var marker = new GameObject(name).transform; marker.position = position; return marker; }

    private static TextMeshPro Label(Transform parent, string text, Vector3 position, float pitch, float size, Material tint)
    {
        var go = new GameObject("Debug label: " + text); go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, 0, 0));
        var label = go.AddComponent<TextMeshPro>();
        label.text = text; label.fontSize = size; label.alignment = TextAlignmentOptions.Center; label.color = tint.GetColor("_BaseColor");
        label.rectTransform.sizeDelta = new Vector2(12, 3);
        return label;
    }

    private static GameObject Prefab(string archetype)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArchetypePath + archetype + ".prefab");
        if (!prefab) throw new InvalidOperationException("Missing archetype prefab: " + archetype);
        return prefab;
    }

    private static Material Mat(string name, Color color, bool unlit = false)
    {
        string path = ArtPath + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }
}
