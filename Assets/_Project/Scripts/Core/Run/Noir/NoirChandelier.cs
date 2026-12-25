using UnityEngine;

/// <summary>Chandelier of the bar. This object is the winch that holds its rope: a blow on it drops the chandelier over a marked circle.</summary>
public sealed class NoirChandelier : NoirRoomProp
{
    private Vector3 _fall;

    public NoirChandelierTuning Tuning => Numbers.chandelier;
    protected override NoirPropTuning Common => Numbers.chandelier;
    /// <summary>Middle of the circle, on the floor.</summary>
    public Vector3 FallPoint => transform.parent.TransformPoint(transform.localPosition + _fall);
    /// <summary>Metres from the floor to where it hangs.</summary>
    public float Height { get; private set; }

    /// <param name="fall">Middle of the circle from the winch, in the space of the room.</param>
    public void Configure(NoirTuning tuning, Vector3 fall, float height) { Use(tuning); _fall = fall; Height = height; }

    protected override void Begin()
    {
        Enter(NoirPropState.Spent); if (!Powered) return;
        Hits.FindInCircle(FallPoint, Tuning.radius, Found);
        foreach (var actor in Found) Hurt(actor);
    }
}
