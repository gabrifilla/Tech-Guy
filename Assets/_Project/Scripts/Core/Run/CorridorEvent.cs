using System;
using UnityEngine;

/// <summary>
/// Etapa 5c: one thing standing in a corridor. Caches, memories and repair points resolve when the player touches them;
/// the corrupt bargain asks for the interaction key. The owner decides the effect (<see cref="ProgressionDirector"/>)
/// and returns false to keep the event (for example, a bargain refused at low health). Gray-box presentation.
/// </summary>
public sealed class CorridorEvent : MonoBehaviour
{
    public const float TouchRadius = 1.4f, InteractRadius = 2.6f;
    private static readonly Color Cyan = new Color(.35f, .9f, 1f), Memory = new Color(.85f, .9f, 1f),
        Glitch = new Color(1f, .25f, .7f), Heal = new Color(.4f, 1f, .5f);

    private Transform _player, _visual;
    private Func<bool> _canAct;
    private Func<CorridorEvent, bool> _resolve;
    private Material _material;
    private GUIStyle _prompt;
    private float _seed;

    public CorridorEventKind Kind { get; private set; }
    public bool Resolved { get; private set; }
    public string Notice { get; set; }

    public static CorridorEvent Spawn(Transform parent, Vector3 position, CorridorEventKind kind, Transform player,
        Func<bool> canAct, Func<CorridorEvent, bool> resolve)
    {
        var go = new GameObject("Evento de corredor — " + kind);
        if (parent) go.transform.SetParent(parent, true);
        go.transform.position = position;
        var corridor = go.AddComponent<CorridorEvent>();
        corridor.Kind = kind; corridor._player = player; corridor._canAct = canAct; corridor._resolve = resolve;
        corridor._seed = UnityEngine.Random.value * 10f;
        corridor.Build();
        return corridor;
    }

    private void Build()
    {
        Color color = Kind == CorridorEventKind.DataCache ? Cyan : Kind == CorridorEventKind.DanteMemory ? Memory :
            Kind == CorridorEventKind.CorruptBargain ? Glitch : Heal;
        _material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        _material.SetColor("_BaseColor", color);
        _visual = new GameObject("Visual").transform;
        _visual.SetParent(transform, false);
        switch (Kind)
        {
            case CorridorEventKind.DanteMemory:
                Part(PrimitiveType.Cube, new Vector3(0f, 1.3f, 0f), new Vector3(1.3f, .85f, .08f)); // the broken monitor
                Part(PrimitiveType.Cube, new Vector3(0f, .45f, 0f), new Vector3(.12f, .9f, .12f));
                break;
            case CorridorEventKind.RepairPoint:
                Part(PrimitiveType.Cube, new Vector3(0f, 1.1f, 0f), new Vector3(.8f, .25f, .25f));
                Part(PrimitiveType.Cube, new Vector3(0f, 1.1f, 0f), new Vector3(.25f, .8f, .25f));
                break;
            default:
                Part(PrimitiveType.Cube, new Vector3(0f, 1f, 0f), Vector3.one * (Kind == CorridorEventKind.CorruptBargain ? .8f : .6f));
                break;
        }
        var ring = CombatGroundRing.Create(transform, "Marca do evento", color);
        ring.Draw(transform.position, Kind == CorridorEventKind.CorruptBargain ? InteractRadius : TouchRadius, .08f);
    }

    private void Part(PrimitiveType type, Vector3 position, Vector3 scale)
    {
        var part = GameObject.CreatePrimitive(type);
        Destroy(part.GetComponent<Collider>());
        part.transform.SetParent(_visual, false);
        part.transform.localPosition = position; part.transform.localScale = scale;
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = _material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private float PlayerDistance => _player ? Vector3.ProjectOnPlane(_player.position - transform.position, Vector3.up).magnitude : float.MaxValue;
    private bool CanAct => !Resolved && !GameplayModal.IsOpen && (_canAct == null || _canAct());

    private void Update()
    {
        if (_visual)
        {
            float t = Time.time + _seed;
            if (Kind == CorridorEventKind.DataCache || Kind == CorridorEventKind.RepairPoint)
            { _visual.localRotation = Quaternion.Euler(0f, t * 90f, 0f); _visual.localPosition = Vector3.up * (.15f * Mathf.Sin(t * 2f)); }
            else if (Kind == CorridorEventKind.CorruptBargain)
                _visual.localPosition = new Vector3(Mathf.PerlinNoise(t * 9f, 0f) - .5f, 0f, Mathf.PerlinNoise(0f, t * 9f) - .5f) * .15f;
        }
        if (!CanAct) return;
        if (Kind == CorridorEventKind.CorruptBargain)
        {
            if (PlayerDistance <= InteractRadius && GamePreferences.WasPressed(GamePreferences.InteractionAction)) Trigger();
        }
        else if (PlayerDistance <= TouchRadius) Trigger();
    }

    /// <summary>Resolves the event now (touch, interaction key, or tests).</summary>
    public bool Trigger()
    {
        if (!CanAct || _resolve == null) return false;
        if (!_resolve(this)) return false;
        Resolved = true;
        Destroy(gameObject, .05f);
        return true;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || Kind != CorridorEventKind.CorruptBargain || !CanAct ||
            PlayerDistance > InteractRadius) return;
        _prompt ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _prompt.fontSize = Mathf.RoundToInt(Screen.height / 36f);
        _prompt.normal.textColor = Glitch;
        string key = "[" + GamePreferences.BindingLabel(GamePreferences.InteractionAction) + "] ";
        string text = string.IsNullOrEmpty(Notice)
            ? key + "Aceitar o trato: −" + Mathf.RoundToInt(CorridorEventPlan.BargainHealthCost * 100f) + "% de vida por " +
              CorridorEventPlan.BargainFragmentsMin + "–" + CorridorEventPlan.BargainFragmentsMax + " Fragmentos"
            : Notice;
        GUI.Label(new Rect(0, Screen.height * .70f, Screen.width, Screen.height * .06f), text, _prompt);
    }

    private void OnDestroy() { if (_material) Destroy(_material); }
}
