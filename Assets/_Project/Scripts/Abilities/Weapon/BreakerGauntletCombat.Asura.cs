using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Asura of one punch: the Ico opens, each scale locks an enemy, everything holds, Dante punches once and every
/// fist lands in the same instant. This partial only runs the clock, the damage and the boon children;
/// <see cref="AsuraVolley"/> decides who is hit and <see cref="AsuraSignals"/> is all the art needs to listen to.
/// </summary>
public sealed partial class BreakerGauntletCombat
{
    private readonly AsuraTargetScanner _asuraScanner = new AsuraTargetScanner();
    private readonly List<AsuraVolley.Share> _asuraShares = new List<AsuraVolley.Share>();
    private readonly List<AsuraFists> _asuraFists = new List<AsuraFists>();
    private AsuraVolley _volley;
    private bool _volleyFinished;

    public AsuraVolleySignals AsuraSignals { get; } = new AsuraVolleySignals();
    /// <summary>Seconds since the current salvo opened. Stands still in pause and hitstop.</summary>
    public float AsuraElapsed => _volley != null ? _elapsed : 0f;
    /// <summary>Tests aim without a mouse.</summary>
    internal Vector3? AsuraPointerOverride { get; set; }
    internal AsuraVolley CurrentAsuraVolley => _volley;

    /// <summary>From the opening of a salvo to its punch nothing drags Dante. The free wait of the Cadenciado is not rooted.</summary>
    internal bool IsRootedByAsura => IsExecuting && _volley != null && !_volley.Punched;

    // The Asura Form review scene keeps the old burst, whatever its asset says.
    private bool UsesAsuraVolley => AsuraForm == null && _snapshot?.Volley != null;
    private float CadencedBufferStart => _volley != null && _volley.Salvo == 0 ? _volley.Impact : _snapshot.CadencedRecoveryStart;

    // ------------------------------------------------------------------ refusal

    /// <summary>A charged Asura that would find nobody. False while the bar is not full: that refusal comes first.</summary>
    internal bool LacksAsuraTarget(BreakerGauntletAbility ability)
        => ability && ability.AsuraBurst && AsuraForm == null && ability.AsuraVolley != null && ability.AsuraVolley.enabled
            && _momentum.IsReady && !_asuraScanner.Any(transform.position, ability.AsuraVolley.range, ability.AsuraVolley.chestHeight);

    private bool LacksSalvoTarget()
        => UsesAsuraVolley && !_asuraScanner.Any(transform.position, _snapshot.Volley.range, _snapshot.Volley.chestHeight);

    /// <summary>The Cadenciado is waiting and the next press would hit nobody: the press is not spent.</summary>
    internal bool IsWaitingWithoutTarget => IsCadencedWaiting && LacksSalvoTarget();

    // ------------------------------------------------------------------ cast

    private IEnumerator ExecuteAsuraVolley(BreakerGauntletAbility ability)
    {
        IsExecuting = true; _activeAbility = ability; _activeSteps = _snapshot.CopySteps();
        long execution = _castContext.Execution;
        bool cadenced = _snapshot.Mutation == GauntletMutation.CadencedAsura;
        _cadencedStrike = 0; _cadencedClock = 0f; _cadencedClockFrame = Time.frameCount;
        _cadencedWaiting = false; _finisherApplied = false; _volleyFinished = false;
        _perfectCadence = true; _perfectContinuations = 0;
        if (TryGetComponent(out CharControlScript control)) control.CancelCombo();
        AttachAsuraScales();
        PrepareAsuraSalvo();
        try
        {
            while (OwnsAsura(execution))
            {
                if (!_player || _player.IsDead || _player.CurrentWeapon != _weapon || !_holder.isActiveAndEnabled) yield break;
                if (_cadencedWaiting || Time.deltaTime <= 0f || _player.IsCombatHitStopped) { yield return null; continue; }
                _elapsed = Mathf.Min(_volley.Duration, _elapsed + Time.deltaTime);
                TurnDuringAsura(Time.deltaTime);
                PoseAsura();
                if (_volley.Advance(_elapsed, AsuraPointer()) && OwnsAsura(execution)) PunchAsura();
                // The punch can end the encounter or the cast; a hitstop it started holds the recovery on the next frame.
                if (!OwnsAsura(execution)) yield break;
                if (_elapsed >= _volley.Duration)
                {
                    if (!cadenced || _cadencedStrike >= 2) { _volleyFinished = true; yield break; }
                    ReleaseCadencedStrike();
                    _cadencedWaiting = true; _cadencedWaitUntil = CadencedNow + _snapshot.CadencedWaitDuration;
                    AsuraSignals.RaiseWaiting(_snapshot.CadencedWaitDuration);
                }
                yield return null;
            }
        }
        finally { if (OwnsAsura(execution)) { RestoreCastState(); _cast = null; } }
    }

    private bool OwnsAsura(long execution) => IsExecuting && _volley != null && _castContext != null && _castContext.Execution == execution;
    private SkillMotion AsuraMotion => _cadencedStrike % 2 == 0 ? SkillMotion.PunchRight : SkillMotion.PunchLeft;

    private void PrepareAsuraSalvo()
    {
        var settings = _snapshot.Volley;
        _elapsed = 0f;
        _volley = new AsuraVolley(this, settings, _asuraScanner, AsuraSignals, _cadencedStrike);
        ExecutionDuration = _volley.Duration;
        bool cadenced = _snapshot.Mutation == GauntletMutation.CadencedAsura;
        // Later salvos of the Cadenciado keep their own, already tuned, dash window.
        _activeProfile = _volley.Salvo > 0 ? CombatActionProfile.CadencedStrike(_volley.Salvo)
            : CombatActionProfile.AsuraVolley(_volley.LockEnd / _volley.Duration, _volley.Impact / _volley.Duration, !cadenced);
        _player.SetDamageTakenMultiplier(this, settings.damageTaken);
        _agentLocked = _agent && _agent.enabled && _agent.isOnNavMesh;
        if (_agentLocked)
        {
            _savedStopped = _agent.isStopped; _savedRotation = _agent.updateRotation;
            _agent.ResetPath(); _agent.isStopped = true; _agent.updateRotation = false;
        }
        AsuraSignals.Raise(new AsuraOpening(_volley.Salvo, cadenced, _volley.LockStart, _volley.LockEnd, _volley.Impact, _volley.Duration, settings.range));
    }

    // Called by RestoreCastState on every way out: natural end, dash, death, weapon swap, end of the encounter.
    private void EndAsuraVolley()
    {
        if (_volley == null) return;
        _volley.ReleaseHolds();
        _volley = null;
        AsuraSignals.RaiseEnded(!_volleyFinished);
    }

    private void TurnDuringAsura(float delta)
    {
        // The mouse aims while the scales lock; after that Dante squares up to the principal.
        Vector3 to = _volley.Aiming ? AsuraPointer() : _volley.Principal ? _volley.PrincipalPoint : transform.position;
        Vector3 flat = to - transform.position; flat.y = 0f;
        if (flat.sqrMagnitude < .01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), _snapshot.Volley.turnSpeed * delta);
    }

    private Vector3 AsuraPointer()
    {
        if (AsuraPointerOverride.HasValue) return AsuraPointerOverride.Value;
        Camera camera = Camera.main;
        if (camera)
        {
            Ray ray = camera.ScreenPointToRay(PointerPosition());
            if (new Plane(Vector3.up, transform.position).Raycast(ray, out float hit)) return ray.GetPoint(hit);
        }
        return transform.position + transform.forward * 3f;
    }

    // ------------------------------------------------------------------ the punch

    private void PunchAsura()
    {
        var snapshot = _snapshot; var settings = snapshot.Volley; var volley = _volley; var context = _castContext;
        int salvo = volley.Salvo;
        AreaHitStep step = _activeSteps[salvo];
        float fraction = snapshot.VolleyFraction(salvo), extraStance = settings.extraFistStance * snapshot.VolleyStanceScale * fraction;
        bool last = salvo == snapshot.LastDirectProducer;
        if (last) _finisherApplied = true;
        volley.Distribute(_asuraShares);
        _asuraFists.Clear();
        var strikes = new List<TargetedStrike>(_asuraShares.Count);
        foreach (var share in _asuraShares)
        {
            int extra = share.Fists - 1;
            TargetedStrike strike = AsuraStrike(share.Target, step.damageMultiplier + settings.extraFistMultiplier * fraction * extra,
                step.stanceDamage + extraStance * extra, settings.chestHeight);
            strikes.Add(strike);
            _asuraFists.Add(new AsuraFists(share.Target, strike.Point, strike.Direction, share.Fists, _asuraFists.Count == 0));
        }
        if (_asuraFists.Count > 0) transform.rotation = Quaternion.LookRotation(_asuraFists[0].Direction);
        PoseAsura();
        bool wave = salvo == 2 && snapshot.PerfectRhythm && _perfectCadence && _perfectContinuations == 2 && _asuraShares.Count > 0;
        Actor principal = _asuraShares.Count > 0 ? _asuraShares[0].Target : null;
        Vector3 center = volley.PrincipalPoint;
        // Before the damage: it can end the cast, and the children belong to a punch that was really thrown.
        bool produces = _contexts.ClaimProducer(context, salvo);
        if (produces)
        {
            ScheduleChildren(context, snapshot);
            ScheduleAsuraEchoes(context, snapshot, volley);
            ScheduleAsuraColossal(context, snapshot, volley);
        }
        AsuraSignals.Raise(new AsuraPunch(salvo, 0, _asuraFists));
        var area = AsuraArea(settings);
        // One feedback scope for the whole punch and its wave: a single hitstop, however many enemies were hit.
        using (_player.BeginImpactFeedback(HitStop.ClampDuration(last ? settings.hitStop : settings.salvoHitStop), ExecutionId.Next().Value, salvo))
        {
            int hits = _player.ApplyTargetedStrikes(strikes, step, _weapon, true, context, _energyPolicy, salvo);
            if (last) ReportBlow(context, step.damageMultiplier, true, hits);
            if (wave) StrikeRhythmWave(context, settings, step, principal, center);
        }
        ReportSkillStrike(snapshot, area);
    }

    private TargetedStrike AsuraStrike(Actor target, float multiplier, float stance, float chest)
    {
        Vector3 away = target.transform.position - transform.position; away.y = 0f;
        Vector3 direction = away.sqrMagnitude > .0001f ? away.normalized : transform.forward;
        return new TargetedStrike(target, multiplier, stance, direction, target.transform.position + Vector3.up * chest);
    }

    // ------------------------------------------------------------------ boons

    // Timing Perfeito: a wave around the principal, 40% of the first fist, for whoever stands next to it.
    private void StrikeRhythmWave(GauntletImpactContext parent, AsuraVolleySettings settings, AreaHitStep step, Actor principal, Vector3 center)
    {
        if (!_contexts.IsValid(parent)) return;
        var child = _contexts.BeginChild(parent, GauntletImpactOrigin.Technique, GauntletExpansionCatalog.PerfectRhythmId);
        try
        {
            var near = new List<Actor>();
            _asuraScanner.Find(center, settings.rhythmRadius, settings.chestHeight, near);
            near.Remove(principal);
            var strikes = new List<TargetedStrike>(near.Count);
            foreach (var enemy in near)
            {
                Vector3 away = enemy.transform.position - center; away.y = 0f;
                strikes.Add(new TargetedStrike(enemy, step.damageMultiplier * settings.rhythmFraction, step.stanceDamage * settings.rhythmFraction,
                    away.sqrMagnitude > .0001f ? away.normalized : transform.forward, enemy.transform.position + Vector3.up * settings.chestHeight));
            }
            var ripple = step.Copy(); ripple.breakEffect = StanceBreakEffect.None; // derived hits never throw
            AsuraSignals.RaiseRhythm(center, settings.rhythmRadius);
            _player.ApplyTargetedStrikes(strikes, ripple, _weapon, false, child, _energyPolicy, 500);
        }
        finally { _energyPolicy.Close(child); }
    }

    // Bis do Asura: the punch again, once per level, on whoever is still standing among the locked.
    private void ScheduleAsuraEchoes(GauntletImpactContext parent, GauntletExecutionSnapshot snapshot, AsuraVolley volley)
    {
        int rank = snapshot.Rank(WeaponBoon.AsuraEcho);
        if (rank <= 0) return;
        var steps = snapshot.CopySteps();
        for (int i = 0; i < rank && snapshot.DirectStepCount + i < steps.Count; i++)
        {
            var child = new PendingChild { Context = _contexts.BeginChild(parent, GauntletImpactOrigin.Echo, WeaponRunModifiers.CatalogId(WeaponBoon.AsuraEcho)) };
            _children.Add(child);
            child.Routine = StartCoroutine(ExecuteAsuraEcho(child, snapshot, volley, steps[snapshot.DirectStepCount + i], i + 1, _weapon));
        }
    }

    private IEnumerator ExecuteAsuraEcho(PendingChild child, GauntletExecutionSnapshot snapshot, AsuraVolley volley, AreaHitStep step, int repetition, WeaponScript weapon)
    {
        try
        {
            var settings = snapshot.Volley;
            yield return WaitCombatSeconds(settings.echoDelay * repetition);
            if (!_player || _player.IsDead || !_energyPolicy.IsLive(child.Context)) yield break;
            var living = new List<Actor>();
            volley.CopyLiving(living, settings.echoMaxTargets);
            if (living.Count == 0) yield break;
            var strikes = new List<TargetedStrike>(living.Count);
            var fists = new List<AsuraFists>(living.Count);
            foreach (var target in living)
            {
                var strike = AsuraStrike(target, settings.echoMultiplier, settings.echoStance * snapshot.VolleyStanceScale, settings.chestHeight);
                strikes.Add(strike);
                fists.Add(new AsuraFists(target, strike.Point, strike.Direction, 1, fists.Count == 0));
            }
            AsuraSignals.Raise(new AsuraPunch(volley.Salvo, repetition, fists));
            // The impact budget of the root cuts from the end: principal first, last repetitions lost first.
            _player.ApplyTargetedStrikes(strikes, step, weapon, true, child.Context, _energyPolicy, snapshot.DirectStepCount + repetition - 1);
        }
        finally { _energyPolicy.Close(child.Context); _children.Remove(child); }
    }

    // Punho Colossal: falls on the principal, following it, or where it died.
    private void ScheduleAsuraColossal(GauntletImpactContext parent, GauntletExecutionSnapshot snapshot, AsuraVolley volley)
    {
        if (!snapshot.ColossalFist) return;
        var point = volley.FollowPrincipal();
        FusionOnColossalFist(parent, point);
        var child = new PendingChild { Context = _contexts.BeginChild(parent, GauntletImpactOrigin.Technique, GauntletLoudBoons.ColossalFistId) };
        _children.Add(child);
        child.Routine = StartCoroutine(ExecuteAsuraColossal(child, snapshot, point, _weapon));
    }

    private IEnumerator ExecuteAsuraColossal(PendingChild child, GauntletExecutionSnapshot snapshot, System.Func<Vector3> point, WeaponScript weapon)
    {
        try
        {
            var settings = snapshot.Volley;
            const float radius = GauntletLoudBoons.ColossalRadius;
            AsuraSignals.Raise(new AsuraColossal(point, GauntletLoudBoons.ColossalDelay, radius));
            float elapsed = 0f;
            while (elapsed < GauntletLoudBoons.ColossalDelay)
            {
                point(); // keeps the last living position fresh
                yield return null;
                if (_player && !_player.IsCombatHitStopped) elapsed += Time.deltaTime;
            }
            if (!_player || _player.IsDead || !_energyPolicy.IsLive(child.Context)) yield break;
            var fist = RadialStep(snapshot.CopySteps()[snapshot.LastDirectProducer], radius, 1f);
            fist.damageMultiplier = settings.colossalMultiplier; fist.stanceDamage = settings.colossalStance * snapshot.VolleyStanceScale;
            fist.reactionType = HitReactionType.Stagger; fist.hitStrength = HitStrength.Heavy;
            Vector3 at = point(); Quaternion rotation = transform.rotation;
            AsuraSignals.RaiseColossalLanded(at, radius);
            SequencedAreaAttackAbility.ApplyHitStep(Matrix4x4.TRS(at, rotation, Vector3.one), rotation, _player, weapon, fist, !EnsureScales(),
                snapshot.EffectColor, child.Context, _energyPolicy, snapshot.DirectStepCount + 96);
        }
        finally { _energyPolicy.Close(child.Context); _children.Remove(child); }
    }

    private IEnumerator WaitCombatSeconds(float seconds)
    {
        for (float elapsed = 0f; elapsed < seconds;)
        { yield return null; if (_player && !_player.IsCombatHitStopped) elapsed += Time.deltaTime; }
    }
}
