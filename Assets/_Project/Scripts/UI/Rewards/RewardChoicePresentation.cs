using System;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>Read-only editorial layer. Ownership comes only from the acquired runtime inventory.</summary>
public sealed class RewardChoicePresentation
{
    public string Id,Name,Family,Scope,Effect,Context,Restriction,Details,Level;
    public int Glyph;
    private static string ControlLabel(string slot)
    {
        if(slot=="R"&&GamePreferences.UsesDirectControls)return GamePreferences.BindingLabel(GameControl.Move);
        return GamePreferences.BindingLabel((GameControl)((int)GameControl.Skill1+"QWER".IndexOf(slot,StringComparison.Ordinal)));
    }
    /// <summary>Swaps internal slot letters for the bound keys. One pass, so a swapped-in "E" is never swapped again.</summary>
    public static string WithCurrentKeys(string text)=>Regex.Replace(text??"",@"\b[QWER]\b",match=>ControlLabel(match.Value));
    public static RewardChoicePresentation For(RunBoons run,RunBoons.Offer offer)
    {
        var view=RunModifierPresentation.For(offer);int rank=RunModifierPresentation.Count(run,offer.Id);
        var model=new RewardChoicePresentation{Id=offer.Id,Name=offer.Title,Scope=view.Scope,Details=view.Description,Context="",Restriction="",Level=rank>0?"NÍVEL "+rank+" → "+(rank+1):"NOVO"};
        if(model.Scope=="Basic")model.Scope="ATAQUE BÁSICO";
        string category=view.Category;
        model.Family=category=="MUTATION"?"TRANSFORMAÇÃO":category=="AUGMENT"?"APRIMORAMENTO":category=="PROTOCOL"?"EFEITO":category=="TECHNIQUE"?"REFORÇO":category=="RESONANCE / DUO"?"FUSÃO":category;
        model.Glyph=category=="MUTATION"?0:category=="PROTOCOL"?1:2;
        if(category=="AUGMENT")model.Glyph=3;
        if(category=="RESONANCE / DUO")model.Glyph=4;
        if(offer.Id==RunBoonOfferCatalog.ExhaustedId){model.Glyph=5;model.Family="CONTINUAR";model.Level="SEM ESCOLHA";}
        string text=Regex.Replace(view.Description??"","<[^>]*>","");
        text=Regex.Replace(text,@"^(?:[QWER]: |TRANSFORMA Q: )","");
        int end=text.IndexOf(". ",StringComparison.Ordinal);if(end>=0)text=text.Substring(0,end+1);
        if(text.Length>100){int cut=text.LastIndexOf(' ',Math.Min(94,text.Length-1));text=text.Substring(0,Math.Max(1,cut))+"…";}
        model.Effect=text;
        if(Regex.IsMatch(view.Scope,@"\b[QWER]\b"))
            model.Scope=(view.Scope=="R"&&GamePreferences.UsesDirectControls?"ESPECIAL · ":"HABILIDADE · ")+Regex.Replace(view.Scope,@"\b[QWER]\b",match=>ControlLabel(match.Value));
        model.Details=WithCurrentKeys(model.Details);
        bool titan=run.WeaponModifiers?.Expansion.Has(TitanicFistsDefinition.Id)==true;
        bool fire=RunModifierPresentation.Count(run,"ignite")>0,frost=RunModifierPresentation.Count(run,"frost")>0;
        if(ProtocolInventory.TryKind(offer.Id,out _))model.Name=offer.Title.Split('•').Last().Trim();
        switch(offer.Id)
        {
            case "mutation_gauntlet_titan_fists":model.Effect="Seus golpes finais lançam tornados de vento.";break;
            case "conductor":
                model.Effect=rank>0?"As descargas pulam para mais alvos e vão mais longe.":"Seus acertos soltam descargas que pulam entre inimigos.";
                model.Restriction="Paredes bloqueiam as descargas.";
                if(titan)model.Context=rank>0?"Seus tornados levam as descargas a mais alvos.":"Seus tornados passam a soltar descargas.";
                else if(fire||frost)model.Context="Seu fogo ou gelo viaja junto nas descargas.";
                break;
            case "detonation":model.Effect=rank>0?"Explosões maiores e mais fortes.":"Inimigos que você mata explodem e ferem quem está perto.";if(titan)model.Context="Quem morre nos seus tornados também explode.";break;
            case "ignite":model.Effect="Seus acertos queimam o alvo por alguns segundos.";break;
            case "frost":model.Effect="Seus acertos podem congelar inimigos pequenos.";model.Restriction="Depende de sorte. Inimigos grandes só ficam lentos.";break;
            case "reactor":model.Effect="Quanto mais forte o golpe, mais forte a queimadura.";model.Restriction=fire?"Vale para a queimadura que já está no alvo.":"Precisa de fogo. Este efeito não dá fogo.";break;
            case "overflow":model.Effect="Acertar um alvo em chamas ou congelado solta uma explosão extra.";model.Restriction="O alvo já precisa estar com fogo ou gelo.";break;
            case "resonance":model.Effect="Fogo e gelo no alvo fortalecem descargas e explosões.";model.Restriction="Precisa de fogo ou gelo, e de descargas ou explosões.";break;
            case "weapon_Piercing":model.Effect="Suas flechas atravessam mais inimigos na mesma linha.";break;
            case "weapon_Ricochet":model.Effect="Suas flechas saltam entre alvos próximos.";break;
            case "weapon_TwinShot":model.Effect="Acrescente flechas ao seu disparo básico.";break;
            case "weapon_EchoThrust":model.Effect="Repita suas estocadas para manter a pressão à distância.";break;
            case "weapon_FlurryEcho":model.Effect="O último golpe da Sequência vira uma rajada de socos.";break;
            case "weapon_AsuraEcho":model.Effect="Os punhos do Asura voltam e acertam de novo quem ainda está de pé.";break;
        }
        if(GauntletContentAuthoring.TryMutation(offer.Id,out var mutation))
            switch(mutation)
            {
                case GauntletMutation.DemolishingAdvance:model.Effect="Atravesse a horda e termine o avanço com um uppercut.";model.Restriction="Paredes param o avanço. Só joga para o alto quando quebra a guarda.";break;
                case GauntletMutation.PressureField:model.Effect="O último golpe deixa no chão uma zona que pulsa dano.";model.Restriction="Os pulsos não enchem o Asura.";break;
                case GauntletMutation.Epicenter:model.Effect="Seus impactos se espalham em círculo ao seu redor.";break;
                case GauntletMutation.CadencedAsura:model.Effect="Solte o Asura em três toques, no seu ritmo.";model.Restriction="0,8 s para o próximo toque. Segurar não conta, e na espera você fica sem proteção.";break;
                case GauntletMutation.EclipseUppercut:model.Effect="O Avanço vira um uppercut que joga o inimigo para o alto ao quebrar a guarda.";model.Restriction="Inimigos grandes não sobem; levam um golpe alternativo.";break;
            }
        switch(offer.Id)
        {
            case GauntletLoudBoons.ChainAdvanceId:model.Effect="Se o Avanço acertar, aperte de novo para saltar ao próximo inimigo (até 2 vezes).";model.Restriction="Você tem 1,5 s depois de cada acerto; errar encerra a cadeia.";break;
            case GauntletLoudBoons.HurricaneId:model.Effect="A Sequência vira um giro de 360°, e você anda enquanto bate.";break;
            case GauntletLoudBoons.MeteorId:model.Effect="Salte até o cursor e caia numa onda de impacto.";model.Restriction="Até 6 m; paredes encurtam o salto.";break;
            case GauntletLoudBoons.MagnetShockId:model.Effect="Puxe os inimigos para perto antes de explodir.";model.Restriction="Pesados, elites e chefes resistem ao puxão.";break;
            case GauntletLoudBoons.AftershocksId:model.Effect="Depois do Abalo vêm mais 2 anéis, cada um maior.";break;
            case GauntletLoudBoons.LightningTrailId:model.Effect="O caminho do Avanço fica eletrificado por 2 s.";break;
            case GauntletLoudBoons.ColossalFistId:model.Effect="Depois do soco do Asura, um punho gigante cai no alvo principal.";break;
            case GauntletLoudBoons.DoubleDashId:model.Effect="Ganhe uma segunda carga de esquiva.";break;
            case GauntletLoudBoons.BlastDashId:model.Effect="O fim da esquiva solta um anel que empurra os inimigos.";break;
            case GauntletLoudBoons.FightRhythmId:model.Effect="Cada soco básico que acerta adianta a próxima esquiva.";break;
            case GauntletLoudBoons.PhantomStepId:model.Effect="Atravesse inimigos com a esquiva para marcar; o próximo soco neles é crítico.";break;
        }
        if(GauntletLoudBoons.IsDashBoon(offer.Id)){model.Scope="ESQUIVA";model.Restriction=string.IsNullOrEmpty(model.Restriction)?"Até 2 boons de esquiva por run.":model.Restriction;}
        if(offer.Id==GauntletExpansionCatalog.EchoingFistId){model.Effect="Se o golpe final acertar, um soco ecoa no mesmo lugar logo depois.";model.Restriction="Só o golpe final ecoa, e só quando acerta.";}
        if(offer.Id==GauntletExpansionCatalog.TemporalEchoId){model.Effect="O último golpe da habilidade se repete logo depois, no mesmo lugar.";}
        if(offer.Id==GauntletExpansionCatalog.PerfectRhythmId){model.Effect="Acerte o ritmo e a terceira salva abre uma onda no alvo principal.";model.Restriction="Precisa do Asura Cadenciado.";}
        switch(offer.Id)
        {
            case GauntletFusions.TitanicStormId:model.Effect="Raios saltam entre inimigos e cada abate explode.";model.Restriction="Exige Punhos Titânicos e outra transformação.";break;
            case GauntletFusions.MeteorRainId:model.Effect="Cada Avanço deixa uma cratera em chamas; o Abalo Aéreo chama meteoros sobre elas.";model.Restriction="Exige Avanço em Cadeia e Abalo Aéreo.";break;
            case GauntletFusions.FireTornadoId:model.Effect="O fim do Furacão deixa um tornado de fogo girando por 3 s.";model.Restriction="Exige Furacão e Réplicas.";break;
            case GauntletFusions.CycloneEyeId:model.Effect="O Furacão puxa e congela; no fim, os congelados estilhaçam.";model.Restriction="Exige Furacão e Abalo Magnético. Alvos resistentes só desaceleram.";break;
            case GauntletFusions.FrozenHuntId:model.Effect="A esquiva congela quem atravessa; a Cadeia caça os congelados.";model.Restriction="Exige Passo Fantasma e Avanço em Cadeia.";break;
            case GauntletFusions.JudgementFistId:model.Effect="O punho gigante solta um raio que salta entre até 5 inimigos.";model.Restriction="Exige Punho Colossal e Réplicas.";break;
            case GauntletFusions.LiveFenceId:model.Effect="A esquiva deixa rastro elétrico e liga cada rastro ao anterior.";model.Restriction="Exige Rastro Elétrico e Esquiva Explosiva.";break;
        }
        if(GauntletFusions.IsFusion(offer.Id))model.Scope="FUSÃO";
        if(offer.Id==GauntletExpansionCatalog.TitanFallId){model.Effect="Antes da onda da queda, um cruzado desce sobre o alvo marcado.";model.Restriction="Exige Uppercut Catapulta e Queda Violenta.";}
        switch(offer.Id)
        {
            case SpearBoonCatalog.HorizonId:model.Effect="Troque o avanço por uma estocada que deixa uma linha detonável.";model.Restriction="A habilidade de hastes nativa detona a linha. Não avança.";break;
            case SpearBoonCatalog.SiegeId:model.Effect="Plante hastes que pulsam por contato ou pela trajetória da lança.";break;
            case SpearBoonCatalog.OrbitId:model.Effect="Faça a lança orbitar uma posição e voltar pelo campo de batalha.";model.Restriction="Antecipar o retorno perde passagens; paredes interrompem a rota.";break;
            case SpearBoonCatalog.ReturnMarkId:model.Effect="Acertar o mesmo alvo na ida e na volta detona uma marca.";model.Restriction="Exige Órbita do Dragão adquirida.";break;
            case SpearBoonCatalog.MoonEchoId:model.Effect="O retorno da órbita deixa um último corte ecoando.";model.Restriction="Exige Órbita do Dragão adquirida.";break;
            case SpearBoonCatalog.ReturnLineId:model.Effect="Consuma a marca de ida e volta para fortalecer sua detonação.";model.Restriction="Exige Órbita e Marca de Retorno adquiridas.";break;
            case BowBoonCatalog.HuntingBondId:model.Effect="Sele o alvo para orientar suas próximas flechas dentro do cone de mira.";model.Restriction="Perde a dispersão. Exige cone, alcance e visão.";break;
            case BowBoonCatalog.JudgmentArrowId:model.Effect="Carregue uma flecha para perfurar a linha inimiga.";model.Restriction="Parado ao carregar; dash ou dano interrompem sem reembolso.";break;
            case BowBoonCatalog.MineGardenId:model.Effect="Prepare minas que detonam quando inimigos se aproximam.";model.Restriction="Substitui o leque e o recuo; replantar remove as minas anteriores.";break;
            case BowBoonCatalog.PredatorSealId:model.Effect="Marque com flechas para acionar suas minas de mais longe.";model.Restriction="Exige Jardim de Minas adquirido.";break;
            case BowBoonCatalog.CuttingReturnId:model.Effect="Sua flecha plenamente carregada retorna pelo caminho percorrido.";model.Restriction="Exige Flecha do Juízo adquirida; sólidos encerram o tiro.";break;
            case BowBoonCatalog.EclipseArcherId:model.Effect="Concentre o disparo carregado num corredor contra o alvo selado.";model.Restriction="Exige Vínculo e Flecha do Juízo compatíveis.";break;
            case BowBoonCatalog.HuntingDetonatorId:model.Effect="Uma flecha no alvo marcado pode detonar uma mina armada.";model.Restriction="Exige minas e selo adquiridos; respeita visão.";break;
        }
        // The detailed source remains available. Never infer an active partner from co-offers.
        if(view.IsRewrite)model.Restriction="Substitui a forma atual de "+model.Scope+". "+model.Restriction;
        return model;
    }
}
