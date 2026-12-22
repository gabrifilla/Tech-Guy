using UnityEngine;

/// <summary>
/// Protetor Bucal — "Guarda alta" (Etapa 5b, 14/11/2026): the first hit the player would take in each room of the run
/// is blocked (no HP damage). Uses the same incoming-damage filter as the Guarda's front block, so dash i-frames and
/// other immunities still come first. Re-arms when the run enters a new encounter; added and removed by
/// <see cref="ProgressionDirector"/> only while the artifact is equipped.
/// </summary>
[DisallowMultipleComponent]
public sealed class MouthguardHighGuard : MonoBehaviour, IIncomingDamageFilter
{
    private static readonly Color BlockColor = new Color(.45f, .9f, 1f);
    private RunSessionState _session;
    private int _armedNode = int.MinValue;
    public bool IsArmed { get; private set; }
    public int BlockedHits { get; private set; }

    public void Bind(RunSessionState session) { _session = session; _armedNode = int.MinValue; IsArmed = false; }

    /// <summary>Test and fallback entry: arms the guard for the current room.</summary>
    public void Arm() => IsArmed = true;

    private void Update()
    {
        if (_session == null || _session.Phase != RunPhase.Encounter || _session.CurrentNode == _armedNode) return;
        _armedNode = _session.CurrentNode;
        IsArmed = true;
    }

    public float FilterIncomingDamage(float amount)
    {
        if (!IsArmed || amount <= 0f || !isActiveAndEnabled) return amount;
        IsArmed = false; BlockedHits++;
        Vector3 at = transform.position;
        DamagePopup.ShowText(at + Vector3.up * 2f, "BLOQUEADO", BlockColor);
        GauntletImpactVfx.Spawn(at + Vector3.up * .1f, transform.forward, 2.4f, 2.4f, BlockColor, true, false, 1, true);
        return 0f;
    }
}
