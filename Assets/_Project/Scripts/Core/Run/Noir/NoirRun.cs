#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Playable test of the drawn noir, outside the run: a new map every Play, room by room to the Acendedor. Walking into a passage of a
/// fork chooses it. The sequences already seen are kept in a file of this test, never in the real save.
/// </summary>
[DefaultExecutionOrder(-1000)] // the floor exists before Dante, the HUD and everybody else wake up
public sealed class NoirRun : MonoBehaviour
{
    [SerializeField, Tooltip("Guardado desligado: acorda quando o mapa está pronto.")] private PlayerActor _player;
    [SerializeField] private NoirTuning _tuning;
    [SerializeField, Tooltip("0 sorteia um mapa novo. Qualquer outro número repete sempre o mesmo mapa; o Console mostra o número de cada run.")] private ulong _fixedSeed;

    private const float Top = 132f; // Under the life of the HUD.
    private const int BuildAttempts = 8;
    // Dying reloads the scene with the same map, in the same room. A new Play, or Enter at the end, draws another.
    private static ulong _resumeSeed;
    private static int _resumeRoom = -1;
    private static bool _toldBlackout, _toldBoss;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NewPlay() { _resumeRoom = -1; _resumeSeed = 0; _toldBlackout = _toldBoss = false; }

    private readonly List<NoirRunStage.Passage> _ways = new List<NoirRunStage.Passage>();
    private NoirRunStage.Passage _chosen;
    private int _current;
    private bool _finished;
    private float _nextLook;
    private CombatSpeech _speech;
    private GUIStyle _line, _end;

    public static string MemoryPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "NoirRun", MetaProgressStore.FileName);
    public NoirRunStage Stage { get; private set; }
    public int Current => _current;
    public bool Finished => _finished;
    public double DrawMilliseconds { get; private set; }
    public double BuildMilliseconds { get; private set; }

    public void Configure(PlayerActor player, NoirTuning tuning) { _player = player; _tuning = tuning; }

    private void Awake()
    {
        Stage = Build(); if (Stage == null) { enabled = false; return; }
        foreach (var room in Stage.Plan.Rooms) if (Stage.Encounter(room.Id)) Stage.Encounter(room.Id).Won += OnWon;
        _current = Mathf.Clamp(_resumeRoom, 0, Stage.Plan.Rooms.Count - 1);
        _player.transform.position = Stage.EntryPoint(_current) + Vector3.up * .1f; _player.gameObject.SetActive(true);
        _player.Died += OnPlayerDied;
    }

    private NoirRunStage Build()
    {
        bool resuming = _resumeRoom >= 0, requested = resuming || _fixedSeed != 0;
        ulong seed = resuming ? _resumeSeed : _fixedSeed != 0 ? _fixedSeed : BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0), asked = seed;
        var memory = new MetaProgressStore(MemoryPath); var profile = File.Exists(MemoryPath) ? memory.Load() : new MetaProgressProfile(); Exception failure = null;
        var timer = new System.Diagnostics.Stopwatch(); double drawing = 0;
        for (int attempt = 0; attempt < BuildAttempts; attempt++)
        {
            try
            {
                timer.Restart(); var plan = NoirRunPlan.DrawFresh(profile, seed, _tuning, requested, out bool fresh); drawing += timer.Elapsed.TotalMilliseconds; seed = plan.Seed;
                timer.Restart(); var stage = new NoirRunStage(plan, _tuning, _player, transform);
                DrawMilliseconds = drawing; BuildMilliseconds = timer.Elapsed.TotalMilliseconds;
                if (!resuming) memory.RecordRunStarted(null, RoomFamilySet.Noir.UniverseId, plan.Map.PathCodes);
                Debug.Log("Run noir: semente " + seed + (seed != asked ? " (derivada de " + asked + ")" : "") + ", " + plan.Rooms.Count + " salas, sorteio " + drawing.ToString("0") + " ms, montagem " + BuildMilliseconds.ToString("0") +
                    " ms (navegação " + stage.NavigationMilliseconds.ToString("0") + " ms)." + (fresh || requested ? "" : " Nenhum mapa inédito: esta run repete uma sequência."), this);
                _resumeSeed = seed; return stage;
            }
            catch (RunMapException exception) { failure = exception; Debug.LogWarning("Run noir: semente " + seed + " recusada. " + exception.Message, this); seed = ProgressionDirector.NextMapSeed(seed); }
        }
        Debug.LogError("Run noir não montada: " + failure?.Message, this); return null;
    }

    private void OnDestroy()
    {
        if (_player) _player.Died -= OnPlayerDied;
        if (Stage != null) foreach (var room in Stage.Plan.Rooms) if (Stage.Encounter(room.Id)) Stage.Encounter(room.Id).Won -= OnWon;
    }

    private void Start() => GoTo(_current);

    private void Update()
    {
        if (!_player || _player.IsDead || Time.timeScale <= 0f) return;
        Vector3 at = _player.transform.position;
        if (Time.unscaledTime >= _nextLook) { _nextLook = Time.unscaledTime + .25f; Stage.ShowAround(at, _current); }
        foreach (var way in _ways)
        {
            if (_chosen != null && way != _chosen) continue;
            if (_chosen == null && way.Contains(at)) { _chosen = way; foreach (var other in _ways) if (other != way) other.SetOpen(false); }
            if (Stage.HasEntered(way.Edge.To, at)) { Arrive(way.Edge.To); break; }
        }
        var keyboard = Keyboard.current; if (keyboard == null) return;
        if (keyboard.digit0Key.wasPressedThisFrame) Refill();
        else if (keyboard.digit1Key.wasPressedThisFrame) SkipRoom();
        else if (keyboard.digit2Key.wasPressedThisFrame) GoTo(Stage.Plan.Map.BossNode);
        else if (_finished && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) NewRun();
    }

    // ------------------------------------------------------------------ rooms

    /// <summary>Dante is in the room: everything closes behind him, or everything ahead opens when nobody waits there.</summary>
    private void Arrive(int room)
    {
        if (room != _current && _speech) _speech.Clear(); // a line about the room left behind
        _current = room; _chosen = null; _ways.Clear(); foreach (var passage in Stage.Passages) passage.SetOpen(false);
        Stage.ShowAround(_player.transform.position, room);
        var encounter = Stage.Encounter(room);
        if (!encounter) { _player.RestoreHealthToMax(); OpenWays(); return; }
        encounter.Begin(); Explain(encounter);
    }

    private void OpenWays() { foreach (var passage in Stage.Passages) if (passage.Edge.From == _current) { _ways.Add(passage); passage.SetOpen(true); } }

    private void OnWon(NoirRoomEncounter _) { if (_current == Stage.Plan.Map.BossNode) _finished = true; else OpenWays(); }

    /// <summary>Puts Dante in a room and starts it over.</summary>
    public void GoTo(int room)
    {
        if (Stage.Encounter(_current)) Stage.Encounter(_current).Stop();
        _finished = false; Vector3 point = Stage.EntryPoint(room);
        if (!_player.TryGetComponent(out NavMeshAgent agent) || !agent.isActiveAndEnabled || !agent.Warp(point)) _player.transform.position = point;
        Arrive(room);
    }

    /// <summary>The next room of the way already chosen, or of a random one.</summary>
    public void SkipRoom()
    {
        var next = Stage.Passages.Where(p => p.Edge.From == _current).ToList(); if (next.Count == 0) return;
        GoTo((_chosen ?? next[UnityEngine.Random.Range(0, next.Count)]).Edge.To);
    }

    private void Refill()
    {
        if (!Stage.HasEntered(_current, _player.transform.position) || !Stage.Encounter(_current)) { GoTo(_current); return; }
        _finished = false; Arrive(_current);
    }

    private void NewRun() { _resumeRoom = -1; Reload(); }
    private void OnPlayerDied(Actor _) { _resumeRoom = _current; StartCoroutine(Restart()); }
    private IEnumerator Restart() { yield return new WaitForSecondsRealtime(2f); Reload(); }

    // The scene is not in the build list, so only the Editor can load it.
    private void Reload() => UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));

    // ------------------------------------------------------------------ screen

    // The same two lines of the fixed test.
    private void Explain(NoirRoomEncounter room)
    {
        if (!room.Fighting) return;
        if (room.Data.kind == NoirRoomKind.Boss) Say(ref _toldBoss, "Atrai ele para a luz e quebra o poste! O clarão derruba o Acendedor.");
        else if (room.Data.kind == NoirRoomKind.Blackout) Say(ref _toldBlackout, "No escuro eles se escondem. Quebra um poste: o clarão cega quem estiver perto!");
    }

    private void Say(ref bool told, string line)
    {
        if (told) return;
        told = true; if (!_speech) _speech = CombatSpeech.Create(transform);
        _speech.Say(Rapport.IcoDisplayName, line);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || Stage == null) return;
        // Another OnGUI may have left its tint on.
        Color color = GUI.color, content = GUI.contentColor; GUI.color = GUI.contentColor = Color.white;
        DrawHelp();
        GUI.color = color; GUI.contentColor = content;
    }

    private void DrawHelp()
    {
        float scale = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
        if (_line == null)
        {
            _line = new GUIStyle(GUI.skin.label); _line.normal.textColor = _line.hover.textColor = new Color(.88f, .88f, .88f);
            _end = new GUIStyle(_line) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        _line.fontSize = Mathf.RoundToInt(13 * scale); _end.fontSize = Mathf.RoundToInt(22 * scale);
        Shade(new Rect(12 * scale, (Top - 4) * scale, 330 * scale, 74 * scale));
        var encounter = Stage.Encounter(_current); int left = encounter ? encounter.EnemiesLeft : 0;
        string state = encounter && encounter.Fighting ? left + (left == 1 ? " inimigo" : " inimigos") : _ways.Count > 1 && _chosen == null ? "escolha um caminho" : "caminho aberto";
        GUI.Label(new Rect(22 * scale, Top * scale, 315 * scale, 22 * scale), Stage.Plan.Rooms[_current].Data.name + ": " + state, _line);
        GUI.Label(new Rect(22 * scale, (Top + 22) * scale, 315 * scale, 22 * scale), "[1] próxima sala   [2] boss   [0] repor inimigos", _line);
        GUI.Label(new Rect(22 * scale, (Top + 44) * scale, 315 * scale, 22 * scale), "semente " + Stage.Plan.Seed, _line);
        if (!_finished) return;
        var box = new Rect(Screen.width * .5f - 260 * scale, Screen.height * .22f, 520 * scale, 90 * scale);
        Shade(box); GUI.Label(box, "A cidade acendeu. Fim do teste.\n[Enter] outra run, com mapa novo", _end);
    }

    private static void Shade(Rect area) { var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, .65f); GUI.DrawTexture(area, Texture2D.whiteTexture); GUI.color = old; }
}
#endif
