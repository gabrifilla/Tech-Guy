using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows the name of each area of the Nexus the first time the player walks into it in a visit. The arrival counts: the
/// plaza is named as soon as nothing (results, conversation, pause) is in front of it. It never touches the camera.
/// </summary>
public sealed class NexusAreaTitles : MonoBehaviour
{
    [SerializeField] private Transform _player;
    [SerializeField] private NexusRoom[] _areas = new NexusRoom[0];
    [SerializeField] private RunResultsPresenter _results;
    [SerializeField, Min(.8f)] private float _seconds = 2.4f;

    private readonly HashSet<NexusRoom> _visited = new HashSet<NexusRoom>();
    private float _until = float.NegativeInfinity;
    private GUIStyle _title, _subtitle;

    /// <summary>The last area announced in this visit.</summary>
    public NexusRoom Shown { get; private set; }
    public int ShownCount => _visited.Count;

    public void Configure(Transform player, NexusRoom[] areas, RunResultsPresenter results) { _player = player; _areas = areas; _results = results; }

    private bool Covered => Time.timeScale <= 0f || GameplayModal.IsOpen || (_results && _results.BlocksInput);

    private void Update()
    {
        if (!_player || Covered) return;
        foreach (var area in _areas)
        {
            if (!area || !area.Contains(_player.position)) continue;
            if (_visited.Add(area)) { Shown = area; _until = Time.unscaledTime + _seconds; }
            return;
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !Shown || Time.unscaledTime > _until || Covered) return;
        float left = _until - Time.unscaledTime, alpha = Mathf.Clamp01(Mathf.Min(left / .4f, (_seconds - left) / .3f));
        _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _subtitle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
        _title.fontSize = Mathf.RoundToInt(Screen.height / 22f); _subtitle.fontSize = Mathf.RoundToInt(Screen.height / 45f);
        Color accent = Shown.Accent; accent.a = alpha;
        _title.normal.textColor = accent; _subtitle.normal.textColor = new Color(.85f, .88f, .92f, alpha);
        float y = Screen.height * .12f;
        GUI.Label(new Rect(0, y, Screen.width, Screen.height * .07f), Shown.Title.ToUpperInvariant(), _title);
        GUI.Label(new Rect(0, y + Screen.height * .065f, Screen.width, Screen.height * .04f), Shown.Subtitle, _subtitle);
    }
}
