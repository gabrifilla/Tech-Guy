using System.Collections.Generic;

/// <summary>
/// Etapa 5f.2: Golpes change every attack of the Manopla at once (basic, Avanço, Sequência, Abalo and Asura). They take
/// no slot and count toward no limit, so they always bind to all five targets. Numbers live with the executor.
/// </summary>
public static class GauntletGolpeCatalog
{
    public const string HeavyWeightId = "golpe_gauntlet_heavy_weight";
    public const string AirFistId = "golpe_gauntlet_air_fist";
    public const string PlantedChargeId = "golpe_gauntlet_planted_charge";
    public const string AirFistEveryPunchId = "golpe_gauntlet_air_fist_every_punch";

    public static bool IsGolpe(string id) => BoonExpansionCatalog.TryDefinition(id, out var definition) && definition.Family == BoonFamily.Golpe;

    /// <summary>Fixed on purpose: owning a transformation must not double every Golpe, since they touch every skill.</summary>
    public static int DrawWeight(string id) => id == AirFistEveryPunchId ? 2 : 1;

    public static IEnumerable<BoonDefinition> Definitions()
    {
        yield return Golpe(HeavyWeightId, BoonProducedImpact.Native, "Peso-Pesado",
            "Todos os golpes: batem 50% mais forte (25% no Asura) e os finais empurram, mas os socos, o Avanço e o Abalo ficam mais lentos. " +
            "Nas habilidades, a força extra vale para o golpe principal. Avanço e Abalo demoram 25% mais para voltar.");
        yield return Golpe(AirFistId, BoonProducedImpact.Derived, "Soco de Ar",
            "Todos os golpes: quando o último soco do combo ou o golpe principal de uma habilidade acerta, sai um punho de ar com metade do dano, que atravessa inimigos. " +
            "O Abalo solta 3. O Asura solta 8, com 120% do dano da arma cada.");
        yield return Golpe(PlantedChargeId, BoonProducedImpact.Derived, "Carga Plantada",
            "Todos os golpes: cada soco básico e cada golpe principal que acerta planta cargas (até 5), que explodem em 0,9 s. " +
            "Cada carga dá 40% do dano da arma no inimigo e metade disso em volta. A explosão dispara as cargas vizinhas.");
        yield return Golpe(AirFistEveryPunchId, BoonProducedImpact.Derived, "Rajada de Ar",
            "Soco de Ar: agora todo soco básico que acerta solta um punho de ar.", AirFistId);
    }

    // No capability requirement: a transformation that reshapes a skill can never invalidate an owned Golpe.
    private static BoonDefinition Golpe(string id, BoonProducedImpact produced, string title, string description, params string[] required)
        => new BoonDefinition(id, BoonFamily.Golpe, BoonWeaponMask.Gauntlet, BoonSlotMask.AllTargets,
            requiredBoonIds: required, enabledForOffers: true, title: title, description: description, isTransformative: true,
            presentation: BoonPresentationCriteria.ChangesTimingOrRisk | BoonPresentationCriteria.ChangesGeometryOrOrigin |
                BoonPresentationCriteria.AddsConditionalInteraction,
            impactRules: new BoonImpactRules(producedImpact: produced, maxDerivedImpactsPerCast: 32, maxDepth: 4));
}

/// <summary>The Golpes owned at one moment. Executors copy it when an attack starts, so what is already in the air keeps it.</summary>
internal readonly struct GauntletGolpes
{
    public readonly bool HeavyWeight, AirFist, AirFistEveryPunch, PlantedCharge;
    public GauntletGolpes(bool heavyWeight, bool airFist, bool airFistEveryPunch, bool plantedCharge)
    { HeavyWeight = heavyWeight; AirFist = airFist; AirFistEveryPunch = airFistEveryPunch; PlantedCharge = plantedCharge; }
}
