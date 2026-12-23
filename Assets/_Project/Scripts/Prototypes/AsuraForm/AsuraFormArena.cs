using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Flat arena of the Asura comparison: test keys, on-screen text and enemies. No run, card, reward or save.</summary>
public sealed class AsuraFormArena : MonoBehaviour
{
    public const Key ToggleKey = Key.Digit1, FillKey = Key.Digit2, GroupKey = Key.Digit3, BossKey = Key.Digit4;

    [SerializeField] private PlayerActor _player;
    [SerializeField] private AsuraFormTest _test;
    [SerializeField] private GameObject _common;
    [SerializeField] private GameObject _heavy;
    [SerializeField] private Vector3[] _commonSpots;
    [SerializeField] private Vector3 _heavySpot;
    [SerializeField] private Vector2 _arenaSize = new Vector2(34, 26);

    private GameObject _root;
    private GUIStyle _title, _line;

    public void Configure(PlayerActor player, AsuraFormTest test, GameObject common, GameObject heavy, Vector3[] commonSpots, Vector3 heavySpot, Vector2 size)
    { _player = player; _test = test; _common = common; _heavy = heavy; _commonSpots = commonSpots; _heavySpot = heavySpot; _arenaSize = size; }

    private void OnEnable() => _player.Died += OnPlayerDied;
    private void OnDisable() { if (_player) _player.Died -= OnPlayerDied; }
    private void Start() => SpawnGroup();

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || _player.IsDead || Time.timeScale <= 0f) return;
        if (keyboard[ToggleKey].wasPressedThisFrame) _test.SetMode(_test.Mode == AsuraTestMode.Form ? AsuraTestMode.Current : AsuraTestMode.Form);
        if (keyboard[FillKey].wasPressedThisFrame) _test.FillMeter();
        if (keyboard[GroupKey].wasPressedThisFrame) SpawnGroup();
        if (keyboard[BossKey].wasPressedThisFrame) SpawnBoss();
    }

    public void Clear() { if (_root) { _root.SetActive(false); Destroy(_root); } _root = null; }

    public void SpawnGroup()
    {
        Open();
        foreach (var spot in _commonSpots) Add(_common, spot, EnemyRank.Normal);
        Add(_heavy, _heavySpot, EnemyRank.Normal);
        Close();
    }

    /// <summary>The run's boss is the Heavy archetype promoted to Boss rank with the SectorBoss brain.</summary>
    public void SpawnBoss()
    {
        Open();
        var boss = Add(_heavy, _heavySpot, EnemyRank.Boss);
        (boss.GetComponent<SectorBoss>() ?? boss.AddComponent<SectorBoss>()).Configure(_player);
        Close();
    }

    // Everything is set up under an inactive root, as the run does, then wakes together.
    private void Open()
    {
        Clear();
        _root = new GameObject("Inimigos do teste"); _root.transform.SetParent(transform, false);
        _root.SetActive(false);
        _root.AddComponent<SwarmAttackCoordinator>().ConfigureCapacity(4);
        _player.RestoreHealthToMax();
    }

    private void Close()
    {
        _root.SetActive(true);
        // Actors add their own drop when they wake: removed here so no kill of the test touches the wallet.
        foreach (var drop in _root.GetComponentsInChildren<CoinDrop>(true)) DestroyImmediate(drop);
    }

    private GameObject Add(GameObject prefab, Vector3 spot, EnemyRank rank)
    {
        var enemy = Instantiate(prefab, spot, Quaternion.LookRotation(Vector3.back), _root.transform);
        if (enemy.TryGetComponent(out EnemyAI ai)) { ai.player = _player.transform; ai.ConfigureEncounterBounds(Vector3.zero, _arenaSize); }
        (enemy.GetComponent<CombatReactionController>() ?? enemy.AddComponent<CombatReactionController>()).ConfigureRank(rank);
        enemy.SetActive(true);
        return enemy;
    }

    private void OnPlayerDied(Actor actor) => StartCoroutine(Restart());

    private IEnumerator Restart()
    {
        yield return new WaitForSecondsRealtime(2f);
#if UNITY_EDITOR
        // The scene stays out of the build list, so only the Editor can reload it.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !_test) return;
        float scale = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
        if (_title == null) { _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold }; _line = new GUIStyle(GUI.skin.label); }
        _title.fontSize = Mathf.RoundToInt(22 * scale); _line.fontSize = Mathf.RoundToInt(15 * scale);
        _title.normal.textColor = _test.FormActive ? new Color(1f, .6f, .25f) : Color.white; _line.normal.textColor = new Color(.88f, .9f, .94f);
        var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, .6f);
        GUI.DrawTexture(new Rect(12 * scale, 12 * scale, 450 * scale, 112 * scale), Texture2D.whiteTexture); GUI.color = old;
        bool form = _test.Mode == AsuraTestMode.Form;
        Row(scale, 16, form ? "MODO: FORMA ASURA (protótipo)" : "MODO: ASURA ATUAL (corrigido)", _title);
        Row(scale, 46, !form ? "Barra cheia + especial: rajada e golpe final"
            : _test.FormActive ? $"Tempo {_test.Remaining:0.0} s   ·   Acertos {_test.Hits}   ·   Final {SizeName(_test.FinisherSize)}"
            : "Barra cheia + especial: ativa a Forma", _line);
        if (form && _test.FormActive) Row(scale, 68, "Especial de novo: chuva de socos e golpe final", _line);
        Row(scale, 92, "[1] trocar modo   [2] encher barra   [3] inimigos   [4] boss", _line);
    }

    private static void Row(float scale, float y, string text, GUIStyle style) => GUI.Label(new Rect(22 * scale, y * scale, 435 * scale, 32 * scale), text, style);
    private static string SizeName(AsuraFinisherSize size) => size == AsuraFinisherSize.Large ? "GRANDE" : size == AsuraFinisherSize.Medium ? "MÉDIO" : "PEQUENO";
}
