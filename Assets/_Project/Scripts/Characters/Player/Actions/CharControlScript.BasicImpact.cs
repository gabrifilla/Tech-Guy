using UnityEngine;

public partial class CharControlScript
{
    private ActionImpactScheduler _basicScheduler;
    private CombatActionProfile _basicProfile;
    private GauntletImpactContext _basicContext;
    private GauntletEnergyPolicy _basicEnergy;
    private WeaponScript _basicWeapon;
    private SkillAnimationPlayer _basicAnimation;
    private float _basicStartedAt, _basicDuration, _basicRange, _basicScale, _basicDamage, _basicMultiplier = 1f, _basicProgress;
    private Vector3 _basicBox;
    private float _basicTornadoDamage;
    private int _basicAttackIndex, _basicContactFrame = -1;
    private bool _basicResolving;

    // Read-only observation of the existing action, consumed by GameplayObservation as well as tests.
    public bool HasScheduledBasic => _basicScheduler != null;
    public float BasicImpactProgress => _basicProgress;
    public float BasicImpactDuration => _basicDuration;
    public float BasicImpactFraction => _basicProfile != null && _basicProfile.ImpactEvents.Count > 0
        ? _basicProfile.ImpactEvents[0].At : 0f;

    private bool BeginGauntletBasicImpact(int attackIndex, float duration, float range, float scale, Vector3 box)
    {
        var profile = weapon.BasicProfile;
        // Unauthored legacy fixtures retain their previous path. The shipped Gauntlet is authored.
        if (profile == null || profile.ImpactEvents == null || profile.ImpactEvents.Count == 0) return false;
        EndGauntletBasicImpact();
        _basicProfile = profile.Copy();
        _basicWeapon = weapon; _basicAttackIndex = attackIndex; _basicDuration = duration;
        _basicRange = range; _basicScale = scale; _basicBox = box; _basicDamage = weapon.attackDamage;
        _basicStartedAt = Time.time; _basicProgress = 0; _basicContactFrame = -1;
        var combat = playerActor.GetComponent<BreakerGauntletCombat>() ?? playerActor.gameObject.AddComponent<BreakerGauntletCombat>();
        combat.Configure(weapon);
        bool finisher = attackAnimations != null && attackAnimations.Length > 0 && attackIndex == attackAnimations.Length - 1;
        _basicFinal = finisher;
        _basicMultiplier = combat.BlowHook?.BasicMultiplier(finisher) ?? 1f;
        _basicContext = combat.BeginBasicExecutionWithFinisher(finisher); _basicEnergy = combat.EnergyPolicy;
        _basicTornadoDamage = 0f;
        if (finisher && _basicContext?.Snapshot?.BasicMutationId == TitanicFistsDefinition.Id)
        {
            playerActor.TryGetComponent(out MomentumStacks momentum);
            int rank = _basicContext.Snapshot.Rank(WeaponBoon.MomentumStrike);
            // Noncritical packet at acceptance. No RNG call and no target-specific modifier/receipt.
            _basicTornadoDamage = playerActor.Stats.CaptureAttackDamage(_basicDamage, _basicMultiplier, 0f,
                momentum ? momentum.Modifier : null,
                momentum && momentum.isActiveAndEnabled ? momentum.BatchMultiplier(rank) : 1f).Amount;
        }
        _basicAnimation = GetComponent<SkillAnimationPlayer>() ?? gameObject.AddComponent<SkillAnimationPlayer>();
        PunchCarry.Ensure(gameObject);
        _basicScheduler = new ActionImpactScheduler(ExecutionId.Next(), new ExecutionImpactLedger(),
            _basicProfile.BuildTimeline(), _basicProfile.ImpactEvents, EmitGauntletBasicImpact, EmitGauntletBasicImpact);
        BeginBasicStep(attackIndex, range * scale);
        SampleGauntletBasicPose(); // Immediate acceptance/anticipation; no damage here.
        BasicFists.Raise(new BasicFistThrow(attackIndex, finisher, BasicMotion.Side(), BasicImpactFraction * duration, BasicArea()));
        return true;
    }

    // The clip drives the body, so the controller waits in Idle below it. Its old attack state would show between punches.
    private bool RestControllerUnderPunch()
    {
        if (!_basicAnimation || !_basicAnimation.IsPlaying) return false;
        if (animator && animator.runtimeAnimatorController && animator.layerCount > 0 && animator.HasState(0, Animator.StringToHash(IDLE)) &&
            (animator.IsInTransition(0) || !animator.GetCurrentAnimatorStateInfo(0).IsName(IDLE)))
            animator.CrossFadeInFixedTime(IDLE, .08f, 0);
        return true;
    }

    private bool BasicOwnerIsLive() => playerActor && !playerActor.IsDead && playerActor.isActiveAndEnabled &&
        playerActor.CurrentWeapon == _basicWeapon && !isDashing && !(dashScript && dashScript.IsDashing(gameObject));

    private void FixedUpdate()
    {
        if (_basicScheduler == null) return;
        if (!BasicOwnerIsLive()) { CancelCombo(); return; }
        if (Time.timeScale <= 0 || playerActor.IsCombatHitStopped) return;
        float progress = Mathf.Clamp01((Time.time - _basicStartedAt) / _basicDuration);
        // A coarse fixed tick can cross contact AND recovery. Observe crossed eligible contacts
        // in order before giving the shared scheduler its final progress; ledger owns deduplication.
        var scheduler = _basicScheduler;
        foreach (var impact in _basicProfile.ImpactEvents)
        {
            if (impact.At > _basicProgress && impact.At <= progress)
            {
                AdvanceBasicStep(1f); // The body has arrived before the contact is resolved.
                _basicProgress = impact.At; scheduler.Advance(impact.At);
            }
            if (_basicScheduler != scheduler) return; // Reentrant legitimate cancellation during confirmation.
        }
        _basicProgress = progress;
        scheduler.Advance(progress);
    }

    private void EmitGauntletBasicImpact(ImpactEvent impact)
    {
        if (!BasicOwnerIsLive() || _basicContext == null || !_basicEnergy.IsLive(_basicContext)) return;
        var context = _basicContext; var energy = _basicEnergy;
        var acceptedWeapon = _basicWeapon; float acceptedTornadoDamage = _basicTornadoDamage;
        Vector3 contactOrigin = BasicAreaOrigin, contactForward = transform.forward;
        _basicContactFrame = Time.frameCount;
        _basicAnimation.Contact(BasicMotion);
        _basicResolving = true;
        try
        {
            float? stop = null;
            var stops = _basicProfile.HitStopProfiles;
            if (impact.HitStopProfileIndex >= 0 && impact.HitStopProfileIndex < stops.Count)
                stop = stops[impact.HitStopProfileIndex].ClampedDuration;
            using (playerActor.RunStatistics?.BeginAction("Basic"))
            using (playerActor.BeginImpactFeedback(stop, context.Execution, impact.Index))
            {
                var round = RoundFist; var area = BasicArea(); int index = _basicAttackIndex, side = BasicMotion.Side(); bool final = _basicFinal;
                _basicStruck.Clear();
                int damaged = round != null ? StrikeRound(round, contactOrigin, contactForward, context, energy, impact.Index)
                    : playerActor.TryApplyGauntletAreaDamage(contactOrigin, contactForward,
                    _basicRange * _basicScale, _basicBox * _basicScale, AreaHitShape.Box, 0,
                    attackLayers, _basicDamage, _basicMultiplier, 0, BuildBasicAttackReaction(_basicAttackIndex, _basicRange),
                    ShowsBasicArea, null, context, energy, impact.Index);
                BasicFists.Raise(new BasicFistHit(index, final, side, area, damaged));
                // Preserve the existing every-third-emission proc, including a committed whiff.
                _runBasicCount++; TryProcComboNova();
                // Etapa 5a: Ritmo de Luta / Passo Fantasma read the confirmed native batch.
                if (playerActor.TryGetComponent(out BreakerGauntletCombat loud))
                {
                    loud.ReportBlow(context, _basicMultiplier, final, damaged);
                    loud.OnBasicImpact(context, contactOrigin, contactForward, _basicRange * _basicScale, _basicBox * _basicScale, damaged, dashScript,
                        round != null ? _basicStruck : null);
                    if (loud.AsuraForm != null)
                        loud.ReportFormBasic(contactOrigin, contactForward, _basicRange * _basicScale, _basicBox * _basicScale, attackLayers, _basicDamage);
                }
            }
            // This is after the native HP/notification/feedback batch, never a cosmetic hit hook.
            if (playerActor && !playerActor.IsDead && playerActor.isActiveAndEnabled && playerActor.CurrentWeapon == acceptedWeapon &&
                playerActor.TryGetComponent(out ProtocolRuntime protocols))
            {
                if (protocols.CommitTitanicTerminalContact(context, impact.Index, acceptedTornadoDamage))
                    protocols.QueueTitanicFists(context, contactOrigin, contactForward,
                        _basicRange * _basicScale, _basicBox * _basicScale, attackLayers, acceptedWeapon);
                else protocols.QueueNoncombatTitanicContact(context, impact.Index, contactOrigin, contactForward, acceptedWeapon);
            }
        }
        finally
        {
            _basicResolving = false;
            if (_basicContext != context) energy.Close(context); // Cancel during notification cannot revoke committed HP.
        }
    }

    // Jab, cruzado, uppercut. Until the library has the uppercut clip the third punch repeats the jab.
    private SkillMotion BasicMotion => _basicAttackIndex % 2 == 1 ? SkillMotion.PunchLeft :
        _basicAttackIndex == 2 && _basicAnimation && _basicAnimation.Has(SkillMotion.Uppercut) ? SkillMotion.Uppercut : SkillMotion.PunchRight;
    private void SampleGauntletBasicPose()
    {
        if (!_basicAnimation || _basicProfile == null || Time.timeScale <= 0) return;
        if (_basicContactFrame == Time.frameCount || _basicContactFrame >= 0 && playerActor.IsCombatHitStopped)
        { _basicAnimation.Contact(BasicMotion); return; }
        if (playerActor.IsCombatHitStopped) return;
        float elapsed = Time.time - _basicStartedAt;
        float contact = _basicProfile.ImpactEvents[0].At * _basicDuration;
        if (_basicContactFrame < 0) elapsed = Mathf.Min(elapsed, contact - .00001f);
        _basicAnimation.Strike(BasicMotion, elapsed, 0, contact, _basicDuration);
    }
    private void LateUpdate()
    {
        SampleDirectMovement();
        if (_basicScheduler == null) return;
        if (!BasicOwnerIsLive()) { CancelCombo(); return; }
        if (_basicContactFrame < 0)
            AdvanceBasicStep(Mathf.Clamp01((Time.time - _basicStartedAt) / Mathf.Max(.0001f, _basicProfile.ImpactEvents[0].At * _basicDuration)));
        SampleGauntletBasicPose(); _basicAnimation.ReapplyPose();
    }
    private void EndGauntletBasicImpact()
    {
        if (_basicScheduler == null) return;
        if (!_basicResolving) _basicFists?.RaiseCancelled();
        _basicScheduler.StopAndCloseWindows(); _basicScheduler = null; EndBasicStep();
        var context = _basicContext; _basicContext = null;
        if (!_basicResolving && context != null) _basicEnergy.Close(context);
        if (_basicAnimation) _basicAnimation.Release();
    }
}
