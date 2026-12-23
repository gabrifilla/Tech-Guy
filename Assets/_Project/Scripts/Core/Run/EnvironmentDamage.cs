/// <summary>A hazard of the room that the run switches on only while its fight lasts.</summary>
public interface IRoomHazard
{
    bool Powered { get; }
    void SetPowered(bool powered);
}

/// <summary>
/// Damage dealt by the scenery. It travels with its own provenance, so statistics never credit it to the player and a
/// challenge can tell it from an enemy's hit.
/// </summary>
public static class EnvironmentDamage
{
    public static readonly RunDamageSource Source = new RunDamageSource("", "Environment", "Hazard", "environment",
        producer: "Environment", attribution: "environment");

    public static void Deal(Actor actor, float amount)
    {
        using (actor.CaptureNextDamage(null, null, Source)) actor.TakeDamage(amount);
    }

    /// <summary>Only meaningful inside <see cref="Actor.DamageReceived"/>: was this damage dealt by the scenery?</summary>
    public static bool IsBeingReported(Actor actor) =>
        actor && actor.PublishedDamageTransaction.HasValue && ReferenceEquals(actor.PublishedDamageTransaction.Value.Source, Source);
}
