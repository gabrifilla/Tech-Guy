using System;
using UnityEngine;
using UnityEngine.AI;

public enum NoirLampHelperState { Fighting, Walking, Dousing }

/// <summary>
/// The Acendedor's helper, beside a Grunt: walks to a lit lamp and puts it out. Any hit cuts it and clears the progress; then
/// it fights as a plain Grunt for a while. It moves through <see cref="EnemyAI"/>'s commanded mode, so it never attacks meanwhile.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Actor), typeof(EnemyAI))]
public sealed class NoirLampHelper : MonoBehaviour
{
    [SerializeField, Tooltip("Vazio = números padrão.")] private NoirEnemySettings _settings;
    private readonly NoirLampHelperTuning _defaults = new NoirLampHelperTuning();
    private NoirLampHelperTuning Tuning => _settings ? _settings.Helper : _defaults;
    private INoirLight _light;
    private Actor _owner;
    private EnemyAI _ai;
    private EnemyCombatActions _actions;
    private CombatReactionController _reaction;
    private SkillAnimationPlayer _animation;
    private INoirLamp _lamp;
    private float _nextTryAt, _giveUpAt, _progress;
    private bool _posing;

    public NoirLampHelperState State { get; private set; }
    public event Action<NoirLampHelperState> StateChanged;
    /// <summary>Lamp it walks to or is putting out; null while fighting.</summary>
    public INoirLamp TargetLamp => _lamp;
    /// <summary>0 to 1 while putting a lamp out.</summary>
    public float Progress => _progress;

    /// <summary>Call before activating the enemy.</summary>
    public void Configure(INoirLight light, PlayerActor player) => Configure(light, player, null);

    public void Configure(INoirLight light, PlayerActor player, NoirEnemySettings settings)
    {
        if (State != NoirLampHelperState.Fighting) Stop(0f);
        _light = light;
        if (settings) _settings = settings;
        if (player && TryGetComponent(out EnemyAI ai) && !ai.player) ai.player = player.transform;
        _nextTryAt = Time.time + Tuning.FirstTrySeconds;
    }

    private void OnEnable()
    {
        TryGetComponent(out _owner);
        TryGetComponent(out _ai);
        _owner.DamageReceived += OnDamaged;
        _owner.DamageAbsorbed += OnAbsorbed;
        _nextTryAt = Time.time + Tuning.FirstTrySeconds;
    }

    private void OnDisable()
    {
        _owner.DamageReceived -= OnDamaged;
        _owner.DamageAbsorbed -= OnAbsorbed;
        Stop(0f);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || _owner.IsDead) return;
        if (!_reaction) TryGetComponent(out _reaction);
        if (!_actions) TryGetComponent(out _actions);
        if (State == NoirLampHelperState.Fighting)
        {
            if (Time.time >= _nextTryAt && RuleOn && !Held && !(_actions && _actions.HasAttackPresentation)) TryStart();
            return;
        }
        if (Held) { Stop(Tuning.FightAfterInterruptSeconds); return; }
        if (!RuleOn || !NoirLampQuery.MayKeepDousing(_light, _lamp)) { Stop(1f); return; }
        if (State == NoirLampHelperState.Walking)
        {
            if (NoirEnemyRules.FlatDistance(transform.position, _lamp.Position) <= Tuning.StandDistance + .6f) SetState(NoirLampHelperState.Dousing);
            else if (Time.time >= _giveUpAt) Stop(Tuning.FightAfterInterruptSeconds);
            return;
        }
        _progress = Mathf.Min(1f, _progress + Time.deltaTime / Mathf.Max(.1f, Tuning.DouseSeconds));
        _lamp.SetDouseProgress(_progress);
        if (_progress >= 1f) Stop(Tuning.FightAfterDouseSeconds);
    }

    private void LateUpdate()
    {
        if (State != NoirLampHelperState.Dousing || Time.timeScale <= 0f || !NoirLampQuery.Alive(_lamp)) return;
        // EnemyAI turns a commanded enemy to the player; here it works on the lamp, arms up, until the end.
        Vector3 toLamp = _lamp.Position - transform.position; toLamp.y = 0f;
        if (toLamp.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(toLamp);
        if (!_animation && !TryGetComponent(out _animation)) return;
        _animation.Strike(SkillMotion.Slam, Mathf.Lerp(.35f, .8f, _progress), 0f, 1f, 1.5f);
        _posing = true;
    }

    private bool RuleOn => NoirLampQuery.Alive(_light) && _light.RuleActive;
    private bool Held => (_reaction && _reaction.IsControlLocked) || ProtocolElementQuery.IsFrozen(_owner);

    private void TryStart()
    {
        var lamp = NoirLampQuery.NearestToDouse(_light, transform.position);
        Vector3 away = lamp == null ? Vector3.zero : transform.position - lamp.Position; away.y = 0f;
        away = away.sqrMagnitude > .01f ? away.normalized : -transform.forward;
        if (lamp == null || !NavMesh.SamplePosition(lamp.Position + away * Tuning.StandDistance, out NavMeshHit hit, 1f, NavMesh.AllAreas))
        { _nextTryAt = Time.time + 1f; return; }
        _lamp = lamp; _progress = 0f;
        _giveUpAt = Time.time + Tuning.WalkTimeoutSeconds;
        _ai.SetCommanded(true);
        _ai.SetCommandedPost(hit.position);
        SetState(NoirLampHelperState.Walking);
    }

    private void OnDamaged(Actor _, float amount) => OnHit();
    private void OnAbsorbed(Actor _) => OnHit();
    private void OnHit() { if (State != NoirLampHelperState.Fighting) Stop(Tuning.FightAfterInterruptSeconds); }

    private void Stop(float retryIn)
    {
        if (State == NoirLampHelperState.Fighting) return;
        // A finished lamp is no longer lit and ignores this.
        if (NoirLampQuery.IsLit(_lamp)) _lamp.SetDouseProgress(0f);
        _lamp = null; _progress = 0f;
        if (_posing && _animation) _animation.Release();
        _posing = false;
        if (_ai) _ai.SetCommanded(false);
        _nextTryAt = Time.time + retryIn;
        SetState(NoirLampHelperState.Fighting);
    }

    private void SetState(NoirLampHelperState state)
    {
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(state);
    }
}
