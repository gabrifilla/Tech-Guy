using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>Import settings and font of the pictures in Resources/UI/Telas, used by <see cref="ScreenKit"/>.</summary>
public static class ScreenKitBuilder
{
    private const string Root = "Assets/_Project/Resources/" + ScreenKit.Folder;
    private const string SourceFont = "Assets/_Project/Resources/UI/Habilidades/fonte.ttf";
    private const string Fallback = "Assets/_ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    public static void Build()
    {
        foreach (string path in AssetDatabase.FindAssets("t:Texture2D", new[] { Root.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            if (path.EndsWith(".png")) Import(path);
        BuildFont();
    }

    private static void Import(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        bool fullScreen = path.Contains("/conversa/");
        Vector4 border = path.EndsWith("/tecla_fundo.png") ? Vector4.one * 20f : Vector4.zero;
        bool gradient = path.Contains("/conversa/luz_") || path.EndsWith("/conversa/fundo.png");
        var compression = fullScreen && !gradient ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        // Small pieces are drawn at less than half their size, so they need mipmaps; full screen ones are drawn 1:1.
        if (importer.textureType == TextureImporterType.Sprite && settings.spriteMeshType == SpriteMeshType.FullRect && settings.mipmapEnabled == !fullScreen
            && settings.spriteBorder == border && importer.textureCompression == compression) return;
        settings.textureType = TextureImporterType.Sprite; settings.spriteMode = (int)SpriteImportMode.Single; settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteBorder = border; settings.mipmapEnabled = !fullScreen; settings.wrapMode = TextureWrapMode.Clamp; settings.filterMode = FilterMode.Bilinear;
        settings.sRGBTexture = true; settings.alphaIsTransparency = true; settings.npotScale = TextureImporterNPOTScale.None; settings.readable = false;
        settings.spriteGenerateFallbackPhysicsShape = false;
        importer.SetTextureSettings(settings); importer.textureCompression = compression; importer.SaveAndReimport();
    }

    private static void BuildFont()
    {
        const string path = Root + "Rubik SDF.asset", contourPath = Root + "Rubik SDF Contorno.mat";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (!font)
        {
            var characters = new StringBuilder();
            for (char c = ' '; c <= '~'; c++) characters.Append(c);
            for (char c = '\u00A0'; c <= '\u00FF'; c++) characters.Append(c);
            characters.Append("–—‘’“”…‹›•−");
            font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(SourceFont), 72, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            AssetDatabase.CreateAsset(font, path);
            font.TryAddCharacters(characters.ToString(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log("Rubik SDF falls back for: " + missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            font.atlasTexture.name = "Rubik SDF Atlas"; font.material.name = "Rubik SDF Material";
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font); AssetDatabase.AddObjectToAsset(font.material, font);
            font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fallback) };
            EditorUtility.SetDirty(font);
        }
        if (!AssetDatabase.LoadAssetAtPath<Material>(contourPath))
        {
            var contour = new Material(font.material) { name = "Rubik SDF Contorno" };
            contour.EnableKeyword("OUTLINE_ON"); contour.EnableKeyword("UNDERLAY_ON");
            contour.SetColor(ShaderUtilities.ID_OutlineColor, ScreenKit.Shade); contour.SetFloat(ShaderUtilities.ID_OutlineWidth, .16f);
            contour.SetFloat(ShaderUtilities.ID_FaceDilate, .14f);
            contour.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(ScreenKit.Shade.r, ScreenKit.Shade.g, ScreenKit.Shade.b, .85f));
            contour.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.35f); contour.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .4f);
            AssetDatabase.CreateAsset(contour, contourPath);
        }
        AssetDatabase.SaveAssets();
    }
}
