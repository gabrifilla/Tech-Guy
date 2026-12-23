using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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
        return new RunBoons.Offer(data.Id, Title(kind),
            "Efeito · nível " + (owned ? current.ToString() : current + " → " + next) + "/" + data.MaxRank + "\n" + Detail(inventory, kind, next) + "\nEstes efeitos não enchem o Asura.");
    }
    /// <summary>What the effect does at level <paramref name="next"/>, with the numbers of the catalog.</summary>
    public static string Detail(ProtocolInventory inventory, ProtocolKind kind, int next)
    {
        var data = inventory.Catalog.Get(kind);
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
        return detail;
    }

    /// <summary>Effects the skill screen can relate to other cards.</summary>
    public static readonly ProtocolKind[] Shown = { ProtocolKind.Conductor, ProtocolKind.Detonation, ProtocolKind.Ignite, ProtocolKind.Frost };

    /// <summary>One sentence for the choice screen. Numbers stay in <see cref="Values"/>.</summary>
    public static string Phrase(ProtocolKind kind)
    {
        switch (kind)
        {
            case ProtocolKind.Ignite: return "Seus acertos queimam o alvo por alguns segundos.";
            case ProtocolKind.Frost: return "Seus acertos podem congelar inimigos pequenos.";
            case ProtocolKind.Conductor: return "Seus acertos soltam descargas que pulam entre inimigos.";
            case ProtocolKind.Detonation: return "Inimigos que você mata explodem e ferem quem está perto.";
            case ProtocolKind.Reactor: return "Quanto mais forte o golpe, mais forte a queimadura.";
            case ProtocolKind.Resonance: return "Fogo e gelo no alvo fortalecem descargas e explosões.";
            default: return "Acertar um alvo em chamas ou congelado solta uma explosão extra.";
        }
    }

    /// <summary>The word of <see cref="Phrase"/> that needs explaining, or null.</summary>
    public static SkillTerm Term(ProtocolCatalogSnapshot catalog, ProtocolKind kind)
    {
        switch (kind)
        {
            case ProtocolKind.Ignite: return new SkillTerm("queimam", "Queimadura", "Dano por segundo no alvo. Acertar de novo renova o tempo.");
            case ProtocolKind.Frost:
                return new SkillTerm("congelar", "Congelar", "O inimigo pequeno para no lugar. Pesados, elites e chefes só ficam lentos: até " +
                    Percent(catalog.Limits.HeavyMaxSlow) + ", " + Percent(catalog.Limits.EliteMaxSlow) + " e " + Percent(catalog.Limits.BossMaxSlow) + ".");
            case ProtocolKind.Conductor: return new SkillTerm("descargas", "Descarga", "Raio que salta do inimigo atingido para outro perto dele. Paredes bloqueiam.");
            case ProtocolKind.Detonation: return new SkillTerm("explodem", "Explosão", "Sai do inimigo que morreu e fere quem está em volta.");
            default: return null;
        }
    }

    /// <summary>The numbers of an effect at every level, straight from the catalog.</summary>
    public static IReadOnlyList<SkillValue> Values(ProtocolDefinition data)
    {
        string[] Each(Func<int, string> text) => Enumerable.Range(1, data.MaxRank).Select(text).ToArray();
        SkillValue OfHit(string label, Func<int, float> factor) =>
            new SkillValue(label, Each(rank => Percent(factor(rank)) + " do golpe"), Each(rank => Percent(factor(rank))));
        var range = new SkillValue("Alcance", Each(rank => Number(data.RadiusBase + data.RadiusPerRank * rank) + " m"));
        var duration = new SkillValue("Duração", Each(rank => Number(data.Duration) + " s"));
        switch (data.Kind)
        {
            case ProtocolKind.Ignite: return new[] { new SkillValue("Dano por segundo", Each(rank => Number(data.DamagePerRank * rank))), duration };
            case ProtocolKind.Frost: return new[] { new SkillValue("Chance de gelar", Each(rank => Percent(Math.Min(1f, data.ChancePerRank * rank)))), duration };
            case ProtocolKind.Conductor:
                return new[] { new SkillValue("Pula para", Each(rank => rank + (rank == 1 ? " inimigo" : " inimigos")), Each(rank => rank.ToString()), "Inimigos"),
                    OfHit("Dano da descarga", rank => data.DamageFactorBase), range };
            case ProtocolKind.Detonation:
                return new[] { OfHit("Dano da explosão", rank => data.DamageFactorBase + data.DamageFactorPerAdditionalRank * (rank - 1)), range };
            case ProtocolKind.Reactor: return new[] { OfHit("Dano a mais", rank => data.DamagePerRank * rank) };
            case ProtocolKind.Resonance: return new[] { new SkillValue("Dano a mais", Each(rank => "+" + Percent(data.DamagePerRank * rank))) };
            default: return new[] { OfHit("Dano da explosão", rank => data.DamagePerRank * rank) };
        }
    }

    /// <summary>What changes when the effect meets another skill the player can have.</summary>
    public static IEnumerable<KeyValuePair<string, string>> Partners(ProtocolCatalogSnapshot catalog, ProtocolKind kind)
    {
        KeyValuePair<string, string> With(string id, string text) => new KeyValuePair<string, string>(id, text);
        string Id(ProtocolKind other) => ProtocolCatalogValidator.IdFor(other);
        switch (kind)
        {
            case ProtocolKind.Conductor:
                yield return With(TitanicFistsDefinition.Id, "Seus tornados passam a soltar descargas.");
                yield return With(Id(ProtocolKind.Detonation), "Quem morre na descarga também explode.");
                yield return With(Id(ProtocolKind.Frost), "As descargas também podem congelar.");
                yield return With(Id(ProtocolKind.Ignite), "As descargas também queimam.");
                break;
            case ProtocolKind.Detonation:
                yield return With(TitanicFistsDefinition.Id, "Quem morre nos seus tornados também explode.");
                yield return With(Id(ProtocolKind.Conductor), "Quem morre na descarga também explode.");
                yield return With(Id(ProtocolKind.Frost), "O alvo gelado estilhaça e atinge até " + catalog.Get(kind).MaxVictims + " inimigos.");
                yield return With(Id(ProtocolKind.Ignite), "Alvo queimando explode numa área maior.");
                break;
            case ProtocolKind.Ignite:
                yield return With(Id(ProtocolKind.Conductor), "As descargas também queimam.");
                yield return With(Id(ProtocolKind.Detonation), "Alvo queimando explode numa área maior.");
                break;
            case ProtocolKind.Frost:
                yield return With(Id(ProtocolKind.Conductor), "As descargas também podem congelar.");
                yield return With(Id(ProtocolKind.Detonation), "O alvo gelado estilhaça e atinge até " + catalog.Get(ProtocolKind.Detonation).MaxVictims + " inimigos.");
                break;
        }
    }
    private static string Percent(float fraction) => Number((float)Math.Round(fraction * 100f, 1)) + "%";
}
