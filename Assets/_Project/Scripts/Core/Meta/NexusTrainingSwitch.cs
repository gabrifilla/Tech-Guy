using UnityEngine;

/// <summary>
/// The button beside the training ring: turns the electric strip on and off. <see cref="LobbyInteraction"/> owns the key,
/// its prompt and the block on abilities; this only knows the strip and the two looks of the button.
/// </summary>
public sealed class NexusTrainingSwitch : MonoBehaviour
{
    [SerializeField] private ElectricFloorStrip _strip;
    [SerializeField] private GameObject _onLook;
    [SerializeField] private GameObject _offLook;

    public bool IsOn => _strip && _strip.Powered;
    public string Prompt => IsOn ? "Desligar a faixa elétrica" : "Ligar a faixa elétrica";

    public void Configure(ElectricFloorStrip strip, GameObject onLook, GameObject offLook) { _strip = strip; _onLook = onLook; _offLook = offLook; }

    private void Start() => Show();

    public void Toggle()
    {
        if (!_strip) return;
        _strip.SetPowered(!_strip.Powered);
        Show();
    }

    private void Show()
    {
        if (_onLook) _onLook.SetActive(IsOn);
        if (_offLook) _offLook.SetActive(!IsOn);
    }
}
