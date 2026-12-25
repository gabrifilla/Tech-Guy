using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class AbilityHolder : MonoBehaviour
{
    private static readonly KeyCode[] DefaultAbilityKeys =
    {
        KeyCode.Q,
        KeyCode.W,
        KeyCode.E,
        KeyCode.R
    };

    [Header("Weapon Abilities")]
    public KeyCode[] keys;

    [Header("Run Passives")]
    [SerializeField] private Ability[] passiveAbilities;

    [Obsolete("Active abilities are loaded from the equipped WeaponScript. Use passiveAbilities for run passives.")]
    public Ability[] abilities;

    private readonly List<Ability> acquiredPassiveAbilities = new List<Ability>();
    private Ability[] activeAbilities = Array.Empty<Ability>();
    private float[] cooldownTimers = Array.Empty<float>();
    private float[] activeTimers = Array.Empty<float>();
    private bool[] _expandedActive = Array.Empty<bool>();
    private AbilityState[] states = Array.Empty<AbilityState>();
    private PlayerActor playerActor;
    private WeaponScript currentWeapon;
    private BreakerGauntletCombat _breakerCombat;
    private ArsenalCombat _arsenalCombat;
    private BowBoonCombat _bowBoonCombat;
    private SpearBoonCombat _spearBoonCombat;
    private RunBoons _runBoons;
    private PauseMenuUI _pause;
    public void BindPause(PauseMenuUI pause) => _pause = pause;
    public bool IsGamePaused => Time.timeScale <= 0f || (_pause && _pause.BlocksInput);
    public void BindRun(RunBoons run) => _runBoons = run;
    public void RefreshLoadout() => RefreshWeaponAbilities(true);
    // Acquisition is not a new equip. Preserve clocks only for identical execution references.
    internal void RefreshAfterBoonAcquisition() => RefreshWeaponAbilities(true, true);
    public bool TryStopEncounterOffense()
    {
        if(playerActor && (playerActor.IsResolvingGauntletImpact || playerActor.HasOpenImpactFeedback)) return false;
        if(_breakerCombat && !_breakerCombat.TryStopEncounterOffense()) return false;
        if(_arsenalCombat) _arsenalCombat.Cancel();
        if(_bowBoonCombat) _bowBoonCombat.StopEncounter();
        if(_spearBoonCombat) _spearBoonCombat.StopEncounter();
        _inputBuffer.Discard(); _bufferedDash=null; _bufferedContinuation=0; _bufferedBasicWeapon=null;
        _impactDeferredSlot=-1; _impactDeferredWeapon=null;
        // Active/cooldown timers continue naturally; reward acquisition alone may RefreshLoadout.
        if(_characterControl) _characterControl.StopEncounterOffense();
        return true;
    }
    private CharControlScript _characterControl;
    [SerializeField] private LobbyInteraction _lobbyInteraction;
    // Single-slot Buffer_de_Input (R5) owned by the holder. In this subtask it carries the dash
    // Command_Intent when the only impediment to a dash-cancel is temporal — the Dash CancelRule is
    // still closed but the dash itself is available (R6.4). The dash is then executed on the first
    // frame the Dash rule opens (or when the active action ends), reusing the pure InputBuffer's
    // "fire once when the window opens" contract. Skill/basic buffering flows through the same slot
    // in later subtasks; here only the dash command path stores into it.
    private readonly InputBuffer _inputBuffer = new InputBuffer();
    // The dash referenced by a buffered Dash intent, kept so the per-frame retry can re-attempt the
    // exact dash that was requested without re-deriving it. Cleared whenever the buffer empties.
    private DashScript _bufferedDash;
    private WeaponScript _bufferedBasicWeapon;
    // Monotonic tie-break for same-timestamp Command_Intents stored this frame (R5.7).
    private long _intentSequence;
    private long _bufferedContinuation;
    private float _inputClock;
    public bool IsCadencedWaiting => _breakerCombat && _breakerCombat.IsCadencedWaiting;
    public bool CanFinishCadencedAsura => isActiveAndEnabled && playerActor && !playerActor.IsDead &&
        !playerActor.IsCombatHitStopped && !playerActor.IsResolvingGauntletImpact && !BlocksWorldInput &&
        _breakerCombat && _breakerCombat.isActiveAndEnabled && _breakerCombat.IsEquipped && _breakerCombat.CanFinishCadenced;

    public bool TryFinishCadencedAsura()
    {
        if (!GameplayInputReady) return false;
        if (!isActiveAndEnabled || !playerActor || playerActor.IsDead || playerActor.IsCombatHitStopped ||
            playerActor.IsResolvingGauntletImpact || BlocksWorldInput || !_breakerCombat || !_breakerCombat.isActiveAndEnabled ||
            !_breakerCombat.IsEquipped || (_lobbyInteraction && _lobbyInteraction.BlocksAbilityInput(GamePreferences.Binding(GameControl.FinishSequence)))) return false;
        if (!_breakerCombat.TryFinishCadenced(_breakerCombat.CadencedExecution))
        {
            if (_breakerCombat.IsWaitingWithoutTarget) Reject(3, AbilityUseFailure.NoTarget);
            return false;
        }
        _inputBuffer.Discard(); _bufferedContinuation = 0; _bufferedDash = null;
        if (_characterControl) _characterControl.DiscardPendingGroundMovement();
        return true;
    }
    public bool CanFinishSequence => !BlocksWorldInput && playerActor && !playerActor.IsDead && !playerActor.IsCombatHitStopped &&
        (CanFinishCadencedAsura || _spearBoonCombat && _spearBoonCombat.CanReturnOrbit);
    public bool TryFinishSequence()
    {
        if (!GameplayInputReady) return false;
        if (!this || !isActiveAndEnabled || !playerActor || playerActor.IsDead || playerActor.IsCombatHitStopped ||
            playerActor.IsResolvingGauntletImpact || BlocksWorldInput ||
            _lobbyInteraction && _lobbyInteraction.BlocksAbilityInput(GamePreferences.Binding(GameControl.FinishSequence))) return false;
        return TryFinishCadencedAsura() || _spearBoonCombat && _spearBoonCombat.TryReturnOrbit();
    }
    internal void EndCadencedForBasic() { if (IsCadencedWaiting) _breakerCombat.FinishForDodge(); }
    private int _impactDeferredSlot = -1;
    private WeaponScript _impactDeferredWeapon;
    public event Action<int> AbilityUsed;
    public event Action<int, AbilityUseFailure> AbilityRejected;
    // Resolved-hit notification (impactful-weapon-boons R4.3): raised right after the passive
    // AttackPassiveAbility dispatch in NotifyAttackHits, carrying the same owner + damaged-actor list.
    // Lets run-scoped cosmetic components (e.g. PerfectSpacingFeedback) subscribe to the resolved-hit
    // channel without a scene lookup or touching any source asset. Cosmetic subscribers only.
    public event Action<PlayerActor, IReadOnlyList<Actor>> AttackHitsResolved;

    public bool IsCasting => (_breakerCombat && _breakerCombat.IsExecuting) ||
        (_arsenalCombat && _arsenalCombat.IsExecuting) || (_bowBoonCombat && _bowBoonCombat.IsExecuting) ||
        (_spearBoonCombat && _spearBoonCombat.IsExecuting);

    /// <summary>
    /// True while the active cast permits the player to keep moving (R10.1): the Arco fires on the
    /// move at a reduced speed instead of pinning the player. Melee (Manoplas/Lança) casts leave this
    /// false so they keep their full stop. Consumers still treat this as casting for ability/attack
    /// gating — it only unblocks locomotion.
    /// </summary>
    public bool MovementAllowedWhileCasting => IsCadencedWaiting || (_arsenalCombat && _arsenalCombat.IsExecuting &&
        _arsenalCombat.AllowsMovementWhileFiring) || (_bowBoonCombat && _bowBoonCombat.IsExecuting && _bowBoonCombat.AllowsMovementWhileFiring);
    /// <summary>A ground move can wait for a recovering cast without cancelling it.</summary>
    internal bool HasBufferedOffensiveIntent => _inputBuffer.HasPending;
    internal bool CanQueueRecoveryMovement
    {
        get
        {
            if (_inputBuffer.HasPending) return false;
            ActionPhase phase; float progress;
            if (_breakerCombat && _breakerCombat.IsExecuting)
                return _breakerCombat.TryGetActionProgress(out phase, out progress) && phase == ActionPhase.Recovery;
            if (_arsenalCombat && _arsenalCombat.IsExecuting)
                return _arsenalCombat.TryGetActionProgress(out phase, out progress) && phase == ActionPhase.Recovery;
            if (_bowBoonCombat && _bowBoonCombat.IsExecuting)
                return _bowBoonCombat.TryGetActionProgress(out phase, out progress) && phase == ActionPhase.Recovery;
            if (_spearBoonCombat && _spearBoonCombat.IsExecuting)
                return _spearBoonCombat.TryGetActionProgress(out phase, out progress) && phase == ActionPhase.Recovery;
            return false;
        }
    }
    private bool _manualInitializationBlocked;
    internal void SetManualInitializationBlocked(bool blocked) => _manualInitializationBlocked = blocked;
    // Prólogo (Etapa 4c): the story hands out offense step by step (no weapon → basic → Q/E/R → Asura).
    // Default is everything unlocked; only the prologue director changes it. Dash is never locked here.
    private bool _prologueBasicLocked;
    private int _prologueLockedSkills;
    public bool IsBasicAttackLocked => _prologueBasicLocked;
    public bool IsSkillLocked(int index) => index >= 0 && index < 4 && (_prologueLockedSkills & (1 << index)) != 0;
    public void SetPrologueLocks(bool basicLocked, int lockedSkillMask)
    { _prologueBasicLocked = basicLocked; _prologueLockedSkills = lockedSkillMask & 0xF; }
    internal bool HasPriorityInteraction => _lobbyInteraction && _lobbyInteraction.InteractionPending;
    public bool BlocksWorldInput => _manualInitializationBlocked || Time.timeScale <= 0f || (_pause && _pause.BlocksInput) || (_lobbyInteraction && (_lobbyInteraction.IsPanelOpen || _lobbyInteraction.BlocksWorldPointer)) ||
        (_runBoons && (_runBoons.IsChoosing || _runBoons.BlocksManualOffense));

    /// <summary>Read-only R preflight for presentation; never cancels, spends, buffers or publishes rejection.</summary>
    public AbilityUseFailure? GetGauntletRUnavailability()
    {
        if (!isActiveAndEnabled || !playerActor || playerActor.IsDead || !_breakerCombat || !_breakerCombat.IsEquipped
            || activeAbilities.Length <= 3 || !(activeAbilities[3] is BreakerGauntletAbility ability) || !ability.AsuraBurst)
            return AbilityUseFailure.Unavailable;
        if (states[3] != AbilityState.Ready) return AbilityUseFailure.Cooldown;
        if (BlocksWorldInput || (_lobbyInteraction && _lobbyInteraction.BlocksAbilityInput(ResolveKey(3))))
            return AbilityUseFailure.Interaction;
        if (_characterControl && _characterControl.isDashing) return AbilityUseFailure.Busy;
        if (!_breakerCombat.CanPrepare(ability)) return AbilityUseFailure.Requirement;
        if (IsCasting && ResolveCancel(CancelTarget.Skill, _ => true) != CancelDecision.Authorized)
            return AbilityUseFailure.Busy;
        if (!playerActor.HasMana(ability.ManaCost)) return AbilityUseFailure.NotEnoughMana;
        return null;
    }

    private enum AbilityState
    {
        Ready,
        Active,
        Cooldown
    }

    private void Awake()
    {
        _inputClock = Time.unscaledTime;
        playerActor = GetComponent<PlayerActor>();
        _characterControl = GetComponent<CharControlScript>();
    }

    private void Start()
    {
        if (passiveAbilities?.Length > 0)
        {
            foreach (Ability passiveAbility in passiveAbilities)
            {
                AddPassiveAbility(passiveAbility);
            }
        }

        RefreshWeaponAbilities(force: true);
    }

    internal void DiscardBufferedBasic()
    {
        if (!_bufferedBasicWeapon) return;
        _inputBuffer.Discard(); _bufferedBasicWeapon = null;
    }

    // Shares the holder's existing one-slot/120ms intent buffer with dash and continuations.
    internal bool TryRequestDirectionalBasic(Vector3 direction, bool mayBuffer = true)
    {
        if (!isActiveAndEnabled || !playerActor || playerActor.IsDead || !GameplayInputReady || _prologueBasicLocked ||
            !_characterControl || !_characterControl.DirectMovementEnabled || playerActor.HasExternalPull ||
            _characterControl.isDashing || (IsCasting && !IsCadencedWaiting) ||
            !GroundMovementBuffer.IsFinite(direction) || direction.sqrMagnitude < .0001f) return false;
        direction.y = 0;
        if (direction.sqrMagnitude < .0001f) return false;
        direction.Normalize();
        if (_characterControl.CanStartDirectionalBasic)
        {
            DiscardUncommittedInput();
            return _characterControl.TryDirectionalBasicAttack(transform.position + direction);
        }
        if (!mayBuffer) return false;
        _bufferedDash = null; _bufferedContinuation = 0;
        _bufferedBasicWeapon = playerActor.CurrentWeapon;
        _inputBuffer.Store(new CommandIntent(CommandKind.Basic, null, direction, _inputClock, _intentSequence++));
        return true;
    }

    private void TickDirectionalBasicBuffer()
    {
        if (!_bufferedBasicWeapon) return;
        _inputBuffer.Expire(_inputClock);
        if (!_inputBuffer.HasPending) { _bufferedBasicWeapon = null; return; }
        if (!_characterControl || !_characterControl.DirectMovementEnabled ||
            playerActor.CurrentWeapon != _bufferedBasicWeapon || playerActor.HasExternalPull ||
            _characterControl.isDashing || (IsCasting && !IsCadencedWaiting))
        { DiscardBufferedBasic(); return; }
        if (!_inputBuffer.TryConsume(_inputClock, _characterControl.CanStartDirectionalBasic, out var intent)) return;
        _bufferedBasicWeapon = null;
        _characterControl.TryDirectionalBasicAttack(transform.position + intent.Direction);
    }

    // Drop only uncommitted intentions. Active casts, impact feedback and cooldowns keep their owner.
    internal void DiscardUncommittedInput()
    {
        _inputBuffer.Discard(); _bufferedDash = null; _bufferedContinuation = 0; _bufferedBasicWeapon = null;
        _impactDeferredSlot = -1; _impactDeferredWeapon = null;
    }
    private bool GameplayInputReady => !_characterControl || _characterControl.GameplayInputReady;

    private void OnDisable()
    {
        _inputBuffer.TryConsume(_inputClock, true, out _);
        _bufferedContinuation = 0; _bufferedDash = null; _bufferedBasicWeapon = null;
        _impactDeferredSlot = -1;
        _impactDeferredWeapon = null;
        if (_bowBoonCombat) _bowBoonCombat.StopEncounter();
        if (_spearBoonCombat) _spearBoonCombat.StopEncounter();
    }

    private void Update()
    {
        bool inputReady = GameplayInputReady;
        // Unscaled input validity excludes menu pause and hit-stop; action clocks remain scaled.
        if (!BlocksWorldInput && (!playerActor || !playerActor.IsCombatHitStopped)) _inputClock += Time.unscaledDeltaTime;
        RefreshWeaponAbilities(force: false);
        if (_impactDeferredSlot >= 0 && playerActor && !playerActor.IsResolvingGauntletImpact)
        {
            int slot = _impactDeferredSlot;
            var requestedWeapon = _impactDeferredWeapon;
            _impactDeferredSlot = -1;
            _impactDeferredWeapon = null;
            if (requestedWeapon == playerActor.CurrentWeapon) TryUseAbility(slot);
        }

        bool finishedSequence = inputReady && GamePreferences.WasPressed(GameControl.FinishSequence) && TryFinishSequence();
        for (int i = 0; i < activeAbilities.Length; i++)
        {
            TickAbility(i);
            if (inputReady && !(finishedSequence && i == 3) && IsAbilityKeyPressed(i)) TryUseAbility(i);
        }

        // R6.4: service any dash intent buffered on a temporal miss, firing it on the first frame the
        // Dash CancelRule opens (or when the active action ends). Ticked after the skills so a dash
        // buffered this frame is retried starting next frame.
        if (inputReady) { TickDirectionalBasicBuffer(); TickDashBuffer(); }
    }

    public IReadOnlyList<Ability> ActiveAbilities => activeAbilities;
    public IReadOnlyList<Ability> PassiveAbilities => acquiredPassiveAbilities;

    public void AddPassiveAbility(Ability passiveAbility)
    {
        if (passiveAbility && !acquiredPassiveAbilities.Contains(passiveAbility))
        {
            acquiredPassiveAbilities.Add(passiveAbility);

            if (passiveAbility is PassiveAbility passive)
            {
                passive.OnAcquired(playerActor);
            }

            if (playerActor)
            {
                playerActor.RefreshResourceStats();
            }
        }
    }

    public void RemovePassiveAbility(Ability passiveAbility)
    {
        if (!passiveAbility || !acquiredPassiveAbilities.Remove(passiveAbility)) return;

        if (passiveAbility is PassiveAbility passive)
        {
            passive.OnRemoved(playerActor);
        }

        if (playerActor)
        {
            playerActor.RefreshResourceStats();
        }
    }

    public void NotifyAttackHits(PlayerActor owner, IReadOnlyList<Actor> damagedActors)
    {
        if (!owner || damagedActors is null || damagedActors.Count == 0) return;

        foreach (Ability passiveAbility in acquiredPassiveAbilities)
        {
            if (passiveAbility is AttackPassiveAbility attackPassive)
            {
                attackPassive.OnAfterAttackHits(owner, damagedActors);
            }
        }

        AttackHitsResolved?.Invoke(owner, damagedActors);
    }

    private void RefreshWeaponAbilities(bool force, bool preserveUnchanged = false)
    {
        WeaponScript equippedWeapon = playerActor ? playerActor.CurrentWeapon : null;
        if (!force && equippedWeapon == currentWeapon) return;

        var previousAbilities = activeAbilities;
        var previousCooldowns = cooldownTimers; var previousActive = activeTimers;
        var previousStates = states; var previousExpanded = _expandedActive;
        bool sameWeapon = currentWeapon == equippedWeapon;
        currentWeapon = equippedWeapon;
        if (_arsenalCombat) _arsenalCombat.Cancel();
        activeAbilities = currentWeapon && currentWeapon.abilities is not null
            ? (Ability[])currentWeapon.abilities.Clone()
            : Array.Empty<Ability>();

        cooldownTimers = new float[activeAbilities.Length];
        activeTimers = new float[activeAbilities.Length];
        _expandedActive = new bool[activeAbilities.Length];
        states = new AbilityState[activeAbilities.Length];

        if (preserveUnchanged && sameWeapon)
            for (int i = 0; i < activeAbilities.Length && i < previousAbilities.Length; i++)
                if (activeAbilities[i] == previousAbilities[i])
                {
                    cooldownTimers[i] = previousCooldowns[i]; activeTimers[i] = previousActive[i];
                    states[i] = previousStates[i]; _expandedActive[i] = previousExpanded[i];
                }

        bool usesBreaker = Array.Exists(activeAbilities, ability => ability is BreakerGauntletAbility);
        if (Array.Exists(activeAbilities, ability => ability is ArsenalAbility) && !_arsenalCombat)
            _arsenalCombat = gameObject.AddComponent<ArsenalCombat>();
        if (usesBreaker && !_breakerCombat)
            _breakerCombat = gameObject.AddComponent<BreakerGauntletCombat>();
        if (_breakerCombat) { _breakerCombat.Configure(usesBreaker ? currentWeapon : null); _breakerCombat.RefreshGolpes(); }
        ConfigureExpansionExecutors();

        if (keys is null || keys.Length < activeAbilities.Length)
        {
            Debug.LogWarning("AbilityHolder: keys array has fewer entries than weapon abilities. Default Q/W/E/R bindings will be used where needed.", this);
        }
    }

    private void ConfigureExpansionExecutors()
    {
        var inventory = playerActor ? playerActor.RunModifiers?.Expansion : null;
        bool bow = currentWeapon && WeaponRunModifiers.Identify(currentWeapon) == RunWeaponFamily.Bow;
        bool spear = currentWeapon && WeaponRunModifiers.Identify(currentWeapon) == RunWeaponFamily.Spear;
        if (bow && inventory != null && inventory.Acquisitions.Count > 0 && !_bowBoonCombat)
            _bowBoonCombat = GetComponent<BowBoonCombat>() ?? gameObject.AddComponent<BowBoonCombat>();
        if (spear && inventory != null && inventory.Acquisitions.Count > 0 && !_spearBoonCombat)
            _spearBoonCombat = GetComponent<SpearBoonCombat>() ?? gameObject.AddComponent<SpearBoonCombat>();
        if (_bowBoonCombat) _bowBoonCombat.Configure(bow && inventory?.Has(BowBoonCatalog.HuntingBondId) == true,
            bow && inventory?.Has(BowBoonCatalog.JudgmentArrowId) == true, bow && inventory?.Has(BowBoonCatalog.MineGardenId) == true,
            bow && inventory?.Has(BowBoonCatalog.PredatorSealId) == true, bow && inventory?.Has(BowBoonCatalog.CuttingReturnId) == true,
            bow && inventory?.Has(BowBoonCatalog.EclipseArcherId) == true, bow && inventory?.Has(BowBoonCatalog.HuntingDetonatorId) == true);
        if (_spearBoonCombat) _spearBoonCombat.Configure(spear && inventory?.Has(SpearBoonCatalog.HorizonId) == true,
            spear && inventory?.Has(SpearBoonCatalog.SiegeId) == true, spear && inventory?.Has(SpearBoonCatalog.OrbitId) == true,
            spear && inventory?.Has(SpearBoonCatalog.ReturnMarkId) == true, spear && inventory?.Has(SpearBoonCatalog.MoonEchoId) == true,
            spear && inventory?.Has(SpearBoonCatalog.ReturnLineId) == true);
    }

    private void TickAbility(int index)
    {
        Ability ability = activeAbilities[index];
        if (!ability) return;

        switch (states[index])
        {
            case AbilityState.Ready:
                break;
            case AbilityState.Active:
                TickActive(index, ability);
                break;
            case AbilityState.Cooldown:
                TickCooldown(index);
                break;
        }
    }

    public bool TryUseAbility(int index)
    {
        if (!GameplayInputReady) return Reject(index, AbilityUseFailure.Interaction);
        if (IsSkillLocked(index)) return Reject(index, AbilityUseFailure.Unavailable);
        if (playerActor && playerActor.IsResolvingGauntletImpact)
        {
            if (BlocksWorldInput) return Reject(index, AbilityUseFailure.Interaction);
            if (index < 0 || index >= activeAbilities.Length || !activeAbilities[index]) return false;
            _impactDeferredSlot = index;
            _impactDeferredWeapon = playerActor.CurrentWeapon;
            return true;
        }
        RefreshWeaponAbilities(false);
        // Etapa 5a — Avanço em Cadeia: inside the chain window Q re-advances without its cooldown.
        if (index == 0 && _breakerCombat && _breakerCombat.CanChainAdvance && activeAbilities.Length > 0 &&
            activeAbilities[0] is BreakerGauntletAbility chainAdvance)
        {
            if (BlocksWorldInput || !isActiveAndEnabled || playerActor.IsDead) return Reject(index, AbilityUseFailure.Busy);
            if (_breakerCombat.TryChainAdvance(chainAdvance))
            {
                if (_characterControl) _characterControl.DiscardPendingGroundMovement();
                return true;
            }
        }
        if (index == 3 && _breakerCombat && _breakerCombat.IsCadencedAsura &&
            (_breakerCombat.IsCadencedWaiting || _breakerCombat.CanBufferCadencedContinuation))
        {
            if (BlocksWorldInput || !isActiveAndEnabled || playerActor.IsDead) return Reject(index, AbilityUseFailure.Busy);
            long execution = _breakerCombat.CadencedExecution;
            if (_breakerCombat.IsCadencedWaiting)
            {
                if (!_breakerCombat.TryContinueCadenced(execution)) return Reject(index, _breakerCombat.IsWaitingWithoutTarget ? AbilityUseFailure.NoTarget : AbilityUseFailure.Requirement);
                if (_characterControl) _characterControl.DiscardPendingGroundMovement();
                return true;
            }
            if (!_breakerCombat.CanBufferCadencedContinuation) return Reject(index, AbilityUseFailure.Busy);
            if (_characterControl) _characterControl.DiscardPendingGroundMovement();
            _bufferedBasicWeapon = null;
            _bufferedDash = null; _bufferedContinuation = execution;
            _inputBuffer.Store(new CommandIntent(CommandKind.Skill4, null, Vector3.zero, _inputClock, _intentSequence++));
            return true;
        }
        // Review-scene prototype only: no run ever installs an AsuraForm, so the special keeps its normal path.
        if (index == 3 && !_startingFormBurst && _breakerCombat && _breakerCombat.AsuraForm != null)
            return TryUseAsuraForm(_breakerCombat.AsuraForm);
        if (index < 0 || index >= activeAbilities.Length || !activeAbilities[index]) return false;
        Ability ability = activeAbilities[index];
        // R13.3/R13.4 — a slot that is not Ready is on cooldown/active and cannot be re-activated.
        // Kept as the first gate (and mirrored by AbilityActivationDecision) so the contract reads
        // identically to the pure model that Properties 41–43 exercise.
        if (states[index] != AbilityState.Ready) return Reject(index, AbilityUseFailure.Cooldown);
        if (!CheckUse(index, ability, ResolveKey(index))) return false;

        // R13.2 — ability.TryActivate deducts exactly ManaCost via PlayerActor.TrySpendMana; if the
        // ability's own requirement fails the reserve is left untouched (R13.4).
        using (playerActor.RunStatistics?.BeginAction(index >= 0 && index < 4 ? "QWER"[index].ToString() : "Unattributed"))
            if (!ability.TryActivate(gameObject)) return Reject(index, AbilityUseFailure.Requirement);
        states[index] = AbilityState.Active;
        activeTimers[index] = Mathf.Max(0f, ability.activeTime);
        if (ability is ArsenalAbility && _arsenalCombat)
            activeTimers[index] = Mathf.Max(activeTimers[index], _arsenalCombat.ExecutionDuration);
        if (ability is ArsenalAbility bowAbility && _bowBoonCombat && _bowBoonCombat.Handles(bowAbility))
            { activeTimers[index] = _bowBoonCombat.ExecutionDuration; _expandedActive[index] = true; }
        if (ability is ArsenalAbility spearAbility && _spearBoonCombat && _spearBoonCombat.Handles(spearAbility))
            { activeTimers[index] = _spearBoonCombat.ExecutionDuration; _expandedActive[index] = true; }
        if (ability is BreakerGauntletAbility && _breakerCombat)
            activeTimers[index] = Mathf.Max(activeTimers[index], _breakerCombat.ExecutionDuration);

        // R13.2 — leaving Ready starts the recharge: slots with an active window run it down first
        // (Active), the rest go straight to Cooldown. This transition matches
        // AbilityActivationDecision.Evaluate's resulting state.
        if (activeTimers[index] <= 0f)
        {
            states[index] = AbilityState.Cooldown;
            cooldownTimers[index] = GetCooldownDuration(ability);
        }
        DiscardBufferedBasic();
        AbilityUsed?.Invoke(index);
        return true;
    }

    private bool _startingFormBurst;
    private bool TryUseAsuraForm(IAsuraFormHook form)
    {
        if (BlocksWorldInput || !isActiveAndEnabled || !playerActor || playerActor.IsDead) return Reject(3, AbilityUseFailure.Interaction);
        switch (form.PressSpecial())
        {
            case AsuraFormPress.Started: return true;
            case AsuraFormPress.Burst:
                // The burst itself is the ordinary Asura cast: same gates, cancels and events.
                bool started = false;
                _startingFormBurst = true;
                try { started = TryUseAbility(3); }
                finally { _startingFormBurst = false; form.ResolveBurst(started); }
                return started;
            case AsuraFormPress.Busy: return Reject(3, AbilityUseFailure.Busy);
            default: return Reject(3, AbilityUseFailure.Requirement);
        }
    }

    private bool CheckUse(int index, Ability ability, KeyCode key)
    {
        if (BlocksWorldInput) return Reject(index, AbilityUseFailure.Interaction);
        if (!isActiveAndEnabled || !playerActor || playerActor.IsDead) return Reject(index, AbilityUseFailure.Unavailable);
        if (_lobbyInteraction && _lobbyInteraction.BlocksAbilityInput(key)) return Reject(index, AbilityUseFailure.Interaction);
        // R4.4/R4.6/R4.7/R5.2/R5.8 — the old total block (`if (IsCasting || isDashing) Reject(Busy)`)
        // is replaced by consulting the shared CancelResolver against the active action's authored
        // CancelRuleSet. Only the cancel DECISION changes here; IsCasting/MovementAllowedWhileCasting
        // keep returning the same observable values (contract-audit O-9). A dash in progress has no
        // authored skill-cancel contract in this subtask, so it stays a terminal Busy as before.
        if (_characterControl && _characterControl.isDashing) return Reject(index, AbilityUseFailure.Busy);
        // Dash (index 4) is NOT routed through the skill resolver here — TryUseDash already resolved
        // its Dash-target cancel through the shared CancelResolver BEFORE calling CheckUse, so by the
        // time a dash reaches this method IsCasting is false (the source was either authorized-cancelled
        // or the press was buffered/rejected). Only skill slots (0..3) consult the resolver with
        // CancelTarget.Skill here; the trailing Busy for a non-skill slot is a defensive fallback.
        bool isSkillSlot = index >= 0 && index < 4;
        if (IsCadencedWaiting && !(ability is BreakerGauntletAbility))
        {
            if (!ability.CanActivate(gameObject)) return Reject(index, AbilityUseFailure.Requirement);
            if (!playerActor.HasMana(ability.ManaCost)) return Reject(index, AbilityUseFailure.NotEnoughMana);
        }
        // Before anything is cancelled or spent: an Asura with nobody to punch does not start.
        if (ability is BreakerGauntletAbility asura && _breakerCombat && _breakerCombat.LacksAsuraTarget(asura))
            return Reject(index, AbilityUseFailure.NoTarget);
        if (IsCasting && ability is BreakerGauntletAbility incoming && _breakerCombat)
        {
            if (!_breakerCombat.CanPrepare(incoming)) return Reject(index, AbilityUseFailure.Requirement);
            if (!playerActor.HasMana(ability.ManaCost)) return Reject(index, AbilityUseFailure.NotEnoughMana);
        }
        if (IsCasting && (!isSkillSlot || !TryCancelActiveForSkill(index)))
            return isSkillSlot ? false : Reject(index, AbilityUseFailure.Busy);
        if (!ability.CanActivate(gameObject)) return Reject(index, AbilityUseFailure.Requirement);
        if (!playerActor.HasMana(ability.ManaCost)) return Reject(index, AbilityUseFailure.NotEnoughMana);
        if (_characterControl) _characterControl.CancelCombo();
        return true;
    }

    /// <summary>
    /// Routes a skill request issued while an action is in progress through the shared
    /// <see cref="CancelResolver"/> (CancelTarget.Skill) instead of blocking unconditionally
    /// (R4.4/R4.6/R4.7). Returns <c>true</c> when the active action was authorized to cancel (and was
    /// canceled) so <see cref="CheckUse"/> may continue; returns <c>false</c> after emitting exactly one
    /// terminal <see cref="AbilityUseFailure.Busy"/> rejection (contract-audit O-6) when the cancel is
    /// denied for any reason. Availability/mana/cooldown of the incoming skill are still checked by the
    /// rest of <see cref="CheckUse"/>/<see cref="TryUseAbility"/>, so <paramref name="index"/>'s own
    /// Requirement/NotEnoughMana rejections remain unchanged.
    /// </summary>
    private bool TryCancelActiveForSkill(int index)
    {
        // Shared resolution against the active action's authored CancelRuleSet (see ResolveCancel):
        // the incoming skill's own availability (mana/cooldown/requirement) is validated later in
        // CheckUse/TryUseAbility, so the resolver's availability step is a pass-through here.
        CancelDecision decision = ResolveCancel(CancelTarget.Skill, _ => true);

        if (decision == CancelDecision.Authorized)
        {
            // Authorized: cancel the active action, then let CheckUse continue (its CanActivate/mana
            // checks may still Reject for their own reasons, which is correct).
            CancelActiveAction();
            return true;
        }

        // Every denial (DeniedWindowClosed / DeniedCommandInvalid / DeniedUnavailable /
        // DeniedInfeasible) keeps the active action unchanged (no phase change) and surfaces as a
        // single terminal Busy — the same observable failure the HUD expects, emitted at most once
        // (O-6). Temporal buffering ("retry when the window opens") is wired with the InputBuffer in a
        // later subtask; here we neither loop nor re-reject.
        // TODO(13.4→buffer): a temporal miss (DeniedWindowClosed/DeniedInfeasible) could be buffered via
        // the AbilityHolder-owned InputBuffer and retried when the Skill rule opens (tasks 5/6). Deferred
        // to keep this subtask tight; current behavior preserves the single terminal Busy rejection.
        return Reject(index, AbilityUseFailure.Busy);
    }

    /// <summary>
    /// Shared cancel resolution against the active action for a given <paramref name="target"/>
    /// (R4.3). Resolves the active action's authored <see cref="CombatActionProfile"/> and the
    /// normalized progress, builds its <see cref="CancelRuleSet"/>, and delegates the safe ordering
    /// to the single shared <see cref="CancelResolver"/>. Both offensive executors feed this one path
    /// through their <c>TryGetCancelContext</c>: the Manopla (<see cref="BreakerGauntletCombat"/>) and,
    /// since task 18.1's Adaptador_de_Compatibilidade (R8.4/R8.6), the Arco/Lança
    /// (<see cref="ArsenalCombat"/>). The shipped Arco/Lança abilities author no profile, so the Arco
    /// adapter yields a <c>null</c> profile while executing, which the resolver reads as
    /// <see cref="CancelDecision.DeniedWindowClosed"/> — the legacy total block, backward compatible by
    /// construction. When no action is executing the set is empty, so the resolver again denies (window
    /// closed), and the caller treats "not casting" separately.
    /// </summary>
    /// <param name="target">The destination the player is trying to cancel into (Skill/Dash).</param>
    /// <param name="availability">Coordinator-supplied availability of <paramref name="target"/> (R4.3 step 3).</param>
    /// <returns>The <see cref="CancelDecision"/> from the shared resolver.</returns>
    private CancelDecision ResolveCancel(CancelTarget target, DestinationAvailability availability)
    {
        if (IsCadencedWaiting)
            return availability(target) ? CancelDecision.Authorized : CancelDecision.DeniedUnavailable;
        // Task 15.2: the profile + global progress come from the active executor's single computation
        // (TryGetCancelContext) instead of being recomputed here. The CancelRules are authored over
        // global [0, 1] progress, so this is the global fraction the resolver needs; each executor also
        // reports its (ActionPhase, localProgress) via TryGetActionProgress for the Channel/Hold work in
        // task 15.3, which this cancel path does not need.
        //
        // Task 18.1 (Adaptador_de_Compatibilidade, R8.4/R8.6): the Arco (ArsenalCombat) is now routed
        // through the SAME single path via its own TryGetCancelContext/TryGetCommitment, instead of the
        // ad-hoc "null-profile" assumption this method used to carry as a deferral. The shipped Arco/Lança
        // abilities author no profile, so the adapter hands back a null profile while executing, which the
        // CancelResolver reads as DeniedWindowClosed ⇒ the legacy total block (Busy) — exactly today's
        // behavior, now made EXPLICIT and backward compatible by construction instead of incidental. Only
        // one offensive executor is ever active at a time (weapon-exclusive), so consulting the Manopla
        // first and the Arco otherwise cannot double-count.
        CombatActionProfile profile = null;
        float progress = 0f;
        if (_breakerCombat && _breakerCombat.TryGetCancelContext(out CombatActionProfile breakerActive, out float breakerProgress))
        {
            profile = breakerActive;
            progress = breakerProgress;
            // Resolve the active action's CommitmentCategory through the single CommitmentRules.Resolve
            // path so the core has the commitment profile available (R3.1/R3.2). The per-phase movement
            // fraction is intentionally not applied to locomotion here — doing so would risk changing the
            // observable pin/move behavior the Manopla has today (contract-audit O-9); wiring the actual
            // locomotion fraction is left as a documented follow-up. Resolving it has no side effect.
            if (_breakerCombat.TryGetCommitment(out _)) { /* commitment available to the core; no behavior change (O-9) */ }
        }
        else if (_bowBoonCombat && _bowBoonCombat.TryGetCancelContext(out var bowActive, out float bowProgress))
        { profile = bowActive; progress = bowProgress; _bowBoonCombat.TryGetCommitment(out _); }
        else if (_spearBoonCombat && _spearBoonCombat.TryGetCancelContext(out var spearActive, out float spearProgress))
        { profile = spearActive; progress = spearProgress; _spearBoonCombat.TryGetCommitment(out _); }
        else if (_arsenalCombat && _arsenalCombat.TryGetCancelContext(out CombatActionProfile arsenalActive, out float arsenalProgress))
        {
            profile = arsenalActive; // null for the shipped Arco/Lança ⇒ legacy total block preserved
            progress = arsenalProgress;
            // Same read-only commitment resolution as the Manopla branch, through the single adapter so
            // the core sees Arco/Lança commitment via one path (R3.10 default when unauthored). No
            // locomotion/pin change: IsCasting / MovementAllowedWhileCasting keep their values (O-9).
            if (_arsenalCombat.TryGetCommitment(out _)) { /* commitment available to the core; no behavior change (O-9) */ }
        }

        CancelRuleSet rules = profile != null ? profile.BuildCancelRuleSet() : null;

        return CancelResolver.Resolve(
            rules,
            target,
            progress,
            commandStillValid: true,
            availability: availability,
            transitionFeasible: true);
    }

    /// <summary>
    /// Cancels whichever offensive action is currently executing, reusing the existing termination
    /// points (contract-audit O-8): the Manopla's <see cref="BreakerGauntletCombat.FinishForDodge"/>
    /// (which cashes out its finisher once and ends the cast) or the Arco's
    /// <see cref="ArsenalCombat.Cancel"/>. A no-op when nothing is executing.
    /// </summary>
    private void CancelActiveAction()
    {
        if (_breakerCombat && _breakerCombat.IsExecuting) _breakerCombat.FinishForDodge();
        else if (_arsenalCombat && _arsenalCombat.IsExecuting) _arsenalCombat.Cancel();
        else if (_bowBoonCombat && _bowBoonCombat.IsExecuting) _bowBoonCombat.Cancel();
        else if (_spearBoonCombat && _spearBoonCombat.IsExecuting) _spearBoonCombat.Cancel();
    }

    public bool TryUseDash(DashScript dash)
    {
        if (!dash) return false;

        // R6.6 / contract-audit O-5: the dash's own cooldown/availability is checked FIRST, before
        // any source action is canceled. A dash on cooldown rejects once with the remaining cooldown
        // left completely untouched — the active action keeps running and never loses its phase.
        if (dash.GetRemainingCooldown(gameObject) > 0f) return Reject(4, AbilityUseFailure.Cooldown);
        if (!GameplayInputReady) return Reject(4, AbilityUseFailure.Interaction);

        if (IsCasting)
        {
            // An action is in progress: the dash-cancel is NOT an unconditional escape anymore. It is
            // routed through the same shared CancelResolver every other cancel uses (R6.2), testing
            // the active action's authored Dash CancelRule at the current progress together with the
            // dash's availability. This replaces the old ad-hoc FinishForDodge gate that cancelled an
            // Asura cast immediately, ignoring the cancel window (R6.2/R6.4 fix).
            CancelDecision decision = ResolveCancel(CancelTarget.Dash, _ => IsDashAvailable(dash));

            switch (decision)
            {
                case CancelDecision.Authorized:
                    // R6.3: Dash rule open AND dash available — cancel the active action, then start
                    // the dash from this eligible input. Falls through to activation below.
                    CancelActiveAction();
                    break;

                case CancelDecision.DeniedWindowClosed:
                case CancelDecision.DeniedInfeasible:
                    // R6.4: the Dash rule is still closed but the dash itself is available — the only
                    // impediment is temporal, so buffer the Dash intent and execute it on the first
                    // frame the Dash rule opens (handled by TickDashBuffer). No rejection is emitted
                    // for a temporal miss (O-6). If the dash is NOT available this is not purely
                    // temporal, so fall through to a single terminal rejection instead.
                    if (IsDashAvailable(dash))
                    {
                        BufferDashIntent(dash);
                        return false;
                    }
                    return Reject(4, AbilityUseFailure.Busy);

                default:
                    // R6.5/R6.6: DeniedUnavailable (dash unavailable while a window was open) — keep
                    // the active action unchanged (no phase change) and reject exactly once.
                    return Reject(4, AbilityUseFailure.Busy);
            }
        }

        // Not casting (or the active action was just authorized-cancelled above): run the dash through
        // the standard availability gates and activate it. CheckUse(4, …) handles BlocksWorldInput,
        // dead/inactive, lobby and mana; IsCasting is now false so it will not re-reject with Busy.
        if (!CheckUse(4, dash, GamePreferences.Binding(GameControl.Dash))) return false;
        return ActivateDash(dash);
    }

    /// <summary>
    /// Starts <paramref name="dash"/> and, on success, raises the dash events in the contract order
    /// (contract-audit O-5): <see cref="AbilityUsed"/>(4) first, then the run's <c>OnDash</c> hook —
    /// each exactly once. On a failed <see cref="DashScript.TryActivate"/> it rejects once with
    /// <see cref="AbilityUseFailure.Requirement"/> and raises no dash events.
    /// </summary>
    private bool ActivateDash(DashScript dash)
    {
        if (!dash.TryActivate(gameObject)) return Reject(4, AbilityUseFailure.Requirement);
        DiscardBufferedBasic();
        AbilityUsed?.Invoke(4);
        // R6.9: a dash succeeded — raise OnDash exactly once, AFTER AbilityUsed(4) (O-5). The bus is
        // reached through the RunBoons reference bound to this holder (no scene lookup) and is null
        // outside a run.
        if (_runBoons) _runBoons.Hooks?.RaiseDash();
        return true;
    }

    /// <summary>
    /// Whether the dash can be serviced right now independent of the cancel window (R6.3): not
    /// world-blocked, the holder active, the player alive with enough mana, a camera present (the
    /// dash reads the cursor), off cooldown, and not already dashing. Used as the resolver's
    /// <see cref="DestinationAvailability"/> for <see cref="CancelTarget.Dash"/> so cooldown/resource
    /// gating stays a single source of truth. Cooldown is also pre-checked in <see cref="TryUseDash"/>
    /// so a dash on cooldown rejects before any cancel (O-5).
    /// </summary>
    private bool IsDashAvailable(DashScript dash) =>
        dash && !BlocksWorldInput && isActiveAndEnabled && playerActor && !playerActor.IsDead &&
        playerActor.HasMana(dash.ManaCost) && Camera.main && dash.GetRemainingCooldown(gameObject) <= 0f &&
        !dash.IsDashing(gameObject);

    /// <summary>
    /// Stores a Dash <see cref="CommandIntent"/> in the single-slot <see cref="InputBuffer"/> when the
    /// only impediment to a dash-cancel is temporal (R6.4). The buffered dash is retried every frame
    /// by <see cref="TickDashBuffer"/> and fires on the first frame the Dash CancelRule opens. The aim
    /// (cursor) is re-derived by the dash itself at activation, so the intent carries no stale target.
    /// </summary>
    private void BufferDashIntent(DashScript dash)
    {
        _bufferedContinuation = 0;
        _bufferedBasicWeapon = null;
        _bufferedDash = dash;
        _inputBuffer.Store(new CommandIntent(
            CommandKind.Dash, null, Vector3.zero, _inputClock, _intentSequence++));
    }

    /// <summary>
    /// Per-frame tick for the buffered dash (R6.4). Expires the slot against the unscaled clock, then,
    /// while the Dash intent is still pending, attempts to consume it the moment the Dash CancelRule
    /// opens (resolver Authorized) or the action ends. On a successful consume it cancels the active
    /// action (if any) and activates the dash exactly as a live press would, preserving the
    /// AbilityUsed(4)→OnDash order (O-5). A dash that becomes unavailable or whose window never opens
    /// before expiry is dropped silently (O-6).
    /// </summary>
    private void TickDashBuffer()
    {
        _inputBuffer.Expire(_inputClock);
        if (_bufferedContinuation != 0)
        {
            if (!_breakerCombat || _breakerCombat.CadencedExecution != _bufferedContinuation)
            { _inputBuffer.TryConsume(_inputClock, true, out _); _bufferedContinuation = 0; }
            else if (!BlocksWorldInput && _inputBuffer.TryConsume(_inputClock, IsCadencedWaiting, out _))
            { long execution = _bufferedContinuation; _bufferedContinuation = 0;
                if (_breakerCombat.TryContinueCadenced(execution)) { if (_characterControl) _characterControl.DiscardPendingGroundMovement(); }
                else if (_breakerCombat.IsWaitingWithoutTarget) Reject(3, AbilityUseFailure.NoTarget); }
            if (!_inputBuffer.HasPending) _bufferedContinuation = 0;
            return;
        }
        if (!_inputBuffer.HasPending || !_bufferedDash) return;

        DashScript dash = _bufferedDash;

        // The applicable window is "the Dash cancel rule is open now" while an action runs, or "no
        // action is in progress" once the active action has ended (R5.3/R5.4). Compute whether the
        // dash may fire this frame, reusing the shared resolver so there is no second window rule.
        bool windowOpen;
        bool cancelActive = false;
        if (IsCasting)
        {
            CancelDecision decision = ResolveCancel(CancelTarget.Dash, _ => IsDashAvailable(dash));
            windowOpen = decision == CancelDecision.Authorized;
            cancelActive = windowOpen;
        }
        else
        {
            // Action ended: the dash can fire as long as it is available (cooldown/mana/etc.).
            windowOpen = IsDashAvailable(dash);
        }

        if (!_inputBuffer.TryConsume(_inputClock, windowOpen, out _))
        {
            // Not fired this frame: either expired (already cleared by Expire/TryConsume) or the
            // window is still closed (kept, no rejection — O-6). Clear our dash ref if the slot
            // emptied so a later unrelated store doesn't resurrect it.
            if (!_inputBuffer.HasPending) _bufferedDash = null;
            return;
        }

        _bufferedDash = null;
        if (cancelActive) CancelActiveAction();
        ActivateDash(dash);
    }

    private bool Reject(int index, AbilityUseFailure reason)
    {
        AbilityRejected?.Invoke(index, reason);
        return false;
    }

    public float GetRemainingCooldown(int index) =>
        index >= 0 && index < cooldownTimers.Length ? Mathf.Max(0f, cooldownTimers[index]) : 0f;

    /// <summary>
    /// Reduces the remaining cooldown of every slot currently in Cooldown by <paramref name="seconds"/>,
    /// clamped at zero. Acts only on the live run-scoped cooldownTimers; never reads or writes the source
    /// ability's authored cooldownTime (R6.2). A non-positive value is a no-op (R6.1), and slots that are
    /// Ready or Active are left untouched (R6.3).
    /// </summary>
    public void ReduceCooldowns(float seconds) => ReduceCooldowns(seconds, -1);

    internal void ReduceCooldowns(float seconds, int excludedSlot)
    {
        if (seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
        for (int i = 0; i < cooldownTimers.Length; i++)
        {
            if (i == excludedSlot || states[i] != AbilityState.Cooldown) continue;
            cooldownTimers[i] = Mathf.Max(0f, cooldownTimers[i] - seconds); // R6.2
        }
    }

    internal bool UsesDirectAsuraInput => _characterControl && _characterControl.DirectMovementEnabled &&
        playerActor && WeaponRunModifiers.Identify(playerActor.CurrentWeapon) == RunWeaponFamily.Gauntlet &&
        activeAbilities.Length > 3 && activeAbilities[3] is BreakerGauntletAbility asura && asura.AsuraBurst;
    internal bool UsesDirectWeaponSpecial => _characterControl && _characterControl.DirectMovementEnabled && activeAbilities.Length > 3;
    public KeyCode GetAbilityKey(int index) => ResolveKey(index);
    public float GetCooldownRatio(int index) => index >= 0 && index < activeAbilities.Length
        ? Mathf.Clamp01(GetRemainingCooldown(index) / Mathf.Max(0.001f, GetCooldownDuration(activeAbilities[index]))) : 0f;

    public bool IsAbilityActive(int index) =>
        index >= 0 && index < states.Length && states[index] == AbilityState.Active;

    private void TickActive(int index, Ability ability)
    {
        if (_expandedActive[index])
        {
            if (_bowBoonCombat && _bowBoonCombat.IsExecuting && _bowBoonCombat.ActiveSlot == index ||
                _spearBoonCombat && _spearBoonCombat.IsExecuting && _spearBoonCombat.ActiveSlot == index) return;
            _expandedActive[index] = false; activeTimers[index] = 0f;
        }
        else
        {
            activeTimers[index] -= Time.deltaTime;
            if (activeTimers[index] > 0f) return;
        }

        states[index] = AbilityState.Cooldown;
        cooldownTimers[index] = GetCooldownDuration(ability);
    }

    private void TickCooldown(int index)
    {
        cooldownTimers[index] -= Time.deltaTime;
        if (cooldownTimers[index] <= 0f)
        {
            states[index] = AbilityState.Ready;
        }
    }

    private bool IsAbilityKeyPressed(int index)
    {
        if (index != 3 || !UsesDirectWeaponSpecial) return GamePreferences.WasPressed(ResolveKey(index));
        bool special = GamePreferences.WasWeaponSpecialPressed();
        if (special && _characterControl.DirectPointerIsOverUi)
        { _characterControl.RequireAttackRelease(); return false; }
        // Direct weapon specials belong exclusively to the configured secondary channel.
        // Keep the saved legacy binding intact, but do not use it as an activation alias.
        return special;
    }

    private KeyCode ResolveKey(int index) => index == 3 && UsesDirectWeaponSpecial ? GamePreferences.WeaponSpecialBinding : index >= 0 && index < 4
        ? GamePreferences.Binding((GameControl)((int)GameControl.Skill1 + index)) : KeyCode.None;

    private float GetCooldownDuration(Ability ability)
    {
        float cooldownTime = ability ? ability.cooldownTime : 0f;
        float cooldownMultiplier = playerActor
            ? playerActor.Stats.CooldownMultiplier
            : 1f;
        if (_breakerCombat) cooldownTime *= _breakerCombat.GolpeCooldown(ability);
        return Mathf.Max(0f, cooldownTime * cooldownMultiplier);
    }

#if ENABLE_INPUT_SYSTEM
    private static bool TryGetKey(KeyCode keyCode, out Key key)
    {
        if (keyCode == KeyCode.None)
        {
            key = Key.None;
            return false;
        }

        if (keyCode == KeyCode.Return)
        {
            key = Key.Enter;
            return true;
        }

        if (keyCode == KeyCode.BackQuote)
        {
            key = Key.Backquote;
            return true;
        }

        if (keyCode == KeyCode.LeftControl)
        {
            key = Key.LeftCtrl;
            return true;
        }

        if (keyCode == KeyCode.RightControl)
        {
            key = Key.RightCtrl;
            return true;
        }

        if (keyCode == KeyCode.LeftCommand || keyCode == KeyCode.LeftApple)
        {
            key = Key.LeftMeta;
            return true;
        }

        if (keyCode == KeyCode.RightCommand || keyCode == KeyCode.RightApple)
        {
            key = Key.RightMeta;
            return true;
        }

        string name = keyCode.ToString();
        if (name.StartsWith("Alpha", StringComparison.Ordinal))
        {
            name = "Digit" + name.Substring("Alpha".Length);
        }
        else if (name.StartsWith("Keypad", StringComparison.Ordinal))
        {
            name = "Numpad" + name.Substring("Keypad".Length);
        }

        return Enum.TryParse(name, out key);
    }
#endif
}
