using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Endless fights for judging the reference room: one real room pack at a time. Touches no run, reward or save.</summary>
public sealed class ReferenceRoomEncounter : MonoBehaviour
{
    [SerializeField] private PlayerActor _player;
    [SerializeField] private EnemyVariant[] _archetypes;
    [SerializeField] private Transform[] _spawnPoints;
    [SerializeField] private string[] _packs;
    [SerializeField] private Vector3 _arenaCenter;
    [SerializeField] private Vector2 _arenaSize;
    [SerializeField] private float _startLine = -9f;
    [SerializeField, Min(0f)] private float _pauseBetweenFights = 4f;

    private readonly List<Actor> _alive = new List<Actor>();
    private Transform _root;

    public int Alive => _alive.Count;
    public string CurrentPack { get; private set; }

    public void Configure(PlayerActor player, EnemyVariant[] archetypes, Transform[] spawnPoints, string[] packs, Vector3 center, Vector2 size)
    { _player = player; _archetypes = archetypes; _spawnPoints = spawnPoints; _packs = packs; _arenaCenter = center; _arenaSize = size; }

    private IEnumerator Start()
    {
        _root = new GameObject("Reference encounter").transform;
        _root.gameObject.AddComponent<SwarmAttackCoordinator>().ConfigureCapacity(5);
        while (_player.transform.position.z < _startLine) yield return null;
        for (int fight = 0; !_player.IsDead; fight++)
        {
            Spawn(_packs[fight % _packs.Length]);
            while (_alive.Count > 0 && !_player.IsDead) { _alive.RemoveAll(actor => !actor || actor.IsDead); yield return null; }
            if (_player.IsDead) break;
            yield return new WaitForSeconds(_pauseBetweenFights);
            _player.RestoreHealthToMax();
        }
        yield return new WaitForSeconds(2.5f);
        SceneManager.LoadScene(gameObject.scene.name);
    }

    private void Spawn(string pack)
    {
        CurrentPack = pack;
        int slot = 0;
        foreach (var (id, count) in RoomPackPlan.Roster(pack))
        {
            var prefab = _archetypes.First(v => v.ArchetypeId == id);
            for (int i = 0; i < count; i++, slot++)
            {
                var instance = Instantiate(prefab.gameObject, _spawnPoints[slot % _spawnPoints.Length].position, Quaternion.LookRotation(Vector3.back), _root);
                instance.SetActive(false);
                if (instance.TryGetComponent<CoinDrop>(out var drop)) Destroy(drop);
                if (instance.TryGetComponent<EnemyAI>(out var ai)) { ai.player = _player.transform; ai.ConfigureEncounterBounds(_arenaCenter, _arenaSize); }
                (instance.GetComponent<CombatReactionController>() ?? instance.AddComponent<CombatReactionController>()).ConfigureRank(EnemyRank.Normal);
                if (instance.TryGetComponent<Actor>(out var actor)) _alive.Add(actor);
                instance.SetActive(true);
            }
        }
    }
}
