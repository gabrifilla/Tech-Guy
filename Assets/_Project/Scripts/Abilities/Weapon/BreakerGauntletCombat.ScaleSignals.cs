using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Connects <see cref="Finisher"/> and <see cref="CharControlScript.BasicFists"/> to their drawing. Listens only: nothing
/// here answers back to the rule.
/// </summary>
public sealed partial class BreakerGauntletCombat
{
    private readonly Collider[] _struckHits = new Collider[48];
    private readonly List<Actor> _struckBodies = new List<Actor>(16);
    private BasicFistSignals _basicFistArt;

    private void AttachScaleSignals()
    {
        if (_basicFistArt != null || !TryGetComponent(out CharControlScript character)) return;
        _basicFistArt = character.BasicFists;
        _basicFistArt.Thrown += OnBasicFistThrown; _basicFistArt.Landed += OnBasicFistLanded;
        _basicFistArt.Cancelled += () => { if (_scales) _scales.Basic.Cancel(); };
        Finisher.ChargeStarted += charge => { if (_scales && charge.Slot == GauntletActionSlot.W) _scales.Fists.PlanCharge(charge.StartsAt, charge.StrikesAt); };
        Finisher.ChargeEnded += cancelled => { if (cancelled && _scales) _scales.Fists.End(false); };
        Finisher.Struck += hit => { if (hit.Hit && EnsureScales()) JoltArea(hit.Area, 1f); };
    }

    private void OnBasicFistThrown(BasicFistThrow fist)
    {
        if (!EnsureScales()) return;
        var area = fist.Area; bool round = area.Shape == AreaHitShape.Sphere;
        // A circle has no length of its own: the fist goes up a little past its middle.
        float reach = round ? Vector3.Distance(area.Origin, area.Center) + area.Radius * .6f : area.Range;
        _scales.Basic.Begin(fist.Final ? 2 : Mathf.Min(fist.Index, 1), fist.Seconds, reach, fist.Side);
    }

    private void OnBasicFistLanded(BasicFistHit fist)
    {
        if (!_scales || _player.IsDead) return;
        _scales.Basic.Impact(fist.Hit, fist.Area.Center, fist.Area.Shape == AreaHitShape.Sphere ? fist.Area.Radius : 0f);
        if (fist.Hit) JoltArea(fist.Area, fist.Final ? _scales.Look.basicFinalJolt : _scales.Look.basicJolt);
    }

    // The bodies inside the real area of a blow that has just been resolved.
    private void JoltArea(in GauntletStrikeArea area, float power)
    {
        const QueryTriggerInteraction triggers = QueryTriggerInteraction.Collide; int layers = Physics.DefaultRaycastLayers;
        int count = area.Shape == AreaHitShape.Sphere ? Physics.OverlapSphereNonAlloc(area.Center + Vector3.up, area.Radius, _struckHits, layers, triggers)
            : Physics.OverlapBoxNonAlloc(area.Center + Vector3.up, new Vector3(area.Width * .5f, 1f, area.Range * .5f), _struckHits, Quaternion.LookRotation(area.Direction), layers, triggers);
        _struckBodies.Clear();
        for (int i = 0; i < count; i++)
        {
            Actor enemy = _struckHits[i].GetComponentInParent<Actor>(); _struckHits[i] = null;
            if (!enemy || enemy is PlayerActor || enemy.IsDead || !enemy.isActiveAndEnabled || _struckBodies.Contains(enemy)) continue;
            _struckBodies.Add(enemy); _scales.Struck.Hit(enemy.transform, area.Direction, power);
        }
    }
}
