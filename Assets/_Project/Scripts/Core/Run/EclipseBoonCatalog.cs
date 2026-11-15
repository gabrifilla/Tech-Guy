using System.Collections.Generic;

/// <summary>The two executable additions in Phase C. All other candidates remain disabled.</summary>
public static class EclipseBoonCatalog
{
    public const string UppercutDescription = "Q: o Avanço Relâmpago vira um uppercut frontal de 2,4m, sem avançar. Dano, mana e recarga não mudam. Só joga o inimigo para o alto quando quebra a guarda; senão, marca o alvo por 3s. Golpes finais e a Queda Violenta continuam a partir daí. Você perde o avanço até o inimigo.";
    public const string FallDescription = "Aprimora o Uppercut do Eclipse. O golpe final de outra habilidade consome a marca: no inimigo jogado para o alto, solta uma onda quando ele cai; no inimigo grande, dá um impacto direto. Raio 2,5m, com 35% do dano e da quebra de guarda do golpe final. Uma vez por marca; ecos, queimadura e o próprio pouso não ativam. Sem custo nem recarga extra.";
    public static IEnumerable<BoonDefinition> Definitions()
    { yield return Uppercut(); yield return ViolentFall(); }
    public static BoonDefinition Uppercut() => new BoonDefinition(BoonReworkCatalog.UppercutId,
        BoonFamily.Mutation, BoonWeaponMask.Gauntlet, BoonSlotMask.Q,
        providedCapabilities: BoonCapability.MeleeHit | BoonCapability.Launch | BoonCapability.AscensionMark |
            BoonCapability.AirFollowup | BoonCapability.ApplyStatus,
        removedCapabilities: (BoonCapability)int.MaxValue & ~(BoonCapability.MeleeHit | BoonCapability.Launch |
            BoonCapability.AscensionMark | BoonCapability.AirFollowup | BoonCapability.ApplyStatus),
        enabledForOffers: true, title: "Uppercut do Eclipse", description: UppercutDescription,
        isTransformative: true, presentation: BoonPresentationCriteria.ChangesGeometryOrOrigin | BoonPresentationCriteria.ChangesTimingOrRisk,
        enemyPolicies: new BoonEnemyPolicies(heavy: BoonEnemyPolicy.MarkFallback, elite: BoonEnemyPolicy.MarkFallback, boss: BoonEnemyPolicy.MarkFallback),
        impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Native, maxDerivedImpactsPerCast: 32,
            maxDepth: 4, canGenerateEnergy: true, canCreateCausalRoot: true));
    public static BoonDefinition ViolentFall() => new BoonDefinition(BoonReworkCatalog.ViolentFallId,
        BoonFamily.Augment, BoonWeaponMask.Gauntlet, BoonSlotMask.Q,
        providedCapabilities: BoonCapability.AoE | BoonCapability.ConsumeStatus,
        requiredBoonIds: new[] { BoonReworkCatalog.UppercutId }, enabledForOffers: true,
        title: "Queda Violenta", description: FallDescription, isTransformative: true,
        presentation: BoonPresentationCriteria.AddsConditionalInteraction | BoonPresentationCriteria.ChangesTimingOrRisk,
        enemyPolicies: new BoonEnemyPolicies(heavy: BoonEnemyPolicy.PostureFallback, elite: BoonEnemyPolicy.PostureFallback, boss: BoonEnemyPolicy.PostureFallback),
        impactRules: new BoonImpactRules(maxInstancesPerCast: 32, maxDerivedImpactsPerCast: 32, maxDepth: 4),
        anyRequiredCapabilities: BoonCapability.Launch | BoonCapability.AscensionMark);
    public static RunBoons.Offer FallOffer() => new RunBoons.Offer(BoonReworkCatalog.ViolentFallId, "Queda Violenta", FallDescription);
}
