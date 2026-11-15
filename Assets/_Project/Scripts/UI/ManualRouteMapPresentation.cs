using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Read-only route projection. It never opens a gate or changes the session.</summary>
public sealed class ManualRouteMapLayout
{
    private readonly Dictionary<int, Vector2> _points = new Dictionary<int, Vector2>();
    private readonly List<int> _ordered = new List<int>();
    public IReadOnlyList<int> OrderedNodes => _ordered;
    public Vector2 Point(int nodeId) => _points[nodeId];

    public ManualRouteMapLayout(ManualRouteSnapshot route)
    {
        if (route == null) throw new ArgumentNullException(nameof(route));
        var ranks = route.Nodes.ToDictionary(n => n.Id, _ => 0);
        // Snapshot validation guarantees a DAG. Longest-path ranks keep every edge moving forward,
        // including reconnection after a branch with an extra encounter.
        for (int pass = 0; pass < route.Nodes.Count; pass++)
        {
            bool changed = false;
            foreach (var edge in route.Connections)
            {
                int rank = ranks[edge.From] + 1;
                if (ranks[edge.To] >= rank) continue;
                ranks[edge.To] = rank;
                changed = true;
            }
            if (!changed) break;
        }
        var lanes = route.Nodes.ToDictionary(n => n.Id, _ => 0f);
        foreach (var group in route.Groups)
        {
            foreach (int id in group.FirstBranch) lanes[id] = -1f;
            foreach (int id in group.SecondBranch) lanes[id] = 1f;
        }
        int maximum = Mathf.Max(1, ranks.Values.Max());
        foreach (var layer in route.Nodes.GroupBy(n => ranks[n.Id]))
        {
            var siblings = layer.OrderBy(n => lanes[n.Id]).ThenBy(n => n.Id).ToList();
            for (int i = 0; i < siblings.Count; i++)
            {
                var node = siblings[i];
                // Unclassified parallel nodes still receive separate positions.
                float lane = siblings.Count > 1 ? (i - (siblings.Count - 1) * .5f) * 2f : lanes[node.Id];
                _points.Add(node.Id, new Vector2((float)ranks[node.Id] / maximum, .5f + lane * .24f));
            }
        }
        _ordered.AddRange(route.Nodes.OrderBy(n => ranks[n.Id]).ThenBy(n => _points[n.Id].y).ThenBy(n => n.Id).Select(n => n.Id));
    }
}

public static class ManualRouteMapPresentation
{
    public static bool CanSelectDestination(RunSessionState session, int nodeId)
    {
        if (session == null || session.IsClosed || session.Phase != RunPhase.RouteChoice ||
            session.NodeState(nodeId) != RunNodeState.Available ||
            nodeId == session.Route.BossNode && session.MutationAcquisitions == 0) return false;
        return session.Route.Connections.Any(e => e.From == session.CurrentNode && e.To == nodeId);
    }

    public static string RewardSummary(ManualNodeDefinition node)
    {
        if (node.IsSerene) return "Pesca";
        if (node.IsShop) return "Loja";
        if (node.Kind == ManualNodeKind.Repair) return "Recuperação";
        if (node.Kind == ManualNodeKind.Boss) return "Chefe / extração";
        if (node.Kind == ManualNodeKind.Start) return "Início da rota";
        if (node.RewardSteps != null && node.RewardSteps.Count > 0)
            return string.Join(" + ", node.RewardSteps.Select(s => Quantity(s.Quantity, s.Kind)));
        return Quantity(node.Acquisitions, node.Reward);
    }

    public static string RewardAbbreviation(ManualNodeDefinition node)
    {
        if (node.IsSerene) return "PESCA";
        if (node.IsShop) return "LOJA";
        if (node.Kind == ManualNodeKind.Repair) return "RECUP.";
        if (node.Kind == ManualNodeKind.Boss) return "CHEFE";
        if (node.Kind == ManualNodeKind.Start) return "INÍCIO";
        if (node.RewardSteps != null && node.RewardSteps.Count > 0)
            return string.Join(" + ", node.RewardSteps.Select(s => (s.Quantity > 1 ? s.Quantity + " " : "") + Abbreviation(s.Kind)));
        return (node.Acquisitions > 1 ? node.Acquisitions + " " : "") + Abbreviation(node.Reward);
    }

    public static string StateLabel(RunSessionState session, int id)
    {
        switch (session.NodeState(id))
        {
            case RunNodeState.Excluded: return "ROTA DESCARTADA";
            case RunNodeState.Committed: return "CAMINHO ESCOLHIDO";
            case RunNodeState.InProgress: return session.Route.Node(id).Kind == ManualNodeKind.Repair ? "REPARO PENDENTE" : "EM COMBATE";
            case RunNodeState.RewardPending: return "RECOMPENSA PENDENTE";
            case RunNodeState.Completed: return id == session.CurrentNode ? "VOCÊ ESTÁ AQUI" : "CONCLUÍDA";
            case RunNodeState.Available: return "PRÓXIMO DESTINO";
            default: return "MAIS ADIANTE";
        }
    }

    public static string BlockingReason(RunSessionState session, int id)
    {
        if (session.NodeState(id) == RunNodeState.Excluded) return "Você deixou este caminho para trás na escolha anterior.";
        if (session.NodeState(id) == RunNodeState.Completed) return "Sala concluída. Voltar aqui não dá outra recompensa.";
        if (session.NodeState(id) == RunNodeState.Committed) return "Passagem escolhida. Feche o mapa e caminhe até esta sala.";
        if (session.Phase == RunPhase.RewardPending) return "Escolha a recompensa pendente para seguir.";
        if (session.Phase == RunPhase.RepairPending) return "Use ou dispense a recuperação para seguir.";
        if (session.Phase == RunPhase.Encounter) return "Termine o combate para escolher a próxima sala.";
        if (session.IsClosed) return "A run foi encerrada.";
        if (id == session.Route.BossNode && session.MutationAcquisitions == 0)
            return "Pegue uma transformação nesta run antes de enfrentar o chefe.";
        if (!CanSelectDestination(session, id)) return "Ainda longe. Siga pelas conexões para chegar lá.";
        return "Confirme para abrir a passagem e depois caminhe até a sala.";
    }

    public static IReadOnlyList<int> ExcludedByChoice(ManualRouteSnapshot route, int nodeId)
    {
        foreach (var group in route.Groups)
        {
            if (group.FirstBranch[0] == nodeId) return group.SecondBranch;
            if (group.SecondBranch[0] == nodeId) return group.FirstBranch;
        }
        return Array.Empty<int>();
    }

    public static string OpportunityCost(ManualRouteSnapshot route, int id)
    {
        var excluded = ExcludedByChoice(route, id);
        return excluded.Count == 0 ? "Seguir por aqui não fecha nenhum outro caminho." :
            "Esta escolha fecha: " + string.Join(" → ", excluded.Select(n => route.Node(n).Label + " (" + RewardSummary(route.Node(n)) + ")")) + ".";
    }

    public static string EncounterSummary(ManualNodeDefinition node)
    {
        if (node.Kind == ManualNodeKind.Start) return "Planeje o caminho até o chefe.";
        if (node.IsSerene) return "Sem combate · descanso e pesca (até " + GiftEconomy.CastsPerVisit + " lançamentos).";
        if (node.Kind == ManualNodeKind.Repair) return "Sem combate · um uso · até " + (node.RepairFraction * 100f).ToString("0") + "% da vida máxima.";
        int elites = node.Spawns.Count(s => s.Rank == EnemyRank.Elite);
        return node.Kind == ManualNodeKind.Boss ? "Luta final. Vencer abre a extração." :
            node.Spawns.Count + (node.Spawns.Count == 1 ? " inimigo" : " inimigos") + (elites > 0 ? " · " + elites + " elite · mais perigoso" : " · combate normal") + ".";
    }

    public static string NextSteps(RunSessionState session, int id)
    {
        var next = session.Route.Connections.Where(e => e.From == id).Select(e => session.Route.Node(e.To));
        return string.Join("\n", next.Select(n => n.Label + " · " + RewardSummary(n) +
            (session.NodeState(n.Id) == RunNodeState.Excluded ? " (descartada)" : "")));
    }

    private static string Quantity(int count, RunRewardKind kind) => (count > 1 ? count + " " : "") + KindName(kind, count);
    /// <summary>Player-facing name of a reward kind (the enum stays the internal identity).</summary>
    public static string KindName(RunRewardKind kind, int count = 1) => kind == RunRewardKind.Technique ? (count > 1 ? "Reforços" : "Reforço") :
        kind == RunRewardKind.Protocol ? (count > 1 ? "Efeitos" : "Efeito") : kind == RunRewardKind.Mutation ? (count > 1 ? "Transformações" : "Transformação") : kind.ToString();
    private static string Abbreviation(RunRewardKind kind) => kind == RunRewardKind.Technique ? "TEC" :
        kind == RunRewardKind.Protocol ? "PRO" : kind == RunRewardKind.Mutation ? "MUT" : "—";
}
