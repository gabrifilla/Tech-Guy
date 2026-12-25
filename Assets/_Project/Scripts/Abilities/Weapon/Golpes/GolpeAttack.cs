using System.Collections.Generic;
using UnityEngine;

/// <summary>What the first Golpe of the order (size and rhythm) hands to the emission and to the contact. Neutral when it is off.</summary>
internal readonly struct GolpeWeight
{
    public readonly bool Heavy;
    public readonly float FistWidth, FistSpeed, Drag, BlastDamage, BlastRadius;
    public GolpeWeight(GolpesTuning t, bool heavy)
    {
        Heavy = heavy;
        FistWidth = t.fistWidth * (heavy ? t.heavyFistWidth : 1f); FistSpeed = heavy ? t.heavyFistSpeed : t.fistSpeed; Drag = heavy ? t.heavyDrag : 0f;
        BlastDamage = heavy ? t.heavyBlastDamage : 1f; BlastRadius = heavy ? t.heavyBlastRadius : t.blastRadius;
    }
}

/// <summary>
/// One attack and everything it left in the arena: its two child contexts, opened at the contact, and its share of hits.
/// Whoever still needs it holds it; the contexts close with the last release.
/// </summary>
internal sealed class GolpeAttack
{
    private static readonly AreaHitStep Plain = new AreaHitStep
    { reactionType = HitReactionType.None, hitStrength = HitStrength.Light, breakEffect = StanceBreakEffect.None, pushDistance = 0f, stanceDamage = 0f };

    private readonly PlayerActor _player;
    private readonly GauntletEnergyPolicy _energy;
    private readonly WeaponScript _weapon;
    private readonly GauntletImpactContext _fists, _charges;
    private readonly List<TargetedStrike> _strike = new List<TargetedStrike>(1);
    private readonly int _maxHits, _maxFistHits;
    // Third punch with Punhos Titânicos: the tornado is slower than a fist, so what this attack leaves may not spend its rays.
    private readonly ProtocolRuntime _muted;
    private int _users, _fistHits;

    public readonly GauntletActionSlot Slot;
    public readonly GolpeWeight Weight;
    /// <summary>Charges each fist leaves; 0 with the Carga Plantada off.</summary>
    public readonly int ChargesPerFist;
    /// <summary>Who no fist of this attack may hit any more.</summary>
    public readonly HashSet<Actor> FistDone = new HashSet<Actor>();
    /// <summary>Asura only: every charge of the attack, its fists included, blows as one front that leaves Dante.</summary>
    public ChargeWave Wave;
    /// <summary>Charges of this attack still in the arena. Each one keeps a hit for its owner.</summary>
    public int LiveCharges;
    /// <summary>Derived hits dealt so far.</summary>
    public int Hits { get; private set; }

    public GolpeAttack(PlayerActor player, in GauntletBlow blow, GolpesTuning tuning, in GolpeWeight weight, bool air, bool charge)
    {
        _player = player; _energy = blow.Energy; _weapon = blow.Weapon; Slot = blow.Context.Slot; Weight = weight;
        var snapshot = blow.Context.Snapshot;
        bool tornado = Slot == GauntletActionSlot.Basic && snapshot != null && snapshot.BasicFinisher && snapshot.BasicMutationId == TitanicFistsDefinition.Id;
        if (tornado) player.TryGetComponent(out _muted);
        _maxHits = tornado ? Mathf.Min(tuning.maxHits, tuning.titanicMaxHits) : tuning.maxHits; _maxFistHits = tuning.maxFistHits; ChargesPerFist = charge ? tuning.chargesPerFist : 0;
        // The result screen names the damage by card, and it only does so for producers that are not a Technique. Protocols
        // treat Persistent and Technique alike.
        if (air) _fists = blow.Contexts.BeginChild(blow.Context, GauntletImpactOrigin.Persistent, blow.Final ? GauntletGolpeCatalog.AirFistId : GauntletGolpeCatalog.AirFistEveryPunchId);
        if (charge) _charges = blow.Contexts.BeginChild(blow.Context, GauntletImpactOrigin.Persistent, GauntletGolpeCatalog.PlantedChargeId);
    }

    public bool Live => _energy.IsLive(_fists ?? _charges);
    public void Hold() => _users++;
    public void Release()
    {
        if (--_users > 0) return;
        if (_fists != null) _energy.Close(_fists);
        if (_charges != null) _energy.Close(_charges);
    }

    /// <summary>Like a neighbour, a fist never takes the hit kept for the owner of a charge.</summary>
    public bool TakeFistHit() { if (_fistHits >= _maxFistHits || Hits + LiveCharges >= _maxHits) return false; _fistHits++; Hits++; return true; }
    public bool TakeOwnerHit() { if (Hits >= _maxHits) return false; Hits++; return true; }
    /// <summary>Neighbours come last: they never take the hit kept for an owner.</summary>
    public bool TakeNeighbourHit() { if (Hits + LiveCharges >= _maxHits) return false; Hits++; return true; }

    public void StrikeWithFist(Actor target, float multiplier, Vector3 direction) => Strike(_fists, target, multiplier, direction, 700);
    public void StrikeWithCharge(Actor target, float multiplier, Vector3 direction) => Strike(_charges, target, multiplier, direction, 701);

    private void Strike(GauntletImpactContext context, Actor target, float multiplier, Vector3 direction, int impact)
    {
        _strike.Clear();
        _strike.Add(new TargetedStrike(target, multiplier, 0f, direction, target.transform.position + Vector3.up));
        // No posture and an empty scope: a derived hit never pauses the game.
        if (_muted) _muted.MutePropagation(true);
        try { using (_player.BeginImpactFeedback(0f)) _player.ApplyTargetedStrikes(_strike, Plain, _weapon, false, context, _energy, impact); }
        finally { if (_muted) _muted.MutePropagation(false); }
    }
}

/// <summary>Walls for the fists and the pushes: everything solid that is not an actor.</summary>
internal static class GolpeWalls
{
    private static RaycastHit[] _hits = new RaycastHit[32];

    /// <summary>Free metres ahead, up to <paramref name="distance"/>.</summary>
    public static float Clear(Vector3 from, Vector3 direction, float distance)
    {
        int count;
        while ((count = Physics.RaycastNonAlloc(from, direction, _hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == _hits.Length)
            _hits = new RaycastHit[_hits.Length * 2];
        for (int i = 0; i < count; i++)
            if (_hits[i].distance < distance && !_hits[i].collider.GetComponentInParent<Actor>()) distance = _hits[i].distance;
        return distance;
    }
}

/// <summary>Pushes over time, through the enemy's own locomotion.</summary>
internal sealed class GolpePushes
{
    private struct Push { public SoftGroupingService Body; public Vector3 Direction; public float Distance, Seconds, Elapsed; }
    private readonly List<Push> _pushes = new List<Push>();

    public bool Any => _pushes.Count > 0;
    public void Clear() => _pushes.Clear();

    public void Add(Actor enemy, Vector3 direction, float distance, float seconds, float onHeavy)
    {
        direction.y = 0f;
        if (!enemy || enemy.IsDead || distance <= 0f || direction.sqrMagnitude < .0001f || !enemy.TryGetComponent(out SoftGroupingService body)) return;
        if (AsuraTargetScanner.Tier(enemy) > 0) distance *= onHeavy;
        _pushes.RemoveAll(p => p.Body == body); // The latest push wins; two never add up.
        _pushes.Add(new Push { Body = body, Direction = direction.normalized, Distance = distance, Seconds = Mathf.Max(.01f, seconds) });
    }

    public void Tick(float delta)
    {
        for (int i = _pushes.Count - 1; i >= 0; i--)
        {
            var push = _pushes[i];
            if (!push.Body || !push.Body.isActiveAndEnabled) { _pushes.RemoveAt(i); continue; }
            float before = Travel(push); push.Elapsed += delta;
            float step = Travel(push) - before, clear = GolpeWalls.Clear(push.Body.transform.position + Vector3.up, push.Direction, step + .4f) - .4f;
            if (clear > 0f) push.Body.ApplyExternalDisplacement(push.Direction * Mathf.Min(step, clear));
            if (push.Elapsed >= push.Seconds || clear <= 0f) _pushes.RemoveAt(i); else _pushes[i] = push;
        }
    }

    // Fast at first, then it settles.
    private static float Travel(in Push push) { float left = 1f - Mathf.Clamp01(push.Elapsed / push.Seconds); return push.Distance * (1f - left * left); }
}
