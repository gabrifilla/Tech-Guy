using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Short conversation, one line at a time. Owns a <see cref="GameplayModal"/> while open, so world input and the pause menu
/// are blocked. Enter / Space / left click / interaction key advance; Esc closes; the last line closes. A line that starts
/// with <see cref="NexusDialogues.DantePrefix"/> is Dante's: name, portrait and light move to him. The picture lives in
/// <see cref="DialogueStage"/>.
/// </summary>
public sealed class DialoguePanel : MonoBehaviour
{
    private static DialoguePanel _current;
    public static bool IsOpen => _current;
    public static DialoguePanel Current => _current;

    private IReadOnlyList<string> _lines;
    private int _index, _openedFrame;
    private string _partner;
    private DialoguePortrait _portrait;
    private DialogueStage _stage;
    private Action _onClosed;
    private CharControlScript _inputOwner;
    private bool _closed;

    /// <summary>Who says the current line.</summary>
    public string Speaker { get; private set; }
    /// <summary>The current line as the player reads it, without the speaker prefix.</summary>
    public string CurrentLine { get; private set; }

    public static DialoguePanel Show(string speaker, IReadOnlyList<string> lines, Action onClosed, CharControlScript inputOwner,
        DialoguePortrait portrait = DialoguePortrait.None)
    {
        if (_current) _current.Close();
        var panel = new GameObject("Dialogue panel").AddComponent<DialoguePanel>();
        panel.Open(speaker, lines ?? Array.Empty<string>(), onClosed, inputOwner, portrait);
        return panel;
    }

    /// <summary>Portrait of the Desconhecido for his rebuilt layers; same stages as <see cref="UnknownFigure"/>.</summary>
    public static DialoguePortrait UnknownPortrait(int layers) =>
        layers <= 0 ? DialoguePortrait.Unknown1 : layers == 1 ? DialoguePortrait.Unknown2 : DialoguePortrait.Unknown3;

    private void Open(string speaker, IReadOnlyList<string> lines, Action onClosed, CharControlScript inputOwner, DialoguePortrait portrait)
    {
        _current = this; _partner = Speaker = speaker; _lines = lines; _onClosed = onClosed; _inputOwner = inputOwner; _portrait = portrait;
        _openedFrame = Time.frameCount;
        GameplayModal.Enter();
        if (_lines.Count == 0) { Close(); return; }
        _stage = DialogueStage.Open();
        Refresh();
    }

    private void Update()
    {
        if (_closed || Time.frameCount <= _openedFrame) return;
        var keyboard = Keyboard.current; var mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
        bool advance = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            || mouse != null && mouse.leftButton.wasPressedThisFrame || GamePreferences.WasPressed(GamePreferences.InteractionAction);
        if (advance) Advance();
    }

    public void Advance()
    {
        if (_closed) return;
        _index++;
        if (_index >= _lines.Count) Close(); else Refresh();
    }

    private void Refresh()
    {
        string line = _lines[_index] ?? "";
        bool dante = line.StartsWith(NexusDialogues.DantePrefix, StringComparison.Ordinal);
        Speaker = dante ? PrologueScript.Dante : _partner;
        CurrentLine = dante ? line.Substring(NexusDialogues.DantePrefix.Length) : line;
        _stage.Present(_portrait, Speaker, CurrentLine, _index + 1 >= _lines.Count);
    }

    public void Close()
    {
        if (_closed) return;
        _closed = true;
        if (_current == this) _current = null;
        CurrentLine = null;
        if (_stage) _stage.Leave();
        GameplayModal.Exit(_inputOwner);
        Destroy(gameObject);
        _onClosed?.Invoke();
    }

    private void OnDestroy()
    {
        // Scene unload while open: never strand the frozen clock.
        if (!_closed) { _closed = true; if (_current == this) _current = null; GameplayModal.Exit(_inputOwner); }
    }
}
