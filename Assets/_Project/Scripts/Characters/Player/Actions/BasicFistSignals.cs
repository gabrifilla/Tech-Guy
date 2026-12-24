using System;

public readonly struct BasicFistThrow
{
    /// <summary>0 jab, 1 cruzado, 2 uppercut.</summary>
    public readonly int Index;
    public readonly bool Final;
    /// <summary>Hand that strikes: -1 left, 1 right (the Ico).</summary>
    public readonly int Side;
    /// <summary>From the throw to the contact.</summary>
    public readonly float Seconds;
    public readonly GauntletStrikeArea Area;
    public BasicFistThrow(int index, bool final, int side, float seconds, GauntletStrikeArea area)
    { Index = index; Final = final; Side = side; Seconds = seconds; Area = area; }
}

public readonly struct BasicFistHit
{
    public readonly int Index;
    public readonly bool Final;
    public readonly int Side, EnemiesHit;
    public readonly GauntletStrikeArea Area;
    public bool Hit => EnemiesHit > 0;
    public BasicFistHit(int index, bool final, int side, GauntletStrikeArea area, int enemiesHit)
    { Index = index; Final = final; Side = side; Area = area; EnemiesHit = enemiesHit; }
}

/// <summary>Contract between the basic punches of the Manopla and their art. Listeners only draw.</summary>
public sealed class BasicFistSignals
{
    private readonly Func<float> _progress;
    internal BasicFistSignals(Func<float> progress) => _progress = progress;

    public event Action<BasicFistThrow> Thrown;
    /// <summary>On the frame of the damage, already resolved.</summary>
    public event Action<BasicFistHit> Landed;
    /// <summary>The punch in the air will not land: dash, movement, skill, death or weapon swap.</summary>
    public event Action Cancelled;

    public bool Flying { get; private set; }
    /// <summary>0 at the throw, 1 at the contact.</summary>
    public float Progress => Flying ? _progress() : 0f;

    internal void Raise(in BasicFistThrow value) { Flying = true; SignalSender.Send(Thrown, value); }
    internal void Raise(in BasicFistHit value) { Flying = false; SignalSender.Send(Landed, value); }
    internal void RaiseCancelled()
    {
        if (!Flying) return;
        Flying = false;
        if (Cancelled == null) return;
        foreach (Action handler in Cancelled.GetInvocationList())
            try { handler(); } catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
    }
}
