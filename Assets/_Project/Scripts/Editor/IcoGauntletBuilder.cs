using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the gray-box Manopla (Ico) and points the Gauntlet weapon at it. Until 13/11/2026 the Gauntlet used the
/// third-party "MESH_HANDS Variant" (a loose pair of skinned hands that rendered away from the hand), so nothing on
/// Dante's fist read as a weapon — and in the prologue nobody could tell that Ico *is* the gauntlet.
/// Local frame of the Humanoid RightHand bone: +Y runs along the fingers, the thumb is on -X.
/// The pickup prefab and the hitbox are left untouched.
/// </summary>
public static class IcoGauntletBuilder
{
    public const string PrefabPath = "Assets/_Project/Prefabs/Weapons/IcoGauntlet.prefab";
    private const string ArtPath = "Assets/_Project/Art/IcoGauntlet";
    private const string WeaponAssetPath = "Assets/_Project/Resources/Weapons/Melee/Gauntlet/Gauntlet.asset";

    [MenuItem("Tech Guy/Prólogo/Construir Manopla (Ico)")]
    public static void Build()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath)); Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
        Material metal = Mat("Ico metal", new Color(.16f, .19f, .24f), false, .75f);
        Material trim = Mat("Ico trim", new Color(.85f, .62f, .2f), false, .6f);
        Material eye = Mat("Ico eye", new Color(.3f, .92f, 1f), true, 0f);

        var root = new GameObject("IcoGauntlet");
        Part(root.transform, "Fist shell", PrimitiveType.Cube, new Vector3(.005f, .075f, 0), new Vector3(.125f, .14f, .115f), metal);
        Part(root.transform, "Knuckle plate", PrimitiveType.Cube, new Vector3(.005f, .145f, 0), new Vector3(.135f, .035f, .125f), trim);
        Part(root.transform, "Bracer", PrimitiveType.Cylinder, new Vector3(0, -.085f, 0), new Vector3(.12f, .075f, .12f), metal);
        Part(root.transform, "Bracer ring", PrimitiveType.Cylinder, new Vector3(0, -.02f, 0), new Vector3(.13f, .012f, .13f), trim);
        // Ico's eye on both faces of the hand, so it reads from either side of the isometric camera.
        var eyeFront = Part(root.transform, "Ico eye", PrimitiveType.Sphere, new Vector3(.005f, .07f, .062f), Vector3.one * .05f, eye);
        Part(root.transform, "Ico eye (back)", PrimitiveType.Sphere, new Vector3(.005f, .07f, -.062f), Vector3.one * .05f, eye);
        var light = new GameObject("Ico glow").AddComponent<Light>();
        light.transform.SetParent(root.transform, false); light.transform.localPosition = new Vector3(0, .07f, 0);
        light.type = LightType.Point; light.range = .9f; light.intensity = 1.2f; light.shadows = LightShadows.None;
        root.AddComponent<IcoGauntletGlow>().Configure(eyeFront.GetComponent<Renderer>(), light);
        root.transform.localScale = Vector3.one * 1.3f; // bigger than a real glove so it reads from the isometric camera

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        var weapon = AssetDatabase.LoadAssetAtPath<WeaponScript>(WeaponAssetPath);
        var data = new SerializedObject(weapon);
        data.FindProperty("weaponPrefab").objectReferenceValue = prefab;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(weapon);
        AssetDatabase.SaveAssets();
        Debug.Log("ICO_GAUNTLET_BUILD_SUCCESS: " + PrefabPath + " is now the Gauntlet weapon prefab.");
    }

    private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(type); part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>()); // never a physics body on the fist
        part.transform.SetParent(parent, false); part.transform.localPosition = position; part.transform.localScale = scale;
        var renderer = part.GetComponent<Renderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return part;
    }

    private static Material Mat(string name, Color color, bool emissive, float smoothness)
    {
        string path = ArtPath + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        if (emissive) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * 1.5f); material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        EditorUtility.SetDirty(material);
        return material;
    }
}
