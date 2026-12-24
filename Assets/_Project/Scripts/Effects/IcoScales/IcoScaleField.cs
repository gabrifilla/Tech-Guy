using UnityEngine;
using UnityEngine.Rendering;

public enum IcoExit { Shrink, Sink, Fall, Return }

/// <summary>Rows of the palette in IcoScale.shader.</summary>
public enum IcoTone { Main, Bright, Deep, Ground, BrightGround }

/// <summary>One loose piece: pops up, holds and leaves on its own.</summary>
public struct IcoPiece
{
    public IcoShape Shape;
    public IcoExit Exit;
    public IcoTone Tone;
    public int Group;
    public Vector3 Position, Size, Velocity;
    public Quaternion Rotation;
    /// <summary>Start above zero to be already up on the frame of the impact, which is the one the hit-stop freezes.</summary>
    public float Age;
    public float Wait, Grow, Hold, Leave, Overshoot, Flash;
    /// <summary>Metres back in depth per metre of height, with the same place on the screen. See <see cref="IcoScaleField.BehindPlayer"/>.</summary>
    public float Behind;
}

/// <summary>A strike that draws pieces every frame while it lasts, instead of leaving them on their own.</summary>
public interface IIcoScaleMotion
{
    bool IsLive { get; }
    void Tick(float delta);
    void Clear();
}

/// <summary>
/// The one owner of everything Ico's scales draw for a player: fixed pool, instanced batches and the small camera kick.
/// It creates no GameObject and allocates nothing per frame. It only runs on scaled time, so pause and hit-stop freeze
/// the pieces in place, and it never reads or changes a gameplay value.
/// </summary>
[DefaultExecutionOrder(600)] // After the skill pose of this frame is final.
[DisallowMultipleComponent]
public sealed class IcoScaleField : MonoBehaviour
{
    public const int MaximumPieces = 240;
    private const int MaximumFlat = 64, MaximumDriven = 72 + TargetScales.MaximumThreads * TargetScales.ScalesPerLink;
    private const float TeleportDistance = 9f; // The longest single action is a 7 m chained advance.
    private static readonly int LookId = Shader.PropertyToID("_Look"), FloorId = Shader.PropertyToID("_FloorY");
    /// <summary>As flash: the piece keeps its colours and only its outline turns white.</summary>
    public const float WhiteLine = 2f;
    /// <summary>As behind: large shapes go back almost to the floor, so the player is drawn in front of them from any side; their stars stay between both.</summary>
    public const float BehindPlayer = 2f, StarBehindPlayer = 1f;

    private sealed class Batch
    {
        public Mesh Mesh; public Matrix4x4[] Matrices; public Vector4[] Looks; public int Count;
        public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
    }

    private readonly IcoPiece[] _pieces = new IcoPiece[MaximumPieces];
    private readonly Batch[] _batches = new Batch[IcoScaleMeshes.ShapeCount];
    private int _count, _nextGroup, _version;
    private uint _random = 2463534242;
    private IcoScaleLook _look;
    private Material _material;
    private Camera _camera;
    private Transform _hand;
    private IIcoScaleMotion[] _motions;
    private Vector3 _lastPosition, _kick, _cameraPosition;
    private float _kickAge = float.MaxValue, _zoom;
    private bool _cameraMoved;

    public IcoScaleLook Look => _look;
    public AdvanceScales Advance { get; private set; }
    public ShockScales Shock { get; private set; }
    public TrailScales Trails { get; private set; }
    public FistScales Fists { get; private set; }
    public TargetScales Targets { get; private set; }
    public AsuraScales Asura { get; private set; }
    public FinisherScales Finisher { get; private set; }
    public BasicScales Basic { get; private set; }
    public StruckBodies Struck { get; private set; }

    /// <summary>Loose pieces plus the strikes still being drawn; zero means nothing is left on screen.</summary>
    public int LiveCount
    {
        get
        {
            int live = _count;
            if (_motions != null) foreach (var motion in _motions) if (motion.IsLive) live++;
            return live;
        }
    }

    /// <summary>Null when the look asset is missing: the caller keeps its previous effect.</summary>
    public static IcoScaleField Ensure(GameObject owner, Transform hand)
    {
        if (!owner.TryGetComponent(out IcoScaleField field))
        {
            var look = IcoScaleLook.Load();
            if (!look || !look.scaleShader) return null;
            field = owner.AddComponent<IcoScaleField>();
            field.Build(look);
        }
        field._hand = hand;
        return field;
    }

    private void Build(IcoScaleLook look)
    {
        _look = look; _version = look.Version;
        _material = new Material(look.scaleShader) { name = "Ico scales (owned)", enableInstancing = true, hideFlags = HideFlags.DontSave };
        look.Apply(_material);
        for (int i = 0; i < _batches.Length; i++)
        {
            int capacity = i == (int)IcoShape.Scale ? MaximumPieces + MaximumDriven : MaximumFlat;
            _batches[i] = new Batch { Mesh = IcoScaleMeshes.Build((IcoShape)i), Matrices = new Matrix4x4[capacity], Looks = new Vector4[capacity] };
        }
        Advance = new AdvanceScales(this); Shock = new ShockScales(this); Trails = new TrailScales(this); Fists = new FistScales(this); Targets = new TargetScales(this); Asura = new AsuraScales(this);
        Finisher = new FinisherScales(this); Basic = new BasicScales(this); Struck = new StruckBodies(this);
        _motions = new IIcoScaleMotion[] { Advance, Shock, Trails, Fists, Asura, Targets, Basic, Struck, Finisher }; // The finisher last: the others read its contrast first.
        _lastPosition = transform.position;
    }

    // ------------------------------------------------------------------ frame of reference

    public Vector3 Feet => transform.position;
    public Vector3 Forward { get { Vector3 forward = transform.forward; forward.y = 0f; return forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward; } }

    /// <summary>The fist, or a point where it should be when the rig has no usable hand.</summary>
    public Vector3 Fist
    {
        get
        {
            Vector3 feet = transform.position;
            if (_hand) { Vector3 offset = _hand.position - feet; if (offset.y > .15f && offset.sqrMagnitude < 9f) return _hand.position; }
            return feet + Vector3.up * 1.1f + Forward * .5f;
        }
    }

    public Camera View { get { if (!_camera || !_camera.isActiveAndEnabled) _camera = Camera.main; return _camera; } }
    /// <summary>Flat direction from the scene to the camera: keels turned here show both of their tones.</summary>
    public Vector3 TowardsCamera
    {
        get { var view = View; Vector3 back = view ? -view.transform.forward : Vector3.back; back.y = 0f; return back.sqrMagnitude > .001f ? back.normalized : Vector3.back; }
    }
    public Vector3 CameraNormal { get { var view = View; return view ? -view.transform.forward : (Vector3.up + Vector3.back).normalized; } }

    /// <summary>0 when the player strikes sideways or away from the camera, 1 when he strikes straight at it.</summary>
    public float FacingCamera => Mathf.Clamp01(Vector3.Dot(Forward, TowardsCamera));
    public float Next()
    {
        _random ^= _random << 13; _random ^= _random >> 17; _random ^= _random << 5;
        return (_random & 0xFFFFFF) / 16777216f;
    }
    public float Range(float low, float high) => low + (high - low) * Next();

    // ------------------------------------------------------------------ pieces

    public int NewGroup() => ++_nextGroup;

    public void Add(in IcoPiece piece)
    {
        if (!isActiveAndEnabled) return;
        int slot = _count;
        if (_count == MaximumPieces)
        {
            // Full: the piece closest to its end gives up its place.
            float least = float.MaxValue; slot = 0;
            for (int i = 0; i < _count; i++)
            {
                float left = _pieces[i].Wait + _pieces[i].Grow + _pieces[i].Hold + _pieces[i].Leave - _pieces[i].Age;
                if (left < least) { least = left; slot = i; }
            }
        }
        else _count++;
        _pieces[slot] = piece;
    }

    /// <summary>Every piece of the group starts to leave after <paramref name="seconds"/>, plus up to <paramref name="stagger"/>.</summary>
    public void HoldFor(int group, float seconds, float stagger = 0f)
    {
        if (group == 0) return;
        for (int i = 0; i < _count; i++)
        {
            ref var piece = ref _pieces[i];
            if (piece.Group != group) continue;
            piece.Hold = float.IsPositiveInfinity(seconds) ? seconds : Mathf.Max(0f, piece.Age - piece.Wait - piece.Grow) + seconds + stagger * Next();
        }
    }

    /// <summary>The group leaves now, from whatever size it has; pieces that had not shown up yet never do.</summary>
    public void Dismiss(int group)
    {
        if (group == 0) return;
        for (int i = 0; i < _count; i++)
        {
            ref var piece = ref _pieces[i];
            if (piece.Group != group) continue;
            float time = piece.Age - piece.Wait;
            if (time > 0f && piece.Grow > 0f) piece.Size *= Pop(Mathf.Clamp01(time / piece.Grow), piece.Overshoot);
            piece.Leave = time > 0f ? Mathf.Min(piece.Leave, .14f) : 0f;
            piece.Age = piece.Wait = piece.Grow = piece.Hold = 0f;
        }
    }

    public void Flash(int group, float amount)
    {
        for (int i = 0; i < _count; i++) if (_pieces[i].Group == group && _pieces[i].Shape == IcoShape.Scale) _pieces[i].Flash = amount;
    }

    public void StarAt(Vector3 position, float radius, float behind = 0f)
    {
        var view = View; Quaternion rotation = view ? view.transform.rotation : Quaternion.LookRotation(-CameraNormal);
        Add(new IcoPiece
        {
            Shape = IcoShape.Star, Exit = IcoExit.Shrink, Position = position + CameraNormal * .45f, Rotation = rotation * Quaternion.Euler(0f, 0f, Range(-20f, 20f)),
            Size = new Vector3(radius, radius, 1f), Age = .035f, Grow = .06f, Hold = .05f, Leave = .1f, Overshoot = 4f, Behind = behind
        });
    }

    /// <summary>The only place where a strike moves the camera, and only if the player asked for it in the options. Small kick along the strike. It starts displaced, so the hit-stop holds the blow before it swings back.</summary>
    /// <param name="zoom">Metres the camera moves in; it eases back without swinging.</param>
    public void Kick(Vector3 direction, float strength = 1f, float zoom = 0f)
    {
        if (!GamePreferences.ScreenShake) return;
        direction.y = 0f;
        _kick = (direction.normalized + Vector3.down * .6f) * (_look.kick * _look.shake * strength); _zoom = zoom * _look.shake; _kickAge = 0f;
    }

    public void Clear()
    {
        _count = 0; _kickAge = float.MaxValue;
        if (_motions != null) foreach (var motion in _motions) motion.Clear();
        foreach (var batch in _batches) if (batch != null) batch.Count = 0;
    }

    // ------------------------------------------------------------------ drawing

    public void Draw(IcoShape shape, Vector3 position, Quaternion rotation, Vector3 size, IcoTone tone, float flash = 0f, float behind = 0f)
    {
        var batch = _batches[(int)shape];
        if (batch.Count >= batch.Matrices.Length || size.x <= .001f || size.z <= .001f) return;
        batch.Matrices[batch.Count] = Matrix4x4.TRS(position, rotation, size);
        // A sliver keeps a thinner ink line, otherwise it would be only ink.
        batch.Looks[batch.Count++] = new Vector4((float)tone, flash >= WhiteLine ? 0f : flash, Mathf.Clamp01(size.x * 7f) * (flash >= WhiteLine ? -1f : 1f), behind);
    }

    private void LateUpdate()
    {
        if (_material == null) return;
        if (_version != _look.Version) { _version = _look.Version; _look.Apply(_material); }
        Vector3 position = transform.position;
        if ((position - _lastPosition).sqrMagnitude > TeleportDistance * TeleportDistance) Clear();
        _lastPosition = position;

        _material.SetFloat(FloorId, position.y);
        float delta = Time.deltaTime;
        if (_kickAge < _look.kickSeconds) _kickAge += delta;
        foreach (var batch in _batches) batch.Count = 0;
        // Motions first: their few pieces always have a place in the batch.
        foreach (var motion in _motions) if (motion.IsLive) motion.Tick(delta);
        Vector3 fist = Fist;
        for (int i = 0; i < _count;)
        {
            ref var piece = ref _pieces[i];
            piece.Age += delta; piece.Flash = Mathf.MoveTowards(piece.Flash, 0f, delta * 6f);
            if (piece.Age >= piece.Wait + piece.Grow + piece.Hold + piece.Leave) { _pieces[i] = _pieces[--_count]; continue; }
            DrawPiece(in piece, fist);
            i++;
        }
        var view = View;
        if (!view) return;
        var parameters = new RenderParams(_material)
        {
            camera = view, layer = gameObject.layer, worldBounds = new Bounds(position, Vector3.one * 60f),
            shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
        };
        foreach (var batch in _batches)
        {
            if (batch.Count == 0) continue;
            batch.Block.SetVectorArray(LookId, batch.Looks);
            parameters.matProps = batch.Block;
            Graphics.RenderMeshInstanced(parameters, batch.Mesh, 0, batch.Matrices, batch.Count);
        }
    }

    private void DrawPiece(in IcoPiece piece, Vector3 fist)
    {
        float time = piece.Age - piece.Wait;
        if (time <= 0f) return;
        float grown = Pop(piece.Grow > 0f ? Mathf.Clamp01(time / piece.Grow) : 1f, piece.Overshoot);
        float leaving = piece.Leave > 0f ? Mathf.Clamp01((time - piece.Grow - piece.Hold) / piece.Leave) : 0f;
        Vector3 position = piece.Position, size = piece.Size; Quaternion rotation = piece.Rotation;
        if (piece.Shape == IcoShape.Scale)
        {
            // Length leads and the body follows: it shoots out instead of inflating.
            float body = Mathf.Clamp01(.45f + .55f * grown);
            size = new Vector3(size.x * body, size.y * body, size.z * grown);
        }
        else size *= grown;
        if (leaving > 0f)
        {
            switch (piece.Exit)
            {
                case IcoExit.Sink:
                    position -= rotation * Vector3.forward * (piece.Size.z * leaving * leaving * 1.1f);
                    break;
                case IcoExit.Fall:
                    float seconds = leaving * piece.Leave;
                    position += piece.Velocity * seconds + Vector3.down * (4.5f * seconds * seconds);
                    rotation = Quaternion.AngleAxis(leaving * 200f, Vector3.Cross(Vector3.up, piece.Velocity + Vector3.right * .01f)) * rotation;
                    size *= 1f - leaving * leaving;
                    break;
                case IcoExit.Return:
                    float pull = leaving * leaving * leaving;
                    Vector3 way = fist - position;
                    position += piece.Velocity * (leaving * (1f - leaving) * piece.Leave) + way * pull;
                    if (way.sqrMagnitude > .01f) rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(way, rotation * Vector3.up), leaving);
                    size *= 1f - pull * .8f;
                    break;
                default:
                    // Flat strips close along their length; a ring keeps its true radius until it goes.
                    if (piece.Shape == IcoShape.CrackStrip || piece.Shape == IcoShape.Streak) size.x *= 1f - leaving;
                    else if (piece.Shape != IcoShape.CrackRing) size *= 1f - leaving;
                    break;
            }
        }
        Draw(piece.Shape, position, rotation, size, piece.Tone, piece.Flash, piece.Behind);
    }

    /// <summary>0 to 1, passing over 1 on the way when <paramref name="overshoot"/> is above zero.</summary>
    public static float Pop(float time, float overshoot)
    {
        float back = time - 1f;
        return Mathf.Max(0f, 1f + (overshoot + 1f) * back * back * back + overshoot * back * back);
    }

    // ------------------------------------------------------------------ camera kick, only while the frame is rendered

    private void OnEnable()
    {
        _lastPosition = transform.position;
        RenderPipelineManager.beginCameraRendering += MoveCamera; RenderPipelineManager.endCameraRendering += RestoreCamera;
    }

    // The pose is given back in the same frame: aiming, occlusion and the camera script never see the kick.
    private void MoveCamera(ScriptableRenderContext context, Camera rendered)
    {
        if (_cameraMoved || rendered != _camera || !_look || _kickAge >= _look.kickSeconds) return;
        float t = _kickAge / _look.kickSeconds, fade = (1f - t) * (1f - t);
        _cameraPosition = rendered.transform.position;
        rendered.transform.position = _cameraPosition + _kick * (fade * Mathf.Cos(t * 15f)) + rendered.transform.forward * (_zoom * fade);
        _cameraMoved = true;
    }

    private void RestoreCamera(ScriptableRenderContext context, Camera rendered)
    {
        if (!_cameraMoved || rendered != _camera) return;
        rendered.transform.position = _cameraPosition; _cameraMoved = false;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= MoveCamera; RenderPipelineManager.endCameraRendering -= RestoreCamera;
        if (_cameraMoved && _camera) _camera.transform.position = _cameraPosition;
        _cameraMoved = false;
        Clear();
    }

    private void OnDestroy()
    {
        if (_material) Destroy(_material);
        foreach (var batch in _batches) if (batch != null && batch.Mesh) Destroy(batch.Mesh);
    }
}
