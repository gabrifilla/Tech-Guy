using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dante's new look over the player's own skeleton. The equipped Manopla is still the gray-box prefab in his hand: this
/// hides its model, wears Ico in its place and gives her its light. Whether the weapon shows is read from the renderers
/// of that prefab, so whoever switches them (the prologue) also decides when Ico appears.
/// </summary>
[DisallowMultipleComponent]
public sealed class DanteVisual : MonoBehaviour
{
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor"), OutlineColor = Shader.PropertyToID("_OutlineColor"),
        OutlineWidth = Shader.PropertyToID("_OutlineWidth"), OutlineBack = Shader.PropertyToID("_OutlineBack");
    // The line of Dante_Corpo and Dante_Ico, from before the lilac silhouette: thin, dark and drawn over the body too.
    private static readonly Color ThinLine = new Color(.1f, .09f, .2f);
    private const float ThinWidth = .007f;

    [SerializeField] private PlayerActor _player;
    [SerializeField, Tooltip("Partes que só existem com a Ico: o punho e o cabo.")] private Renderer[] _ico;
    [SerializeField, Tooltip("Mão direita sem a Ico.")] private Renderer _bareHand;
    [SerializeField] private Light _glow;
    [SerializeField, Tooltip("Renderers do visual anterior que esta troca desligou; desfazer religa só estes.")] private Renderer[] _previous;
    [SerializeField, Min(.01f), Tooltip("Intensidade da manopla cinza que vale brilho normal na Ico.")] private float _restIntensity = 1.2f;
    [SerializeField, Min(1f)] private float _maximumGlow = 4f;

    private readonly List<IcoGauntletGlow> _found = new List<IcoGauntletGlow>();
    private IcoGauntletGlow _held;
    private Renderer _heldModel;
    private Light _heldLight;
    private MaterialPropertyBlock _block;
    private readonly List<Material> _materials = new List<Material>();
    private readonly Dictionary<Material, Material> _thinOf = new Dictionary<Material, Material>(), _lilacOf = new Dictionary<Material, Material>();
    private bool _thin;

    public IReadOnlyList<Renderer> Previous => _previous;

    public void Configure(PlayerActor player, Renderer[] ico, Renderer bareHand, Light glow, Renderer[] previous)
    { _player = player; _ico = ico; _bareHand = bareHand; _glow = glow; _previous = previous; }

    private void Awake() => ShowOutline(GamePreferences.DanteOutline);

    private void OnDestroy()
    {
        ShowOutline(true);
        foreach (var copy in _lilacOf.Keys) Destroy(copy);
    }

    /// <summary>The materials of the project are never written: without the silhouette he wears copies made here.</summary>
    private void ShowOutline(bool lilac)
    {
        if (_thin != lilac) return;
        _thin = !lilac;
        foreach (var part in GetComponentsInChildren<Renderer>(true))
        {
            part.GetSharedMaterials(_materials); bool changed = false;
            for (int i = 0; i < _materials.Count; i++)
            {
                var other = lilac ? Lilac(_materials[i]) : Thin(_materials[i]);
                if (other) { _materials[i] = other; changed = true; }
            }
            if (changed) part.SetSharedMaterials(_materials);
        }
    }

    // Null: not one of ours, leave it there.
    private Material Lilac(Material copy) => copy && _lilacOf.TryGetValue(copy, out var lilac) ? lilac : null;

    private Material Thin(Material lilac)
    {
        if (!lilac || !lilac.HasProperty(OutlineBack) || lilac.GetFloat(OutlineBack) <= 0f) return null;
        if (_thinOf.TryGetValue(lilac, out var copy)) return copy;
        copy = new Material(lilac) { name = lilac.name + " (thin line, owned)", hideFlags = HideFlags.DontSave };
        copy.SetColor(OutlineColor, ThinLine); copy.SetFloat(OutlineWidth, ThinWidth); copy.SetFloat(OutlineBack, 0f);
        _thinOf.Add(lilac, copy); _lilacOf.Add(copy, lilac);
        return copy;
    }

    // Late: weapons are equipped and cutscenes run before it, so the gray model never reaches a frame.
    private void LateUpdate()
    {
        ShowOutline(GamePreferences.DanteOutline); // Also while paused, so the option answers at once.
        if (!_player || !_player.HandTransform) return;
        _player.HandTransform.GetComponentsInChildren(false, _found);
        // On equip the previous instance stays until the end of the frame; the last one is the current.
        var current = _found.Count > 0 ? _found[_found.Count - 1] : null;
        if (current != _held)
        {
            _held = current; _heldModel = null; _heldLight = null;
            foreach (var glove in _found) Hide(glove);
        }
        bool worn = _held && _heldModel && _heldModel.enabled;
        foreach (var part in _ico) if (part.enabled != worn) part.enabled = worn;
        if (_bareHand.enabled == worn) _bareHand.enabled = !worn;
        if (_glow.enabled != worn) _glow.enabled = worn;
        if (worn) Shine();
    }

    // The objects are turned off and not the renderers: their "enabled" still says whether the weapon should show.
    private void Hide(IcoGauntletGlow glove)
    {
        foreach (var part in glove.GetComponentsInChildren<Renderer>(true))
        { if (glove == _held && !_heldModel) _heldModel = part; if (part.gameObject != glove.gameObject) part.gameObject.SetActive(false); }
        foreach (var part in glove.GetComponentsInChildren<Light>(true))
        { if (glove == _held && !_heldLight) _heldLight = part; if (part.gameObject != glove.gameObject) part.gameObject.SetActive(false); }
    }

    private void Shine()
    {
        float intensity = _heldLight ? _heldLight.intensity : _restIntensity;
        _glow.intensity = intensity; _glow.transform.position = _player.HandTransform.position;
        _block ??= new MaterialPropertyBlock();
        foreach (var part in _ico)
        {
            part.GetPropertyBlock(_block);
            _block.SetColor(EmissionColor, part.sharedMaterial.GetColor(EmissionColor) * Mathf.Min(_maximumGlow, intensity / _restIntensity));
            part.SetPropertyBlock(_block);
        }
    }
}
