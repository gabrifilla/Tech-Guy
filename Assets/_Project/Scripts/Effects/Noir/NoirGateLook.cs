using UnityEngine;

/// <summary>
/// Moving part of a noir gate: a car that drives off or the two leaves of an iron gate. Only what is seen: the barrier is the object that
/// carries the <see cref="NoirGateSignal"/>, which is switched on and off at once by the run. Lives beside it, so it can still move after
/// the barrier is gone.
/// </summary>
[DisallowMultipleComponent]
public sealed class NoirGateLook : MonoBehaviour
{
    private const float OpenSeconds = .75f, CloseSeconds = .35f;
    private static readonly int LevelId = Shader.PropertyToID("_Level");
    private Renderer _light; private MaterialPropertyBlock _block; private Transform _a, _b; private Vector3 _drive; private float _swing, _open, _goal;

    /// <summary>One car that moves by <paramref name="drive"/>, in the space of this object.</summary>
    public void Drives(Transform car, Vector3 drive) { _a = car; _drive = drive; Pose(); }
    /// <summary>Two leaves that turn on their hinges, the second the other way.</summary>
    public void Swings(Transform left, Transform right, float degrees) { _a = left; _b = right; _swing = degrees; Pose(); }

    /// <summary>Light that spills out: a thread of it while closed, all of it when open.</summary>
    public void Spills(Renderer light) { _light = light; Pose(); }

    public void Watch(GameObject barrier) => barrier.AddComponent<NoirGateSignal>().Tell(this);
    internal void Set(bool open) { _goal = open ? 1f : 0f; enabled = true; }

    private void Update()
    {
        if (_open == _goal) { enabled = false; return; }
        _open = Mathf.MoveTowards(_open, _goal, Time.deltaTime / (_goal > _open ? OpenSeconds : CloseSeconds)); Pose();
    }

    private void Pose()
    {
        float t = Mathf.SmoothStep(0f, 1f, _open);
        if (_b) { _a.localRotation = Quaternion.Euler(0f, _swing * t, 0f); _b.localRotation = Quaternion.Euler(0f, -_swing * t, 0f); }
        else if (_a) _a.localPosition = _drive * t;
        if (!_light) return;
        _block ??= new MaterialPropertyBlock(); _block.SetFloat(LevelId, Mathf.Lerp(.4f, 1f, t)); _light.SetPropertyBlock(_block);
    }
}

/// <summary>Tells the look when the run switches the barrier on or off.</summary>
[DisallowMultipleComponent]
public sealed class NoirGateSignal : MonoBehaviour
{
    private NoirGateLook _look;
    internal void Tell(NoirGateLook look) { _look = look; _look.Set(!isActiveAndEnabled); }
    private void OnEnable() { if (_look) _look.Set(false); }
    private void OnDisable() { if (_look) _look.Set(true); }
}
