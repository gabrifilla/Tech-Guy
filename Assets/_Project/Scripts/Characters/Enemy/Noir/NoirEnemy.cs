using System;
using UnityEngine;

/// <summary>
/// Blackout rule of one enemy, beside its <see cref="EnemyAI"/>: exposed in the light, only eyes in the dark, stunned by a
/// bursting lamp. Shooters lose their aim on an unlit Dante and press in; the Grunt closes in from the side.
/// While the rule is off nothing here changes the enemy. All timers use scaled time, so pause and hitstop hold them.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Actor))]
public sealed class NoirEnemy : MonoBehaviour, INoirVisibility
{
    [SerializeField, Tooltip("Vazio = números padrão.")] private NoirEnemySettings _settings;
    private readonly NoirEnemyTuning _defaults = new NoirEnemyTuning();
    private NoirEnemyTuning Tuning => _settings ? _settings.Values : _defaults;

    private INoirLight _light;
    private PlayerActor _player;
    private Actor _owner;
    private EnemyAI _ai;
    private EnemyVariant _variant;
    private EnemyCombatActions _actions;
    private CombatReactionController _reaction;

    private bool _subscribed, _ruleActive, _lit, _playerLit;
    private float _nextSampleAt, _lastCombatAt = float.NegativeInfinity, _unseenFor;
    private bool _flanking, _flankSpent;
    private float _flankUntil;
    private Vector3 _flankOffset;

    public bool Revealed { get; private set; } = true;
    public event Action<bool> RevealedChanged;
    public bool RuleActive => _ruleActive;

    /// <summary>A direct shooter facing an unlit Dante: it never backs off, seen up close or not.</summary>
    internal bool PressesUnlitTarget => _ruleActive && _player && !_playerLit && IsShooter;
    /// <summary>The shooter cannot see Dante at all.</summary>
    internal bool TargetHidden => PressesUnlitTarget &&
        !NoirEnemyRules.SeesPlayer(_ruleActive, _playerLit, DistanceToPlayer(), Tuning);
    /// <summary>How near a shooter comes to an unlit Dante.</summary>
    internal float DarkDistance => Tuning.ShooterDarkDistance;
    /// <summary>Long enough without seeing Dante to fire anyway, with the usual warning.</summary>
    internal bool BlindShotReady => _unseenFor >= Tuning.BlindShotSeconds;
    private bool IsShooter => _variant && NoirEnemyRules.NeedsSight(_variant.ArchetypeId);

    /// <summary>Call before activating the enemy. Safe to call again (pool reuse, new room).</summary>
    public void Configure(INoirLight light, PlayerActor player) => Configure(light, player, null);

    /// <param name="settings">Numbers to use; null keeps the current ones.</param>
    public void Configure(INoirLight light, PlayerActor player, NoirEnemySettings settings)
    {
        Unsubscribe();
        _light = light;
        _player = player;
        if (settings) _settings = settings;
        if (isActiveAndEnabled) Begin();
    }

    private void OnEnable()
    {
        TryGetComponent(out _owner);
        TryGetComponent(out _ai);
        TryGetComponent(out _variant);
        if (_owner)
        {
            _owner.DamageReceived += OnDamaged;
            _owner.DamageAbsorbed += OnDamageAbsorbed;
        }
        if (_ai) _ai.Noir = this;
        Begin();
    }

    private void OnDisable()
    {
        Unsubscribe();
        if (_owner)
        {
            _owner.DamageReceived -= OnDamaged;
            _owner.DamageAbsorbed -= OnDamageAbsorbed;
        }
        if (_ai && _ai.Noir == this) _ai.Noir = null;
        if (_reaction) _reaction.RemoveStanceDamageTakenMultiplier(this);
        ResetState();
    }

    private void Begin()
    {
        ResetState();
        if (LightAlive)
        {
            _light.RuleChanged += OnRuleChanged;
            _light.Flashed += OnFlashed;
            _subscribed = true;
        }
        Sample();
        // Spread the light queries of a room over the interval.
        _nextSampleAt = Time.time + Tuning.LightSampleSeconds * (1f + (GetEntityId().GetHashCode() & 1023) / 1024f);
        RefreshRevealed();
    }

    private void Unsubscribe()
    {
        if (_subscribed && _light != null)
        {
            _light.RuleChanged -= OnRuleChanged;
            _light.Flashed -= OnFlashed;
        }
        _subscribed = false;
    }

    private void ResetState()
    {
        _ruleActive = false;
        _lit = _playerLit = true;
        _lastCombatAt = float.NegativeInfinity;
        _unseenFor = 0f;
        _flanking = _flankSpent = false;
    }

    // The room owns the light and may be destroyed first.
    private bool LightAlive => _light != null && !(_light is UnityEngine.Object owner && !owner);

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (_owner && _owner.IsDead) return;
        if (Time.time >= _nextSampleAt)
        {
            _nextSampleAt = Time.time + Tuning.LightSampleSeconds;
            Sample();
        }
        if (!_ruleActive) { RefreshRevealed(); return; }

        // EnemyAI adds the attack component in its own Awake, which may run after ours.
        if (!_actions) TryGetComponent(out _actions);
        if (_actions && _actions.HasAttackPresentation) _lastCombatAt = Time.time;
        if (!(_reaction && _reaction.IsControlLocked)) _unseenFor = TargetHidden ? _unseenFor + Time.deltaTime : 0f;
        RefreshRevealed();
    }

    private void Sample()
    {
        _ruleActive = LightAlive && _light.RuleActive;
        _lit = !_ruleActive || _light.IsLit(transform.position);
        _playerLit = !_ruleActive || !_player || _light.IsLit(_player.transform.position);
        ApplyStance();
    }

    // Set again on every sample: the controller drops all sources when the enemy dies or leaves the scene.
    private void ApplyStance()
    {
        if (!_reaction && !TryGetComponent(out _reaction)) return;
        if (_ruleActive && _lit && !(_owner && _owner.IsDead))
            _reaction.SetStanceDamageTakenMultiplier(this, Tuning.LitStanceMultiplier);
        else _reaction.RemoveStanceDamageTakenMultiplier(this);
    }

    private float DistanceToPlayer() =>
        _player ? NoirEnemyRules.FlatDistance(transform.position, _player.transform.position) : float.PositiveInfinity;

    private void RefreshRevealed()
    {
        bool revealed = NoirEnemyRules.IsRevealed(_ruleActive, _lit, DistanceToPlayer(), Time.time - _lastCombatAt, Tuning);
        if (revealed == Revealed) return;
        Revealed = revealed;
        RevealedChanged?.Invoke(revealed);
    }

    private void OnRuleChanged(bool active)
    {
        Sample();
        if (!active)
        {
            // The argument wins even if the room raises the event before updating its own flag.
            _ruleActive = false;
            _lit = _playerLit = true;
            _unseenFor = 0f;
            _flanking = _flankSpent = false;
            if (_reaction) _reaction.RemoveStanceDamageTakenMultiplier(this);
        }
        RefreshRevealed();
    }

    private void OnDamaged(Actor _, float amount) => MarkCombat();
    private void OnDamageAbsorbed(Actor _) => MarkCombat();
    private void MarkCombat()
    {
        _lastCombatAt = Time.time;
        RefreshRevealed();
    }

    /// <summary>Called by <see cref="EnemyAI"/> when an attack starts: a blind shot has to be earned again.</summary>
    internal void NotifyAttackStarted()
    {
        _unseenFor = 0f;
        MarkCombat();
    }

    /// <summary>Side approach of a Grunt in the shadow. False = close in as usual.</summary>
    internal bool TryGetFlankOffset(out Vector3 offset)
    {
        offset = Vector3.zero;
        var tuning = Tuning;
        if (!_ruleActive || _lit || !_player || tuning.FlankOffset <= 0f ||
            !_variant || _variant.ArchetypeId != ArchetypeId.Grunt) { _flanking = false; return false; }
        float distance = DistanceToPlayer();
        if (_flankSpent)
        {
            if (distance <= tuning.FlankRearmDistance) return false;
            // After a detour that ran out of time, go straight for as long before trying another.
            if (Time.time < _flankUntil + tuning.FlankMaxSeconds) return false;
            _flankSpent = false;
        }
        if (!_flanking)
        {
            if (distance <= tuning.FlankReleaseDistance) return false;
            _flanking = true;
            _flankUntil = Time.time + tuning.FlankMaxSeconds;
            // Fixed for the whole approach: Dante turns with the mouse and the path must not follow every flick.
            _flankOffset = NoirEnemyRules.FlankOffset(_player.transform.position, _player.transform.right,
                transform.position, tuning.FlankOffset);
        }
        if (distance <= tuning.FlankReleaseDistance || Time.time >= _flankUntil || _flankOffset == Vector3.zero)
        {
            _flanking = false;
            _flankSpent = true;
            return false;
        }
        offset = _flankOffset;
        return true;
    }

    private void OnFlashed(NoirFlash flash)
    {
        if (!_ruleActive || !isActiveAndEnabled || (_owner && _owner.IsDead)) return;
        if (NoirEnemyRules.FlatDistance(transform.position, flash.Center) > flash.Radius) return;
        if (!_reaction && !TryGetComponent(out _reaction)) return;
        float resistance = _variant && _variant.Profile ? _variant.Profile.StunResistance : RankReactionDefaults.For(_reaction.Rank).StunResistance;
        float seconds = NoirEnemyRules.FlashStunSeconds(_reaction.Rank, _reaction.Category, resistance, Tuning);
        // The controller owns the stun: it cuts the attack, holds the agent and refuses protected or already held enemies.
        if (seconds <= 0f || !_reaction.TryApplyStun(seconds)) return;
        if (_ai) _ai.ShowHeldPose();
        MarkCombat();
    }
}
