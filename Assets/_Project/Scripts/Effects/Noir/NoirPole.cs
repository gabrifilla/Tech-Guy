using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hooked pole of the Acendedor and his helper, placed in the world every frame, plus the thread of light it pulls out of a lamp.
/// The grip is the origin: part of the shaft lies behind the hand, so a thrust slides through it instead of leaving it.
/// </summary>
public sealed class NoirPole
{
    private const int ThreadPoints = 14;
    private readonly Transform _shaft, _hook, _glow;
    private readonly LineRenderer _thread;
    private readonly NoirBody _body;
    private readonly float _lengthPart, _thickPart;
    private readonly MaterialPropertyBlock _threadBlock = new MaterialPropertyBlock();
    private static readonly int ColorId = Shader.PropertyToID("_BaseColor"), ShapeId = Shader.PropertyToID("_Shape"),
        LengthId = Shader.PropertyToID("_Length"), FlowId = Shader.PropertyToID("_Flow");

    /// <summary>From the hand to the tip.</summary>
    public float Reach => _body.Height * _lengthPart * .7f;
    public float Behind => _body.Height * _lengthPart * .3f;
    public Vector3 Tip { get; private set; }

    /// <param name="length">In heights of the body, like the diameter <paramref name="thickness"/>.</param>
    public NoirPole(NoirBody body, float length, float thickness)
    {
        _body = body; _lengthPart = length; _thickPart = thickness;
        // Loose from the skeleton (its parent is the enemy itself): only Aim places it.
        _shaft = body.Add("Vara", body.Style.meshes.pole, body.Coat, null, Vector3.zero, Quaternion.identity, Vector3.one);
        _hook = body.Add("Gancho", body.Style.meshes.hook, body.Coat, null, Vector3.zero, Quaternion.identity, Vector3.one);
        _glow = body.Add("Lume", body.Style.meshes.dot, body.Style.materials.white, null, Vector3.zero, Quaternion.identity, Vector3.one, false);
        _thread = body.Empty("Fio de luz", null, Vector3.zero, Quaternion.identity, Vector3.one).gameObject.AddComponent<LineRenderer>();
        _thread.useWorldSpace = true; _thread.positionCount = ThreadPoints; _thread.sharedMaterial = body.Style.Chance ? body.Style.Chance : body.Style.materials.white;
        _threadBlock.SetColor(ColorId, Color.white); _threadBlock.SetFloat(ShapeId, 2f); _threadBlock.SetFloat(FlowId, 1f); // white: the light is not his nor Dante's
        _thread.shadowCastingMode = ShadowCastingMode.Off; _thread.receiveShadows = false; _thread.enabled = false;
        SetGlow(0f);
    }

    /// <param name="slide">Metres the shaft moved forward through the hand.</param>
    public void Aim(Vector3 hand, Vector3 direction, float slide)
    {
        if (direction.sqrMagnitude < .0001f) direction = Vector3.up;
        direction.Normalize(); slide = Mathf.Clamp(slide, -Reach * .5f, Behind);
        Vector3 up = Mathf.Abs(direction.y) > .95f ? Vector3.forward : Vector3.up, grip = hand + direction * slide; var turn = Quaternion.LookRotation(direction, up);
        float thick = _body.Height * _thickPart;
        _shaft.SetPositionAndRotation(grip, turn); Size(_shaft, new Vector3(thick, thick, _body.Height * _lengthPart)); Size(_hook, Vector3.one * thick * 8f);
        Tip = grip + direction * Reach; _hook.SetPositionAndRotation(Tip, turn); _glow.position = Tip;
    }

    /// <summary>Light held by the hook, 0 to 1.</summary>
    public void SetGlow(float amount)
    {
        bool on = amount > .02f; if (_glow.gameObject.activeSelf != on) _glow.gameObject.SetActive(on);
        if (!on) return;
        Size(_glow, Vector3.one * (_body.Height * _thickPart * 3f * Mathf.Min(1.3f, amount) * (1f + .12f * Mathf.Sin(Time.time * 17f))));
    }

    // In world metres: the enemy may be resized after it was dressed.
    private static void Size(Transform piece, Vector3 size) => piece.localScale = size / Mathf.Max(.001f, piece.parent.lossyScale.x);

    /// <summary>Light leaving the bulb of <paramref name="lamp"/> towards the hook; null removes it.</summary>
    public void Pull(INoirLamp lamp, float progress)
    {
        bool on = lamp != null && progress > 0f; _thread.enabled = on; if (!on) return;
        Vector3 from = lamp.Position + Vector3.up * NoirLampVisual.BulbHeight, across = Vector3.Cross(Tip - from, Vector3.up).normalized; float span = Vector3.Distance(from, Tip);
        // The thread reaches the hook in the first fifth of the time and thickens until the lamp is empty.
        float reached = Mathf.Clamp01(progress * 5f), width = Mathf.Lerp(.16f, .5f, progress);
        for (int i = 0; i < ThreadPoints; i++)
        {
            float t = i / (ThreadPoints - 1f) * reached, loose = Mathf.Sin(t * Mathf.PI);
            float wave = Mathf.Sin(t * 13f - Time.time * 15f) * .16f * (1f - progress * .6f);
            _thread.SetPosition(i, Vector3.Lerp(from, Tip, t) + across * wave * loose + Vector3.down * loose * span * .1f * (1f - progress));
        }
        _threadBlock.SetFloat(LengthId, span * reached); _thread.SetPropertyBlock(_threadBlock);
        _thread.startWidth = width; _thread.endWidth = width * .6f;
    }
}
