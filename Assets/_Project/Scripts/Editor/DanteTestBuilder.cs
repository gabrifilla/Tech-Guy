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
/// Imports the approved Dante and builds its review scene. Player, camera and light are copies from FirstSector; the
/// scene never enters the build list and no shipped asset is edited.
/// </summary>
public static class DanteTestBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/DanteTest.unity";
    public const string ModelPath = Art + "/Dante_Jogo.fbx";
    private const string Art = "Assets/_Project/Art/Characters/Dante";
    private const string CurrentModel = "Assets/_Project/Art/Characters/TG/TG_Rigged.fbx";
    private const string CurrentMaterial = "Assets/_Project/Art/Characters/TG/Materials/TG_Torso_Illustrated.mat";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string Support = "Assets/_Project/Scenes/Review/DanteTest";
    private static readonly Vector2 Size = new Vector2(30, 24);
    private static readonly Vector3[] Spots = { new Vector3(-4, 0, 3), new Vector3(-1.5f, 0, 5), new Vector3(1.5f, 0, 5), new Vector3(4, 0, 3) };

    [MenuItem("Tech Guy/Protótipo/Dante novo/Abrir cena de teste")]
    public static void Open()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    [MenuItem("Tech Guy/Protótipo/Dante novo/Reimportar e reconstruir cena")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Import();
        Directory.CreateDirectory(Support); AssetDatabase.Refresh();
        var gauntlet = Require<WeaponScript>("Assets/_Project/Resources/Weapons/Melee/Gauntlet/Gauntlet.asset");
        var common = Require<GameObject>("Assets/_Project/Prefabs/EnemyArchetypes/Grunt.prefab");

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
        BuildArena(player.transform.position);
        var current = player.transform.Find("TG_Rigged_Visual") ?? throw new InvalidOperationException("Current visual not found.");
        var old = current.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        new GameObject("Teste do Dante novo").AddComponent<DanteTestArena>()
            .Configure(player.GetComponent<PlayerActor>(), gauntlet, common, Spots, Size, AttachDante(player.transform, current), old);
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("DANTE_TEST_BUILT: " + ScenePath);
    }

    private static void Import()
    {
        AssetDatabase.Refresh();
        foreach (string name in new[] { "Dante_Corpo_Cor", "Dante_Corpo_Brilho", "Dante_Ico_Cor", "Dante_Ico_Brilho" })
        {
            bool palette = name.Contains("_Ico_");
            var texture = (TextureImporter)AssetImporter.GetAtPath($"{Art}/{name}.png");
            texture.textureType = TextureImporterType.Default; texture.sRGBTexture = true; texture.alphaIsTransparency = false;
            texture.mipmapEnabled = !palette; texture.maxTextureSize = palette ? 64 : 2048;
            texture.filterMode = palette ? FilterMode.Point : FilterMode.Bilinear;
            texture.textureCompression = palette ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            texture.SaveAndReimport();
        }
        Material body = Toon("Dante_Corpo"), ico = Toon("Dante_Ico");
        var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        model.globalScale = 1f; model.useFileScale = true; model.bakeAxisConversion = false;
        model.importNormals = ModelImporterNormals.Import; model.importCameras = false; model.importLights = false;
        model.skinWeights = ModelImporterSkinWeights.Standard; // Four bones per vertex.
        // A model that copies its avatar carries no Animator: whoever uses it assigns the avatar of TG_Rigged.
        model.animationType = ModelImporterAnimationType.Human; model.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        model.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(CurrentModel).OfType<Avatar>().Single();
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Dante_Corpo"), body);
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Dante_Ico"), ico);
        model.SaveAndReimport();
    }

    /// <summary>
    /// Same shader as today's player with its own maps and light: his clothes are black, so the shade is lighter and the ink
    /// thinner, or face and jacket close up at the game camera. An existing material keeps its tuning.
    /// </summary>
    private static Material Toon(string name)
    {
        string path = $"{Art}/{name}.mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Require<Material>(CurrentMaterial)) { name = name };
        material.SetTexture("_BaseMap", Require<Texture2D>($"{Art}/{name}_Cor.png"));
        material.SetTexture("_EmissionMap", Require<Texture2D>($"{Art}/{name}_Brilho.png"));
        material.SetColor("_EmissionColor", Color.white);
        material.SetColor("_BaseColor", new Color(1.45f, 1.45f, 1.45f));
        material.SetColor("_ShadowColor", new Color(.62f, .60f, .74f)); material.SetFloat("_ShadowThreshold", .35f);
        material.SetColor("_HighlightColor", new Color(1f, .98f, 1f));
        material.SetColor("_OutlineColor", new Color(.10f, .09f, .20f)); material.SetFloat("_OutlineWidth", .007f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>
    /// Skins the new meshes to the skeleton already on the player (it is identical), so the Animator, the hand socket
    /// and everything attached to the bones stay untouched and the two visuals can be swapped in place.
    /// </summary>
    private static Renderer[] AttachDante(Transform player, Transform current)
    {
        var bones = current.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var model = Object.Instantiate(Require<GameObject>(ModelPath)); var shown = new System.Collections.Generic.List<Renderer>();
        var root = new GameObject("Dante_Novo_Visual").transform; root.SetParent(player, false);
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform Match(Transform bone) => bones.TryGetValue(bone.name, out var match) ? match : throw new InvalidOperationException("Bone missing: " + bone.name);
            skin.bones = skin.bones.Select(Match).ToArray(); if (skin.rootBone) skin.rootBone = Match(skin.rootBone);
            skin.transform.SetParent(root, false);
            bool open = skin.name == "Ico_Aberta"; // Asura only.
            skin.gameObject.SetActive(!open); if (!open) shown.Add(skin);
        }
        Object.DestroyImmediate(model);
        return shown.ToArray();
    }

    private static void SetUpPlayer(GameObject player, Camera camera)
    {
        player.name = "Player - Dante"; player.SetActive(true);
        player.transform.SetPositionAndRotation(new Vector3(0, .1f, -3), Quaternion.identity);
        var actor = player.GetComponent<PlayerActor>(); actor.healthBar = actor.manaBar = null;
        camera.name = "Câmera do teste";
        camera.GetComponent<TechGuy.Cameras.TG_TopDown_Camera>().m_Target = player.transform;
        camera.transform.position = player.transform.position + new Vector3(0, 16, -16); camera.transform.LookAt(player.transform);
        var controls = new SerializedObject(player.GetComponent<CharControlScript>());
        controls.FindProperty("mainCamera").objectReferenceValue = camera;
        controls.FindProperty("_directKeyboardMovement").boolValue = true;
        controls.ApplyModifiedPropertiesWithoutUndo();
    }

    // Left half uses the floor of today's rooms, right half the darker one of the Núcleo do Servidor.
    private static void BuildArena(Vector3 start)
    {
        var arena = new GameObject("Arena").transform;
        var today = Require<Material>("Assets/_Project/Art/Toon/Materials/Basalt alloy_68a01a28_2100000.mat");
        var dark = Require<Material>("Assets/_Project/Art/ServerCore/Piso B.mat");
        Box(arena, "Piso atual", new Vector3(-Size.x / 4, -.25f, 0), new Vector3(Size.x / 2, .5f, Size.y), today);
        Box(arena, "Piso escuro", new Vector3(Size.x / 4, -.25f, 0), new Vector3(Size.x / 2, .5f, Size.y), dark);
        foreach (int side in new[] { -1, 1 })
        {
            Box(arena, "Parede", new Vector3(side * (Size.x / 2 + .25f), .6f, 0), new Vector3(.5f, 1.2f, Size.y + 1), dark);
            Box(arena, "Parede", new Vector3(0, .6f, side * (Size.y / 2 + .25f)), new Vector3(Size.x + 1, 1.2f, .5f), dark);
        }
        var surface = arena.gameObject.AddComponent<NavMeshSurface>(); surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; surface.BuildNavMesh();
        if (!surface.navMeshData) throw new InvalidOperationException("Dante test navigation bake failed.");
        string path = Support + "/Navigation.asset";
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        FirstSectorBuilder.ValidatePaths(start, Spots);
    }

    private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name; box.transform.SetParent(parent, false);
        box.transform.localPosition = position; box.transform.localScale = size; box.GetComponent<Renderer>().sharedMaterial = material;
        box.layer = LayerMask.NameToLayer("Ground");
    }

    private static T Require<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset ? asset : throw new InvalidOperationException("Missing asset: " + path);
    }
}
