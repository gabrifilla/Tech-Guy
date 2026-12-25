using System;
using UnityEngine;

/// <summary>Where a Manopla blow really hits, flat on the ground.</summary>
public readonly struct GauntletStrikeArea
{
    public readonly AreaHitShape Shape;
    public readonly Vector3 Origin, Direction;
    /// <summary>Box: metres ahead of the origin and across. Zero for a circle.</summary>
    public readonly float Range, Width;
    /// <summary>Circle only.</summary>
    public readonly float Radius;
    public readonly Vector3 Center;
    private GauntletStrikeArea(AreaHitShape shape, Vector3 origin, Vector3 direction, float range, float width, float radius, Vector3 center)
    { Shape = shape; Origin = origin; Direction = direction; Range = range; Width = width; Radius = radius; Center = center; }

    internal static GauntletStrikeArea Box(Vector3 origin, Vector3 direction, float range, float width)
        => new GauntletStrikeArea(AreaHitShape.Box, origin, direction, range, width, 0f, origin + direction * (range * .5f));
    internal static GauntletStrikeArea Circle(Vector3 origin, Vector3 direction, float ahead, float radius)
        => new GauntletStrikeArea(AreaHitShape.Sphere, origin, direction, 0f, 0f, radius, origin + direction * ahead);

    /// <summary>Whether a point on the floor, seen as a disc of radius <paramref name="padding"/>, touches the area. Height is ignored.</summary>
    public bool Contains(Vector3 point, float padding = 0f)
    {
        float reach = Mathf.Max(0f, padding);
        if (Shape == AreaHitShape.Sphere)
        {
            float x = point.x - Center.x, z = point.z - Center.z; reach += Radius;
            return Radius > 0f && x * x + z * z <= reach * reach;
        }
        if (Range <= 0f || Width <= 0f) return false;
        float dx = point.x - Origin.x, dz = point.z - Origin.z;
        float along = dx * Direction.x + dz * Direction.z, across = Mathf.Abs(dx * Direction.z - dz * Direction.x);
        float ahead = Mathf.Max(0f, Mathf.Max(-along, along - Range)), aside = Mathf.Max(0f, across - Width * .5f);
        return ahead * ahead + aside * aside <= reach * reach;
    }
}

public readonly struct GauntletFinisherCharge
{
    public readonly GauntletActionSlot Slot;
    /// <summary>Hand that will strike: -1 left, 1 right (the Ico).</summary>
    public readonly int Side;
    /// <summary>Seconds of the skill's own clock.</summary>
    public readonly float StartsAt, StrikesAt;
    /// <summary>The area from where Dante is now.</summary>
    public readonly GauntletStrikeArea Area;
    public float Seconds => StrikesAt - StartsAt;
    public GauntletFinisherCharge(GauntletActionSlot slot, int side, float startsAt, float strikesAt, GauntletStrikeArea area)
    { Slot = slot; Side = side; StartsAt = startsAt; StrikesAt = strikesAt; Area = area; }
}

public readonly struct GauntletFinisherHit
{
    public readonly GauntletActionSlot Slot;
    public readonly int Side, EnemiesHit;
    public readonly GauntletStrikeArea Area;
    public bool Hit => EnemiesHit > 0;
    public GauntletFinisherHit(GauntletActionSlot slot, int side, GauntletStrikeArea area, int enemiesHit)
    { Slot = slot; Side = side; Area = area; EnemiesHit = enemiesHit; }
}

/// <summary>
/// Contract between the finishers of the Avanço and the Sequência and their art. Only the Sequência charges. Listeners only
/// draw: an exception in one of them is logged and never stops the blow.
/// </summary>
public sealed class GauntletFinisherSignals
{
    private readonly Func<float> _charge;
    private readonly Func<GauntletFinisherCharge> _current;
    internal GauntletFinisherSignals(Func<float> charge, Func<GauntletFinisherCharge> current) { _charge = charge; _current = current; }

    public event Action<GauntletFinisherCharge> ChargeStarted;
    /// <summary>On the frame of the damage, already resolved.</summary>
    public event Action<GauntletFinisherHit> Struck;
    /// <summary>True when the blow will not come; false on the same frame as <see cref="Struck"/>.</summary>
    public event Action<bool> ChargeEnded;

    public bool Charging { get; private set; }
    /// <summary>0 to 1 on the skill's clock, which stands still in pause and hitstop; 0 when nothing charges.</summary>
    public float Charge => Charging ? _charge() : 0f;
    public GauntletFinisherCharge Current => Charging ? _current() : default;

    internal void RaiseStarted() { if (Charging) return; Charging = true; SignalSender.Send(ChargeStarted, _current()); }
    internal void RaiseEnded(bool cancelled) { if (!Charging) return; Charging = false; SignalSender.Send(ChargeEnded, cancelled); }
    internal void RaiseStruck(in GauntletFinisherHit hit) => SignalSender.Send(Struck, hit);
}

internal static class SignalSender
{
    internal static void Send<T>(Action<T> handlers, T value)
    {
        if (handlers == null) return;
        foreach (Action<T> handler in handlers.GetInvocationList())
            try { handler(value); } catch (Exception exception) { Debug.LogException(exception); }
    }
}
