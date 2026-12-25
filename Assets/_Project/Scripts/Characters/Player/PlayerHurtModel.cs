using UnityEngine;

/// <summary>
/// Rules of what Dante shows when he loses life: how strong it looks, how it fades and which hits are joined, so a floor
/// that burns several times a second never blinks without a rest. All times are game time: pause and hit-stop hold them.
/// </summary>
public sealed class PlayerHurtModel
{
    // Share of the maximum life. With 500: 10 is the least, 60 or more is the strongest.
    public const float LeastShare = .02f, FullShare = .12f, HeavyShare = .08f, LowLife = .3f;
    public const float WhiteSeconds = .12f, FlashSeconds = .25f, PushSeconds = .05f, PoseSeconds = .28f, EdgeHold = .06f, EdgeSeconds = .35f;
    /// <summary>Least time between two answers. The long one is for tiny hits: burning floor, the bites of a swarm.</summary>
    public const float Gap = .22f, TinyGap = 1.2f;
    private const float Stronger = .25f, Forget = 2f;

    private float _last = float.NegativeInfinity, _lastPower, _waiting;

    public static bool IsTiny(float share) => share < LeastShare;
    public static float Power(float share) => Mathf.Lerp(.3f, 1f, Mathf.InverseLerp(LeastShare, FullShare, share));

    /// <summary>False when this hit is joined to the answer already on screen; its loss then counts for the next one.</summary>
    public bool TryAnswer(float now, float share, out float power)
    {
        float since = now - _last; power = 0f;
        if (share <= 0f) return false;
        if (since > Forget) _waiting = 0f;
        bool rested = since >= (IsTiny(share) ? TinyGap : Gap);
        if (!rested && Power(share) < _lastPower + Stronger) { _waiting += share; return false; }
        power = Power(share + _waiting); _last = now; _lastPower = power; _waiting = 0f;
        return true;
    }

    public void Reset() { _last = float.NegativeInfinity; _lastPower = _waiting = 0f; }

    /// <summary>After the white: 1 down to 0 while the colours of the body come back.</summary>
    public static float Recovery(float age) => 1f - Mathf.Clamp01((age - WhiteSeconds) / (FlashSeconds - WhiteSeconds));

    /// <summary>The body is already moved on the frame of the hit, which is the one a hit-stop holds.</summary>
    public static float Pose(float age)
    {
        if (age < PushSeconds) return Mathf.Lerp(.45f, 1f, age / PushSeconds);
        float left = 1f - Mathf.Clamp01((age - PushSeconds) / (PoseSeconds - PushSeconds));
        return left * left * (3f - 2f * left);
    }

    public static float Edge(float age)
    {
        float left = 1f - Mathf.Clamp01((age - EdgeHold) / (EdgeSeconds - EdgeHold));
        return left * left;
    }

    /// <summary>How strong the edge of the screen starts: by the hit, and more when little life is left.</summary>
    public static float EdgeStrength(float power, float lifeLeft) =>
        Mathf.Clamp01(Mathf.Lerp(.4f, .8f, power) + .25f * (1f - Mathf.Clamp01(lifeLeft / LowLife)));
}
