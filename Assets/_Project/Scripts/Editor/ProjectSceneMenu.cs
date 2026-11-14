using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ProjectSceneMenu
{
    [MenuItem("Tech Guy/Cenas/Abrir Menu Principal")]
    public static void OpenMainMenu() => OpenScene(MainMenuSceneBuilder.ScenePath);
    [MenuItem("Tech Guy/Cenas/Abrir Prólogo")]
    public static void OpenPrologue() => OpenScene(PrologueSceneBuilder.ScenePath);
    [MenuItem("Tech Guy/Legado/Cenas/Abrir tutorial antigo (PrologueTutorial)")]
    public static void OpenTutorial() => OpenScene(TutorialSceneBuilder.ScenePath);
    [MenuItem("Tech Guy/Cenas/Abrir First Sector")]
    public static void OpenFirstSector() => OpenScene(FirstSectorBuilder.ScenePath);

    [MenuItem("Tech Guy/Cenas/Abrir Nexus")]
    public static void OpenLobby() => OpenScene(NexusBlockoutBuilder.ScenePath);

    [MenuItem("Tech Guy/Legado/Cenas/Abrir Combat Study")]
    public static void OpenCombat() => OpenScene(CombatStudyBuilder.ScenePath);

    [MenuItem("Tech Guy/Legado/Cenas/Abrir Playground")]
    public static void OpenPlayground() => OpenScene("Assets/_Project/Scenes/Playground.unity");

    [MenuItem("Tech Guy/Cenas/Abrir Nexus", true)]
    [MenuItem("Tech Guy/Legado/Cenas/Abrir Combat Study", true)]
    [MenuItem("Tech Guy/Legado/Cenas/Abrir Playground", true)]
    [MenuItem("Tech Guy/Cenas/Abrir First Sector", true)]
    [MenuItem("Tech Guy/Legado/Cenas/Abrir tutorial antigo (PrologueTutorial)", true)]
    [MenuItem("Tech Guy/Cenas/Abrir Menu Principal", true)]
    [MenuItem("Tech Guy/Cenas/Abrir Prólogo", true)]
    private static bool CanOpenScene() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static void OpenScene(string path)
    {
        if (!CanOpenScene()) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        if (!scene)
        {
            Debug.LogError("Scene not found: " + path);
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        EditorGUIUtility.PingObject(scene);
    }
}
