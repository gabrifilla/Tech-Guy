using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Round floor plate that stays calm until somebody alive steps on it, player or enemy. Then it warns for one second,
/// shocks everyone standing on it once and goes dark while it recharges. Runs on scaled time, so pause and hitstop hold it.
/// </summary>
public sealed class FloorCapacitor : MonoBehaviour, IRoomHazard
{
    public enum State { Ready, Warning, Discharge, Recharge }

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseId = Shader.PropertyToID("_BaseColor");
    private static readonly Color Dark = new Color(.05f, .07f, .09f);

    [SerializeField, Min(.1f)] private float _radius = 2.2f;
    [SerializeField, Min(.1f)] private float _warningSeconds = 1f;
    [SerializeField, Min(.05f)] private float _dischargeSeconds = .5f;
    [SerializeField, Min(0f)] private float _rechargeSeconds = 6f;
    [SerializeField, Min(0f)] private float _playerDamage = 30f;
    [SerializeField, Min(0f)] private float _enemyDamage = 60f;
    [SerializeField, Tooltip("Off: dark, harmless and nothing arms it.")] private bool _powered = true;
    [SerializeField] private Renderer _ring, _fill;
    [SerializeField] private Light _light;
    [SerializeField] private LineRenderer[] _arcs;

    private readonly HashSet<Actor> _hit = new HashSet<Actor>();
    private readonly Collider[] _overlaps = new Collider[64];
    private MaterialPropertyBlock _block;
    private float _elapsed;

    public State Current { get; private set; }
    public bool Powered => _powered;
    /// <summary>Progress of the current state, 0 to 1; Ready has none.</summary>
    public float Progress => Current == State.Ready ? 0f : Mathf.Clamp01(_elapsed / Duration);
    private float Duration => Current == State.Warning ? _warningSeconds : Current == State.Discharge ? _dischargeSeconds : _rechargeSeconds;

    public void Configure(float radius, Renderer ring, Renderer fill, Light light, LineRenderer[] arcs)
    { _radius = radius; _ring = ring; _fill = fill; _light = light; _arcs = arcs; }

    /// <summary>Switched on it starts Ready, so it never shocks without the full warning.</summary>
    public void SetPowered(bool powered)
    {
        if (_powered == powered) return;
        _powered = powered;
        if (_block != null) Enter(State.Ready); // before Awake there is nothing to reset
    }

    private void Awake() { _block = new MaterialPropertyBlock(); Enter(State.Ready); }
    private void OnDisable() { if (_block != null) Enter(State.Ready); } // never resumes halfway after being culled

    private void Update()
    {
        if (!_powered || Time.deltaTime <= 0f) return;
        _elapsed += Time.deltaTime;
        if (Current == State.Ready) { if (Touch(false)) Enter(State.Warning); return; }
        if (_elapsed >= Duration) Enter(Current == State.Recharge ? State.Ready : Current + 1);
        if (Current == State.Discharge) { Touch(true); DrawArcs(); }
        Paint();
    }

    private void Enter(State state)
    {
        Current = state; _elapsed = 0f; _hit.Clear();
        if (_arcs != null) foreach (var arc in _arcs) if (arc) arc.enabled = state == State.Discharge;
        Paint();
    }

    /// <summary>Is anyone alive on the plate? With <paramref name="shock"/>, also hits each of them once per discharge.</summary>
    private bool Touch(bool shock)
    {
        bool found = false;
        int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, _radius, _overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var actor = _overlaps[i].GetComponentInParent<Actor>();
            if (!actor || actor.IsDead) continue;
            // The feet decide, so a wide collider beside the plate is safe.
            Vector3 feet = actor.transform.position - transform.position; feet.y = 0f;
            if (feet.sqrMagnitude > _radius * _radius) continue;
            found = true;
            if (!shock) break;
            if (_hit.Add(actor)) EnvironmentDamage.Deal(actor, actor is PlayerActor ? _playerDamage : _enemyDamage);
            if (Current != State.Discharge) break; // that hit may have switched it off
        }
        return found;
    }

    private void Paint()
    {
        Color ring = Dark, ringGlow = Color.black, fill = Dark, fillGlow = Color.black; float t = Progress, size = 0f;
        if (Current == State.Ready && _powered) { ring = new Color(.12f, .5f, .6f); ringGlow = new Color(0f, .7f, .95f); }
        else if (Current == State.Warning)
        {
            float blink = .5f + .5f * Mathf.Sin(t * t * 40f);
            ring = fill = new Color(.9f, .55f, .12f); size = Mathf.Lerp(.12f, 1f, t);
            ringGlow = new Color(1.6f, .75f, .1f); fillGlow = ringGlow * Mathf.Lerp(.45f, 1.2f, t) * Mathf.Lerp(.6f, 1f, blink);
        }
        else if (Current == State.Discharge)
        {
            // The plate stays below the ring so the white arcs read against it.
            ring = new Color(.7f, .95f, 1f); ringGlow = new Color(1.1f, 2.6f, 3.2f) * Mathf.Lerp(1f, .4f, t);
            fill = new Color(.05f, .3f, .4f); fillGlow = new Color(0f, .35f, .5f) * Mathf.Lerp(1f, .4f, t); size = 1f;
        }
        Set(_ring, ring, ringGlow); Set(_fill, fill, fillGlow);
        if (_fill) { _fill.enabled = size > 0f; _fill.transform.localScale = new Vector3(Mathf.Max(size, .01f), 1f, Mathf.Max(size, .01f)); }
        if (!_light) return;
        _light.enabled = size > 0f;
        _light.color = Current == State.Warning ? new Color(1f, .6f, .15f) : new Color(.6f, .93f, 1f);
        _light.intensity = Current == State.Warning ? Mathf.Lerp(2f, 9f, t) : Mathf.Lerp(30f, 8f, t);
    }

    private void Set(Renderer target, Color color, Color glow)
    {
        if (!target) return;
        _block.SetColor(BaseId, color); _block.SetColor(EmissionId, glow); target.SetPropertyBlock(_block);
    }

    private void DrawArcs()
    {
        foreach (var arc in _arcs)
        {
            if (!arc) continue;
            Vector3 end = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * _radius * .95f; int points = arc.positionCount;
            for (int i = 0; i < points; i++)
            {
                float along = i / (points - 1f), loose = Mathf.Sin(along * Mathf.PI) * .35f;
                arc.SetPosition(i, end * along + new Vector3(Random.Range(-loose, loose), .1f + Random.Range(0f, .9f) * Mathf.Sin(along * Mathf.PI), Random.Range(-loose, loose)));
            }
        }
    }
}
