using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One salvo opening: when each phase happens, in seconds of <see cref="BreakerGauntletCombat.AsuraElapsed"/>.</summary>
public readonly struct AsuraOpening
{
    /// <summary>0 for the plain Asura; 0, 1 and 2 for the three salvos of the Cadenciado.</summary>
    public readonly int Salvo;
    public readonly bool Cadenced;
    public readonly float LockStart, LockEnd, Impact, Duration, Range;
    public AsuraOpening(int salvo, bool cadenced, float lockStart, float lockEnd, float impact, float duration, float range)
    { Salvo = salvo; Cadenced = cadenced; LockStart = lockStart; LockEnd = lockEnd; Impact = impact; Duration = duration; Range = range; }
}

/// <summary>A scale found its enemy. <see cref="Scale"/> is reused when the enemy dies and the scale moves to another.</summary>
public readonly struct AsuraLock
{
    public readonly int Salvo, Scale;
    public readonly Actor Target;
    /// <summary>When it locked, in seconds of <see cref="BreakerGauntletCombat.AsuraElapsed"/>.</summary>
    public readonly float At;
    /// <summary>Common enemies are held in place until the punch.</summary>
    public readonly bool Held;
    public AsuraLock(int salvo, int scale, Actor target, float at, bool held)
    { Salvo = salvo; Scale = scale; Target = target; At = at; Held = held; }
}

/// <summary>Everything one enemy receives in the punch.</summary>
public readonly struct AsuraFists
{
    public readonly Actor Target;
    /// <summary>Chest of the target when the punch landed; valid even if it dies from it.</summary>
    public readonly Vector3 Point;
    /// <summary>Flat direction from Dante to the target.</summary>
    public readonly Vector3 Direction;
    public readonly int Fists;
    public readonly bool Principal;
    public AsuraFists(Actor target, Vector3 point, Vector3 direction, int fists, bool principal)
    { Target = target; Point = point; Direction = direction; Fists = fists; Principal = principal; }
}

public readonly struct AsuraPunch
{
    public readonly int Salvo;
    /// <summary>0 for the punch itself; 1, 2, 3 for the repetitions of the Bis.</summary>
    public readonly int Echo;
    /// <summary>Principal first. Empty when Dante punches the air. Reused after the event: copy it to keep it.</summary>
    public readonly IReadOnlyList<AsuraFists> Fists;
    public AsuraPunch(int salvo, int echo, IReadOnlyList<AsuraFists> fists) { Salvo = salvo; Echo = echo; Fists = fists; }
}

public readonly struct AsuraColossal
{
    /// <summary>Ground point it will land on; follows the principal until it lands.</summary>
    public readonly Func<Vector3> Point;
    public readonly float Seconds, Radius;
    public AsuraColossal(Func<Vector3> point, float seconds, float radius) { Point = point; Seconds = seconds; Radius = radius; }
}

/// <summary>
/// The whole contract between the Asura rule and its art. Listeners only draw: an exception in one of them is logged
/// and never stops the punch. The clock to animate with is <see cref="BreakerGauntletCombat.AsuraElapsed"/>, which
/// stands still in pause and hitstop.
/// </summary>
public sealed class AsuraVolleySignals
{
    public event Action<AsuraOpening> Opened;
    public event Action<AsuraLock> Locked;
    /// <summary>The scale lost its enemy (died or vanished) and is free for another.</summary>
    public event Action<int, Actor> Released;
    /// <summary>The enemy that takes the spare fists; null when nobody is left.</summary>
    public event Action<Actor> PrincipalChanged;
    public event Action<AsuraPunch> Punched;
    /// <summary>Timing Perfeito: ground point and radius.</summary>
    public event Action<Vector3, float> RhythmWave;
    public event Action<AsuraColossal> ColossalStarted;
    public event Action<Vector3, float> ColossalLanded;
    /// <summary>Cadenciado: the salvo ended and waits this many seconds for the next press.</summary>
    public event Action<float> Waiting;
    /// <summary>The Asura is over; true when it was cut before its natural end.</summary>
    public event Action<bool> Ended;

    internal void Raise(in AsuraOpening value) => Send(Opened, value);
    internal void Raise(in AsuraLock value) => Send(Locked, value);
    internal void Raise(in AsuraPunch value) => Send(Punched, value);
    internal void Raise(in AsuraColossal value) => Send(ColossalStarted, value);
    internal void RaiseReleased(int scale, Actor target) => Send(Released, scale, target);
    internal void RaisePrincipal(Actor target) => Send(PrincipalChanged, target);
    internal void RaiseRhythm(Vector3 point, float radius) => Send(RhythmWave, point, radius);
    internal void RaiseColossalLanded(Vector3 point, float radius) => Send(ColossalLanded, point, radius);
    internal void RaiseWaiting(float seconds) => Send(Waiting, seconds);
    internal void RaiseEnded(bool cancelled) => Send(Ended, cancelled);

    private static void Send<T>(Action<T> handlers, T value)
    {
        if (handlers == null) return;
        foreach (Action<T> handler in handlers.GetInvocationList())
            try { handler(value); } catch (Exception exception) { Debug.LogException(exception); }
    }
    private static void Send<T, U>(Action<T, U> handlers, T first, U second)
    {
        if (handlers == null) return;
        foreach (Action<T, U> handler in handlers.GetInvocationList())
            try { handler(first, second); } catch (Exception exception) { Debug.LogException(exception); }
    }
}
