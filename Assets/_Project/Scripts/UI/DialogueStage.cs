using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Who stands in front of Dante. None keeps the 3D scene behind the text (prologue, rescue capsules).</summary>
public enum DialoguePortrait { None, Ico, Unknown1, Unknown2, Unknown3 }

/// <summary>
/// The picture of a conversation: characters, the light on whoever speaks, and the text always in the same place. A
/// <see cref="DialoguePanel"/> drives it; when one panel closes and the next opens right away (arrival at the Nexus) the
/// same stage stays on, so the game does not blink between two lines. Unscaled time: the game clock is frozen.
/// </summary>
public sealed class DialogueStage : MonoBehaviour
{
    private const float CrossFade = .22f, HideOld = .1f, OpenFade = .15f, CloseFade = .15f, TextWidth = 1400f;
    private const int LingerFrames = 3;
    private static readonly Color Listening = new Color32(115, 115, 115, 255);
    private static DialogueStage _leaving;

    /// <summary>Two pictures in the same place: the new one appears over the old one, which only then goes away.</summary>
    private sealed class Layer
    {
        private readonly Image _old, _new;
        private float _time = float.MaxValue;
        public Layer(string name, Transform oldParent, Transform newParent)
        {
            _old = ScreenKit.Picture(ScreenKit.Stretch(name + " anterior", oldParent), null, Color.clear);
            _new = ScreenKit.Picture(ScreenKit.Stretch(name, newParent), null, Color.clear);
            _old.enabled = _new.enabled = false;
        }
        public void Show(Sprite sprite, bool instant)
        {
            if (_new.enabled ? _new.sprite == sprite : !sprite) return;
            _old.sprite = _new.sprite; _old.enabled = _new.enabled && !instant;
            _new.sprite = sprite; _new.enabled = sprite;
            _time = instant ? float.MaxValue : 0f;
            Tick(0f);
        }
        public void Tick(float delta)
        {
            if (_time < CrossFade + HideOld) _time += delta;
            _new.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_time / CrossFade));
            float left = _new.enabled ? 1f - Mathf.Clamp01((_time - CrossFade) / HideOld) : 1f - Mathf.Clamp01(_time / CrossFade);
            _old.color = new Color(1f, 1f, 1f, left);
            if (left <= 0f) _old.enabled = false;
        }
    }

    private CanvasGroup _group;
    private GameObject _background;
    private Layer _light, _dante;
    private Image _other, _eye, _dash;
    private TMP_Text _name, _line, _continue, _key;
    private RectTransform _keyBox;
    private DialoguePortrait _portrait;
    private bool _opened, _closing, _otherSpeaks;
    private int _linger;
    private float _textTime;

    /// <summary>The stage that is still on screen from the previous line, or a new one.</summary>
    public static DialogueStage Open()
    {
        var stage = _leaving;
        _leaving = null;
        if (!stage)
        {
            stage = new GameObject("Dialogue stage", typeof(RectTransform)).AddComponent<DialogueStage>();
            stage.Build();
        }
        stage._closing = false;
        return stage;
    }

    private void Build()
    {
        ScreenKit.OverlayCanvas(gameObject, 260, fitInside: true);
        _group = gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f;
        // The light pictures in Resources already include the background: blending them here in linear color showed their edge.
        // Background, lights and veil cover any aspect; the characters and the text keep the 16:9 frame at the bottom.
        var background = ScreenKit.Stretch("Fundo", transform);
        ScreenKit.Picture(background, ScreenKit.Sprite("conversa/fundo"), Color.white); _background = background.gameObject;
        var lights = ScreenKit.Stretch("Luz", transform);
        _light = new Layer("Luz", lights, lights);
        var people = Frame("Personagens", 0f);
        _dante = new Layer("Dante", people, people);
        _other = ScreenKit.Picture(ScreenKit.Stretch("Desconhecido", people), null, Color.white); _other.enabled = false;
        ScreenKit.Picture(ScreenKit.Stretch("Véu", transform), ScreenKit.Sprite("conversa/veu_texto"), Color.white);
        var frame = Frame("Texto", 0f);
        Vector2 corner = ScreenKit.TopLeft;
        _eye = ScreenKit.Picture(ScreenKit.Place("Olho", frame, corner, 290.5f, 819.5f, 35, 11), ScreenKit.Sprite("hud/marcador_selecao"), Color.white);
        _dash = ScreenKit.Picture(ScreenKit.Place("Traço", frame, corner, 294, 823.5f, 34, 3), null, Color.white);
        _name = ScreenKit.Text("Nome", frame, corner, 360, 833, 900, 29, ScreenKit.Ink);
        _line = ScreenKit.Text("Fala", frame, corner, 360, 895, TextWidth, 38, ScreenKit.Ink, lineHeight: 1.36f);
        _continue = ScreenKit.Text("Continuar", frame, corner, 1770, 1021, 200, 20, ScreenKit.Muted, HorizontalAlignmentOptions.Right);
        _keyBox = ScreenKit.Place("Tecla", frame, corner, 1603, 1001, 66, 28);
        var box = ScreenKit.Picture(_keyBox, ScreenKit.Sprite("hud/tecla_fundo"), Color.white);
        box.type = Image.Type.Sliced; box.pixelsPerUnitMultiplier = 2.2f;
        _key = ScreenKit.Text("Enter", _keyBox, corner, 0, 20.5f, 66, 18, ScreenKit.KeyInk, HorizontalAlignmentOptions.Center);
        _key.text = "Enter";
        _key.rectTransform.anchorMin = new Vector2(0, 1); _key.rectTransform.anchorMax = Vector2.one;
        _key.rectTransform.sizeDelta = new Vector2(0, 10);
        _key.rectTransform.anchoredPosition = new Vector2(0, _key.rectTransform.anchoredPosition.y);
    }

    private RectTransform Frame(string name, float bottom)
    {
        var rect = ScreenKit.Stretch(name, transform);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
        rect.sizeDelta = ScreenKit.Reference; rect.anchoredPosition = new Vector2(0f, bottom);
        return rect;
    }

    public void Present(DialoguePortrait portrait, string speaker, string line, bool last)
    {
        bool dante = speaker == PrologueScript.Dante, first = !_opened;
        _opened = true;
        bool cut = first || portrait != _portrait;
        _portrait = portrait;
        _background.SetActive(portrait != DialoguePortrait.None);
        if (portrait == DialoguePortrait.None)
        {
            _light.Show(null, true); _dante.Show(null, true); _other.enabled = false;
        }
        else if (portrait == DialoguePortrait.Ico)
        {
            _light.Show(ScreenKit.Sprite(dante ? "conversa/luz_dante" : "conversa/luz_ico"), cut);
            _dante.Show(ScreenKit.Sprite(dante ? "conversa/par_dante_falando" : "conversa/par_ico_falando"), cut);
            _other.enabled = false;
        }
        else
        {
            _light.Show(ScreenKit.Sprite(dante ? "conversa/luz_dante" : "conversa/luz_desconhecido"), cut);
            _dante.Show(ScreenKit.Sprite(dante ? "conversa/dante_falando" : "conversa/dante_ouvindo"), cut);
            _other.sprite = ScreenKit.Sprite("conversa/desconhecido_" + (portrait - DialoguePortrait.Unknown1 + 1)); _other.enabled = true;
            _otherSpeaks = !dante;
            if (cut) _other.color = dante ? Listening : Color.white;
        }
        Color accent = ScreenKit.SpeakerColor(speaker);
        _name.text = speaker ?? ""; _name.color = accent;
        bool eye = speaker == Rapport.IcoDisplayName;
        _eye.enabled = eye; _dash.enabled = !eye && !string.IsNullOrEmpty(speaker); _dash.color = accent;
        _line.text = line ?? "";
        // Two lines at the normal size; a longer one shrinks and takes three.
        _line.fontSize = 38f; _line.lineSpacing = 17.5f;
        if (_line.GetPreferredValues(_line.text, TextWidth, 0f).y > 38f * 1.36f * 2.3f) { _line.fontSize = 31f; _line.lineSpacing = 10f; }
        _textTime = 0f; _line.alpha = 0f;
        _continue.text = last ? "Fechar" : "Continuar";
        _keyBox.anchoredPosition = new Vector2(1770f - _continue.preferredWidth - 9f - _keyBox.sizeDelta.x, _keyBox.anchoredPosition.y);
    }

    /// <summary>Leaves the screen, unless another line takes this stage in the next few frames.</summary>
    public void Leave()
    {
        if (_leaving && _leaving != this) Destroy(_leaving.gameObject);
        _leaving = this; _closing = true; _linger = LingerFrames;
    }

    private void Update()
    {
        // Loading the pictures makes a long first frame; it must not eat the fade.
        float delta = Mathf.Min(Time.unscaledDeltaTime, .05f);
        _light.Tick(delta); _dante.Tick(delta);
        if (_other.enabled) _other.color = Step(_other.color, _otherSpeaks ? Color.white : Listening, delta / CrossFade);
        _textTime += delta; _line.alpha = Mathf.Clamp01(_textTime / .12f);
        if (!_closing) { _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, delta / OpenFade); return; }
        if (_linger-- > 0) return;
        _group.alpha = Mathf.MoveTowards(_group.alpha, 0f, delta / CloseFade);
        if (_group.alpha <= 0f) Destroy(gameObject);
    }

    private static Color Step(Color from, Color to, float amount) => new Color(Mathf.MoveTowards(from.r, to.r, amount),
        Mathf.MoveTowards(from.g, to.g, amount), Mathf.MoveTowards(from.b, to.b, amount), 1f);

    private void OnDestroy() { if (_leaving == this) _leaving = null; }
}
