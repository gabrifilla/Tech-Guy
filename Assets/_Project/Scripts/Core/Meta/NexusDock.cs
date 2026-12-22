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
    [Tooltip("Avanço do jogador que chama a peça, em metros a partir da abertura da praça (negativo: ainda na praça). A lista fica em ordem crescente.")] public float Reach;
    [Tooltip("Trecho de chão que esta peça sustenta; -1 para móveis.")] public int Stretch = -1;

    public NexusDockPose Pose(NexusDockState state) =>
        state == NexusDockState.Absent ? Absent : state == NexusDockState.Signal ? Signal : Mounted;
}

/// <summary>
/// A dock of the Nexus that builds itself out of loose blocks once its resident is rescued (Signal): each block is called
/// by how far the player has come, so the path grows ahead of whoever walks it, waits for whoever stops and never undoes
/// itself. The ground opens stretch by stretch, only under settled blocks. Everything it needs is serialized here, so a new
/// dock is a new object and never a change to the plaza. The NavMesh is baked with the dock mounted; what is not built yet
/// is closed by a wall at the leading edge and by carving obstacles. Scaled time: pause holds it.
/// </summary>
public sealed class NexusDock : MonoBehaviour
{
    private const float LandAt = .74f; // share of a piece's flight before it touches; the rest is the hop

    [SerializeField, Tooltip("Montada: a doca já nasce pronta, para as visitas seguintes.")] private NexusDockState _initialState = NexusDockState.Absent;
    [SerializeField] private NexusDockPiece[] _pieces = Array.Empty<NexusDockPiece>();

    [Header("Passagem")]
    [SerializeField, Tooltip("Colisores do piso, trilhos e móveis. A parede da frente segura o jogador no que já assentou.")] private GameObject _ground;
    [SerializeField, Tooltip("Parede invisível que anda com a ponta do caminho.")] private Transform _wall;
    [SerializeField, Tooltip("Retângulos (x, z, largura, fundura) do piso e da ponte, no espaço da doca.")] private Rect[] _footprint = Array.Empty<Rect>();
    [SerializeField, Tooltip("Um recorte de NavMesh por retângulo: cobre o que ainda não assentou.")] private NavMeshObstacle[] _cuts = Array.Empty<NavMeshObstacle>();
    [SerializeField, Tooltip("Meio da abertura da praça, no espaço da doca.")] private Vector3 _entry;
    [SerializeField, Tooltip("Direção do caminho, da praça para a doca.")] private Vector3 _outward = Vector3.right;
    [SerializeField, Min(0f)] private float _entryHalfWidth = 1.5f;
    [SerializeField, Tooltip("Onde termina cada trecho de chão, em metros a partir da abertura.")] private float[] _stretchEnds = Array.Empty<float>();
    [SerializeField] private NavMeshAgent _player;
    [SerializeField, Tooltip("Para onde o jogador volta se a doca se desmonta com ele em cima.")] private Transform _returnPoint;

    [Header("Luz (ausente, sinal, montada)")]
    [SerializeField] private Light _light;
    [SerializeField] private Vector3 _lightIntensity = new Vector3(0f, 9f, 16f);
    [SerializeField, Tooltip("A luz acompanha a ponta do caminho, daqui...")] private Vector3 _lightStart;
    [SerializeField, Tooltip("...até aqui, com a doca pronta.")] private Vector3 _lightEnd;
    [SerializeField, Tooltip("Materiais emissivos só desta doca; acendem junto com ela.")] private Material[] _glow = Array.Empty<Material>();
    [SerializeField] private Vector3 _glowLevel = new Vector3(0f, .45f, 1f);

    [Header("Pulso elétrico")]
    [SerializeField, Tooltip("Caminho do pulso do resgate, da praça até a abertura, no espaço da doca.")] private Vector3[] _pulsePath = Array.Empty<Vector3>();
    [SerializeField] private Transform _pulseHead;
    [SerializeField] private LineRenderer _pulseArc;
    [SerializeField, Min(.05f)] private float _pulseSeconds = .5f;

    [Header("Tempo")]
    [SerializeField, Min(.1f)] private float _signalSeconds = 1.3f;
    [SerializeField, Min(.1f)] private float _dismountSeconds = 1.3f;
    [SerializeField, Min(.05f)] private float _flightSeconds = .6f;
    [SerializeField, Min(0f), Tooltip("Intervalo mínimo entre duas peças chamadas: depois de um dash elas ainda saem uma a uma.")] private float _callGap = .035f;
    [SerializeField, Min(0f)] private float _hop = .16f;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseId = Shader.PropertyToID("_BaseColor");

    private NexusDockPose[] _from = Array.Empty<NexusDockPose>();
    private float[] _start = Array.Empty<float>(); // when each piece took off; negative while it waits
    private bool[] _landed = Array.Empty<bool>();
    private int[] _missing = Array.Empty<int>(); // pieces still to land, per stretch
    private Material[] _glowRuntime = Array.Empty<Material>();
    private Color[] _glowEmission = Array.Empty<Color>(), _glowBase = Array.Empty<Color>();
    private float _elapsed, _reached, _gap, _lightNow, _glowNow, _along, _kick, _drift, _arcRefresh;
    private int _called, _landedCount, _openStretches;
    private bool _pulsing;

    public NexusDockState State { get; private set; }
    /// <summary>The blocks are gathering or scattering; the path is not called until they rest.</summary>
    public bool IsTransitioning { get; private set; }
    /// <summary>Metres of path that hold the player right now, from the plaza's opening. Zero: closed.</summary>
    public float OpenLength { get; private set; }
    public float PathLength => _stretchEnds.Length > 0 ? _stretchEnds[_stretchEnds.Length - 1] : 0f;
    /// <summary>Blocks already in the air towards their place.</summary>
    public int InFlight => _called - _landedCount;
    public int LandedCount => _landedCount;
    public Vector3 ReturnPoint => _returnPoint ? _returnPoint.position : transform.position;

    /// <summary>Raised when the state changes and again when gathering or scattering blocks come to rest.</summary>
    public event Action<NexusDock> Changed;

    public void Configure(NexusDockPiece[] pieces, GameObject ground, Transform wall, Rect[] footprint, NavMeshObstacle[] cuts, float[] stretchEnds, NavMeshAgent player, Transform returnPoint)
    { _pieces = pieces; _ground = ground; _wall = wall; _footprint = footprint; _cuts = cuts; _stretchEnds = stretchEnds; _player = player; _returnPoint = returnPoint; }

    public void ConfigurePath(Vector3 entry, Vector3 outward, float halfWidth) { _entry = entry; _outward = outward; _entryHalfWidth = halfWidth; }

    public void ConfigureLook(Light glow, Vector3 lightStart, Vector3 lightEnd, Material[] materials, Vector3[] pulsePath, Transform pulseHead, LineRenderer pulseArc)
    { _light = glow; _lightStart = lightStart; _lightEnd = lightEnd; _glow = materials; _pulsePath = pulsePath; _pulseHead = pulseHead; _pulseArc = pulseArc; }

    // Domain and scene reload are off in this project: nothing may be assumed fresh here.
    private void Awake()
    {
        Changed = null; _kick = _drift = _arcRefresh = 0f;
        OwnGlowMaterials();
        SetState(_initialState, false);
    }

    private void OnDestroy() { foreach (var material in _glowRuntime) if (material) Destroy(material); }

    /// <summary>Mounted is normally reached by walking; asked for here, the whole dock is simply there.</summary>
    public void SetState(NexusDockState state, bool animate)
    {
        if (animate && state == State) return;
        if (_from.Length != _pieces.Length) { _from = new NexusDockPose[_pieces.Length]; _start = new float[_pieces.Length]; _landed = new bool[_pieces.Length]; }
        if (_missing.Length != _stretchEnds.Length) _missing = new int[_stretchEnds.Length];
        // The floor goes away before the blocks move, so whoever is on it leaves first.
        if (state != NexusDockState.Mounted) { ReturnPlayer(); OpenTo(0f); }
        if (_ground) _ground.SetActive(state != NexusDockState.Absent);
        State = state;
        _elapsed = _gap = 0f; _reached = float.NegativeInfinity; _called = _landedCount = _openStretches = 0;
        Array.Clear(_missing, 0, _missing.Length);
        for (int i = 0; i < _pieces.Length; i++)
        {
            Remember(i); _landed[i] = false; _start[i] = -1f;
            if (_pieces[i].Stretch >= 0) _missing[_pieces[i].Stretch]++;
        }
        IsTransitioning = true; enabled = true;
        ShowPulse(animate && state == NexusDockState.Signal);
        if (!animate || state == NexusDockState.Mounted) Rest();
        if (!animate) { _lightNow = TargetLevel(_lightIntensity); _glowNow = TargetLevel(_glowLevel); _along = OpenLength; Shine(); }
        Changed?.Invoke(this);
    }

    private void Update()
    {
        float delta = Time.deltaTime;
        if (delta <= 0f) return;
        _elapsed += delta; _kick = Mathf.MoveTowards(_kick, 0f, delta * 4f);
        if (IsTransitioning) Scatter();
        else if (State != NexusDockState.Mounted)
        {
            if (State == NexusDockState.Signal) Assemble(delta);
            if (State != NexusDockState.Mounted) Drift(delta);
        }
        float follow = 1f - Mathf.Exp(-delta * 4f), light = TargetLevel(_lightIntensity);
        _lightNow = Mathf.Lerp(_lightNow, light, follow); _glowNow = Mathf.Lerp(_glowNow, TargetLevel(_glowLevel), follow); _along = Mathf.Lerp(_along, OpenLength, follow);
        if (_pulsing) DrawPulse(delta);
        Shine();
        if (State == NexusDockState.Mounted && _kick <= 0f && !_pulsing && Mathf.Abs(_lightNow - light) < .05f && PathLength - _along < .05f) enabled = false; // nothing left to move
    }

    // ---------------------------------------------------------------- assembly
    /// <summary>Calls the blocks the player has come close enough to, in order, and opens the ground under the settled ones.</summary>
    private void Assemble(float delta)
    {
        if (_player) _reached = Mathf.Max(_reached, Progress(_player.transform.position)); // stepping back never undoes it
        for (int i = 0; i < _called; i++)
        {
            if (_landed[i]) continue;
            float t = (_elapsed - _start[i]) / _flightSeconds;
            if (t < 1f) Fly(i, t, true); else Land(i);
        }
        _gap = Mathf.Max(_gap - delta, -delta);
        for (; _called < _pieces.Length && _gap <= 0f && _pieces[_called].Reach <= _reached; _called++)
        { Remember(_called); _start[_called] = _elapsed; _gap += _callGap; if (!_pulsing) ShowPulse(true); }
        if (_landedCount < _pieces.Length) return;
        State = NexusDockState.Mounted; Rest(); Changed?.Invoke(this);
    }

    private void Land(int index)
    {
        var piece = _pieces[index]; Apply(piece.Part, piece.Mounted); _landed[index] = true; _landedCount++;
        if (piece.Stretch < 0) return;
        _missing[piece.Stretch]--;
        int open = _openStretches;
        while (open < _missing.Length && _missing[open] == 0) open++;
        if (open == _openStretches) return;
        _openStretches = open; OpenTo(_stretchEnds[open - 1]);
    }

    /// <summary>How far along the path a point is; in the plaza, minus its distance to the opening.</summary>
    private float Progress(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world) - _entry; local.y = 0f;
        float along = Vector3.Dot(local, _outward);
        if (along >= 0f) return along;
        float side = Mathf.Max(0f, (local - _outward * along).magnitude - _entryHalfWidth);
        return -Mathf.Sqrt(along * along + side * side);
    }

    /// <summary>Gathering (Absent to Signal) goes from the plaza outwards; scattering goes back the other way.</summary>
    private void Scatter()
    {
        float duration = State == NexusDockState.Signal ? _signalSeconds : _dismountSeconds, window = Mathf.Max(0f, duration - _flightSeconds); int last = Mathf.Max(1, _pieces.Length - 1);
        for (int i = 0; i < _pieces.Length; i++)
        {
            if (_landed[i]) continue;
            float order = i / (float)last, t = (_elapsed - (State == NexusDockState.Signal ? order : 1f - order) * window) / _flightSeconds;
            if (t <= 0f) continue;
            if (t < 1f) Fly(i, t, false); else { _landed[i] = true; Apply(_pieces[i].Part, _pieces[i].Pose(State)); }
        }
        if (_elapsed < duration) return;
        Rest(); Changed?.Invoke(this);
    }

    /// <summary>Everything in the place its state asks for.</summary>
    private void Rest()
    {
        bool mounted = State == NexusDockState.Mounted;
        for (int i = 0; i < _pieces.Length; i++) { _landed[i] = mounted; _start[i] = -1f; Apply(_pieces[i].Part, _pieces[i].Pose(State)); }
        _called = _landedCount = mounted ? _pieces.Length : 0; _drift = 0f; IsTransitioning = false; ShowPulse(false);
        if (!mounted) return;
        _openStretches = _stretchEnds.Length; OpenTo(PathLength);
    }

    private void Remember(int index)
    { var part = _pieces[index].Part; _from[index] = new NexusDockPose(part.localPosition, part.localRotation, part.gameObject.activeSelf ? part.localScale.x : 0f); }

    private void Fly(int index, float t, bool mounting)
    {
        var piece = _pieces[index]; var from = _from[index]; var to = mounting ? piece.Mounted : piece.Pose(State);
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
            if (_kick < .25f && after < .4f) _kick = 1f; // many blocks landing together must not strobe
        }
        Apply(piece.Part, new NexusDockPose(position, Quaternion.SlerpUnclamped(from.Rotation, to.Rotation, eased), Mathf.Lerp(from.Scale, to.Scale, Mathf.Clamp01(eased * 1.6f))));
    }

    /// <summary>Loose blocks breathe slowly over the void; the ones called or already in place do not.</summary>
    private void Drift(float delta)
    {
        _drift += delta;
        for (int i = _called; i < _pieces.Length; i++)
        {
            var rest = _pieces[i].Pose(State);
            if (rest.Scale <= 0f) continue;
            // Fades in from zero so the end of a transition never jumps.
            rest.Position.y += Mathf.Sin(_drift * .7f + i * 1.9f) * .14f * Mathf.Clamp01(_drift);
            _pieces[i].Part.localPosition = rest.Position;
        }
    }

    private static void Apply(Transform part, NexusDockPose pose)
    {
        bool visible = pose.Scale > .001f;
        if (part.gameObject.activeSelf != visible) part.gameObject.SetActive(visible);
        part.localPosition = pose.Position; part.localRotation = pose.Rotation; part.localScale = Vector3.one * Mathf.Max(pose.Scale, .001f);
    }

    // ---------------------------------------------------------------- passage
    /// <summary>Moves the leading edge: the wall stands on it and the obstacles cut everything beyond it out of the NavMesh.</summary>
    private void OpenTo(float length)
    {
        OpenLength = length; bool closed = length < PathLength - .01f;
        if (_wall)
        {
            _wall.gameObject.SetActive(closed);
            _wall.localPosition = _entry + _outward * (length + .25f) + Vector3.up;
        }
        for (int i = 0; i < _cuts.Length; i++)
        {
            Vector3 centre = new Vector3(_footprint[i].center.x, 0f, _footprint[i].center.y), size = new Vector3(_footprint[i].width, 3f, _footprint[i].height);
            float half = Mathf.Abs(Vector3.Dot(size, _outward)) * .5f, middle = Vector3.Dot(centre - _entry, _outward), near = Mathf.Max(middle - half, length), far = middle + half;
            bool cut = closed && near < far - .01f;
            _cuts[i].gameObject.SetActive(cut);
            if (!cut) continue;
            Vector3 along = new Vector3(Mathf.Abs(_outward.x), 0f, Mathf.Abs(_outward.z));
            _cuts[i].center = centre + _outward * ((near + far) * .5f - middle) + Vector3.up * .5f;
            _cuts[i].size = size - along * (half * 2f - (far - near));
        }
    }

    /// <summary>True over the bridge or the dock, built or not, including the agent's own radius around them.</summary>
    public bool Contains(Vector3 world) => Over(world, (_player ? _player.radius : .5f) + .1f);

    /// <summary>True over a stretch of the path that has settled and holds the player.</summary>
    public bool Holds(Vector3 world) => OpenLength > 0f && Over(world, 0f) && Progress(world) <= OpenLength;

    private bool Over(Vector3 world, float margin)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        foreach (var area in _footprint)
            if (local.x >= area.xMin - margin && local.x <= area.xMax + margin && local.z >= area.yMin - margin && local.z <= area.yMax + margin) return true;
        return false;
    }

    private void ReturnPlayer()
    {
        if (!Application.isPlaying || OpenLength <= 0f || !_player || !_returnPoint || !Contains(_player.transform.position)) return;
        if (_player.enabled && _player.isOnNavMesh) _player.ResetPath();
        if (!_player.enabled || !_player.Warp(_returnPoint.position)) _player.transform.position = _returnPoint.position;
    }

    // ---------------------------------------------------------------- light and pulse
    private float TargetLevel(Vector3 perState) =>
        State == NexusDockState.Signal ? Mathf.Lerp(perState.y, perState.z, _pieces.Length > 0 ? _landedCount / (float)_pieces.Length : 0f) : perState[(int)State];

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
        if (_light)
        {
            _light.intensity = _lightNow * (1f + _kick * .5f); _light.enabled = _light.intensity > .01f;
            _light.transform.localPosition = Vector3.Lerp(_lightStart, _lightEnd, PathLength > 0f ? _along / PathLength : 1f);
        }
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

    /// <summary>On the rescue the charge runs to the opening; then it jumps from the leading edge to each block being called.</summary>
    private void DrawPulse(float delta)
    {
        Vector3 head, tail;
        if (IsTransitioning && _elapsed < _pulseSeconds) { float run = _elapsed / _pulseSeconds; head = Along(run); tail = Along(Mathf.Max(0f, run - .3f)); }
        else if (!IsTransitioning && InFlight > 0) { head = _pieces[_called - 1].Part.localPosition + Vector3.up * .5f; tail = _entry + _outward * OpenLength + Vector3.up * .3f; }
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
