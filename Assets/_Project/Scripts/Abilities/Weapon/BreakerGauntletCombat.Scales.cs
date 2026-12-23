using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Presentation of the Avanço, the Sequência and the Abalo with Ico's scales (<see cref="IcoScaleField"/>). It only reads the accepted
/// cast: every area, radius and instant comes from the step or the scheduler, and nothing here feeds back into them.
/// </summary>
public sealed partial class BreakerGauntletCombat
{
    private const float LastLinkSeconds = .35f; // The finished zigzag stays readable for a moment before it falls.

    private IcoScaleField _scales;
    private float _scaleContact, _scaleStrong;

    /// <summary>Test seam: what the scales are still drawing.</summary>
    internal int LiveScaleCount => _scales ? _scales.LiveCount : 0;

    // Direct impacts of the internal slots Q, W and E. The Uppercut Eclipse keeps its own effect.
    private bool UsesScales(GauntletExecutionSnapshot snapshot) => snapshot != null && !snapshot.Asura &&
        snapshot.Slot >= GauntletActionSlot.Q && snapshot.Slot <= GauntletActionSlot.E &&
        snapshot.Mutation != GauntletMutation.EclipseUppercut && EnsureScales();

    private bool EnsureScales()
    {
        if (!_scales && _player) _scales = IcoScaleField.Ensure(gameObject, _player.HandTransform);
        return _scales && _scales.isActiveAndEnabled;
    }

    private void BeginScaleCast(List<AreaHitStep> steps, float advance)
    {
        if (!UsesScales(_snapshot) || steps.Count == 0) return;
        _scaleContact = ContactTime(steps, 0); _scaleStrong = ContactTime(steps, _snapshot.LastDirectProducer);
        if (_snapshot.Slot == GauntletActionSlot.E) { _scales.Shock.Begin(); return; }
        if (_snapshot.Slot == GauntletActionSlot.W)
        {
            _scales.Fists.Begin();
            for (int i = 0; i < steps.Count; i++) { AreaOf(steps[i], out float range, out float width); _scales.Fists.Plan(ContactTime(steps, i), range, width, steps[i].localOffset.x, Motion(_activeAbility, i).Side()); }
            if (_snapshot.Hurricane) _scales.Fists.BeginOrbit(steps[0].sphereRadius);
            return;
        }
        _scales.Advance.KeepsTrail = _snapshot.LightningTrail;
        _scales.Advance.Begin(advance, _snapshot.ChainAdvance, _castIsChain);
    }

    // The scheduler emits at the authored fraction; plans without a profile (Abalo Aéreo, Magnético) use the step delay.
    private float ContactTime(List<AreaHitStep> steps, int index)
    {
        if (_scheduler != null)
            foreach (var impact in _activeProfile.ImpactEvents)
                if (impact.AreaHitStepIndex == index) return impact.At * ExecutionDuration;
        return steps[Mathf.Clamp(index, 0, steps.Count - 1)].delay;
    }

    private void FollowScaleCast()
    {
        if (_volley != null && _scales) { _scales.Asura.Follow(AsuraElapsed); return; }
        if (!IsExecuting || !_scales || !UsesScales(_snapshot)) return;
        if (_snapshot.Slot == GauntletActionSlot.Q) { _scales.Advance.Follow(Mathf.Clamp01(_elapsed / Mathf.Max(.01f, _scaleContact))); return; }
        if (_snapshot.Slot == GauntletActionSlot.W)
        {
            _scales.Fists.Follow(_elapsed);
            if (!_scales.Fists.WantsAim) return;
            AreaOf(_activeSteps[_snapshot.LastDirectProducer], out float reach, out _);
            var ahead = NearestLivingEnemy(transform.position + _scales.Forward * (reach * .5f), reach * .6f, 0f);
            _scales.Fists.Aim(ahead ? Vector3.Dot(ahead.transform.position - transform.position, _scales.Forward) : reach);
            return;
        }
        bool first = _elapsed <= _scaleContact;
        _scales.Shock.Follow(first ? Mathf.Clamp01(_elapsed / Mathf.Max(.01f, _scaleContact)) : Mathf.InverseLerp(_scaleContact, _scaleStrong, _elapsed));
        if (_snapshot.MagnetShock) _scales.Shock.FollowMagnet(_elapsed / Mathf.Max(.01f, _snapshot.LeadTime));
    }

    private bool BeginScaleMagnet()
    {
        if (!UsesScales(_snapshot)) return false;
        _scales.Shock.BeginMagnet(GauntletLoudBoons.MagnetRadius, 1f);
        return true;
    }

    // Same fallbacks as SequencedAreaAttackAbility.ApplyHitStep: the drawing is the queried area.
    private void AreaOf(AreaHitStep step, out float range, out float width)
    {
        range = step.rangeOverride > 0f ? step.rangeOverride : _weapon && _weapon.attackDistance > 0f ? _weapon.attackDistance : 2f;
        width = step.boxSize.x > 0f ? step.boxSize.x : _weapon && _weapon.attackBoxSize.x > 0f ? _weapon.attackBoxSize.x : 2f;
    }

    private void ScaleImpact(GauntletExecutionSnapshot snapshot, AreaHitStep step, bool strong, int enemiesDamaged)
    {
        if (!_scales || _player.IsDead) return;
        AreaOf(step, out float range, out float width);
        Vector3 forward = _scales.Forward, origin = transform.TransformPoint(step.localOffset); origin.y = transform.position.y;
        if (snapshot.Slot == GauntletActionSlot.E)
        {
            if (step.hitShape == AreaHitShape.Sphere) _scales.Shock.Bloom(origin + forward * range, step.sphereRadius, strong);
            else _scales.Shock.Strip(origin, forward, range, width, strong);
            return;
        }
        if (snapshot.Slot == GauntletActionSlot.W)
        {
            bool round = step.hitShape == AreaHitShape.Sphere, hit = enemiesDamaged > 0; Vector3 centre = round ? transform.position : origin + forward * (range * .5f);
            var target = hit && (strong || round) ? NearestLivingEnemy(centre, round ? step.sphereRadius + .5f : range * .75f, 0f) : null;
            // Everyone died: the star of a spin has no place of its own, the punch still has its reach.
            _scales.Fists.Impact(strong, hit && (target || !round), target ? target.transform.position : origin + forward * (range * .8f));
            return;
        }
        Vector3 contact = origin + forward * (range * .8f);
        if (enemiesDamaged > 0)
        {
            // A target that died from this blow is no longer listed; the far side of the box stands in for it.
            var struck = NearestLivingEnemy(origin + forward * (range * .5f), range * .75f, 0f);
            if (struck) contact = struck.transform.position;
        }
        _scales.Advance.Impact(range, width, strong, enemiesDamaged > 0, contact);
        if (strong && enemiesDamaged > 0 && snapshot.ChainAdvance) _scales.Advance.Link(contact);
    }

    // Called by RestoreCastState right after EndLoudCast, when the chain window is already decided.
    private void EndScaleCast()
    {
        if (!_scales || _snapshot == null) return;
        if (_snapshot.Slot == GauntletActionSlot.E) { _scales.Shock.EndCast(); return; }
        if (_snapshot.Slot == GauntletActionSlot.W) { _scales.Fists.End(_finisherApplied); return; }
        if (_snapshot.Slot != GauntletActionSlot.Q) return;
        float chain = !_finisherApplied ? 0f : _chainCharges > 0 ? Mathf.Max(0f, _chainUntil - Time.time) : LastLinkSeconds;
        _scales.Advance.End(_finisherApplied, chain, _snapshot.LightningTrail);
    }

    // Damage that will not happen any more is not announced any more.
    private void CancelScaleChildren()
    {
        if (!_scales) return;
        _scales.Trails.Stop(); _scales.Shock.CancelPending(); _scales.Asura.CancelPending();
    }

    private void ClearScales() { if (_scales) _scales.Clear(); }
}
