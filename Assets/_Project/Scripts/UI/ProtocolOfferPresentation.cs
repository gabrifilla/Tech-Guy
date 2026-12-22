using System.Globalization;

/// <summary>Cards are computed when the ticket opens, then frozen with its offers.</summary>
public static class ProtocolOfferPresentation
{
    private static string Number(float value) => value.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"));
    /// <summary>The one displayed name of each effect. Ids and enum names stay in English.</summary>
    public static string Title(ProtocolKind kind)
    {
        switch (kind)
        {
            case ProtocolKind.Ignite: return "Ignição";
            case ProtocolKind.Frost: return "Geada";
            case ProtocolKind.Conductor: return "Condutor";
            case ProtocolKind.Detonation: return "Detonação";
            case ProtocolKind.Reactor: return "Reator";
            case ProtocolKind.Resonance: return "Ressonância";
            default: return "Transbordamento";
        }
    }
    public static RunBoons.Offer Create(ProtocolInventory inventory, ProtocolKind kind, bool owned = false)
    {
        var data = inventory.Catalog.Get(kind);
        int current = inventory.Rank(kind), next = owned ? current : current + 1;
        string detail;
        switch (kind)
        {
            case ProtocolKind.Ignite:
                detail = "Seus acertos queimam o alvo: " + Number(data.DamagePerRank * next) + " de dano por segundo durante " + Number(data.Duration) + "s. O primeiro dano vem depois de " + Number(data.TickInterval) + "s. Acertar de novo renova o tempo e mantém o dano mais alto."; break;
            case ProtocolKind.Frost:
                detail = Number(System.Math.Min(1f, data.ChancePerRank * next) * 100) + "% de chance de gelar o alvo por " + Number(data.Duration) + "s. Inimigos pequenos congelam; pesados, elites e chefes só ficam lentos (até 50%, 35% e 15%)."; break;
            case ProtocolKind.Conductor:
                detail = "A descarga pula para até " + next + (next == 1 ? " inimigo próximo" : " inimigos próximos") + " com " + Number(data.DamageFactorBase * 100) + "% do dano do acerto. Alcance de " + Number(data.RadiusBase + data.RadiusPerRank * next) + "m; paredes bloqueiam."; break;
            case ProtocolKind.Detonation:
                detail = "Cada inimigo que morre explode com " + Number((data.DamageFactorBase + data.DamageFactorPerAdditionalRank * (next - 1)) * 100) + "% do dano do golpe que o matou, num raio de " + Number(data.RadiusBase + data.RadiusPerRank * next) + "m. Queimadura aumenta o raio; se o alvo estiver gelado, ele estilhaça e atinge até seis inimigos."; break;
            case ProtocolKind.Reactor:
                detail = "Precisa de Ignição. Soma " + Number(data.DamagePerRank * next * 100) + "% do dano do acerto ao dano por segundo da queimadura; ao renovar, fica a intensidade mais alta."; break;
            case ProtocolKind.Resonance:
                detail = "Precisa de Ignição ou Geada, e de Condutor ou Detonação. Descargas e explosões causam +" + Number(data.DamagePerRank * next * 100) + "% de dano em alvos que já estavam queimando ou gelados, uma vez. Não vale para golpes diretos nem para a queimadura."; break;
            default:
                detail = "Precisa de Ignição ou Geada. Acertar direto um alvo queimando ou gelado solta uma explosão de " + Number(data.DamagePerRank * next * 100) + "% do dano do acerto. Não tira nem renova o fogo ou o gelo, e as explosões não se repetem em cadeia."; break;
        }
        return new RunBoons.Offer(data.Id, Title(kind),
            "Efeito · nível " + (owned ? current.ToString() : current + " → " + next) + "/" + data.MaxRank + "\n" + detail + "\nEstes efeitos não enchem o Asura.");
    }
}
