#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Arena of the Golpes test: keys 1 to 5, the text in the corner and the 15 enemies. No run, card, reward or save.</summary>
public sealed class GolpesArena : MonoBehaviour
{
    [Serializable] public struct Group { public GameObject prefab; public Vector3[] spots; }

    [SerializeField] private PlayerActor _player;
    [SerializeField] private GolpesTest _test;
    [SerializeField] private Group[] _groups;
    [SerializeField] private Vector2 _arenaSize;
    [SerializeField, Min(0f)] private float _returnAfter = 2f;

    private const float Top = 132f; // Under the life of the HUD.
    private GameObject _root;
    private Actor[] _enemies = Array.Empty<Actor>();
    private float _empty;
    private GUIStyle _title, _line;

    public void Configure(PlayerActor player, GolpesTest test, Group[] groups, Vector2 size) { _player = player; _test = test; _groups = groups; _arenaSize = size; }

    private void OnEnable() => _player.Died += OnPlayerDied;
    private void OnDisable() { if (_player) _player.Died -= OnPlayerDied; }
    private void Start() => Spawn();

    private void Update()
    {
        if (_player.IsDead || Time.timeScale <= 0f) return;
        _empty = AnyAlive() ? 0f : _empty + Time.deltaTime;
        if (_empty >= _returnAfter) Spawn();
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        var on = _test.On;
        if (keyboard.digit1Key.wasPressedThisFrame) _test.Set(!on.Weight, on.Air, on.Charge, on.AirEveryPunch);
        if (keyboard.digit2Key.wasPressedThisFrame) _test.Set(on.Weight, !on.AirEveryPunch, on.Charge, on.Air && !on.AirEveryPunch); // Off, normal, reinforced.
        if (keyboard.digit3Key.wasPressedThisFrame) _test.Set(on.Weight, on.Air, !on.Charge, on.AirEveryPunch);
        if (keyboard.digit4Key.wasPressedThisFrame) _test.FillAsura();
        if (keyboard.digit5Key.wasPressedThisFrame) Spawn();
    }

    private bool AnyAlive()
    {
        foreach (var enemy in _enemies) if (enemy && !enemy.IsDead) return true;
        return false;
    }

    private void Spawn()
    {
        _empty = 0f; _test.StopAll();
        if (_root) { _root.SetActive(false); Destroy(_root); }
        // Set up under an inactive root, as the run does, then everything wakes together.
        _root = new GameObject("Inimigos do teste"); _root.transform.SetParent(transform, false); _root.SetActive(false);
        _root.AddComponent<SwarmAttackCoordinator>().ConfigureCapacity(4);
        foreach (var group in _groups)
            foreach (var spot in group.spots)
            {
                var enemy = Instantiate(group.prefab, spot, Quaternion.LookRotation(Vector3.back), _root.transform);
                if (enemy.TryGetComponent(out EnemyAI ai)) { ai.player = _player.transform; ai.ConfigureEncounterBounds(Vector3.zero, _arenaSize); }
                if (!enemy.TryGetComponent(out CombatReactionController reaction)) reaction = enemy.AddComponent<CombatReactionController>();
                reaction.ConfigureRank(EnemyRank.Normal);
                enemy.SetActive(true);
            }
        _player.RestoreHealthToMax();
        _root.SetActive(true);
        // Actors add their own drop when they wake: removed so no kill of the test touches the wallet.
        foreach (var drop in _root.GetComponentsInChildren<CoinDrop>(true)) DestroyImmediate(drop);
        _enemies = _root.GetComponentsInChildren<Actor>(true);
    }

    private void OnPlayerDied(Actor actor) => StartCoroutine(Restart());

    private IEnumerator Restart()
    {
        yield return new WaitForSecondsRealtime(2f);
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        float scale = Mathf.Clamp(Screen.height / 900f, .8f, 2f); var on = _test.On;
        if (_title == null) { _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold }; _line = new GUIStyle(GUI.skin.label); }
        _title.fontSize = Mathf.RoundToInt(18 * scale); _line.fontSize = Mathf.RoundToInt(14 * scale); _line.normal.textColor = new Color(.88f, .9f, .94f);
        var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, .6f);
        GUI.DrawTexture(new Rect(12 * scale, (Top - 4) * scale, 300 * scale, 122 * scale), Texture2D.whiteTexture); GUI.color = old;
        Row(scale, Top, "[1] Peso-Pesado", on.Weight); Row(scale, Top + 26, "[2] Soco de Ar", on.Air, on.AirEveryPunch ? "em todo soco" : "LIGADO"); Row(scale, Top + 52, "[3] Carga Plantada", on.Charge);
        GUI.Label(new Rect(22 * scale, (Top + 84) * scale, 285 * scale, 26 * scale), "[4] encher o Asura   [5] repor inimigos", _line);
    }

    private void Row(float scale, float y, string text, bool on, string state = "LIGADO")
    {
        _title.normal.textColor = on ? new Color(.78f, .55f, 1f) : new Color(.6f, .62f, .66f);
        GUI.Label(new Rect(22 * scale, y * scale, 285 * scale, 28 * scale), text + ": " + (on ? state : "desligado"), _title);
    }
}
#endif
