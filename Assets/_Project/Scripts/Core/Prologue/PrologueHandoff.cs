using UnityEngine;

/// <summary>
/// Prólogo → Nexus: one transient intent ("Dante just arrived from the prologue") consumed by the Nexus to play the
/// arrival conversation (cena 6). Not persisted; reset on play-mode entry because domain reload is disabled.
/// </summary>
public static class PrologueHandoff
{
    private static bool _arrivalPending;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => _arrivalPending = false;
    public static void ExpectNexusArrival() => _arrivalPending = true;
    public static bool ConsumeNexusArrival() { bool pending = _arrivalPending; _arrivalPending = false; return pending; }
}
