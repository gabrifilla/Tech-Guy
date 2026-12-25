using UnityEngine;
using UnityEngine.UI;

/// <summary>Red light on the edge of the screen, on the side the hit came from. The middle is never covered.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class PlayerHurtEdge : Graphic
{
    private const int Side = 16, Around = Side * 4;
    private const float Depth = .2f; // Of the height of the screen, where it is strongest.
    private static readonly float[] Into = { 0f, .4f, 1f }, Left = { 1f, .32f, 0f };

    private Vector2 _from;
    private float _strength;
    private Canvas _root; // Not the inherited one: Graphic forgets its canvas while that is disabled.

    /// <summary>Its own canvas, under the HUD and every menu.</summary>
    public static PlayerHurtEdge Create()
    {
        var root = new GameObject("Borda do dano", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -10;
        var edge = new GameObject("Borda", typeof(RectTransform)).AddComponent<PlayerHurtEdge>();
        edge._root = canvas;
        var rect = edge.rectTransform; rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        edge.raycastTarget = false; edge.color = new Color(.95f, .04f, .07f);
        return edge;
    }

    /// <param name="from">Side of the screen, up is up. Zero lights the whole edge, weaker.</param>
    public void Show(Vector2 from, float strength)
    {
        _from = from.sqrMagnitude > .0001f ? from.normalized : Vector2.zero; _strength = strength;
        _root.enabled = true; SetVerticesDirty(); Fade(1f);
    }

    public void Fade(float amount) { canvasRenderer.SetAlpha(amount); if (amount <= 0f) _root.enabled = false; }

    public void Remove() { if (this) Destroy(_root.gameObject); }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect(); Vector2 half = rect.size * .5f, centre = rect.center;
        for (int i = 0; i < Around; i++)
        {
            Vector2 at = Border(i);
            float weight = _from == Vector2.zero ? .5f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, .95f, Vector2.Dot(at.normalized, _from)));
            float depth = rect.height * Depth * Mathf.Lerp(.35f, 1f, weight);
            for (int ring = 0; ring < Into.Length; ring++)
            {
                Color tint = color; tint.a *= _strength * weight * Left[ring];
                float inside = depth * Into[ring];
                mesh.AddVert(centre + new Vector2(at.x * (half.x - inside), at.y * (half.y - inside)), tint, Vector4.zero);
            }
        }
        for (int i = 0; i < Around; i++)
            for (int ring = 0; ring < Into.Length - 1; ring++)
            {
                int a = i * Into.Length + ring, b = (i + 1) % Around * Into.Length + ring;
                mesh.AddTriangle(a, b, b + 1); mesh.AddTriangle(a, b + 1, a + 1);
            }
    }

    // Around the border from the lower left corner, between -1 and 1.
    private static Vector2 Border(int i)
    {
        float t = i % Side / (float)Side * 2f - 1f;
        return (i / Side) switch { 0 => new Vector2(t, -1f), 1 => new Vector2(1f, t), 2 => new Vector2(-t, 1f), _ => new Vector2(-1f, -t) };
    }
}
