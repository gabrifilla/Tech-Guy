using System.Collections.Generic;
using UnityEngine;

public enum AsuraTestMode { Current, Form }

/// <summary>
/// Review-scene prototype: switches the player between today's Asura (with the finisher timing fixed) and the Asura
/// Form. Works on runtime copies of the weapon and of the ability, so no asset, run, save or preference changes.
/// </summary>
[RequireComponent(typeof(PlayerActor), typeof(AbilityHolder))]
[DisallowMultipleComponent]
public sealed class AsuraFormTest : MonoBehaviour, IAsuraFormHook
{
    private const int AsuraSlot = 3;

    private struct PendingRepeat { public GauntletStrike Strike; public float Wait; }

    [SerializeField] private WeaponScript _gauntlet;
    [Tooltip("Cópia do Asura só para este teste: golpe final em 1,8 s e com pausa de impacto.")]
    [SerializeField] private BreakerGauntletAbility _correctedAsura;
    [SerializeField] private AsuraTestMode _mode = AsuraTestMode.Current;
    [SerializeField] private AsuraFormSettings _settings = new AsuraFormSettings();
    [Tooltip("Só imagem, som e ritmo: nada aqui muda dano ou duração.")]
    [SerializeField] private AsuraFormLook _look = new AsuraFormLook();

    private readonly List<PendingRepeat> _repeats = new List<PendingRepeat>();
    private readonly List<Actor> _struck = new List<Actor>();
    private PlayerActor _player;
    private AbilityHolder _holder;
    private BreakerGauntletCombat _combat;
    private WeaponScript _weapon;
    private BreakerGauntletAbility _currentAsura, _formAsura;
    private AsuraFormState _state;
    private AsuraFormPresentation _show;
    private readonly AsuraFormShockwave _wave = new AsuraFormShockwave();
    private AsuraFinisherSize _burstSize;
    private Vector3 _burstArea; // Width, seconds until the blow, length.
    private bool _entering, _expired;

    public AsuraTestMode Mode => _mode;
    public AsuraFormSettings Settings => _settings;
    public AsuraFormLook Look => _look;
    internal AsuraFormPresentation Presentation => _show;
    public bool FormActive => _state != null && _state.IsActive;
    /// <summary>The entrance is playing: active, protected, and the clock of the form still full.</summary>
    public bool Entering => _entering;
    public float Remaining => _state != null ? _state.Remaining : 0f;
    public int Hits => _state != null ? _state.Hits : 0;
    public AsuraFinisherSize FinisherSize => _state != null ? _state.FinisherSize : AsuraFinisherSize.Small;
    public int PendingRepeats => _repeats.Count;

    public void Configure(WeaponScript gauntlet, BreakerGauntletAbility correctedAsura) { _gauntlet = gauntlet; _correctedAsura = correctedAsura; }

    private bool Live => isActiveAndEnabled && _player && !_player.IsDead && _holder && _holder.isActiveAndEnabled &&
        _combat && _combat.isActiveAndEnabled && _combat.IsEquipped && _player.CurrentWeapon == _weapon;

    private void Awake()
    {
        _player = GetComponent<PlayerActor>(); _holder = GetComponent<AbilityHolder>();
        _state = new AsuraFormState(_settings);
        _currentAsura = Instantiate(_correctedAsura); _formAsura = Instantiate(_correctedAsura);
        _formAsura.cooldownTime = 0f; // The full meter is the only gate of the form.
        _weapon = Instantiate(_gauntlet); ((Object)_weapon).name = _gauntlet.name;
        _weapon.abilities = (Ability[])_gauntlet.abilities.Clone();
        _weapon.abilities[AsuraSlot] = _mode == AsuraTestMode.Form ? _formAsura : _currentAsura;
        _show = AsuraFormPresentation.Create(transform, _look);
    }

    private void OnEnable() { _holder.AttackHitsResolved += OnDirectHits; _player.Died += OnPlayerDied; }
    private void Start() => _player.EquipWeapon(_weapon);

    private void OnDisable()
    {
        _holder.AttackHitsResolved -= OnDirectHits; _player.Died -= OnPlayerDied;
        StopForm();
        if (_combat && ReferenceEquals(_combat.AsuraForm, this)) _combat.AsuraForm = null;
    }

    private void OnDestroy()
    {
        if (_show) Destroy(_show.gameObject);
        if (_weapon) Destroy(_weapon);
        if (_currentAsura) Destroy(_currentAsura);
        if (_formAsura) Destroy(_formAsura);
    }

    /// <summary>Switches at any moment: the action in progress, the form and its pending repeats stop first.</summary>
    public bool SetMode(AsuraTestMode mode)
    {
        if (mode == _mode) return true;
        if (!_holder.TryStopEncounterOffense()) return false;
        StopForm();
        _mode = mode;
        _weapon.abilities[AsuraSlot] = mode == AsuraTestMode.Form ? _formAsura : _currentAsura;
        BindHook();
        _holder.RefreshAfterBoonAcquisition(); // Keeps the clocks of Q/E/R; only the replaced Asura starts fresh.
        return true;
    }

    public void FillMeter() { if (_combat) _combat.AddAsuraEnergy(AsuraMomentum.Maximum); }

    private void BindHook()
    {
        if (!_combat) TryGetComponent(out _combat);
        if (_combat) _combat.AsuraForm = _mode == AsuraTestMode.Form ? this : null;
    }

    private void Update()
    {
        BindHook();
        if (!Live) { StopForm(); return; }
        if (_entering)
        {
            // The six seconds and the repeats wait for the end of the entrance.
            if (_show && _show.Entering) { _wave.Tick(Time.deltaTime); return; }
            EndEntrance();
        }
        FollowBurst(); // Before the hit-stop gate: the frozen frame is the one to show.
        // Menu pause and hit-stop hold the form's clock and the repeats, like every other combat clock.
        if (Time.timeScale <= 0f || _player.IsCombatHitStopped) return;
        float delta = Time.deltaTime;
        if (_state.IsActive)
        {
            if (_state.Tick(delta)) { _combat.ReleaseAsuraLevel(0); _expired = true; }
            else ShowRemaining();
        }
        TickRepeats(delta); _wave.Tick(delta);
        if (!_show) return;
        if (_state.IsActive) _show.Sustain(_state.Remaining, _settings.duration);
        else if (_expired && _repeats.Count == 0) { _expired = false; _show.Expire(); }
    }

    // The blow belongs to the cast. Its hit-stop marks the exact frame; a whiff has none, so the clock decides.
    private void FollowBurst()
    {
        if (!_show || !_show.AwaitingFinisher || Time.timeScale <= 0f) return;
        if (!_combat.IsExecuting) { _show.CancelFinisher(); return; }
        bool struck = _player.IsCombatHitStopped && _show.FinisherAge >= _burstArea.y - .08f;
        if (struck || _show.FinisherAge >= _burstArea.y + Time.fixedDeltaTime) _show.LandFinisher();
    }

    private void EndEntrance()
    {
        if (!_entering) return;
        _entering = false;
        if (_player) _player.RemoveDamageImmunity(this);
    }

    // Never 100 while the form runs, so nothing reads the clock as a charged Asura.
    private void ShowRemaining() => _combat.HoldAsuraLevel(Mathf.Min(AsuraMomentum.Maximum - 1, Mathf.CeilToInt(_state.Fraction * AsuraMomentum.Maximum)));

    private void TickRepeats(float delta)
    {
        for (int i = 0; i < _repeats.Count; i++)
        {
            var repeat = _repeats[i];
            repeat.Wait -= delta;
            if (repeat.Wait > 0f) { _repeats[i] = repeat; continue; }
            _repeats.RemoveAt(i--);
            if (_show) _show.Punch(repeat.Strike);
            _player.RepeatStrikeDamageOnly(repeat.Strike, _settings.repeatDamage, _struck);
            RegisterKills(_struck);
        }
    }

    private void OnDirectHits(PlayerActor owner, IReadOnlyList<Actor> damaged)
    {
        if (!_state.IsActive) return;
        _state.RegisterHits(damaged.Count);
        RegisterKills(damaged);
    }

    private void RegisterKills(IReadOnlyList<Actor> actors)
    {
        for (int i = 0; i < actors.Count; i++)
            if (actors[i] && actors[i].IsDead) _state.RegisterKill(EntityId.ToULong(actors[i].GetEntityId()));
    }

    private void OnPlayerDied(Actor actor) => StopForm();

    private void StopForm()
    {
        _repeats.Clear(); _wave.Stop(); _expired = false; EndEntrance();
        if (_state != null && _state.IsActive)
        {
            _state.End();
            if (_combat) _combat.ReleaseAsuraLevel(0);
        }
        if (_show) _show.Stop();
    }

    // ---------------------------------------------------------------- IAsuraFormHook
    AsuraFormPress IAsuraFormHook.PressSpecial()
    {
        if (!Live) return AsuraFormPress.NotReady;
        if (_entering) return AsuraFormPress.Busy;
        if (_state.IsActive)
        {
            _burstSize = _state.FinisherSize;
            _combat.ReleaseAsuraLevel(AsuraMomentum.Maximum); // The ordinary cast spends the full meter.
            return AsuraFormPress.Burst;
        }
        if (_combat.IsAsuraActive) return AsuraFormPress.Busy;
        if (!_combat.IsReady) return AsuraFormPress.NotReady;
        _state.Begin(); _expired = false; ShowRemaining();
        if (_show)
        {
            _entering = true; _player.AddDamageImmunity(this);
            _show.BeginEntrance(() => _wave.Release(transform.position, _look.waveRadius, _look.wavePush));
        }
        return AsuraFormPress.Started;
    }

    void IAsuraFormHook.ResolveBurst(bool started)
    {
        if (started)
        {
            _state.End();
            if (_show) _show.BeginFinisher(_burstSize, _burstArea.y, _burstArea.x, _burstArea.z);
        }
        else if (_state.IsActive && _combat) ShowRemaining(); // Refused (e.g. mid-swing): the form simply goes on.
    }

    void IAsuraFormHook.OnDirectStrike(in GauntletStrike strike)
    {
        if (!_state.IsActive) return;
        _repeats.Add(new PendingRepeat { Strike = strike, Wait = _settings.repeatDelay });
        if (_show) _show.Prepare(strike);
    }

    void IAsuraFormHook.ShapeBurst(List<AreaHitStep> steps, int finisherIndex)
    {
        if (finisherIndex < 0 || finisherIndex >= steps.Count) return;
        var finisher = steps[finisherIndex];
        float area = _settings.AreaScale(_burstSize);
        finisher.rangeOverride *= area; finisher.sphereRadius *= area;
        finisher.boxSize = new Vector3(finisher.boxSize.x * area, finisher.boxSize.y, finisher.boxSize.z * area);
        finisher.damageMultiplier *= _settings.DamageScale(_burstSize);
        _burstArea = new Vector3(finisher.boxSize.x, finisher.delay, finisher.rangeOverride);
    }
}
