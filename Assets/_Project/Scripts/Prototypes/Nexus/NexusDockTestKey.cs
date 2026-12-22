using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Prototype only: one key rescues the resident, and again takes everything back to the start, so the path can be judged without a save.</summary>
public sealed class NexusDockTestKey : MonoBehaviour
{
    [SerializeField] private NexusDock _dock;
    [SerializeField] private string _resident = "Desconhecido";
    [SerializeField] private Key _key = Key.T;
    [SerializeField] private TMP_Text _label;

    public void Configure(NexusDock dock, string resident, TMP_Text label) { _dock = dock; _resident = resident; _label = label; }

    private void Start() { _dock.Changed += Show; Show(_dock); }
    private void OnDestroy() { if (_dock) _dock.Changed -= Show; }

    private void Update()
    {
        if (Time.timeScale <= 0f || Keyboard.current == null || !Keyboard.current[_key].wasPressedThisFrame) return;
        _dock.SetState(_dock.State == NexusDockState.Absent ? NexusDockState.Signal : NexusDockState.Absent, true);
    }

    private void Show(NexusDock dock)
    {
        if (!_label) return;
        _label.text = dock.State == NexusDockState.Absent ? $"<b>{_key}</b>  Resgatar o {_resident}"
            : $"<b>{_key}</b>  Recomeçar   |   " + (dock.State == NexusDockState.Signal ? $"{_resident} resgatado: siga até a doca" : "Doca montada");
    }
}
