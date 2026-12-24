using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared look of the screens approved on 24/12/2026 (HUD, conversation, combat speech, title): art folder, font, colors
/// and placement in the 1920x1080 reference used by SourceArt/UI/TelasNovas/LEIA.txt.
/// </summary>
public static class ScreenKit
{
    public const string Folder = "UI/Telas/";
    public static readonly Vector2 Reference = new Vector2(1920, 1080);
    public static readonly Vector2 TopLeft = new Vector2(0, 1), TopRight = new Vector2(1, 1), BottomLeft = new Vector2(0, 0),
        BottomRight = new Vector2(1, 0);
    public static readonly Color Ink = new Color32(238, 243, 251, 255), Muted = new Color32(152, 167, 185, 255), Shade = new Color32(4, 7, 13, 255),
        Ico = new Color32(207, 155, 255, 255), Dante = new Color32(159, 192, 255, 255), Unknown = new Color32(143, 227, 245, 255),
        KeyBack = new Color32(34, 49, 74, 255), KeyInk = new Color32(223, 233, 245, 255), Number = new Color32(232, 238, 248, 255),
        NumberMuted = new Color32(185, 196, 216, 255);

    public static Sprite Sprite(string name)
    {
        var sprite = Resources.Load<Sprite>(Folder + name);
        if (!sprite) Debug.LogError("Missing Resources/" + Folder + name);
        return sprite;
    }

    public static TMP_FontAsset Font
    {
        get { var font = Resources.Load<TMP_FontAsset>(Folder + "Rubik SDF"); return font ? font : TMP_Settings.defaultFontAsset; }
    }

    /// <summary>Same font with a dark contour, for text drawn straight over the game.</summary>
    public static Material Contour => Resources.Load<Material>(Folder + "Rubik SDF Contorno");

    public static Color SpeakerColor(string speaker) =>
        speaker == PrologueScript.Dante ? Dante : speaker == Rapport.IcoDisplayName || speaker == PrologueScript.IcoUnnamed ? Ico :
        speaker == PrologueScript.Eraser ? Muted : Unknown;

    public static Canvas OverlayCanvas(GameObject root, int order, bool fitInside = false)
    {
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = order;
        var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = Reference; scaler.matchWidthOrHeight = .5f;
        if (fitInside) scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return canvas;
    }

    public static RectTransform Stretch(string name, Transform parent)
    {
        var rect = NewRect(name, parent);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    /// <summary>
    /// Reference pixels from the top-left of the 1920x1080 screen, held by a screen <paramref name="corner"/>. With
    /// <see cref="TopLeft"/> the same numbers also mean pixels from the top-left of any parent.
    /// </summary>
    public static RectTransform Place(string name, Transform parent, Vector2 corner, float left, float top, float width, float height)
    {
        var rect = NewRect(name, parent);
        rect.anchorMin = rect.anchorMax = corner; rect.pivot = TopLeft; rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(left - corner.x * Reference.x, (1f - corner.y) * Reference.y - top);
        return rect;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image Picture(RectTransform rect, Sprite sprite, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.color = color; image.raycastTarget = false;
        return image;
    }

    /// <summary>Text whose first baseline sits at <paramref name="baseline"/>; <paramref name="x"/> is its left, center or right edge.</summary>
    public static TextMeshProUGUI Text(string name, Transform parent, Vector2 corner, float x, float baseline, float width, float size, Color color,
        HorizontalAlignmentOptions align = HorizontalAlignmentOptions.Left, bool contour = false, float lineHeight = 0f)
    {
        float left = align == HorizontalAlignmentOptions.Right ? x - width : align == HorizontalAlignmentOptions.Center ? x - width * .5f : x;
        var text = Place(name, parent, corner, left, baseline - 5f, width, 10f).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = Font;
        if (contour && Contour) text.fontSharedMaterial = Contour;
        text.fontSize = size; text.color = color; text.raycastTarget = false; text.richText = false;
        text.horizontalAlignment = align; text.verticalAlignment = VerticalAlignmentOptions.Baseline;
        text.textWrappingMode = lineHeight > 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        // TMP adds this percentage of the size to the natural line of the font (1.185 for Rubik).
        if (lineHeight > 0f) text.lineSpacing = (lineHeight - 1.185f) * 100f;
        text.overflowMode = TextOverflowModes.Overflow;
        text.text = "";
        return text;
    }
}
