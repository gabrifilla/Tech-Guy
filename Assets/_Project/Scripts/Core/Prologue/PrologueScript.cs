/// <summary>
/// Prólogo narrativo (Etapa 4c, 13/11/2026): every line the player reads, in one place, so the developer can rewrite
/// the voice without touching the flow. Source: Docs/plano/ROTEIRO_PROLOGO.md. First draft; the voice belongs to him.
/// </summary>
public static class PrologueScript
{
    public const string Dante = "Dante";
    public const string Ico = "Ico";
    public const string Eraser = "???";

    /// <summary>One line of a conversation. Speaker null = narration card.</summary>
    public readonly struct Line
    {
        public readonly string Speaker, Text;
        public Line(string speaker, string text) { Speaker = speaker; Text = text; }
    }

    /// <summary>Cena 0: real-world panels. Each panel is a caption under a drawn placeholder.</summary>
    public static readonly string[] CrunchPanels =
    {
        "03:47. O editor ainda aberto. build_0347: 214 erros.",
        "Três copos de café. Um post-it: \"DEMO SEXTA!!\"",
        "Na pasta do projeto, um arquivo esquecido: NPC_desconhecido (TODO).",
        "Dante: \"Só mais esse bug. Depois eu durmo.\"",
        "Ninguém viu quando ele desmaiou. Nem ele.",
    };

    // Cena 1 — Despertar no build quebrado. Barks fired by proximity.
    public const string WakeUp = "…Onde eu tô?";
    public const string MagentaWall = "Textura faltando?! Eu jurava que tinha corrigido essa.";
    public const string SpawnLabel = "Espera. Essa sala é minha. Eu fiz esse layout semana passada.";
    public const string BrokenFloor = "Isso não devia estar aberto. Eu nunca terminei essa parte.";

    // Cena 2 — Sem arma.
    public const string FirstThreat = "Eles não parecem amigáveis. E eu não tenho nada pra bater neles.";
    public const string AfterDash = "Ok. Isso eu programei. O dash funciona… ufa. Pelo menos isso funciona.";
    public const string FindExit = "Tem uma luz ali do lado. Qualquer lugar é melhor que aqui.";

    // Cena 3 — O objeto.
    public const string NearObject = "Isso eu não fiz. Tenho certeza que isso eu não fiz.";
    public static readonly string[] FusionFlashes = { "JAB", "DIRETO", "UPPERCUT" };
    /// <summary>Pain beat (playtest 13/11): the fusion has to hurt on screen before Ico jokes about it.</summary>
    public static readonly string[] PainShouts = { "AAAH—", "MEU BRAÇO!", "PARA! PARA!" };
    /// <summary>Speaker shown for the gauntlet before she says her name. Her eye flashes on every one of her lines.</summary>
    public const string IcoUnnamed = "??? (na sua mão)";
    public static readonly Line[] FusionTalk =
    {
        new Line(Dante, "…Ah… ah… O que… o que é isso grudado no meu braço?!"),
        new Line(IcoUnnamed, "…Ai. Isso doeu em você ou em mim? Acho que nós dois. Ótimo começo."),
        new Line(Dante, "Você… fala?"),
        new Line(IcoUnnamed, "Falo, soco e julgo. Nessa ordem, normalmente."),
        new Line(Ico, "Eu sou a Ico. Sim, a manopla. Não pergunta de onde eu vim, eu também não sei. E você?"),
        new Line(Dante, "Dante. Eu… acho que eu fiz este lugar."),
        new Line(Ico, "Então foi você que deixou o chão cheio de buraco. Que beleza. Tem gente lá fora querendo te desmontar na porrada, Dante."),
        new Line(Ico, "E agora você sabe boxe. De nada."),
    };

    // Cena 4 — Primeira luta (barks; the game keeps running).
    public const string Wave1Start = "Jab, direto, uppercut. Igual no saco de pancada, só que esse saco bate de volta.";
    public const string Wave1Done = "Viu? Você tem talento. Ou eu tenho. Vamos dividir o crédito: 90 pra mim.";
    public const string SkillAdvance = "Aquele ali tá longe? Então vai até ele. Com força.";
    public const string SkillFlurry = "Agora ele tá perto. Não deixa ele respirar.";
    public const string SkillShock = "Cercado? Empurra todo mundo de uma vez.";
    public const string SkillReminder = "Tô esperando. Aquele botão não morde.";
    public const string HeavyArrives = "Esse é dos grandes. Olha o chão quando ele levantar o braço.";
    public const string HeavyTelegraph = "Tá vendo o chão brilhando? Isso é um \"sai daí\" universal.";
    public const string HeavyHit = "…Eu avisei. Com cores e tudo.";
    public const string AsuraReady = "Tá sentindo isso? Sou eu, cheia. Solta tudo no grandão.";
    public static readonly Line[] AfterFight =
    {
        new Line(Dante, "Eu… fiz isso?"),
        new Line(Ico, "Nós fizemos. Eu fiz a parte difícil."),
    };

    // Cena 5 — O apagador e a saída.
    public static readonly Line[] EraserTalk =
    {
        new Line(Eraser, "Mais um arquivo que não devia existir."),
        new Line(Ico, "Eu não sei o que é isso. E não quero saber de perto. CORRE."),
    };
    public const string RunBark = "Não olha pra trás! Quer dizer, olha, mas corre enquanto olha!";
    public const string PortalQuestion = "Pra onde isso leva?";
    public const string PortalAnswer = "Pra longe daqui. É a melhor oferta do dia.";

    // Cena 6 — Chegada ao Nexus (played by the Nexus on arrival).
    public static readonly Line[] NexusArrival =
    {
        new Line(Ico, "Silêncio. Nada tentando me socar. Acho que é aqui que a gente respira."),
        new Line(Dante, "Isso é o Nexus. Era pra ser o hub do jogo. Eu desenhei isso num guardanapo."),
        new Line(Ico, "Então você é o culpado disso tudo?"),
        new Line(Dante, "…Talvez. Eu desmaiei trabalhando. Acho que ainda estou lá, dormindo na mesa."),
        new Line(Ico, "Então a gente acha o caminho pra você acordar. E pra eu descobrir o que eu sou."),
        new Line(Ico, "Aqueles portais levam pra outros pedaços desse mundo. Cada um puxa pra um lugar que eu quase reconheço."),
        new Line(Ico, "Primeiro passo: entrar ali e não morrer. Segundo passo: a gente vê."),
    };

    // Objectives (top of the screen). {0} is replaced by the current binding label.
    public const string ObjectiveExplore = "Explore. [{0}] mover · [mouse] mirar";
    public const string ObjectiveDash = "Fuja! [{0}] esquivar";
    public const string ObjectiveFindLight = "Procure uma saída: a luz a oeste";
    public const string ObjectiveTouch = "[{0}] tocar o objeto";
    public const string ObjectiveBasic = "[{0}] golpe básico · repita para o combo";
    public const string ObjectiveSkill = "[{0}] habilidade";
    public const string ObjectiveHeavy = "Derrote o grandão. Saia do chão marcado";
    public const string ObjectiveAsura = "[{0}] Asura";
    public const string ObjectiveRun = "Corra até o portal!";
}
