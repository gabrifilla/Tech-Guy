using System.Collections.Generic;

/// <summary>
/// Etapa 5a (14/11/2026): "loud" Manopla and dash boons — each one must show up in a 10 s recording.
/// Internal slots follow the legacy identity: Q = Avanço (Q key), W = Sequência (E key), E = Abalo (R key),
/// R = Asura (right mouse). Dash boons bind to the Basic target, so a run holds at most two of them
/// (the per-ability Augment cap). Numbers are provisional and tuned by playtest.
/// </summary>
public static class GauntletLoudBoons
{
    public const string ChainAdvanceId = "mutation_gauntlet_chain_advance";
    public const string HurricaneId = "mutation_gauntlet_hurricane";
    public const string MeteorId = "mutation_gauntlet_meteor";
    public const string MagnetShockId = "mutation_gauntlet_magnet_shock";
    public const string AftershocksId = "augment_gauntlet_aftershocks";
    public const string LightningTrailId = "augment_gauntlet_lightning_trail";
    public const string ColossalFistId = "augment_gauntlet_colossal_fist";
    public const string DoubleDashId = "augment_dash_double";
    public const string BlastDashId = "augment_dash_blast";
    public const string FightRhythmId = "augment_dash_fight_rhythm";
    public const string PhantomStepId = "augment_dash_phantom_step";

    // Avanço em Cadeia
    public const int ChainRecasts = 2;
    public const float ChainWindow = 1.5f, ChainRange = 7f, ChainStopShort = 1.1f;
    // Furacão
    public const float HurricaneRadius = 2.6f, HurricaneMoveSpeed = 3.5f, HurricaneSpinDegreesPerSecond = 900f;
    // Abalo Aéreo
    public const float MeteorRange = 6f, MeteorLeapTime = .4f, MeteorHeight = 1.8f, MeteorRadius = 3f;
    // Abalo Magnético
    public const float MagnetRadius = 4f, MagnetPullTime = .3f, MagnetMaxPull = 2.5f;
    // Réplicas
    public static readonly float[] AftershockRadii = { 3.4f, 4.6f };
    public static readonly float[] AftershockDelays = { .3f, .6f };
    public const float AftershockFraction = .4f;
    // Rastro Elétrico
    public const float TrailLifetime = 2f, TrailPulseInterval = .5f, TrailWidth = 1.8f, TrailFraction = .25f;
    // Punho Colossal
    public const float ColossalDistance = 3f, ColossalRadius = 3.2f, ColossalDelay = .35f, ColossalFraction = 1.5f;
    // Dash
    public const int DoubleDashCharges = 2;
    public const float BlastRadius = 2.5f, BlastDamageFraction = .5f, BlastPush = 1.5f;
    public const float RhythmCooldownCut = .3f;
    public const float PhantomWidth = 1f, PhantomMarkDuration = 3f, PhantomCritFraction = 1f;

    public static bool IsDashBoon(string id) => id == DoubleDashId || id == BlastDashId || id == FightRhythmId || id == PhantomStepId;

    public static IEnumerable<BoonDefinition> Definitions()
    {
        var change = BoonPresentationCriteria.ChangesGeometryOrOrigin | BoonPresentationCriteria.ChangesTimingOrRisk;
        yield return Mutation(ChainAdvanceId, BoonSlotMask.Q, BoonCapability.GapClose, BoonCapability.MultiPress | BoonCapability.Chain,
            "Avanço em Cadeia", "Q: se o Avanço acertar, aperte Q de novo em até 1,5 s, até 2 vezes: cada vez você salta para o inimigo mais próximo (até 7 m).",
            change | BoonPresentationCriteria.ChangesInput);
        yield return Mutation(HurricaneId, BoonSlotMask.W, BoonCapability.MeleeHit, BoonCapability.AoE,
            "Furacão", "W: a Sequência vira um giro de 360° em volta de você, e você continua andando enquanto bate.", change);
        yield return Mutation(MeteorId, BoonSlotMask.E, BoonCapability.AoE, BoonCapability.GapClose | BoonCapability.SelfReposition,
            "Abalo Aéreo", "E: o Abalo vira um salto até o cursor (até 6 m) que termina numa onda de impacto onde você cai. Imune durante o salto.", change);
        yield return Mutation(MagnetShockId, BoonSlotMask.E, BoonCapability.AoE, BoonCapability.PullEnemy,
            "Abalo Magnético", "E: antes de explodir, o Abalo puxa os inimigos num raio de 4 m para perto de você. Pesados resistem.", change);
        yield return Augment(AftershocksId, BoonSlotMask.E, BoonCapability.AoE,
            "Réplicas", "E: depois da onda do Abalo vêm mais 2 anéis, cada um maior que o anterior (40% do dano cada).");
        yield return Augment(LightningTrailId, BoonSlotMask.Q, BoonCapability.GapClose,
            "Rastro Elétrico", "Q: o caminho do Avanço fica eletrificado por 2 s e dá dano a quem pisar nele.");
        yield return Augment(ColossalFistId, BoonSlotMask.R, BoonCapability.MeleeHit | BoonCapability.Finisher,
            "Punho Colossal", "R: o último golpe do Asura derruba um punho holográfico gigante na área à sua frente.");
        yield return Augment(DoubleDashId, BoonSlotMask.Basic, BoonCapability.MeleeHit,
            "Esquiva Dupla", "Esquiva: duas cargas. Cada carga volta no tempo normal da esquiva.");
        yield return Augment(BlastDashId, BoonSlotMask.Basic, BoonCapability.MeleeHit,
            "Esquiva Explosiva", "Esquiva: o fim da esquiva solta um anel de 2,5 m que dá dano e empurra os inimigos comuns.");
        yield return Augment(FightRhythmId, BoonSlotMask.Basic, BoonCapability.MeleeHit,
            "Ritmo de Luta", "Esquiva: cada soco básico que acerta tira 0,3 s da espera da esquiva.");
        yield return Augment(PhantomStepId, BoonSlotMask.Basic, BoonCapability.MeleeHit,
            "Passo Fantasma", "Esquiva: atravessar um inimigo com a esquiva marca ele por 3 s; o próximo soco básico nele é crítico (dano dobrado).");
    }

    private static BoonDefinition Mutation(string id, BoonSlotMask slot, BoonCapability required, BoonCapability provided,
        string title, string description, BoonPresentationCriteria presentation)
        => new BoonDefinition(id, BoonFamily.Mutation, BoonWeaponMask.Gauntlet, slot, required, provided,
            enabledForOffers: true, title: title, description: description, isTransformative: true, presentation: presentation,
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Native, maxDerivedImpactsPerCast: 32, maxDepth: 4));

    private static BoonDefinition Augment(string id, BoonSlotMask slot, BoonCapability required, string title, string description)
        => new BoonDefinition(id, BoonFamily.Augment, BoonWeaponMask.Gauntlet, slot, required, BoonCapability.None,
            enabledForOffers: true, title: title, description: description, isTransformative: true,
            presentation: BoonPresentationCriteria.ChangesGeometryOrOrigin | BoonPresentationCriteria.AddsConditionalInteraction,
            impactRules: new BoonImpactRules(producedImpact: BoonProducedImpact.Derived, maxDerivedImpactsPerCast: 32, maxDepth: 4));
}
