using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Review scene for the new Dante model: equips the Manopla as it ships, spawns common enemies and swaps the visual in
/// place. Both visuals are skinned to the same skeleton, so animation, sockets and damage are the same in either one.
/// </summary>
[DisallowMultipleComponent]
public sealed class DanteTestArena : MonoBehaviour
{
    public const Key ToggleKey = Key.Digit1, EnemiesKey = Key.Digit2, ClearKey = Key.Digit3;

    [SerializeField] private PlayerActor _player;
    [SerializeField] private WeaponScript _gauntlet;
    [SerializeField] private GameObject _common;
    [SerializeField] private Vector3[] _spots;
    [SerializeField] private Vector2 _arenaSize;
    [Tooltip("Partes do Dante novo, sem a Ico aberta.")]
    [SerializeField] private Renderer[] _newVisual;
    [Tooltip("Partes do visual atual que o jogo mostra hoje.")]
    [SerializeField] private Renderer[] _oldVisual;
    [SerializeField] private bool _showNew = true;

    private GameObject _root;
    private GUIStyle _style;

    public bool ShowingNew => _showNew;

    public void Configure(PlayerActor player, WeaponScript gauntlet, GameObject common, Vector3[] spots, Vector2 size, Renderer[] newVisual, Renderer[] oldVisual)
    {
        _player = player; _gauntlet = gauntlet; _common = common; _spots = spots; _arenaSize = size;
        _newVisual = newVisual; _oldVisual = oldVisual; Show(_showNew);
    }

    private void OnEnable() => _player.Died += OnPlayerDied;
    private void OnDisable() { if (_player) _player.Died -= OnPlayerDied; }

    private void Start() { _player.EquipWeapon(_gauntlet); Show(_showNew); SpawnGroup(); }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || _player.IsDead || Time.timeScale <= 0f) return;
        if (keyboard[ToggleKey].wasPressedThisFrame) Show(!_showNew);
        if (keyboard[EnemiesKey].wasPressedThisFrame) SpawnGroup();
        if (keyboard[ClearKey].wasPressedThisFrame) Clear();
    }

    public void Show(bool showNew)
    {
        _showNew = showNew;
        foreach (var part in _newVisual) part.enabled = showNew;
        foreach (var part in _oldVisual) part.enabled = !showNew;
        // The new Dante already wears Ico; the gray-box gauntlet would be a second one on the same hand.
        if (!_player.HandTransform) return;
        // All of them: on equip the previous instance is still there until the end of the frame.
        foreach (var held in _player.HandTransform.GetComponentsInChildren<IcoGauntletGlow>(true))
        {
            foreach (var part in held.GetComponentsInChildren<Renderer>(true)) part.enabled = !showNew;
            foreach (var glow in held.GetComponentsInChildren<Light>(true)) glow.enabled = !showNew;
        }
    }

    public void Clear() { if (_root) { _root.SetActive(false); Destroy(_root); } _root = null; }

    public void SpawnGroup()
    {
        Clear();
        // Set up under an inactive root, as the run does, then everything wakes together.
        _root = new GameObject("Inimigos do teste"); _root.transform.SetParent(transform, false); _root.SetActive(false);
        _root.AddComponent<SwarmAttackCoordinator>().ConfigureCapacity(2);
        foreach (var spot in _spots)
        {
            var enemy = Instantiate(_common, spot, Quaternion.LookRotation(Vector3.back), _root.transform);
            if (enemy.TryGetComponent(out EnemyAI ai)) { ai.player = _player.transform; ai.ConfigureEncounterBounds(Vector3.zero, _arenaSize); }
            if (!enemy.TryGetComponent(out CombatReactionController reaction)) reaction = enemy.AddComponent<CombatReactionController>();
            reaction.ConfigureRank(EnemyRank.Normal);
            enemy.SetActive(true);
        }
        _player.RestoreHealthToMax();
        _root.SetActive(true);
        // Actors add their own drop when they wake: removed so no kill of the test touches the wallet.
        foreach (var drop in _root.GetComponentsInChildren<CoinDrop>(true)) DestroyImmediate(drop);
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
        if (Event.current.type != EventType.Repaint) return;
        float scale = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
        _style ??= new GUIStyle(GUI.skin.label);
        _style.fontSize = Mathf.RoundToInt(16 * scale); _style.normal.textColor = Color.white;
        var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, .6f);
        GUI.DrawTexture(new Rect(12 * scale, 12 * scale, 420 * scale, 62 * scale), Texture2D.whiteTexture); GUI.color = old;
        GUI.Label(new Rect(22 * scale, 16 * scale, 400 * scale, 28 * scale), _showNew ? "VISUAL: DANTE NOVO" : "VISUAL: ATUAL", _style);
        GUI.Label(new Rect(22 * scale, 42 * scale, 400 * scale, 28 * scale), "[1] trocar visual   [2] inimigos   [3] limpar", _style);
    }
}
