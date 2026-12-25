using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Actor : MonoBehaviour
{
    [SerializeField] private CombatAffiliation _combatAffiliation = CombatAffiliation.Enemy;
    public CombatAffiliation Affiliation => this is PlayerActor ? CombatAffiliation.Player : _combatAffiliation;
    public float health;
    public float maxHealth { get; protected set; }

    public Image healthBar;

    public event Action<Actor> HealthChanged;
    public event Action<Actor, float> DamageReceived;
    public event Action<Actor> DamageAbsorbed;
    public event Action<Actor> Died;
    public bool IsDead { get; private set; }
    public long CombatGeneration { get; private set; }
    protected virtual void OnEnable() { CombatGeneration = checked(CombatGeneration + 1); }
    private Action<float> _nextDamageReceipt;
    private Action<Action> _nextDamageNotifications;
    private Action<Action> _deathNotifications;
    private RunDamageSource _nextDamageSource;
    /// <summary>The next hit ignores <see cref="IIncomingDamageFilter"/> (the Guarda's front). Consumed by that hit.</summary>
    internal bool NextDamagePiercesFilter;
    private Vector3? _nextDamageOrigin;
    /// <summary>Where this damage came from, when the attacker said so. Valid only inside <see cref="DamageReceived"/>.</summary>
    public Vector3? PublishedDamageOrigin { get; private set; }
    private long _hpTransactionSequence;
    // Valid only inside the existing DamageReceived callback, including delayed/reentrant publication.
    public HpDamageTransaction? PublishedDamageTransaction { get; private set; }

    // A caller owns one receipt for one virtual TakeDamage call. Consume it before invoking any
    // callback so nested damage cannot overwrite or reuse the outer hit's confirmation.
    internal IDisposable CaptureNextDamage(Action<float> confirm, Action<Action> notifications = null,
        RunDamageSource source = null) => new DamageReceipt(this, confirm, notifications, source);

    private sealed class DamageReceipt : IDisposable
    {
        private Actor _actor;
        private readonly Action<float> _previous;
        private readonly Action<Action> _previousNotifications;
        private readonly RunDamageSource _previousSource;
        public DamageReceipt(Actor actor, Action<float> confirm, Action<Action> notifications, RunDamageSource source)
        {
            _actor = actor; _previous = actor._nextDamageReceipt; _previousNotifications = actor._nextDamageNotifications;
            _previousSource = actor._nextDamageSource;
            actor._nextDamageReceipt = confirm; actor._nextDamageNotifications = notifications; actor._nextDamageSource = source;
        }
        public void Dispose()
        {
            if (!_actor) return;
            _actor._nextDamageReceipt = _previous;
            _actor._nextDamageNotifications = _previousNotifications;
            _actor._nextDamageSource = _previousSource;
            _actor = null;
        }
    }
    private readonly Dictionary<UnityEngine.Object, float> _damageTakenModifiers = new Dictionary<UnityEngine.Object, float>();
    // Full damage-immunity sources, keyed by source like _damageTakenModifiers (R6.9). This is the
    // SAME immunity channel the damage-taken multiplier uses (source-keyed, applied in TakeDamage),
    // not a parallel system — but it grants TRUE immunity, which SetDamageTakenMultiplier cannot
    // express because it clamps its multiplier to a 0.1 floor (90% reduction, never 0). The dash's
    // i-frame window (DashScript) adds itself here on start and removes itself on every exit path
    // (window elapsed / cancel / death / room change / end of displacement) so no residual immunity
    // can linger (R6.8). A HashSet keeps add/remove idempotent and order-independent.
    private readonly HashSet<UnityEngine.Object> _damageImmunitySources = new HashSet<UnityEngine.Object>();

    /// <summary>
    /// True while at least one source has granted full damage immunity via
    /// <see cref="AddDamageImmunity"/> (R6.9). While true, <see cref="TakeDamage"/> ignores incoming
    /// damage entirely (not merely reduced). Exposed read-only for callers that need to observe the
    /// i-frame state without mutating it.
    /// </summary>
    public bool IsDamageImmune => _damageImmunitySources.Count > 0;

    /// <summary>
    /// Called when a hit leaves health at zero, before <see cref="Death"/>. Returning true after raising health
    /// above zero cancels the death (the artifact revive). Null by default: nothing changes for other actors.
    /// </summary>
    internal Func<Actor, bool> LethalDamageInterceptor;

    public void SetDamageTakenMultiplier(UnityEngine.Object source, float multiplier)
    {
        if (source) _damageTakenModifiers[source] = Mathf.Clamp(multiplier, 0.1f, 10f);
    }

    public void RemoveDamageTakenMultiplier(UnityEngine.Object source)
    {
        if (source) _damageTakenModifiers.Remove(source);
    }

    /// <summary>
    /// Grants full damage immunity from <paramref name="source"/> (R6.9). Multiple sources are
    /// tracked independently; immunity lasts until every source has called
    /// <see cref="RemoveDamageImmunity"/>. Idempotent per source.
    /// </summary>
    public void AddDamageImmunity(UnityEngine.Object source)
    {
        if (source) _damageImmunitySources.Add(source);
    }

    /// <summary>
    /// Removes the immunity previously granted by <paramref name="source"/> (R6.8). Once no source
    /// remains, <see cref="IsDamageImmune"/> returns to false with no residual immunity. Safe to
    /// call even if the source never added immunity.
    /// </summary>
    public void RemoveDamageImmunity(UnityEngine.Object source)
    {
        if (source) _damageImmunitySources.Remove(source);
    }

    public virtual void Awake()
    { 
        maxHealth = health;
        IsDead = false;
        if (healthBar != null)
        {
            healthBar.gameObject.SetActive(false);
        }
        if (!(this is PlayerActor) && !TryGetComponent<EnemyCombatFeedback>(out _))
            gameObject.AddComponent<EnemyCombatFeedback>();
        if (!(this is PlayerActor) && !TryGetComponent<CoinDrop>(out _))
            gameObject.AddComponent<CoinDrop>();

        // Drive the health bar by event instead of per-frame (R4.2/R4.4). The actor already fires
        // HealthChanged at every health-mutation point (TakeDamage/SetMaxHealth/Heal/
        // RestoreHealthToMax), so subscribing here keeps the bar identical without the per-frame
        // UpdateHealthBar cost that previously ran for every actor each frame.
        HealthChanged += OnHealthChangedUpdateBar;
    }

    private void OnHealthChangedUpdateBar(Actor _)
    {
        UpdateHealthBar();
    }

    protected virtual void OnDestroy()
    {
        // Unsubscribe to avoid leaking the handler across destroyed actors.
        HealthChanged -= OnHealthChangedUpdateBar;
    }

    /// <summary>The same hit as <see cref="TakeDamage"/>, telling where it came from so the answer on screen points there.</summary>
    public void TakeDamageFrom(float amount, Vector3 origin)
    {
        _nextDamageOrigin = origin;
        try { TakeDamage(amount); } finally { _nextDamageOrigin = null; }
    }

    public virtual void TakeDamage(float amount)
    {
        Vector3? origin = _nextDamageOrigin;
        _nextDamageOrigin = null;
        Action<float> confirm = _nextDamageReceipt;
        Action<Action> notifications = _nextDamageNotifications;
        RunDamageSource source = _nextDamageSource;
        _nextDamageReceipt = null;
        _nextDamageNotifications = null;
        _nextDamageSource = null;
        bool piercesFilter = NextDamagePiercesFilter;
        NextDamagePiercesFilter = false;
        if (IsDead) return;
        // Full i-frame immunity (R6.9): a damage-immune actor ignores the hit entirely — no health
        // loss, no DamageReceived, no absorber consumption. This precedes the damage-taken
        // multipliers because immunity is absolute, not a scaling. The dash arms/disarms this through
        // Add/RemoveDamageImmunity around its i-frame window.
        if (IsDamageImmune) return;
        // Directional blocks (the Guarda's front, Etapa 3): the filter may zero the HP damage of this hit.
        // Posture is a separate channel and is not affected here.
        if (amount > 0f && !piercesFilter && TryGetComponent<IIncomingDamageFilter>(out var damageFilter))
            amount = Mathf.Max(0f, damageFilter.FilterIncomingDamage(amount, source));
        foreach (var modifier in _damageTakenModifiers)
            if (modifier.Key) amount *= modifier.Value;

        // Offer incoming damage to an attached damage absorber (e.g. Shield) before it
        // reaches health. The absorber consumes what it can and returns the leftover, which
        // is the only portion that reduces health. When no absorber is present this is a
        // no-op and existing behavior is preserved.
        bool fullyAbsorbed = false;
        if (amount > 0f && TryGetComponent<IDamageAbsorber>(out var absorber))
        {
            float absorberInput = amount;
            amount = Mathf.Max(0f, absorber.Absorb(amount));
            fullyAbsorbed = WasFullyAbsorbed(absorberInput, amount);
        }

        float previousHealth = health;
        health = Mathf.Max(0f, health - amount);
        float actualDamage = previousHealth - health;
        var hpTransaction = actualDamage > 0f ? new HpDamageTransaction(++_hpTransactionSequence,
            EntityId.ToULong(GetEntityId()).ToString(), CombatGeneration, previousHealth, health, amount, source) : default;
        if (actualDamage > 0f) confirm?.Invoke(actualDamage);
        // A hit was fully absorbed when the absorber received a positive amount and left
        // nothing to reach health. This is distinct from a reduction via
        // _damageTakenModifiers (which scales amount before the absorber) and from a plain
        // zero-damage hit with no absorber, so ProtectionIndicator only reacts to real
        // absorption (R6.3, R6.8).
        UpdateHealthBar();
        Action publish = () =>
        {
            if (actualDamage > 0f)
            {
                var previousTransaction = PublishedDamageTransaction;
                var previousOrigin = PublishedDamageOrigin;
                PublishedDamageTransaction = hpTransaction;
                PublishedDamageOrigin = origin;
                try { DamageReceived?.Invoke(this, actualDamage); }
                finally { PublishedDamageTransaction = previousTransaction; PublishedDamageOrigin = previousOrigin; }
            }
            if (fullyAbsorbed) DamageAbsorbed?.Invoke(this);
            HealthChanged?.Invoke(this);
            EnemyTargetUI ui = EnemyTargetUI.Instance;
            if (ui != null) ui.NotifyHealthChanged(this);
        };
        if (notifications != null) notifications(publish); else publish();

        if (health <= 0)
        {
            // Fase 1c ("Segundo Round"): one owner may veto this death after restoring health itself.
            if (LethalDamageInterceptor != null && LethalDamageInterceptor(this) && health > 0f) return;
            var previous = _deathNotifications;
            _deathNotifications = notifications;
            try { Death(); } finally { _deathNotifications = previous; }
        }
    }

    /// <summary>
    /// Pure decision for whether an incoming hit was fully absorbed: the absorber received a
    /// positive <paramref name="absorberInput"/> and returned a non-positive
    /// <paramref name="leftover"/> (nothing reached health). Kept static and side-effect free so it
    /// can be property-tested without a scene.
    /// </summary>
    public static bool WasFullyAbsorbed(float absorberInput, float leftover)
    {
        return absorberInput > 0f && leftover <= 0f;
    }

    /// <summary>
    /// Spends health on purpose (a bargain, not a hit): never kills, ignores immunity, filters and absorbers, and raises
    /// no <see cref="DamageReceived"/>. Returns the health actually spent. Etapa 5c.
    /// </summary>
    public float PayHealth(float amount)
    {
        if (IsDead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
        float previous = health;
        health = Mathf.Max(1f, health - amount);
        if (health >= previous) { health = previous; return 0f; }
        UpdateHealthBar();
        HealthChanged?.Invoke(this);
        return previous - health;
    }

    public void SetMaxHealth(float value)
    {
        float ratio = maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 1f;
        maxHealth = Mathf.Max(1f, value);
        health = IsDead ? 0f : maxHealth * ratio;
        UpdateHealthBar();
        HealthChanged?.Invoke(this);
    }

    /// <summary>
    /// Restores a fixed amount of health, clamped so it never exceeds <see cref="maxHealth"/>.
    /// No-op when the actor is dead or when <paramref name="amount"/> is not positive.
    /// </summary>
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;
        float previousHealth = health;
        health = HealMath.Clamp(health, maxHealth, amount);
        if (health == previousHealth) return;
        UpdateHealthBar();
        HealthChanged?.Invoke(this);

        EnemyTargetUI ui = EnemyTargetUI.Instance;
        if (ui != null)
        {
            ui.NotifyHealthChanged(this);
        }
    }

    public void RestoreHealthToMax()
    {
        IsDead = false;
        health = maxHealth;
        UpdateHealthBar();
        HealthChanged?.Invoke(this);
    }

    protected void UpdateHealthBar()
    {
        if (healthBar != null)
        {
            healthBar.fillAmount = HealthBarFill(health, maxHealth);
        }
    }

    /// <summary>
    /// Pure fill computation for the health bar: <c>clamp01(health / max)</c>, with the same guard
    /// against a non-positive <paramref name="maxHealth"/> the per-instance code used. Kept static and
    /// side-effect free so it can be property-tested without a scene (Property 5), while the on-screen
    /// result stays identical to the previous inline formula.
    /// </summary>
    public static float HealthBarFill(float health, float maxHealth)
    {
        float resolvedMaxHealth = Mathf.Max(maxHealth, 0.0001f);
        return Mathf.Clamp01(health / resolvedMaxHealth);
    }

    protected virtual void Death()
    {
        if (IsDead) return;

        IsDead = true;
        if (healthBar != null)
        {
            healthBar.gameObject.SetActive(false);
        }

        if (_deathNotifications != null) _deathNotifications(() => Died?.Invoke(this));
        else Died?.Invoke(this);
        Destroy(gameObject);
    }
}
