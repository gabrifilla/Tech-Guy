using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Changes scene behind black: darkens, loads with the screen already black, waits for the new scene to be built and
/// drawn, then clears. The game is held by <see cref="GameplayModal"/> while it is dark, so nothing starts unseen.
/// It owns its clock and always clears, even when the load fails or the new scene refuses to run.
/// </summary>
public sealed class SceneTransition : MonoBehaviour
{
    private const float DarkenSeconds = .25f, ClearSeconds = .4f, LoadLimit = 20f;
    /// <summary>The first frames of a scene are the long ones: a frame this short means it is running.</summary>
    private const float SettledFrame = .1f;
    private const int SettledFrames = 2, SettleLimit = 30;

    private static SceneTransition _current;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NewPlay() => _current = null;

    private float _alpha;
    private bool _holding, _loading;

    public static bool IsActive => _current;
    /// <summary>0 is clear, 1 is fully black.</summary>
    public static float Darkness => _current ? _current._alpha : 0f;

    /// <summary><paramref name="done"/> gets true once the scene is in, false when it could not start loading.</summary>
    public static void Load(string scene, Action<bool> done = null)
    {
        if (_current && _current._loading) { done?.Invoke(false); return; }
        if (!_current)
        {
            var root = new GameObject("Scene transition"); DontDestroyOnLoad(root);
            ScreenKit.OverlayCanvas(root, short.MaxValue); root.AddComponent<GraphicRaycaster>();
            // Only stops the clicks: the black is drawn in OnGUI, over the texts the game still draws there.
            ScreenKit.Picture(ScreenKit.Stretch("Clicks", root.transform), null, Color.clear).raycastTarget = true;
            _current = root.AddComponent<SceneTransition>();
        }
        _current.StopAllCoroutines(); _current._loading = true;
        _current.StartCoroutine(_current.Run(scene, done));
    }

    private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

    private IEnumerator Run(string scene, Action<bool> done)
    {
        Hold(true);
        yield return Fade(1f, DarkenSeconds);
        yield return null; yield return null; // The black has to be on screen before the long frame.
        AsyncOperation load = null;
        try { load = SceneManager.LoadSceneAsync(scene); }
        catch (Exception exception) { Debug.LogException(exception); }
        if (load == null) { Debug.LogError("Scene could not be loaded: " + scene, this); _loading = false; done?.Invoke(false); }
        else
        {
            float limit = Time.realtimeSinceStartup + LoadLimit;
            while (!load.isDone && Time.realtimeSinceStartup < limit) yield return null;
            _loading = false;
            if (load.isDone) done?.Invoke(true); else Debug.LogError("Scene is taking too long to load: " + scene, this);
            for (int settled = 0, frame = 0; settled < SettledFrames && frame < SettleLimit; frame++)
            { yield return null; settled = Time.unscaledDeltaTime < SettledFrame ? settled + 1 : 0; }
        }
        yield return Fade(0f, ClearSeconds);
        Destroy(gameObject);
    }

    private IEnumerator Fade(float target, float seconds)
    {
        while (!Mathf.Approximately(_alpha, target))
        {
            yield return null;
            // A long frame must not eat the fade.
            _alpha = Mathf.MoveTowards(_alpha, target, Mathf.Min(Time.unscaledDeltaTime, .05f) / seconds);
            if (target < .5f && _alpha < .5f) Hold(false);
        }
    }

    private void Hold(bool hold)
    {
        if (_holding == hold) return;
        _holding = hold;
        if (hold) GameplayModal.Enter(); else GameplayModal.Exit(FindFirstObjectByType<CharControlScript>());
    }

    // Someone else changed scene after ours came in: this one has nothing left to cover.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) { if (!_loading && mode == LoadSceneMode.Single) DestroyImmediate(gameObject); }

    private void OnGUI()
    {
        GUI.depth = int.MinValue;
        var type = Event.current.type;
        if (type == EventType.Repaint)
        {
            var old = GUI.color; GUI.color = new Color(0f, 0f, 0f, _alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = old;
        }
        else if (_holding && type != EventType.Layout) Event.current.Use();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Hold(false);
        if (_current == this) _current = null;
    }
}
