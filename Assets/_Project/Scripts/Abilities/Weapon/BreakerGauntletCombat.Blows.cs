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

/// <summary>Seam of the Golpes review scene (Etapa 5f.1). Nobody sets it in a run.</summary>
internal interface IGauntletBlowHook
{
    /// <summary>Asked once when a punch starts; 1 is the punch of today.</summary>
    float BasicMultiplier(bool final);
    void Landed(in GauntletBlow blow);
    /// <summary>Death, weapon swap or end of the encounter.</summary>
    void Cancel();
}

public sealed partial class BreakerGauntletCombat
{
    internal IGauntletBlowHook BlowHook { get; set; }

    internal void ReportBlow(GauntletImpactContext context, float multiplier, bool final, int hits)
    {
        if (BlowHook != null && hits > 0 && _contexts.IsValid(context))
            BlowHook.Landed(new GauntletBlow(context, _contexts, _energyPolicy, _weapon, multiplier, final));
    }
}
