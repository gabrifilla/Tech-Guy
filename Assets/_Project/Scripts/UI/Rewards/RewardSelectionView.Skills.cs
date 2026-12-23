using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Approved skill choice screen (23/12/2026): Dante's silhouette with the fist up, one painted scale per card, a side plate
/// that explains the focused one, and Tab for the full details. Offer, focus, pause and commit rules are the shared ones of
/// this view; this file only reads them. Drawn in screen pixels (no GUI.matrix), so small text stays sharp at 720p.
/// </summary>
public sealed partial class RewardSelectionView
{
    private const Key RerollKey = Key.R;
    private const float OpenTime = .24f, FocusTime = .12f, CommitTime = .32f, ClickGuard = .25f;

    private enum SkillAction { Confirm, Details, Reroll, Cancel }
    private readonly struct FooterItem
    {
        public readonly string Key, Text; public readonly SkillAction Action;
        public FooterItem(string key, string text, SkillAction action) { Key = key; Text = text; Action = action; }
    }

    private SkillScreenArt _skillArt;
    private SkillCardContent[] _skills = Array.Empty<SkillCardContent>();
    private bool _skillsDirty = true, _openPending = true, _usesPad;
    private float _skillsOpenedAt = -100, _skillsSwappedAt = -100;
    private string _skillStatus = "";
    private float[] _focusLinear = new float[4], _focus = new float[4];
    private FooterItem[] _footer = Array.Empty<FooterItem>();
    private Rect[] _footerRects = Array.Empty<Rect>();
    private (bool, int, int, bool, bool, bool) _footerState;
    private bool _footerReady;
    private readonly float[] _panelScroll = new float[2], _panelOverflow = new float[2];

    // Reference (1920x1080) to screen pixels.
    private float _unit = 1, _originX, _originY, _fade = 1;
    private readonly GUIContent _text = new GUIContent();
    private readonly Dictionary<int, GUIStyle> _fonts = new Dictionary<int, GUIStyle>();
    private readonly Dictionary<(string, int), float> _widths = new Dictionary<(string, int), float>();
    private readonly Dictionary<(string, int, int, string), string[]> _lines = new Dictionary<(string, int, int, string), string[]>();

    private static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    private static readonly Color PhraseOn = Rgb(0xc3cedb), PhraseOff = Rgb(0x98a7b9), LabelColor = Rgb(0x8fa0b5), ValueOff = Rgb(0xaebccb),
        PlateText = Rgb(0xa9b7c8), Faint = Rgb(0x7f8fa5), FooterText = Rgb(0x93a3b8), KeyText = Rgb(0xdfe9f5), KeyFill = Rgb(0x22314a),
        FrameOn = Rgb(0x5b78b4), FrameOff = Rgb(0x232f4c), FillOn = Rgb(0x1b2743), FillOff = Rgb(0x19233e), Warning = Rgb(0xffb196),
        ColumnFill = Rgb(0x26365a), Shade = Rgb(0x05080f), ArtOff = Rgb(0xa8a8a8);
    private const string HighlightOn = "#ffffff", HighlightOff = "#c6d2df";

    private void OpenSkills()
    {
        _skillsOpenedAt = Time.unscaledTime; _skillsSwappedAt = -100;
        for (int i = 0; i < _focusLinear.Length; i++) _focusLinear[i] = _focus[i] = i == 0 ? 1 : 0;
    }

    private void DisposeSkills() { _skillArt?.Dispose(); _skillArt = null; }

    private void BuildSkills()
    {
        if (!_skillsDirty) return;
        _skillsDirty = false; _footerReady = false;
        _skillArt ??= new SkillScreenArt();
        _skills = _run.Choices.Select(offer => SkillCardContent.For(_run, offer)).ToArray();
        if (_focus.Length < _skills.Length) { Array.Resize(ref _focus, _skills.Length); Array.Resize(ref _focusLinear, _skills.Length); }
        _widths.Clear(); _lines.Clear();
        // Trimming a drawing costs a few milliseconds: do it here, once, and never while the screen animates.
        foreach (var card in _skills)
        {
            _skillArt.Trimmed(card.Art);
            foreach (var combo in card.Combos) _skillArt.Trimmed(combo.Art);
        }
        _skillStatus = "";
        var ticket = _run.IsBonusChoice ? null : _run.ManualTicket;
        if (ticket == null || _run.ProtocolSession == null) return;
        int total = _run.ProtocolSession.Route.Node(ticket.Request.NodeId)?.TotalAcquisitions ?? 1;
        if (total > 1) _skillStatus = "Escolha " + (ticket.Request.Ordinal + 1) + " de " + total;
        if (ticket.IsAlternative) _skillStatus += (_skillStatus.Length > 0 ? "  ·  " : "") + "Nada mais nesta categoria: a sala dá outra coisa no lugar";
    }

    // ---------------------------------------------------------------- input

    private void UpdateSkillsInput()
    {
        var k = Keyboard.current; var pad = Gamepad.current; int count = Mathf.Max(1, _models.Length);
        if (k != null)
        {
            // The list is vertical, so the current "mover para frente/trás" keys also walk it.
            if (k.leftArrowKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || MovePressed(GameControl.MoveUp)) Step(-1, count, false);
            if (k.rightArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame || MovePressed(GameControl.MoveDown)) Step(1, count, false);
            if (k.digit1Key.wasPressedThisFrame) Pick(0);
            if (k.digit2Key.wasPressedThisFrame) Pick(1);
            if (k.digit3Key.wasPressedThisFrame) Pick(2);
            if (k.digit4Key.wasPressedThisFrame) Pick(3);
            if (k.pageUpKey.wasPressedThisFrame) ScrollPanels(-120);
            if (k.pageDownKey.wasPressedThisFrame) ScrollPanels(120);
            if (k.tabKey.wasPressedThisFrame) { _usesPad = false; Run(SkillAction.Details); }
            else if (k.enterKey.wasPressedThisFrame) { _usesPad = false; Run(SkillAction.Confirm); }
            else if (k[RerollKey].wasPressedThisFrame) { _usesPad = false; Run(SkillAction.Reroll); }
            else if (k.backspaceKey.wasPressedThisFrame) { _usesPad = false; Run(SkillAction.Cancel); }
        }
        if (pad == null) return;
        if (pad.dpad.left.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame) Step(-1, count, true);
        if (pad.dpad.right.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame) Step(1, count, true);
        if (pad.buttonSouth.wasPressedThisFrame) { _usesPad = true; Run(SkillAction.Confirm); }
        else if (pad.buttonWest.wasPressedThisFrame) { _usesPad = true; Run(SkillAction.Details); }
        else if (pad.buttonNorth.wasPressedThisFrame) { _usesPad = true; Run(SkillAction.Reroll); }
        else if (pad.buttonEast.wasPressedThisFrame) { _usesPad = true; Run(SkillAction.Cancel); }
    }

    private void Step(int direction, int count, bool pad) { _usesPad = pad; Focus((_selected + direction + count) % count); }
    private void Pick(int index) { _usesPad = false; Focus(index); }
    private void Focus(int index) { Select(index); _panelScroll[0] = _panelScroll[1] = 0; }
    private void ScrollPanels(float amount) { for (int i = 0; i < 2; i++) _panelScroll[i] = Mathf.Clamp(_panelScroll[i] + amount, 0, _panelOverflow[i]); }

    private static bool MovePressed(GameControl control)
    {
        var key = GamePreferences.Binding(control);
        // A movement key remapped onto one of this screen's own keys keeps only the screen's meaning.
        if (key == KeyCode.Return || key == KeyCode.Tab || key == KeyCode.Backspace || key == KeyCode.R || key == KeyCode.Mouse0 ||
            key == KeyCode.UpArrow || key == KeyCode.DownArrow || key == KeyCode.LeftArrow || key == KeyCode.RightArrow ||
            key >= KeyCode.Alpha1 && key <= KeyCode.Alpha4) return false;
        return GamePreferences.WasPressed(key);
    }

    private void Run(SkillAction action)
    {
        switch (action)
        {
            case SkillAction.Confirm: Confirm(); break;
            case SkillAction.Details: if (_models.Length > 0) { ToggleDetails(); _panelScroll[0] = _panelScroll[1] = 0; } break;
            case SkillAction.Cancel: if (_details || !_run.IsBonusChoice) Cancel(); break;
            case SkillAction.Reroll:
                if (!_details && _allowCommit && _run.CanRerollManual && _run.TryRerollManual()) { Refresh(); _skillsSwappedAt = Time.unscaledTime; }
                break;
        }
    }

    private void HandleSkillsMouse()
    {
        var current = Event.current;
        if (current.type == EventType.ScrollWheel && _details) { ScrollPanels(current.delta.y * 24f); current.Use(); return; }
        if (current.type != EventType.MouseDown || current.button != 0) return;
        Vector2 mouse = current.mousePosition;
        if (ShowReviewControls && ReviewButton.Contains(mouse)) return;
        current.Use();
        // The attack that ended the fight must not pick a card.
        if (Time.unscaledTime - _skillsOpenedAt < ClickGuard) return;
        _usesPad = false;
        for (int i = 0; i < _footerRects.Length && i < _footer.Length; i++)
            if (_footerRects[i].Contains(mouse)) { Run(_footer[i].Action); return; }
        for (int i = 0; i < _skills.Length; i++)
            if (HitRect(i).Contains(mouse)) { Focus(i); if (!_details) Confirm(); return; }
    }

    private static readonly Rect ReviewButton = new Rect(10, 10, 90, 26);

    private Rect HitRect(int index)
    {
        if (_details) return index == _selected ? default : Px(new Rect(MiniX(index) - 56, 94, 112, 116));
        float size = SkillScreenLayout.CardSize(_skills.Length, _focus[index]), y = SkillScreenLayout.CardCenter(index, _skills.Length, _focus);
        float left = SkillScreenLayout.CardX - .52f * size;
        return Px(new Rect(left, y - .5f * size, SkillScreenLayout.TextRight - left, size));
    }

    // ---------------------------------------------------------------- drawing

    private void DrawSkills()
    {
        if (!Visible) { DrawSkillsCommitted(); return; }
        if (Event.current.type == EventType.Layout)
        {
            if (_openPending) Refresh();
            BuildSkills();
        }
        if (_skillsDirty) return;
        GUI.depth = -100; // same as before: detached damage popups stay under the choice
        MeasureScreen();
        if (_hasFocus && !_waitForUiRelease && _skills.Length == _run.Choices.Count) HandleSkillsMouse();
        if (!Visible || _skillsDirty) return; // the click above may have closed or changed the choice

        if (Event.current.type == EventType.Repaint)
        {
            var oldColor = GUI.color;
            float time = ReduceMotion ? 100 : Time.unscaledTime - _skillsOpenedAt;
            AnimateFocus();
            HoverFocus();
            _fade = Mathf.Clamp01(time / (OpenTime * .4f));
            DrawBackdrop(time, 0);
            if (_skills.Length == 0) DrawEmpty();
            else if (_details) DrawSkillDetails(_skills[_selected]);
            else
            {
                // Focused card last: its light covers the neighbours.
                for (int i = 0; i < _skills.Length; i++) if (i != _selected) DrawSkillCard(i, time);
                DrawSkillCard(_selected, time);
                _fade = Appear(time, .1f) * _focus[_selected];
                DrawSidePlate(_skills[_selected]);
            }
            _fade = Appear(time, .06f);
            DrawFooterRow();
            _fade = 1; GUI.color = oldColor;
        }
        if (ShowReviewControls && GUI.Button(ReviewButton, "C / 05")) Concept = Layout.Synthesis05;
    }

    private static float Appear(float time, float delay) => Mathf.Clamp01((time - delay) / .12f);

    private void MeasureScreen()
    {
        float unit = Mathf.Max(.1f, Mathf.Min(Screen.width / SkillScreenLayout.Width, Screen.height / SkillScreenLayout.Height));
        if (!Mathf.Approximately(unit, _unit)) { _unit = unit; _fonts.Clear(); _widths.Clear(); _lines.Clear(); }
        _originX = Mathf.Round((Screen.width - SkillScreenLayout.Width * _unit) * .5f);
        _originY = Mathf.Round((Screen.height - SkillScreenLayout.Height * _unit) * .5f);
    }

    private void AnimateFocus()
    {
        float step = ReduceMotion ? 1 : Time.unscaledDeltaTime / FocusTime;
        for (int i = 0; i < _focusLinear.Length; i++)
        {
            _focusLinear[i] = Mathf.MoveTowards(_focusLinear[i], i == _selected ? 1 : 0, step);
            _focus[i] = Mathf.SmoothStep(0, 1, _focusLinear[i]);
        }
    }

    private void HoverFocus()
    {
        Vector2 mouse = Event.current.mousePosition; bool moved = mouse != _lastPointer; _lastPointer = mouse;
        if (!moved || _details || !_hasFocus || _waitForUiRelease) return;
        for (int i = 0; i < _skills.Length; i++) if (HitRect(i).Contains(mouse)) { if (i != _selected) Focus(i); return; }
    }

    /// <summary>Background, silhouette and Ico. <paramref name="flare"/> is the extra glow of a confirmation.</summary>
    private void DrawBackdrop(float time, float flare)
    {
        var art = _skillArt; float fade = _fade;
        float width = Mathf.Round(SkillScreenLayout.Width * _unit), height = Mathf.Round(SkillScreenLayout.Height * _unit);
        if (art.Background)
        {
            GUI.color = new Color(1, 1, 1, fade);
            GUI.DrawTexture(new Rect(_originX, _originY, width, height), art.Background, ScaleMode.StretchToFill, true);
            // Ultrawide or 16:10: the edge of the picture continues outward, so there is no black bar or seam.
            float u = 1f / art.Background.width, v = 1f / art.Background.height;
            if (_originX > 0)
            {
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, _originX, Screen.height), art.Background, new Rect(u * .5f, 0, u * .01f, 1), true);
                GUI.DrawTextureWithTexCoords(new Rect(_originX + width, 0, Screen.width - _originX - width, Screen.height), art.Background, new Rect(1 - u * .5f, 0, u * .01f, 1), true);
            }
            if (_originY > 0)
            {
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, _originY), art.Background, new Rect(0, 1 - v * .5f, 1, v * .01f), true);
                GUI.DrawTextureWithTexCoords(new Rect(0, _originY + height, Screen.width, Screen.height - _originY - height), art.Background, new Rect(0, v * .5f, 1, v * .01f), true);
            }
        }
        else { GUI.color = new Color(Shade.r, Shade.g, Shade.b, fade); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); }

        float rise = Mathf.Clamp01(time / OpenTime); rise = 1 - (1 - rise) * (1 - rise) * (1 - rise);
        float y = (1 - rise) * 46f + _originY / _unit; // feet stay on the bottom edge when the screen is taller
        float eye = Mathf.Clamp01((time - .1f) / .12f);
        float glow = eye * (ReduceMotion ? 1 : .94f + .06f * Mathf.Sin(Time.unscaledTime * 1.6f));
        glow += .25f * (ReduceMotion ? 0 : Mathf.Clamp01(1 - (Time.unscaledTime - _selectedAt05) / .25f)) * eye;
        float spread = 1 + .7f * flare;
        Picture(Around(600, 112 + y, 420 * spread), art.Glow, Color.white, .75f * glow + flare * .25f);
        Picture(new Rect(120, 20 + y, 560, 1060), art.Dante, Color.white, 1);
        Picture(new Rect(560, 110 + y - 20 * eye, 80, 40 * eye), art.Eye, Color.white, eye);
        Picture(Around(600, 110 + y, 156 * spread), art.Glow, Color.white, .6f * glow + flare * .4f);
    }

    private static Rect Around(float x, float y, float side) => new Rect(x - side * .5f, y - side * .5f, side, side);

    private void DrawScale(float cx, float cy, float size, string artPath, Color light, float focus)
    {
        var box = SkillScreenLayout.Box(cx, cy, size);
        if (focus > 0) Picture(SkillScreenLayout.Halo(cx, cy, size), _skillArt.Halo, light, focus);
        Picture(box, _skillArt.Frame, Color.Lerp(FrameOff, FrameOn, focus), 1);
        Picture(box, _skillArt.Fill, Color.Lerp(FillOff, FillOn, focus), 1);
        Picture(box, _skillArt.Light, light, Mathf.Lerp(.66f, 1, focus));
        var drawing = _skillArt.Trimmed(artPath);
        if (drawing) { Picture(SkillScreenLayout.Art(cx, cy, size, RewardIllustrationCatalog.FillsCanvas(artPath)), drawing, Color.Lerp(ArtOff, Color.white, focus), 1); return; }
        // Provisional drawing, the same for every card without art: Ico's eye resting inside her own scale.
        Picture(Around(cx, cy - .04f * size, .95f * size), _skillArt.Glow, Color.white, Mathf.Lerp(.3f, .6f, focus));
        Picture(new Rect(cx - .27f * size, cy - .175f * size, .54f * size, .27f * size), _skillArt.Eye, Color.Lerp(ArtOff, Color.white, focus), 1);
    }

    private void DrawSkillCard(int index, float time)
    {
        var card = _skills[index]; int cards = _skills.Length; bool on = index == _selected;
        float k = SkillScreenLayout.Shrink(cards), focus = _focus[index], size = SkillScreenLayout.CardSize(cards, focus);
        _fade = Appear(time, .03f + .03f * index) * (ReduceMotion ? 1 : Mathf.Clamp01((Time.unscaledTime - _skillsSwappedAt) / .15f));
        float cy = SkillScreenLayout.CardCenter(index, cards, _focus) + (1 - _fade) * 12f;
        DrawScale(SkillScreenLayout.CardX, cy, size, card.Art, card.Light, focus);

        float top = cy - Mathf.Lerp(95, 128, focus) * k, x = SkillScreenLayout.TextX;
        float y = DrawHeading(card, x, top, on, k);
        float phraseSize = Mathf.Round((on ? 26 : 23) * (cards > 3 ? .88f : 1)), valueSize = Mathf.Round((on ? 24 : 21) * (cards > 3 ? .9f : 1));
        // The next card's name starts right below: whatever does not fit is in the details.
        float limit = index + 1 < cards
            ? SkillScreenLayout.CardCenter(index + 1, cards, _focus) - Mathf.Lerp(95, 128, _focus[index + 1]) * k - 6
            : SkillScreenLayout.FooterY - 16;
        float phraseEnd = Paragraph(x + 2, y, SkillScreenLayout.TextRight - x, phraseSize, card.Phrase, on ? PhraseOn : PhraseOff, 1, card, on ? HighlightOn : HighlightOff, limit);
        float pitch = (on ? 34 : 30) * (cards > 3 ? .9f : 1), rowY = Mathf.Max(y + (on ? 82 : 72) * k, phraseEnd + 8);
        foreach (var row in card.Rows)
        {
            if (rowY + pitch > limit + 4) break;
            Line(x + 2, rowY, valueSize, row.Key, LabelColor, 1);
            Line(SkillScreenLayout.ValueX, rowY, valueSize, row.Value, on ? card.NameColor : ValueOff, 1);
            rowY += pitch;
        }
    }

    /// <summary>Name, "combina" mark and the line that says which move changes. Returns where the phrase starts.</summary>
    private float DrawHeading(SkillCardContent card, float x, float top, bool on, float k)
    {
        float shrink = k < 1 ? .87f : 1, size = Mathf.Round((on ? 46 : 36) * shrink), icon = (on ? 36 : 29) * shrink, gap = on ? 12 : 18;
        float room = SkillScreenLayout.TextRight - x - (card.CombinesNow ? icon + gap : 0), box = size * SkillScreenLayout.LineBox;
        float fitted = size; while (fitted > 24 && WidthOf(card.Name, fitted) > room) fitted -= 2;
        Line(x, top + (box - fitted * SkillScreenLayout.LineBox) * .5f, fitted, card.Name, card.NameColor, on ? 1 : .82f);
        if (card.CombinesNow)
            Picture(new Rect(x + WidthOf(card.Name, fitted) + gap, top + (box - icon) * .5f, icon, icon), _skillArt.Combo, Color.white, on ? 1 : .75f);
        float y = top + (on ? 66 : 51) * shrink;
        if (card.Meta.Length == 0 && card.Level.Length == 0 && card.Key.Length == 0) return y;
        float small = on ? 20 : 19, cursor = x + 2;
        if (card.Key.Length > 0) cursor += KeyCap(cursor, y + 1, card.Key, 17, 27, on ? 1 : .75f) + 10;
        if (card.Meta.Length > 0) { Line(cursor, y, small, card.Meta, LabelColor, 1); cursor += WidthOf(card.Meta, small) + 16; }
        if (card.Level.Length > 0) Line(cursor, y, small, card.Level, card.NameColor, on ? 1 : .82f);
        return y + (on ? 34 : 31);
    }

    private void DrawSidePlate(SkillCardContent card)
    {
        if (!card.HasSidePlate || _fade <= 0) return;
        const float inset = 34, width = 302, room = 640;
        float size = SkillScreenLayout.CardSize(_skills.Length, 1), cy = SkillScreenLayout.CardCenter(_selected, _skills.Length, _focus);
        // Terms first, then what the player already has. Whatever does not fit stays in the details.
        float content = 0; int terms = 0, combos = 0;
        foreach (var term in card.Terms)
        { float h = BlockHeight(term.Text, width); if (content + h > room) break; content += h; terms++; }
        foreach (var combo in card.Combos)
        { if (!combo.Owned) continue; float h = BlockHeight(combo.OwnedText, width); if (content + h > room) break; content += h; combos++; }
        if (terms + combos == 0) return;
        float body = Mathf.Max(96, content - 27 + 19), x = SkillScreenLayout.PlateX;
        float y = Mathf.Max(24, Mathf.Min(cy - .447f * size, SkillScreenLayout.PlateBottom - body - 72));
        Sliced(new Rect(x, y, SkillScreenLayout.PlateWidth, body), _skillArt.Plate, Color.white, 28, 34, 2);
        Picture(new Rect(x, y + body, SkillScreenLayout.PlateWidth, 81), _skillArt.PlateTip, Color.white, 1);
        Picture(new Rect(x - 20, Mathf.Clamp(cy - 28, y + 34, y + body - 62), 31, 62), _skillArt.PlateArrow, Color.white, 1);
        Picture(new Rect(x, y, SkillScreenLayout.PlateWidth, body + 81), _skillArt.PlateFacets, Color.white, 1);
        float line = y + 24;
        for (int i = 0; i < terms; i++)
        {
            Line(x + inset, line, 24, card.Terms[i].Title, Color.white, 1);
            line = Paragraph(x + inset, line + 34, width, 21, card.Terms[i].Text, PlateText, 1) + 27;
        }
        foreach (var combo in card.Combos)
        {
            if (!combo.Owned || combos-- <= 0) continue;
            Picture(new Rect(x + inset, line + 5, 27, 27), _skillArt.Combo, Color.white, 1);
            float name = 24; while (name > 18 && WidthOf(combo.Name, name) > width - 40) name--;
            Line(x + inset + 40, line + (24 - name) * .7f, name, combo.Name, Color.white, 1);
            line = Paragraph(x + inset, line + 35, width, 21, combo.OwnedText, PlateText, 1) + 27;
        }
    }

    private float BlockHeight(string text, float width) => 35 + Wrap(text, 21, width, null, null).Length * 21 * SkillScreenLayout.LineBox + 27;

    // ---------------------------------------------------------------- details

    private float MiniX(int index)
    {
        int place = 0; for (int i = _skills.Length - 1; i > index; i--) if (i != _selected) place++;
        return 1782 - 132 * place;
    }

    private void DrawSkillDetails(SkillCardContent card)
    {
        float enter = ReduceMotion ? 1 : Mathf.Clamp01((Time.unscaledTime - _detailsAt05) / .12f);
        DrawScale(SkillScreenLayout.CardX, 206, 250, card.Art, card.Light, 1);
        float y = DrawHeading(card, SkillScreenLayout.TextX, 96, true, 1);
        // Four cards: the third small scale reaches into the text column.
        float right = SkillScreenLayout.TextRight;
        for (int i = 0; i < _skills.Length; i++) if (i != _selected) right = Mathf.Min(right, MiniX(i) - 80);
        Paragraph(SkillScreenLayout.TextX + 2, y, right - SkillScreenLayout.TextX - 2, 26, card.Phrase, PhraseOn, 1, card, HighlightOn, 362);
        for (int i = 0; i < _skills.Length; i++)
            if (i != _selected) DrawScale(MiniX(i), 150, 104, _skills[i].Art, _skills[i].Light, 0);

        _fade *= enter; float shift = 10 * (1 - enter);
        DetailPanel(new Rect(760, 366 + shift, 530, 600));
        float bottom = 890 + shift;
        BeginPanel(0, new Rect(800, 392 + shift, 456, bottom - 392 - shift));
        EndPanel(0, DrawHowItWorks(card, 818, 406 + shift), bottom);
        if (card.Combos.Count == 0) { _panelOverflow[1] = 0; return; }
        DetailPanel(new Rect(1306, 382 + shift, 556, 600));
        bottom = 906 + shift;
        BeginPanel(1, new Rect(1320, 408 + shift, 528, bottom - 408 - shift));
        EndPanel(1, DrawCombos(card, 422 + shift), bottom);
    }

    private void DetailPanel(Rect area)
    {
        Sliced(new Rect(area.x, area.y, area.width, area.height - 85), _skillArt.Panel, Color.white, 30, 38, 2);
        Picture(new Rect(area.x, area.yMax - 85, area.width, 85), _skillArt.PanelTip, Color.white, 1);
        Picture(area, _skillArt.PanelFacets, Color.white, 1);
    }

    private Rect _panelClip; private float _keepX, _keepY;
    private void BeginPanel(int index, Rect clip)
    {
        _panelClip = clip; _keepX = _originX; _keepY = _originY; var px = Px(clip);
        GUI.BeginClip(px);
        _originX -= px.x; _originY -= px.y + _panelScroll[index] * _unit;
    }
    private void EndPanel(int index, float end, float bottom)
    {
        GUI.EndClip(); _originX = _keepX; _originY = _keepY;
        _panelOverflow[index] = Mathf.Max(0, end - bottom); _panelScroll[index] = Mathf.Min(_panelScroll[index], _panelOverflow[index]);
        if (_panelOverflow[index] <= 0) return;
        float seen = _panelClip.height / (_panelClip.height + _panelOverflow[index]), bar = _panelClip.height * seen;
        Picture(new Rect(_panelClip.xMax + 6, _panelClip.y + (_panelClip.height - bar) * _panelScroll[index] / _panelOverflow[index], 4, bar), Texture2D.whiteTexture, FrameOn, .8f);
    }

    private float DrawHowItWorks(SkillCardContent card, float x, float y)
    {
        const float width = 420;
        if (card.Values.Count > 0)
        {
            Line(x, y, 24, "Valores por nível", Color.white, 1);
            y += 60;
            int rows = 0, levels = card.Values[0].Table.Count, now = Mathf.Clamp(card.Rank, 0, levels - 1);
            foreach (var value in card.Values) if (value.Changes) rows++;
            if (rows > 0)
            {
                Picture(new Rect(LevelX(now) - 37, y - 8, 74, 32 + 48 * (rows + 1) - 8), _skillArt.LevelColumn, ColumnFill, 1);
                Line(x, y, 22, "Nível", PlateText, 1);
                for (int level = 0; level < levels; level++) Centered(LevelX(level), y, 22, LevelNames[Mathf.Min(level, LevelNames.Length - 1)], level == now ? card.NameColor : Faint);
                foreach (var value in card.Values)
                {
                    if (!value.Changes) continue;
                    y += 48;
                    Line(x, y, 22, value.TableLabel, PlateText, 1);
                    for (int level = 0; level < levels; level++) Centered(LevelX(level), y, 22, value.Table[level], level == now ? card.NameColor : Faint);
                }
                y += 98;
            }
            bool constant = false;
            foreach (var value in card.Values)
            {
                if (value.Changes) continue;
                Line(x, y, 22, value.Label, PlateText, 1);
                Line(Mathf.Max(1054, x + WidthOf(value.Label, 22) + 20), y, 22, value.List[now], card.NameColor, 1);
                y += 33; constant = true;
            }
            if (constant && rows > 0) { Line(x, y, 20, "Igual em todos os níveis.", Faint, 1); y += 33; }
            if (constant) y += 32;
        }
        else
        {
            Line(x, y, 24, "Como funciona", Color.white, 1);
            y = Paragraph(x, y + 42, width, 22, card.Full, PlateText, 1) + 30;
        }
        foreach (var term in card.Terms)
        {
            Line(x, y, 24, term.Title, Color.white, 1);
            y = Paragraph(x, y + 36, width, 22, term.Text, PlateText, 1) + 26;
        }
        return y - 26;
    }

    private static readonly string[] LevelNames = { "1", "2", "3", "4", "5" };
    private static float LevelX(int level) => 1040 + 90 * level;

    private float DrawCombos(SkillCardContent card, float y)
    {
        Line(1350, y, 24, card.UsesOwned ? "Usa" : "Combina com", Color.white, 1);
        y += 48;
        foreach (var combo in card.Combos)
        {
            DrawScale(1406, y + 56, 112, combo.Art, combo.Light, combo.Owned ? 1 : 0);
            float name = 25; while (name > 18 && WidthOf(combo.Name, name) > 344) name--;
            Line(1486, y, name, combo.Name, combo.Owned ? Color.white : combo.NameColor, 1);
            if (combo.Owned)
            {
                float mark = 1486 + WidthOf(combo.Name, name) + 14;
                if (mark + 26 < 1846) Picture(new Rect(mark, y + 5, 26, 26), _skillArt.Combo, Color.white, 1);
                if (mark + 36 + WidthOf("você tem", 20) < 1846) Line(mark + 36, y + 3, 20, "você tem", KeyText, 1);
            }
            y = Mathf.Max(y + 144, Paragraph(1486, y + 34, 344, 22, combo.Text, PlateText, 1) + 26);
        }
        return y - 26;
    }

    // ---------------------------------------------------------------- footer and states

    private void RebuildFooter()
    {
        int rerolls = _run.CanRerollManual && _allowCommit ? _run.ManualRerollsRemaining : 0;
        var state = (_details, _skills.Length, rerolls, _run.ManualTicket != null && !_run.IsBonusChoice, _usesPad, _skills.Length == 1 && _skills[0].IsContinue);
        if (_footerReady && state.Equals(_footerState)) return;
        _footerReady = true; _footerState = state;
        var keyboard = Keyboard.current; var pad = Gamepad.current; bool usePad = _usesPad && pad != null;
        string Name(Key key, InputControl button) => usePad ? button.displayName : keyboard != null ? keyboard[key].displayName : key.ToString();
        var items = new List<FooterItem>();
        if (_details) items.Add(new FooterItem(Name(Key.Tab, pad?.buttonWest), "Fechar detalhes", SkillAction.Details));
        else
        {
            if (_skills.Length > 0)
            {
                items.Add(new FooterItem(Name(Key.Enter, pad?.buttonSouth), state.Item6 ? "Continuar" : "Escolher", SkillAction.Confirm));
                items.Add(new FooterItem(Name(Key.Tab, pad?.buttonWest), "Ver detalhes", SkillAction.Details));
            }
            if (rerolls > 0) items.Add(new FooterItem(Name(RerollKey, pad?.buttonNorth), "Trocar opções (" + rerolls + ")", SkillAction.Reroll));
            if (state.Item4) items.Add(new FooterItem(Name(Key.Backspace, pad?.buttonEast), "Decidir depois", SkillAction.Cancel));
        }
        _footer = items.ToArray(); _footerRects = new Rect[_footer.Length];
    }

    private void DrawFooterRow()
    {
        RebuildFooter();
        float total = -44; foreach (var item in _footer) total += KeyWidth(item.Key, 19) + 11 + WidthOf(item.Text, 21) + 44;
        float x = Mathf.Min(SkillScreenLayout.TextX, 1874 - total), y = SkillScreenLayout.FooterY;
        for (int i = 0; i < _footer.Length; i++)
        {
            float start = x; bool hover = _footerRects[i].Contains(Event.current.mousePosition);
            x += KeyCap(x, y, _footer[i].Key, 19, 32, 1) + 11;
            Line(x, y + 1, 21, _footer[i].Text, hover ? Color.white : FooterText, 1);
            x += WidthOf(_footer[i].Text, 21);
            _footerRects[i] = Px(new Rect(start - 8, y - 8, x - start + 16, 48));
            x += 44;
        }
        bool rejected = Time.unscaledTime < _rejectedUntil05; string status = rejected ? "Ainda não dá para escolher. Tente de novo." : _skillStatus;
        if (status.Length > 0) Line(1874 - WidthOf(status, 19), y + 42, 19, status, rejected ? Warning : Faint, 1);
    }

    private void DrawEmpty()
    {
        Line(SkillScreenLayout.TextX, 440, 36, "Nenhuma habilidade disponível", PhraseOn, 1);
        Paragraph(SkillScreenLayout.TextX + 2, 500, 620, 23, _run.ManualRecoveryRequired
            ? "Nenhuma transformação cabe na sua arma agora, e o chefe continua fechado. Abra a pausa e escolha Abandonar incursão para voltar ao Nexus."
            : "A recompensa continua guardada.", PhraseOff, 1);
    }

    /// <summary>Short goodbye after the pick: Ico flares and the scene fades. The game already runs underneath.</summary>
    private void DrawSkillsCommitted()
    {
        if (Event.current.type != EventType.Repaint || _skillArt == null || string.IsNullOrEmpty(_confirmedName05) || !_run || _run.IsChoosing ||
            _selected >= _skills.Length || Time.timeScale <= 0 || _pause05 && _pause05.BlocksInput) return;
        float t = (Time.unscaledTime - _confirmedAt05) / (ReduceMotion ? CommitTime * .4f : CommitTime);
        if (t < 0 || t >= 1) return;
        GUI.depth = -100; MeasureScreen(); var oldColor = GUI.color;
        _fade = 1 - Mathf.SmoothStep(0, 1, t);
        DrawBackdrop(100, ReduceMotion ? 0 : Mathf.Sin(t * Mathf.PI));
        float size = SkillScreenLayout.CardSize(_skills.Length, 1) * (ReduceMotion ? 1 : 1 + .12f * t);
        DrawScale(SkillScreenLayout.CardX, SkillScreenLayout.CardCenter(_selected, _skills.Length, _focus), size, _skills[_selected].Art, _skills[_selected].Light, 1);
        _fade = 1; GUI.color = oldColor;
    }

    // ---------------------------------------------------------------- primitives (reference units in, pixels out)

    private Rect Px(Rect r) => new Rect(_originX + r.x * _unit, _originY + r.y * _unit, r.width * _unit, r.height * _unit);

    private void Picture(Rect area, Texture2D texture, Color color, float alpha)
    {
        if (!texture || alpha * _fade <= 0) return;
        GUI.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha * _fade));
        GUI.DrawTexture(Px(area), texture, ScaleMode.StretchToFill, true);
    }

    /// <summary>Nine slices with borders that scale with the screen, which GUIStyle borders do not.</summary>
    private void Sliced(Rect area, Texture2D texture, Color color, float side, float top, float bottom)
    {
        if (!texture) return;
        GUI.color = new Color(color.r, color.g, color.b, _fade);
        float w = texture.width, h = texture.height; var px = Px(area);
        // Slices meet on whole pixels: on fractions their borders blend twice and show a seam.
        float left = Mathf.Round(px.x), up = Mathf.Round(px.y);
        px = new Rect(left, up, Mathf.Round(px.xMax) - left, Mathf.Round(px.yMax) - up);
        for (int row = 0; row < 3; row++)
        {
            float y0 = row == 0 ? 0 : row == 1 ? Mathf.Round(top * _unit) : px.height - Mathf.Round(bottom * _unit), y1 = row == 0 ? Mathf.Round(top * _unit) : row == 1 ? px.height - Mathf.Round(bottom * _unit) : px.height;
            float v0 = row == 0 ? 0 : row == 1 ? top : h - bottom, v1 = row == 0 ? top : row == 1 ? h - bottom : h;
            for (int column = 0; column < 3; column++)
            {
                float x0 = column == 0 ? 0 : column == 1 ? Mathf.Round(side * _unit) : px.width - Mathf.Round(side * _unit), x1 = column == 0 ? Mathf.Round(side * _unit) : column == 1 ? px.width - Mathf.Round(side * _unit) : px.width;
                float u0 = column == 0 ? 0 : column == 1 ? side : w - side, u1 = column == 0 ? side : column == 1 ? w - side : w;
                if (x1 <= x0 || y1 <= y0) continue;
                GUI.DrawTextureWithTexCoords(new Rect(px.x + x0, px.y + y0, x1 - x0, y1 - y0), texture, new Rect(u0 / w, 1 - v1 / h, (u1 - u0) / w, (v1 - v0) / h), true);
            }
        }
    }

    private GUIStyle FontFor(float size)
    {
        int pixels = Mathf.Max(12, Mathf.RoundToInt(size * _unit));
        if (_fonts.TryGetValue(pixels, out var style)) return style;
        style = new GUIStyle(GUI.skin.label)
        {
            fontSize = pixels, fontStyle = FontStyle.Normal, wordWrap = false, richText = true, alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Overflow, padding = new RectOffset(), margin = new RectOffset()
        };
        if (_skillArt.Font) style.font = _skillArt.Font;
        _fonts.Add(pixels, style);
        return style;
    }

    private float WidthOf(string text, float size)
    {
        var key = (text, Mathf.RoundToInt(size));
        if (_widths.TryGetValue(key, out float width)) return width;
        _text.text = text; width = FontFor(size).CalcSize(_text).x / _unit;
        _widths.Add(key, width);
        return width;
    }

    private void Line(float x, float y, float size, string text, Color color, float alpha)
    {
        if (string.IsNullOrEmpty(text)) return;
        var style = FontFor(size); style.normal.textColor = color; _text.text = text;
        GUI.color = new Color(1, 1, 1, alpha * _fade);
        float top = _originY + y * _unit + (size * SkillScreenLayout.LineBox * _unit - style.lineHeight) * .5f;
        style.Draw(new Rect(Mathf.Round(_originX + x * _unit), Mathf.Round(top), 2000, style.lineHeight + 2), _text, false, false, false, false);
    }

    private void Centered(float x, float y, float size, string text, Color color) => Line(x - WidthOf(text, size) * .5f, y, size, text, color, 1);

    /// <summary>Wrapped text with the approved line spacing. Lines past <paramref name="limit"/> are not drawn. Returns its end.</summary>
    private float Paragraph(float x, float y, float width, float size, string text, Color color, float alpha, SkillCardContent card = null, string highlight = null, float limit = float.MaxValue)
    {
        float step = size * SkillScreenLayout.LineBox;
        foreach (string line in Wrap(text, size, width, card, highlight))
        {
            if (y + step > limit + 4) break;
            Line(x, y, size, line, color, alpha); y += step;
        }
        return y;
    }

    private string[] Wrap(string text, float size, float width, SkillCardContent card, string highlight)
    {
        var key = (text, Mathf.RoundToInt(size), Mathf.RoundToInt(width), highlight);
        if (_lines.TryGetValue(key, out var ready)) return ready;
        var lines = new List<string>(); var style = FontFor(size);
        foreach (string block in text.Split('\n'))
        {
            string line = "";
            foreach (string word in block.Split(' '))
            {
                if (word.Length == 0) continue;
                string longer = line.Length == 0 ? word : line + " " + word;
                _text.text = longer;
                if (line.Length > 0 && style.CalcSize(_text).x > width * _unit) { lines.Add(line); line = word; } else line = longer;
            }
            if (line.Length > 0) lines.Add(line);
        }
        ready = card == null ? lines.ToArray() : lines.Select(line => card.Highlight(line, highlight)).ToArray();
        _lines.Add(key, ready);
        return ready;
    }

    private float KeyWidth(string key, float size) => Mathf.Max(size * 2.3f, WidthOf(key, size) + size * 1.26f);
    private float KeyCap(float x, float y, string key, float size, float height, float alpha)
    {
        float width = KeyWidth(key, size), fade = _fade; _fade *= alpha;
        Sliced(new Rect(x, y, width, height), _skillArt.Key, KeyFill, 8, 8, 8);
        Line(x + (width - WidthOf(key, size)) * .5f, y + (height - size * SkillScreenLayout.LineBox) * .5f, size, key, KeyText, 1);
        _fade = fade;
        return width;
    }
}
