using UnityEngine;

/// <summary>Finishers of the Avanço and the Sequência for their art. It observes the accepted cast and decides no damage.</summary>
public sealed partial class BreakerGauntletCombat
{
    private GauntletFinisherSignals _finisherSignals;
    public GauntletFinisherSignals Finisher => _finisherSignals ??= new GauntletFinisherSignals(
        () => _snapshot?.Finisher?.ChargeAt(_elapsed) ?? 0f, CurrentCharge);

    private GauntletFinisherCharge CurrentCharge()
    {
        var finisher = _snapshot?.Finisher;
        if (finisher == null || _activeSteps == null) return default;
        int last = _snapshot.LastDirectProducer;
        return new GauntletFinisherCharge(_snapshot.Slot, Motion(_activeAbility, last).Side(), finisher.chargeStart, finisher.Impact, StrikeArea(_activeSteps[last]));
    }

    private void TickFinisherCharge()
    {
        if (_snapshot?.Finisher != null && !_finisherApplied && _elapsed >= _snapshot.Finisher.chargeStart) Finisher.RaiseStarted();
    }

    // The Furacão spins and the Uppercut Catapulta has its own effect: neither ends in this fist.
    private static bool HasFinisher(GauntletExecutionSnapshot snapshot) => snapshot.Finisher != null ||
        snapshot.Slot == GauntletActionSlot.Q && snapshot.Mutation != GauntletMutation.EclipseUppercut;

    private GauntletStrikeArea StrikeArea(AreaHitStep step)
    {
        AreaOf(step, out float range, out float width);
        Vector3 forward = transform.forward; forward.y = 0f; forward.Normalize();
        Vector3 origin = transform.TransformPoint(step.localOffset); origin.y = transform.position.y;
        return step.hitShape == AreaHitShape.Sphere
            ? GauntletStrikeArea.Circle(origin, forward, range, step.sphereRadius) : GauntletStrikeArea.Box(origin, forward, range, width);
    }
}
