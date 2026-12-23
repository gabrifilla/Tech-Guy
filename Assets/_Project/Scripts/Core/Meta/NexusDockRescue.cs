using UnityEngine;

/// <summary>
/// Ties a dock to the save. Resident not rescued: the dock stays absent. Rescued and never built: once the arrival is
/// quiet (no results, no conversation) it gives the signal and builds itself as the player walks. The moment it is whole
/// a key goes into the profile's seen list, and from then on the dock is born mounted. The save format does not change.
/// </summary>
public sealed class NexusDockRescue : MonoBehaviour
{
    [SerializeField] private NexusDock _dock;
    [SerializeField] private string _allyId = "";
    [SerializeField, Tooltip("Chave gravada na lista de diálogos vistos. Nunca renomear.")] private string _mountedKey = "";
    [SerializeField] private RunResultsPresenter _results;
    [SerializeField, Min(0f), Tooltip("Sossego contínuo antes do sinal. Maior que a espera da conversa de chegada do prólogo (1,2 s).")] private float _quietSeconds = 1.6f;

    private MetaProgressStore _store;
    private bool _pending, _listening;
    private float _quiet;

    public void Configure(NexusDock dock, string allyId, string mountedKey, RunResultsPresenter results)
    { _dock = dock; _allyId = allyId; _mountedKey = mountedKey; _results = results; }

    private void Start()
    {
        _quiet = 0f; _pending = _listening = false;
        if (!_dock) { Debug.LogError("NexusDockRescue requires a dock.", this); enabled = false; return; }
        _store = MetaProgressStore.CreateDefault();
        var profile = _store.Load();
        bool rescued = profile.HasAlly(_allyId), mounted = rescued && profile.HasSeenDialogue(_mountedKey);
        _dock.SetState(mounted ? NexusDockState.Mounted : NexusDockState.Absent, false);
        _pending = rescued && !mounted;
        if (!_pending) return;
        _dock.Changed += OnDockChanged; _listening = true;
    }

    private bool Busy => Time.timeScale <= 0f || GameplayModal.IsOpen || (_results && _results.BlocksInput);

    private void Update()
    {
        if (!_pending) return;
        if (Busy) { _quiet = 0f; return; }
        _quiet += Time.deltaTime;
        if (_quiet < _quietSeconds) return;
        _pending = false;
        if (_dock.State == NexusDockState.Absent) _dock.SetState(NexusDockState.Signal, true);
    }

    private void OnDockChanged(NexusDock dock)
    {
        if (dock.State != NexusDockState.Mounted) return;
        StopListening();
        _store.RecordDialogueSeen(_mountedKey);
    }

    private void StopListening() { if (_listening && _dock) _dock.Changed -= OnDockChanged; _listening = false; }
    private void OnDestroy() => StopListening();
}
