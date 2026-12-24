using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The 3D scene behind the title screen: Dante at his desk. <see cref="MainMenuUI"/> tells it which page is open;
/// it owns the pose, the camera and the monitor that breaks into scales. It never loads scenes nor reads input.
/// </summary>
/// <remarks>
/// A move is a layer over whatever is already playing. Asking for another page halfway adds a layer and the older ones keep
/// moving underneath, so an interruption never stops or jumps. The clock ignores the time scale.
/// </remarks>
public sealed class MainMenuStage : MonoBehaviour
{
    private enum Ease { Smooth, Hit, Pull }
    private struct Layer { public int pose; public float start, duration; public Ease ease; public bool stagger; }

    private const float MaximumStep = .05f, Settle = .12f, StreamStart = 2f;
    private const float TurnSeconds = 1.25f, WindUp = .25f, Hit = .14f, PunchPause = 4.5f;
    private const float Reach = .55f, Hold = .10f, Dive = .85f, Fall = .70f, Flash = .55f;

    [SerializeField] private MainMenuStageData _data;
    [SerializeField, Tooltip("Turns with the chair; Dante is its child.")] private Transform _rig;
    [SerializeField, Tooltip("Same order as the rotations of the poses.")] private Transform[] _bones;
    [SerializeField] private Transform _chair;
    [SerializeField] private GameObject _openHand, _closedHand;
    [SerializeField] private Camera _camera;
    [SerializeField] private MainMenuShards _shards;
    [Header("Luz do personagem: do monitor para o rosto")]
    [SerializeField] private Light _key;
    [SerializeField] private Vector3 _monitorAngles = new Vector3(28f, 180f, 0f), _faceAngles = new Vector3(8f, -33f, 0f);
    [SerializeField] private Color _monitorColor = new Color(.62f, .71f, 1f), _faceColor = new Color(.83f, .82f, 1f);
    [SerializeField, Min(0f)] private float _monitorIntensity = .5f, _faceIntensity = 1.1f;
    [Header("Clarão do fim da entrada")]
    [SerializeField] private Graphic _flash;

    private readonly List<Layer> _layers = new List<Layer>();
    private float[] _lead;
    private int _hips = -1, _spine = -1, _chest = -1, _head = -1;
    private int _home, _settings, _controls, _windUp, _reach, _dive, _inside, _end;
    private int _under;
    private float _clock, _nextPunch, _entryStart, _entryEnd;
    private bool _ready, _entering, _entered;
    private MainMenuUI.Page _page;
    private Action _onFinished;

    /// <summary>True from the start of the entry until its callback runs.</summary>
    public bool IsEntering => _entering;

    private void Awake() => Prepare();

    /// <summary>Moves Dante and the camera to the page. Safe to call again before the previous move ends.</summary>
    public void Show(MainMenuUI.Page page)
    {
        if (_entering || !Prepare()) return;
        if (page == MainMenuUI.Page.Quit) page = MainMenuUI.Page.Home;
        if (_entered) { Snap(page); return; } // The next scene did not open: back to the desk.
        if (page == _page) return;
        _page = page; DropPending();
        if (page != MainMenuUI.Page.Controls) { Push(PoseOf(page), 0f, TurnSeconds, Ease.Smooth, true); return; }
        Push(_windUp, 0f, TurnSeconds, Ease.Smooth, true); Push(_controls, TurnSeconds, Hit, Ease.Hit, false);
        _nextPunch = _clock + TurnSeconds + .6f;
    }

    /// <summary>Puts the page on stage at once.</summary>
    public void Snap(MainMenuUI.Page page)
    {
        if (!Prepare()) return;
        _page = page == MainMenuUI.Page.Quit ? MainMenuUI.Page.Home : page;
        _layers.Clear(); _under = PoseOf(_page); _entered = false; _nextPunch = _clock + PunchPause;
        Apply();
    }

    /// <summary>Plays Dante being pulled into the monitor, then calls <paramref name="onFinished"/> exactly once.</summary>
    /// <remarks>While it plays, a second call is ignored together with its callback.</remarks>
    public void PlayEntry(Action onFinished)
    {
        if (_entering) return;
        if (!isActiveAndEnabled || !Prepare()) { onFinished?.Invoke(); return; }
        if (_entered) Snap(MainMenuUI.Page.Home);
        _onFinished = onFinished; _entering = true; DropPending();
        bool seated = _page == MainMenuUI.Page.Home && _layers.Count == 0;
        float at = seated ? .65f : .9f;
        Push(_reach, 0f, at, Ease.Smooth, false); at += Hold;
        Push(_dive, at, Reach, Ease.Smooth, false); at += Reach;
        Push(_inside, at, Dive, Ease.Smooth, false); at += Dive;
        Push(_end, at, Fall, Ease.Pull, false); at += Fall;
        _entryStart = _clock; _entryEnd = _clock + at;
    }

    /// <summary>Ends the entry at once (the player pressed a key); the pending callback still runs, once.</summary>
    public void SkipEntry()
    {
        if (!_entering) return;
        _clock = _entryEnd; Apply(); FinishEntry();
    }

    private void FinishEntry()
    {
        _entering = false; _entered = true;
        var finished = _onFinished; _onFinished = null;
        finished?.Invoke();
    }

    private void LateUpdate()
    {
        if (!Prepare()) return;
        _clock += Mathf.Min(Time.unscaledDeltaTime, MaximumStep);
        if (!_entering && !_entered && _page == MainMenuUI.Page.Controls && _clock >= _nextPunch)
        {
            Push(_windUp, 0f, WindUp, Ease.Smooth, false); Push(_controls, WindUp, Hit, Ease.Hit, false);
            _nextPunch = _clock + PunchPause;
        }
        Apply();
        if (_entering && _clock >= _entryEnd) FinishEntry();
    }

    // ------------------------------------------------------------------ layers

    private void Push(int pose, float delay, float duration, Ease ease, bool stagger)
        => _layers.Add(new Layer { pose = pose, start = _clock + delay, duration = duration, ease = ease, stagger = stagger });

    private void DropPending() => _layers.RemoveAll(layer => layer.start > _clock);

    private void DropCovered()
    {
        for (int i = _layers.Count - 1; i >= 0; i--)
        {
            if (_clock < _layers[i].start + _layers[i].duration + Settle) continue;
            _under = _layers[i].pose; _layers.RemoveRange(0, i + 1); return;
        }
    }

    private float Weight(in Layer layer, float lead)
    {
        float x = Mathf.Clamp01((_clock - layer.start + (layer.stagger ? lead : 0f)) / layer.duration);
        return layer.ease == Ease.Smooth ? x * x * x * (x * (6f * x - 15f) + 10f) : x * x;
    }

    private float Blend(Func<MainMenuStageData.Pose, float> value, float lead)
    {
        float result = value(_data.poses[_under]);
        foreach (var layer in _layers) result = Mathf.Lerp(result, value(_data.poses[layer.pose]), Weight(layer, lead));
        return result;
    }

    private static readonly Func<MainMenuStageData.Pose, float> Turn = pose => pose.turn, Open = pose => pose.open, Pull = pose => pose.pull,
        Lens = pose => pose.lens, Shift = pose => pose.shift, Face = pose => pose.face;

    // ------------------------------------------------------------------ stage

    private void Apply()
    {
        DropCovered();
        var under = _data.poses[_under];
        Vector3 hips = under.hips, chair = under.chair, eye = under.camera; Quaternion chairTurn = under.chairTurn, look = Look(under); bool open = under.openHand;
        foreach (var layer in _layers)
        {
            var pose = _data.poses[layer.pose]; float body = Weight(layer, 0f), seat = Weight(layer, .05f), view = Weight(layer, -.04f);
            hips = Vector3.Lerp(hips, pose.hips, body); chair = Vector3.Lerp(chair, pose.chair, body); chairTurn = Quaternion.Slerp(chairTurn, pose.chairTurn, seat);
            eye = Vector3.Lerp(eye, pose.camera, view); look = Quaternion.Slerp(look, Look(pose), view);
            if (body >= .55f) open = pose.openHand;
        }
        _rig.localRotation = Quaternion.Euler(0f, Blend(Turn, .05f), 0f);
        _chair.localPosition = chair; _chair.localRotation = chairTurn;
        for (int i = 0; i < _bones.Length; i++)
        {
            Quaternion rotation = under.bones[i];
            foreach (var layer in _layers) rotation = Quaternion.Slerp(rotation, _data.poses[layer.pose].bones[i], Weight(layer, _lead[i]));
            _bones[i].localRotation = rotation;
        }
        _bones[_hips].position = _rig.TransformPoint(hips);
        Breathe();
        if (_openHand.activeSelf != open) _openHand.SetActive(open);
        if (_closedHand.activeSelf == open) _closedHand.SetActive(!open);

        _camera.transform.SetPositionAndRotation(transform.TransformPoint(eye), transform.rotation * look);
        _camera.focalLength = Blend(Lens, -.04f); _camera.lensShift = new Vector2(Blend(Shift, -.04f), 0f);

        float face = Blend(Face, -.04f);
        _key.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(_monitorAngles), Quaternion.Euler(_faceAngles), face);
        _key.color = Color.Lerp(_monitorColor, _faceColor, face); _key.intensity = Mathf.Lerp(_monitorIntensity, _faceIntensity, face);

        _shards.Evaluate(StreamStart + _clock, Blend(Open, 0f), Blend(Pull, 0f));
        float flash = _entered ? 1f : _entering ? Mathf.Clamp01((_clock - (_entryEnd - Flash)) / (Flash - .08f)) : 0f;
        var tint = _flash.color; tint.a = flash * flash * (3f - 2f * flash); _flash.color = tint; _flash.enabled = tint.a > 0f;
    }

    private void Breathe()
    {
        float amount = _entering ? 1f - Mathf.Clamp01((_clock - _entryStart) / .3f) : _entered ? 0f : 1f;
        if (amount <= 0f) return;
        var chest = Quaternion.AngleAxis(.9f * Mathf.Sin(_clock * 2.1f) * amount, _rig.right);
        _bones[_spine].rotation = chest * _bones[_spine].rotation; _bones[_chest].rotation = chest * _bones[_chest].rotation;
        _bones[_head].rotation = Quaternion.AngleAxis(1.6f * Mathf.Sin(_clock * 1.3f) * amount, _rig.up) * _bones[_head].rotation;
    }

    private static Quaternion Look(in MainMenuStageData.Pose pose) => Quaternion.LookRotation(pose.target - pose.camera, Vector3.up);

    // ------------------------------------------------------------------ setup

    private int PoseOf(MainMenuUI.Page page) => page == MainMenuUI.Page.Settings ? _settings : page == MainMenuUI.Page.Controls ? _controls : _home;

    // MainMenuUI may ask for a page before this Awake runs.
    private bool Prepare()
    {
        if (_ready) return true;
        if (!_data || !_rig || !_chair || !_openHand || !_closedHand || !_camera || !_shards || !_key || !_flash || _bones == null || _bones.Length == 0) return false;
        int Find(string pose) => Array.FindIndex(_data.poses, p => p.name == pose);
        _home = Find("Principal"); _settings = Find("Configuracoes"); _controls = Find("Controles"); _windUp = Find("Recuo");
        _reach = Find("Entrada1"); _dive = Find("Entrada2"); _inside = Find("Entrada3"); _end = Find("Fim");
        if (Mathf.Min(_home, _settings, _controls, _windUp, _reach, _dive, _inside, _end) < 0) { Debug.LogError("Main menu stage data is incomplete.", this); enabled = false; return false; }
        _lead = new float[_bones.Length];
        for (int i = 0; i < _bones.Length; i++)
        {
            string bone = _bones[i].name;
            if (bone == "Hips") _hips = i; else if (bone == "Spine") _spine = i; else if (bone == "Chest") _chest = i; else if (bone == "Head") _head = i;
            // The head leads the turn and the hands arrive last.
            _lead[i] = bone == "Neck" || bone == "Head" ? .07f : bone.Contains("LowerArm") ? -.05f : bone.Contains("Leg") || bone.Contains("Foot") ? .03f
                : bone.Contains("Hand") || bone.Contains("Thumb") || bone.Contains("Index") || bone.Contains("Middle") || bone.Contains("Ring") || bone.Contains("Little") ? -.09f : 0f;
        }
        if (Mathf.Min(_hips, _spine, _chest, _head) < 0) { Debug.LogError("Main menu stage is missing a bone.", this); enabled = false; return false; }
        _camera.usePhysicalProperties = true; _camera.sensorSize = new Vector2(36f, 20.25f); _camera.gateFit = Camera.GateFitMode.Overscan;
        _under = _home; _page = MainMenuUI.Page.Home; _ready = true;
        return true;
    }
}
