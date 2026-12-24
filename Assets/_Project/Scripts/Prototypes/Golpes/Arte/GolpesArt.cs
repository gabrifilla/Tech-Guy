#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Joins <see cref="GolpeSignals"/> and the signals of the Manopla to <see cref="GolpesScales"/>. It only listens. Positions and
/// fuses come from the rule every frame, so what is held there is held here.
/// </summary>
[DefaultExecutionOrder(605)] // Between the native scales and GolpesScales.
[DisallowMultipleComponent]
public sealed class GolpesArt : MonoBehaviour
{
    private struct Loaded { public int Piece; public float Radius; }
    private struct Echo { public Vector3 Point; public float At; }

    private const float PushReach = 4.5f, ChainMemory = .3f;
    private readonly Dictionary<int, int> _fists = new Dictionary<int, int>();
    private readonly Dictionary<int, Loaded> _charges = new Dictionary<int, Loaded>();
    private readonly List<int> _keys = new List<int>();
    private readonly List<Echo> _echoes = new List<Echo>();
    private readonly Collider[] _near = new Collider[96];
    private GolpeSignals _signals;
    private PlayerActor _player;
    private BreakerGauntletCombat _combat;
    private BasicFistSignals _basic;
    private GolpesScales _scales;
    private bool _loading;

    public GolpesScales Scales => _scales;

    public static GolpesArt Attach(GameObject player, GolpeSignals signals)
    {
        var art = player.TryGetComponent(out GolpesArt found) ? found : player.AddComponent<GolpesArt>();
        art.Listen(false); art._signals = signals; art.Listen(art.isActiveAndEnabled);
        return art;
    }

    private void OnEnable() => Listen(_signals != null);
    private void OnDisable() { Listen(false); if (_scales) { _scales.Heavy = false; _scales.Clear(); } _fists.Clear(); _charges.Clear(); _echoes.Clear(); _loading = false; }

    private bool _listening;
    private void Listen(bool on)
    {
        if (on == _listening || _signals == null) return;
        if (on)
        {
            _player = GetComponent<PlayerActor>(); _combat = GetComponent<BreakerGauntletCombat>(); _basic = TryGetComponent(out CharControlScript character) ? character.BasicFists : null;
            if (!_player || !_combat) return;
        }
        _listening = on;
        if (on)
        {
            _signals.Changed += OnChanged; _signals.FistBorn += OnFistBorn; _signals.FistHit += OnFistHit; _signals.FistEnded += OnFistEnded;
            _signals.ChargeChanged += OnCharge; _signals.ChargeExploded += OnExploded; _signals.ChargeCancelled += OnChargeCancelled;
            _combat.Finisher.Struck += OnStruck; _combat.AsuraSignals.Punched += OnPunched;
            if (_basic != null) { _basic.Thrown += OnThrown; _basic.Landed += OnLanded; _basic.Cancelled += OnCancelled; }
            return;
        }
        _signals.Changed -= OnChanged; _signals.FistBorn -= OnFistBorn; _signals.FistHit -= OnFistHit; _signals.FistEnded -= OnFistEnded;
        _signals.ChargeChanged -= OnCharge; _signals.ChargeExploded -= OnExploded; _signals.ChargeCancelled -= OnChargeCancelled;
        if (_combat) { _combat.Finisher.Struck -= OnStruck; _combat.AsuraSignals.Punched -= OnPunched; }
        if (_basic != null) { _basic.Thrown -= OnThrown; _basic.Landed -= OnLanded; _basic.Cancelled -= OnCancelled; }
    }

    // The native scales create their field with the first strike; the first fist of the test must already have it.
    private bool Ready { get { if (!_scales && _player) _scales = GolpesScales.Ensure(IcoScaleField.Ensure(gameObject, _player.HandTransform)); return _scales; } }

    // ------------------------------------------------------------------ Peso-Pesado

    // The size of a strike in the air never changes: the key is worth from the next one on.
    private void Resize() { if (Ready && !_combat.IsExecuting && (_basic == null || !_basic.Flying)) _scales.Heavy = _signals.Current.Weight; }
    private void OnChanged(GolpesOn on) => Resize();

    private void OnThrown(BasicFistThrow fist)
    {
        if (!Ready) return;
        _scales.Heavy = _signals.Current.Weight; _scales.Cock(fist.Final ? 2 : fist.Index, fist.Side, fist.Seconds);
    }
    private void OnCancelled() { if (_scales) _scales.CancelCock(); }
    private void OnLanded(BasicFistHit fist) { if (_scales) _scales.CancelCock(); if (fist.Final && fist.Hit) ShoveNear(); }
    private void OnStruck(GauntletFinisherHit hit) { if (hit.Hit) ShoveNear(); }
    private void OnPunched(AsuraPunch punch) { if (!_signals.Current.Weight || !Ready) return; foreach (var fist in punch.Fists) if (fist.Target) _scales.Shove(fist.Target.transform); }

    // Whoever is not really pushed draws nothing: the track only exists at the speed of a push.
    private void ShoveNear()
    {
        if (!_signals.Current.Weight || !Ready) return;
        int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, PushReach, _near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++) { Actor enemy = _near[i].GetComponentInParent<Actor>(); _near[i] = null; if (enemy && !(enemy is PlayerActor)) _scales.Shove(enemy.transform); }
    }

    private void FollowSlam()
    {
        var snapshot = _combat.IsExecuting ? _combat.ExecutionSnapshot : null;
        if (snapshot == null || snapshot.Slot != GauntletActionSlot.E || !_scales.Heavy || !_combat.TryGetCancelContext(out var profile, out float progress) || profile == null || profile.ImpactEvents == null) { StopSlam(); return; }
        float first = 1f, last = 0f; foreach (var impact in profile.ImpactEvents) { first = Mathf.Min(first, impact.At); last = Mathf.Max(last, impact.At); }
        if (last <= 0f) return;
        if (progress < last) { if (progress >= first || first >= last) { _loading = true; _scales.Raise(Mathf.Max(.01f, first < last ? Mathf.InverseLerp(first, last, progress) : progress / last)); } return; }
        if (!_loading) return;
        _loading = false; _scales.Slam(); ShoveNear();
    }
    private void StopSlam() { if (!_loading) return; _loading = false; _scales.CancelSlam(); }

    // ------------------------------------------------------------------ Soco de Ar

    private void OnFistBorn(AirFistBorn fist)
    {
        if (!Ready) return;
        _fists[fist.Id] = _scales.Throw(fist.Position, fist.Direction, fist.Width, fist.Heavy, _signals.Current.Charge, fist.Slot == GauntletActionSlot.R ? 8 : 1);
    }
    private void OnFistHit(AirFistHit hit)
    {
        if (!_scales) return;
        bool heavy = _signals.Current.Weight; _scales.Graze(hit.Point, heavy);
        if (heavy && hit.Target) _scales.Shove(hit.Target.transform);
    }
    private void OnFistEnded(AirFistEnd end)
    {
        if (!_scales || !_fists.TryGetValue(end.Id, out int piece)) return;
        _fists.Remove(end.Id);
        if (end.Reason == AirFistEndReason.Cancelled) { _scales.Drop(piece); return; }
        _scales.Move(piece, end.Position); _scales.Land(piece, end.Reason == AirFistEndReason.Wall);
    }

    // ------------------------------------------------------------------ Carga Plantada

    private void OnCharge(ChargeState state)
    {
        if (!Ready || _charges.ContainsKey(state.Id)) return; // More on the same enemy is read below, every frame.
        float radius = .35f; if (state.Owner && state.Owner.TryGetComponent(out Collider body)) { Vector3 half = body.bounds.extents; radius = Mathf.Clamp(Mathf.Min(half.x, half.z), .25f, 1.6f); }
        _charges[state.Id] = new Loaded { Piece = _scales.Plant(state.Point, radius, state.Count, state.SecondsLeft, _signals.Current.Weight), Radius = radius };
    }
    private void OnChargeCancelled(int id) { if (_scales && _charges.TryGetValue(id, out var charge)) _scales.Defuse(charge.Piece); _charges.Remove(id); }
    private void OnExploded(ChargeBlast blast)
    {
        int piece = _charges.TryGetValue(blast.Id, out var charge) ? charge.Piece : -1; _charges.Remove(blast.Id); if (!Ready) return;
        // The rule says that it belongs to a chain; the nearest blast that just happened is where it came from.
        Vector3? from = null; float nearest = float.MaxValue;
        if (blast.FromChain) foreach (var echo in _echoes) { float far = (echo.Point - blast.Point).sqrMagnitude; if (far < nearest && far > .01f) { nearest = far; from = echo.Point; } }
        _scales.Explode(piece, blast.Point, blast.Radius, blast.Radius > 2.05f, from);
        _echoes.Add(new Echo { Point = blast.Point, At = Time.time });
    }

    // ------------------------------------------------------------------ frame

    private void LateUpdate()
    {
        // The Manopla is equipped after the test wakes up: until then there is nobody to listen to.
        if (!_listening) Listen(true);
        if (!_listening || !Ready) return;
        if (_player.IsDead) { _scales.Clear(); _loading = false; return; }
        Resize(); FollowSlam();
        _keys.Clear(); _keys.AddRange(_fists.Keys);
        foreach (int id in _keys) if (_signals.TryGetFist(id, out Vector3 at)) _scales.Move(_fists[id], at);
        _keys.Clear(); _keys.AddRange(_charges.Keys);
        foreach (int id in _keys) if (_signals.TryGetCharge(id, out ChargeState state)) _scales.Hold(_charges[id].Piece, state.Point, state.Count, state.Fuse, state.SecondsLeft);
        for (int i = _echoes.Count - 1; i >= 0; i--) if (Time.time - _echoes[i].At > ChainMemory) _echoes.RemoveAt(i);
    }
}
#endif
