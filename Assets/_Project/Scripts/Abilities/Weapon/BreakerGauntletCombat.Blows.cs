/// <summary>A main blow of the Manopla that just hit somebody. Its context is still open, so children may start here.</summary>
internal readonly struct GauntletBlow
{
    public readonly GauntletImpactContext Context;
    public readonly GauntletContextRegistry Contexts;
    public readonly GauntletEnergyPolicy Energy;
    public readonly WeaponScript Weapon;
    /// <summary>Damage of the blow in weapon multiples.</summary>
    public readonly float Multiplier;
    /// <summary>False only for the first two punches of the basic combo.</summary>
    public readonly bool Final;
    public GauntletBlow(GauntletImpactContext context, GauntletContextRegistry contexts, GauntletEnergyPolicy energy, WeaponScript weapon, float multiplier, bool final)
    { Context = context; Contexts = contexts; Energy = energy; Weapon = weapon; Multiplier = multiplier; Final = final; }
}

public sealed partial class BreakerGauntletCombat
{
    /// <summary>Golpes of this player; null until the first card, and then nothing of theirs runs.</summary>
    internal GolpesCombat BlowHook { get; private set; }
    internal GauntletGolpes OwnedGolpes => _player ? _player.RunModifiers?.Golpes ?? default : default;

    /// <summary>Called with every loadout refresh, which includes taking a card.</summary>
    internal void RefreshGolpes()
    {
        var owned = OwnedGolpes;
        if (!BlowHook && !owned.HeavyWeight && !owned.AirFist && !owned.PlantedCharge) return;
        EnsureGolpes().Own(owned);
    }

    internal GolpesCombat EnsureGolpes() { if (!BlowHook) BlowHook = GolpesCombat.Attach(this); return BlowHook; }

    internal float GolpeCooldown(Ability ability)
        => BlowHook && _weapon && ability is BreakerGauntletAbility ? BlowHook.Cooldown(System.Array.IndexOf(_weapon.abilities, ability)) : 1f;

    internal void ReportBlow(GauntletImpactContext context, float multiplier, bool final, int hits)
    {
        if (!BlowHook || hits <= 0 || context?.Snapshot == null || !_contexts.IsValid(context)) return;
        var golpes = context.Snapshot.Golpes;
        if (golpes.HeavyWeight || golpes.AirFist || golpes.PlantedCharge)
            BlowHook.Landed(new GauntletBlow(context, _contexts, _energyPolicy, _weapon, multiplier, final));
    }
}
