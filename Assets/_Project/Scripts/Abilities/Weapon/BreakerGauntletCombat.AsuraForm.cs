using System.Collections.Generic;
using UnityEngine;

/// <summary>Everything needed to repeat one native gauntlet strike in the same place.</summary>
internal readonly struct GauntletStrike
{
    public readonly Vector3 Origin, Forward, Box;
    public readonly float Range, SphereRadius, WeaponDamage, Multiplier, Bonus;
    public readonly AreaHitShape Shape;
    public readonly LayerMask Layers;

    public GauntletStrike(Vector3 origin, Vector3 forward, float range, Vector3 box, AreaHitShape shape, float sphereRadius,
        LayerMask layers, float weaponDamage, float multiplier, float bonus)
    {
        Origin = origin; Forward = forward; Range = range; Box = box; Shape = shape; SphereRadius = sphereRadius;
        Layers = layers; WeaponDamage = weaponDamage; Multiplier = multiplier; Bonus = bonus;
    }
}

internal enum AsuraFormPress { NotReady, Busy, Started, Burst }

/// <summary>Seam of the Asura Form prototype (review scene). Nothing in the runs installs one.</summary>
internal interface IAsuraFormHook
{
    /// <summary>The special was pressed: starts the form, or arms the closing burst.</summary>
    AsuraFormPress PressSpecial();
    /// <summary>Tells whether the burst armed by <see cref="PressSpecial"/> was really cast.</summary>
    void ResolveBurst(bool started);
    void OnDirectStrike(in GauntletStrike strike);
    /// <summary>Edits this cast's own copy of the steps, never the asset.</summary>
    void ShapeBurst(List<AreaHitStep> steps, int finisherIndex);
}

public sealed partial class BreakerGauntletCombat
{
    /// <summary>Null outside the Asura Form review scene; every use is guarded by that null.</summary>
    internal IAsuraFormHook AsuraForm { get; set; }

    internal void HoldAsuraLevel(int level) => _energyPolicy?.HoldLevel(level);
    internal void ReleaseAsuraLevel(int level) => _energyPolicy?.ReleaseLevel(level);

    private void ReportFormStrike(AreaHitStep step)
    {
        if (!_weapon) return;
        // Same range and box fallbacks as SequencedAreaAttackAbility.ApplyHitStep.
        float range = step.rangeOverride > 0f ? step.rangeOverride : _weapon.attackDistance > 0f ? _weapon.attackDistance : 2f;
        Vector3 box = step.boxSize != Vector3.zero ? step.boxSize : _weapon.attackBoxSize;
        AsuraForm.OnDirectStrike(new GauntletStrike(transform.TransformPoint(step.localOffset), transform.forward, range, box,
            step.hitShape, step.sphereRadius, step.targetLayers, _weapon.attackDamage, step.damageMultiplier, step.bonusDamage));
    }

    internal void ReportFormBasic(Vector3 origin, Vector3 forward, float range, Vector3 box, LayerMask layers, float weaponDamage)
        => AsuraForm.OnDirectStrike(new GauntletStrike(origin, forward, range, box, AreaHitShape.Box, 0f, layers, weaponDamage, 1f, 0f));
}
