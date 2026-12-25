using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Scene of the drawn noir run: only Dante, the camera, the HUD and the sky; <see cref="NoirRun"/> builds a map every Play. It reads the same
/// <see cref="NoirTuning"/> as the fixed test and never enters the build list. While it plays, the real save is out of reach.
/// </summary>
[InitializeOnLoad]
public static class NoirRunBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Review/NoirRun.unity";
    private const string SourceScene = "Assets/_Project/Scenes/FirstSector.unity";
    private const string Menu = "Tech Guy/Protótipo/Noir/";

    static NoirRunBuilder() { EditorApplication.playModeStateChanged += ProtectSave; }

    // The guard of the Golpes test ends the protection when any Play ends, and after an Editor that closed in the middle.
    private static void ProtectSave(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode || !Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).path == ScenePath)) return;
        try { GolpesSave.Begin(); }
        catch (Exception exception)
        {
            EditorApplication.isPlaying = false; Debug.LogException(exception);
            Debug.LogError("Run do noir não aberta: o save real não pôde ser protegido.");
        }
    }

    [MenuItem(Menu + "Jogar run sorteada", priority = 2)]
    public static void Play()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ScenePath)) Build();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(Menu + "Reconstruir cena da run", priority = 21)]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Resources.Load<NoirStyle>(NoirStyle.ResourcePath)) throw new InvalidOperationException("Noir art is missing. Run Tech Guy/Noir/Gerar arte.");
        Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        var roots = source.GetRootGameObjects();
        var player = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<PlayerActor>(true)).Single()).gameObject;
        var camera = Object.Instantiate(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera")));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        foreach (var moved in new[] { player, camera.gameObject }) SceneManager.MoveGameObjectToScene(moved, scene);
        SceneManager.SetActiveScene(scene); EditorSceneManager.CloseScene(source, true);
        NoirRoomArt.Atmosphere(null, camera); camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        NoirTestBuilder.SetUpPlayer(player, camera, Vector3.zero);
        if (!SharedHudBuilder.InstallInScene(scene)) throw new InvalidOperationException("Shared HUD is missing.");
        new GameObject("Run do noir").AddComponent<NoirRun>().Configure(player.GetComponent<PlayerActor>(), NoirTestBuilder.Tuning());
        player.SetActive(false); // there is no floor yet: NoirRun wakes him on the new map
        EditorSceneManager.SaveScene(scene, ScenePath); EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Debug.Log("NOIR_RUN_BUILT: " + ScenePath);
    }
}
