using UnityEngine;

/// <summary>Scene-free decisions of the blackout rule: who shows, who is seen, how long a flash stuns.</summary>
public static class NoirEnemyRules
{
    public static bool IsRevealed(bool ruleActive, bool lit, float distanceToPlayer, float secondsSinceCombat, NoirEnemyTuning tuning) =>
        !ruleActive || lit || distanceToPlayer < tuning.RevealDistance || secondsSinceCombat < tuning.RevealAfterCombatSeconds;

    /// <summary>True for the direct shooters that depend on seeing Dante.</summary>
    public static bool NeedsSight(ArchetypeId? archetype) =>
        archetype == ArchetypeId.Shooter || archetype == ArchetypeId.SpreadShooter;

    public static bool SeesPlayer(bool ruleActive, bool playerLit, float distanceToPlayer, NoirEnemyTuning tuning) =>
        !ruleActive || playerLit || distanceToPlayer < tuning.ShooterSeeDistance;

    /// <summary>Stun of a lamp flash. 0 = immune (bosses have their own rule).</summary>
    public static float FlashStunSeconds(EnemyRank rank, ReactionCategory category, float stunResistance, NoirEnemyTuning tuning)
    {
        if (rank == EnemyRank.Boss || category == ReactionCategory.Boss) return 0f;
        if (BreakEffectResistance.IsFullyImmune(stunResistance)) return 0f;
        return IsElite(rank, category) ? tuning.EliteStunSeconds : tuning.CommonStunSeconds;
    }

    public static bool IsElite(EnemyRank rank, ReactionCategory category) =>
        rank == EnemyRank.Elite || rank == EnemyRank.Legendary || category == ReactionCategory.Elite;

    /// <summary>Flat offset to the side of Dante nearest to the enemy.</summary>
    public static Vector3 FlankOffset(Vector3 player, Vector3 playerRight, Vector3 enemy, float distance)
    {
        playerRight.y = 0f;
        if (distance <= 0f || playerRight.sqrMagnitude < 1e-6f) return Vector3.zero;
        playerRight.Normalize();
        return playerRight * (Vector3.Dot(enemy - player, playerRight) < 0f ? -distance : distance);
    }

    public static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
