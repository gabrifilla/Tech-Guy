using System.Collections.Generic;
using UnityEngine;

/// <summary>Front that leaves the place of the Asura and sets off each charge as it gets there.</summary>
internal sealed class ChargeWave
{
    private readonly Vector3 _origin;
    private const float Settle = .45f; // The longest push is over by then.
    private int _frame = -1;
    public float Age { get; private set; }
    /// <summary>Distance of the first blast. Follows the push and stands still from the middle of the fuse on.</summary>
    public float Nearest { get; private set; } = float.PositiveInfinity;
    public ChargeWave(Vector3 origin) => _origin = origin;
    public float Distance(Vector3 feet) { feet -= _origin; feet.y = 0f; return feet.magnitude; }
    /// <summary>Called for every charge: the first call of a frame moves the clock.</summary>
    public void Measure(Vector3 feet, float delta, int frame)
    {
        if (_frame != frame) { _frame = frame; Age += delta; if (Age < Settle) Nearest = float.PositiveInfinity; }
        if (Age < Settle) Nearest = Mathf.Min(Nearest, Distance(feet));
    }
}

/// <summary>
/// Carga Plantada: one charge per enemy, with a fuse that never restarts. A blast sets off the charges it reaches, and it
/// neither plants nor throws anything, so every chain ends.
/// </summary>
internal sealed class PlantedCharges
{
    private const float Chest = 1.1f, WaveLocked = .25f;
    private sealed class Charge
    {
        public int Id, Count; public Actor Owner; public GolpeAttack Attack; public Vector3 Feet; public float Fuse, Left, Age; public bool Gone;
        /// <summary>Who already took a neighbour's blast in the chain that set this one off; null while its own fuse runs.</summary>
        public HashSet<Actor> Chain;
        public Vector3 Point => Feet + Vector3.up * Chest;
        public ChargeState State => new ChargeState(Id, Owner, Point, Count, Mathf.Clamp01(1f - Left / Fuse), Mathf.Max(0f, Left));
    }

    private readonly List<Charge> _charges = new List<Charge>();
    private readonly List<Actor> _near = new List<Actor>();
    private readonly AsuraTargetScanner _scanner = new AsuraTargetScanner();
    private readonly GolpeSignals _signals;
    private int _nextId;

    public PlantedCharges(GolpeSignals signals)
    {
        _signals = signals;
        signals.ReadCharge = (int id, out ChargeState state) =>
        { foreach (var charge in _charges) if (charge.Id == id && !charge.Gone) { state = charge.State; return true; } state = default; return false; };
    }

    public int Count => _charges.Count;

    public void Plant(GolpeAttack attack, Actor enemy, int amount, GolpesTuning tuning)
    {
        if (amount <= 0 || !enemy || !attack.Live) return;
        var charge = _charges.Find(c => !c.Gone && ReferenceEquals(c.Owner, enemy));
        if (charge == null)
        {
            charge = new Charge { Id = ++_nextId, Owner = enemy, Attack = attack, Feet = enemy.transform.position, Fuse = tuning.fuse, Left = tuning.fuse };
            attack.Hold(); attack.LiveCharges++; _charges.Add(charge);
        }
        charge.Count = Mathf.Min(tuning.maxCharges, charge.Count + amount);
        _signals.Raise(charge.State);
    }

    public void Tick(float delta, GolpesTuning tuning)
    {
        int count = _charges.Count;
        for (int i = 0; i < count; i++)
        {
            var charge = _charges[i];
            if (charge.Gone) continue;
            if (!charge.Attack.Live) { Remove(charge); _signals.RaiseCancelled(charge.Id); continue; }
            if (charge.Owner && !charge.Owner.IsDead) charge.Feet = charge.Owner.transform.position;
            charge.Left -= delta; charge.Age += delta;
        }
        RunWaves(count, delta, tuning);
        // A blast never sets a fuse to zero in this same tick: neighbours wait for the next ones.
        for (int i = 0; i < count; i++) if (!_charges[i].Gone && _charges[i].Left <= 0f) Explode(_charges[i], tuning);
        Sweep();
    }

    // The push of the Asura moves everybody after the planting, so the front is measured from where they are now. A chain
    // never touches these fuses, or the wave would collapse into one blast.
    private void RunWaves(int count, float delta, GolpesTuning tuning)
    {
        for (int i = 0; i < count; i++) if (!_charges[i].Gone) _charges[i].Attack.Wave?.Measure(_charges[i].Feet, delta, Time.frameCount);
        for (int i = 0; i < count; i++)
        {
            var charge = _charges[i]; var wave = charge.Attack.Wave;
            if (charge.Gone || wave == null) continue;
            if (charge.Left <= WaveLocked && charge.Age > WaveLocked) continue; // Already blinking: it only counts down.
            charge.Left = Mathf.Max(WaveLocked - charge.Age, tuning.fuse - wave.Age + tuning.asuraFusePerMetre * (wave.Distance(charge.Feet) - wave.Nearest));
            charge.Fuse = Mathf.Max(.01f, charge.Age + charge.Left);
        }
    }

    /// <summary>
    /// Detonator of the Esquiva Explosiva: the ring counts as one blast, so whoever it reached goes off after the chain
    /// interval. The charges of the Asura keep their wave.
    /// </summary>
    public void Detonate(List<Actor> reached, GolpesTuning tuning)
    {
        HashSet<Actor> chain = null;
        foreach (var charge in _charges)
        {
            if (charge.Gone || charge.Chain != null || charge.Attack.Wave != null || !reached.Contains(charge.Owner)) continue;
            charge.Chain = chain ??= new HashSet<Actor>();
            charge.Left = Mathf.Min(charge.Left, Mathf.Max(.0001f, tuning.chainDelay));
        }
    }

    public void Clear()
    {
        for (int i = 0; i < _charges.Count; i++) if (!_charges[i].Gone) { Remove(_charges[i]); _signals.RaiseCancelled(_charges[i].Id); }
    }

    public void Sweep() => _charges.RemoveAll(c => c.Gone);

    private void Explode(Charge charge, GolpesTuning tuning)
    {
        var attack = charge.Attack; bool chained = charge.Chain != null; var chain = charge.Chain ?? new HashSet<Actor>();
        float radius = attack.Weight.BlastRadius, damage = tuning.chargeDamage * charge.Count * attack.Weight.BlastDamage;
        attack.Hold(); Remove(charge);
        try
        {
            _scanner.Find(charge.Feet, radius, Chest, _near);
            foreach (var other in _charges)
            {
                if (other.Gone || other.Chain != null || !Reaches(charge, other, radius)) continue;
                other.Chain = chain;
                if (other.Attack.Wave == null) other.Left = Mathf.Max(.0001f, tuning.chainDelay); // Even a fuse about to end waits its turn: the chain reads as a row.
            }
            if (AsuraTargetScanner.IsTarget(charge.Owner) && attack.TakeOwnerHit()) attack.StrikeWithCharge(charge.Owner, damage, Vector3.forward);
            foreach (var enemy in _near)
            {
                if (!AsuraTargetScanner.IsTarget(enemy) || ReferenceEquals(enemy, charge.Owner) || chain.Contains(enemy)) continue;
                if (!attack.Live || !attack.TakeNeighbourHit()) break;
                chain.Add(enemy);
                Vector3 away = enemy.transform.position - charge.Feet; away.y = 0f;
                attack.StrikeWithCharge(enemy, damage * tuning.aroundShare, away.sqrMagnitude > .0001f ? away.normalized : Vector3.forward);
            }
        }
        finally { attack.Release(); }
        _signals.Raise(new ChargeBlast(charge.Id, charge.Owner, charge.Point, charge.Count, radius, chained));
    }

    private bool Reaches(Charge from, Charge to, float radius)
    {
        Vector3 flat = to.Feet - from.Feet; flat.y = 0f;
        return flat.sqrMagnitude <= radius * radius && _scanner.HasLine(from.Point, to.Point);
    }

    private static void Remove(Charge charge) { charge.Gone = true; charge.Attack.LiveCharges--; charge.Attack.Release(); }
}
