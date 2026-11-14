using UnityEngine;

/// <summary>
/// Prólogo: nobody gets stuck dying in the story opening. Incoming HP damage is clamped so the player never drops
/// below <see cref="Floor"/> of max health; the hit still lands (feedback, posture, the Ico joke). Only lives in the
/// prologue scene and is removed with it.
/// </summary>
public sealed class PrologueSurvivalGuard : MonoBehaviour, IIncomingDamageFilter
{
    public const float Floor = .3f;
    private Actor _actor;

    private void Awake() => _actor = GetComponent<Actor>();

    public float FilterIncomingDamage(float amount) =>
        _actor ? Clamp(amount, _actor.health, _actor.maxHealth) : amount;

    /// <summary>Pure rule, testable without a scene.</summary>
    public static float Clamp(float amount, float health, float maxHealth)
    {
        if (!(amount > 0f) || float.IsInfinity(amount)) return amount > 0f ? Mathf.Max(0f, health - maxHealth * Floor) : 0f;
        float allowed = Mathf.Max(0f, health - maxHealth * Floor);
        return Mathf.Min(amount, allowed);
    }
}
