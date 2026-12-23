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
/// Builds the review scene that compares today's Asura (finisher timing fixed) with the Asura Form prototype. Player
/// and camera are copies from FirstSector; the scene is never added to the build list and no shipped asset is edited.
/// </summary>
public static class AsuraFormTestBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/AsuraFormTest.unity";
    public const string AbilityPath = "Assets/_Project/ScriptableObjects/Abilities/Weapon/Teste/BreakerAsura_Teste.asset";
    private const string SourceAbility = "Assets/_Project/ScriptableObjects/Abilities/Weapon/BreakerAsura.asset";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string Support = "Assets/_Project/Scenes/Review/AsuraFormTest";
    private const string Archetypes = "Assets/_Project/Prefabs/EnemyArchetypes/";
    private static readonly Vector2 Size = new Vector2(34, 26);
    private static readonly Vector3 HeavySpot = new Vector3(0, 0, 8);
    private static readonly Vector3[] CommonSpots =
    { new Vector3(-6, 0, 4), new Vector3(-3, 0, 6), new Vector3(3, 0, 6), new Vector3(6, 0, 4), new Vector3(-9, 0, 1), new Vector3(9, 0, 1) };

    [MenuItem("Tech Guy/Protótipo/Forma Asura/Abrir cena de teste")]
    public static void Open()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    [MenuItem("Tech Guy/Protótipo/Forma Asura/Reconstruir cena de teste")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Support); Directory.CreateDirectory(Path.GetDirectoryName(AbilityPath)); AssetDatabase.Refresh();
        var asura = CorrectedAsura();
        var gauntlet = Require<WeaponScript>("Assets/_Project/Resources/Weapons/Melee/Gauntlet/Gauntlet.asset");
        var common = Require<GameObject>(Archetypes + "Grunt.prefab"); var heavy = Require<GameObject>(Archetypes + "Heavy.prefab");

        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.MoveGameObjectToScene(player, scene); SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);

        SetUpPlayer(player, camera);
        BuildArena(player.transform.position);
        var test = player.AddComponent<AsuraFormTest>(); test.Configure(gauntlet, asura);
        new GameObject("Teste da Forma Asura").AddComponent<AsuraFormArena>()
            .Configure(player.GetComponent<PlayerActor>(), test, common, heavy, CommonSpots, HeavySpot, Size);
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("ASURA_FORM_TEST_BUILT: " + ScenePath);
    }

    /// <summary>17 impacts for 17 steps: the finisher goes back to 1.8 s of 2 s, with the 0.14 s hit-stop.</summary>
    private static BreakerGauntletAbility CorrectedAsura()
    {
        var existing = AssetDatabase.LoadAssetAtPath<BreakerGauntletAbility>(AbilityPath);
        if (existing) return existing; // Keeps what was tuned in the Inspector.
        // Not CopyAsset nor SaveAssets: both also write every other asset that happens to be dirty in the Editor.
        var ability = Object.Instantiate(Require<BreakerGauntletAbility>(SourceAbility));
        ((Object)ability).name = Path.GetFileNameWithoutExtension(AbilityPath);
        var data = new SerializedObject(ability);
        int steps = data.FindProperty("_hitSteps").arraySize;
        var impacts = data.FindProperty("_combatProfile.impactEvents");
        if (steps != 17 || impacts.arraySize != 18) throw new InvalidOperationException($"Unexpected Asura: {steps} steps, {impacts.arraySize} impacts.");
        impacts.DeleteArrayElementAtIndex(17); // Pointed at step 17, which does not exist.
        var finisher = impacts.GetArrayElementAtIndex(16);
        finisher.FindPropertyRelative("at").floatValue = .9f;
        finisher.FindPropertyRelative("hitStopProfileIndex").intValue = 1;
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(ability, AbilityPath);
        return ability;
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

    private static void BuildArena(Vector3 start)
    {
        var arena = new GameObject("Arena").transform;
        var floor = Mat("Piso", new Color(.27f, .3f, .34f)); var wall = Mat("Parede", new Color(.13f, .15f, .19f)); var grid = Mat("Linha", new Color(.35f, .39f, .44f));
        Box(arena, "Piso", new Vector3(0, -.25f, 0), new Vector3(Size.x, .5f, Size.y), floor, true);
        // One line every 2 m: distances and the finisher size can be read on the floor.
        for (float x = -Size.x / 2 + 1; x < Size.x / 2; x += 2) Box(arena, "Linha", new Vector3(x, .005f, 0), new Vector3(.04f, .01f, Size.y), grid, false);
        for (float z = -Size.y / 2 + 1; z < Size.y / 2; z += 2) Box(arena, "Linha", new Vector3(0, .005f, z), new Vector3(Size.x, .01f, .04f), grid, false);
        foreach (int side in new[] { -1, 1 })
        {
            Box(arena, "Parede", new Vector3(side * (Size.x / 2 + .25f), .6f, 0), new Vector3(.5f, 1.2f, Size.y + 1), wall, true);
            Box(arena, "Parede", new Vector3(0, .6f, side * (Size.y / 2 + .25f)), new Vector3(Size.x + 1, 1.2f, .5f), wall, true);
        }
        var surface = arena.gameObject.AddComponent<NavMeshSurface>(); surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Asura test navigation bake failed.");
        string path = Support + "/Navigation.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        FirstSectorBuilder.ValidatePaths(start, CommonSpots.Append(HeavySpot).ToArray());

        var light = new GameObject("Luz").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.2f; light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.skybox = null; RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.42f, .45f, .5f);
    }

    private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name; box.transform.SetParent(parent, false);
        box.transform.localPosition = position; box.transform.localScale = size; box.GetComponent<Renderer>().sharedMaterial = material;
        if (solid) box.layer = LayerMask.NameToLayer("Ground"); else Object.DestroyImmediate(box.GetComponent<Collider>());
    }

    private static Material Mat(string name, Color color)
    {
        string path = Support + "/" + name + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
        material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .1f); EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    private static T Require<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset ? asset : throw new InvalidOperationException("Missing asset: " + path);
    }
}
