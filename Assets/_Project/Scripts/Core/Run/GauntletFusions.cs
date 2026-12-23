using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Etapa 5b (14/11/2026): fusões da Manopla. Each one needs two strong boons from different skills and merges
/// them into one move with an element. Elements (fire, ice, lightning, explosion) no longer drop as loose
/// Protocol cards; they live inside these fusions. Fusions are Resonances, so the graph keeps its limit of
/// two per run. Numbers are provisional and tuned by playtest.
/// </summary>
public static class GauntletFusions
{
    public const string TitanicStormId = "duo_gauntlet_titanic_storm";
    public const string MeteorRainId = "duo_gauntlet_meteor_rain";
    public const string FireTornadoId = "duo_gauntlet_fire_tornado";
    public const string CycloneEyeId = "duo_gauntlet_cyclone_eye";
    public const string FrozenHuntId = "duo_gauntlet_frozen_hunt";
    public const string JudgementFistId = "duo_gauntlet_judgement_fist";
    public const string LiveFenceId = "duo_gauntlet_live_fence";

    /// <summary>A fusion card that is eligible is drawn ahead of the rest of a reward (the door announces it).</summary>
    public const int DrawWeight = 1000;

    // Abalo em Cadeia
    public const float CraterRadius = 2f, CraterLifetime = 3f, CraterPulse = .5f, CraterFraction = .25f;
    public const float RainMemory = 6f, RainRadius = 2.6f, RainDelay = .35f, RainFraction = .7f;
    public const int RainMaxPoints = 3;
    // Furacão em Brasa
    public const float TornadoRadius = 2.2f, TornadoLifetime = 3f, TornadoPulse = .4f, TornadoFraction = .3f;
    // Furacão Magnético
    public const float CyclonePullRadius = 4f, CyclonePullSpeed = 6f, CycloneMaxPull = 2.5f;
    public const float CycloneFreeze = 2.5f, ShatterRadius = 2f, ShatterFraction = .6f;
    // Cadeia Fantasma
    public const float HuntFreeze = 3f;
    // Réplica Colossal
    public const int JudgementJumps = 5;
    public const float JudgementRange = 7f, JudgementStep = .08f, JudgementFraction = .35f;
    // Ringue Elétrico
    public const float FenceLifetime = 2f, FencePulse = .4f, FenceWidth = 1.4f, FenceFraction = .4f, FenceMaxLength = 9f;

    public static bool IsFusion(string id) => BoonExpansionCatalog.TryDefinition(id, out var definition) &&
        definition.Family == BoonFamily.Resonance && (definition.Weapons & BoonWeaponMask.Gauntlet) != 0;

    /// <summary>Tempestade Titânica asks for "Punhos Titânicos + any other transformation", which a plain
    /// all-of list cannot express. Every other fusion is fully described by its required ids.</summary>
    public static bool ExtraRequirementMet(string id, WeaponRunModifiers modifiers)
    {
        if (id != TitanicStormId) return true;
        if (modifiers == null) return false;
        foreach (GauntletActionSlot slot in System.Enum.GetValues(typeof(GauntletActionSlot)))
            if (slot != GauntletActionSlot.Basic && modifiers.GauntletMutations.TryGet(slot, out _)) return true;
        return modifiers.Expansion.Acquisitions.Any(a => a.Id != TitanicFistsDefinition.Id &&
            BoonExpansionCatalog.TryDefinition(a.Id, out var owned) && owned.Family == BoonFamily.Mutation);
    }

    public static IEnumerable<BoonDefinition> Definitions()
    {
        yield return Fusion(TitanicStormId, BoonSlotMask.Basic, new[] { TitanicFistsDefinition.Id },
            "Tempestade Titânica", "Punhos Titânicos + qualquer transformação: seus acertos encadeiam raios entre inimigos e cada abate explode (Condutor + Detonação). Os tornados levam os raios pela horda.");
        yield return Fusion(MeteorRainId, BoonSlotMask.Q, new[] { GauntletLoudBoons.ChainAdvanceId, GauntletLoudBoons.MeteorId },
            "Abalo em Cadeia", "Avanço em Cadeia + Abalo Aéreo: cada Avanço que acerta deixa uma cratera em chamas por 3 s. Ao cair com o Abalo Aéreo, um meteoro de fogo cai em cada cratera recente (até 3).");
        yield return Fusion(FireTornadoId, BoonSlotMask.W, new[] { GauntletLoudBoons.HurricaneId, GauntletLoudBoons.AftershocksId },
            "Furacão em Brasa", "Furacão + Réplicas: quando o giro termina, um tornado de fogo fica girando ali por 3 s, queimando quem estiver dentro.");
        yield return Fusion(CycloneEyeId, BoonSlotMask.W, new[] { GauntletLoudBoons.HurricaneId, GauntletLoudBoons.MagnetShockId },
            "Furacão Magnético", "Furacão + Abalo Magnético: o giro puxa inimigos de até 4 m e congela quem ele acerta. No fim do giro, os congelados estilhaçam e ferem quem está perto.");
        yield return Fusion(FrozenHuntId, BoonSlotMask.Q, new[] { GauntletLoudBoons.PhantomStepId, GauntletLoudBoons.ChainAdvanceId },
            "Cadeia Fantasma", "Passo Fantasma + Avanço em Cadeia: inimigos marcados pela esquiva congelam. A Cadeia salta primeiro para os marcados, e cada salto num marcado devolve uma carga.");
        yield return Fusion(JudgementFistId, BoonSlotMask.R, new[] { GauntletLoudBoons.ColossalFistId, GauntletLoudBoons.AftershocksId },
            "Réplica Colossal", "Punho Colossal + Réplicas: quando o punho gigante cai, solta um raio que salta entre até 5 inimigos próximos.");
        yield return Fusion(LiveFenceId, BoonSlotMask.Q, new[] { GauntletLoudBoons.LightningTrailId, GauntletLoudBoons.BlastDashId },
            "Ringue Elétrico", "Rastro Elétrico + Esquiva Explosiva: a esquiva também deixa rastro elétrico, e cada rastro novo se liga ao anterior por uma cerca de raios por 2 s.");
    }

    private static BoonDefinition Fusion(string id, BoonSlotMask slot, string[] required, string title, string description)
        => new BoonDefinition(id, BoonFamily.Resonance, BoonWeaponMask.Gauntlet, slot,
            requiredBoonIds: required, enabledForOffers: true, title: title, description: description, isTransformative: true,
            presentation: BoonPresentationCriteria.ChangesGeometryOrOrigin | BoonPresentationCriteria.AddsConditionalInteraction,
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Derived, maxDerivedImpactsPerCast: 32, maxDepth: 4));
}
