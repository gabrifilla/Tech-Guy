using UnityEngine;

/// <summary>
/// The colour rule of the noir for effects that are born coloured: red is only the warning of an enemy attack, everything
/// else that is not Dante's has no hue. Outside a noir room every method returns the colour it received.
/// </summary>
public static class NoirPalette
{
    public static readonly Color Red = new Color(1f, .03f, .07f, 1f);

    private static int _rooms;
    public static bool Active => _rooms > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay() => _rooms = 0;

    internal static void Enter() => _rooms++;
    internal static void Exit() => _rooms = Mathf.Max(0, _rooms - 1);

    /// <summary>Attack that is coming: area on the floor, line of a shot or the shot itself.</summary>
    public static Color Danger(Color color) => Active ? new Color(Red.r, Red.g, Red.b, color.a) : color;

    /// <summary>Inside of a warning: lighter than its line, so whoever stands on it is still seen.</summary>
    public static Color DangerFill(Color color) => Active ? new Color(Red.r, Red.g, Red.b, color.a * .5f) : color;

    /// <summary>Warnings are cut at the edge of a noir room. Outside the noir, <paramref name="ordinary"/> comes back.</summary>
    public static Material Warning(Material ordinary, bool fill)
    {
        var style = Active ? NoirStyle.Load() : null; var source = !style ? null : fill ? style.materials.warningFill : style.materials.warning;
        if (!source) return ordinary;
        Object.Destroy(ordinary); return new Material(source);
    }

    /// <summary>Anything else that belongs to an enemy: marks, auras, dust of a blow.</summary>
    public static Color Plain(Color color) => Active ? new Color(1f, 1f, 1f, color.a) : color;

    /// <summary>
    /// Shared ground rings also draw Dante's boons. The shared warning is the only one between pure red and white (green equal
    /// to blue): it stays red instead of fading to white, which would vanish inside a light pool.
    /// </summary>
    public static Color GroundRing(Color color)
    {
        if (!Active) return color;
        bool warning = color.r > .85f && Mathf.Abs(color.g - color.b) < .01f && color.r - color.g > .05f;
        return warning ? Danger(color) : color;
    }
}
