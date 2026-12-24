using System.Collections.Generic;
using UnityEngine;

/// <summary>Area of each basic punch of the Manopla and the signals its art follows.</summary>
public partial class CharControlScript
{
    private readonly HashSet<Actor> _basicStruck = new HashSet<Actor>();
    private BasicFistSignals _basicFists;
    private bool _basicFinal;

    public BasicFistSignals BasicFists => _basicFists ??= new BasicFistSignals(
        () => Mathf.Clamp01((Time.time - _basicStartedAt) / Mathf.Max(.0001f, BasicImpactFraction * _basicDuration)));

    private BasicFistSettings RoundFist => _basicFinal && _basicWeapon && _basicWeapon.BasicFist is { enabled: true } fist ? fist : null;
    private bool ShowsBasicArea => !_basicWeapon || _basicWeapon.BasicFist == null || !_basicWeapon.BasicFist.enabled || _basicWeapon.BasicFist.showArea;

    private GauntletStrikeArea BasicArea()
    {
        Vector3 origin = BasicAreaOrigin, forward = transform.forward; forward.y = 0f; forward.Normalize();
        var round = RoundFist;
        return round != null ? GauntletStrikeArea.Circle(origin, forward, round.finalAhead * _basicScale, round.finalRadius * _basicScale)
            : GauntletStrikeArea.Box(origin, forward, _basicRange * _basicScale, _basicBox.x * _basicScale);
    }

    /// <summary>The circle of the last punch: same damage, each enemy once, and nothing behind a wall.</summary>
    private int StrikeRound(BasicFistSettings round, Vector3 origin, Vector3 forward, GauntletImpactContext context, GauntletEnergyPolicy energy, int impact)
    {
        float radius = round.finalRadius * _basicScale;
        // The shared sphere rises by its radius; lowering the origin leaves it centred at one metre, where it is widest.
        return playerActor.TryApplyGauntletPunch(origin + Vector3.up * (1f - radius), forward, round.finalAhead * _basicScale, radius, attackLayers,
            _basicDamage, BuildBasicAttackReaction(_basicAttackIndex, _basicRange), ShowsBasicArea, context, energy, impact, ReachedByFist, _basicMultiplier);
    }

    private bool ReachedByFist(Collider body, Actor enemy)
    {
        Vector3 from = transform.position + Vector3.up;
        Vector3 near = body is MeshCollider mesh && !mesh.convex ? body.bounds.ClosestPoint(from) : body.ClosestPoint(from);
        if (WallBefore(near)) return false;
        _basicStruck.Add(enemy); return true;
    }
}
