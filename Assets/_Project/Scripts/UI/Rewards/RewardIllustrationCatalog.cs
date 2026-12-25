/// <summary>Presentation-only art mapping. Missing illustrations retain the existing family glyph.</summary>
public static class RewardIllustrationCatalog
{
    public static readonly string[] Keys={"Titanic","TemporalEcho","Conductor","Frost","Ignite","SpearOrbit","Judgment","Piercing"};
    public static string KeyFor(string id)
    {
        switch(id)
        {
            case TitanicFistsDefinition.Id:return "Titanic";
            case GauntletExpansionCatalog.TemporalEchoId:case GauntletExpansionCatalog.EchoingFistId:return "TemporalEcho";
            case "conductor":return "Conductor";case "frost":return "Frost";case "ignite":return "Ignite";
            case SpearBoonCatalog.OrbitId:return "SpearOrbit";case BowBoonCatalog.JudgmentArrowId:return "Judgment";
            case "weapon_Piercing":return "Piercing";default:return null;
        }
    }
    private const string Cards="UI/Cartas/";
    // These three ids are built by their catalogs, so they cannot be switch labels.
    private static readonly string FlurryId=WeaponRunModifiers.CatalogId(WeaponBoon.FlurryEcho),CadencedId=GauntletContentAuthoring.ForMutation(GauntletMutation.CadencedAsura).Id,
        AsuraEchoId=WeaponRunModifiers.CatalogId(WeaponBoon.AsuraEcho);
    /// <summary>Resources path used by the skill screen, or null when the card still has no drawing.</summary>
    public static string PathFor(string id)
    {
        if(id==FlurryId)return Cards+"sequencia_estendida";
        if(id==CadencedId)return Cards+"asura_cadenciado";
        if(id==AsuraEchoId)return Cards+"bis_do_asura";
        switch(id)
        {
            case "conductor":return SkillScreenArt.Folder+"condutor_azul";
            case "detonation":return Cards+"detonacao";
            case TitanicFistsDefinition.Id:return Cards+"punhos_titanicos";
            case GauntletLoudBoons.ColossalFistId:return Cards+"punho_colossal";
            case GauntletLoudBoons.HurricaneId:return Cards+"furacao";
            case GauntletLoudBoons.MagnetShockId:return Cards+"abalo_magnetico";
            case GauntletLoudBoons.ChainAdvanceId:return Cards+"avanco_em_cadeia";
            case GauntletLoudBoons.LightningTrailId:return Cards+"rastro_eletrico";
            case GauntletLoudBoons.MeteorId:return Cards+"abalo_aereo";
            case GauntletLoudBoons.AftershocksId:return Cards+"replicas";
            case BoonReworkCatalog.UppercutId:return Cards+"uppercut_catapulta";
            case BoonReworkCatalog.ViolentFallId:return Cards+"queda_violenta";
            case GauntletExpansionCatalog.PerfectRhythmId:return Cards+"timing_perfeito";
            case GauntletExpansionCatalog.TitanFallId:return Cards+"catapulta_violenta";
            case GauntletLoudBoons.DoubleDashId:return Cards+"esquiva_dupla";
            case GauntletLoudBoons.BlastDashId:return Cards+"esquiva_explosiva";
            case GauntletLoudBoons.FightRhythmId:return Cards+"ritmo_de_luta";
            case GauntletLoudBoons.PhantomStepId:return Cards+"passo_fantasma";
            case GauntletFusions.TitanicStormId:return Cards+"tempestade_titanica";
            case GauntletFusions.MeteorRainId:return Cards+"abalo_em_cadeia";
            case GauntletFusions.FireTornadoId:return Cards+"furacao_em_brasa";
            case GauntletFusions.CycloneEyeId:return Cards+"furacao_magnetico";
            case GauntletFusions.FrozenHuntId:return Cards+"cadeia_fantasma";
            case GauntletFusions.JudgementFistId:return Cards+"replica_colossal";
            case GauntletFusions.LiveFenceId:return Cards+"ringue_eletrico";
            // Golpes borrow the closest drawing until theirs exist. None of these belongs to another "Reforço" card, so the
            // same picture does not show up twice in one offer.
            case GauntletGolpeCatalog.HeavyWeightId:return Cards+"uppercut_catapulta";
            case GauntletGolpeCatalog.AirFistId:return Cards+"punhos_titanicos";
            case GauntletGolpeCatalog.PlantedChargeId:return Cards+"detonacao";
            case GauntletGolpeCatalog.AirFistEveryPunchId:return Cards+"asura_cadenciado";
            default:string key=KeyFor(id);return key==null?null:"UI/RunExp05/"+key;
        }
    }
    /// <summary>Drawn to the edge of its canvas, so it is shown smaller than the others. No current drawing needs it.</summary>
    public static bool FillsCanvas(string path)=>false;
}
