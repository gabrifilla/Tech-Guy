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
    /// <summary>Resources path used by the skill screen, or null when the card still has no drawing.</summary>
    public static string PathFor(string id)
    {
        switch(id)
        {
            case "conductor":return SkillScreenArt.Folder+"condutor_azul";
            case "detonation":return SkillScreenArt.Folder+"detonacao_provisoria";
            default:string key=KeyFor(id);return key==null?null:"UI/RunExp05/"+key;
        }
    }
    /// <summary>Drawn to the edge of its canvas, so it is shown smaller than the others.</summary>
    public static bool FillsCanvas(string path)=>path==SkillScreenArt.Folder+"detonacao_provisoria";
}
