#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Etapa 5f.1, disposable: three Golpes over the five attacks of the Manopla. The order is always size and rhythm, then
/// emission, then contact, and each step only reads what the previous one handed over, so no pair has code of its own.
/// It works on runtime copies of the weapon and of its skills; no asset, run or save changes.
/// </summary>
[RequireComponent(typeof(PlayerActor), typeof(AbilityHolder))]
[DisallowMultipleComponent]
public sealed class GolpesTest : MonoBehaviour, IGauntletBlowHook
{
    [SerializeField] private WeaponScript _gauntlet;
    [SerializeField] private GolpesTuning _tuning;

    // Dying reloads the scene and keeps what was on; a new Play starts with everything off.
    private static bool _weight, _air, _charge, _everyPunch;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NewPlay() => _weight = _air = _charge = _everyPunch = false;

    private readonly List<Actor> _victims = new List<Actor>(), _struck = new List<Actor>();
    private readonly GolpePushes _pushes = new GolpePushes();
    private PlantedCharges _charges;
    private AirFists _fists;
    private PlayerActor _player;
    private AbilityHolder _holder;
    private BreakerGauntletCombat _combat;
    private WeaponScript _weapon;
    private PlayerStatModifier _slowness;
    private GolpesOn _on, _basicOn, _skillOn;

    public GolpeSignals Signals { get; } = new GolpeSignals();
    public GolpesOn On => _on;
    internal WeaponScript Weapon => _weapon;
    internal bool Busy => _fists.Count > 0 || _charges.Count > 0 || _pushes.Any;

    public void Configure(WeaponScript gauntlet, GolpesTuning tuning) { _gauntlet = gauntlet; _tuning = tuning; }

    private void Awake()
    {
        _player = GetComponent<PlayerActor>(); _holder = GetComponent<AbilityHolder>();
        _charges = new PlantedCharges(Signals); _fists = new AirFists(Signals, _charges, _pushes);
        GolpesArt.Attach(gameObject, Signals);
    }

    private void OnEnable() => _holder.AttackHitsResolved += Remember;
    private void Start()
    {
        _weapon = Instantiate(_gauntlet); ((Object)_weapon).name = _gauntlet.name;
        _weapon.abilities = (Ability[])_gauntlet.abilities.Clone();
        for (int i = 0; i < _weapon.abilities.Length; i++)
            if (_gauntlet.abilities[i] is BreakerGauntletAbility skill) { _weapon.abilities[i] = Instantiate(skill); ((Object)_weapon.abilities[i]).name = ((Object)skill).name; }
        Set(_weight, _air, _charge, _everyPunch);
        _player.EquipWeapon(_weapon);
        Bind();
    }

    private void OnDisable()
    {
        _holder.AttackHitsResolved -= Remember;
        StopAll();
        if (_combat && ReferenceEquals(_combat.BlowHook, this)) _combat.BlowHook = null;
        if (_slowness != null) { _player.Stats.RemoveModifier(_slowness); _slowness = null; }
    }

    private void OnDestroy()
    {
        if (!_weapon) return;
        foreach (var skill in _weapon.abilities) if (skill is BreakerGauntletAbility && Array.IndexOf(_gauntlet.abilities, skill) < 0) Destroy(skill);
        Destroy(_weapon);
    }

    private void Bind() { if (!_combat && TryGetComponent(out _combat)) _combat.BlowHook = this; }

    // ------------------------------------------------------------------ keys

    /// <summary>Valid for the next punch or skill: what is already in the air keeps what it started with.</summary>
    public void Set(bool weight, bool air, bool charge, bool airEveryPunch = false)
    {
        _weight = weight; _air = air; _charge = charge; _everyPunch = airEveryPunch;
        _on = new GolpesOn(weight, air, charge, weight ? _tuning.drawnFist : 1f, airEveryPunch);
        Weigh(weight);
        Signals.Raise(_on);
    }

    public void FillAsura() { Bind(); if (_combat) _combat.AddAsuraEnergy(AsuraMomentum.Maximum); }

    public void StopAll()
    {
        _fists?.Clear(); _charges?.Clear(); _pushes.Clear();
    }

    // ------------------------------------------------------------------ 1. size and rhythm

    // Always from the original asset, so turning it off gives back exactly today's numbers.
    private void Weigh(bool heavy)
    {
        for (int i = 0; i < _weapon.abilities.Length; i++)
        {
            if (!(_gauntlet.abilities[i] is BreakerGauntletAbility source) || !(_weapon.abilities[i] is BreakerGauntletAbility skill)) continue;
            var row = _tuning.Row((GauntletActionSlot)i, true); int last = source.HitSteps.Count - 1; float damage = heavy ? row.damage : 1f;
            skill.cooldownTime = source.cooldownTime * (heavy ? row.cooldown : 1f);
            skill.HitSteps[last].damageMultiplier = source.HitSteps[last].damageMultiplier * damage;
            if (source.Finisher.contacts.Length > 0 && source.Finisher.damage.Length > 0)
            {
                float extra = heavy ? _tuning.sequenceExtraCharge : 0f; int blow = source.Finisher.contacts.Length - 1;
                skill.Finisher.contacts[blow] = source.Finisher.contacts[blow] + extra; skill.Finisher.damage[blow] = source.Finisher.damage[blow] * damage;
                skill.Finisher.duration = source.Finisher.duration + extra; skill.Finisher.skillCancel = source.Finisher.skillCancel + extra;
            }
            skill.AsuraVolley.extraFistMultiplier = source.AsuraVolley.extraFistMultiplier * damage;
            skill.AsuraVolley.duration = source.AsuraVolley.duration + (heavy ? _tuning.asuraExtraRecovery : 0f);
        }
        if (_slowness != null) { _player.Stats.RemoveModifier(_slowness); _slowness = null; }
        if (heavy) _slowness = _player.Stats.AddModifier(new PlayerStatModifier(PlayerStatType.AttackSpeedMultiplier, PlayerStatModifierMode.MoreMultiplier,
            _gauntlet.attackSpeed / _tuning.basicInterval), this);
    }

    float IGauntletBlowHook.BasicMultiplier(bool final)
    {
        _basicOn = _on;
        return _on.Weight ? _tuning.Row(GauntletActionSlot.Basic, final).damage : 1f;
    }

    // ------------------------------------------------------------------ the blow

    // The holder lists who was hit just before the blow is reported. Fists and charges pass here too, and are overwritten.
    private void Remember(PlayerActor owner, IReadOnlyList<Actor> damaged) { _struck.Clear(); _struck.AddRange(damaged); }

    void IGauntletBlowHook.Landed(in GauntletBlow blow)
    {
        var slot = blow.Context.Slot; var on = slot == GauntletActionSlot.Basic ? _basicOn : _skillOn;
        if (!on.Any || _struck.Count == 0) return;
        _victims.Clear(); _victims.AddRange(_struck);
        var row = _tuning.Row(slot, blow.Final); var weight = new GolpeWeight(_tuning, on.Weight);
        Vector3 forward = transform.forward; forward.y = 0f; forward.Normalize();

        if (on.Weight && row.push > 0f)
        {
            bool around = slot == GauntletActionSlot.E || slot == GauntletActionSlot.R;
            foreach (var enemy in _victims)
                if (enemy) _pushes.Add(enemy, around ? enemy.transform.position - transform.position : forward, row.push, _tuning.pushSeconds, _tuning.pushOnHeavy);
            // The scope of the blow is still open: this only makes its single pause longer.
            using (var feedback = _player.BeginImpactFeedback(0f)) feedback.Scope.ConfirmBreak(true, feedback.Scope.Maximum + row.hitStop);
        }
        int fists = _tuning.Fists(row, on);
        if (fists == 0 && !on.Charge) return;

        var attack = new GolpeAttack(_player, blow, _tuning, weight, fists > 0, on.Charge);
        attack.Hold();
        if (!row.hitsVictims) attack.FistDone.UnionWith(_victims);
        if (fists > 0) _fists.Throw(attack, row, fists, row.fixedDamage > 0f ? row.fixedDamage : blow.Multiplier * _tuning.fistShare, transform.position, forward);
        // Asura plants everything at once, so the distance to Dante spreads the blasts from the inside out.
        if (on.Charge && slot == GauntletActionSlot.R && _tuning.asuraFusePerMetre > 0f) attack.Wave = new ChargeWave(transform.position);
        if (on.Charge) foreach (var enemy in _victims) _charges.Plant(attack, enemy, row.charges, _tuning);
        attack.Release();
    }

    void IGauntletBlowHook.Cancel() => StopAll();

    private void Update()
    {
        Bind();
        if (_combat && !_combat.IsExecuting) _skillOn = _on;
        if (Time.timeScale <= 0f || _player.IsCombatHitStopped) return;
        float delta = Time.deltaTime;
        _pushes.Tick(delta); _fists.Tick(delta, _tuning); _charges.Tick(delta, _tuning);
    }
}
#endif
