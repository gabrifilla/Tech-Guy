using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One salvo: who is locked, who is the principal and how many fists each one takes. Knows nothing about damage or
/// art. Phases are crossed in order inside <see cref="Advance"/>, so a slow frame can never skip the punch.
/// </summary>
internal sealed class AsuraVolley
{
    internal readonly struct Share
    {
        public readonly Actor Target; public readonly int Fists;
        public Share(Actor target, int fists) { Target = target; Fists = fists; }
    }
    private sealed class Lock { public Actor Target; public long Generation; public int Scale, Tier; public AsuraHold Hold; }

    private readonly BreakerGauntletCombat _owner;
    private readonly AsuraVolleySettings _settings;
    private readonly AsuraTargetScanner _scanner;
    private readonly AsuraVolleySignals _signals;
    private readonly List<Lock> _locks = new List<Lock>();
    private readonly List<Actor> _found = new List<Actor>();
    private float _nextLockAt;
    private int _lockedCount;
    private bool _frozen;

    public int Salvo { get; }
    public float LockStart { get; }
    public float LockEnd { get; }
    public float Impact { get; }
    public float Duration { get; }
    public bool Punched { get; private set; }
    public bool Aiming => !_frozen;
    public Actor Principal { get; private set; }
    /// <summary>Last ground position of the principal, kept after it dies.</summary>
    public Vector3 PrincipalPoint { get; private set; }
    public int LockCount => _locks.Count;

    public AsuraVolley(BreakerGauntletCombat owner, AsuraVolleySettings settings, AsuraTargetScanner scanner, AsuraVolleySignals signals, int salvo)
    {
        _owner = owner; _settings = settings; _scanner = scanner; _signals = signals; Salvo = salvo;
        bool opening = salvo == 0;
        LockStart = opening ? settings.lockStart : 0f; LockEnd = opening ? settings.lockEnd : settings.salvoLockEnd;
        Impact = opening ? settings.impact : settings.salvoImpact; Duration = opening ? settings.duration : settings.salvoDuration;
        _nextLockAt = LockStart;
        PrincipalPoint = owner.transform.position + owner.transform.forward * 2f;
    }

    /// <summary>Moves the salvo to <paramref name="elapsed"/>. True exactly once, when the punch is due.</summary>
    public bool Advance(float elapsed, Vector3 pointer)
    {
        if (Punched) return false;
        if (!_frozen && elapsed >= LockStart)
        {
            LoseTheFallen();
            LockDue(Mathf.Min(elapsed, LockEnd), pointer);
            ChoosePrincipal(pointer);
            if (elapsed >= LockEnd) { _frozen = true; _lockedCount = _locks.Count; }
        }
        else if (_frozen) ReplaceFallenPrincipal();
        if (IsAlive(Principal)) PrincipalPoint = Principal.transform.position;
        if (elapsed < Impact) return false;
        Punched = true;
        ReleaseHolds();
        return true;
    }

    /// <summary>One fist per living target; every spare one, including those of the dead, goes to the principal.</summary>
    public void Distribute(List<Share> shares)
    {
        shares.Clear();
        ReplaceFallenPrincipal();
        int fists = TotalFists(_lockedCount, _settings.minFists, _settings.maxFists), alive = 0;
        foreach (var entry in _locks) if (Lives(entry)) alive++;
        if (alive == 0) return;
        shares.Add(new Share(Principal, 1 + Mathf.Max(0, fists - alive)));
        foreach (var entry in _locks)
            if (Lives(entry) && entry.Target != Principal) shares.Add(new Share(entry.Target, 1));
    }

    public static int TotalFists(int locked, int minimum, int maximum) => Mathf.Min(maximum, Mathf.Max(minimum, locked));

    /// <summary>Living locked targets, principal first (for the Bis).</summary>
    public void CopyLiving(List<Actor> targets, int maximum)
    {
        targets.Clear();
        // The frozen order already starts with the principal.
        foreach (var entry in _locks)
        {
            if (targets.Count >= maximum) return;
            if (Lives(entry)) targets.Add(entry.Target);
        }
    }

    /// <summary>Point of the principal of the punch, wherever it died if it did. Never hops to another enemy.</summary>
    public System.Func<Vector3> FollowPrincipal()
    {
        Actor target = Principal; long generation = target ? target.CombatGeneration : 0; Vector3 last = PrincipalPoint;
        return () =>
        {
            if (AsuraTargetScanner.IsTarget(target) && target.CombatGeneration == generation) last = target.transform.position;
            return last;
        };
    }

    public void ReleaseHolds()
    {
        foreach (var entry in _locks) if (entry.Hold) { entry.Hold.Release(_owner); entry.Hold = null; }
    }

    private static bool Lives(Lock entry) => AsuraTargetScanner.IsTarget(entry.Target) && entry.Target.CombatGeneration == entry.Generation;
    private bool IsAlive(Actor target)
    {
        foreach (var entry in _locks) if (ReferenceEquals(entry.Target, target)) return Lives(entry);
        return false;
    }

    private void LoseTheFallen()
    {
        for (int i = _locks.Count - 1; i >= 0; i--)
        {
            var entry = _locks[i];
            if (Lives(entry)) continue;
            if (entry.Hold) entry.Hold.Release(_owner);
            _locks.RemoveAt(i);
            _signals.RaiseReleased(entry.Scale, entry.Target);
        }
    }

    private void LockDue(float now, Vector3 pointer)
    {
        if (_locks.Count >= _settings.maxFists) return;
        _scanner.Find(_owner.transform.position, _settings.range, _settings.chestHeight, _found);
        foreach (var entry in _locks) _found.Remove(entry.Target);
        if (_found.Count == 0) { _nextLockAt = Mathf.Max(_nextLockAt, now); return; }
        _found.Sort((a, b) => Compare(AsuraTargetScanner.Tier(a), a, AsuraTargetScanner.Tier(b), b, pointer));
        // Spreads what is left over the time that is left; the end of the phase takes everyone.
        for (int i = 0; i < _found.Count && _locks.Count < _settings.maxFists && (now >= LockEnd || now >= _nextLockAt); i++)
        {
            float at = Mathf.Clamp(_nextLockAt, LockStart, now);
            Add(_found[i], at);
            _nextLockAt = at + Mathf.Max(0f, LockEnd - at) / (_found.Count - i);
        }
    }

    private void Add(Actor target, float at)
    {
        int scale = 0;
        while (_locks.Exists(entry => entry.Scale == scale)) scale++;
        int tier = AsuraTargetScanner.Tier(target);
        var added = new Lock { Target = target, Generation = target.CombatGeneration, Scale = scale, Tier = tier };
        if (tier == 0) added.Hold = AsuraHold.Take(target, _owner, Mathf.Min(_settings.maxHold, Impact - at));
        _locks.Add(added);
        _signals.Raise(new AsuraLock(Salvo, scale, target, at, added.Hold));
    }

    private void ChoosePrincipal(Vector3 pointer)
    {
        Lock best = null;
        foreach (var entry in _locks)
            if (Lives(entry) && (best == null || Compare(entry.Tier, entry.Target, best.Tier, best.Target, pointer) < 0)) best = entry;
        SetPrincipal(best?.Target);
        // The order decided by the mouse is frozen with the list: it also decides who inherits the spare fists.
        _locks.Sort((a, b) => Compare(a.Tier, a.Target, b.Tier, b.Target, pointer));
    }

    private void ReplaceFallenPrincipal()
    {
        if (IsAlive(Principal)) return;
        foreach (var entry in _locks) if (Lives(entry)) { SetPrincipal(entry.Target); return; }
        SetPrincipal(null);
    }

    private void SetPrincipal(Actor target)
    {
        if (ReferenceEquals(Principal, target)) return;
        Principal = target;
        if (target) PrincipalPoint = target.transform.position;
        _signals.RaisePrincipal(target);
    }

    private static int Compare(int tierA, Actor a, int tierB, Actor b, Vector3 pointer)
    {
        if (tierA != tierB) return tierB.CompareTo(tierA);
        return Gap(a, pointer).CompareTo(Gap(b, pointer));
    }
    private static float Gap(Actor actor, Vector3 pointer)
    {
        if (!actor) return float.MaxValue;
        Vector3 flat = actor.transform.position - pointer; flat.y = 0f;
        return flat.sqrMagnitude;
    }
}
