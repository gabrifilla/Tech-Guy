#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>Which Golpes are on.</summary>
public readonly struct GolpesOn
{
    public readonly bool Weight, Air, Charge;
    /// <summary>Reinforced Soco de Ar, as a modifier found in the run would be: basic punches 1 and 2 throw too.</summary>
    public readonly bool AirEveryPunch;
    /// <summary>Size of the drawn fist. The area never changes.</summary>
    public readonly float FistScale;
    public bool Any => Weight || Air || Charge;
    public GolpesOn(bool weight, bool air, bool charge, float fistScale, bool airEveryPunch = false)
    { Weight = weight; Air = air; Charge = charge; FistScale = fistScale; AirEveryPunch = air && airEveryPunch; }
}

public readonly struct AirFistBorn
{
    public readonly int Id;
    public readonly GauntletActionSlot Slot;
    public readonly Vector3 Position, Direction;
    public readonly float Width, Speed, Range;
    public readonly bool Heavy;
    public AirFistBorn(int id, GauntletActionSlot slot, Vector3 position, Vector3 direction, float width, float speed, float range, bool heavy)
    { Id = id; Slot = slot; Position = position; Direction = direction; Width = width; Speed = speed; Range = range; Heavy = heavy; }
}

public readonly struct AirFistHit
{
    public readonly int Id;
    public readonly Actor Target;
    public readonly Vector3 Point, Direction;
    public AirFistHit(int id, Actor target, Vector3 point, Vector3 direction) { Id = id; Target = target; Point = point; Direction = direction; }
}

public enum AirFistEndReason { Range, Wall, Cancelled }

public readonly struct AirFistEnd
{
    public readonly int Id;
    public readonly Vector3 Position;
    public readonly AirFistEndReason Reason;
    public AirFistEnd(int id, Vector3 position, AirFistEndReason reason) { Id = id; Position = position; Reason = reason; }
}

public readonly struct ChargeState
{
    public readonly int Id;
    /// <summary>May be dead or destroyed: the charge stays where it was.</summary>
    public readonly Actor Owner;
    public readonly Vector3 Point;
    public readonly int Count;
    /// <summary>0 when planted, 1 when it blows.</summary>
    public readonly float Fuse;
    public readonly float SecondsLeft;
    public ChargeState(int id, Actor owner, Vector3 point, int count, float fuse, float secondsLeft)
    { Id = id; Owner = owner; Point = point; Count = count; Fuse = fuse; SecondsLeft = secondsLeft; }
}

public readonly struct ChargeBlast
{
    public readonly int Id;
    public readonly Actor Owner;
    public readonly Vector3 Point;
    public readonly int Count;
    public readonly float Radius;
    public readonly bool FromChain;
    public ChargeBlast(int id, Actor owner, Vector3 point, int count, float radius, bool fromChain)
    { Id = id; Owner = owner; Point = point; Count = count; Radius = radius; FromChain = fromChain; }
}

/// <summary>Contract between the Golpes and their art. Listeners only draw; an exception in one is logged and stops nothing.</summary>
public sealed class GolpeSignals
{
    internal delegate bool Reader<T>(int id, out T value);
    internal Reader<Vector3> ReadFist;
    internal Reader<ChargeState> ReadCharge;

    public event Action<GolpesOn> Changed;
    public event Action<AirFistBorn> FistBorn;
    public event Action<AirFistHit> FistHit;
    /// <summary>Exactly once for each fist.</summary>
    public event Action<AirFistEnd> FistEnded;
    /// <summary>Planted, or received more.</summary>
    public event Action<ChargeState> ChargeChanged;
    public event Action<ChargeBlast> ChargeExploded;
    public event Action<int> ChargeCancelled;

    public GolpesOn Current { get; private set; } = new GolpesOn(false, false, false, 1f);
    /// <summary>Live position; false when the fist is gone. Stands still in pause and hitstop.</summary>
    public bool TryGetFist(int id, out Vector3 position) { position = default; return ReadFist != null && ReadFist(id, out position); }
    public bool TryGetCharge(int id, out ChargeState state) { state = default; return ReadCharge != null && ReadCharge(id, out state); }

    internal void Raise(in GolpesOn value) { Current = value; SignalSender.Send(Changed, value); }
    internal void Raise(in AirFistBorn value) => SignalSender.Send(FistBorn, value);
    internal void Raise(in AirFistHit value) => SignalSender.Send(FistHit, value);
    internal void Raise(in AirFistEnd value) => SignalSender.Send(FistEnded, value);
    internal void Raise(in ChargeState value) => SignalSender.Send(ChargeChanged, value);
    internal void Raise(in ChargeBlast value) => SignalSender.Send(ChargeExploded, value);
    internal void RaiseCancelled(int id) => SignalSender.Send(ChargeCancelled, id);
}
#endif
