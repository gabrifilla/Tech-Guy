#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>First playable test of the noir: its rooms in sequence, outside the run. Keys 1 to 6 pick a room, 0 refills it, Enter starts over.</summary>
public sealed class NoirTest : MonoBehaviour
{
    [SerializeField] private PlayerActor _player;
    [SerializeField] private NoirRoomEncounter[] _rooms = Array.Empty<NoirRoomEncounter>();

    private const float Top = 132f; // Under the life of the HUD.
    // Dying reloads the scene and comes back to the same room; a new Play starts from the first.
    private static int _resume;
    private static bool _toldBlackout, _toldBoss; // Ico explains each light rule once per Play, even after a death.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NewPlay() { _resume = 0; _toldBlackout = _toldBoss = false; }

    private int _current;
    private bool _finished;
    private CombatSpeech _speech;
    private GUIStyle _line, _end;

    public void Configure(PlayerActor player, NoirRoomEncounter[] rooms) { _player = player; _rooms = rooms; }

    private void OnEnable() { _player.Died += OnPlayerDied; foreach (var room in _rooms) room.Won += OnWon; }
    private void OnDisable()
    {
        if (_player) _player.Died -= OnPlayerDied;
        foreach (var room in _rooms) if (room) room.Won -= OnWon;
    }

    private void Start() => GoTo(Mathf.Clamp(_resume, 0, _rooms.Length - 1));

    private void Update()
    {
        if (!_player || _player.IsDead || Time.timeScale <= 0f) return;
        int next = _current + 1;
        if (!_rooms[_current].Fighting && next < _rooms.Length && _rooms[next].HasEntered(_player.transform.position)) { ChangeTo(next); _rooms[next].Begin(); Explain(); }
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        for (int i = 0; i < _rooms.Length && i < 9; i++) if (keyboard[Key.Digit1 + i].wasPressedThisFrame) { GoTo(i); return; }
        if (keyboard.digit0Key.wasPressedThisFrame) Refill();
        else if (_finished && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) GoTo(0);
    }

    private void GoTo(int index)
    {
        if (index >= _rooms.Length) return;
        foreach (var room in _rooms) room.Stop();
        _finished = false; ChangeTo(index);
        Vector3 point = _rooms[index].StartPoint;
        if (!_player.TryGetComponent(out NavMeshAgent agent) || !agent.isActiveAndEnabled || !agent.Warp(point)) _player.transform.position = point;
        _rooms[index].Begin(); Explain();
    }

    private void ChangeTo(int index)
    {
        if (index != _current && _speech) _speech.Clear(); // a line about the room left behind
        _current = index;
    }

    private void Explain()
    {
        var room = _rooms[_current];
        if (!room.Fighting) return;
        if (room.Data.kind == NoirRoomKind.Boss) Say(ref _toldBoss, "Atrai ele para a luz e quebra o poste! O clarão derruba o Acendedor.");
        else if (room.Data.kind == NoirRoomKind.Blackout) Say(ref _toldBlackout, "No escuro eles se escondem. Quebra um poste: o clarão cega quem estiver perto!");
    }

    private void Say(ref bool told, string line)
    {
        if (told) return;
        told = true;
        if (!_speech) _speech = CombatSpeech.Create(transform);
        _speech.Say(Rapport.IcoDisplayName, line);
    }

    private void Refill()
    {
        if (!_rooms[_current].HasEntered(_player.transform.position)) { GoTo(_current); return; }
        _finished = false; _rooms[_current].Begin();
    }

    private void OnWon(NoirRoomEncounter room)
    {
        int next = Array.IndexOf(_rooms, room) + 1;
        if (next < _rooms.Length) _rooms[next].OpenEntrance(); else _finished = true;
    }

    private void OnPlayerDied(Actor _) { _resume = _current; StartCoroutine(Restart()); }

    private IEnumerator Restart()
    {
        yield return new WaitForSecondsRealtime(2f);
        // The scene is not in the build list, so only the Editor can load it.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        float scale = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
        if (_line == null)
        {
            _line = new GUIStyle(GUI.skin.label); _line.normal.textColor = new Color(.88f, .88f, .88f);
            _end = new GUIStyle(_line) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        _line.fontSize = Mathf.RoundToInt(13 * scale); _end.fontSize = Mathf.RoundToInt(22 * scale);
        Shade(new Rect(12 * scale, (Top - 4) * scale, 290 * scale, 96 * scale));
        var room = _rooms[_current];
        GUI.Label(new Rect(22 * scale, Top * scale, 255 * scale, 22 * scale), room.Data.name + (room.Fighting ? ": " + room.EnemiesLeft + (room.EnemiesLeft == 1 ? " inimigo" : " inimigos") : ": vencida"), _line);
        GUI.Label(new Rect(22 * scale, (Top + 22) * scale, 255 * scale, 22 * scale), "[1] poça   [2] blecaute   [3] bonde", _line);
        GUI.Label(new Rect(22 * scale, (Top + 44) * scale, 275 * scale, 22 * scale), "[4] letreiro   [5] blecaute 2   [6] boss", _line);
        GUI.Label(new Rect(22 * scale, (Top + 66) * scale, 275 * scale, 22 * scale), "[0] repor inimigos", _line);
        if (!_finished) return;
        var box = new Rect(Screen.width * .5f - 260 * scale, Screen.height * .22f, 520 * scale, 90 * scale);
        Shade(box);
        GUI.Label(box, "A cidade acendeu. Fim do teste.\n[Enter] recomeçar", _end);
    }

    private static void Shade(Rect area)
    { var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, .65f); GUI.DrawTexture(area, Texture2D.whiteTexture); GUI.color = old; }
}
#endif
