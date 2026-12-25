using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Golpes of the Manopla: what the cards add to every main blow. The order is always size and rhythm (frozen in
/// <see cref="GauntletExecutionSnapshot"/>), then emission, then contact, and each step only reads what the previous one
/// handed over. <see cref="BreakerGauntletCombat"/> creates it with the first card, so a player without one pays nothing.
/// </summary>
[DisallowMultipleComponent]
public sealed class GolpesCombat : MonoBehaviour
{
    private readonly List<Actor> _victims = new List<Actor>(), _struck = new List<Actor>();
    private readonly GolpePushes _pushes = new GolpePushes();
    private PlantedCharges _charges;
    private AirFists _fists;
    private PlayerActor _player;
    private AbilityHolder _holder;
    private BreakerGauntletCombat _combat;
    private PlayerStatModifier _slowness;
    private GauntletGolpes _owned;

    public GolpeSignals Signals { get; } = new GolpeSignals();
    internal bool Busy => _fists.Count > 0 || _charges.Count > 0 || _pushes.Any;
    /// <summary>The last attack that left something behind.</summary>
    internal GolpeAttack LastAttack { get; private set; }

    internal static GolpesCombat Attach(BreakerGauntletCombat combat)
        => combat.TryGetComponent(out GolpesCombat found) ? found : combat.gameObject.AddComponent<GolpesCombat>();

    private void Awake()
    {
        _player = GetComponent<PlayerActor>(); _holder = GetComponent<AbilityHolder>(); _combat = GetComponent<BreakerGauntletCombat>();
        _charges = new PlantedCharges(Signals); _fists = new AirFists(Signals, _charges, _pushes);
        GolpesArt.Attach(gameObject, Signals);
    }

    private void OnEnable() => _holder.AttackHitsResolved += Remember;
    private void OnDisable() { _holder.AttackHitsResolved -= Remember; Cancel(); Own(default); }

    /// <summary>Weapon swap, death or end of the encounter. A dash does not come here.</summary>
    internal void Cancel() { _fists.Clear(); _charges.Clear(); _pushes.Clear(); _struck.Clear(); LastAttack = null; }

    // ------------------------------------------------------------------ what is owned

    /// <summary>Rhythm and drawing follow the cards; an attack keeps the ones it started with.</summary>
    internal void Own(in GauntletGolpes owned)
    {
        if (owned.HeavyWeight == _owned.HeavyWeight && owned.AirFist == _owned.AirFist && owned.AirFistEveryPunch == _owned.AirFistEveryPunch &&
            owned.PlantedCharge == _owned.PlantedCharge) return;
        _owned = owned;
        if (_slowness != null) { _player.Stats.RemoveModifier(_slowness); _slowness = null; }
        var weapon = _player.CurrentWeapon;
        if (owned.HeavyWeight && weapon && weapon.attackSpeed > 0f)
            _slowness = _player.Stats.AddModifier(new PlayerStatModifier(PlayerStatType.AttackSpeedMultiplier, PlayerStatModifierMode.MoreMultiplier,
                weapon.attackSpeed / GolpesTuning.Shared.basicInterval), this);
        Signals.Raise(new GolpesOn(owned.HeavyWeight, owned.AirFist, owned.PlantedCharge, owned.HeavyWeight ? GolpesTuning.Shared.drawnFist : 1f, owned.AirFistEveryPunch));
    }

    /// <summary>Peso-Pesado: the Avanço and the Abalo take longer to come back.</summary>
    internal float Cooldown(int slot) => _owned.HeavyWeight && slot >= 0 && slot < 4 ? GolpesTuning.Shared.Row((GauntletActionSlot)slot, true).cooldown : 1f;

    // ------------------------------------------------------------------ the blow

    // The holder lists who was hit just before the blow is reported. Fists and charges pass here too, and are overwritten.
    private void Remember(PlayerActor owner, IReadOnlyList<Actor> damaged) { _struck.Clear(); _struck.AddRange(damaged); }

    internal void Landed(in GauntletBlow blow)
    {
        var slot = blow.Context.Slot; var golpes = blow.Context.Snapshot.Golpes; var tuning = GolpesTuning.Shared;
        if (_struck.Count == 0) return;
        _victims.Clear(); _victims.AddRange(_struck);
        var row = tuning.Row(slot, blow.Final); var weight = new GolpeWeight(tuning, golpes.HeavyWeight);
        Vector3 forward = transform.forward; forward.y = 0f; forward.Normalize();

        if (golpes.HeavyWeight && row.push > 0f)
        {
            bool around = slot == GauntletActionSlot.E || slot == GauntletActionSlot.R;
            foreach (var enemy in _victims)
                if (enemy) _pushes.Add(enemy, around ? enemy.transform.position - transform.position : forward, row.push, tuning.pushSeconds, tuning.pushOnHeavy);
            // The scope of the blow is still open: this only makes its single pause longer.
            using (var feedback = _player.BeginImpactFeedback(0f)) feedback.Scope.ConfirmBreak(true, feedback.Scope.Maximum + row.hitStop);
        }
        int fists = tuning.Fists(row, golpes);
        if (fists == 0 && !golpes.PlantedCharge) return;

        var attack = LastAttack = new GolpeAttack(_player, blow, tuning, weight, fists > 0, golpes.PlantedCharge);
        attack.Hold();
        if (!row.hitsVictims) attack.FistDone.UnionWith(_victims);
        if (fists > 0) _fists.Throw(attack, row, fists, row.fixedDamage > 0f ? row.fixedDamage : blow.Multiplier * tuning.fistShare, transform.position, forward);
        // Asura plants everything at once, so the distance to Dante spreads the blasts from the inside out.
        if (golpes.PlantedCharge && slot == GauntletActionSlot.R && tuning.asuraFusePerMetre > 0f) attack.Wave = new ChargeWave(transform.position);
        if (golpes.PlantedCharge) foreach (var enemy in _victims) _charges.Plant(attack, enemy, row.charges, tuning);
        attack.Release();
    }

    // ------------------------------------------------------------------ Esquiva Explosiva, detonator

    internal void ForgetStruck() => _struck.Clear();
    internal void DetonateStruck() { if (_struck.Count > 0) _charges.Detonate(_struck, GolpesTuning.Shared); }

    private void Update()
    {
        Own(_combat.OwnedGolpes);
        if (Time.timeScale <= 0f || _player.IsCombatHitStopped || !Busy) return;
        float delta = Time.deltaTime; var tuning = GolpesTuning.Shared;
        _pushes.Tick(delta); _fists.Tick(delta, tuning); _charges.Tick(delta, tuning);
    }
}
