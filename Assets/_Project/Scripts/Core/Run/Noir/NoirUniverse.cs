using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The noir inside a real run: owns the drawn map, its sky and what the Ico says about it. The run decides rooms, rewards and the end;
/// it asks this only to start and stop the fight of a room.
/// </summary>
public sealed class NoirUniverse : MonoBehaviour
{
    public const string BossLine = "Atrai ele para a luz e quebra o poste! O clarão derruba o Acendedor.";
    public const string BlackoutLine = "No escuro eles se escondem. Quebra um poste: o clarão cega quem estiver perto!";
    /// <summary>Ids of these rooms in the run: far from those of any other universe.</summary>
    public const int FirstId = 100;
    private const float LookInterval = .25f;

    private RunSessionState _session;
    private PlayerActor _player;
    private NoirRoomEncounter _fight;
    private CombatSpeech _speech;
    private float _nextLook;
    private int _shown = -1;
    private bool _toldBoss, _toldBlackout;

    public NoirRunStage Stage { get; private set; }
    /// <summary>The current room has not finished: enemies alive, or hazards and light still to be put back.</summary>
    public bool Fighting => _fight && _fight.Fighting;

    public void Configure(NoirRunStage stage, RunSessionState session, PlayerActor player, Camera view)
    {
        Stage = stage; _session = session; _player = player;
        foreach (var room in stage.Plan.Rooms) if (stage.Encounter(room.Id)) stage.Encounter(room.Id).JoinRun();
        NoirRoomArt.Atmosphere(transform, view);
        stage.ShowAround(stage.EntryPoint(0), 0);
    }

    /// <summary>The noir map as a route of the run, with the same rewards per kind of room as the first universe.</summary>
    public static ManualRouteSnapshot Route(NoirRunPlan plan, float restFraction)
    {
        var map = plan.Map; int opening = map.Paths[0][1];
        int second = map.Nodes.First(n => n.Id != opening && n.Kind == ManualNodeKind.Combat && map.Paths.All(p => p.Contains(n.Id))).Id;
        var nodes = plan.Rooms.Select(room =>
        {
            var kind = room.Node.Kind; bool reward = kind == ManualNodeKind.Combat || kind == ManualNodeKind.Elite;
            var spawns = room.Data.enemies.SelectMany(g => g.spots.Select(spot => new ManualEnemySpawn(g.prefab, spot, g.role == NoirEnemyRole.Boss ? EnemyRank.Boss : EnemyRank.Normal)));
            var node = new ManualNodeDefinition(room.Id + FirstId, MapName(room.Content), kind, RunRewardKind.None, 0, room.Node.Center, room.Data.size, kind == ManualNodeKind.Repair ? restFraction : 0f, spawns);
            if (reward) node.ConfigureSingleReward(room.Id == opening || room.Id == second || kind == ManualNodeKind.Elite ? RunRewardKind.Mutation : RunRewardKind.Technique);
            node.ConfigureShape(room.Shape); return node;
        }).ToList();
        var route = new ManualRouteSnapshot(RoomFamilySet.Noir.UniverseId, map, nodes, Vector3.zero, FirstId);
        RewardVarietyPlan.Apply(route); return route;
    }

    /// <summary>One word: the full name of the room does not fit the squares of the map.</summary>
    private static string MapName(NoirRoomContent content)
    {
        switch (content)
        {
            case NoirRoomContent.Start: return "Início";
            case NoirRoomContent.Rest: return "Trégua";
            case NoirRoomContent.Puddle: return "Poça";
            case NoirRoomContent.Tram: return "Bonde";
            case NoirRoomContent.Sign: return "Letreiro";
            case NoirRoomContent.Blackout: case NoirRoomContent.BlackoutHelper: return "Blecaute";
            case NoirRoomContent.Boss: return "Acendedor";
            case NoirRoomContent.Bar: return "Bar";
            case NoirRoomContent.Hydrant: return "Hidrante";
            case NoirRoomContent.Car: return "Carro";
            default: return "Rua";
        }
    }

    /// <summary>Starts the fight of a room and returns everybody in it.</summary>
    public IReadOnlyList<Actor> Begin(int node)
    {
        _fight = Stage.Encounter(node - FirstId); Look(); _fight.Begin();
        if (_fight.Data.kind == NoirRoomKind.Boss) Say(ref _toldBoss, BossLine);
        else if (_fight.Data.kind == NoirRoomKind.Blackout) Say(ref _toldBlackout, BlackoutLine);
        return _fight.Enemies;
    }

    public void Stop() { if (_fight) _fight.Stop(); if (_speech) _speech.Clear(); }

    private void Update()
    {
        if (Stage == null || !_player || Time.unscaledTime < _nextLook) return;
        Look();
    }

    private void Look()
    {
        _nextLook = Time.unscaledTime + LookInterval;
        if (_shown != _session.CurrentNode) { _shown = _session.CurrentNode; if (_speech) _speech.Clear(); } // a line about the room left behind
        Stage.ShowAround(_player.transform.position, _shown - FirstId);
    }

    private void Say(ref bool told, string line)
    {
        if (told) return;
        told = true; if (!_speech) _speech = CombatSpeech.Create(transform);
        _speech.Say(Rapport.IcoDisplayName, line);
    }
}
