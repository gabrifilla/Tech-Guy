using System.Collections.Generic;
using UnityEngine;

public enum ChallengeRule { None, Timed, Untouched, SkillsOnly }

/// <summary>
/// Etapa 5e (14/11/2026): special rooms. After the draw (and after the serene room), with their own seed: one room
/// becomes the shop (a branch room when one is free, else a reforço fight), never before the player has fought
/// <see cref="MinEncountersBeforeShop"/> rooms on every path to it (playtest: early on there is nothing to spend);
/// in 60% of runs a reforço fight off the shop's fork becomes a challenge room. Transformation rooms, elites and the serene room are never
/// converted, so the draw and its tested rooms stay as they were.
/// Numbers are provisional.
/// </summary>
public static class SpecialRoomPlan
{
    public const ulong Stream = 0x5BEC_1A10_0000_0007UL;
    public const double ChallengeChance = .6;
    // Playtest 22/12/2026: the limits follow the size of the fight (enemies at its start; later summons do not count).
    public const int ChallengeBaseEnemies = 4;
    public const float TimedBaseSeconds = 35f, TimedSecondsPerExtraEnemy = 3f;
    public const int UntouchedBaseHits = 3, UntouchedEnemiesPerExtraHit = 2, UntouchedHitsCap = 6;
    /// <summary>After a counted hit, further hits inside this window (scaled time) are the same burst.</summary>
    public const float UntouchedBurstSeconds = 1f;
    public const int ShopHealCost = 15, ShopRerollCost = 20, ShopGiftCost = 60;
    public const float ShopHealFraction = .3f;
    /// <summary>Chance that the shop has an Easter Egg in stock (one, expensive). Playtest 14/11: the card was not worth it.</summary>
    public const double ShopGiftChance = .4;
    public const int MinEncountersBeforeShop = 3;

    public readonly struct Result
    {
        public readonly int ShopNode, ChallengeNode; public readonly ChallengeRule Rule; public readonly bool ShopHasGift;
        public Result(int shop, int challenge, ChallengeRule rule, bool gift = false)
        { ShopNode = shop; ChallengeNode = challenge; Rule = rule; ShopHasGift = gift; }
    }

    /// <summary>Pure choice (testable). <paramref name="taken"/> are rooms already converted (the serene room).</summary>
    public static Result Plan(ManualRouteSnapshot route, ICollection<int> taken)
    {
        if (route == null) return new Result(-1, -1, ChallengeRule.None, false);
        var rng = new SeededRng(SeedDerivation.SplitMix64((route.RewardSeed ?? 0UL) ^ Stream));
        // Shop: a branch room (like the serene room) when one is free, otherwise any reforço fight.
        var branch = new List<int>();
        foreach (int id in SereneRoomPlan.Candidates(route))
            if (taken == null || !taken.Contains(id) && !SharesBranch(route, id, taken)) branch.Add(id); // a branch keeps at least one fight
        var reforco = new List<int>();
        foreach (var node in route.Nodes)
            if (node.Kind == ManualNodeKind.Combat && node.TotalAcquisitions > 0 && node.RewardAt(0) == RunRewardKind.Technique &&
                (taken == null || !taken.Contains(node.Id))) reforco.Add(node.Id);
        int shop = -1, challenge = -1;
        var lateBranch = branch.FindAll(id => EncountersBefore(route, id, taken) >= MinEncountersBeforeShop);
        var lateReforco = reforco.FindAll(id => EncountersBefore(route, id, taken) >= MinEncountersBeforeShop);
        // Off the trunk when possible: a shop every path crosses takes a fight away from all of them.
        var optional = lateReforco.FindAll(id => { foreach (var path in route.Paths) if (System.Array.IndexOf(path, id) < 0) return true; return false; });
        var shopPool = lateBranch.Count > 0 ? lateBranch : optional.Count > 0 ? optional : lateReforco;
        if (shopPool.Count > 0) shop = shopPool[rng.NextInt(0, shopPool.Count)];
        // Challenge: any other reforço fight, never on the shop's fork (the other side stays an ordinary choice).
        reforco.Remove(shop);
        if (shop >= 0) reforco.RemoveAll(id => SameFork(route, id, shop));
        var rule = ChallengeRule.None;
        if (reforco.Count > 0 && rng.Roll(ChallengeChance))
        {
            challenge = reforco[rng.NextInt(0, reforco.Count)];
            rule = (ChallengeRule)rng.NextInt(1, 4);
        }
        bool gift = shop >= 0 && rng.Roll(ShopGiftChance);
        return new Result(shop, challenge, rule, gift);
    }

    /// <summary>The fewest fights a player can have won before reaching <paramref name="id"/> (over every path to it).</summary>
    /// <param name="without">Rooms counted as if they had no fight.</param>
    public static int EncountersBefore(ManualRouteSnapshot route, int id, ICollection<int> without = null)
    {
        int fewest = int.MaxValue;
        foreach (var path in route.Paths)
        {
            int count = 0; bool found = false;
            foreach (int node in path)
            {
                if (node == id) { found = true; break; }
                var n = route.Node(node);
                if (n != null && n.IsEncounter && n.Kind != ManualNodeKind.Boss && (without == null || !without.Contains(node))) count++;
            }
            if (found) fewest = System.Math.Min(fewest, count);
        }
        return fewest == int.MaxValue ? 0 : fewest;
    }

    private static bool SharesBranch(ManualRouteSnapshot route, int id, ICollection<int> taken)
    {
        foreach (var group in route.Groups) foreach (var side in new[] { group.FirstBranch, group.SecondBranch })
            if (Contains(side, id)) foreach (int other in taken) if (other != id && Contains(side, other)) return true;
        return false;
    }

    private static bool SameFork(ManualRouteSnapshot route, int a, int b)
    {
        foreach (var group in route.Groups)
        {
            bool inA = Contains(group.FirstBranch, a) || Contains(group.SecondBranch, a);
            bool inB = Contains(group.FirstBranch, b) || Contains(group.SecondBranch, b);
            if (inA && inB) return true;
        }
        return false;
    }

    private static bool Contains(IReadOnlyList<int> list, int id) { if (list == null) return false; foreach (int x in list) if (x == id) return true; return false; }

    /// <summary>TEMPO: seconds to win a fight that starts with <paramref name="enemies"/> enemies.</summary>
    public static float TimedSeconds(int enemies) => TimedBaseSeconds + TimedSecondsPerExtraEnemy * ExtraEnemies(enemies);

    /// <summary>INTOCADO: hits allowed in a fight that starts with <paramref name="enemies"/> enemies.</summary>
    public static int UntouchedMaxHits(int enemies) => Mathf.Min(UntouchedHitsCap,
        UntouchedBaseHits + (ExtraEnemies(enemies) + UntouchedEnemiesPerExtraHit - 1) / UntouchedEnemiesPerExtraHit);

    /// <summary>INTOCADO: true while hits still belong to the burst of the last counted hit.</summary>
    public static bool InHitBurst(float lastCountedHit, float now) => now - lastCountedHit < UntouchedBurstSeconds;

    private static int ExtraEnemies(int enemies) => Mathf.Max(0, enemies - ChallengeBaseEnemies);

    public static string RuleText(ChallengeRule rule, int enemies)
    {
        switch (rule)
        {
            case ChallengeRule.Timed: return "Vença em " + Mathf.RoundToInt(TimedSeconds(enemies)) + " s";
            case ChallengeRule.Untouched: return "Tome no máximo " + UntouchedMaxHits(enemies) + " golpes";
            case ChallengeRule.SkillsOnly: return "Só dano de skills (sem socos básicos)";
            default: return "";
        }
    }

    public static string RuleShort(ChallengeRule rule) =>
        rule == ChallengeRule.Timed ? "TEMPO" : rule == ChallengeRule.Untouched ? "INTOCADO" : rule == ChallengeRule.SkillsOnly ? "SÓ SKILLS" : "";
}
