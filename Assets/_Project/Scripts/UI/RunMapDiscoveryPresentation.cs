using System.Linq;

/// <summary>
/// Read-only map discovery. Rewards remain announced; destination availability never reveals an unvisited encounter.
/// Secret rooms from the legacy graph are omitted until its discovery authority reveals them.
/// </summary>
public static class RunMapDiscoveryPresentation
{
    private const string Unknown = "?";

    public static bool IsDiscovered(RunSessionState session, int nodeId)
    {
        if (session == null || session.Route.Node(nodeId) == null) return false;
        if (nodeId == session.Route.StartNode) return true;
        switch (session.NodeState(nodeId))
        {
            case RunNodeState.InProgress:
            case RunNodeState.RewardPending:
            case RunNodeState.Completed: return true;
            default: return false;
        }
    }

    public static string NodeLabel(RunSessionState session, int nodeId) =>
        IsDiscovered(session, nodeId) ? session.Route.Node(nodeId).Label : Unknown;

    public static string Title(RunSessionState session, int nodeId) =>
        IsDiscovered(session, nodeId) ? session.Route.Node(nodeId).Label : "SALA NÃO EXPLORADA";

    public static string RewardSummary(RunSessionState session, int nodeId)
    {
        var node = session?.Route.Node(nodeId);
        if (node == null) return Unknown;
        if (node.IsSerene) return "Sala serena · pesca e um pouco de descanso";
        if (node.IsShop) return "Loja · gaste os Fragmentos desta run";
        if (node.Kind == ManualNodeKind.Repair)
            return "Recuperação · até " + (node.RepairFraction * 100f).ToString("0") + "% da vida máxima";
        if (node.Kind == ManualNodeKind.Boss) return "Chefe do universo";
        return ManualRouteMapPresentation.RewardSummary(node);
    }

    public static string RewardAbbreviation(RunSessionState session, int nodeId)
    {
        var node = session?.Route.Node(nodeId);
        if (node == null) return Unknown;
        if (node.IsSerene) return "PESCA";
        if (node.IsShop) return "LOJA";
        if (node.Kind == ManualNodeKind.Repair) return "RECUP.";
        if (node.Kind == ManualNodeKind.Boss) return "CHEFE";
        return ManualRouteMapPresentation.RewardAbbreviation(node);
    }

    public static string EncounterSummary(RunSessionState session, int nodeId) =>
        IsDiscovered(session, nodeId) ? ManualRouteMapPresentation.EncounterSummary(session.Route.Node(nodeId)) : Unknown;

    public static string Purpose(RunSessionState session, int nodeId)
    {
        if (!IsDiscovered(session, nodeId)) return "Entre na sala para descobrir o que tem nela.";
        var node = session.Route.Node(nodeId);
        if (node.IsSerene) return "Um lugar calmo. Pesque no lago: quase sempre vêm Fragmentos; raramente, um " + Rapport.GiftName + ".";
        switch (node.Kind)
        {
            case ManualNodeKind.Repair: return "Recupere vida sem lutar. Dá para usar ou dispensar, uma vez.";
            case ManualNodeKind.Boss: return "Vença esta luta para abrir o portal e sair deste universo.";
            case ManualNodeKind.Start: return "Explore o setor. Cada sala só se revela quando você entra nela.";
        }
        if (node.Reward == RunRewardKind.Mutation) return "A recompensa desta sala transforma um golpe da Manopla.";
        if (node.Reward == RunRewardKind.Protocol) return "A recompensa desta sala dá um efeito que vale para todos os seus golpes.";
        return "Vença a luta para pegar a recompensa desta sala.";
    }

    public static string OpportunityCost(RunSessionState session, int nodeId)
    {
        if (session == null || session.Route.Node(nodeId) == null) return Unknown;
        var excluded = ManualRouteMapPresentation.ExcludedByChoice(session.Route, nodeId);
        if (excluded.Count == 0) return "Seguir por aqui não fecha nenhum outro caminho.";
        return "Esta escolha fecha: " + string.Join(" → ", excluded.Select(id =>
            NodeLabel(session, id) + " (" + RewardSummary(session, id) + ")")) + ".";
    }

    public static string NextSteps(RunSessionState session, int nodeId)
    {
        if (session == null || session.Route.Node(nodeId) == null) return Unknown;
        return string.Join("\n", session.Route.Connections.Where(edge => edge.From == nodeId).Select(edge =>
            NodeLabel(session, edge.To) + " · " + RewardSummary(session, edge.To)));
    }

    public static string StateLabel(RunSessionState session, int nodeId)
    {
        if (session == null || session.Route.Node(nodeId) == null) return "INDISPONÍVEL";
        if (IsDiscovered(session, nodeId)) return ManualRouteMapPresentation.StateLabel(session, nodeId);
        switch (session.NodeState(nodeId))
        {
            case RunNodeState.Available: return "PRÓXIMO DESTINO";
            case RunNodeState.Committed: return "CAMINHO ESCOLHIDO";
            case RunNodeState.Excluded: return "ROTA DESCARTADA";
            default: return "NÃO EXPLORADA";
        }
    }

    public static string BlockingReason(RunSessionState session, int nodeId)
    {
        if (session == null || session.Route.Node(nodeId) == null) return "Destino indisponível.";
        if (IsDiscovered(session, nodeId)) return ManualRouteMapPresentation.BlockingReason(session, nodeId);
        if (session.IsClosed) return "A run foi encerrada.";
        if (session.NodeState(nodeId) == RunNodeState.Excluded) return "Você deixou este caminho para trás na escolha anterior.";
        if (session.NodeState(nodeId) == RunNodeState.Committed) return "Passagem escolhida. Feche o mapa e siga até a sala.";
        if (session.Phase == RunPhase.RewardPending) return "Escolha a recompensa pendente para seguir.";
        if (session.Phase == RunPhase.Encounter || session.Phase == RunPhase.RepairPending)
            return "Termine a sala atual antes de escolher outro caminho.";
        if (!ManualRouteMapPresentation.CanSelectDestination(session, nodeId))
            return "Siga pelas conexões para chegar até aqui.";
        return "Confirme para abrir a passagem. O que tem lá só aparece quando você entrar.";
    }

    public static bool IsVisible(Room room) => room != null &&
        (room.Type != RoomType.Secret || room.Revealed);

    public static bool IsDiscovered(Room room) => IsVisible(room) &&
        (room.Type == RoomType.Start || room.Visited || room.Cleared);

    public static bool IsConnectionVisible(Room first, Room second) => IsVisible(first) && IsVisible(second);

    public static string NodeLabel(Room room)
    {
        if (!IsVisible(room)) return string.Empty;
        if (!IsDiscovered(room)) return Unknown;
        switch (room.Type)
        {
            case RoomType.Start: return "INÍCIO";
            case RoomType.Boss: return "BOSS";
            case RoomType.Treasure: return "TESOURO";
            case RoomType.Secret: return "SECRETA";
            default: return "COMBATE";
        }
    }

    public static string StateLabel(Room room)
    {
        if (!IsVisible(room)) return string.Empty;
        if (!IsDiscovered(room)) return "NÃO EXPLORADA";
        if (room.Cleared) return "CONCLUÍDA";
        return room.Type == RoomType.Start ? "INÍCIO" : "VISITADA";
    }
}
