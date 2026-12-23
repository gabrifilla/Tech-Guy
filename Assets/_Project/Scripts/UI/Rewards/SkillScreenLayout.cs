using UnityEngine;

/// <summary>
/// Measures of the approved skill screen (1920x1080 reference, Y down). With one to three cards the numbers are the ones
/// of the approved picture; four cards (elite rooms) use the same composition a little smaller.
/// </summary>
public static class SkillScreenLayout
{
    public const float Width = 1920f, Height = 1080f;
    public const float CardX = 872f, TextX = 1040f, ValueX = 1278f, TextRight = 1482f, PlateX = 1508f, PlateWidth = 366f;
    public const float FooterY = 1004f, PlateBottom = 990f;
    /// <summary>Line box of the approved text, in font sizes. Labels are placed by it whatever the font is.</summary>
    public const float LineBox = 1.36f;

    public static float Shrink(int cards) => cards > 3 ? .8f : 1f;
    public static float CardSize(int cards, float focus) => Mathf.Lerp(196f, 300f, focus) * Shrink(cards);

    /// <summary>Center of card <paramref name="index"/>. <paramref name="focus"/> goes from 0 to 1 per card, so the column slides when it changes.</summary>
    public static float CardCenter(int index, int cards, float[] focus)
    {
        float k = Shrink(cards);
        float y = cards > 3 ? 160f + 35f * focus[0] : 202f + 44f * focus[0] + 136.5f * (3 - cards);
        for (int i = 0; i < index; i++) y += k * (273f + 44f * (focus[i] + focus[i + 1]));
        return y;
    }

    public static Rect Box(float cx, float cy, float size) => new Rect(cx - .62f * size, cy - .9f * size, 1.24f * size, 1.4f * size);
    public static Rect Halo(float cx, float cy, float size) => new Rect(cx - 1.02f * size, cy - 1.02f * size, 2.04f * size, 2.04f * size);
    /// <summary>The drawing overflows the scale at the top and is trimmed at the sides and the tip.</summary>
    public static Rect Art(float cx, float cy, float size, bool fillsCanvas) => fillsCanvas
        ? new Rect(cx - .51f * size, cy - .57f * size, 1.02f * size, 1.02f * size)
        : new Rect(cx - .65f * size, cy - .71f * size, 1.3f * size, 1.3f * size);
}
