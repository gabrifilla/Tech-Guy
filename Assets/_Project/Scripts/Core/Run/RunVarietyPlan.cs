using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Which enemy pack each combat room gets this run (21/12/2026: they used to follow the room id, so every run had the
/// same fights in the same order). Pure and seeded with its own stream: the 09/09B draw and geometry are untouched.
/// Rules: no pack repeats on a path; the opening room only draws readable packs; Campo Minado waits for the first fork.
/// </summary>
public static class RoomPackPlan
{
    public const ulong Stream = 0x5041_434B_0000_0008UL;
    public const string Fornalha = "Fornalha", Anzol = "Anzol", Mira = "Mira", Colmeia = "Colmeia",
        Fortaleza = "Fortaleza", Matilha = "Matilha", Enfermaria = "Enfermaria", CampoMinado = "Campo Minado";

    private static readonly Dictionary<string, (ArchetypeId id, int count)[]> Rosters = new Dictionary<string, (ArchetypeId, int)[]>
    {
        // Etapa 3 (11/11/2026): Volátil (Fragile) in the Fornalha; Guarda (Mirror) and Shooter · Leque/Rajada in the Mira.
        { Fornalha, new[] { (ArchetypeId.Heavy, 1), (ArchetypeId.Swarm, 7), (ArchetypeId.Fragile, 2), (ArchetypeId.HazardCaster, 1) } },
        // Etapa 2 (11/11/2026): the Hooker drags the player into the Rush and the bomb.
        { Anzol, new[] { (ArchetypeId.Charger, 1), (ArchetypeId.Hooker, 1), (ArchetypeId.Bomber, 1), (ArchetypeId.Rush, 4) } },
        { Mira, new[] { (ArchetypeId.Grunt, 2), (ArchetypeId.Mirror, 1), (ArchetypeId.Shooter, 3) } },
        { Colmeia, new[] { (ArchetypeId.Spawner, 1), (ArchetypeId.Grunt, 2), (ArchetypeId.Sniper, 1) } },
        { Fortaleza, new[] { (ArchetypeId.ShieldSupport, 1), (ArchetypeId.Heavy, 1), (ArchetypeId.Grunt, 2), (ArchetypeId.Shooter, 2) } },
        { Matilha, new[] { (ArchetypeId.Charger, 2), (ArchetypeId.Rush, 5) } },
        { Enfermaria, new[] { (ArchetypeId.Healer, 1), (ArchetypeId.Mirror, 2), (ArchetypeId.Grunt, 3) } },
        { CampoMinado, new[] { (ArchetypeId.HazardCaster, 1), (ArchetypeId.Bomber, 1), (ArchetypeId.Fragile, 4), (ArchetypeId.Grunt, 2) } },
    };

    public static readonly IReadOnlyList<string> Names =
        new[] { Fornalha, Anzol, Mira, Colmeia, Fortaleza, Matilha, Enfermaria, CampoMinado };
    public static readonly IReadOnlyList<string> Opening = new[] { Fornalha, Mira, Matilha };

    public static IReadOnlyList<(ArchetypeId id, int count)> Roster(string pack) => Rosters[pack];

    /// <summary>Pack per combat room, decided for the whole route before any room is entered.</summary>
    public static Dictionary<int, string> Assign(ManualRouteSnapshot route)
    {
        var result = new Dictionary<int, string>();
        if (route == null) return result;
        var rng = new SeededRng(SeedDerivation.SplitMix64((route.RewardSeed ?? 0UL) ^ Stream));
        var depths = RouteDepths.Of(route);
        int firstForkEnd = route.Groups.Count == 0 ? -1 : route.Groups.OrderBy(g => depths[g.DecisionNode]).Take(1)
            .SelectMany(g => g.FirstBranch.Concat(g.SecondBranch)).Max(id => depths[id]);
        var deck = new List<string>();
        foreach (var node in route.Nodes.Where(n => n.Kind == ManualNodeKind.Combat).OrderBy(n => depths[n.Id]).ThenBy(n => n.Id))
        {
            bool opening = result.Count == 0;
            // A long map refills the deck: even then, no path meets the same pack twice.
            var met = new HashSet<string>(route.Paths.Where(p => p.Contains(node.Id)).SelectMany(p => p).Where(result.ContainsKey).Select(id => result[id]));
            bool Allowed(string pack) => opening ? Opening.Contains(pack) : !met.Contains(pack) && (pack != CampoMinado || depths[node.Id] > firstForkEnd);
            int index = deck.FindIndex(Allowed);
            if (index < 0) { deck.AddRange(Shuffled(rng)); index = deck.FindIndex(Allowed); } // only routes longer than the deck refill
            if (index < 0) return AssignLong(route, depths, firstForkEnd, rng); // both branches together used every pack
            result.Add(node.Id, deck[index]);
            deck.RemoveAt(index);
        }
        return result;
    }

    /// <summary>
    /// A map with more fights than packs: alternatives of a fork share packs so that no path repeats one. Backtracks over the
    /// rooms, always trying the packs least used so far first.
    /// </summary>
    private static Dictionary<int, string> AssignLong(ManualRouteSnapshot route, IReadOnlyDictionary<int, int> depths, int firstForkEnd, SeededRng rng)
    {
        var nodes = route.Nodes.Where(n => n.Kind == ManualNodeKind.Combat).OrderBy(n => depths[n.Id]).ThenBy(n => n.Id).ToList();
        var orders = nodes.Select(_ => Shuffled(rng)).ToList(); var result = new Dictionary<int, string>();
        if (!Place(0)) throw new InvalidOperationException("No enemy packs fit this route without repeating one on a path.");
        return result;

        bool Place(int index)
        {
            if (index == nodes.Count) return true;
            int id = nodes[index].Id;
            var met = new HashSet<string>(route.Paths.Where(p => p.Contains(id)).SelectMany(p => p).Where(result.ContainsKey).Select(other => result[other]));
            foreach (string pack in orders[index].OrderBy(p => result.Values.Count(used => used == p)).ToList())
            {
                if (met.Contains(pack) || (index == 0 ? !Opening.Contains(pack) : pack == CampoMinado && depths[id] <= firstForkEnd)) continue;
                result.Add(id, pack); if (Place(index + 1)) return true;
                result.Remove(id);
            }
            return false;
        }
    }

    private static List<string> Shuffled(SeededRng rng)
    {
        var deck = new List<string>(Names);
        for (int i = deck.Count - 1; i > 0; i--)
        { int j = rng.NextInt(0, i + 1); (deck[i], deck[j]) = (deck[j], deck[i]); }
        return deck;
    }
}

/// <summary>
/// Where the run's second guaranteed transformation is (21/12/2026: it was always the middle room). The opening room and
/// the elite keep theirs. The room is drawn among the ordinary fights every path crosses, so the total never changes.
/// </summary>
public static class RewardVarietyPlan
{
    public const ulong Stream = 0x5245_5741_0000_0009UL;

    /// <summary>Rooms that may hold it: ordinary fights on every path, except the opening one. Ordered by depth.</summary>
    public static List<int> Candidates(ManualRouteSnapshot route)
    {
        var depths = RouteDepths.Of(route);
        return route.Nodes.Where(n => n.Kind == ManualNodeKind.Combat && n.TotalAcquisitions == 1 && route.Paths.All(path => path.Contains(n.Id)))
            .OrderBy(n => depths[n.Id]).ThenBy(n => n.Id).Select(n => n.Id).Skip(1).ToList();
    }

    /// <summary>Moves the transformation in this run's copy and returns its room, or -1 when the route has none to move.</summary>
    public static int Apply(ManualRouteSnapshot route)
    {
        if (route == null || route.TitanicConductorPlaytest) return -1; // the playtest aid sets its own rewards
        var candidates = Candidates(route);
        var current = candidates.Where(id => route.Node(id).RewardAt(0) == RunRewardKind.Mutation).ToList();
        if (current.Count != 1) return -1;
        var rng = new SeededRng(SeedDerivation.SplitMix64((route.RewardSeed ?? 0UL) ^ Stream));
        int chosen = candidates[rng.NextInt(0, candidates.Count)];
        route.Node(current[0]).ConfigureSingleReward(RunRewardKind.Technique);
        route.Node(chosen).ConfigureSingleReward(RunRewardKind.Mutation);
        return chosen;
    }
}

internal static class RouteDepths
{
    /// <summary>Longest distance from the start to each room.</summary>
    public static Dictionary<int, int> Of(ManualRouteSnapshot route)
    {
        var result = new Dictionary<int, int>();
        foreach (var path in route.Paths)
            for (int i = 0; i < path.Length; i++)
                if (!result.TryGetValue(path[i], out int depth) || i > depth) result[path[i]] = i;
        return result;
    }
}
