using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One scale of the action bar: drawing, cooldown veil with the seconds left, current key and a small counter.</summary>
public sealed class SkillSlotView : MonoBehaviour
{
    [SerializeField] private Image _icon;
    [SerializeField] private SkillGlyphGraphic _glyph;
    [SerializeField] private Image _cooldown;
    [SerializeField] private RectTransform _cooldownEdge;
    [SerializeField] private Image _frame;
    [SerializeField] private Image _flash;
    [SerializeField] private TMP_Text _key;
    [SerializeField] private RectTransform _keyBox;
    [SerializeField] private RectTransform _mouse;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _counter;
    [SerializeField] private TMP_Text _timer;
    [SerializeField] private Sprite _readyFrame, _coolingFrame;
    [SerializeField, Tooltip("Desenhos da Manopla e da esquiva, na ordem de SkillGlyphKind.")] private Sprite[] _drawings;

    private float _flashUntil;
    private Color _flashColor;
    private KeyCode _shownKey = (KeyCode)(-1);
    private string _shownName;
    private int _shownTenths = -1;
    private bool _wasCooling;
    public RectTransform Rect => (RectTransform)transform;
    public string Status { get; private set; }

    public void Present(Ability ability, KeyCode key, float remaining, float ratio, bool active, bool hasMana, bool requirement,
        string actionName = null, string unavailableStatus = null, string counter = null)
    {
        PresentKey(key);
        _counter.text = counter ?? "";
        if (!ability)
        {
            PresentName("VAZIO"); PresentTime(0f); PresentVeil(0f);
            _glyph.enabled = _icon.enabled = false; _frame.sprite = _coolingFrame; Status = "Vazio";
            _flash.enabled = false; _wasCooling = false;
            return;
        }
        PresentName(actionName ?? ability.DisplayName);
        bool cooling = remaining > 0f, blocked = !hasMana || !requirement;
        // The Manopla and the dash have a drawing; other weapons keep their symbol inside the same scale.
        int kind = (int)ability.Glyph;
        bool own = ability is BreakerGauntletAbility || ability is DashScript;
        var drawing = own && kind < _drawings.Length ? _drawings[kind] : null;
        bool eye = ability is BreakerGauntletAbility gauntlet && gauntlet.AsuraBurst;
        float light = blocked ? .45f : cooling ? .85f : 1f;
        _icon.enabled = drawing; _icon.sprite = drawing; _icon.color = new Color(light, light, light);
        _glyph.enabled = !drawing && !eye;
        if (_glyph.enabled)
        {
            _glyph.SetKind(ability.Glyph);
            Color accent = ability.AccentColor;
            _glyph.color = new Color(accent.r * light, accent.g * light, accent.b * light);
        }
        _frame.sprite = cooling || blocked ? _coolingFrame : _readyFrame;
        PresentVeil(cooling ? ratio : 0f);
        PresentTime(remaining);
        if (_wasCooling && !cooling) { _flashUntil = Time.unscaledTime + .45f; _flashColor = Color.white; }
        _wasCooling = cooling;
        Status = cooling ? _timer.text : active ? "EM USO" : !hasMana ? "SEM MANA" : !requirement ? unavailableStatus ?? "CARREGAR" : "";
        float glow = Mathf.Clamp01((_flashUntil - Time.unscaledTime) / .45f);
        Color shine = _flashColor;
        if (active && glow <= 0f) { shine = Color.white; glow = .75f + .25f * Mathf.Sin(Time.unscaledTime * 9f); }
        shine.a = glow;
        _flash.enabled = glow > 0f; _flash.color = shine;
    }

    /// <summary>Names stay out of the fight: they show under the keys while the cursor is on the bar.</summary>
    public void ShowName(bool show) { if (_name.enabled != show) _name.enabled = show; }

    public void Flash(bool success)
    {
        _flashUntil = Time.unscaledTime + .45f;
        _flashColor = success ? Color.white : new Color(1f, .25f, .22f);
    }

    private void PresentKey(KeyCode key)
    {
        if (key == _shownKey) return;
        _shownKey = key;
        _key.text = GamePreferences.KeyLabel(key);
        _key.fontSize = _key.text.Length > 2 ? 15f : 17f;
        bool left = key == KeyCode.Mouse0, mouse = left || key == KeyCode.Mouse1;
        _mouse.gameObject.SetActive(mouse); _keyBox.gameObject.SetActive(!mouse);
        _mouse.localScale = new Vector3(left ? -1f : 1f, 1f, 1f);
        if (!mouse) _keyBox.sizeDelta = new Vector2(Mathf.Max(34f, _key.preferredWidth + 20f), _keyBox.sizeDelta.y);
    }

    private void PresentName(string value)
    {
        if (value == _shownName) return;
        _shownName = value; _name.text = value.ToUpperInvariant();
    }

    private void PresentTime(float remaining)
    {
        int tenths = remaining > 0f ? Mathf.CeilToInt(remaining * 10f) : 0;
        if (tenths == _shownTenths) return;
        _shownTenths = tenths;
        _timer.text = tenths == 0 ? "" : tenths >= 100 ? ((tenths + 9) / 10).ToString() : tenths / 10 + "," + tenths % 10;
    }

    private void PresentVeil(float ratio)
    {
        ratio = Mathf.Clamp01(ratio);
        bool show = ratio > 0f;
        _cooldown.enabled = show;
        if (_cooldownEdge.gameObject.activeSelf != show) _cooldownEdge.gameObject.SetActive(show);
        if (!show) return;
        _cooldown.fillAmount = ratio;
        // The line follows the sides of the scale: 78.6% wide at the top, full at 56.5% of the height, a point below.
        float width = ratio < .565f ? Mathf.Lerp(.786f, 1f, ratio / .565f) : Mathf.Lerp(1f, 0f, (ratio - .565f) / .435f);
        Rect area = _cooldown.rectTransform.rect;
        _cooldownEdge.sizeDelta = new Vector2(area.width * width, _cooldownEdge.sizeDelta.y);
        _cooldownEdge.anchoredPosition = new Vector2(0f, -area.height * ratio);
    }
}
