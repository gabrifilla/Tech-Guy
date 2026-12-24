using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Small line at the bottom-left while the game keeps running: it never pauses, never takes input and leaves by itself.
/// Lines never cut each other (playtest 13/11): each one stays at least its reading time and new ones wait in line; the same
/// line is never queued twice. Unscaled time, so a frozen clock does not hold a line on screen.
/// </summary>
public sealed class CombatSpeech : MonoBehaviour
{
    private const float FadeIn = .15f, FadeOut = .3f, WithShield = 172f, WithoutShield = 60f;
    private readonly Queue<(string speaker, string text, float seconds)> _queue = new Queue<(string, string, float)>();
    private CanvasGroup _group;
    private GameObject _shield;
    private TMP_Text _speaker, _text;
    private string _current;
    private float _until;

    /// <summary>True while a line is on screen or waiting to be shown.</summary>
    public bool IsSpeaking => Time.unscaledTime < _until || _queue.Count > 0;

    /// <summary>Seconds a line needs on screen: ~15 characters per second, never under 2.5 s.</summary>
    public static float ReadingTime(string text) => Mathf.Max(2.5f, (text?.Length ?? 0) / 15f + 1f);

    public static CombatSpeech Create(Transform owner, int sortingOrder = 60)
    {
        var root = new GameObject("Combat speech", typeof(RectTransform));
        if (owner) root.transform.SetParent(owner, false);
        var speech = root.AddComponent<CombatSpeech>();
        speech.Build(sortingOrder);
        return speech;
    }

    private void Build(int sortingOrder)
    {
        ScreenKit.OverlayCanvas(gameObject, sortingOrder);
        _group = gameObject.AddComponent<CanvasGroup>(); _group.blocksRaycasts = _group.interactable = false; _group.alpha = 0f;
        Vector2 corner = ScreenKit.BottomLeft;
        ScreenKit.Picture(ScreenKit.Place("Shade", transform, corner, 0, 780, 900, 300), ScreenKit.Sprite("hud/sombra_canto"), ScreenKit.Shade);
        var shield = ScreenKit.Place("Ico", transform, corner, 50.2f, 919.4f, 107.5f, 107.5f);
        ScreenKit.Picture(shield, ScreenKit.Sprite("hud/fala_escudo"), Color.white);
        _shield = shield.gameObject;
        _speaker = ScreenKit.Text("Speaker", transform, corner, WithShield, 945, 760, 18, ScreenKit.Ico, contour: true);
        _text = ScreenKit.Text("Line", transform, corner, WithShield, 980, 760, 26, ScreenKit.Ink, contour: true, lineHeight: 1.32f);
    }

    /// <summary>Queues a line. It waits for the current one to finish its reading time.</summary>
    public void Say(string speaker, string text, float seconds = 0f)
    {
        if (string.IsNullOrEmpty(text) || text == _current) return;
        foreach (var queued in _queue) if (queued.text == text) return;
        float duration = Mathf.Max(seconds, ReadingTime(text));
        if (!IsSpeaking) Show(speaker, text, duration); else _queue.Enqueue((speaker, text, duration));
    }

    public void Clear() { _queue.Clear(); _until = 0f; _current = null; _group.alpha = 0f; }

    private void Show(string speaker, string text, float seconds)
    {
        bool ico = speaker == Rapport.IcoDisplayName;
        _shield.SetActive(ico);
        float x = ico ? WithShield : WithoutShield;
        MoveTo(_speaker, x); MoveTo(_text, x);
        _speaker.text = speaker ?? ""; _speaker.color = ScreenKit.SpeakerColor(speaker);
        _text.text = text; _current = text;
        _until = Time.unscaledTime + seconds;
    }

    private static void MoveTo(TMP_Text text, float x)
    { var rect = text.rectTransform; rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y); }

    private void Update()
    {
        bool showing = Time.unscaledTime < _until;
        if (!showing && _queue.Count > 0) { var next = _queue.Dequeue(); Show(next.speaker, next.text, next.seconds); showing = true; }
        if (!showing) _current = null;
        float target = showing ? 1f : 0f;
        if (_group.alpha != target) _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime / (showing ? FadeIn : FadeOut));
    }
}
