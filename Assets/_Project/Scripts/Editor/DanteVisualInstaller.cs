using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Puts the new Dante on the player of the game scenes, or takes him off. The previous visual stays in the scene with its
/// renderers off: skeleton, Animator, avatar, controller and hand socket are the same in both.
/// </summary>
public static class DanteVisualInstaller
{
    public const string VisualName = "Dante_Novo_Visual", PreviousName = "TG_Rigged_Visual";
    private const string HandPath = "Assets/_Project/Art/Characters/Dante/Dante_Mao_Direita.asset";
    // Only for the rooms: lilac silhouette and a more purple Ico. The menu and DanteTest keep the model's own materials.
    private const string BodyMaterialPath = "Assets/_Project/Art/Characters/Dante/Dante_Corpo_Jogo.mat", IcoMaterialPath = "Assets/_Project/Art/Characters/Dante/Dante_Ico_Jogo.mat";
    private const string Menu = "Tech Guy/Arte/Dante novo nas cenas de jogo/";
    public static readonly string[] Scenes =
    {
        "Assets/_Project/Scenes/Nexus.unity", "Assets/_Project/Scenes/FirstSector.unity",
        "Assets/_Project/Scenes/Prologue.unity", "Assets/_Project/Scenes/NexusLobby.unity"
    };

    [MenuItem(Menu + "Aplicar")] public static void Apply() => InScenes(player => Install(player));
    [MenuItem(Menu + "Desfazer (volta o modelo anterior)")] public static void Undo() => InScenes(player => Remove(player));

    private static void InScenes(Action<PlayerActor> change)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string open = EditorSceneManager.GetActiveScene().path;
        foreach (string path in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            change(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerActor>(true)).Single());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        if (!string.IsNullOrEmpty(open)) EditorSceneManager.OpenScene(open, OpenSceneMode.Single);
    }

    /// <summary>Safe to repeat: an earlier installation is taken off first.</summary>
    public static DanteVisual Install(PlayerActor player)
    {
        Remove(player);
        var current = player.transform.Find(PreviousName) ?? throw new InvalidOperationException("Player visual not found: " + PreviousName);
        var previous = current.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        var skins = Attach(player.transform, current);
        var root = skins[0].transform.parent;
        Material bodyMaterial = Load(BodyMaterialPath), icoMaterial = Load(IcoMaterialPath);
        foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.sharedMaterial = skin.name == "Dante_Body" ? bodyMaterial : icoMaterial;
        SkinnedMeshRenderer body = skins.Single(s => s.name == "Dante_Body"), fist = skins.Single(s => s.name == "Ico_Fechada"), cable = skins.Single(s => s.name == "Dante_Cabo");

        var hand = Object.Instantiate(body.gameObject, root).GetComponent<SkinnedMeshRenderer>();
        hand.name = "Dante_Mao_Direita"; hand.sharedMesh = BareHand(body); hand.enabled = false;
        hand.localBounds = fist.localBounds; hand.rootBone = fist.rootBone;

        var glow = new GameObject("Luz da Ico").AddComponent<Light>(); glow.transform.SetParent(root, false);
        glow.type = LightType.Point; glow.color = new Color(.70f, .32f, 1f); glow.range = .9f; glow.intensity = 1.2f; glow.shadows = LightShadows.None;

        var visual = root.gameObject.AddComponent<DanteVisual>();
        visual.Configure(player, new Renderer[] { fist, cable }, hand, glow, previous);
        foreach (var part in previous) { part.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(part); }
        return visual;
    }

    private static Material Load(string path) => AssetDatabase.LoadAssetAtPath<Material>(path) ?? throw new InvalidOperationException("Missing asset: " + path);

    public static void Remove(PlayerActor player)
    {
        var root = player.transform.Find(VisualName); if (!root) return;
        if (root.TryGetComponent(out DanteVisual visual))
            foreach (var part in visual.Previous.Where(p => p))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(part))
                    PrefabUtility.RevertPropertyOverride(new SerializedObject(part).FindProperty("m_Enabled"), InteractionMode.AutomatedAction);
                if (!part.enabled) { part.enabled = true; PrefabUtility.RecordPrefabInstancePropertyModifications(part); }
            }
        Object.DestroyImmediate(root.gameObject);
    }

    /// <summary>
    /// Skins the new meshes to the skeleton already on the player (it is identical), so the Animator, the hand socket
    /// and everything attached to the bones stay untouched and the two visuals can be swapped in place.
    /// </summary>
    public static SkinnedMeshRenderer[] Attach(Transform player, Transform current)
    {
        var bones = current.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DanteTestBuilder.ModelPath) ?? throw new InvalidOperationException("Missing asset: " + DanteTestBuilder.ModelPath));
        var shown = new List<SkinnedMeshRenderer>();
        var root = new GameObject(VisualName).transform; root.SetParent(player, false); root.gameObject.layer = current.gameObject.layer;
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform Match(Transform bone) => bones.TryGetValue(bone.name, out var match) ? match : throw new InvalidOperationException("Bone missing: " + bone.name);
            skin.bones = skin.bones.Select(Match).ToArray(); if (skin.rootBone) skin.rootBone = Match(skin.rootBone);
            skin.transform.SetParent(root, false); skin.gameObject.layer = root.gameObject.layer;
            bool open = skin.name == "Ico_Aberta"; // Asura only.
            skin.gameObject.SetActive(!open); if (!open) shown.Add(skin);
        }
        Object.DestroyImmediate(model);
        return shown.ToArray();
    }

    // The model has no right hand under Ico. Until one is made, it is the left one mirrored, from where the right sleeve ends.
    private static Mesh BareHand(SkinnedMeshRenderer body)
    {
        var source = body.sharedMesh; var names = body.bones.Select(b => b.name).ToList(); var weights = source.boneWeights; var vertices = source.vertices;
        int Other(int bone) { int i = names.IndexOf(names[bone].Replace("Left", "Right")); return i >= 0 ? i : throw new InvalidOperationException("Bone missing on the right side: " + names[bone]); }
        bool Hand(int vertex)
        { string name = names[weights[vertex].boneIndex0]; return name.StartsWith("Left") && !name.Contains("Arm") && new[] { "Hand", "Thumb", "Index", "Middle", "Ring", "Little" }.Any(name.Contains); }
        float sleeve = Enumerable.Range(0, vertices.Length).Where(i => names[weights[i].boneIndex0] == "RightLowerArm").Max(i => vertices[i].x) - .06f;
        bool Taken(int i) => Hand(i) || names[weights[i].boneIndex0] == "LeftLowerArm" && vertices[i].x < -sleeve;

        var triangles = source.triangles; var kept = new List<int>(); var index = new Dictionary<int, int>(); var order = new List<int>();
        int Keep(int vertex) { if (!index.TryGetValue(vertex, out int i)) { i = order.Count; index.Add(vertex, i); order.Add(vertex); } return i; }
        for (int i = 0; i < triangles.Length; i += 3)
            if (Taken(triangles[i]) && Taken(triangles[i + 1]) && Taken(triangles[i + 2]))
                kept.AddRange(new[] { Keep(triangles[i]), Keep(triangles[i + 2]), Keep(triangles[i + 1]) });

        Vector3[] normals = source.normals; Vector4[] tangents = source.tangents; Vector2[] uv = source.uv;
        var mesh = new Mesh { name = "Dante_Mao_Direita" };
        mesh.vertices = order.Select(i => Vector3.Scale(vertices[i], new Vector3(-1, 1, 1))).ToArray();
        mesh.normals = order.Select(i => Vector3.Scale(normals[i], new Vector3(-1, 1, 1))).ToArray();
        if (tangents.Length > 0) mesh.tangents = order.Select(i => new Vector4(-tangents[i].x, tangents[i].y, tangents[i].z, -tangents[i].w)).ToArray();
        mesh.uv = order.Select(i => uv[i]).ToArray();
        mesh.boneWeights = order.Select(i =>
        {
            var w = weights[i]; int Side(int bone, float weight) => weight > 0f ? Other(bone) : 0;
            return new BoneWeight { weight0 = w.weight0, weight1 = w.weight1, weight2 = w.weight2, weight3 = w.weight3,
                boneIndex0 = Side(w.boneIndex0, w.weight0), boneIndex1 = Side(w.boneIndex1, w.weight1), boneIndex2 = Side(w.boneIndex2, w.weight2), boneIndex3 = Side(w.boneIndex3, w.weight3) };
        }).ToArray();
        mesh.bindposes = source.bindposes; mesh.SetTriangles(kept, 0); mesh.RecalculateBounds();

        var asset = AssetDatabase.LoadAssetAtPath<Mesh>(HandPath);
        if (!asset) { AssetDatabase.CreateAsset(mesh, HandPath); return mesh; }
        EditorUtility.CopySerialized(mesh, asset); Object.DestroyImmediate(mesh); AssetDatabase.SaveAssetIfDirty(asset); return asset;
    }
}
