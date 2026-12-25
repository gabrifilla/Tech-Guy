using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene-local title screen, settings draft and display confirmation. Drawn over the 3D scene of <see cref="MainMenuStage"/>;
/// the drawing itself is in MainMenuUI.Draw.cs.
/// </summary>
public sealed partial class MainMenuUI : MonoBehaviour
{
    public enum Page { Home, Settings, Controls, Quit }
    [SerializeField] private string _tutorialScene = "Prologue";
    [SerializeField] private string _lobbyScene = "Nexus";
    [SerializeField, Tooltip("Cena 3D do Dante. Sem ela o menu funciona igual e entra direto.")] private MainMenuStage _stage;
    private Page _page;
    private readonly ControlRemappingPanel _remapping = new ControlRemappingPanel();
    private GamePreferences.Options _draft, _saved;
    private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();
    private readonly MainMenuFocus _focus = new MainMenuFocus();
    private int _tab, _row;
    private bool _loading, _confirmDisplay;
    private float _displayDeadline;
    private string _message;
    private int _entryFrame;
    private float _entryStart;
    public Page CurrentPage => _page;
    public bool AwaitingDisplayConfirmation => _confirmDisplay;

    private void Awake()
    {
        GamePreferences.UseDirectControls(this);
        Time.timeScale = 1;
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        _saved = GamePreferences.Read(); _draft = _saved.Copy();
        foreach (var resolution in Screen.resolutions) AddResolution(resolution.width, resolution.height);
        AddResolution(1280,720); AddResolution(1600,900); AddResolution(1920,1080);
        AddResolution(_saved.Width,_saved.Height);
        _resolutions.Sort((a,b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
    }
    private void Start() { if (_stage) _stage.Show(_page); }
    private void AddResolution(int width, int height)
    {
        var size = new Vector2Int(width,height);
        if (width >= 640 && height >= 480 && !_resolutions.Contains(size)) _resolutions.Add(size);
    }
    private void Update()
    {
        if (_confirmDisplay && Time.unscaledTime >= _displayDeadline) RevertDisplay();
        if (_page == Page.Settings && _remapping.Update(_draft.Bindings)) return;
        var key = Keyboard.current;
        if (_loading)
        {
            bool pressed = (key != null && key.anyKey.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (pressed && _stage && Time.frameCount > _entryFrame) _stage.SkipEntry();
            return;
        }
        if (key == null) return;
        if (key.escapeKey.wasPressedThisFrame)
        {
            if (_confirmDisplay) RevertDisplay();
            else if (_page == Page.Home) Open(Page.Quit);
            else Open(Page.Home);
            return;
        }
        int step = (key.downArrowKey.wasPressedThisFrame ? 1 : 0) - (key.upArrowKey.wasPressedThisFrame ? 1 : 0);
        int side = (key.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (key.leftArrowKey.wasPressedThisFrame ? 1 : 0);
        bool enter = key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame;
        if (_page == Page.Home)
        {
            if (step > 0) _focus.MoveDown(); else if (step < 0) _focus.MoveUp();
            if (enter) Activate(_focus.Selected);
            return;
        }
        if (step != 0) _row = (_row + step + RowCount) % RowCount;
        if (_confirmDisplay) { if (enter) Choose(_row); return; }
        if (_page == Page.Settings)
        {
            if (key.tabKey.wasPressedThisFrame) { SelectTab((_tab + (key.shiftKey.isPressed ? 2 : 1)) % 3); return; }
            if (side != 0) Adjust(_row, side);
            if (_tab == 0 && key.tKey.wasPressedThisFrame) _draft.ScreenShake = !_draft.ScreenShake;
            if (_tab == 0 && key.cKey.wasPressedThisFrame) _draft.DanteOutline = !_draft.DanteOutline;
        }
        if (enter) Choose(_row);
    }

    /// <summary>Rows the arrows walk through on the open page (Home has its own <see cref="MainMenuFocus"/>).</summary>
    private int RowCount => _confirmDisplay ? 2 : _page == Page.Settings ? RestoreRow + (_tab == 2 ? 2 : 1) : _page == Page.Quit ? 2 : 1;
    private int RestoreRow => _tab == 0 ? VideoRows.Length : _tab == 1 ? 1 : _remapping.Rows.Length + 1;

    private void SelectTab(int tab) { _remapping.Cancel(); _tab = tab; _row = 0; _message = null; }

    /// <summary>Enter or click on a row.</summary>
    private void Choose(int row)
    {
        if (_confirmDisplay) { if (row == 0) CommitSettings(); else RevertDisplay(); return; }
        if (_page == Page.Controls) { StartJourney(true); return; }
        if (_page == Page.Quit) { if (row == 0) Open(Page.Home); else QuitGame(); return; }
        if (row == RestoreRow) { RestoreDefaults(); return; }
        if (_tab == 2 && row < _remapping.Rows.Length) { _remapping.BeginCapture(_remapping.Rows[row]); return; }
        if (_tab == 2 && row == _remapping.Rows.Length) { Adjust(row, 1); return; }
        ApplySettings();
    }

    private void Adjust(int row, int side)
    {
        if (_tab == 1) { if (row == 0) _draft.Volume = Mathf.Clamp01(Mathf.Round(_draft.Volume * 20f + side) / 20f); return; }
        if (_tab == 2)
        {
            if (row == _remapping.Rows.Length)
                _draft.DashDirection = _draft.DashDirection == DashDirectionMode.Mouse ? DashDirectionMode.Movement : DashDirectionMode.Mouse;
            return;
        }
        if (row == 0) _draft.Fullscreen = !_draft.Fullscreen;
        else if (row == 1)
        {
            int count = _resolutions.Count, next = (Mathf.Max(0, _resolutions.IndexOf(new Vector2Int(_draft.Width, _draft.Height))) + side + count) % count;
            _draft.Width = _resolutions[next].x; _draft.Height = _resolutions[next].y;
        }
        else if (row == 2) { int count = QualitySettings.names.Length; _draft.Quality = (_draft.Quality + side + count) % count; }
        else if (row == 3) _draft.VSync = !_draft.VSync;
        else if (row == 4) _draft.ScreenShake = !_draft.ScreenShake;
        else if (row == 5) _draft.DanteOutline = !_draft.DanteOutline;
    }

    private void RestoreDefaults()
    {
        _remapping.Cancel();
        if (_tab == 2) { _draft.Bindings = GamePreferences.DefaultDirectBindings(); _draft.DashDirection = DashDirectionMode.Mouse; }
        else { _draft = GamePreferences.Defaults(); AddResolution(_draft.Width, _draft.Height); }
        _message = "Padrões carregados. Aplique para salvar.";
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    public void Open(Page page)
    {
        if (_confirmDisplay) RevertDisplay();
        _remapping.Cancel();
        _page = page; _message = null; _row = 0; _tab = 0;
        if (_stage) _stage.Show(page);
        if (page == Page.Settings) { _saved = GamePreferences.Read(); _draft = _saved.Copy(); }
    }
    public void StartJourney(bool replayTutorial = false)
    {
        if (_loading) return;
        string destination = replayTutorial || !GamePreferences.TutorialSeen ? _tutorialScene : _lobbyScene;
        if (!Application.CanStreamedLevelBeLoaded(destination))
        { _message = "Não foi possível abrir a próxima área."; Debug.LogError("Menu destination missing: " + destination, this); return; }
        AsyncOperation load = SceneManager.LoadSceneAsync(destination);
        // Back to the first page, which also clears whatever the entry had started.
        if (load == null) { Open(Page.Home); _message = "Não foi possível abrir a próxima área."; return; }
        _loading = true; _entryFrame = Time.frameCount; _entryStart = Time.unscaledTime;
        if (!_stage) return;
        // The next scene loads behind the entry and only opens when it ends.
        load.allowSceneActivation = false;
        _stage.PlayEntry(() => load.allowSceneActivation = true);
    }
    private void Activate(int index)
    {
        switch (MainMenuFocus.ActionFor(index))
        {
            case MainMenuAction.StartJourney: StartJourney(); break;
            case MainMenuAction.ReplayPrologue: StartJourney(true); break;
            case MainMenuAction.OpenSettings: Open(Page.Settings); break;
            case MainMenuAction.OpenControls: Open(Page.Controls); break;
            case MainMenuAction.Quit: Open(Page.Quit); break;
        }
    }
    public void ApplySettings()
    {
        if (!_remapping.CanApply) return;
        bool displayChanged = _draft.Width != _saved.Width || _draft.Height != _saved.Height || _draft.Fullscreen != _saved.Fullscreen;
        if (displayChanged && !Application.isEditor)
        {
            GamePreferences.Apply(_draft); _confirmDisplay = true; _row = 0; _displayDeadline = Time.unscaledTime + 15;
        }
        else CommitSettings();
    }
    public void CommitSettings()
    {
        if (!_remapping.CanApply) return;
        GamePreferences.Save(_draft); _saved = _draft.Copy(); _confirmDisplay = false; _row = 0;
        _message = "Configurações salvas.";
    }
    public void RevertDisplay()
    {
        GamePreferences.Apply(_saved); _draft = _saved.Copy(); _confirmDisplay = false; _row = 0;
        _message = "Alterações de vídeo revertidas.";
    }
    private void OnApplicationFocus(bool focused) { if (!focused) _remapping.Cancel(); }

    private void OnDestroy() { if (_confirmDisplay) GamePreferences.Apply(_saved); GamePreferences.ReleaseDirectControls(this); }
}
