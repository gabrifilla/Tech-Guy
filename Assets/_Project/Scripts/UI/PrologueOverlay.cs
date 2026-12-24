using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Prólogo (Etapa 4c): screen-space presentation owned by the prologue — objective line, Ico/Dante barks that do
/// not stop the game, letterbox bars, fades, the real-world storyboard panels (cena 0) and the fusion flashes.
/// Everything is built in code from primitives (gray-box); all timing uses unscaled time so it also runs while a
/// <see cref="GameplayModal"/> has frozen the game clock.
/// </summary>
public sealed class PrologueOverlay : MonoBehaviour
{
    private static readonly Color Ink = new Color(.945f, .914f, .843f, 1), Gold = new Color(.83f, .71f, .46f, 1),
        Cyan = new Color(.30f, .92f, 1f, 1), Panel = new Color(.05f, .07f, .09f, .9f), ErrorRed = new Color(.95f, .25f, .25f, 1);

    private RectTransform _root, _panelArt;
    private TMP_Text _objective, _barkSpeaker, _barkText, _caption, _skipHint, _flash;
    private Image _fade, _barkBox, _topBar, _bottomBar, _pain;
    private float _barkUntil;
    // Barks never cut each other (playtest 13/11: lines changed too fast while walking or when enemies spawned).
    // Each one stays at least its reading time; new ones wait in line. The same line is never queued twice.
    private readonly System.Collections.Generic.Queue<(string speaker, string text, float seconds)> _barkQueue =
        new System.Collections.Generic.Queue<(string, string, float)>();
    private string _barkCurrent;

    /// <summary>True while a bark is on screen or waiting to be shown.</summary>
    public bool IsBarking => Time.unscaledTime < _barkUntil || _barkQueue.Count > 0;

    /// <summary>Seconds a line needs on screen: ~15 characters per second, never under 2.5 s.</summary>
    public static float ReadingTime(string text) => Mathf.Max(2.5f, (text?.Length ?? 0) / 15f + 1f);

    public static PrologueOverlay Create(Transform parent)
    {
        var go = new GameObject("Prologue overlay", typeof(RectTransform));
        if (parent) go.transform.SetParent(parent, false);
        var overlay = go.AddComponent<PrologueOverlay>();
        overlay.Build();
        return overlay;
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 240;
        var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        _root = (RectTransform)transform;

        _topBar = Fill("Letterbox top", _root, new Vector2(0, .88f), Vector2.one, Color.black);
        _bottomBar = Fill("Letterbox bottom", _root, Vector2.zero, new Vector2(1, .12f), Color.black);
        SetLetterbox(false);

        var objectiveBox = Fill("Objective", _root, new Vector2(.30f, .90f), new Vector2(.70f, .96f), new Color(0, 0, 0, .55f));
        _objective = Text(objectiveBox.rectTransform, "", Vector2.zero, Vector2.one, 26, Cyan, FontStyles.Bold, TextAlignmentOptions.Center);
        objectiveBox.gameObject.SetActive(false);

        _barkBox = Fill("Bark", _root, new Vector2(.25f, .70f), new Vector2(.75f, .84f), Panel);
        _barkSpeaker = Text(_barkBox.rectTransform, "", new Vector2(.03f, .60f), new Vector2(.97f, .95f), 26, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        _barkText = Text(_barkBox.rectTransform, "", new Vector2(.03f, .06f), new Vector2(.97f, .62f), 26, Ink, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        _barkBox.gameObject.SetActive(false);

        _pain = Fill("Pain", _root, Vector2.zero, Vector2.one, new Color(.7f, 0, 0, 0));
        _fade = Fill("Fade", _root, Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        _fade.raycastTarget = false;
        _panelArt = Rect("Panel art", _root, new Vector2(.2f, .25f), new Vector2(.8f, .88f));
        _caption = Text(_root, "", new Vector2(.12f, .08f), new Vector2(.88f, .22f), 34, Ink, FontStyles.Italic, TextAlignmentOptions.Center);
        _skipHint = Text(_root, "", new Vector2(.6f, .01f), new Vector2(.99f, .06f), 18, new Color(.6f, .66f, .7f, 1), FontStyles.Normal, TextAlignmentOptions.BottomRight);
        _flash = Text(_root, "", Vector2.zero, Vector2.one, 220, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
    }

    private void Update()
    {
        if (Time.unscaledTime < _barkUntil) return;
        if (_barkQueue.Count > 0) { var next = _barkQueue.Dequeue(); ShowBark(next.speaker, next.text, next.seconds); }
        else if (_barkBox.gameObject.activeSelf) { _barkBox.gameObject.SetActive(false); _barkCurrent = null; }
    }

    public void SetObjective(string text)
    {
        _objective.text = text ?? "";
        _objective.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    /// <summary>Queues a line that does not stop the game. It waits for the current one to finish its reading time.</summary>
    public void Bark(string speaker, string text, float seconds = 0f)
    {
        if (string.IsNullOrEmpty(text) || text == _barkCurrent) return;
        foreach (var queued in _barkQueue) if (queued.text == text) return;
        float duration = Mathf.Max(seconds, ReadingTime(text));
        if (Time.unscaledTime >= _barkUntil && _barkQueue.Count == 0) ShowBark(speaker, text, duration);
        else _barkQueue.Enqueue((speaker, text, duration));
    }

    private void ShowBark(string speaker, string text, float seconds)
    {
        _barkSpeaker.text = speaker ?? ""; _barkText.text = text ?? ""; _barkCurrent = text;
        _barkBox.gameObject.SetActive(true);
        _barkUntil = Time.unscaledTime + seconds;
    }

    /// <summary>Waits until every queued bark has been read (at most <paramref name="maxSeconds"/>): a control point
    /// never cuts a line in the middle.</summary>
    public IEnumerator WaitForBarks(float maxSeconds)
    {
        for (float t = 0; t < maxSeconds && IsBarking; t += Time.unscaledDeltaTime) yield return null;
    }

    public void ClearBark() { _barkQueue.Clear(); _barkUntil = 0; _barkCurrent = null; _barkBox.gameObject.SetActive(false); }

    /// <summary>Pain beat (fusion): red pulses with a big shout on top, shaky only if screen shake is on.</summary>
    public IEnumerator Pain(string[] shouts, float each)
    {
        foreach (string shout in shouts)
        {
            _flash.text = shout; _flash.fontSize = 120;
            for (float t = 0; t < each; t += Time.unscaledDeltaTime)
            {
                float k = t / each;
                _pain.color = new Color(.7f, 0, 0, Mathf.Sin(k * Mathf.PI) * .55f);
                _flash.rectTransform.anchoredPosition = GamePreferences.ScreenShake ? UnityEngine.Random.insideUnitCircle * 14f * (1f - k * .5f) : Vector2.zero;
                yield return null;
            }
        }
        _flash.text = ""; _flash.fontSize = 220; _flash.rectTransform.anchoredPosition = Vector2.zero;
        _pain.color = new Color(.7f, 0, 0, 0);
    }

    public void SetLetterbox(bool on) { _topBar.gameObject.SetActive(on); _bottomBar.gameObject.SetActive(on); }

    public void SetFade(float alpha, Color color) { color.a = Mathf.Clamp01(alpha); _fade.color = color; }

    public IEnumerator Fade(float from, float to, float duration, Color color)
    {
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        { SetFade(Mathf.Lerp(from, to, t / duration), color); yield return null; }
        SetFade(to, color);
    }

    /// <summary>Cena 0. Enter/Space/click advance a panel; Esc skips the whole sequence.</summary>
    public IEnumerator PlayPanels(string[] captions)
    {
        SetFade(1, Color.black);
        _skipHint.text = "Enter / Espaço / clique: continuar   ·   Esc: pular";
        for (int i = 0; i < captions.Length; i++)
        {
            DrawPanel(i);
            _caption.text = captions[i];
            float shown = 0;
            yield return null;
            while (true)
            {
                shown += Time.unscaledDeltaTime;
                if (EscapePressed()) { EndPanels(); yield break; }
                if (shown > .35f && AdvancePressed() || shown > 7f) break;
                yield return null;
            }
        }
        EndPanels();
    }

    private void EndPanels()
    {
        ClearPanelArt(); _caption.text = ""; _skipHint.text = "";
    }

    public IEnumerator FlashWords(string[] words, float each)
    {
        foreach (string word in words)
        {
            _flash.text = word; SetFade(.85f, Color.black);
            yield return WaitUnscaled(each * .6f);
            _flash.text = ""; SetFade(.2f, Color.white);
            yield return WaitUnscaled(each * .4f);
        }
        _flash.text = ""; SetFade(0, Color.black);
    }

    public static IEnumerator WaitUnscaled(float seconds)
    {
        for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private static bool AdvancePressed()
    {
        var keyboard = Keyboard.current; var mouse = Mouse.current;
        return keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            || mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    private static bool EscapePressed() => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

    // ---- Storyboard placeholders (cena 0). Gray-box drawings made of rectangles; final art is pending. ----
    private void ClearPanelArt() { for (int i = _panelArt.childCount - 1; i >= 0; i--) Destroy(_panelArt.GetChild(i).gameObject); }

    private void DrawPanel(int index)
    {
        ClearPanelArt();
        var frame = Fill("Frame", _panelArt, Vector2.zero, Vector2.one, new Color(.02f, .03f, .05f, 1)).rectTransform;
        switch (index)
        {
            case 0: // Monitor with the editor console full of errors.
                Fill("Monitor", frame, new Vector2(.12f, .12f), new Vector2(.88f, .9f), new Color(.08f, .1f, .14f, 1));
                Text(frame, "TechGuy — build_0347", new Vector2(.15f, .8f), new Vector2(.85f, .88f), 26, Ink, FontStyles.Bold, TextAlignmentOptions.Left);
                for (int line = 0; line < 7; line++)
                    Text(frame, "error CS" + (1001 + line * 37) + ": …", new Vector2(.15f, .68f - line * .075f), new Vector2(.85f, .74f - line * .075f), 22, ErrorRed, FontStyles.Normal, TextAlignmentOptions.Left);
                Text(frame, "214 erros", new Vector2(.6f, .14f), new Vector2(.86f, .22f), 26, ErrorRed, FontStyles.Bold, TextAlignmentOptions.Right);
                break;
            case 1: // Desk: three cups and the post-it.
                Fill("Desk", frame, new Vector2(0, 0), new Vector2(1, .35f), new Color(.16f, .11f, .08f, 1));
                for (int cup = 0; cup < 3; cup++) Fill("Cup", frame, new Vector2(.12f + cup * .1f, .3f), new Vector2(.19f + cup * .1f, .5f), new Color(.85f, .82f, .76f, 1));
                var note = Fill("Post-it", frame, new Vector2(.55f, .4f), new Vector2(.85f, .8f), new Color(.98f, .86f, .25f, 1)).rectTransform;
                note.localRotation = Quaternion.Euler(0, 0, -6);
                Text(note, "DEMO SEXTA!!", Vector2.zero, Vector2.one, 40, new Color(.15f, .1f, .05f, 1), FontStyles.Bold, TextAlignmentOptions.Center);
                Text(frame, "03:47", new Vector2(.05f, .85f), new Vector2(.4f, .97f), 34, Cyan, FontStyles.Bold, TextAlignmentOptions.Left);
                break;
            case 2: // Project folder with the forgotten NPC.
                Fill("Explorer", frame, new Vector2(.15f, .1f), new Vector2(.85f, .9f), new Color(.1f, .12f, .16f, 1));
                string[] entries = { "Cenas/", "Personagens/", "   Player_Dante.prefab", "   Inimigo_Grunt.prefab", "   NPC_desconhecido (TODO)", "Audio/" };
                for (int e = 0; e < entries.Length; e++)
                {
                    bool highlight = e == 4;
                    if (highlight) Fill("Highlight", frame, new Vector2(.17f, .74f - e * .1f), new Vector2(.83f, .82f - e * .1f), new Color(.3f, .92f, 1f, .25f));
                    Text(frame, entries[e], new Vector2(.2f, .74f - e * .1f), new Vector2(.83f, .82f - e * .1f), 26, highlight ? Cyan : Ink, highlight ? FontStyles.Bold : FontStyles.Normal, TextAlignmentOptions.Left);
                }
                break;
            case 3: // Dante at the desk, monitor glow.
                Fill("Glow", frame, new Vector2(.55f, .3f), new Vector2(.95f, .85f), new Color(.2f, .45f, .6f, .6f));
                Fill("Head", frame, new Vector2(.3f, .55f), new Vector2(.42f, .75f), new Color(.12f, .12f, .14f, 1));
                Fill("Body", frame, new Vector2(.22f, .1f), new Vector2(.5f, .56f), new Color(.1f, .1f, .12f, 1));
                Fill("Hand", frame, new Vector2(.36f, .62f), new Vector2(.44f, .7f), new Color(.2f, .2f, .22f, 1));
                break;
            default: // Black: he is gone.
                break;
        }
    }

    // ---- UI helpers ----
    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform; rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image Fill(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        var image = Rect(name, parent, min, max).gameObject.AddComponent<Image>();
        image.color = color; image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Text(Transform parent, string value, Vector2 min, Vector2 max, float size, Color color, FontStyles style, TextAlignmentOptions alignment)
    {
        var text = Rect("Text", parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset) text.font = TMP_Settings.defaultFontAsset;
        text.text = value; text.fontSize = size; text.color = color; text.fontStyle = style; text.alignment = alignment;
        text.raycastTarget = false; text.richText = false; text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }
}
