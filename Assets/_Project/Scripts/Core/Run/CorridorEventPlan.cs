using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum CorridorEventKind { None, DataCache, DanteMemory, CorruptBargain, RepairPoint }

/// <summary>
/// Etapa 5c (14/11/2026): something to find on the walk between rooms. Pure and seeded: the same route always puts the
/// same events in the same corridors. About 60% of corridors get one; never the same kind twice in a row (by connection
/// order); one or two Dante memories and at most one repair point per run. Numbers are provisional.
/// </summary>
public static class CorridorEventPlan
{
    public const ulong Stream = 0xC0_77_1D_0E_00_00_00_06UL;
    public const double EventChance = .6;
    public const int MaxMemories = 2, MaxRepairs = 1;
    public const int CacheFragmentsMin = 3, CacheFragmentsMax = 6;
    public const int BargainFragmentsMin = 10, BargainFragmentsMax = 15;
    public const float BargainHealthCost = .15f, RepairFraction = .1f;
    private static readonly (CorridorEventKind kind, int weight)[] Weights =
        { (CorridorEventKind.DataCache, 45), (CorridorEventKind.CorruptBargain, 20), (CorridorEventKind.DanteMemory, 20), (CorridorEventKind.RepairPoint, 15) };

    public static Dictionary<int, CorridorEventKind> Plan(ManualRouteSnapshot route)
    {
        var result = new Dictionary<int, CorridorEventKind>();
        if (route == null) return result;
        var rng = new SeededRng(SeedDerivation.SplitMix64((route.RewardSeed ?? 0UL) ^ Stream));
        var previous = CorridorEventKind.None;
        int memories = 0, repairs = 0;
        foreach (var edge in route.Connections.OrderBy(e => e.Id))
        {
            if (!rng.Roll(EventChance)) { previous = CorridorEventKind.None; continue; }
            var options = Weights.Where(w => w.kind != previous &&
                (w.kind != CorridorEventKind.DanteMemory || memories < MaxMemories) &&
                (w.kind != CorridorEventKind.RepairPoint || repairs < MaxRepairs)).ToList();
            int roll = rng.NextInt(0, options.Sum(o => o.weight));
            var kind = options[options.Count - 1].kind;
            foreach (var option in options) { if (roll < option.weight) { kind = option.kind; break; } roll -= option.weight; }
            if (kind == CorridorEventKind.DanteMemory) memories++;
            if (kind == CorridorEventKind.RepairPoint) repairs++;
            result[edge.Id] = kind; previous = kind;
        }
        // Every run that has events tells at least one memory: the first cache becomes one.
        if (memories == 0)
        {
            int first = result.Where(p => p.Value == CorridorEventKind.DataCache).Select(p => p.Key).DefaultIfEmpty(-1).Min();
            if (first >= 0) result[first] = CorridorEventKind.DanteMemory;
        }
        return result;
    }

    /// <summary>Where the event stands: the middle of the corridor's longest straight segment.</summary>
    public static Vector3 Anchor(Vector3[] points)
    {
        if (points == null || points.Length == 0) return Vector3.zero;
        if (points.Length == 1) return points[0];
        int best = 0; float length = -1f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            float segment = (points[i + 1] - points[i]).sqrMagnitude;
            if (segment > length) { length = segment; best = i; }
        }
        return (points[best] + points[best + 1]) * .5f;
    }
}

/// <summary>Short memories of Dante's life before he woke up inside his game, with Ico's reply. First draft for review.</summary>
public static class DanteMemories
{
    public static readonly (string memory, string ico)[] Lines =
    {
        ("build_0112: a primeira vez que o personagem andou. Eu gritei sozinho no apartamento.", "Fofo. Agora anda mais rápido, que tem gente vindo."),
        ("Um post-it amarelo: \"cortar o Nexus? sem tempo\". Eu não cortei. Fiquei até as cinco.", "Ainda bem. Eu moro lá agora."),
        ("Mensagem não lida, 22:14: \"Você comeu hoje?\"", "…Responde quando a gente sair daqui. Promete."),
        ("Commit: \"fix final FINAL agora vai\". Não foi.", "Isso explica muita coisa sobre este chão."),
        ("O primeiro chefe, rabiscado num guardanapo. Três olhos e nenhum ataque pronto.", "Vamos torcer pra ele continuar sem ataque."),
        ("Reunião de sexta: \"a demo precisa impressionar\". Eu disse que dava. Não dava.", "Você mente mal. Gostei."),
    };

    /// <summary>The order this run tells its memories in (seeded, no repeats).</summary>
    public static List<int> Order(ulong seed)
    {
        var rng = new SeededRng(SeedDerivation.SplitMix64(seed ^ CorridorEventPlan.Stream ^ 0x4D454D4FUL));
        var order = Enumerable.Range(0, Lines.Length).ToList();
        for (int i = order.Count - 1; i > 0; i--) { int j = rng.NextInt(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        return order;
    }
}
