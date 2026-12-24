using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the title scene: Dante at his desk (<see cref="MainMenuStage"/>) behind <see cref="MainMenuUI"/>. Poses, framings and
/// shards come from SourceArt/UI/MenuCena, made in Blender. The scene file is never recreated once it exists, so its GUID is
/// preserved, and the MainMenuUI host is kept.
/// </summary>
public static class MainMenuSceneBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string MenuArtPath = "Assets/_Project/Art/MainMenu";
    private const string MenuAtmospherePath = MenuArtPath + "/MainMenuAtmosphere.asset";
    private const string Art = MenuArtPath + "/Stage";
    private const string SetModel = Art + "/Menu_Cenario.fbx", DataPath = Art + "/MainMenuStageData.asset";
    private const string ShardsPath = Art + "/Menu_Cacos.asset", BodyPath = Art + "/Menu_Dante_Corpo.asset";
    private const string Source = "SourceArt/UI/MenuCena";
    private const string Dante = "Assets/_Project/Art/Characters/Dante";
    private static readonly string[] Textures = { "Menu_Cenario_Luz", "Menu_Cadeira_Luz", "Menu_Sala_Luz", "Menu_Tunel_Luz", "Menu_Halo", "Menu_Tela" };

    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Import();
        var source = JsonUtility.FromJson<StageSource>(File.ReadAllText(Source + "/menu_dados.json"));

        // Never recreate an existing scene file: rewriting its contents preserves the scene GUID and its .meta.
        Scene scene = File.Exists(ScenePath)
            ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
            if (!root.GetComponent<MainMenuUI>()) Object.DestroyImmediate(root);
        var menu = scene.GetRootGameObjects().Select(root => root.GetComponent<MainMenuUI>()).FirstOrDefault(found => found);
        if (!menu) menu = new GameObject("Main menu").AddComponent<MainMenuUI>();

        RenderSettings.skybox = null; RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.05f, .06f, .12f);
        MainMenuStage stage = BuildStage(source);
        var link = new SerializedObject(menu); var field = link.FindProperty("_stage");
        if (field != null) { field.objectReferenceValue = stage; link.ApplyModifiedPropertiesWithoutUndo(); }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        // First (entry) scene of the build, without touching the other entries.
        if (EditorBuildSettings.scenes.FirstOrDefault()?.path != ScenePath)
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(entry => entry.path != ScenePath)).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("MAIN_MENU_BUILD_SUCCESS: Dante at his desk is the entry scene.");
    }

    // ------------------------------------------------------------------ files

    private static void Import()
    {
        Directory.CreateDirectory(Art);
        foreach (string file in Textures.Select(name => name + ".png").Append("Menu_Cenario.fbx")) File.Copy($"{Source}/{file}", $"{Art}/{file}", true);
        AssetDatabase.Refresh();
        foreach (string name in Textures)
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath($"{Art}/{name}.png");
            texture.sRGBTexture = true; texture.mipmapEnabled = true; texture.wrapMode = TextureWrapMode.Clamp; texture.maxTextureSize = 2048; texture.anisoLevel = 4;
            // The room is one long dark gradient: block compression would show as bands behind the text.
            texture.textureCompression = name == "Menu_Sala_Luz" || name == "Menu_Halo" ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            texture.SaveAndReimport();
        }
        var model = (ModelImporter)AssetImporter.GetAtPath(SetModel);
        model.animationType = ModelImporterAnimationType.None; model.importAnimation = false; model.importCameras = model.importLights = false;
        model.materialImportMode = ModelImporterMaterialImportMode.None; model.addCollider = false; model.SaveAndReimport();
    }

    /// <summary>Its light is already painted in the texture, so it costs one draw and no realtime light. The colour is linear.</summary>
    private static Material Unlit(string name, string texture, Color color, bool twoSided = false)
    {
        var material = Asset(name, () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        material.SetTexture("_BaseMap", texture == null ? null : Require<Texture2D>($"{Art}/{texture}.png"));
        material.SetColor("_BaseColor", color.gamma); material.SetFloat("_Cull", twoSided ? 0f : 2f); material.doubleSidedGI = twoSided;
        EditorUtility.SetDirty(material); return material;
    }

    /// <summary>The game's toon shader; the menu copy only darkens the shade, because here he is lit from behind.</summary>
    private static Material Toon(string name, string from, Color pigment, Color shade, float ink, float glow)
    {
        var material = Asset(name, () => new Material(Require<Material>(from)));
        material.CopyPropertiesFromMaterial(Require<Material>(from));
        material.SetColor("_BaseColor", pigment); material.SetColor("_ShadowColor", shade); material.SetColor("_HighlightColor", Color.white);
        material.SetColor("_OutlineColor", new Color(.012f, .016f, .045f)); material.SetFloat("_OutlineWidth", ink); material.SetFloat("_PigmentStrength", 0f);
        material.SetColor("_EmissionColor", new Color(glow, glow, glow));
        EditorUtility.SetDirty(material); return material;
    }

    private static Material Asset(string name, Func<Material> create)
    {
        string path = $"{Art}/{name}.mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = create(); material.name = name; AssetDatabase.CreateAsset(material, path); return material;
    }

    private static T Require<T>(string path) where T : Object
        => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);

    /// <summary>Rewrites an existing asset in place, so its GUID survives a rebuild.</summary>
    private static T Store<T>(T fresh, string path) where T : Object
    {
        var kept = AssetDatabase.LoadAssetAtPath<T>(path); fresh.name = Path.GetFileNameWithoutExtension(path);
        if (!kept) { AssetDatabase.CreateAsset(fresh, path); return fresh; }
        EditorUtility.CopySerialized(fresh, kept); Object.DestroyImmediate(fresh); EditorUtility.SetDirty(kept); return kept;
    }

    // ------------------------------------------------------------------ stage

    private static MainMenuStage BuildStage(StageSource source)
    {
        var root = new GameObject("Menu stage");
        var stage = root.AddComponent<MainMenuStage>();
        Color wall = new Color(.0017f, .0026f, .0134f).gamma; // What the baked wall fades to.

        var set = Object.Instantiate(Require<GameObject>(SetModel)); set.name = "Cenário"; set.transform.SetParent(root.transform, false);
        var chair = new GameObject("Cadeira").transform; chair.SetParent(root.transform, false);
        Dress(set, "Menu_Cenario", Unlit("Menu_Cenario", "Menu_Cenario_Luz", Color.white));
        Dress(set, "Menu_Sala", Unlit("Menu_Sala", "Menu_Sala_Luz", Color.white, true));
        Dress(set, "Menu_Tunel", Unlit("Menu_Tunel", "Menu_Tunel_Luz", Color.white));
        Dress(set, "Menu_Halo", Unlit("Menu_Halo", "Menu_Halo", Color.white, true));
        Dress(set, "Menu_Fim", Unlit("Menu_Fim", null, new Color(.738f, .791f, 1f) * 3.2f, true));
        Dress(set, "Menu_Cadeira", Unlit("Menu_Cadeira", "Menu_Cadeira_Luz", Color.white)).SetParent(chair, true);

        var rig = new GameObject("Dante").transform; rig.SetParent(root.transform, false);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(Dante + "/Dante_Jogo.fbx")); model.transform.SetParent(rig, false);
        foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var body = Toon("Menu_Dante", Dante + "/Dante_Corpo.mat", new Color(.86f, .86f, .88f), new Color(.075f, .085f, .16f), .005f, .5f);
        var face = Toon("Menu_Dante_Rosto", Dante + "/Dante_Corpo.mat", new Color(.86f, .86f, .88f), new Color(.075f, .085f, .16f), 0f, .5f);
        var scales = Toon("Menu_Ico", Dante + "/Dante_Ico.mat", new Color(.62f, .5f, 1.1f), new Color(.30f, .30f, .42f), .0055f, 1.9f);
        var bones = ReadPoses(source, model.transform, skins, out var data);
        foreach (var skin in skins)
        {
            skin.updateWhenOffscreen = true;
            if (skin.name != "Dante_Body") { skin.sharedMaterials = Enumerable.Repeat(scales, skin.sharedMesh.subMeshCount).ToArray(); continue; }
            skin.sharedMesh = Store(WithoutInkOnFace(skin, model.transform), BodyPath); skin.sharedMaterials = new[] { body, face };
        }

        var camera = BuildCamera(wall);
        var key = new GameObject("Luz do personagem").AddComponent<Light>(); key.transform.SetParent(root.transform, false);
        key.type = LightType.Directional; key.shadows = LightShadows.Soft; key.shadowStrength = 1f;
        Point(root.transform, "Luz do monitor", new Vector3(0f, 2.05f, .8f), new Color(.62f, .71f, 1f), 3f, 3.2f);
        Point(root.transform, "Recorte roxo", new Vector3(1.3f, 1.75f, .25f), new Color(.54f, .36f, 1f), 3f, 2.6f);
        var glow = Point(bones.First(b => b.name == "RightHand"), "Luz da Ico", Vector3.zero, new Color(.7f, .3f, 1f), .8f, .7f); glow.localPosition = Vector3.zero;

        var shards = new GameObject("Cacos da tela", typeof(MeshFilter), typeof(MeshRenderer)); shards.transform.SetParent(root.transform, false);
        var pieces = shards.AddComponent<MainMenuShards>(); var pieceRenderer = shards.GetComponent<MeshRenderer>();
        pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;
        pieceRenderer.sharedMaterials = new[]
        {
            Unlit("Menu_Tela", "Menu_Tela", new Color(1.15f, 1.15f, 1.15f)),
            Toon("Menu_Escama", Dante + "/Dante_Ico.mat", new Color(.0425f, .0284f, .1559f).gamma, new Color(.35f, .35f, .45f), 0f, 0f),
            Unlit("Menu_Fresta", null, new Color(.337f, .107f, 1f) * 1.7f)
        };
        pieceRenderer.sharedMaterials[1].SetTexture("_BaseMap", null);
        var mesh = Store(ShardMesh(source), ShardsPath); shards.GetComponent<MeshFilter>().sharedMesh = mesh;
        Set(pieces, ("_data", data), ("_source", mesh));

        Set(stage, ("_data", data), ("_rig", rig), ("_chair", chair), ("_openHand", skins.First(s => s.name == "Ico_Aberta").gameObject),
            ("_closedHand", skins.First(s => s.name == "Ico_Fechada").gameObject), ("_camera", camera), ("_shards", pieces), ("_key", key), ("_flash", BuildFlash(root.transform)));
        var list = new SerializedObject(stage); var array = list.FindProperty("_bones"); array.arraySize = bones.Length;
        for (int i = 0; i < bones.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = bones[i];
        list.ApplyModifiedPropertiesWithoutUndo();
        stage.Snap(MainMenuUI.Page.Home);
        // The preview left a runtime copy of the mesh in the filter; the scene keeps the asset.
        shards.GetComponent<MeshFilter>().sharedMesh = mesh;
        return stage;
    }

    private static Transform Dress(GameObject set, string name, Material material)
    {
        var renderer = set.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == name) ?? throw new InvalidOperationException("Set piece missing: " + name);
        renderer.sharedMaterials = Enumerable.Repeat(material, renderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount).ToArray();
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; return renderer.transform;
    }

    private static Transform Point(Transform parent, string name, Vector3 at, Color color, float intensity, float range)
    {
        var light = new GameObject(name).AddComponent<Light>(); light.transform.SetParent(parent, false); light.transform.localPosition = at;
        light.type = LightType.Point; light.color = color; light.intensity = intensity; light.range = range; light.shadows = LightShadows.None; return light.transform;
    }

    private static void Set(Object target, params (string name, Object value)[] values)
    {
        var data = new SerializedObject(target);
        foreach (var (name, value) in values) data.FindProperty(name).objectReferenceValue = value ? value : throw new InvalidOperationException("Empty reference: " + name);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Camera BuildCamera(Color background)
    {
        var camera = new GameObject("Menu camera").AddComponent<Camera>(); camera.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = background; camera.nearClipPlane = .05f; camera.farClipPlane = 40f; camera.allowHDR = true;
        camera.gameObject.AddComponent<AudioListener>();
        var data = camera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true; data.dithering = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
        var volume = new GameObject("Atmosfera do menu").AddComponent<Volume>(); volume.transform.SetParent(camera.transform, false);
        volume.isGlobal = true; volume.priority = 10f; volume.sharedProfile = BuildProfile();
        return camera;
    }

    private static VolumeProfile BuildProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MenuAtmospherePath);
        if (!profile) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, MenuAtmospherePath); }
        foreach (VolumeComponent component in profile.components.ToArray()) if (component) Object.DestroyImmediate(component, true);
        profile.components.Clear();
        var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(.45f); bloom.threshold.Override(.85f); bloom.scatter.Override(.6f);
        // The set is painted with its final colours.
        profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.None);
        profile.Add<Vignette>(true).intensity.Override(0f);
        foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
        EditorUtility.SetDirty(profile); return profile;
    }

    /// <summary>Light of the entry, under the IMGUI. It stays on while the next scene loads.</summary>
    private static Graphic BuildFlash(Transform parent)
    {
        var canvas = new GameObject("Clarão", typeof(Canvas)).GetComponent<Canvas>(); canvas.transform.SetParent(parent, false); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var image = new GameObject("Luz", typeof(RectTransform)).AddComponent<Image>(); image.transform.SetParent(canvas.transform, false);
        image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one; image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        image.color = new Color(.863f, .824f, 1f, 0f); image.raycastTarget = false; image.enabled = false; return image;
    }

    // ------------------------------------------------------------------ Blender data (already in Unity axes)

#pragma warning disable 649
    [Serializable] private sealed class StageSource
    {
        public string[] ossos; public PoseSource[] poses; public PieceSource[] pecas;
        public float[] vertices, normais, uvs; public int[] peca, tela, escama, fresta;
    }
    [Serializable] private sealed class PoseSource
    {
        public string nome; public float giro, abre, suga, lente, desvio, rosto; public bool icoAberta;
        public float[] quadril, rotacoes, cadeira, cadeiraGiro, camera, alvo;
    }
    [Serializable] private sealed class PieceSource { public float[] casa, eixo; public float u, v, r, fase; }
#pragma warning restore 649

    private static Vector3 Vec(float[] v, int i = 0) => new Vector3(v[i], v[i + 1], v[i + 2]);
    private static Quaternion Quat(float[] v, int i = 0) => new Quaternion(v[i], v[i + 1], v[i + 2], v[i + 3]).normalized;

    /// <summary>
    /// The file has each bone's turn away from the rest pose, in the space of the character. It becomes a local rotation on
    /// the skeleton of the model, whatever axes the FBX gave to its bones.
    /// </summary>
    private static Transform[] ReadPoses(StageSource source, Transform model, SkinnedMeshRenderer[] skins, out MainMenuStageData data)
    {
        var byName = model.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var bones = source.ossos.Select(name => byName.TryGetValue(name, out var bone) ? bone : throw new InvalidOperationException("Bone missing: " + name)).ToArray();
        var toModel = Quaternion.Inverse(model.rotation); var rest = new Dictionary<Transform, Quaternion>();
        foreach (var skin in skins)
            for (int i = 0; i < skin.bones.Length; i++)
                if (skin.bones[i] && !rest.ContainsKey(skin.bones[i]))
                    rest.Add(skin.bones[i], (model.worldToLocalMatrix * skin.transform.localToWorldMatrix * skin.sharedMesh.bindposes[i].inverse).rotation);
        foreach (var bone in bones) // Parents come first in the list.
            if (!rest.ContainsKey(bone)) rest.Add(bone, (rest.TryGetValue(bone.parent, out var parent) ? parent : toModel * bone.parent.rotation) * bone.localRotation);

        var fresh = ScriptableObject.CreateInstance<MainMenuStageData>();
        fresh.poses = source.poses.Select(p =>
        {
            var world = new Dictionary<Transform, Quaternion>(); var local = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                world[bones[i]] = Quat(p.rotacoes, i * 4) * rest[bones[i]];
                local[i] = (Quaternion.Inverse(world.TryGetValue(bones[i].parent, out var parent) ? parent : toModel * bones[i].parent.rotation) * world[bones[i]]).normalized;
            }
            return new MainMenuStageData.Pose
            {
                name = p.nome, turn = p.giro, hips = Vec(p.quadril), bones = local, chair = Vec(p.cadeira), chairTurn = Quat(p.cadeiraGiro), openHand = p.icoAberta,
                open = p.abre, pull = p.suga, camera = Vec(p.camera), target = Vec(p.alvo), lens = p.lente, shift = p.desvio, face = p.nome == "Entrada3" ? .85f : p.nome == "Fim" ? .6f : Mathf.Clamp01(p.rosto / 30f)
            };
        }).ToArray();
        fresh.pieces = source.pecas.Select(p => new MainMenuStageData.Piece { home = Vec(p.casa), axis = Vec(p.eixo), u = p.u, v = p.v, grain = p.r, phase = p.fase }).ToArray();
        data = Store(fresh, DataPath);
        return bones;
    }

    private static Mesh ShardMesh(StageSource source)
    {
        int count = source.peca.Length; var mesh = new Mesh();
        mesh.vertices = Enumerable.Range(0, count).Select(i => Vec(source.vertices, i * 3)).ToArray();
        mesh.normals = Enumerable.Range(0, count).Select(i => Vec(source.normais, i * 3)).ToArray();
        mesh.uv = Enumerable.Range(0, count).Select(i => new Vector2(source.uvs[i * 2], source.uvs[i * 2 + 1])).ToArray();
        mesh.uv2 = source.peca.Select(piece => new Vector2(piece, 0f)).ToArray();
        // The axis change mirrors the pieces of the screen: their order is reversed. The big scales (grain < 0) were modelled
        // inside out, so their order is already right and only the normals turn.
        bool Scale(int vertex) => source.pecas[source.peca[vertex]].r < 0f;
        int[] Facing(int[] triangles) => Enumerable.Range(0, triangles.Length).Select(i => Scale(triangles[i]) ? triangles[i] : triangles[i - i % 3 + 2 - i % 3]).ToArray();
        mesh.normals = mesh.normals.Select((normal, i) => Scale(i) ? -normal : normal).ToArray();
        mesh.subMeshCount = 3; mesh.SetTriangles(Facing(source.tela), 0); mesh.SetTriangles(Facing(source.escama), 1); mesh.SetTriangles(Facing(source.fresta), 2);
        mesh.RecalculateBounds(); return mesh;
    }

    /// <summary>Up close the ink shell shows inside eyes and mouth. Those triangles go to a second material without ink.</summary>
    private static Mesh WithoutInkOnFace(SkinnedMeshRenderer skin, Transform model)
    {
        var original = Require<GameObject>(Dante + "/Dante_Jogo.fbx").GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == skin.name).sharedMesh;
        var mesh = Object.Instantiate(original); var toModel = model.worldToLocalMatrix * skin.transform.localToWorldMatrix;
        int head = Array.FindIndex(skin.bones, bone => bone && bone.name == "Head"); var weights = mesh.boneWeights;
        var front = mesh.vertices.Select((vertex, i) =>
        {
            Vector3 at = toModel.MultiplyPoint3x4(vertex); var w = weights[i];
            float share = (w.boneIndex0 == head ? w.weight0 : 0f) + (w.boneIndex1 == head ? w.weight1 : 0f) + (w.boneIndex2 == head ? w.weight2 : 0f) + (w.boneIndex3 == head ? w.weight3 : 0f);
            return at.y > 1.52f && at.y < 1.80f && at.z > .035f && Mathf.Abs(at.x) < .095f && share > .5f;
        }).ToArray();
        List<int> rest = new List<int>(), face = new List<int>(); var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
            (front[triangles[i]] && front[triangles[i + 1]] && front[triangles[i + 2]] ? face : rest).AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
        mesh.subMeshCount = 2; mesh.SetTriangles(rest, 0); mesh.SetTriangles(face, 1);
        return mesh;
    }
}
