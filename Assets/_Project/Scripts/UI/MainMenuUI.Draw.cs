using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drawing of the title pages: everything on the left, Dante's scene on the right. Numbers are pixels of the 1920x1080
/// picture approved on 24/12/2026, scaled to the window without GUI.matrix so the text stays sharp.
/// </summary>
public sealed partial class MainMenuUI
{
    private const float LeftEdge = 150f, RowX = 206f, ValueX = 540f, EntryFade = .35f;
    private static readonly Color Ink = new Color32(238, 243, 251, 255), Idle = new Color32(154, 169, 198, 255), RowInk = new Color32(169, 182, 205, 255),
        Value = new Color32(195, 206, 219, 255), Accent = new Color32(217, 179, 255, 255), Arrow = new Color32(143, 111, 208, 255),
        Note = new Color32(152, 167, 185, 255), TabIdle = new Color32(135, 151, 180, 255), Purple = new Color32(176, 107, 255, 255);
    private static readonly string[] Tabs = { "Vídeo", "Áudio", "Controles" };
    private static readonly string[] VideoRows = { "Modo de tela", "Resolução", "Qualidade gráfica", "Sincronização vertical", "Tremor de tela", "Contorno do Dante" };
    private readonly Dictionary<int, GUIStyle> _styles = new Dictionary<int, GUIStyle>();
    private readonly GUIContent _content = new GUIContent();
    private Font _font;
    private Texture2D _logoArt, _eyeArt, _veil;
    private float _scale = 1f, _top, _alpha = 1f;
    private Vector2 _pointer;
    private bool _pointerMoved, _pointerKnown;

    private void LoadArt()
    {
        if (_font) return;
        _font = Resources.Load<Font>(SkillScreenArt.Folder + "fonte");
        _logoArt = Resources.Load<Texture2D>(ScreenKit.Folder + "logo/logo_duas_linhas");
        _eyeArt = Resources.Load<Texture2D>(ScreenKit.Folder + "hud/marcador_selecao");
        _veil = Resources.Load<Texture2D>(ScreenKit.Folder + "logo/degrade_menu");
    }

    private Rect Area(float x, float y, float width, float height) => new Rect(x * _scale, _top + y * _scale, width * _scale, height * _scale);

    private GUIStyle Style(int size)
    {
        if (!_styles.TryGetValue(size, out var style))
        {
            style = new GUIStyle { font = _font, fontSize = Mathf.Max(1, Mathf.RoundToInt(size * _scale)), alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
            style.normal.textColor = Color.white; _styles[size] = style;
        }
        return style;
    }

    private Color Faded(Color color) => new Color(color.r, color.g, color.b, color.a * _alpha);

    /// <summary>Width in reference pixels.</summary>
    private float Measure(string text, int size) { _content.text = text; return Style(size).CalcSize(_content).x / _scale; }

    private void Text(float x, float y, string text, int size, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        var style = Style(size); Rect rect = Area(x, y, 1200, size * 1.3f);
        GUI.color = new Color(.016f, .027f, .05f, .8f * _alpha);
        GUI.Label(new Rect(rect.x, rect.y + 2f * _scale, rect.width, rect.height), text, style);
        GUI.color = Faded(color); GUI.Label(rect, text, style);
    }

    private void Picture(Rect rect, Texture texture, Color color)
    { if (texture) GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true, 0f, Faded(color), 0f, 0f); }

    /// <summary>Draws a key and returns the x where the next thing can start.</summary>
    private float Key(float x, float y, string text, float height = 30f, int size = 20)
    {
        float width = Mathf.Max(32f, Measure(text, size) + 20f);
        GUI.DrawTexture(Area(x, y, width, height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Faded(ScreenKit.KeyBack), 0f, 6f * _scale);
        Text(x + (width - Measure(text, size)) * .5f, y + (height - size * 1.185f) * .5f, text, size, ScreenKit.KeyInk);
        return x + width;
    }

    private void Eye(float textX, float centerY) => Picture(Area(textX - 38f - 14.5f, centerY - 4.5f, 29, 9), _eyeArt, Color.white);

    private bool Click(Rect rect) => GUI.Button(rect, GUIContent.none, GUIStyle.none);
    private bool Pointed(Rect rect) => _pointerMoved && GUI.enabled && rect.Contains(Event.current.mousePosition);

    /// <summary>One line of a short list, with Ico's eye when focused.</summary>
    private bool Option(int row, float y, string text)
    {
        bool focused = _row == row; int size = focused ? 29 : 25;
        Rect area = Area(LeftEdge, y - 10f, 560, 50);
        if (Pointed(area)) _row = row;
        Text(RowX, y, text, size, focused ? Ink : RowInk);
        if (focused) Eye(RowX, y + size * .62f);
        return Click(area);
    }

    private void OnGUI()
    {
        LoadArt();
        float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
        if (!Mathf.Approximately(scale, _scale)) { _scale = scale; _styles.Clear(); }
        _top = (Screen.height - 1080f * _scale) * .5f;
        // The flash at the end of the entry belongs to the scene, under IMGUI: by then nothing here may be drawn.
        _alpha = _loading ? 1f - Mathf.Clamp01((Time.unscaledTime - _entryStart) / EntryFade) : 1f;
        if (_alpha <= 0f) return;
        _pointerMoved = false;
        if (Event.current.type == EventType.Repaint)
        {
            _pointerMoved = _pointerKnown && (Event.current.mousePosition - _pointer).sqrMagnitude > .5f;
            _pointer = Event.current.mousePosition; _pointerKnown = true;
        }
        Color color = GUI.color; int depth = GUI.depth; bool enabled = GUI.enabled;
        GUI.depth = -10; GUI.enabled = enabled && !_loading;
        try
        {
            Picture(new Rect(0, 0, Mathf.Max(1920f * _scale, Screen.width * .8f), Screen.height), _veil, new Color(.024f, .039f, .078f));
            if (_confirmDisplay) DrawDisplayConfirmation();
            else if (_page == Page.Home) DrawHome();
            else if (_page == Page.Settings) DrawSettings();
            else if (_page == Page.Controls) DrawControls();
            else DrawQuit();
        }
        finally { GUI.color = color; GUI.depth = depth; GUI.enabled = enabled; }
    }

    private void Title(string title, string subtitle)
    {
        Text(LeftEdge, 150, title, 50, Ink);
        if (subtitle != null) Text(LeftEdge + 2f, 222, subtitle, 22, Note);
    }

    private void Back(float x)
    {
        float start = x; x = Key(x, 932, "Esc", 28, 18); Text(x + 9f, 932, "Voltar", 21, Note);
        if (Click(Area(start, 922, x - start + 90f, 48))) Open(Page.Home);
    }

    private void DrawHome()
    {
        Picture(Area(LeftEdge, 300, 365, 286), _logoArt, Color.white);
        float y = 658;
        for (int i = 0; i < MainMenuFocus.OptionCount; i++)
        {
            bool focused = _focus.Selected == i; float height = focused ? 62f : 50f;
            Rect area = Area(LeftEdge, y - 8f, 560, height);
            if (Pointed(area)) _focus.PointTo(i);
            Text(RowX, y, HomeLabel(i), focused ? 36 : 28, focused ? Ink : Idle);
            if (focused) Eye(RowX, y + 25f);
            if (Click(area)) Activate(i);
            y += height;
        }
        if (!string.IsNullOrEmpty(_message)) Text(RowX, 940, _message, 21, new Color32(255, 179, 128, 255));
    }

    private static string HomeLabel(int index) => index switch
    {
        0 => GamePreferences.TutorialSeen ? "Continuar no Nexus" : "Iniciar jornada", 1 => "Repetir prólogo", 2 => "Configurações", 3 => "Controles", _ => "Sair do jogo"
    };

    private void DrawSettings()
    {
        Title("Configurações", null);
        float x = LeftEdge + 2f;
        for (int i = 0; i < Tabs.Length; i++)
        {
            float width = Measure(Tabs[i], 27);
            Text(x, 240, Tabs[i], 27, i == _tab ? Ink : TabIdle);
            if (i == _tab) Picture(Area(x, 280, width, 3), Texture2D.whiteTexture, Purple);
            if (Click(Area(x - 12f, 232, width + 24f, 56)) && i != _tab) SelectTab(i);
            x += width + 46f;
        }
        string note = null;
        if (_tab == 0)
        {
            for (int i = 0; i < VideoRows.Length; i++) Setting(i, 348 + i * 60, VideoRows[i], VideoValue(i));
            note = Application.isEditor ? "No Editor, resolução e modo de tela valem\nsó no jogo compilado." : "Mudanças de tela pedem confirmação\ne revertem após 15 segundos.";
        }
        else if (_tab == 1) DrawVolume();
        else { DrawBindings(); return; }
        Text(RowX, 720, _message ?? note ?? "", 21, _message != null ? Accent : Note);
        if (Option(RestoreRow, 806, "Restaurar padrões")) Choose(RestoreRow);
        float end = Key(LeftEdge, 932, "Enter", 28, 18);
        string action = _row == RestoreRow ? "Restaurar" : "Aplicar";
        Text(end + 9f, 932, action, 21, Note);
        float next = end + 9f + Measure(action, 21) + 34f;
        if (Click(Area(LeftEdge, 922, next - LeftEdge - 20f, 48))) { if (_row == RestoreRow) RestoreDefaults(); else ApplySettings(); }
        Back(next);
    }

    private string VideoValue(int row) => row switch
    {
        0 => _draft.Fullscreen ? "Tela cheia sem bordas" : "Janela", 1 => _draft.Width + " × " + _draft.Height, 2 => QualitySettings.names[_draft.Quality],
        3 => _draft.VSync ? "Ativada" : "Desativada", 4 => GamePreferences.ToggleLabel(_draft.ScreenShake),
        _ => GamePreferences.ToggleLabel(_draft.DanteOutline)
    };

    private void Setting(int row, float y, string label, string value)
    {
        bool focused = _row == row; int size = focused ? 29 : 26;
        Rect area = Area(LeftEdge, y - 14f, 760, 60);
        if (Pointed(area)) _row = row;
        Text(RowX, y, label, size, focused ? Ink : RowInk);
        if (focused)
        {
            Eye(RowX, y + 20f);
            Text(ValueX, y, "‹", size, Arrow); Text(ValueX + 26f, y, value, size, Accent);
            Text(ValueX + 26f + Measure(value, size) + 16f, y, "›", size, Arrow);
        }
        else Text(ValueX, y, value, size, Value);
        if (Click(Area(ValueX - 20f, y - 14f, 44, 60))) { _row = row; Adjust(row, -1); }
        else if (Click(Area(ValueX + 24f, y - 14f, 380, 60))) { _row = row; Adjust(row, 1); }
        else if (Click(area)) _row = row;
    }

    private void DrawVolume()
    {
        const float y = 348, width = 260;
        bool focused = _row == 0; int size = focused ? 29 : 26;
        if (Pointed(Area(LeftEdge, y - 14f, 760, 60))) _row = 0;
        Text(RowX, y, "Volume geral", size, focused ? Ink : RowInk);
        if (focused) Eye(RowX, y + 20f);
        Picture(Area(ValueX, y + 15f, width, 4), Texture2D.whiteTexture, new Color32(52, 66, 98, 255));
        Picture(Area(ValueX, y + 15f, width * _draft.Volume, 4), Texture2D.whiteTexture, focused ? Purple : Value);
        Picture(Area(ValueX + width * _draft.Volume - 4f, y + 6f, 8, 22), Texture2D.whiteTexture, focused ? Accent : Value);
        Text(ValueX + width + 26f, y, Mathf.RoundToInt(_draft.Volume * 100) + "%", size, focused ? Accent : Value);
        float volume = GUI.HorizontalSlider(Area(ValueX, y - 6f, width, 46), _draft.Volume, 0f, 1f, GUIStyle.none, GUIStyle.none);
        if (!Mathf.Approximately(volume, _draft.Volume)) { _row = 0; _draft.Volume = Mathf.Round(volume * 100f) / 100f; }
        Text(RowX, y + 66f, "Todos os sons do jogo. Em 0% fica mudo.", 21, Note);
    }

    private void DrawBindings()
    {
        var rows = _remapping.Rows; const float top = 308, step = 36;
        for (int i = 0; i <= rows.Length; i++)
        {
            float y = top + i * step; bool focused = _row == i, direction = i == rows.Length;
            Rect area = Area(LeftEdge, y - 4f, 760, step);
            if (!_remapping.IsCapturing && Pointed(area)) _row = i;
            Text(RowX, y, direction ? "Direção da esquiva" : _remapping.RowLabel(rows[i]), 22, focused ? Ink : RowInk);
            if (focused) Eye(RowX, y + 14f);
            string value = direction ? _draft.DashDirection == DashDirectionMode.Mouse ? "Cursor (padrão)" : "Movimento / olhar"
                : _remapping.IsCapturingAction(rows[i]) ? "Pressione uma tecla…" : GamePreferences.KeyLabel(_draft.Bindings[(int)rows[i]]);
            Text(ValueX, y, value, 22, focused ? Accent : Value);
            if (Click(area) && !_remapping.IsCapturing) { _row = i; Choose(i); }
        }
        bool capturing = _remapping.IsCapturing;
        for (int i = 0; i < 2; i++)
        {
            int row = RestoreRow + i; float x = i == 0 ? RowX : ValueX; bool focused = _row == row;
            string text = i == 0 ? "Restaurar padrões" : "Aplicar"; Rect area = Area(x - 50f, 832, 300, 44);
            if (!capturing && Pointed(area)) _row = row;
            Text(x, 838, text, 25, focused ? Ink : RowInk);
            if (focused) Eye(x, 854);
            if (Click(area) && !capturing) { _row = row; Choose(row); }
        }
        string message = _message ?? _remapping.Message;
        if (message != null) Text(RowX, 884, message, 21, Accent);
        float end = Key(LeftEdge, 932, "Enter", 28, 18);
        string action = _row < rows.Length ? "Alterar tecla" : _row == rows.Length ? "Alternar" : _row == RestoreRow ? "Restaurar" : "Aplicar";
        Text(end + 9f, 932, action, 21, Note);
        Back(end + 9f + Measure(action, 21) + 34f);
    }

    private void DrawControls()
    {
        Title("Controles", "Aponte o cursor na direção em que deseja agir.");
        const float x = LeftEdge + 2f; float y = 318, end = x;
        foreach (var move in new[] { GameControl.MoveUp, GameControl.MoveLeft, GameControl.MoveDown, GameControl.MoveRight })
            end = Key(end, y, GamePreferences.BindingLabel(move)) + 6f;
        Text(Mathf.Max(400f, end + 14f), y, "Mover", 26, Value);
        Control(ref y, "Mouse", "Mirar");
        Control(ref y, GamePreferences.BindingLabel(GameControl.Primary), "Soco básico e combos");
        Control(ref y, GamePreferences.BindingLabel(GameControl.Skill1), "Avanço");
        Control(ref y, GamePreferences.BindingLabel(GameControl.Skill2), "Sequência");
        Control(ref y, GamePreferences.BindingLabel(GameControl.Skill3), "Abalo");
        Control(ref y, GamePreferences.KeyLabel(GamePreferences.WeaponSpecialBinding), "Asura");
        Control(ref y, GamePreferences.BindingLabel(GameControl.FinishSequence), "Finalizar Asura");
        Control(ref y, GamePreferences.BindingLabel(GameControl.Dash), "Esquiva");
        Control(ref y, GamePreferences.BindingLabel(GameControl.Interact), "Interagir");
        if (Option(0, 822, "Praticar no prólogo")) Choose(0);
        Back(LeftEdge);
    }

    private void Control(ref float y, string key, string action)
    {
        y += 49f;
        float end = Key(LeftEdge + 2f, y, key);
        Text(Mathf.Max(400f, end + 20f), y, action, 26, Value);
    }

    private void DrawQuit()
    {
        Title("Sair do jogo?", "Seu equipamento e suas configurações salvas serão mantidos.");
        if (Option(0, 348, "Continuar aqui")) Choose(0);
        if (Option(1, 414, "Sair")) Choose(1);
        Back(LeftEdge);
    }

    private void DrawDisplayConfirmation()
    {
        Title("Manter estas configurações?", "Revertendo em " + Mathf.CeilToInt(_displayDeadline - Time.unscaledTime) + " segundos.");
        if (Option(0, 348, "Manter")) Choose(0);
        else if (Option(1, 414, "Reverter")) Choose(1);
    }
}
