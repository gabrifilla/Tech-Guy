using System.Collections.Generic;
using TechGuy.Cameras;
using UnityEngine;

/// <summary>
/// Etapa 5N (14/11/2026), refeito na N2b (15/11/2026): frames the Nexus room by room. The top-down camera follows a focus
/// point that always tracks the player with light damping, clamped to the current room's rectangle (plus a margin), so each
/// room reads as one composed picture. Crossing a doorway does not retarget the camera: the clamp rectangle itself blends to
/// the next room's over ~0.6 s (smoothstep), so the view keeps moving the way the player moves, without jolts or reversals.
/// The first entry of each visit shows the room's title.
/// </summary>
[RequireComponent(typeof(TG_TopDown_Camera))]
[DefaultExecutionOrder(-50)] // move the focus before TG_TopDown_Camera.Update reads it, so the view never lags a frame
public sealed class NexusRoomFraming : MonoBehaviour
{
    [SerializeField] private Transform _player;
    [SerializeField] private NexusRoom[] _rooms = new NexusRoom[0];
    [SerializeField] private Vector2 _halfView = new Vector2(6.5f, 3.5f);
    [SerializeField, Min(.01f)] private float _followSeconds = .15f;
    [SerializeField, Min(.01f)] private float _blendSeconds = .6f;
    [SerializeField, Min(0f)] private float _margin = 1.5f;
    [Tooltip("Past the room's bounds the camera still follows this fraction of the player's movement, so it leans toward the "
           + "doorway instead of stopping dead and then sweeping across to the next room.")]
    [SerializeField, Range(0f, 1f)] private float _edgeGive = .4f;
    [SerializeField, Min(.1f)] private float _titleSeconds = 2.4f;

    private TG_TopDown_Camera _camera;
    private Transform _focus;
    private Vector3 _velocity;
    private Rect _from, _to;
    private float _blendStart = float.NegativeInfinity;
    private readonly HashSet<NexusRoom> _visited = new HashSet<NexusRoom>();
    private float _titleUntil;
    private GUIStyle _title, _subtitle;

    public NexusRoom Current { get; private set; }
    public Transform Focus => _focus;

    public void Configure(Transform player, NexusRoom[] rooms) { _player = player; _rooms = rooms ?? new NexusRoom[0]; }

    private void Awake()
    {
        _camera = GetComponent<TG_TopDown_Camera>();
        _focus = new GameObject("Nexus camera focus").transform;
        if (!_player && _camera.m_Target) _player = _camera.m_Target;
    }

    private void Start()
    {
        if (!_player) { enabled = false; return; }
        Current = RoomAt(_player.position) ?? Current;
        _from = _to = Current ? Current.FocusBounds(_halfView, _margin) : new Rect(_player.position.x, _player.position.z, 0f, 0f);
        _focus.position = Clamp(_player.position, _to);
        _focus.position += new Vector3(_player.position.x - _focus.position.x, 0f, _player.position.z - _focus.position.z) * _edgeGive;
        _camera.m_Target = _focus;
        if (Current) Enter(Current, show: false);
    }

    private NexusRoom RoomAt(Vector3 point)
    {
        foreach (var room in _rooms) if (room && room.Contains(point)) return room;
        return null;
    }

    private void Update()
    {
        if (!_player) return;
        var room = RoomAt(_player.position);
        if (room && room != Current)
        {
            // Blend from wherever the bounds are right now (even mid-blend), so a quick back-and-forth never snaps.
            _from = Bounds(); _to = room.FocusBounds(_halfView, _margin); _blendStart = Time.unscaledTime;
            Enter(room, show: true);
        }
        // Corridors keep the last room's bounds (grown by the margin): the camera leans into the doorway and waits there.
        Vector3 goal = Clamp(_player.position, Bounds());
        goal.x += (_player.position.x - goal.x) * _edgeGive;
        goal.z += (_player.position.z - goal.z) * _edgeGive;
        _focus.position = Vector3.SmoothDamp(_focus.position, goal, ref _velocity, _followSeconds, Mathf.Infinity, Time.unscaledDeltaTime);
    }

    /// <summary>The current clamp rectangle: the room's bounds, or a smoothstep blend between two rooms' bounds.</summary>
    public Rect Bounds()
    {
        float t = Mathf.Clamp01((Time.unscaledTime - _blendStart) / _blendSeconds);
        if (t >= 1f) return _to;
        t = t * t * (3f - 2f * t);
        return Rect.MinMaxRect(Mathf.Lerp(_from.xMin, _to.xMin, t), Mathf.Lerp(_from.yMin, _to.yMin, t),
                               Mathf.Lerp(_from.xMax, _to.xMax, t), Mathf.Lerp(_from.yMax, _to.yMax, t));
    }

    private static Vector3 Clamp(Vector3 point, Rect bounds) =>
        new Vector3(Mathf.Clamp(point.x, bounds.xMin, bounds.xMax), point.y, Mathf.Clamp(point.z, bounds.yMin, bounds.yMax));

    private void Enter(NexusRoom room, bool show)
    {
        Current = room;
        if (_visited.Add(room) && show) _titleUntil = Time.unscaledTime + _titleSeconds;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !Current || Time.unscaledTime > _titleUntil || GameplayModal.IsOpen) return;
        float t = _titleUntil - Time.unscaledTime;
        float alpha = Mathf.Clamp01(Mathf.Min(t / .4f, (_titleSeconds - t) / .3f));
        _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _subtitle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
        _title.fontSize = Mathf.RoundToInt(Screen.height / 22f); _subtitle.fontSize = Mathf.RoundToInt(Screen.height / 45f);
        Color accent = Current.Accent; accent.a = alpha;
        _title.normal.textColor = accent; _subtitle.normal.textColor = new Color(.85f, .88f, .92f, alpha);
        float y = Screen.height * .12f;
        GUI.Label(new Rect(0, y, Screen.width, Screen.height * .07f), Current.Title.ToUpperInvariant(), _title);
        GUI.Label(new Rect(0, y + Screen.height * .065f, Screen.width, Screen.height * .04f), Current.Subtitle, _subtitle);
    }

    private void OnDestroy() { if (_focus) Destroy(_focus.gameObject); }
}
