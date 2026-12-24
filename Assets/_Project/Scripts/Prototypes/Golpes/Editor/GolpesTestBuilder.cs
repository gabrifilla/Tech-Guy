using System;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Review scene of the three Golpes (Etapa 5f.1). Player and camera are copies from FirstSector, with the Dante the game
/// uses today; the scene never enters the build list and no shipped asset is edited.
/// </summary>
public static class GolpesTestBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/GolpesTest.unity";
    private const string Support = "Assets/_Project/Scenes/Review/GolpesTest";
    private const string TuningPath = "Assets/_Project/Scripts/Prototypes/Golpes/GolpesTuning.asset";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string Archetypes = "Assets/_Project/Prefabs/EnemyArchetypes/";
    private const string Menu = "Tech Guy/Protótipo/Golpes/";
    private static readonly Vector2 Size = new Vector2(34, 26);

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
        Directory.CreateDirectory(Support); AssetDatabase.Refresh();
        var gauntlet = Require<WeaponScript>("Assets/_Project/Resources/Weapons/Melee/Gauntlet/Gauntlet.asset");
        var groups = new[]
        {
            Group("Heavy", new Vector3(0, 0, 8)), Group("Shooter", new Vector3(-9, 0, 9), new Vector3(9, 0, 9)),
            Group("Grunt", new Vector3(-7, 0, 4), new Vector3(-3, 0, 6), new Vector3(3, 0, 6), new Vector3(7, 0, 4), new Vector3(-10, 0, 1), new Vector3(10, 0, 1)),
            Group("Swarm", new Vector3(-2, 0, 3), new Vector3(0, 0, 3), new Vector3(2, 0, 3), new Vector3(-1.5f, 0, 4.5f), new Vector3(1.5f, 0, 4.5f), new Vector3(0, 0, 5.5f))
        };

        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        var light = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Light>()).First(l => l.type == LightType.Directional));
        Color ambient = RenderSettings.ambientLight;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        foreach (var moved in new[] { player, camera.gameObject, light.gameObject }) SceneManager.MoveGameObjectToScene(moved, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);
        RenderSettings.skybox = null; RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = ambient;

        light.name = "Luz do jogo";
        SetUpPlayer(player, camera);
        if (!player.GetComponentInChildren<DanteVisual>(true)) throw new InvalidOperationException("The Dante of FirstSector has no DanteVisual.");
        BuildArena(player.transform.position, groups.SelectMany(g => g.spots).ToArray());
        var test = player.AddComponent<GolpesTest>(); test.Configure(gauntlet, Tuning());
        new GameObject("Teste dos Golpes").AddComponent<GolpesArena>().Configure(player.GetComponent<PlayerActor>(), test, groups, Size);
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("GOLPES_TEST_BUILT: " + ScenePath);
    }

    private static GolpesArena.Group Group(string archetype, params Vector3[] spots)
        => new GolpesArena.Group { prefab = Require<GameObject>(Archetypes + archetype + ".prefab"), spots = spots };

    private static GolpesTuning Tuning()
    {
        var tuning = AssetDatabase.LoadAssetAtPath<GolpesTuning>(TuningPath);
        if (tuning) return tuning; // Keeps what was tuned in the Inspector.
        tuning = ScriptableObject.CreateInstance<GolpesTuning>(); AssetDatabase.CreateAsset(tuning, TuningPath);
        return tuning;
    }

    private static void SetUpPlayer(GameObject player, Camera camera)
    {
        player.name = "Player - Dante"; player.SetActive(true);
        player.transform.SetPositionAndRotation(new Vector3(0, .1f, -6), Quaternion.identity);
        var actor = player.GetComponent<PlayerActor>(); actor.healthBar = actor.manaBar = null;
        camera.name = "Câmera do teste";
        camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>().m_Target = player.transform;
        camera.transform.position = player.transform.position + new Vector3(0, 16, -16); camera.transform.LookAt(player.transform);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.05f, .06f, .08f);
        var controls = new SerializedObject(player.GetComponent<CharControlScript>());
        controls.FindProperty("mainCamera").objectReferenceValue = camera;
        controls.FindProperty("_directKeyboardMovement").boolValue = true;
        controls.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildArena(Vector3 start, Vector3[] spots)
    {
        var arena = new GameObject("Arena").transform;
        var floor = Mat("Piso", new Color(.27f, .3f, .34f)); var wall = Mat("Parede", new Color(.13f, .15f, .19f));
        Box(arena, "Piso", new Vector3(0, -.25f, 0), new Vector3(Size.x, .5f, Size.y), floor);
        foreach (int side in new[] { -1, 1 })
        {
            Box(arena, "Parede", new Vector3(side * (Size.x / 2 + .25f), .75f, 0), new Vector3(.5f, 1.5f, Size.y + 1), wall);
            Box(arena, "Parede", new Vector3(0, .75f, side * (Size.y / 2 + .25f)), new Vector3(Size.x + 1, 1.5f, .5f), wall);
            Box(arena, "Pilar", new Vector3(side * 5.5f, 1f, -1f), new Vector3(1.5f, 2f, 1.5f), wall);
        }
        var surface = arena.gameObject.AddComponent<NavMeshSurface>(); surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Golpes test navigation bake failed.");
        string path = Support + "/Navigation.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        FirstSectorBuilder.ValidatePaths(start, spots);
    }

    private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name; box.transform.SetParent(parent, false);
        box.transform.localPosition = position; box.transform.localScale = size; box.GetComponent<Renderer>().sharedMaterial = material;
        box.layer = LayerMask.NameToLayer("Ground");
    }

    private static Material Mat(string name, Color color)
    {
        string path = Support + "/" + name + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")); material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .1f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static T Require<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset ? asset : throw new InvalidOperationException("Missing asset: " + path);
    }
}
