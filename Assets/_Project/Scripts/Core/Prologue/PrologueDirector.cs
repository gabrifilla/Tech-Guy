using System;
using System.Collections;
using System.Collections.Generic;
using TechGuy.Cameras;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Prólogo narrativo (Etapa 4c). Drives the story opening scene by scene, following Docs/plano/ROTEIRO_PROLOGO.md:
/// 0 crunch panels → 1 wake up in the broken build → 2 no weapon, dash → 3 the object and the fusion with Ico →
/// 4 first fight (basic, Q/E/R, Heavy telegraph, Asura) → 5 the eraser and the escape → portal to the Nexus, which
/// plays cena 6 on arrival (<see cref="PrologueHandoff"/>). Texts live in <see cref="PrologueScript"/>.
/// The scene layout is authored by PrologueSceneBuilder; this component only owns the flow.
/// </summary>
public sealed class PrologueDirector : MonoBehaviour
{
    public enum Phase { Crunch, WakeUp, NoWeapon, Chamber, Fusion, Wave1, Wave2, Wave3, Eraser, Escape, Leaving }

    [Header("Player and camera")]
    [SerializeField] private PlayerActor _player;
    [SerializeField] private TG_TopDown_Camera _camera;
    [Header("Cena 1 — despertar")]
    [SerializeField] private Transform _magentaWall;
    [SerializeField] private Transform _spawnLabel;
    [SerializeField] private Transform _brokenFloor;
    [SerializeField] private GameObject _door1;
    [Header("Cena 2/4 — arena")]
    [SerializeField] private Vector3 _arenaCenter = new Vector3(0, 0, 19);
    [SerializeField] private Vector2 _arenaSize = new Vector2(18, 22);
    [SerializeField] private Transform[] _arenaSpawns;
    [SerializeField] private GameObject _chamberLight;
    [SerializeField, Tooltip("x below this = inside the chamber (west of the arena).")] private float _chamberEntryX = -11f;
    [SerializeField, Tooltip("x above this = back in the arena after the fusion.")] private float _arenaReturnX = -8f;
    [Header("Cena 3 — o objeto")]
    [SerializeField] private PrologueMysteryObject _object;
    [Header("Cena 5 — apagador e fuga")]
    [SerializeField] private GameObject _door2;
    [SerializeField] private Transform _floorTiles;
    [SerializeField] private Material _erasedMaterial;
    [SerializeField] private GameObject _silhouette;
    [SerializeField] private Transform[] _corridorSpawns;
    [SerializeField] private Transform _portal;
    [Header("Inimigos (prefabs de arquétipo)")]
    [SerializeField] private GameObject _swarmPrefab;
    [SerializeField] private GameObject _gruntPrefab;
    [SerializeField] private GameObject _heavyPrefab;
    [Header("Saída")]
    [SerializeField] private string _lobbyScene = "Nexus";
    [SerializeField, Min(.5f)] private float _eraserSpeed = 3.2f;

    private CharControlScript _control;
    private AbilityHolder _abilities;
    private BreakerGauntletCombat _gauntlet;
    private PrologueOverlay _overlay;
    private GameObject _encounterRoot;
    private readonly List<Actor> _alive = new List<Actor>();
    private readonly HashSet<int> _usedSkills = new HashSet<int>();
    private bool _dashed, _leaving, _heavyHitJoke;
    private Actor _heavy;

    public Phase Current { get; private set; }
    public int AliveEnemies => _alive.Count;
    public event Action<Phase> PhaseChanged;

    public void Configure(PlayerActor player, TG_TopDown_Camera camera, Transform magentaWall, Transform spawnLabel, Transform brokenFloor,
        GameObject door1, Transform[] arenaSpawns, GameObject chamberLight, PrologueMysteryObject mysteryObject, GameObject door2,
        Transform floorTiles, Material erasedMaterial, GameObject silhouette, Transform[] corridorSpawns, Transform portal,
        GameObject swarm, GameObject grunt, GameObject heavy)
    {
        _player = player; _camera = camera; _magentaWall = magentaWall; _spawnLabel = spawnLabel; _brokenFloor = brokenFloor;
        _door1 = door1; _arenaSpawns = arenaSpawns; _chamberLight = chamberLight; _object = mysteryObject; _door2 = door2;
        _floorTiles = floorTiles; _erasedMaterial = erasedMaterial; _silhouette = silhouette; _corridorSpawns = corridorSpawns; _portal = portal;
        _swarmPrefab = swarm; _gruntPrefab = grunt; _heavyPrefab = heavy;
    }

    private void Awake()
    {
        if (!_player || !_camera || !_object || !_door1 || !_door2 || !_portal || !_floorTiles || !_silhouette || !_chamberLight ||
            !_swarmPrefab || !_gruntPrefab || !_heavyPrefab || _arenaSpawns == null || _arenaSpawns.Length == 0 ||
            !_player.TryGetComponent(out _control) || !_player.TryGetComponent(out _abilities))
        { Debug.LogError("Prologue requires player, camera, object, doors, portal, floor, silhouette, light, enemy prefabs and arena spawns.", this); enabled = false; return; }
        _player.TryGetComponent(out _gauntlet);
        if (!_player.GetComponent<PrologueSurvivalGuard>()) _player.gameObject.AddComponent<PrologueSurvivalGuard>();
        _abilities.AbilityUsed += OnAbilityUsed;
        _player.DamageReceived += OnPlayerDamaged;
        _silhouette.SetActive(false);
        _chamberLight.SetActive(false);
    }

    private void Start()
    {
        _overlay = PrologueOverlay.Create(transform);
        // The story teaches the Manopla, whatever the saved loadout says (the saved selection is not changed).
        var gauntlet = Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]);
        if (gauntlet && _player.CurrentWeapon != gauntlet) _player.EquipWeapon(gauntlet);
        _abilities.RefreshLoadout();
        _player.RestoreHealthToMax();
        _abilities.SetPrologueLocks(true, 0xF);
        SetWeaponVisible(false);
        StartCoroutine(Run());
    }

    private void OnDestroy()
    {
        if (_abilities) { _abilities.AbilityUsed -= OnAbilityUsed; _abilities.SetPrologueLocks(false, 0); }
        if (_player) _player.DamageReceived -= OnPlayerDamaged;
    }

    private void Enter(Phase phase) { Current = phase; PhaseChanged?.Invoke(phase); }

    // ------------------------------------------------------------------ flow
    private IEnumerator Run()
    {
        // Cena 0 — madrugada de crunch.
        Enter(Phase.Crunch);
        GameplayModal.Enter();
        yield return _overlay.PlayPanels(PrologueScript.CrunchPanels);
        yield return CameraDescend(1.6f);
        GameplayModal.Exit(_control);

        // Cena 1 — despertar.
        Enter(Phase.WakeUp);
        _overlay.Bark(PrologueScript.Dante, PrologueScript.WakeUp);
        _overlay.SetObjective(string.Format(PrologueScript.ObjectiveExplore, GamePreferences.MovementLabel));
        bool wall = false, label = false, floor = false;
        while (_player.transform.position.z < 8f)
        {
            if (!wall && Near(_magentaWall, 4f)) { wall = true; _overlay.Bark(PrologueScript.Dante, PrologueScript.MagentaWall); }
            else if (!label && Near(_spawnLabel, 3.5f)) { label = true; _overlay.Bark(PrologueScript.Dante, PrologueScript.SpawnLabel); }
            else if (!floor && Near(_brokenFloor, 4f)) { floor = true; _overlay.Bark(PrologueScript.Dante, PrologueScript.BrokenFloor); }
            if (_door1.activeSelf && Near(_door1.transform, 4.5f)) _door1.SetActive(false);
            yield return null;
        }

        // Cena 2 — sem arma.
        Enter(Phase.NoWeapon);
        Spawn(_gruntPrefab, ArenaSpawn(0));
        for (int i = 1; i <= 4; i++) Spawn(_swarmPrefab, ArenaSpawn(i));
        _overlay.Bark(PrologueScript.Dante, PrologueScript.FirstThreat);
        _overlay.SetObjective(string.Format(PrologueScript.ObjectiveDash, GamePreferences.BindingLabel(GameControl.Dash)));
        _chamberLight.SetActive(true);
        float hint = Time.time + 9f;
        bool lightObjective = false;
        while (_player.transform.position.x > _chamberEntryX)
        {
            if (_dashed && !lightObjective) { lightObjective = true; _overlay.SetObjective(PrologueScript.ObjectiveFindLight); }
            if (Time.time > hint && !_overlay.IsBarking) { hint = float.MaxValue; _overlay.Bark(PrologueScript.Dante, PrologueScript.FindExit); }
            yield return null;
        }
        ClearEnemies(); // they stop at the chamber door, as if they could not come in.

        // Cena 3 — o objeto.
        Enter(Phase.Chamber);
        _overlay.SetObjective(string.Format(PrologueScript.ObjectiveTouch, GamePreferences.BindingLabel(GameControl.Interact)));
        bool spoke = false;
        while (true)
        {
            if (!spoke && Near(_object.transform, 5f)) { spoke = true; _overlay.Bark(PrologueScript.Dante, PrologueScript.NearObject); }
            if (Near(_object.transform, 2.6f) && GamePreferences.WasPressed(GameControl.Interact)) break;
            yield return null;
        }
        yield return Fusion();

        // Cena 4 — primeira luta.
        _abilities.SetPrologueLocks(false, 0xF);
        _overlay.SetObjective("Volte para a sala e lute");
        while (_player.transform.position.x < _arenaReturnX) yield return null;
        yield return Wave1();
        yield return Wave2();
        yield return Wave3();
        yield return _overlay.WaitForBarks(5f);
        yield return Talk(PrologueScript.AfterFight);
        _player.RestoreHealthToMax(); // the escape is a chase, not a second fight at 30% HP

        // Cena 5 — o apagador.
        yield return EraserReveal();
        yield return Escape();
    }

    private IEnumerator Fusion()
    {
        Enter(Phase.Fusion);
        _overlay.SetObjective("");
        yield return _overlay.WaitForBarks(4f); // let Dante finish his sentence before the cutscene takes over
        _overlay.ClearBark();
        GameplayModal.Enter();
        _overlay.SetLetterbox(true);
        Transform hand = _player.HandTransform ? _player.HandTransform : _player.transform;
        Animator animator = _player.GetComponent<Animator>();
        Transform head = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (!head) head = _player.transform;
        _camera.enabled = false;
        // Dante faces the object, and the camera stands on his right side (the gauntlet hand), in front of him,
        // so both the fist and his face are in frame (playtest 13/11: nobody saw that Ico is the gauntlet).
        Vector3 toObject = _object.transform.position - _player.transform.position; toObject.y = 0;
        if (toObject.sqrMagnitude > .01f) _player.transform.rotation = Quaternion.LookRotation(toObject);
        Vector3 right = _player.transform.right, forward = _player.transform.forward;
        Vector3 focus = _player.transform.position + Vector3.up * 1.2f;
        Vector3 from = _camera.transform.position, close = focus + right * 2.4f + forward * 1.8f + Vector3.up * 1.3f;
        for (float t = 0; t < .8f; t += Time.unscaledDeltaTime)
        { _camera.transform.position = Vector3.Lerp(from, close, Mathf.SmoothStep(0, 1, t / .8f)); _camera.transform.LookAt(focus); yield return null; }
        // The object grabs the hand; wires climb the arm to the head. The camera shakes with the pain,
        // unless the player turned screen shake off: then it holds still for the same time.
        IEnumerator fuse = _object.Fuse(hand, head, 2.4f);
        float shake = 0;
        while (fuse.MoveNext())
        {
            shake += Time.unscaledDeltaTime;
            float amount = Mathf.Lerp(.02f, .16f, Mathf.Clamp01(shake / 2.4f));
            _camera.transform.position = GamePreferences.ScreenShake ? close + UnityEngine.Random.insideUnitSphere * amount : close;
            _camera.transform.LookAt(focus);
            yield return fuse.Current;
        }
        // Pain beat: it hurts on screen first, so Ico's "isso doeu em você ou em mim?" lands.
        IEnumerator pain = _overlay.Pain(PrologueScript.PainShouts, .75f);
        while (pain.MoveNext())
        {
            _camera.transform.position = GamePreferences.ScreenShake ? close + UnityEngine.Random.insideUnitSphere * .18f : close;
            _camera.transform.LookAt(focus);
            yield return pain.Current;
        }
        yield return _overlay.FlashWords(PrologueScript.FusionFlashes, .55f);
        // Reveal: the object is now the gauntlet. Push in on the fist while Ico's eye flares.
        SetWeaponVisible(true);
        _player.RestoreHealthToMax();
        var glow = hand.GetComponentInChildren<IcoGauntletGlow>(true);
        if (glow) glow.Awaken(2.5f);
        StartCoroutine(_overlay.Fade(1, 0, .8f, Color.white));
        Vector3 fist = hand.position;
        Vector3 macro = fist + right * 1.0f + forward * .6f + Vector3.up * .5f;
        for (float t = 0; t < 1.8f; t += Time.unscaledDeltaTime)
        {
            _camera.transform.position = Vector3.Lerp(close, macro, Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 1.2f)));
            _camera.transform.LookAt(fist);
            yield return null;
        }
        // Hold a framing where the fist and Dante's face are both visible for the conversation.
        // The dialogue box covers the bottom third: aim below the fist so fist and face sit in the upper part.
        Vector3 talk = focus + right * 2.8f + forward * 2.6f + Vector3.up * .5f;
        Vector3 talkLook = fist + Vector3.up * .3f;
        for (float t = 0; t < .6f; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0, 1, t / .6f);
            _camera.transform.position = Vector3.Lerp(macro, talk, k);
            _camera.transform.LookAt(Vector3.Lerp(fist, talkLook, k));
            yield return null;
        }
        GameplayModal.Exit(_control);
        yield return Talk(PrologueScript.FusionTalk);
        _camera.enabled = true;
        _overlay.SetLetterbox(false);
    }

    private IEnumerator Wave1()
    {
        Enter(Phase.Wave1);
        _overlay.SetObjective(string.Format(PrologueScript.ObjectiveBasic, GamePreferences.BindingLabel(GameControl.Primary)));
        _overlay.Bark(PrologueScript.Ico, PrologueScript.Wave1Start, 6f);
        for (int i = 0; i < 4; i++) Spawn(_swarmPrefab, ArenaSpawn(i));
        while (_alive.Count > 0) yield return null;
        _overlay.Bark(PrologueScript.Ico, PrologueScript.Wave1Done, 5f);
        yield return new WaitForSeconds(2f);
    }

    private IEnumerator Wave2()
    {
        Enter(Phase.Wave2);
        for (int i = 0; i < 3; i++) Spawn(_gruntPrefab, ArenaSpawn(i));
        for (int i = 3; i < 6; i++) Spawn(_swarmPrefab, ArenaSpawn(i));
        string[] lines = { PrologueScript.SkillAdvance, PrologueScript.SkillFlurry, PrologueScript.SkillShock };
        GameControl[] keys = { GameControl.Skill1, GameControl.Skill2, GameControl.Skill3 };
        for (int skill = 0; skill < 3; skill++)
        {
            // Only the skill being taught (and the ones already taught) are usable; Asura waits for wave 3.
            int locked = 0x8; for (int later = skill + 1; later < 3; later++) locked |= 1 << later;
            _abilities.SetPrologueLocks(false, locked);
            _overlay.SetObjective(string.Format(PrologueScript.ObjectiveSkill, GamePreferences.BindingLabel(keys[skill])));
            _overlay.Bark(PrologueScript.Ico, lines[skill], 5f);
            float reminder = Time.time + 12f;
            while (!_usedSkills.Contains(skill))
            {
                if (_alive.Count == 0) for (int i = 0; i < 3; i++) Spawn(_swarmPrefab, ArenaSpawn(i)); // keep something to hit
                if (Time.time > reminder) { reminder = float.MaxValue; _overlay.Bark(PrologueScript.Ico, PrologueScript.SkillReminder); }
                yield return null;
            }
        }
        _overlay.SetObjective("Termine a sala");
        while (_alive.Count > 0) yield return null;
        yield return new WaitForSeconds(1.5f);
    }

    private IEnumerator Wave3()
    {
        Enter(Phase.Wave3);
        _heavy = Spawn(_heavyPrefab, ArenaSpawn(0));
        for (int i = 1; i <= 4; i++) Spawn(_swarmPrefab, ArenaSpawn(i));
        _overlay.SetObjective(PrologueScript.ObjectiveHeavy);
        _overlay.Bark(PrologueScript.Ico, PrologueScript.HeavyArrives, 5f);
        float telegraphLine = Time.time + 6f;
        bool asuraTaught = false;
        if (!_gauntlet) _player.TryGetComponent(out _gauntlet); // added at runtime by the weapon setup, after our Awake
        while (_alive.Count > 0)
        {
            if (Time.time > telegraphLine) { telegraphLine = float.MaxValue; _overlay.Bark(PrologueScript.Ico, PrologueScript.HeavyTelegraph, 5f); }
            if (!asuraTaught && _heavy && _gauntlet)
            {
                // Teach Asura on the Heavy: top the meter up once he is hurt, so nobody misses the lesson.
                if (_gauntlet.Energy < AsuraMomentum.Maximum && _heavy.health < _heavy.maxHealth * .6f)
                    _gauntlet.AddAsuraEnergy(AsuraMomentum.Maximum - _gauntlet.Energy);
                if (_gauntlet.Energy >= AsuraMomentum.Maximum)
                {
                    asuraTaught = true;
                    _abilities.SetPrologueLocks(false, 0);
                    _overlay.SetObjective(string.Format(PrologueScript.ObjectiveAsura, GamePreferences.BindingLabel(GameControl.Move)));
                    _overlay.Bark(PrologueScript.Ico, PrologueScript.AsuraReady, 6f);
                }
            }
            yield return null;
        }
        _abilities.SetPrologueLocks(false, 0);
        _heavy = null;
        _overlay.SetObjective("");
        yield return new WaitForSeconds(1.2f);
    }

    private IEnumerator EraserReveal()
    {
        Enter(Phase.Eraser);
        GameplayModal.Enter();
        _overlay.SetLetterbox(true);
        _door2.SetActive(false);
        _silhouette.SetActive(true);
        _camera.enabled = false;
        // The room he woke up in disappears first, opening the view to the void behind it.
        float southEdge = _arenaCenter.z - _arenaSize.y * .5f;
        EraseRowsBehind(southEdge + 2.5f);
        Vector3 start = _camera.transform.position;
        Vector3 look = _silhouette.transform.position + Vector3.up * 8f;
        Vector3 shot = new Vector3(look.x, 7f, southEdge + 4f);
        for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime)
        {
            _camera.transform.position = Vector3.Lerp(start, shot, Mathf.SmoothStep(0, 1, t / 1.4f));
            _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, Quaternion.LookRotation(look - _camera.transform.position), Mathf.Clamp01(t / 1.4f));
            EraseRowsBehind(southEdge + 2.5f); // second pass: grid → gone
            yield return null;
        }
        GameplayModal.Exit(_control);
        yield return Talk(PrologueScript.EraserTalk);
        _camera.enabled = true;
        _overlay.SetLetterbox(false);
    }

    private IEnumerator Escape()
    {
        Enter(Phase.Escape);
        _overlay.SetObjective(PrologueScript.ObjectiveRun);
        _overlay.Bark(PrologueScript.Ico, PrologueScript.RunBark, 4f);
        if (_corridorSpawns != null) foreach (var point in _corridorSpawns) if (point) Spawn(_swarmPrefab, point.position);
        float front = _arenaCenter.z - _arenaSize.y * .5f;
        while (!Near(_portal, 2.2f))
        {
            // The eraser advances but never reaches the player: it is a threat, not a death trap.
            front = Mathf.Min(front + _eraserSpeed * Time.deltaTime, _player.transform.position.z - 3f);
            EraseRowsBehind(front);
            yield return null;
        }
        Enter(Phase.Leaving);
        ClearEnemies();
        yield return _overlay.WaitForBarks(4f);
        yield return Talk(new[] { new PrologueScript.Line(PrologueScript.Dante, PrologueScript.PortalQuestion), new PrologueScript.Line(PrologueScript.Ico, PrologueScript.PortalAnswer) });
        Leave();
    }

    private void Leave()
    {
        if (_leaving) return;
        if (!Application.CanStreamedLevelBeLoaded(_lobbyScene))
        { Debug.LogError("Prologue destination is missing from Build Settings: " + _lobbyScene, this); return; }
        _leaving = true;
        GamePreferences.MarkTutorialSeen();
        PrologueHandoff.ExpectNexusArrival();
        StartCoroutine(FadeAndLoad());
    }

    private IEnumerator FadeAndLoad()
    {
        yield return _overlay.Fade(0, 1, .9f, Color.white);
        SceneManager.LoadSceneAsync(_lobbyScene);
    }

    // ------------------------------------------------------------------ helpers
    private IEnumerator Talk(PrologueScript.Line[] lines)
    {
        var glow = _player.HandTransform ? _player.HandTransform.GetComponentInChildren<IcoGauntletGlow>() : null;
        foreach (var line in lines)
        {
            bool closed = false, skipped = false;
            // Ico speaks from the fist: her eye flares on each of her lines.
            if (glow && (line.Speaker == PrologueScript.Ico || line.Speaker == PrologueScript.IcoUnnamed)) glow.Awaken(1.2f);
            DialoguePanel.Show(line.Speaker, new[] { line.Text }, () =>
            {
                closed = true;
                skipped = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            }, _control);
            while (!closed) yield return null;
            if (skipped) yield break; // Esc skips the rest of the cutscene.
        }
    }

    private IEnumerator CameraDescend(float duration)
    {
        _camera.enabled = false;
        Vector3 focus = _player.transform.position;
        Vector3 end = focus + new Vector3(0, 9f, -10f), start = focus + new Vector3(0, 24f, -4f);
        StartCoroutine(_overlay.Fade(1, 0, duration, Color.black));
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        { _camera.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, t / duration)); _camera.transform.LookAt(focus); yield return null; }
        _camera.enabled = true;
    }

    private Actor Spawn(GameObject prefab, Vector3 position)
    {
        if (!_encounterRoot)
        {
            _encounterRoot = new GameObject("Prologue encounter");
            _encounterRoot.transform.SetParent(transform, false);
            _encounterRoot.AddComponent<SwarmAttackCoordinator>().ConfigureCapacity(5);
        }
        GameObject instance = Instantiate(prefab, position, Quaternion.LookRotation(Vector3.back), _encounterRoot.transform);
        instance.SetActive(false);
        if (instance.TryGetComponent<CoinDrop>(out var drop)) Destroy(drop); // nothing to collect in the story opening
        if (instance.TryGetComponent<EnemyAI>(out var ai)) { ai.player = _player.transform; ai.ConfigureEncounterBounds(_arenaCenter, _arenaSize); }
        (instance.GetComponent<CombatReactionController>() ?? instance.AddComponent<CombatReactionController>()).ConfigureRank(EnemyRank.Normal);
        Actor actor = instance.GetComponent<Actor>();
        if (actor) { _alive.Add(actor); actor.Died += OnEnemyDied; }
        instance.SetActive(true);
        return actor;
    }

    private void OnEnemyDied(Actor actor) { if (actor) actor.Died -= OnEnemyDied; _alive.Remove(actor); }

    private void ClearEnemies()
    {
        foreach (var actor in _alive) if (actor) { actor.Died -= OnEnemyDied; Destroy(actor.gameObject); }
        _alive.Clear();
    }

    private Vector3 ArenaSpawn(int index) => _arenaSpawns[index % _arenaSpawns.Length].position;

    private bool Near(Transform target, float radius)
    {
        if (!target) return false;
        Vector3 offset = _player.transform.position - target.position; offset.y = 0;
        return offset.sqrMagnitude < radius * radius;
    }

    private void EraseRowsBehind(float z)
    {
        foreach (Transform tile in _floorTiles)
        {
            if (tile.position.z > z) continue;
            var renderer = tile.GetComponent<Renderer>();
            if (!renderer || !renderer.enabled) continue;
            if (tile.GetComponent<TMPro.TMP_Text>()) { renderer.enabled = false; continue; } // debug labels just vanish
            // Two-step erase: the tile turns into an empty grid, then vanishes a few metres later.
            if (renderer.sharedMaterial != _erasedMaterial && _erasedMaterial) renderer.sharedMaterial = _erasedMaterial;
            else if (tile.position.z < z - 3f || !_erasedMaterial) renderer.enabled = false;
        }
    }

    private void SetWeaponVisible(bool visible)
    {
        if (!_player.HandTransform) return;
        foreach (var renderer in _player.HandTransform.GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
        foreach (var light in _player.HandTransform.GetComponentsInChildren<Light>(true)) light.enabled = visible;
    }

    private void OnAbilityUsed(int index)
    {
        if (index == 4 && !_dashed && Current == Phase.NoWeapon) { _dashed = true; _overlay.Bark(PrologueScript.Dante, PrologueScript.AfterDash); }
        if (index >= 0 && index < 3) _usedSkills.Add(index);
    }

    private void OnPlayerDamaged(Actor actor, float damage)
    {
        if (Current == Phase.Wave3 && !_heavyHitJoke && damage >= 20f && _heavy && _heavy.health > 0)
        { _heavyHitJoke = true; _overlay.Bark(PrologueScript.Ico, PrologueScript.HeavyHit); }
    }
}
