#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Review scene of the Golpes: the keys own the same cards of the run, one by one, so everything after that is the code of
/// the run. Nothing is saved; delete it with its scene once the Golpes are approved in a run.
/// </summary>
[RequireComponent(typeof(PlayerActor), typeof(AbilityHolder))]
[DisallowMultipleComponent]
public sealed class GolpesTest : MonoBehaviour
{
    [SerializeField] private WeaponScript _gauntlet;

    // Dying reloads the scene and keeps what was on; a new Play starts with everything off.
    private static bool _weight, _air, _charge, _everyPunch;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void NewPlay() => _weight = _air = _charge = _everyPunch = false;

    private PlayerActor _player;
    private RunBoons _run;
    private BreakerGauntletCombat _combat;

    /// <summary>The run that holds the cards wakes one frame after the weapon.</summary>
    public bool Ready { get; private set; }
    public GolpeSignals Signals => _combat.EnsureGolpes().Signals;
    public GolpesOn On => new GolpesOn(_weight, _air, _charge, 1f, _everyPunch);
    internal bool Busy => Ready && _combat.EnsureGolpes().Busy;

    public void Configure(WeaponScript gauntlet) => _gauntlet = gauntlet;

    private void Awake() => _player = GetComponent<PlayerActor>();
    private void Start()
    {
        if (TryGetComponent(out _run)) return; // A test that already has a run.
        _player.EquipWeapon(_gauntlet); _run = gameObject.AddComponent<RunBoons>();
    }

    private void Update()
    {
        if (Ready || !_run || _run.WeaponModifiers == null || _player.CurrentWeapon != _run.RunWeapon || !TryGetComponent(out _combat)) return;
        Ready = true; Apply();
    }

    /// <summary>Valid for the next punch or skill: what is already in the air keeps what it started with.</summary>
    public void Set(bool weight, bool air, bool charge, bool airEveryPunch = false)
    {
        _weight = weight; _air = air; _charge = charge; _everyPunch = air && airEveryPunch;
        if (Ready) Apply();
    }

    private void Apply()
    {
        var cards = _run.WeaponModifiers.Expansion; var others = cards.Acquisitions; cards.Clear();
        foreach (var other in others) if (!GauntletGolpeCatalog.IsGolpe(other.Id)) cards.Record(other.Id, other.Slots);
        Own(_weight, GauntletGolpeCatalog.HeavyWeightId); Own(_air, GauntletGolpeCatalog.AirFistId);
        Own(_charge, GauntletGolpeCatalog.PlantedChargeId); Own(_everyPunch, GauntletGolpeCatalog.AirFistEveryPunchId);
        _combat.RefreshGolpes();
        void Own(bool on, string id) { if (on) cards.Record(id, BoonSlotMask.AllTargets); }
    }

    public void FillAsura() { if (Ready) _combat.AddAsuraEnergy(AsuraMomentum.Maximum); }
    public void StopAll() { if (Ready) _combat.EnsureGolpes().Cancel(); }
}
#endif
