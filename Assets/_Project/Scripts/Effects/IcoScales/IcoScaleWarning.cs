using UnityEngine;

/// <summary>
/// Gives a ground warning a second material that repaints it only over Ico's scales, so a strike of the player never
/// hides an enemy attack. Without the look asset the renderer keeps its single material.
/// </summary>
public static class IcoScaleWarning
{
    private static Material _mark; // The same for every warning: it only writes stencil.

    public static Material Attach(Renderer renderer, Material main)
    {
        var look = IcoScaleLook.Load();
        if (!look || !look.warningShader || !look.warningMarkShader) { renderer.sharedMaterial = main; return null; }
        var over = new Material(look.warningShader) { name = "Warning over scales (owned)", hideFlags = HideFlags.DontSave };
        if (!_mark) _mark = new Material(look.warningMarkShader) { name = "Warning mark (shared)", hideFlags = HideFlags.DontSave };
        renderer.sharedMaterials = new[] { main, _mark, over };
        return over;
    }
}
