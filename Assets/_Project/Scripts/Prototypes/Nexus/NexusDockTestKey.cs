using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Prototype only: one key walks the dock through its states, so the assembly can be judged without a save.</summary>
public sealed class NexusDockTestKey : MonoBehaviour
{
    [SerializeField] private NexusDock _dock;
    [SerializeField] private string _dockName = "Doca do Desconhecido";
    [SerializeField] private Key _key = Key.T;
    [SerializeField] private TMP_Text _label;

    public void Configure(NexusDock dock, string dockName, TMP_Text label) { _dock = dock; _dockName = dockName; _label = label; }

    private void Start() { _dock.Changed += Show; Show(_dock); }
    private void OnDestroy() { if (_dock) _dock.Changed -= Show; }

    private void Update()
    {
        if (Time.timeScale <= 0f || Keyboard.current == null || !Keyboard.current[_key].wasPressedThisFrame) return;
        _dock.SetState((NexusDockState)(((int)_dock.State + 1) % 3), true);
    }

    private void Show(NexusDock dock)
    {
        if (!_label) return;
        string state = dock.State == NexusDockState.Absent ? dock.IsTransitioning ? "se desmontando" : "ausente"
            : dock.State == NexusDockState.Signal ? "sinal" : dock.IsTransitioning ? "montando" : "montada";
        _label.text = $"<b>{_key}</b>  {_dockName}: {state}";
    }
}
