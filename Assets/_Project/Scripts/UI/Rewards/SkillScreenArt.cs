using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Pieces of the skill screen, loaded once per view. IMGUI has no mask, so each drawing is trimmed to the scale the first
/// time it shows up and kept until the view is destroyed.
/// </summary>
public sealed class SkillScreenArt : IDisposable
{
    public const string Folder = "UI/Habilidades/";
    public static readonly string[] Pieces = { "fundo", "dante_silhueta", "ico_olho", "ico_brilho", "escama_moldura", "escama_fundo", "escama_luz",
        "escama_halo", "escama_mascara", "placa_termos", "placa_termos_ponta", "placa_termos_seta", "placa_termos_facetas", "placa_detalhes",
        "placa_detalhes_ponta", "placa_detalhes_facetas", "coluna_nivel", "tecla", "icone_combina" };
    private const int Resolution = 512;

    public readonly Texture2D Background, Dante, Eye, Glow, Frame, Fill, Light, Halo, Plate, PlateTip, PlateArrow, PlateFacets,
        Panel, PanelTip, PanelFacets, LevelColumn, Key, Combo;
    /// <summary>Resources/UI/Habilidades/fonte (.ttf or .otf) when it exists; null keeps the project's default interface font.</summary>
    public readonly Font Font;
    private readonly Texture2D _mask;
    private byte[] _maskAlpha;
    private int _maskWidth, _maskHeight;
    private readonly Dictionary<string, Texture2D> _trimmed = new Dictionary<string, Texture2D>();

    public SkillScreenArt()
    {
        Background = Piece("fundo"); Dante = Piece("dante_silhueta"); Eye = Piece("ico_olho"); Glow = Piece("ico_brilho");
        Frame = Piece("escama_moldura"); Fill = Piece("escama_fundo"); Light = Piece("escama_luz"); Halo = Piece("escama_halo"); _mask = Piece("escama_mascara");
        Plate = Piece("placa_termos"); PlateTip = Piece("placa_termos_ponta"); PlateArrow = Piece("placa_termos_seta"); PlateFacets = Piece("placa_termos_facetas");
        Panel = Piece("placa_detalhes"); PanelTip = Piece("placa_detalhes_ponta"); PanelFacets = Piece("placa_detalhes_facetas");
        LevelColumn = Piece("coluna_nivel"); Key = Piece("tecla"); Combo = Piece("icone_combina");
        Font = Resources.Load<Font>(Folder + "fonte");
    }

    private static Texture2D Piece(string name) => Resources.Load<Texture2D>(Folder + name);

    /// <summary>The drawing at <paramref name="path"/> trimmed to the scale, or null when the card has no drawing.</summary>
    public Texture2D Trimmed(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (_trimmed.TryGetValue(path, out var ready)) return ready;
        var source = Resources.Load<Texture2D>(path);
        var result = source && _mask ? Trim(source, RewardIllustrationCatalog.FillsCanvas(path)) : null;
        _trimmed.Add(path, result);
        return result;
    }

    private Texture2D Trim(Texture2D source, bool fillsCanvas)
    {
        if (_maskAlpha == null)
        {
            var copy = Copy(_mask, _mask.width, _mask.height);
            var pixels = copy.GetPixels32();
            _maskWidth = copy.width; _maskHeight = copy.height; _maskAlpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++) _maskAlpha[i] = pixels[i].a;
            Object.Destroy(copy);
        }
        var result = Copy(source, Resolution, Resolution);
        var art = result.GetPixels32();
        // Same rects the screen uses, for a scale of size 1 centered at the origin.
        Rect box = SkillScreenLayout.Box(0f, 0f, 1f), area = SkillScreenLayout.Art(0f, 0f, 1f, fillsCanvas);
        for (int row = 0; row < Resolution; row++)
        {
            float y = area.yMax - (row + .5f) / Resolution * area.height; // texture rows go up, the layout goes down
            int maskRow = _maskHeight - 1 - Mathf.FloorToInt((y - box.y) / box.height * _maskHeight);
            for (int column = 0; column < Resolution; column++)
            {
                float x = area.x + (column + .5f) / Resolution * area.width;
                int maskColumn = Mathf.FloorToInt((x - box.x) / box.width * _maskWidth);
                bool inside = maskRow >= 0 && maskRow < _maskHeight && maskColumn >= 0 && maskColumn < _maskWidth;
                int index = row * Resolution + column;
                art[index].a = inside ? (byte)(art[index].a * _maskAlpha[maskRow * _maskWidth + maskColumn] / 255) : (byte)0;
            }
        }
        result.SetPixels32(art);
        result.Apply(false, true);
        return result;
    }

    /// <summary>Readable copy of an imported texture (they are not readable on purpose).</summary>
    private static Texture2D Copy(Texture2D source, int width, int height)
    {
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { name = source.name + " (escama)", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            copy.Apply(false);
            return copy;
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
    }

    public void Dispose()
    {
        foreach (var texture in _trimmed.Values) if (texture) Object.Destroy(texture);
        _trimmed.Clear();
    }
}
