using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Ico's eye in the Asura slot: it opens as the energy grows and lights the frame when Asura is ready.</summary>
public sealed class AsuraEyeView : MonoBehaviour
{
    [SerializeField] private Image _eye, _charge, _ready;
    [SerializeField] private TMP_Text _energy;
    [SerializeField] private Sprite _closed, _half, _wide;
    private int _shownEnergy = -1;

    public void Bind(Image eye, Image charge, Image ready, TMP_Text energy, Sprite closed, Sprite half, Sprite wide)
    { _eye = eye; _charge = charge; _ready = ready; _energy = energy; _closed = closed; _half = half; _wide = wide; }

    public void Show(int energy, bool usable, bool active)
    {
        bool full = energy >= AsuraMomentum.Maximum;
        _eye.sprite = full || active ? _wide : energy * 2 >= AsuraMomentum.Maximum ? _half : _closed;
        _charge.fillAmount = energy / (float)AsuraMomentum.Maximum;
        _charge.enabled = !full;
        _ready.enabled = full || active;
        // Full but not usable this instant (another punch, a pause): the light dims, the eye stays open.
        _ready.color = new Color(1f, 1f, 1f, usable || active ? 1f : .45f);
        if (_shownEnergy == energy) return;
        _shownEnergy = energy;
        _energy.text = full || energy <= 0 ? "" : energy.ToString();
    }
}
