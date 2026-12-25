using UnityEngine;

/// <summary>One area that Q, E, R or the Asura has just resolved, whether or not it hit an enemy.</summary>
public readonly struct GauntletSkillStrike
{
    /// <summary>Internal slot: Q = Avanço (key Q), W = Punhos (key E), E = Choque (key R), R = Asura (right button).</summary>
    public readonly GauntletActionSlot Slot;
    public readonly bool Asura;
    public readonly GauntletStrikeArea Area;
    public GauntletSkillStrike(GauntletActionSlot slot, bool asura, GauntletStrikeArea area)
    { Slot = slot; Asura = asura; Area = area; }
}

public sealed partial class BreakerGauntletCombat
{
    /// <summary>
    /// For things in the room that are not enemies. Raised once per direct impact, after its damage and its own events.
    /// Never raised by the basic punch, nor by echoes, pulses and other boon children. A listener that throws is logged.
    /// </summary>
    public event System.Action<GauntletSkillStrike> SkillStruck;

    private void ReportSkillStrike(GauntletExecutionSnapshot snapshot, in GauntletStrikeArea area)
        => SignalSender.Send(SkillStruck, new GauntletSkillStrike(snapshot.Slot, snapshot.Asura, area));

    // The Asura locks targets instead of querying an area: what it reaches is the floor circle of its lock range.
    private GauntletStrikeArea AsuraArea(AsuraVolleySettings settings)
    {
        Vector3 forward = transform.forward; forward.y = 0f; forward.Normalize();
        return GauntletStrikeArea.Circle(transform.position, forward, 0f, settings.range);
    }
}
