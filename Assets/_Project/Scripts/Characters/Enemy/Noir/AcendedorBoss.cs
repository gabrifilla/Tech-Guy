using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public enum AcendedorState { Idle, Chasing, Striking, RaisingPole, Kneeling, Broken, Dead }

/// <summary>
/// O Acendedor, phase 1 (Ronda): he chains three-blow combos with a long hooked pole, chasing between the blows, and every
/// few seconds raises the pole to put out the lamp nearest to Dante. A lamp burst by Dante brings him to his knees: one
/// whose light he stands in, once the last fall is long gone, and the one he is putting out at any time and distance.
/// Sits on a borrowed body: it switches the <see cref="EnemyAI"/> off and drives agent and poses itself.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Actor), typeof(CombatReactionController))]
public sealed class AcendedorBoss : MonoBehaviour, ICombatBoss
{
    private const float FollowMidCombo = .35f, FollowLast = .4f;

    [SerializeField, Tooltip("Vazio = números padrão.")] private AcendedorSettings _settings;
    private AcendedorTuning _defaults;
    private AcendedorTuning Tuning => _settings ? _settings.Values : (_defaults ??= new AcendedorTuning());

    private INoirLight _light;
    private PlayerActor _player;
    private Actor _actor;
    private NavMeshAgent _agent;
    private Animator _animator;
    private SkillAnimationPlayer _animation;
    private CombatReactionController _reaction;
    private readonly EnemyAttackExecution _warning = new EnemyAttackExecution();

    private bool _awake, _subscribed, _fighting, _foughtBefore, _interrupted, _walking, _extraStrike;
    private int _lastCombo = -1;
    private long _execution;
    private float _lastBlowAt, _nextDouseAt, _cooldownUntil, _guardUntil, _kneelUntil;

    public string DisplayName => "O ACENDEDOR";
    public AcendedorState State { get; private set; } = AcendedorState.Idle;
    public event Action<AcendedorState> StateChanged;
    /// <summary>A warning started: the blow, its exact area and the warning's length in seconds.</summary>
    public event Action<AcendedorStrike, EnemyAttackArea, float> StrikeStarted;
    /// <summary>The blow landed, hitting Dante or not.</summary>
    public event Action<AcendedorStrike, EnemyAttackArea> StrikeLanded;
    /// <summary>The pole came down: true when the lamp went out, false when it was cut.</summary>
    public event Action<INoirLamp, bool> DouseEnded;
    /// <summary>He fell to his knees: the lamp whose burst did it.</summary>
    public event Action<INoirLamp> Floored;
    /// <summary>Lamp he is putting out, or null.</summary>
    public INoirLamp DouseTarget { get; private set; }
    /// <summary>0 to 1 while the pole is raised.</summary>
    public float DouseProgress { get; private set; }
    public bool IsKneeling => State == AcendedorState.Kneeling;
    /// <summary>1 to 0 while he is on his knees.</summary>
    public float KneelRemaining01 => IsKneeling ? Mathf.Clamp01((_kneelUntil - Time.time) / Mathf.Max(.1f, Tuning.kneelSeconds)) : 0f;
    /// <summary>
    /// This lamp is lit and bursting it now would bring him to his knees: he stands in its light and has recovered from the
    /// last fall, or he is putting it out. Cheap enough to ask every frame.
    /// </summary>
    public bool IsVulnerableLamp(INoirLamp lamp) => NoirLampQuery.IsLit(lamp) && FlashReaches(lamp) && WouldFall(lamp == DouseTarget);
    /// <summary>Chest lantern: it goes out while he is down.</summary>
    public bool LanternLit => _fighting && State != AcendedorState.Kneeling && State != AcendedorState.Broken;
    /// <summary>He put a lamp out: the next combo has one more blow.</summary>
    public bool HasExtraStrike => _extraStrike;
    public string CurrentStrikeName { get; private set; } = "";

    /// <summary>Call before activating the object.</summary>
    public void Configure(INoirLight light, PlayerActor player, AcendedorSettings settings = null)
    {
        StopFight(AcendedorState.Idle);
        _light = light; _player = player;
        if (settings) _settings = settings;
        if (!_awake) return;
        _actor.SetMaxHealth(Tuning.maximumHealth);
        if (isActiveAndEnabled) StartFight();
    }

    private void Awake()
    {
        _awake = true;
        _actor = GetComponent<Actor>(); _agent = GetComponent<NavMeshAgent>(); _animator = GetComponent<Animator>();
        _reaction = GetComponent<CombatReactionController>();
        if (TryGetComponent(out EnemyAI ai)) ai.enabled = false;
        if (!TryGetComponent(out _animation)) _animation = gameObject.AddComponent<SkillAnimationPlayer>();
        _reaction.ConfigureRank(EnemyRank.Boss);
        _actor.SetMaxHealth(Tuning.maximumHealth);
    }

    private void OnEnable()
    {
        _actor.Died += OnDied;
        if (_foughtBefore && !_actor.IsDead) _actor.RestoreHealthToMax();
        StartFight();
    }

    private void OnDisable()
    {
        _actor.Died -= OnDied;
        StopFight(_actor.IsDead ? AcendedorState.Dead : AcendedorState.Idle);
    }

    private void OnDied(Actor _) => StopFight(AcendedorState.Dead);
    private void OnPlayerDied(Actor _) => StopFight(AcendedorState.Idle);

    private void StartFight()
    {
        if (_fighting || !_player || _player.IsDead || _actor.IsDead) return;
        _fighting = _foughtBefore = true;
        _interrupted = _extraStrike = false;
        _lastCombo = -1; _kneelUntil = _cooldownUntil = _guardUntil = 0f;
        _nextDouseAt = Time.time + Tuning.douseInterval;
        _player.Died += OnPlayerDied;
        if (NoirLampQuery.Alive(_light)) { _light.Flashed += OnFlashed; _subscribed = true; }
        StartCoroutine(Fight());
    }

    private void StopFight(AcendedorState end)
    {
        if (_fighting)
        {
            _fighting = false;
            StopAllCoroutines();
            if (_player) _player.Died -= OnPlayerDied;
            if (_subscribed && _light != null) _light.Flashed -= OnFlashed;
            _subscribed = false;
            EndKneel();
            InterruptAttack();
            _reaction.EvaluateResumeEligibility(false);
            StopMoving();
            _extraStrike = false;
        }
        SetState(end);
    }

    private bool Alive => _fighting && _player && !_player.IsDead && !_actor.IsDead;
    private bool Kneeling => Time.time < _kneelUntil;
    private bool FlashReaches(INoirLamp lamp) => lamp == DouseTarget ||
        AcendedorRules.InsideLight(transform.position, lamp.Position, lamp.LightRadius, Tuning.lightMargin);
    private bool WouldFall(bool dousedLamp) => Alive && _subscribed &&
        AcendedorRules.OpensWindow(Time.time, _cooldownUntil, _guardUntil, dousedLamp, Kneeling, _reaction.IsControlLocked);
    private bool CanAct() => Alive && isActiveAndEnabled && !_interrupted && !Kneeling && !_reaction.IsControlLocked;

    private void Update()
    {
        if (!_fighting || Time.timeScale <= 0f) return;
        if (_reaction.IsControlLocked)
        {
            // The posture break takes over the window, and a flash may not follow it right away.
            if (State == AcendedorState.Kneeling) EndKneel();
            _guardUntil = Time.time + Tuning.windowGuardAfterBreak;
            _nextDouseAt = Mathf.Max(_nextDouseAt, _guardUntil); // a raised pole always means "burst this lamp"
        }
        else if (State == AcendedorState.Kneeling && !Kneeling) EndKneel();
    }

    // Keeps the sampled pose over the AnimatorController, as the other attacks do.
    private void LateUpdate() { if (_animation && _animation.IsPlaying) _animation.ReapplyPose(); }

    private IEnumerator Fight()
    {
        SetState(AcendedorState.Idle);
        for (float until = Time.time + Tuning.openingDelay; Time.time < until && CanAct();) { TurnToPlayer(); yield return null; }
        _lastBlowAt = Time.time;
        while (Alive)
        {
            if (_reaction.IsControlLocked || Kneeling)
            {
                SetState(_reaction.IsControlLocked ? AcendedorState.Broken : AcendedorState.Kneeling);
                _interrupted = false; _lastBlowAt = Time.time;
                yield return null;
                continue;
            }
            if (_interrupted)
            {
                _interrupted = false;
                SetState(AcendedorState.Idle);
                for (float until = Time.time + Tuning.interruptedPause; Time.time < until && CanAct();) yield return null;
                _lastBlowAt = Time.time;
                continue;
            }
            _reaction.EvaluateResumeEligibility(true);
            if (Time.time >= _nextDouseAt)
            {
                var lamp = NoirLampQuery.NearestToDouse(_light, _player.transform.position);
                if (lamp != null) { yield return Douse(lamp); continue; }
                _nextDouseAt = Time.time + 1f; // only one lamp left: look again soon
            }
            if (Tuning.combos.Length == 0) { yield return null; continue; }
            yield return Combo();
        }
    }

    private IEnumerator Combo()
    {
        var tuning = Tuning;
        int index = AcendedorRules.NextCombo(_lastCombo, tuning.combos.Length, UnityEngine.Random.value);
        // Close in fast, but never past the idle limit: from too far he opens with the longest thrust instead.
        SetState(AcendedorState.Chasing);
        float deadline = _lastBlowAt + tuning.maxIdleSeconds;
        while (CanAct() && Distance() > tuning.combos[index].startDistance)
        {
            if (Time.time >= deadline) { index = AcendedorRules.LongestOpener(tuning.combos); break; }
            Chase();
            yield return null;
        }
        if (!CanAct()) yield break;
        _lastCombo = index;
        long execution = ++_execution;
        _reaction.BeginOffensiveAction(execution);
        var strikes = tuning.combos[index].strikes;
        bool extra = _extraStrike; _extraStrike = false;
        int count = strikes.Length + (extra ? 1 : 0);
        for (int i = 0; i < count && CanAct(); i++)
        {
            var strike = i < strikes.Length ? strikes[i] : tuning.extraStrike;
            yield return Strike(strike);
            if (!CanAct()) break;
            _lastBlowAt = Time.time;
            bool last = i == count - 1;
            // The gap of the combo's usual last blow only counts when an extra one follows it.
            float gap = last ? tuning.comboRecovery : Mathf.Max(AcendedorStrike.MinimumGap, strike.gapAfter);
            yield return Follow(strike, gap, chase: !last);
        }
        if (CanAct()) _reaction.EndOffensiveAction(execution);
        CurrentStrikeName = "";
    }

    private IEnumerator Strike(AcendedorStrike strike)
    {
        StopMoving();
        Vector3 target = _player.transform.position;
        var area = AcendedorRules.Area(strike, transform.position, target);
        transform.rotation = Quaternion.LookRotation(area.Forward);
        CurrentStrikeName = strike.name;
        SetState(AcendedorState.Striking);
        float windup = Mathf.Max(AcendedorStrike.MinimumWindup, strike.windup);
        StrikeStarted?.Invoke(strike, area, windup);
        yield return _warning.Execute(new[] { area }, _player, windup, strike.damage, TelegraphFill.RedBase, CanAct,
            () => { _animation.Contact(strike.motion); StrikeLanded?.Invoke(strike, area); },
            t => _animation.Strike(strike.motion, t * windup, 0f, windup, windup + .4f), impactHold: 0f, attacker: transform);
    }

    /// <summary>Time after a blow: the blow is seen to its end, then he chases (mid-combo) or stays open (combo over).</summary>
    private IEnumerator Follow(AcendedorStrike strike, float seconds, bool chase)
    {
        float start = Time.time, follow = Mathf.Min(chase ? FollowMidCombo : FollowLast, seconds);
        bool released = false;
        while (Time.time - start < seconds && CanAct())
        {
            float elapsed = Time.time - start;
            if (elapsed < follow) _animation.Strike(strike.motion, elapsed, -1f, 0f, follow);
            else
            {
                if (!released) { _animation.Release(); released = true; }
                if (chase) Chase();
            }
            yield return null;
        }
        if (!released) _animation.Release();
    }

    private IEnumerator Douse(INoirLamp lamp)
    {
        StopMoving();
        _nextDouseAt = Time.time + Tuning.douseInterval;
        DouseTarget = lamp; DouseProgress = 0f;
        SetState(AcendedorState.RaisingPole);
        while (CanAct() && NoirLampQuery.MayKeepDousing(_light, lamp))
        {
            TurnTo(lamp.Position);
            DouseProgress = Mathf.Min(1f, DouseProgress + Time.deltaTime / Mathf.Max(.1f, Tuning.douseSeconds));
            _animation.Strike(SkillMotion.Slam, Mathf.Min(.8f, DouseProgress * 3f), 0f, 1f, 1.5f);
            lamp.SetDouseProgress(DouseProgress);
            if (DouseProgress >= 1f)
            {
                _extraStrike = true;
                EndDouse(true);
                break;
            }
            yield return null;
        }
        EndDouse(false);
        _animation.Release();
        _lastBlowAt = Time.time;
    }

    private void EndDouse(bool success)
    {
        if (DouseTarget == null) return;
        var lamp = DouseTarget;
        DouseTarget = null; DouseProgress = 0f;
        if (!success && NoirLampQuery.IsLit(lamp)) lamp.SetDouseProgress(0f);
        DouseEnded?.Invoke(lamp, success);
    }

    // The light of the lamp decides, not the radius of the flash, which here is only for the eyes. Far from it nothing happens to him.
    private void OnFlashed(NoirFlash flash)
    {
        if (!Alive || Kneeling || !NoirLampQuery.Alive(flash.Lamp) || !FlashReaches(flash.Lamp)) return;
        // Decided before the interruption below forgets which lamp he was putting out.
        bool window = WouldFall(flash.Lamp == DouseTarget);
        InterruptAttack();
        if (!window) return;
        _kneelUntil = Time.time + Tuning.kneelSeconds;
        _cooldownUntil = _kneelUntil + Tuning.kneelCooldown;
        _nextDouseAt = Mathf.Max(_nextDouseAt, _kneelUntil + Tuning.douseDelayAfterKneel);
        _actor.SetDamageTakenMultiplier(this, Tuning.kneelDamageTaken);
        _reaction.SetStanceDamageTakenMultiplier(this, Tuning.kneelStanceTaken);
        StopMoving();
        SetState(AcendedorState.Kneeling);
        Floored?.Invoke(flash.Lamp);
    }

    private void EndKneel()
    {
        _kneelUntil = 0f;
        _actor.RemoveDamageTakenMultiplier(this);
        _reaction.RemoveStanceDamageTakenMultiplier(this);
        if (State == AcendedorState.Kneeling) SetState(_reaction.IsControlLocked ? AcendedorState.Broken : AcendedorState.Idle);
    }

    /// <summary>Cuts the current blow or raised pole and clears its warning. Called by posture breaks, stuns and flashes.</summary>
    public void InterruptAttack()
    {
        _interrupted = true;
        _warning.Cancel();
        EndDouse(false);
        CurrentStrikeName = "";
        if (_reaction) _reaction.CancelOffensiveActionExternally();
        if (_animation) _animation.Release();
    }

    private float Distance() => NoirEnemyRules.FlatDistance(transform.position, _player.transform.position);
    private bool AgentReady => _agent && _agent.enabled && _agent.isOnNavMesh;

    private void Chase()
    {
        TurnToPlayer();
        if (!AgentReady) return;
        if (Distance() <= Tuning.closestDistance) { StopMoving(); return; }
        // Set every time: the variant writes the body's own speed when it starts.
        _agent.updateRotation = false;
        _agent.speed = Tuning.chaseSpeed; _agent.acceleration = Tuning.chaseAcceleration;
        Vector3 goal = _player.transform.position;
        if (!_agent.hasPath || (_agent.destination - goal).sqrMagnitude > .09f) _agent.SetDestination(goal);
        Walk(true);
    }

    private void StopMoving()
    {
        if (AgentReady) { _agent.ResetPath(); _agent.velocity = Vector3.zero; }
        Walk(false);
    }

    private void Walk(bool walking)
    {
        if (_walking == walking) return;
        _walking = walking;
        int state = Animator.StringToHash(walking ? "Walk" : "Idle");
        if (_animator && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController && _animator.HasState(0, state))
            _animator.CrossFadeInFixedTime(state, .08f, 0);
    }

    private void TurnToPlayer() => TurnTo(_player.transform.position);
    private void TurnTo(Vector3 point)
    {
        Vector3 direction = point - transform.position; direction.y = 0f;
        if (direction.sqrMagnitude > .01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                Tuning.turnDegreesPerSecond * Time.deltaTime);
    }

    private void SetState(AcendedorState state)
    {
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(state);
    }
}
