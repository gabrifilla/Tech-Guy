using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>How much of a dock exists: loose blocks far away, blocks gathering with the light on, or walkable ground.</summary>
public enum NexusDockState { Absent, Signal, Mounted }

[Serializable]
public struct NexusDockPose
{
    public Vector3 Position;
    public Quaternion Rotation;
    [Tooltip("Zero esconde a peça.")] public float Scale;

    public NexusDockPose(Vector3 position, Quaternion rotation, float scale = 1f) { Position = position; Rotation = rotation; Scale = scale; }
}

/// <summary>One chunk of the dock (a floor block, a bridge plank, the console) and where it rests in each state, in dock space.</summary>
[Serializable]
public sealed class NexusDockPiece
{
    public Transform Part;
    public NexusDockPose Absent, Signal, Mounted;
    [Range(0f, 1f), Tooltip("Vez da peça na montagem: 0 encaixa primeiro, 1 por último.")] public float Order;

    public NexusDockPose Pose(NexusDockState state) =>
        state == NexusDockState.Absent ? Absent : state == NexusDockState.Signal ? Signal : Mounted;
}

/// <summary>
/// A dock of the Nexus that builds itself out of loose blocks when its resident is rescued. Everything it needs is
/// serialized here, so a new dock is a new object and never a change to the plaza. The NavMesh is baked with the dock
/// mounted; while it is not, the barrier (collider plus carving obstacles) closes it. Scaled time: pause holds it.
/// </summary>
public sealed class NexusDock : MonoBehaviour
{
    private const float LandAt = .74f; // share of a piece's flight before it touches; the rest is the hop

    [SerializeField] private NexusDockState _initialState = NexusDockState.Absent;
    [SerializeField] private NexusDockPiece[] _pieces = Array.Empty<NexusDockPiece>();

    [Header("Passagem")]
    [SerializeField, Tooltip("Colisores do piso, trilho e móveis: só valem com a doca montada.")] private GameObject _ground;
    [SerializeField, Tooltip("Fecha a abertura da praça e recorta o NavMesh enquanto a doca não está montada.")] private GameObject _barrier;
    [SerializeField, Tooltip("Retângulos (x, z, largura, fundura) da ponte e do piso, no espaço da doca.")] private Rect[] _footprint = Array.Empty<Rect>();
    [SerializeField] private NavMeshAgent _player;
    [SerializeField, Tooltip("Para onde o jogador volta se a doca se desmonta com ele em cima.")] private Transform _returnPoint;

    [Header("Luz (ausente, sinal, montada)")]
    [SerializeField] private Light _light;
    [SerializeField] private Vector3 _lightIntensity = new Vector3(0f, 9f, 16f);
    [SerializeField, Tooltip("Materiais emissivos só desta doca; acendem junto com ela.")] private Material[] _glow = Array.Empty<Material>();
    [SerializeField] private Vector3 _glowLevel = new Vector3(0f, .45f, 1f);

    [Header("Pulso elétrico")]
    [SerializeField, Tooltip("Caminho do pulso, da praça até a doca, no espaço da doca.")] private Vector3[] _pulsePath = Array.Empty<Vector3>();
    [SerializeField] private Transform _pulseHead;
    [SerializeField] private LineRenderer _pulseArc;
    [SerializeField, Min(.05f)] private float _pulseSeconds = .5f;

    [Header("Tempo")]
    [SerializeField, Min(.1f)] private float _signalSeconds = 1.3f;
    [SerializeField, Min(.1f)] private float _mountSeconds = 2.5f;
    [SerializeField, Min(.1f)] private float _dismountSeconds = 1.3f;
    [SerializeField, Min(.05f)] private float _flightSeconds = .6f;
    [SerializeField, Min(0f)] private float _hop = .16f;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseId = Shader.PropertyToID("_BaseColor");

    private NexusDockPose[] _from = Array.Empty<NexusDockPose>();
    private bool[] _landed = Array.Empty<bool>();
    private Material[] _glowRuntime = Array.Empty<Material>();
    private Color[] _glowEmission = Array.Empty<Color>(), _glowBase = Array.Empty<Color>();
    private float _elapsed, _duration, _lightFrom, _lightNow, _glowFrom, _glowNow, _kick, _drift, _arcRefresh;
    private int _lastStarted;
    private bool _pulsing;

    /// <summary>The state asked for. While <see cref="IsTransitioning"/>, the blocks are still on their way to it.</summary>
    public NexusDockState State { get; private set; }
    public bool IsTransitioning { get; private set; }
    /// <summary>The bridge holds: only true once the last block has landed.</summary>
    public bool IsWalkable { get; private set; }
    public float MountSeconds => _mountSeconds;
    public Vector3 ReturnPoint => _returnPoint ? _returnPoint.position : transform.position;

    /// <summary>Raised when a state is asked for and again when its blocks come to rest.</summary>
    public event Action<NexusDock> Changed;

    public void Configure(NexusDockPiece[] pieces, GameObject ground, GameObject barrier, Rect[] footprint, NavMeshAgent player, Transform returnPoint)
    { _pieces = pieces; _ground = ground; _barrier = barrier; _footprint = footprint; _player = player; _returnPoint = returnPoint; }

    public void ConfigureLook(Light glow, Material[] materials, Vector3[] pulsePath, Transform pulseHead, LineRenderer pulseArc)
    { _light = glow; _glow = materials; _pulsePath = pulsePath; _pulseHead = pulseHead; _pulseArc = pulseArc; }

    // Domain and scene reload are off in this project: nothing may be assumed fresh here.
    private void Awake()
    {
        Changed = null; _kick = _drift = _arcRefresh = 0f;
        OwnGlowMaterials();
        SetState(_initialState, false);
    }

    private void OnDestroy() { foreach (var material in _glowRuntime) if (material) Destroy(material); }

    public void SetState(NexusDockState state, bool animate)
    {
        if (animate && state == State) return;
        if (_from.Length != _pieces.Length) { _from = new NexusDockPose[_pieces.Length]; _landed = new bool[_pieces.Length]; }
        // The floor goes away before the blocks move, so whoever is on it leaves first.
        if (state != NexusDockState.Mounted) { ReturnPlayer(); SetWalkable(false); }
        State = state;
        _elapsed = 0f; _lastStarted = -1; _lightFrom = _lightNow; _glowFrom = _glowNow;
        _duration = state == NexusDockState.Mounted ? _mountSeconds : state == NexusDockState.Signal ? _signalSeconds : _dismountSeconds;
        for (int i = 0; i < _pieces.Length; i++)
        {
            var part = _pieces[i].Part;
            _from[i] = new NexusDockPose(part.localPosition, part.localRotation, part.gameObject.activeSelf ? part.localScale.x : 0f);
            _landed[i] = false;
        }
        IsTransitioning = true; enabled = true;
        ShowPulse(animate && state == NexusDockState.Mounted);
        if (!animate) Finish();
        Changed?.Invoke(this);
    }

    private void Update()
    {
        float delta = Time.deltaTime;
        if (delta <= 0f) return;
        _kick = Mathf.MoveTowards(_kick, 0f, delta * 4f);
        if (IsTransitioning) Advance(delta);
        else if (State != NexusDockState.Mounted) Drift(delta);
        Shine();
        if (State == NexusDockState.Mounted && !IsTransitioning && _kick <= 0f) enabled = false; // nothing left to move
    }

    private void Advance(float delta)
    {
        _elapsed += delta;
        bool mounting = State == NexusDockState.Mounted;
        float lead = mounting ? _pulseSeconds * .8f : 0f, window = Mathf.Max(0f, _duration - lead - _flightSeconds);
        bool all = true;
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (_landed[i]) continue;
            float order = mounting || State == NexusDockState.Signal ? _pieces[i].Order : 1f - _pieces[i].Order;
            float t = (_elapsed - lead - order * window) / _flightSeconds;
            if (t < 1f) all = false;
            if (t <= 0f) continue;
            if (mounting && (_lastStarted < 0 || _pieces[i].Order >= _pieces[_lastStarted].Order)) _lastStarted = i;
            if (t >= 1f) { _landed[i] = true; Apply(_pieces[i].Part, _pieces[i].Pose(State)); continue; }
            Fly(i, t, mounting);
        }
        float progress = Mathf.SmoothStep(0f, 1f, _elapsed / _duration);
        _lightNow = Mathf.Lerp(_lightFrom, Level(_lightIntensity), progress); _glowNow = Mathf.Lerp(_glowFrom, Level(_glowLevel), progress);
        if (_pulsing) DrawPulse(delta);
        if (!all || _elapsed < _duration) return;
        Finish(); Changed?.Invoke(this);
    }

    private void Fly(int index, float t, bool mounting)
    {
        var piece = _pieces[index]; var from = _from[index]; var to = piece.Pose(State);
        if (from.Scale <= 0f) { from.Position = to.Position + Vector3.up * .8f; from.Rotation = to.Rotation; } // appears in place
        float fly = mounting ? Mathf.Clamp01(t / LandAt) : t;
        float eased = mounting ? fly * fly * (3f - 2f * fly) * Mathf.Lerp(.6f, 1f, fly) : Mathf.SmoothStep(0f, 1f, fly); // arrives with weight
        Vector3 position = Vector3.LerpUnclamped(from.Position, to.Position, eased);
        float trip = Mathf.Clamp01((to.Position - from.Position).magnitude); // blocks already in place barely stir
        if (mounting && t < LandAt) position.y += Mathf.Sin(fly * Mathf.PI) * .5f * trip; // comes down onto its place, not through its neighbours
        if (mounting && t >= LandAt)
        {
            float after = (t - LandAt) / (1f - LandAt);
            position.y += Mathf.Sin(after * Mathf.PI) * _hop * Mathf.Lerp(.3f, 1f, trip) * (1f - after * .5f);
            if (_kick < .6f && after < .4f) _kick = 1f;
        }
        Apply(piece.Part, new NexusDockPose(position, Quaternion.SlerpUnclamped(from.Rotation, to.Rotation, eased), Mathf.Lerp(from.Scale, to.Scale, Mathf.Clamp01(eased * 1.6f))));
    }

    /// <summary>Loose blocks breathe slowly over the void; the ones already in place stay still.</summary>
    private void Drift(float delta)
    {
        _drift += delta;
        for (int i = 0; i < _pieces.Length; i++)
        {
            var rest = _pieces[i].Pose(State);
            if (rest.Scale <= 0f || (rest.Position - _pieces[i].Mounted.Position).sqrMagnitude < .01f) continue;
            // Fades in from zero so the end of a transition never jumps.
            rest.Position.y += Mathf.Sin(_drift * .7f + i * 1.9f) * .14f * Mathf.Clamp01(_drift);
            _pieces[i].Part.localPosition = rest.Position;
        }
    }

    private void Finish()
    {
        for (int i = 0; i < _pieces.Length; i++) { _landed[i] = true; Apply(_pieces[i].Part, _pieces[i].Pose(State)); }
        _lightNow = Level(_lightIntensity); _glowNow = Level(_glowLevel); _drift = 0f;
        IsTransitioning = false; ShowPulse(false); Shine();
        if (State == NexusDockState.Mounted) SetWalkable(true);
    }

    private static void Apply(Transform part, NexusDockPose pose)
    {
        bool visible = pose.Scale > .001f;
        if (part.gameObject.activeSelf != visible) part.gameObject.SetActive(visible);
        part.localPosition = pose.Position; part.localRotation = pose.Rotation; part.localScale = Vector3.one * Mathf.Max(pose.Scale, .001f);
    }

    // ---------------------------------------------------------------- passage
    private void SetWalkable(bool walkable)
    {
        IsWalkable = walkable;
        if (_ground) _ground.SetActive(walkable);
        if (_barrier) _barrier.SetActive(!walkable);
    }

    /// <summary>True on the bridge or on the dock, including the agent's own radius around them.</summary>
    public bool Contains(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world); float margin = (_player ? _player.radius : .5f) + .1f;
        foreach (var area in _footprint)
            if (local.x > area.xMin - margin && local.x < area.xMax + margin && local.z > area.yMin - margin && local.z < area.yMax + margin) return true;
        return false;
    }

    private void ReturnPlayer()
    {
        if (!Application.isPlaying || !IsWalkable || !_player || !_returnPoint || !Contains(_player.transform.position)) return;
        if (_player.enabled && _player.isOnNavMesh) _player.ResetPath();
        if (!_player.enabled || !_player.Warp(_returnPoint.position)) _player.transform.position = _returnPoint.position;
    }

    // ---------------------------------------------------------------- light and pulse
    private float Level(Vector3 perState) => perState[(int)State];

    private void OwnGlowMaterials()
    {
        if (!Application.isPlaying || _glow.Length == 0) return;
        foreach (var material in _glowRuntime) if (material) Destroy(material);
        _glowRuntime = new Material[_glow.Length]; _glowEmission = new Color[_glow.Length]; _glowBase = new Color[_glow.Length];
        for (int i = 0; i < _glow.Length; i++)
        { _glowRuntime[i] = new Material(_glow[i]); _glowEmission[i] = _glow[i].GetColor(EmissionId); _glowBase[i] = _glow[i].GetColor(BaseId); }
        foreach (var target in GetComponentsInChildren<MeshRenderer>(true))
        {
            var shared = target.sharedMaterials; bool changed = false;
            for (int m = 0; m < shared.Length; m++)
            { int index = Array.IndexOf(_glow, shared[m]); if (index >= 0) { shared[m] = _glowRuntime[index]; changed = true; } }
            if (changed) target.sharedMaterials = shared;
        }
    }

    private void Shine()
    {
        if (_light) { _light.intensity = _lightNow * (1f + _kick * .5f); _light.enabled = _light.intensity > .01f; }
        float level = _glowNow * (1f + _kick * .7f);
        for (int i = 0; i < _glowRuntime.Length; i++)
        {
            _glowRuntime[i].SetColor(EmissionId, _glowEmission[i] * level);
            _glowRuntime[i].SetColor(BaseId, Color.Lerp(_glowBase[i] * .3f, _glowBase[i], _glowNow));
        }
    }

    private void ShowPulse(bool visible)
    {
        _pulsing = visible && _pulsePath.Length > 1; _arcRefresh = 0f;
        if (_pulseHead) _pulseHead.gameObject.SetActive(_pulsing);
        if (_pulseArc) _pulseArc.enabled = _pulsing;
    }

    /// <summary>The charge runs down the path; once it arrives, it jumps from the bridge to each block being called.</summary>
    private void DrawPulse(float delta)
    {
        float run = _elapsed / _pulseSeconds; Vector3 head, tail;
        if (run < 1f) { head = Along(run); tail = Along(Mathf.Max(0f, run - .3f)); }
        else if (_lastStarted >= 0 && _elapsed < _duration - .2f) { head = _pieces[_lastStarted].Part.localPosition + Vector3.up * .5f; tail = _pulsePath[_pulsePath.Length - 2]; }
        else { ShowPulse(false); return; }
        if (_pulseHead) _pulseHead.localPosition = head;
        _arcRefresh -= delta;
        if (!_pulseArc || _arcRefresh > 0f) return;
        _arcRefresh = .035f;
        int points = _pulseArc.positionCount;
        for (int i = 0; i < points; i++)
        {
            float t = i / (points - 1f), loose = Mathf.Sin(t * Mathf.PI) * .32f;
            _pulseArc.SetPosition(i, Vector3.Lerp(tail, head, t) + new Vector3(UnityEngine.Random.Range(-loose, loose), UnityEngine.Random.Range(0f, loose), UnityEngine.Random.Range(-loose, loose)));
        }
    }

    private Vector3 Along(float t)
    {
        float total = 0f; for (int i = 1; i < _pulsePath.Length; i++) total += Vector3.Distance(_pulsePath[i - 1], _pulsePath[i]);
        float left = Mathf.Clamp01(t) * total;
        for (int i = 1; i < _pulsePath.Length; i++)
        {
            float length = Vector3.Distance(_pulsePath[i - 1], _pulsePath[i]);
            if (left <= length && length > 0f) return Vector3.Lerp(_pulsePath[i - 1], _pulsePath[i], left / length);
            left -= length;
        }
        return _pulsePath[_pulsePath.Length - 1];
    }
}
