using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum NoirTramState { Waiting, Warning, Passing }

[Serializable]
public sealed class NoirTramTuning
{
    [Tooltip("De uma passagem à outra, em segundos.")]
    [Min(1f)] public float interval = 14f;
    [Tooltip("Do começo da luta ao primeiro aviso.")]
    [Min(0f)] public float firstWarning = 5f;
    [Tooltip("Sino, farol e listras no chão.")]
    [Min(.1f)] public float warning = 2f;
    [Min(.5f)] public float width = 3f;
    [Min(1f)] public float length = 9f;
    [Min(1f)] public float speed = 20f;
    [Min(0f)] public float playerDamage = 45f;
    [Min(0f)] public float enemyDamage = 150f;
    [Tooltip("Fração do dano em elites e boss.")]
    [Range(0f, 1f)] public float toughShare = .4f;
    [Tooltip("Metros além da borda do trilho em que o empurrão para.")]
    [Min(0f)] public float pushMargin = .9f;
    [Min(.01f)] public float pushSeconds = .22f;
}

/// <summary>
/// Tram that crosses the room along its local z: warns, then hits whoever is on the track once and shoves them off it.
/// Rule and readable state only; its look reads this. Gameplay time, so pause and hitstop hold it.
/// </summary>
public sealed class NoirTram : MonoBehaviour, IRoomHazard
{
    [SerializeField] private NoirTuning _tuning;
    [SerializeField, Min(1f)] private float _trackLength = 30f;
    [SerializeField, Min(0f), Tooltip("Próprios deste trilho. 0 usa o número geral.")] private float _firstWarning, _interval;

    private readonly NoirHazardHits _hits = new NoirHazardHits();
    private readonly List<Actor> _found = new List<Actor>();
    private float _elapsed, _wait;
    private bool _harmless;

    public NoirTramTuning Tuning => _tuning.tram;
    public float TrackLength => _trackLength;
    public bool Powered { get; private set; }
    public NoirTramState State { get; private set; }
    public event Action<NoirTramState> StateChanged;
    /// <summary>0 to 1 during the warning.</summary>
    public float WarningProgress => State == NoirTramState.Warning ? Mathf.Clamp01(_elapsed / Tuning.warning) : 0f;
    /// <summary>Local z of the front while it passes. It enters and leaves completely outside the track.</summary>
    public float Front => State == NoirTramState.Passing ? _elapsed * Tuning.speed - _trackLength * .5f : -_trackLength * .5f;

    private float FirstWarning => _firstWarning > 0f ? _firstWarning : Tuning.firstWarning;
    private float Interval => _interval > 0f ? _interval : Tuning.interval;

    /// <summary>The clock is this track's own, so two trams of a room drift apart. 0 keeps the general number.</summary>
    public void Configure(NoirTuning tuning, float trackLength, float firstWarning = 0f, float interval = 0f)
    { _tuning = tuning; _trackLength = trackLength; _firstWarning = firstWarning; _interval = interval; }

    /// <summary>On restarts the clock. Off cancels a warning; a tram already in the room leaves without hurting anybody.</summary>
    public void SetPowered(bool powered)
    {
        Powered = powered; _hits.Clear();
        if (powered) { _wait = FirstWarning; Enter(NoirTramState.Waiting); }
        else if (State == NoirTramState.Passing) _harmless = true;
        else Enter(NoirTramState.Waiting);
    }

    private void OnDisable() { Powered = false; _hits.Clear(); Enter(NoirTramState.Waiting); }

    private void Update() => Tick(Time.deltaTime);

    internal void Tick(float delta)
    {
        if (delta <= 0f || !Powered && State != NoirTramState.Passing) return;
        _hits.Tick(delta);
        float before = Front; _elapsed += delta;
        switch (State)
        {
            case NoirTramState.Waiting: if (_elapsed >= _wait) Enter(NoirTramState.Warning); break;
            case NoirTramState.Warning: if (_elapsed >= Tuning.warning) Enter(NoirTramState.Passing); break;
            case NoirTramState.Passing:
                if (!_harmless) Hit(before - Tuning.length, Front);
                if (Front - Tuning.length < _trackLength * .5f) break;
                _wait = Mathf.Max(0f, Interval - Tuning.warning - _elapsed);
                Enter(NoirTramState.Waiting); break;
        }
    }

    private void Enter(NoirTramState state)
    {
        _elapsed = 0f; _harmless = false;
        if (state == NoirTramState.Passing) _hits.Clear();
        if (State == state) return;
        State = state; StateChanged?.Invoke(state);
    }

    private void Hit(float tail, float front)
    {
        float half = _trackLength * .5f; tail = Mathf.Max(tail, -half); front = Mathf.Min(front, half);
        if (front <= tail) return;
        float side = Tuning.width * .5f;
        _hits.Find(transform.TransformPoint(0f, 0f, (tail + front) * .5f), new Vector3(side, 1f, (front - tail) * .5f), transform.rotation, _found);
        foreach (var actor in _found)
        {
            // The feet decide, so a wide collider beside the track is safe.
            Vector3 local = transform.InverseTransformPoint(actor.transform.position);
            if (Mathf.Abs(local.x) > side || local.z < tail || local.z > front) continue;
            if (!_hits.Deal(actor, Tuning.playerDamage, Tuning.enemyDamage, Tuning.toughShare)) continue;
            _hits.Shove(actor, Out(actor.transform.position, local.x, side + Tuning.pushMargin), Tuning.pushSeconds);
            if (!Powered || _harmless) return; // the hit may have ended the fight
        }
    }

    // To the nearest side, or to the other one when something blocks it.
    private Vector3 Out(Vector3 from, float x, float edge)
    {
        float near = x < 0f ? -1f : 1f;
        Vector3 offset = transform.right * (near * edge - x);
        if (!NavMesh.Raycast(from, from + offset, out _, NavMesh.AllAreas)) return offset;
        Vector3 other = transform.right * (-near * edge - x);
        return NavMesh.Raycast(from, from + other, out _, NavMesh.AllAreas) ? offset : other;
    }
}
