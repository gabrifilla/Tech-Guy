using UnityEngine;

/// <summary>
/// Owns the slowed world of the entrance. Lives on its own object, across scene loads, because the pause menu captures
/// the slowed scale and writes it back on resume: only something that outlives the player can undo that write.
/// Pause (0) and hit-stop (0.0001) always win; this clock never writes over them.
/// </summary>
public sealed class AsuraFormClock : MonoBehaviour
{
    private const float FrozenByOthers = .001f, LongestHold = 4f;

    private Object _owner;
    private float _written = -1f;
    private bool _released;
    private float _held;

    public static AsuraFormClock Begin(Object owner)
    {
        var clock = new GameObject("Relógio da Forma Asura") { hideFlags = HideFlags.DontSave }.AddComponent<AsuraFormClock>();
        DontDestroyOnLoad(clock.gameObject);
        clock._owner = owner;
        return clock;
    }

    public void Hold(float scale)
    {
        if (_released || Time.timeScale <= FrozenByOthers) return;
        _written = Mathf.Clamp(scale, .01f, 1f);
        Time.timeScale = _written;
    }

    /// <summary>Back to normal now, or on the first frame in which the pause or the hit-stop lets go.</summary>
    public void Release()
    {
        if (_released) return;
        _released = true; _owner = null;
        Restore();
    }

    private void Update()
    {
        if (Time.timeScale > 0f) _held += Time.unscaledDeltaTime;
        // The owner is gone, or stopped answering: the world never stays slow because of a visual effect.
        if (!_released && (!_owner || _held > LongestHold)) _released = true;
        if (_released) Restore();
    }

    private void Restore()
    {
        if (Time.timeScale <= FrozenByOthers) return;
        if (_written > 0f && Mathf.Approximately(Time.timeScale, _written)) Time.timeScale = 1f;
        _written = -1f;
        Destroy(gameObject);
    }
}
