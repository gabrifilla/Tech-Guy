using UnityEngine;

public sealed partial class ProtocolRuntime
{
    /// <summary>
    /// Etapa 5b: the ice of a Manopla fusion. Freezes a common enemy for <paramref name="duration"/> seconds through the
    /// same element status the Frost protocol uses (movement lease, application cap, cleanup at the end of the
    /// encounter); Heavy/Elite/Boss keep the Frost slow caps. Needs no Frost rank. Returns true when applied.
    /// </summary>
    internal bool ApplyFusionChill(Actor target, float duration)
    {
        if (!IsOpen || Budget == null || !target || target.IsDead || !target.isActiveAndEnabled || target == _player ||
            !ReactionNumeric.IsFinite(duration) || duration <= 0f) return false;
        if (_boons && _boons.ProtocolSession?.IsEncounterClosing == true) return false;
        var limits = _inventory.Catalog.Limits;
        var value = FindApplication(target);
        if (value == null || value.ChillRemaining <= 0)
        {
            if (_chillCount >= limits.ApplicationsPerType) { Budget.DropApplication(); return false; }
        }
        value = value ?? CreateApplication(target);
        if (value == null) return false;
        if (value.ChillRemaining <= 0) _chillCount++;
        float slow = 1f;
        if (target.TryGetComponent(out CombatReactionController reaction))
        {
            if (reaction.Rank == EnemyRank.Boss || reaction.Category == ReactionCategory.Boss) slow = Mathf.Min(slow, limits.BossMaxSlow);
            else if (reaction.Rank != EnemyRank.Normal || reaction.Category == ReactionCategory.Elite) slow = Mathf.Min(slow, limits.EliteMaxSlow);
            else if (reaction.Category == ReactionCategory.MediumMob) slow = Mathf.Min(slow, limits.HeavyMaxSlow);
        }
        value.SlowFraction = Mathf.Max(value.SlowFraction, slow);
        value.ChillRemaining = Mathf.Max(value.ChillRemaining, duration); value.Revision++;
        value.View.RefreshMovement(); if (value.View.IsFrozen) _boons?.Hooks?.RaiseFreeze(target);
        return true;
    }
}
