using System;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Etapa 5N · N2 (14/11/2026): projects each approved room painting onto that room's gray-box surfaces (camera projection
/// mapping). The projector is the exact pose the reference was captured from (position, 45° pitch, 60° vertical FOV, 16:9),
/// so the painting lands on the walls and floor it was painted over. Colliders and NavMesh are untouched: only the
/// MeshRenderers of the room get the new material. Re-run after rebuilding the house or after changing a painting.
/// </summary>
public static class NexusPaintingApplier
{
    private const string Menu = "Tech Guy/Nexus/Aplicar pinturas 2.5D (Etapa 5N · N2)";
    private const string PaintedDir = "Assets/_Project/Art/Nexus/Painted/";
    private const string MaterialDir = "Assets/_Project/Art/Nexus/Materials/";
    public const float CaptureFov = 60f, CaptureAspect = 16f / 9f;
    public static readonly Quaternion CaptureRotation = Quaternion.Euler(45f, 0f, 0f);

    public struct Painting
    {
        public string Room, File; public Vector3 CapturePosition;
        public Painting(string room, string file, Vector3 capture) { Room = room; File = file; CapturePosition = capture; }
    }

    /// <summary>
    /// Approved on 14/11/2026 (version 2), redone in high resolution on 15/11/2026 (N2b): ~2016x1152, clean floors in Oficina
    /// and Patio, Quarto reads as a room. N3 (15/11): the same paintings enlarged with Real-ESRGAN to 4032x2304 (*-uhd.png,
    /// Tools/Art/comfy_tile_upscale.py --esrgan).
    /// </summary>
    public static readonly Painting[] Paintings =
    {
        new Painting(NexusHouseBuilder.Saguao.Name, "saguao-reconexao-uhd.png", new Vector3(0f, 15f, -15f)),
        new Painting(NexusHouseBuilder.Oficina.Name, "oficina-ico-uhd.png", new Vector3(-22f, 12f, -12f)),
        new Painting(NexusHouseBuilder.Patio.Name, "patio-travessia-uhd.png", new Vector3(0f, 13f, 6f)),
        new Painting(NexusHouseBuilder.Laboratorio.Name, "laboratorio-desconhecido-uhd.png", new Vector3(20f, 12f, -12f)),
        new Painting(NexusHouseBuilder.Quarto.Name, "quarto-dante-uhd.png", new Vector3(20f, 9f, 5f)),
    };

    public static Matrix4x4 ProjectorMatrix(Vector3 position)
    {
        Matrix4x4 view = Matrix4x4.TRS(position, CaptureRotation, Vector3.one).inverse;
        view.m20 *= -1f; view.m21 *= -1f; view.m22 *= -1f; view.m23 *= -1f; // Unity camera space looks down -z
        return Matrix4x4.Perspective(CaptureFov, CaptureAspect, .3f, 1000f) * view;
    }

    [MenuItem(Menu)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Saia do Play Mode primeiro.");
        var scene = EditorSceneManager.OpenScene(NexusHouseBuilder.ScenePath);
        var root = scene.GetRootGameObjects().Single(o => o.GetComponent<NavMeshSurface>()).transform;
        var geometry = root.Find("Geometry - House (5N)") ?? throw new InvalidOperationException("Construa a casa em salas (N1b) antes.");
        var shader = Shader.Find("TechGuy/ProjectedPainting") ?? throw new InvalidOperationException("Shader TechGuy/ProjectedPainting não encontrado.");
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Nexus/Materials")) AssetDatabase.CreateFolder("Assets/_Project/Art/Nexus", "Materials");
        int painted = 0;
        var stationRooms = new System.Collections.Generic.List<NexusPaintedStations.RoomPainting>();
        foreach (var painting in Paintings)
        {
            var room = geometry.Find("Sala - " + painting.Room);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintedDir + painting.File);
            if (!room || !texture) { Debug.LogWarning("Pintura ignorada: " + painting.Room + " / " + painting.File); continue; }
            var importer = (TextureImporter)AssetImporter.GetAtPath(PaintedDir + painting.File);
            // N2b: keep the full ~2016x1152 painting (no power-of-two rescale, no 2048 cap).
            if (importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize < 4096 || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = 4096;
                importer.npotScale = TextureImporterNPOTScale.None; importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            string path = MaterialDir + "Painted - " + painting.Room + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetTexture("_MainTex", texture);
            var m = ProjectorMatrix(painting.CapturePosition);
            for (int r = 0; r < 4; r++) material.SetVector("_Row" + r, m.GetRow(r));
            EditorUtility.SetDirty(material);
            foreach (var renderer in room.GetComponentsInChildren<MeshRenderer>()) { renderer.sharedMaterial = material; painted++; }
            var nexusRoom = room.GetComponent<NexusRoom>();
            if (nexusRoom) stationRooms.Add(new NexusPaintedStations.RoomPainting { Room = nexusRoom, Painting = material });
        }
        // N3: the stations take the painting of their room at runtime (the cabinet and terminal build their parts in Start).
        var stations = new System.Collections.Generic.List<Transform>();
        var stationRoot = root.Find("Stations - Existing gameplay");
        if (stationRoot) stations.Add(stationRoot);
        stations.Add(geometry); // furniture and passages that sit outside the "Sala - X" rooms (bench, desk, chair, console wall)
        foreach (var o in scene.GetRootGameObjects())
        {
            foreach (var c in o.GetComponentsInChildren<ArtifactCabinet>(true)) if (!stations.Contains(c.transform)) stations.Add(c.transform);
            foreach (var t in o.GetComponentsInChildren<NexusUpgradeTerminal>(true)) if (!stations.Contains(t.transform)) stations.Add(t.transform);
        }
        var stationPainter = geometry.GetComponent<NexusPaintedStations>() ?? geometry.gameObject.AddComponent<NexusPaintedStations>();
        stationPainter.Configure(stationRooms.ToArray(), stations.ToArray());
        EditorUtility.SetDirty(stationPainter);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("NEXUS_PAINTED: " + painted + " superfícies receberam a pintura projetada; estações pintadas no jogo a partir de "
                  + stations.Count + " raízes.");
    }
}
