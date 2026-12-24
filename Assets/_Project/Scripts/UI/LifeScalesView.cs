using UnityEngine;
using UnityEngine.UI;

/// <summary>Ico's scales as the life bar: each one holds a tenth of the maximum and drains from the top.</summary>
public sealed class LifeScalesView : MonoBehaviour
{
    [SerializeField] private Image[] _bases, _fills, _frames;
    [SerializeField] private Sprite _full, _empty, _open;

    public void Bind(Image[] bases, Image[] fills, Image[] frames, Sprite full, Sprite empty, Sprite open)
    { _bases = bases; _fills = fills; _frames = frames; _full = full; _empty = empty; _open = open; }

    public void Show(float ratio)
    {
        float filled = Mathf.Clamp01(ratio) * _bases.Length;
        for (int i = 0; i < _bases.Length; i++)
        {
            float amount = Mathf.Clamp01(filled - i);
            // Alive with almost nothing left still shows a line of red.
            if (i == 0 && ratio > 0f) amount = Mathf.Max(amount, .08f);
            bool partial = amount > 0f && amount < .999f;
            _bases[i].sprite = partial ? _open : amount > 0f ? _full : _empty;
            _fills[i].enabled = _frames[i].enabled = partial;
            if (partial) _fills[i].fillAmount = amount;
        }
    }
}
