using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The second universe of the run. The portal of the first boss does not end the run: behind a black screen the first map is taken down,
/// a noir is drawn and built in the same scene, and the same session goes on over there, with the same Dante. Map, doors, rewards,
/// repair, Fragmentos and the end of the run are the ones of the first universe, over another route.
/// </summary>
public sealed partial class ProgressionDirector
{
    private const ulong NoirStream = 0x4E4F_4952_5255_4E00UL;

    [Header("Universo 2: noir")]
    [SerializeField, Tooltip("Vazio: a run termina no boss do Universo 1.")] private NoirTuning _noirTuning;
    [SerializeField, Tooltip("Luz da cena, apagada quando o noir acende a dele.")] private Light _sceneLight;
    [SerializeField, Range(.05f, 1f), Tooltip("Cura das salas sem luta, quando a run não tem sala de recuperação de onde copiar.")] private float _noirRestFraction = .3f;
    [SerializeField] private string _noirVictoryBannerText = "UNIVERSO 2 CONCLUÍDO";

    private NoirUniverse _noir;
    private bool _noirRefused;
    /// <summary>Null until the run reaches the noir.</summary>
    public NoirUniverse Noir => _noir;
    /// <summary>The portal of the current boss leads to another universe instead of the Nexus.</summary>
    public bool NextUniverseWaits => _noirTuning && !_noir && !_noirRefused;
    public UniverseCurtain Curtain { get; private set; }

    private IEnumerator CrossToNoir(Guid id)
    {
        Curtain = UniverseCurtain.Create(transform, _manualControls);
        yield return Curtain.Close();
        if (VictoryStillPending(id) && !TryBuildNoir(id))
        {
            // Never leave Dante in front of a dead portal: this run ends here, as a victory.
            _noirRefused = true; _manualDisplayedPhase = null;
            if (_manualPortal) Destroy(_manualPortal.gameObject);
            OpenVictoryPortal(id);
        }
        yield return Curtain.Open();
    }

    private bool TryBuildNoir(Guid id)
    {
        var agent = _player.GetComponent<NavMeshAgent>(); bool walking = agent && agent.enabled; Vector3 back = _player.transform.position;
        if (walking) agent.enabled = false; // the floor under him goes away
        _manualEnvironment.SetActive(false); // both maps stand around the same origin, so the old floor must be out before the new one is measured
        NoirUniverse noir = null;
        try
        {
            ulong seed = SeedDerivation.SplitMix64(ActiveRunSeed ^ NoirStream);
            noir = new GameObject("Universo noir").AddComponent<NoirUniverse>(); noir.transform.SetParent(transform, false);
            var stage = NoirRunStage.BuildFresh((_metaProgress ??= MetaProgressStore.CreateDefault()).Load(), seed, _seedSource != null && _seedSource.LastSeedWasRequested, _noirTuning, _player, noir.transform, out _, out _);
            var route = stage == null ? null : NoirUniverse.Route(stage.Plan, RestFraction());
            if (route != null && _manualPolicy.TryEnterUniverse(id, route, new RunActionContext(true)))
            {
                LeaveFirstUniverse();
                _noir = noir; _manualEnvironment.Adopt(stage, route, NoirUniverse.FirstId);
                noir.Configure(stage, ManualSession, _player, Camera.main);
                if (_sceneLight) _sceneLight.enabled = false;
                _player.transform.position = stage.EntryPoint(0);
                if (walking) { agent.enabled = true; agent.Warp(stage.EntryPoint(0)); }
                ManualProjection = ManualRoomProjection.Create(route, _manualEnvironment);
                _manualEnvironment.ApplyGateState(ManualSession);
                _metaProgress.RecordRoomSequences(RoomFamilySet.Noir.UniverseId, route.PathCodes);
                return true;
            }
        }
        catch (Exception exception) { Debug.LogException(exception, this); if (_noir) return true; } // too late to go back: at least the screen clears and the run can be left
        if (noir) { noir.gameObject.SetActive(false); Destroy(noir.gameObject); }
        _manualEnvironment.SetActive(true); _manualEnvironment.ApplyGateState(ManualSession);
        _player.transform.position = back; if (walking) { agent.enabled = true; agent.Warp(back); }
        return false;
    }

    /// <summary>What the first universe left standing outside its rooms.</summary>
    private void LeaveFirstUniverse()
    {
        ClearCorridorEvents(); EndSpecialRooms();
        _roomHazards.Clear(); _roomPackByNode.Clear(); _poweredHazardNode = _shopNode = _challengeNode = _sereneNode = -1;
        if (_fishingSpot) Destroy(_fishingSpot.gameObject); _fishingSpot = null;
        if (_rescueCapsule) Destroy(_rescueCapsule.gameObject); _rescueCapsule = null; _rescueCapsuleNode = -1;
        if (_manualPortal) Destroy(_manualPortal.gameObject); _manualPortal = null;
        EndVictoryPresentation();
        CoinPickup.CollectAllLive(); FlushRunFragments();
        _manualDisplayedPhase = null;
    }

    /// <summary>The same share of life as the recovery room of the first universe.</summary>
    private float RestFraction()
    {
        foreach (var node in _manualDefinition.Nodes) if (node.Kind == ManualNodeKind.Repair && node.RepairFraction > 0f) return node.RepairFraction;
        return _noirRestFraction;
    }

    private void SpawnNoirEncounter(ManualNodeDefinition node)
    {
        foreach (var actor in _noir.Begin(node.Id))
        {
            var membership = actor.GetComponent<ProtocolEncounterMembership>() ?? actor.gameObject.AddComponent<ProtocolEncounterMembership>();
            membership.Configure(ManualSession.Id, node.Id);
            _manualActors.Add(actor); actor.Died += OnManualEnemyDied;
            if (actor.TryGetComponent<AcendedorBoss>(out _)) actor.Died += OnManualBossDied;
            _runStatistics?.Watch(actor);
        }
    }
}
