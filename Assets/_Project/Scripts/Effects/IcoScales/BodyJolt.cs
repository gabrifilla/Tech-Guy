using UnityEngine;

/// <summary>How a struck body answers, with the camera still: it shivers in place while the blow holds, gives way and comes back.</summary>
public struct BodyJolt
{
    public const float Push = .05f, Back = .2f;
    public Vector3 Direction;
    public float Power;
    /// <summary>Game time since the blow: stands still in pause and hit-stop.</summary>
    public float Age;
    /// <summary>Real time since the blow. The shiver has to move while everything else is held, and ends by itself in a pause.</summary>
    public float RealAge;

    public bool IsOver => Age >= Push + Back && RealAge >= .2f;

    public void Advance(float delta, float realDelta) { Age += delta; RealAge += realDelta; }

    /// <summary>Metres the drawing of the body is away from where the game has it.</summary>
    public Vector3 Offset(IcoScaleLook look)
    {
        float gone = Mathf.Clamp01(RealAge / .18f), left = 1f - gone * gone * gone, given = Age < Push ? Mathf.Clamp01(.35f + .65f * Age / Push) : 1f - Mathf.Clamp01((Age - Push) / Back);
        Vector3 side = Vector3.Cross(Vector3.up, Direction);
        // Under 30 turns a second: faster ones fall between the frames at 60 and look still.
        return Direction * (look.struckPush * Power * given * given) + (side * Mathf.Cos(RealAge * 118f) + Direction * (Mathf.Sin(RealAge * 83f) * .5f)) * (look.struckShiver * Power * left);
    }

    /// <summary>White outline, in real time: two frames at 60.</summary>
    public bool IsLit => RealAge < .03f;
}
