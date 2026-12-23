using System.Collections.Generic;

public static class GauntletExpansionCatalog
{
    public const string EchoingFistId = "augment_gauntlet_echoing_fist";
    public const string TemporalEchoId = "augment_gauntlet_temporal_echo";
    public const string PerfectRhythmId = "augment_gauntlet_perfect_rhythm";
    public const string TitanFallId = "duo_gauntlet_titan_fall";
    /// <summary>Etapa 5a (14/11/2026): too quiet for the 10 s test. Still executable and acquirable (saved runs,
    /// tests, tools); only the reward draw stops offering them.</summary>
    public static bool RetiredFromDraw(string id) => id == EchoingFistId || id == TemporalEchoId;
    public static IEnumerable<BoonDefinition> Definitions()
    {
        yield return new BoonDefinition(EchoingFistId, BoonFamily.Augment, BoonWeaponMask.Gauntlet, BoonSlotMask.W,
            BoonCapability.MeleeHit | BoonCapability.Finisher, BoonCapability.Echo, enabledForOffers: true,
            title: "Punho Ecoante", description: "W: quando o golpe final acerta, um soco se repete no mesmo lugar 0,25s depois, com 35% do dano e da quebra de guarda e 75% da largura. Não gasta mana nem enche o Asura. Combina com Sequência Estendida.",
            isTransformative: true, presentation: BoonPresentationCriteria.ChangesTimingOrRisk | BoonPresentationCriteria.ChangesGeometryOrOrigin,
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Echo, maxDerivedImpactsPerCast: 32, maxDepth: 4));
        yield return new BoonDefinition(TemporalEchoId, BoonFamily.Augment, BoonWeaponMask.Gauntlet, BoonSlotMask.Q | BoonSlotMask.E,
            BoonCapability.MeleeHit, BoonCapability.Echo, enabledForOffers: true,
            title: "Boxe de Sombra", description: "Q ou E: quando o último golpe acerta, uma silhueta repete só esse golpe 0,45s depois, no mesmo lugar, com 30% do dano e da quebra de guarda. Não repete o avanço, não joga para o alto, não marca e não enche o Asura. Vale para a habilidade indicada no cartão.",
            isTransformative: true, presentation: BoonPresentationCriteria.ChangesTimingOrRisk | BoonPresentationCriteria.ChangesGeometryOrOrigin,
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Echo, maxDerivedImpactsPerCast: 32, maxDepth: 4));
        yield return new BoonDefinition(PerfectRhythmId, BoonFamily.Augment, BoonWeaponMask.Gauntlet, BoonSlotMask.R,
            BoonCapability.MultiPress | BoonCapability.MeleeHit | BoonCapability.Finisher,
            requiredBoonIds: new[] { GauntletContentAuthoring.ForMutation(GauntletMutation.CadencedAsura).Id }, enabledForOffers: true,
            title: "Timing Perfeito", description: "Asura Cadenciado: se você continuar R nas duas esperas entre 0,10s e 0,35s, o último soco vira uma onda circular de 3m. Dano, custo e proteção não mudam. Fora da janela o golpe sai normal; finalizar cedo não gera a onda.",
            isTransformative: true, presentation: BoonPresentationCriteria.ChangesInput | BoonPresentationCriteria.ChangesGeometryOrOrigin | BoonPresentationCriteria.AddsConditionalInteraction,
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Native, maxDerivedImpactsPerCast: 32, maxDepth: 4));
        yield return new BoonDefinition(TitanFallId, BoonFamily.Resonance, BoonWeaponMask.Gauntlet, BoonSlotMask.Q,
            BoonCapability.AscensionMark | BoonCapability.ConsumeStatus,
            requiredBoonIds: new[] { BoonReworkCatalog.UppercutId, BoonReworkCatalog.ViolentFallId }, enabledForOffers: true,
            title: "Catapulta Violenta", description: "Uppercut Catapulta + Queda Violenta: o golpe final que arma a queda solta um cruzado descendente 0,12s depois. Metade do dano da Queda vai no alvo marcado; a outra metade e toda a quebra de guarda ficam na onda do pouso. Inimigos grandes levam os dois golpes sem subir. Uma vez por marca.",
            isTransformative: true, presentation: BoonPresentationCriteria.ChangesTimingOrRisk | BoonPresentationCriteria.ChangesGeometryOrOrigin | BoonPresentationCriteria.AddsConditionalInteraction,
            enemyPolicies: new BoonEnemyPolicies(boss: BoonEnemyPolicy.MarkFallback, heavy: BoonEnemyPolicy.MarkFallback, elite: BoonEnemyPolicy.MarkFallback),
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Derived, maxDerivedImpactsPerCast: 32, maxDepth: 4));
    }
}
