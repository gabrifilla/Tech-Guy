using UnityEngine;

public sealed class TutorialHUD : MonoBehaviour
{
    [SerializeField] private TutorialDirector _tutorial;
    private CombatSpeech _speech;
    private TutorialStage? _spokenStage;
    private GUIStyle _title, _body, _caption;
    public void Configure(TutorialDirector tutorial) => _tutorial = tutorial;
    private void Update()
    {
        if (!_tutorial || !_tutorial.enabled) return;
        if (_tutorial.IsLeaving) { if (_speech) _speech.Clear(); return; }
        if (_spokenStage == _tutorial.Stage || _tutorial.RewardVisible) return;
        _spokenStage = _tutorial.Stage;
        if (!_speech) _speech = CombatSpeech.Create(transform);
        _speech.Clear();
        _speech.Say(null, _tutorial.Stage == TutorialStage.Skill ? "Use as habilidades da barra inferior. Os atalhos podem ser alterados nas configurações."
            : _tutorial.CurrentBeat.transmission, 9f);
    }
    private void OnDisable() { if (_speech) _speech.Clear(); }
    private void OnGUI()
    {
        if (Time.timeScale <= 0f || !_tutorial || !_tutorial.enabled || _tutorial.IsLeaving) return;
        if (_title == null)
        {
            _title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, wordWrap = true };
            _body = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            _caption = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        }
        Matrix4x4 matrix = GUI.matrix; Color color = GUI.color;
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        float width = Screen.width / scale;
        if (!_tutorial.RewardVisible)
        {
            GUI.color = new Color(.025f,.04f,.065f,.94f);
            GUI.DrawTexture(new Rect(24,88,470,250), Texture2D.whiteTexture);
            GUI.color = ScreenKit.Ico;
            GUI.DrawTexture(new Rect(24,88,470,3), Texture2D.whiteTexture);
            GUI.Label(new Rect(42,100,430,22), "CALIBRAÇÃO  /  " + ((int)_tutorial.Stage+1) + " DE 7", _caption);
            GUI.color = Color.white;
            GUI.Label(new Rect(42,127,430,40), _tutorial.CurrentBeat.title, _title);
            GUI.color = new Color(1,.78f,.4f);
            GUI.Label(new Rect(42,167,430,28), ControlHint(), _body);
            GUI.color = Color.white;
            GUI.Label(new Rect(42,201,430,85), Instruction(), _body);
            string progress = _tutorial.Stage == TutorialStage.BasicAttack ? _tutorial.BasicHits + " / 3 acertos" :
                _tutorial.Stage == TutorialStage.Encounter ? _tutorial.Defeated + " / " + _tutorial.EnemyCount + " drones" : "";
            GUI.Label(new Rect(42,290,430,24), progress, _caption);
        }
        GUI.color = Color.white;
        GUI.Label(new Rect(width-250,26,226,40), "ESC  ·  Pausar / pular tutorial", _caption);
        GUI.matrix = matrix; GUI.color = color;
    }
    private string ControlHint()
    {
        switch (_tutorial.Stage)
        {
            case TutorialStage.Movement:
            case TutorialStage.Departure: return GamePreferences.UsesDirectControls ? GamePreferences.MovementLabel : GamePreferences.BindingLabel(GameControl.Primary) + " / " + GamePreferences.BindingLabel(GameControl.Move);
            case TutorialStage.Dodge: return GamePreferences.BindingLabel(GameControl.Dash);
            case TutorialStage.BasicAttack: return TutorialDirector.BasicAttackControl;
            case TutorialStage.Skill: return GamePreferences.BindingLabel(GameControl.Skill1);
            default: return _tutorial.CurrentBeat.control;
        }
    }
    private string Instruction() => GamePreferences.UsesDirectControls && (_tutorial.Stage == TutorialStage.Movement || _tutorial.Stage == TutorialStage.Departure)
        ? "Use " + GamePreferences.MovementLabel + " para chegar ao marcador. O mouse controla a mira, independentemente do movimento."
        : GamePreferences.UsesDirectControls && _tutorial.Stage == TutorialStage.BasicAttack
        ? "Aproxime-se com " + GamePreferences.MovementLabel + " e use " + GamePreferences.BindingLabel(GameControl.Primary) + " para atacar. Acompanhe o contato e a reação."
        : _tutorial.Stage == TutorialStage.BasicAttack
        ? TutorialDirector.BasicAttackInstruction
        : _tutorial.Stage == TutorialStage.Skill ? "Aponte para o alvo e use a habilidade 1. Observe a recarga."
        : _tutorial.CurrentBeat.instruction;
}
