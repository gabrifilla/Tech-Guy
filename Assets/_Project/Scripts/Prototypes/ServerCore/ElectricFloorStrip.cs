using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Floor strip that warns for one second and then shocks whoever is on it, player and enemies alike, once per discharge.
/// Reference room prototype. Runs on scaled time, so pause and hitstop hold it.
/// </summary>
public sealed class ElectricFloorStrip : MonoBehaviour, IRoomHazard
{
    public enum State { Idle, Warning, Discharge }

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Vector2 _size = new Vector2(1.8f, 9f);
    [SerializeField, Min(0f)] private float _idleSeconds = 3.5f;
    [SerializeField, Min(.1f)] private float _warningSeconds = 1f;
    [SerializeField, Min(.05f)] private float _dischargeSeconds = .55f;
    [SerializeField, Min(0f)] private float _startOffset;
    [SerializeField, Min(0f)] private float _playerDamage = 30f;
    [SerializeField, Min(0f)] private float _enemyDamage = 60f;
    [SerializeField, Tooltip("Off: dark, harmless and its clock stops.")] private bool _powered = true;
    [SerializeField, Tooltip("Off: only enemies are shocked.")] private bool _hurtsPlayer = true;
    [SerializeField] private Renderer _surface;
    [SerializeField] private LineRenderer[] _arcs;

    private readonly HashSet<Actor> _hit = new HashSet<Actor>();
    private readonly Collider[] _overlaps = new Collider[64];
    private MaterialPropertyBlock _block;
    private float _elapsed;

    public State Current { get; private set; }
    public float WarningSeconds => _warningSeconds;
    public bool Powered => _powered;
    public bool HurtsPlayer { get => _hurtsPlayer; set => _hurtsPlayer = value; }

    public void Configure(Vector2 size, float startOffset, Renderer surface, LineRenderer[] arcs)
    { _size = size; _startOffset = startOffset; _surface = surface; _arcs = arcs; }

    /// <summary>Either way the strip restarts from Idle with its offset, so it never shocks without the full warning.</summary>
    public void SetPowered(bool powered)
    {
        if (_powered == powered) return;
        _powered = powered;
        if (_block != null) Restart(); // before Awake there is nothing to restart
    }

    private void Awake() { _block = new MaterialPropertyBlock(); Restart(); }
    private void OnDisable() { if (_block != null) Restart(); } // never resumes halfway after being culled

    private void Restart() { Current = State.Idle; _elapsed = -_startOffset; _hit.Clear(); ShowArcs(false); Paint(); }

    private void Update()
    {
        if (!_powered) return;
        _elapsed += Time.deltaTime;
        float duration = Current == State.Idle ? _idleSeconds : Current == State.Warning ? _warningSeconds : _dischargeSeconds;
        if (_elapsed >= duration)
        {
            _elapsed -= duration;
            Current = Current == State.Discharge ? State.Idle : Current + 1;
            _hit.Clear();
            ShowArcs(Current == State.Discharge);
        }
        if (Current == State.Discharge && Time.deltaTime > 0f) { Shock(); DrawArcs(); }
        Paint();
    }

    private void Shock()
    {
        int count = Physics.OverlapBoxNonAlloc(transform.position + Vector3.up, new Vector3(_size.x * .5f, 1f, _size.y * .5f), _overlaps,
            transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count && Current == State.Discharge; i++) // a hit may switch the strip off
        {
            var actor = _overlaps[i].GetComponentInParent<Actor>();
            if (!actor || actor.IsDead || (!_hurtsPlayer && actor is PlayerActor)) continue;
            // The feet decide, so a wide collider beside the strip is safe.
            Vector3 local = transform.InverseTransformPoint(actor.transform.position);
            if (Mathf.Abs(local.x) > _size.x * .5f || Mathf.Abs(local.z) > _size.y * .5f || !_hit.Add(actor)) continue;
            EnvironmentDamage.Deal(actor, actor is PlayerActor ? _playerDamage : _enemyDamage);
        }
    }

    private void Paint()
    {
        if (!_surface) return;
        Color baseColor, emission;
        if (Current == State.Discharge) { baseColor = new Color(.7f, .95f, 1f); emission = new Color(1.1f, 2.6f, 3.2f); }
        else if (Current == State.Warning)
        {
            float t = Mathf.Clamp01(_elapsed / _warningSeconds);
            float blink = .5f + .5f * Mathf.Sin(t * t * 40f);
            baseColor = new Color(.9f, .55f, .12f); emission = new Color(1.6f, .75f, .1f) * Mathf.Lerp(.35f, 1.3f, t) * Mathf.Lerp(.55f, 1f, blink);
        }
        else { baseColor = new Color(.1f, .15f, .19f); emission = new Color(0f, .05f, .07f); }
        _block.SetColor(BaseId, baseColor); _block.SetColor(EmissionId, emission);
        _surface.SetPropertyBlock(_block);
    }

    private void ShowArcs(bool visible) { foreach (var arc in _arcs) if (arc) arc.enabled = visible; }

    private void DrawArcs()
    {
        foreach (var arc in _arcs)
        {
            if (!arc) continue;
            int points = arc.positionCount;
            for (int i = 0; i < points; i++)
                arc.SetPosition(i, new Vector3(Random.Range(-.45f, .45f) * _size.x, Random.Range(.08f, .75f), Mathf.Lerp(-.5f, .5f, i / (points - 1f)) * _size.y));
        }
    }
}
