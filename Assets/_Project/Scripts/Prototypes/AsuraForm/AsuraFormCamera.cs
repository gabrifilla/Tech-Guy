using System;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Push-in, kick and shake on top of the game camera, plus the full-screen veil. TG_TopDown_Camera rewrites the pose
/// every Update, so the offset lasts one frame at most and there is nothing left to restore after <see cref="Release"/>.
/// </summary>
public sealed class AsuraFormCamera : IDisposable
{
    private const int VeilQueue = 2900; // After the opaque world and before every transparent warning (3000).

    private static readonly int FocusId = Shader.PropertyToID("_Focus"), GradeId = Shader.PropertyToID("_Grade"), WarmId = Shader.PropertyToID("_Warm"),
        ImpactId = Shader.PropertyToID("_Impact"), ScreenFocusId = Shader.PropertyToID("_ScreenFocus");

    private readonly Material _veil;
    private readonly Mesh _screen;
    private Camera _camera;
    private Vector3 _unshaken, _written;
    private bool _offset;
    private float _trauma, _push, _pushVelocity, _clock;
    private Component _cameraData;
    private PropertyInfo _depthOption, _colorOption;
    private object _depthBefore, _colorBefore;

    // Driven by the presentation, eased here.
    public float Push, Darkness, ColorLoss, Clear = 1f, Warm, Impact, ImpactInverted;

    public AsuraFormCamera(Shader veil)
    {
        _veil = new Material(veil) { name = "Asura Form veil (owned)", renderQueue = VeilQueue, hideFlags = HideFlags.DontSave };
        _screen = new Mesh { name = "Asura Form screen", hideFlags = HideFlags.DontSave };
        _screen.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
        _screen.triangles = new[] { 0, 2, 1, 0, 3, 2 };
    }

    public Camera View => _camera;
    public bool IsNeutral => !_offset && _depthBefore == null && _trauma <= 0f;

    /// <summary>Finds the camera and asks it for scene depth and colour while the presentation runs.</summary>
    public bool Acquire()
    {
        if (_camera && _camera.isActiveAndEnabled) return true;
        Release();
        _camera = Camera.main;
        if (!_camera) return false;
        // By reflection only because the game assembly does not reference URP; adding it would touch every script.
        _cameraData = _camera.GetComponent("UniversalAdditionalCameraData");
        if (_cameraData)
        {
            _depthOption = _cameraData.GetType().GetProperty("requiresDepthOption"); _colorOption = _cameraData.GetType().GetProperty("requiresColorOption");
            if (_depthOption != null && _colorOption != null)
            {
                _depthBefore = _depthOption.GetValue(_cameraData); _colorBefore = _colorOption.GetValue(_cameraData);
                _depthOption.SetValue(_cameraData, Enum.Parse(_depthOption.PropertyType, "On")); _colorOption.SetValue(_cameraData, Enum.Parse(_colorOption.PropertyType, "On"));
            }
        }
        return true;
    }

    public void Shake(float amount) => _trauma = Mathf.Min(1.6f, Mathf.Max(_trauma, amount));
    public void Nudge(float amount) => _trauma = Mathf.Min(.3f, Mathf.Max(_trauma, amount));
    /// <summary>Positive velocity throws the camera away from him.</summary>
    public void Recoil(float speed) => _pushVelocity = -speed;

    public void Tick(float delta)
    {
        if (delta <= 0f) return;
        _clock += delta;
        _trauma = Mathf.MoveTowards(_trauma, 0f, delta * (1.1f + _trauma * 1.4f));
        // Underdamped: letting go overshoots outward and settles.
        for (float left = Mathf.Min(delta, .1f); left > 0f; left -= .01f)
        {
            float step = Mathf.Min(left, .01f);
            _pushVelocity += ((Push - _push) * 150f - _pushVelocity * 15f) * step; _push += _pushVelocity * step;
        }
    }

    public void Apply(Vector3 focus, float shakeScale, float flashScale, bool drawVeil)
    {
        if (!_camera) return;
        var transform = _camera.transform;
        Undo();
        Vector3 shake = Vector3.zero;
        if (_trauma > 0f && shakeScale > 0f)
        {
            float strength = _trauma * _trauma * .55f * shakeScale, speed = _clock * 24f;
            shake = transform.right * ((Mathf.PerlinNoise(speed, 3.7f) - .5f) * 2f * strength) + transform.up * ((Mathf.PerlinNoise(8.1f, speed) - .5f) * 2f * strength);
        }
        Vector3 offset = (focus - transform.position) * Mathf.Clamp(_push, -.12f, .6f) + shake;
        if (offset.sqrMagnitude > .0000001f)
        {
            _unshaken = transform.position; transform.position = _unshaken + offset; _written = transform.position; _offset = true;
        }
        if (!drawVeil || Darkness <= .002f && ColorLoss <= .002f && Warm <= .002f && Impact <= .002f) return;
        Vector3 screen = _camera.WorldToViewportPoint(focus);
        _veil.SetVector(FocusId, new Vector4(focus.x, focus.y, focus.z, Clear));
        _veil.SetVector(GradeId, new Vector4(Darkness, ColorLoss, _depthBefore != null ? 1f : 0f, _clock));
        _veil.SetVector(WarmId, new Vector4(1f, .62f, .28f, Warm));
        _veil.SetVector(ImpactId, new Vector4(Impact * flashScale, ImpactInverted, 0f, 0f));
        _veil.SetVector(ScreenFocusId, new Vector4(screen.x, screen.y, _camera.aspect, 0f));
        var parameters = new RenderParams(_veil) { camera = _camera, worldBounds = new Bounds(focus, Vector3.one * 1000f) };
        Graphics.RenderMesh(parameters, _screen, 0, Matrix4x4.identity);
    }

    private void Undo()
    {
        if (_offset && _camera && _camera.transform.position == _written) _camera.transform.position = _unshaken;
        _offset = false;
    }

    public void Release()
    {
        Undo();
        if (_cameraData && _depthBefore != null) { _depthOption.SetValue(_cameraData, _depthBefore); _colorOption.SetValue(_cameraData, _colorBefore); }
        _depthBefore = _colorBefore = null; _cameraData = null; _camera = null;
        _trauma = _push = _pushVelocity = 0f; Push = Darkness = ColorLoss = Warm = Impact = 0f; Clear = 1f;
    }

    public void Dispose() { Release(); Object.Destroy(_veil); Object.Destroy(_screen); }
}
