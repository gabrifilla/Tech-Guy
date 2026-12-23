using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The artifact cabinet of the Nexus (Etapa 4b, 12/11/2026): where the artifacts are kept and one is equipped for
/// the next run. Each shelf niche holds one artifact — dark while unknown, lit once owned, gold when equipped.
/// Standing next to it shows a mini menu (no full-screen panel): keys 1..N equip or put back the artifact of
/// that niche; the interaction key puts the equipped one back. The scene brings the
/// cabinet itself (<see cref="ConfigureVisuals"/>).
/// </summary>
public sealed class ArtifactCabinet : MonoBehaviour
{
    public const float InteractionRadius = 1.7f;   // small: the terminal (2.2) and the pedestals (1.35) share the Oficina
    private static readonly Color Dark = new Color(.05f, .06f, .08f),
        Owned = new Color(.30f, .92f, 1f), Equipped = new Color(1f, .82f, .32f);

    /// <summary>Scene pieces of one shelf niche, in the order of <see cref="Artifacts.All"/>.</summary>
    [Serializable]
    public sealed class Niche
    {
        public Renderer back;
        [Tooltip("Só aparece quando o artefato é do jogador.")] public Renderer item;
        [Tooltip("Só aparece no artefato equipado.")] public GameObject equippedMark;
    }

    [SerializeField] private Transform _player;
    [SerializeField, Tooltip("Peças da cena, uma por artefato.")] private Niche[] _niches = Array.Empty<Niche>();
    [SerializeField] private Light _sceneGlow;

    private MetaProgressStore _store;
    private MetaProgressProfile _profile;
    private readonly ProximityMenu _menu = new ProximityMenu();
    private readonly List<ProximityMenu.Option> _options = new List<ProximityMenu.Option>(5);
    private MaterialPropertyBlock _tint;

    public MetaProgressProfile Profile => _profile;

    /// <summary>Scene builders and tests bind the player here (no scene lookup at runtime).</summary>
    public void Configure(Transform player) => _player = player;

    public void ConfigureVisuals(Niche[] niches, Light glow) { _niches = niches; _sceneGlow = glow; }

    private void Start()
    {
        _store = MetaProgressStore.CreateDefault();
        Reload();
    }

    private bool PlayerInRange => _player &&
        Vector3.ProjectOnPlane(_player.position - transform.position, Vector3.up).sqrMagnitude <= InteractionRadius * InteractionRadius;

    private bool Blocked => GameplayModal.IsOpen || DialoguePanel.IsOpen || Time.timeScale <= 0f;

    /// <summary>Re-reads the profile and relights the niches (a gift handed elsewhere may have added an artifact).</summary>
    public void Reload()
    {
        _store ??= MetaProgressStore.CreateDefault();
        _profile = _store.Load();
        for (int i = 0; i < _niches.Length && i < Artifacts.All.Count; i++)
            ShowNiche(_niches[i], _profile.HasArtifact(Artifacts.All[i].Id), _profile.HasEquipped(Artifacts.All[i].Id));
        if (_sceneGlow) _sceneGlow.color = _profile.equippedArtifact.Length > 0 ? Equipped : Owned;
    }

    /// <summary>Empty: a dark hole. Owned: the artifact on a lit back. Equipped: gold, with its frame.</summary>
    private void ShowNiche(Niche niche, bool owned, bool equipped)
    {
        Color light = equipped ? Equipped : Owned;
        if (niche.item) { niche.item.enabled = owned; Tint(niche.item, Color.Lerp(light, Color.white, .25f), light * (equipped ? .9f : .45f)); }
        if (niche.back) Tint(niche.back, owned ? light * .3f : Dark, owned ? light * (equipped ? .28f : .14f) : Color.black);
        if (niche.equippedMark) niche.equippedMark.SetActive(equipped);
    }

    private void Tint(Renderer target, Color color, Color emission)
    {
        _tint ??= new MaterialPropertyBlock();
        _tint.SetColor("_BaseColor", color); _tint.SetColor("_EmissionColor", emission); target.SetPropertyBlock(_tint);
    }

    /// <summary>Equips the artifact of niche <paramref name="index"/>, or puts it back when it is the equipped one.</summary>
    public bool TryToggle(int index)
    {
        if (index < 0 || index >= Artifacts.All.Count) return false;
        var artifact = Artifacts.All[index];
        _profile = _store.Load();
        if (!_profile.HasArtifact(artifact.Id))
        { RunToast.Show("Este nicho ainda está vazio. Origem: " + artifact.Source + ".", new Color(.6f, .66f, .7f), 3f); return false; }
        bool wasEquipped = _profile.HasEquipped(artifact.Id);
        bool ok = _store.TryEquipArtifact(wasEquipped ? "" : artifact.Id, out _);
        Reload();
        if (ok) RunToast.Show(wasEquipped ? artifact.Name + " guardado no armário." : "Equipado: " + artifact.Name + ". Vale a partir da próxima run.", Equipped, 3.5f);
        return ok;
    }

    /// <summary>Puts the equipped artifact back. False when nothing is equipped.</summary>
    public bool TryStore()
    {
        _profile = _store.Load();
        if (_profile.equippedArtifact.Length == 0) return false;
        bool ok = _store.TryEquipArtifact("", out _);
        Reload();
        if (ok) RunToast.Show("Artefato guardado. Você parte sem nenhum.", Owned, 3f);
        return ok;
    }

    private bool _wasInRange;

    private void Update()
    {
        bool inRange = PlayerInRange;
        if (inRange && !_wasInRange) Reload(); // pick up artifacts earned since the last visit
        _wasInRange = inRange;
        if (Blocked || !inRange) return;
        for (int i = 0; i < Artifacts.All.Count; i++)
            if (_menu.WasChosen(i + 1)) { TryToggle(i); return; }
        if (_menu.WasChosen(0)) TryStore();
    }

    private void OnGUI()
    {
        if (Blocked || !PlayerInRange || _profile == null) return;
        _options.Clear();
        bool anyEquipped = _profile.equippedArtifact.Length > 0;
        _options.Add(new ProximityMenu.Option("Guardar o artefato equipado", "", anyEquipped, anyEquipped ? "" : "NENHUM"));
        int ownedCount = 0;
        foreach (var artifact in Artifacts.All)
        {
            bool owned = _profile.HasArtifact(artifact.Id), equipped = _profile.HasEquipped(artifact.Id);
            if (owned) ownedCount++;
            _options.Add(owned
                ? new ProximityMenu.Option(artifact.Name, artifact.Description, true, equipped ? "EQUIPADO" : "EQUIPAR")
                : new ProximityMenu.Option("Nicho vazio", "Origem: " + artifact.Source + ".", false, "BLOQUEADO"));
        }
        _menu.Draw("ARMÁRIO DE ARTEFATOS", ownedCount + "/" + Artifacts.All.Count + " encontrados  ·  1 equipado por run", _options, anyEquipped ? 4 : 2);
    }
}
