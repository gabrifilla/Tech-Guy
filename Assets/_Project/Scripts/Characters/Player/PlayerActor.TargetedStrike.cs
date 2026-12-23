using System.Collections.Generic;
using UnityEngine;

/// <summary>One enemy of a strike that picks its victims instead of sweeping an area.</summary>
internal readonly struct TargetedStrike
{
    public readonly Actor Target;
    public readonly float Multiplier, StanceDamage;
    public readonly Vector3 Direction, Point;
    public TargetedStrike(Actor target, float multiplier, float stanceDamage, Vector3 direction, Vector3 point)
    { Target = target; Multiplier = multiplier; StanceDamage = stanceDamage; Direction = direction; Point = point; }
}

public partial class PlayerActor
{
    /// <summary>
    /// Resolves one simultaneous Gauntlet impact on a chosen list: each enemy takes one hit, one critical roll and its
    /// own direction, through the same transaction as an area hit. One momentum batch and one passive notification.
    /// </summary>
    internal int ApplyTargetedStrikes(IReadOnlyList<TargetedStrike> strikes, AreaHitStep step, WeaponScript source, bool pierceFilter,
        GauntletImpactContext context, GauntletEnergyPolicy policy, int impactIndex)
    {
        if (strikes == null || strikes.Count == 0 || step == null || context == null || policy == null) return 0;
        using (BeginImpactFeedback())
        {
            TryGetComponent(out MomentumStacks momentum);
            int momentumRank = context.Snapshot?.Rank(WeaponBoon.MomentumStrike) ?? 0;
            float momentumScale = momentum && momentum.isActiveAndEnabled ? momentum.BatchMultiplier(momentumRank) : 1f;
            long momentumVersion = momentum ? momentum.ResetVersion : 0;
            int confirmedDirectHp = 0;
            // Every hit is priced before the first one lands: the punch is a single instant.
            var batches = new AttackDamageBatch[strikes.Count];
            for (int i = 0; i < batches.Length; i++)
                batches[i] = Stats.CaptureAttackDamage(source ? source.attackDamage : 0f, strikes[i].Multiplier, step.bonusDamage,
                    momentum ? momentum.Modifier : null, momentumScale);
            var damagedActors = new List<Actor>();
            for (int i = 0; i < batches.Length; i++)
            {
                if (!policy.IsLive(context)) break;
                Actor target = strikes[i].Target;
                if (!target || target == this || target.IsDead) continue;
                var reaction = new HitReactionRequest(this, strikes[i].Point, strikes[i].Direction, step.reactionType, step.hitStrength,
                    strikes[i].StanceDamage, step.breakEffect, step.pushDistance, step.stunDuration, step.knockUpHeight, step.knockbackDistance);
                target.NextDamagePiercesFilter = pierceFilter;
                try
                {
                    if (ResolveGauntletTarget(target, batches[i], reaction, strikes[i].Point, strikes[i].Direction, context, policy,
                        impactIndex, momentum, ref momentumVersion, ref confirmedDirectHp)) damagedActors.Add(target);
                }
                finally { if (target) target.NextDamagePiercesFilter = false; }
            }
            if (momentum && momentumRank > 0 && policy.IsLive(context)) momentum.ConfirmBatch(confirmedDirectHp, momentumVersion);
            if (!abilityHolder) TryGetComponent(out abilityHolder);
            if (damagedActors.Count > 0 && abilityHolder) abilityHolder.NotifyAttackHits(this, damagedActors);
            return damagedActors.Count;
        }
    }
}
