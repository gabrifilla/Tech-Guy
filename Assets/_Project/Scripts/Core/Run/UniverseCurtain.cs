using System.Collections;
using UnityEngine;

/// <summary>
/// Black screen inside one scene, while a universe is taken down and the next is built. The game is held by <see cref="GameplayModal"/>
/// until the picture is halfway back. <see cref="SceneTransition"/> does the same for a change of scene.
/// </summary>
public sealed class UniverseCurtain : MonoBehaviour
{
    private const float DarkenSeconds = .3f, ClearSeconds = .5f, SettledFrame = .1f;
    private const int SettledFrames = 2, SettleLimit = 30;

    private CharControlScript _controls;
    private bool _holding;
    /// <summary>0 is clear, 1 is fully black.</summary>
    public float Darkness { get; private set; }
    /// <summary>Longest frame with the screen fully black, and longest one outside it, in seconds.</summary>
    public float LongestDarkFrame { get; private set; }
    public float LongestVisibleFrame { get; private set; }

    public static UniverseCurtain Create(Transform parent, CharControlScript controls)
    {
        var curtain = new GameObject("Cortina entre universos").AddComponent<UniverseCurtain>();
        curtain.transform.SetParent(parent, false); curtain._controls = controls; curtain.Hold(true); return curtain;
    }

    /// <summary>Ends with the black already on screen, so the long frame can start.</summary>
    public IEnumerator Close() { yield return Fade(1f, DarkenSeconds); yield return null; yield return null; }

    /// <summary>Waits for the new universe to run smoothly, then clears and goes away.</summary>
    public IEnumerator Open()
    {
        for (int settled = 0, frame = 0; settled < SettledFrames && frame < SettleLimit; frame++)
        { yield return null; settled = Time.unscaledDeltaTime < SettledFrame ? settled + 1 : 0; }
        yield return Fade(0f, ClearSeconds);
        Destroy(gameObject);
    }

    private IEnumerator Fade(float target, float seconds)
    {
        while (!Mathf.Approximately(Darkness, target))
        {
            yield return null;
            Darkness = Mathf.MoveTowards(Darkness, target, Mathf.Min(Time.unscaledDeltaTime, .05f) / seconds); // a long frame must not eat the fade
            if (target < .5f && Darkness < .5f) Hold(false);
        }
    }

    private void Update()
    {
        // The time of a frame is only known in the next one, and it was drawn with the darkness still set here.
        if (Darkness >= 1f) LongestDarkFrame = Mathf.Max(LongestDarkFrame, Time.unscaledDeltaTime);
        else LongestVisibleFrame = Mathf.Max(LongestVisibleFrame, Time.unscaledDeltaTime);
    }

    private void Hold(bool hold)
    {
        if (_holding == hold) return;
        _holding = hold;
        if (hold) GameplayModal.Enter(); else GameplayModal.Exit(_controls);
    }

    private void OnGUI()
    {
        GUI.depth = int.MinValue;
        if (Event.current.type == EventType.Repaint)
        {
            var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, Darkness);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = old;
        }
        else if (_holding && Event.current.type != EventType.Layout) Event.current.Use();
    }

    private void OnDestroy() => Hold(false);
}
