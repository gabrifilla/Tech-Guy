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
    // These two ids are built by their catalogs, so they cannot be switch labels.
    private static readonly string FlurryId=WeaponRunModifiers.CatalogId(WeaponBoon.FlurryEcho),CadencedId=GauntletContentAuthoring.ForMutation(GauntletMutation.CadencedAsura).Id;
    /// <summary>Resources path used by the skill screen, or null when the card still has no drawing.</summary>
    public static string PathFor(string id)
    {
        if(id==FlurryId)return Cards+"sequencia_estendida";
        if(id==CadencedId)return Cards+"asura_cadenciado";
        switch(id)
        {
            case "conductor":return SkillScreenArt.Folder+"condutor_azul";
            case "detonation":return SkillScreenArt.Folder+"detonacao_provisoria";
            case GauntletLoudBoons.ColossalFistId:return Cards+"punho_colossal";
            case GauntletLoudBoons.HurricaneId:return Cards+"furacao";
            case GauntletLoudBoons.MagnetShockId:return Cards+"abalo_magnetico";
            case GauntletLoudBoons.ChainAdvanceId:return Cards+"avanco_em_cadeia";
            case GauntletLoudBoons.LightningTrailId:return Cards+"rastro_eletrico";
            case GauntletLoudBoons.MeteorId:return Cards+"abalo_aereo";
            case GauntletLoudBoons.AftershocksId:return Cards+"replicas";
            case BoonReworkCatalog.UppercutId:return Cards+"uppercut_catapulta";
            case BoonReworkCatalog.ViolentFallId:return Cards+"queda_violenta";
            default:string key=KeyFor(id);return key==null?null:"UI/RunExp05/"+key;
        }
    }
    /// <summary>Drawn to the edge of its canvas, so it is shown smaller than the others.</summary>
    public static bool FillsCanvas(string path)=>path==SkillScreenArt.Folder+"detonacao_provisoria";
}
