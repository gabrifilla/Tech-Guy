using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One room of the noir: its doors, its hazard, its light and its enemies. It knows nothing about the run; whoever owns
/// the sequence calls <see cref="Begin"/> and <see cref="Stop"/> and listens to <see cref="Won"/>.
/// </summary>
public sealed class NoirRoomEncounter : MonoBehaviour
{
    [SerializeField] private PlayerActor _player;
    [SerializeField] private NoirTuning _tuning;
    [SerializeField] private int _index;
    [SerializeField] private NoirLamp[] _lamps = Array.Empty<NoirLamp>();
    [SerializeField, Tooltip("Cada um é um IRoomHazard.")] private MonoBehaviour[] _hazards = Array.Empty<MonoBehaviour>();
    [SerializeField, Tooltip("Vazio na primeira sala.")] private GameObject _entrance;
    [SerializeField, Tooltip("Vazio na última sala.")] private GameObject _exit;
    [SerializeField] private NoirRoomArt _art;

    private NoirLight _light;
    private GameObject _root;
    private Actor[] _enemies = Array.Empty<Actor>();
    private BreakerGauntletCombat _combat;
    private BasicFistSignals _fists;
    private readonly NoirHeavyBlows _heavy = new NoirHeavyBlows();

    public event Action<NoirRoomEncounter> Won;
    [NonSerialized] private NoirRoomData _drawn;
    public NoirRoomData Data => _drawn ?? _tuning.rooms[_index];
    public NoirLight Light => _light ??= Data.kind == NoirRoomKind.Boss
        ? NoirLight.ForBoss(_lamps, _tuning.bossFlashRadius, _tuning.lampReach, _tuning.sameSkillGap, _tuning.bossRelightSeconds, _tuning.bossLampHits)
        : new NoirLight(_lamps, _tuning.flashRadius, _tuning.lampReach, _tuning.sameSkillGap, _tuning.lampHits);
    public bool Fighting { get; private set; }
    /// <summary>Whoever was placed for this fight, the dead ones included until they leave the scene.</summary>
    public IReadOnlyList<Actor> Enemies => _enemies;
    public Vector3 StartPoint => transform.position + Vector3.back * (Data.size.y * .5f - _tuning.entranceDepth - .5f);
    public int EnemiesLeft
    {
        get { int alive = 0; foreach (var enemy in _enemies) if (enemy && !enemy.IsDead) alive++; return alive; }
    }

    public void Configure(PlayerActor player, NoirTuning tuning, int index, NoirLamp[] lamps, MonoBehaviour[] hazards, GameObject entrance, GameObject exit, NoirRoomArt art)
    { _player = player; _tuning = tuning; _index = index; _lamps = lamps; _hazards = hazards; _entrance = entrance; _exit = exit; _art = art; }

    /// <summary>A room of a drawn run, which opens and closes its own gates. Call before activating the object.</summary>
    public void ConfigureDrawn(PlayerActor player, NoirTuning tuning, NoirRoomData data, NoirLamp[] lamps, MonoBehaviour[] hazards, NoirRoomArt art)
    { Configure(player, tuning, 0, lamps, hazards, null, null, art); _drawn = data; }

    /// <summary>Inside a real run nobody is healed at the door and the enemies drop what they drop everywhere.</summary>
    public void JoinRun() => _inRun = true;
    private bool _inRun;

    private void OnEnable() { if (_player) _player.Died += OnPlayerDied; Light.RuleChanged += OnRuleChanged; Light.Flashed += OnFlashed; }
    private void OnDisable()
    {
        if (_player) _player.Died -= OnPlayerDied;
        Unbind(); Fighting = false; Light.End();
        Light.RuleChanged -= OnRuleChanged; Light.Flashed -= OnFlashed;
    }

    /// <summary>Past the door by the entrance depth, so the door can close behind.</summary>
    public bool HasEntered(Vector3 position)
    {
        Vector3 local = position - transform.position;
        return Mathf.Abs(local.x) <= Data.size.x * .5f && local.z >= _tuning.entranceDepth - Data.size.y * .5f && local.z <= Data.size.y * .5f;
    }

    /// <summary>The room before was won: Dante may walk in. <see cref="Begin"/> closes it again.</summary>
    public void OpenEntrance() { if (_entrance) _entrance.SetActive(false); }

    /// <summary>Starts or restarts the fight. Outside a run, with Dante at full health.</summary>
    public void Begin()
    {
        if (!_player || _player.IsDead) return;
        Stop();
        if (!_inRun) _player.RestoreHealthToMax();
        if (_entrance) _entrance.SetActive(true);
        Fighting = true;
        if (_art) _art.BeginFight(_player, Data.size);
        if (Data.kind == NoirRoomKind.Ordinary) Light.Relight(); else Light.Begin();
        Spawn();
        PowerHazards(true);
        Bind();
    }

    /// <summary>Removes the enemies, ends the light rule and closes both doors.</summary>
    public void Stop()
    {
        EndFight();
        if (_root) { _root.SetActive(false); Destroy(_root); _root = null; }
        _enemies = Array.Empty<Actor>();
        if (_entrance) _entrance.SetActive(true);
        if (_exit) _exit.SetActive(true);
    }

    private void Start() { if (!Fighting) EndFight(); } // the hazards wait for the fight

    private void Update()
    {
        if (!Fighting || Time.timeScale <= 0f) return;
        Bind();
        int alive = EnemiesLeft;
        Light.Tick(Time.deltaTime);
        Light.EnemiesLeft(alive, _tuning.enemiesLeftToRelight);
        if (_drawn != null) while (_heavy.TryTake(_enemies, out var blow)) Blow(blow, NoirBlowSource.HeavyEnemy);
        if (alive > 0) return;
        EndFight();
        if (_exit) _exit.SetActive(false);
        Won?.Invoke(this);
    }

    private void EndFight()
    {
        Fighting = false; Unbind(); Light.End();
        PowerHazards(false);
    }

    private void PowerHazards(bool powered) { foreach (var hazard in _hazards) if (hazard) ((IRoomHazard)hazard).SetPowered(powered); }

    private void OnPlayerDied(Actor _) => EndFight();

    private void OnRuleChanged(bool active)
    { if (_art) _art.SetBlackout(active, active ? _tuning.blackoutSeconds : _tuning.relightSeconds); }

    private void OnFlashed(NoirFlash flash)
    {
        NoirLampVisual.Flash(flash);
        if (_art && Data.kind == NoirRoomKind.Boss) _art.Flare(); // this one covers the whole arena
    }

    // The player adds the combat of the Manopla only when it is equipped.
    private void Bind()
    {
        if (!_player) return;
        if (_fists == null && _player.TryGetComponent(out CharControlScript character)) { _fists = character.BasicFists; _fists.Landed += OnBasicLanded; }
        if (_combat || !_player.TryGetComponent(out _combat)) return;
        _combat.SkillStruck += OnSkillStruck;
    }

    private void Unbind()
    {
        if (_combat) _combat.SkillStruck -= OnSkillStruck;
        if (_fists != null) _fists.Landed -= OnBasicLanded;
        _combat = null; _fists = null;
    }

    private void OnBasicLanded(BasicFistHit fist)
    {
        Light.Punch(fist.Area, _player.transform.position);
        Blow(fist.Area, NoirBlowSource.Basic);
    }

    private void OnSkillStruck(GauntletSkillStrike strike)
    {
        Light.Strike(strike, _player.transform.position, Time.time);
        if (strike.Slot != GauntletActionSlot.Basic) Blow(strike.Area, NoirBlowSource.Skill);
    }

    private void Blow(in GauntletStrikeArea area, NoirBlowSource source)
    { foreach (var hazard in _hazards) if (hazard && hazard is INoirStrikable target) target.Blow(area, source); }

    private void Spawn()
    {
        // Set up under an inactive root, as the run does, then everything wakes together.
        _root = new GameObject("Inimigos"); _root.transform.SetParent(transform, false); _root.SetActive(false);
        _root.AddComponent<SwarmAttackCoordinator>().ConfigureCapacity(_tuning.meleeAtOnce);
        foreach (var group in Data.enemies)
            foreach (var spot in group.spots)
            {
                var enemy = Instantiate(group.prefab, transform.position + spot, Quaternion.LookRotation(Vector3.back), _root.transform);
                if (enemy.TryGetComponent(out EnemyAI ai)) { ai.player = _player.transform; ai.ConfigureEncounterBounds(transform.position, Data.size); }
                if (!enemy.TryGetComponent(out CombatReactionController reaction)) reaction = enemy.AddComponent<CombatReactionController>();
                if (group.role == NoirEnemyRole.Boss)
                {
                    // He configures his own rank, health and brain; the light rule of the common enemies is not for him.
                    enemy.name = "O Acendedor";
                    var boss = enemy.AddComponent<AcendedorBoss>(); boss.Configure(Light, _player, _tuning.bossSettings);
                    enemy.AddComponent<NoirAcendedorLook>().Configure(boss);
                    enemy.SetActive(true);
                    continue;
                }
                reaction.ConfigureRank(EnemyRank.Normal);
                var id = enemy.TryGetComponent(out EnemyVariant variant) ? variant.ArchetypeId ?? ArchetypeId.Grunt : ArchetypeId.Grunt;
                var noir = enemy.AddComponent<NoirEnemy>(); noir.Configure(Light, _player, _tuning.enemySettings);
                if (group.role == NoirEnemyRole.LampHelper) enemy.AddComponent<NoirLampHelper>().Configure(Light, _player, _tuning.enemySettings);
                enemy.AddComponent<NoirEnemyLook>().Configure(noir, id); // after the helper, whose clothes it chooses
                enemy.SetActive(true);
            }
        _root.SetActive(true);
        // Actors add their own drop when they wake: no coin leaves these rooms while they are outside the run.
        if (!_inRun) foreach (var drop in _root.GetComponentsInChildren<CoinDrop>(true)) DestroyImmediate(drop);
        _enemies = _root.GetComponentsInChildren<Actor>(true); _heavy.Watch(_enemies);
    }
}
