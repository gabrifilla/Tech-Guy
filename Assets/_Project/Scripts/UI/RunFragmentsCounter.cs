using TMPro;
using UnityEngine;

/// <summary>
/// Fase 1b: run counter of Fragmentos de Dados (top-right, small, no raycast). Owned by the run director; shows only this
/// run's gains.
/// </summary>
public sealed class RunFragmentsCounter : MonoBehaviour
{
    private TMP_Text _text;
    public int Value { get; private set; }

    public static RunFragmentsCounter Create(Transform owner)
    {
        var root = new GameObject("Run fragments counter", typeof(RectTransform));
        if (owner) root.transform.SetParent(owner, false);
        var counter = root.AddComponent<RunFragmentsCounter>();
        ScreenKit.OverlayCanvas(root, 40);
        ScreenKit.Picture(ScreenKit.Place("Fragment", root.transform, ScreenKit.TopRight, 1805, 27, 26, 28), ScreenKit.Sprite("hud/fragmento"), Color.white);
        counter._text = ScreenKit.Text("Value", root.transform, ScreenKit.TopRight, 1842, 48, 70, 25, new Color32(220, 235, 245, 255), contour: true);
        counter.Set(0);
        return counter;
    }

    public void Set(int value)
    {
        Value = value;
        if (_text) _text.text = value.ToString();
    }
}
