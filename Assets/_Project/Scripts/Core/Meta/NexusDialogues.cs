using System;
using System.Collections.Generic;

/// <summary>
/// Fase 1c texts (first draft written on 12/11/2026 for the developer to revise; the voice belongs to him).
/// Ico: smug and sarcastic, but supportive. The Desconhecido: an NPC the protagonist started and never finished —
/// the player knows it, he does not. Each gift handed over plays the next conversation, once.
/// Keys are persisted in <see cref="MetaProgressProfile.seenDialogues"/> — never rename.
/// </summary>
public static class NexusDialogues
{
    /// <summary>A line that starts with this is spoken by Dante; every other line belongs to the NPC of the conversation.</summary>
    public const string DantePrefix = "Dante: ";

    /// <summary>Key of Ico's conversation after she has received <paramref name="giftsGiven"/> gifts (0 = the free first talk).</summary>
    public static string IcoKey(int giftsGiven) => "ico.presente." + giftsGiven;
    public static string UnknownKey(int giftsGiven) => "desconhecido.presente." + giftsGiven;

    private static readonly string[][] IcoLines =
    {
        // 0 — level 1, free: first conversation. Since the prologue (13/11/2026) she has already introduced herself,
        // so this is a follow-up to the first runs, not an introduction. Key unchanged (saved in the profile).
        new[]
        {
            "Ah, então você resolveu parar pra conversar. Milagre, Dante.",
            "Dante: Eu parei pra respirar. A conversa veio junto.",
            "Aquela coisa que apagou o chão atrás da gente… ainda não sei o que é. Mas sei que não gosta de você.",
            "Dante: Entra na fila. Atrás dos testadores.",
            "Não faço ideia de como vim parar aqui. Você também não. Formamos uma bela dupla de perdidos.",
            "Se achar alguma coisa esquisita e brilhante lá fora, traz pra mim. Eu gosto de coisas esquisitas. Olha com quem eu ando.",
            "Dante: Você mora no meu braço. Tecnicamente, quem anda sou eu.",
        },
        // 1 — level 2.
        new[]
        {
            "Isso é… pra mim? Nossa, que emoção. Tô até chorando… *snif*… ah, é, eu nem consigo. Deixa pra lá. …Mas valeu. Sério.",
            "Dante: De nada. Vi um negócio esquisito e lembrei de você.",
            "Dá pra sentir alguma coisa aí dentro. Parece um pedaço de memória que alguém esqueceu de apagar.",
            "Dante: Esquecer coisa dentro do projeto é meio que a minha especialidade.",
            "Toma, fica com a minha Faixa de Sparring. E eu lembrei de um golpe que estava guardando pra depois. Depois chegou.",
        },
        // 2 — level 3.
        new[]
        {
            "Outro? Você está me mimando. Continue.",
            "Dante: Não se acostuma. O orçamento deste projeto é zero.",
            "Sabe o que me incomoda? Eu sei lutar boxe, mas não lembro de ter aprendido. É como se alguém tivesse escrito isso em mim.",
            "Dante: Se alguém escreveu, não fui eu. De você eu ia lembrar.",
            "…Enfim. Mais um truque novo pra você. Tenta não errar.",
        },
        // 3 — halfway to level 4.
        new[]
        {
            "Guardei. Ainda não é o bastante pra abrir o que eu estou tentando abrir, mas chega perto.",
            "Dante: E o que você está tentando abrir?",
            "Traz mais um e eu te mostro uma coisa.",
            "Dante: Gancho de fim de episódio. Na cara dura.",
        },
        // 4 — level 4 (the homage: a castle, and someone led by the hand).
        new[]
        {
            "Pronto. Lembrei de uma coisa: um castelo enorme, um lugar de onde ninguém saía sozinho.",
            "Dante: Castelo? Eu nunca fiz castelo nenhum.",
            "Alguém me levava pela mão o caminho inteiro. Não sei se era eu que segurava ou se era eu a segurada.",
            "Deve ser por isso que eu grudei na sua. Hábito.",
            "Dante: Pode continuar segurando. Eu já parei de reclamar.",
            "Fica com o Protetor Bucal. Você apanha bastante; pelo menos apanhe com estilo.",
        },
        // 5 — halfway to level 5.
        new[]
        {
            "Mais um. Você percebeu que não precisava, né? Eu já ia continuar aqui de qualquer jeito.",
            "Dante: Percebi. Trouxe mesmo assim.",
            "Falta pouco pra eu te dar a melhor coisa que eu tenho.",
            "Dante: Ué. A melhor coisa não era você?",
        },
        // 6 — level 5, signature artifact.
        new[]
        {
            "Tá bom. Chega de enrolar.",
            "Dante: Você, séria? Agora eu fiquei com medo.",
            "Eu não sei se a gente volta pra casa. Nem sei se a minha casa é a mesma que a sua.",
            "Dante: Então a gente acha as duas.",
            "Mas enquanto você estiver de pé, eu estou de pé. E se você cair… eu te levanto. Uma vez. Não abusa.",
            "Fica com o Segundo Round. Era meu, então cuida direito. Eu moro no seu braço, eu vou saber.",
            "Dante: Pode deixar. Eu cuido dos dois.",
        },
    };

    private static readonly string[][] UnknownLines =
    {
        // 0 — Nexus, first talk (opens the terminal).
        new[]
        {
            "Religuei este terminal. Ele transforma Fragmentos em melhorias. Não me pergunte como eu sei mexer nisso.",
            "Dante: Nem ia perguntar. Eu também mexo em muita coisa sem saber como.",
            "Pode me chamar de Desconhecido. Eu acho. É o que está escrito onde devia estar o meu nome… ou será que esse é o nome?",
            "Dante: Desconhecido. …É. Por enquanto, serve.",
            "Se encontrar um daqueles objetos raros lá fora, eu aceito. Eles me… completam um pouco.",
            "Dante: Se eu achar, é seu. Acho justo.",
        },
        // 1 — first layer: a taste. Hands over the Anzol da Sorte.
        new[]
        {
            "Isso… encaixou em algum lugar. Lembrei de uma coisa: eu gostava de pescar. Ou alguém decidiu que eu ia gostar.",
            "Dante: Se alguém decidiu, espero que tenha sido num dia bom.",
            "Fica com este anzol. Tem um lago que aparece às vezes entre as salas. Com ele, a sorte morde mais.",
        },
        // 2 — second layer: a function.
        new[]
        {
            "Mais um pedaço. Agora eu sei o que eu era pra ser: um guia. Eu devia explicar este mundo pra quem chegasse.",
            "Dante: Um guia me faria bem. Eu cheguei aqui sem manual.",
            "O problema é que metade das minhas explicações está em branco. Os universos estão se misturando, isso eu sei. O porquê ficou sem preencher.",
            "Dante: Devem ter deixado pra depois. Acontece muito. …Me disseram.",
        },
        // 3 — third layer: a feeling about the author.
        new[]
        {
            "Engraçado. Com este aqui veio uma sensação: a de que alguém me fazia com cuidado e parou no meio.",
            "Dante: Vai ver ele ainda pretendia voltar.",
            "Não parece abandono. Parece que o autor caiu no sono em cima do teclado.",
            "Dante: …",
            "…Você faz uma cara estranha quando eu falo isso. Deixa pra lá. Obrigado por me terminar um pouco.",
            "Dante: De nada. Ainda falta um pedaço. A gente chega lá.",
        },
    };

    // "Conversar" (Etapa 4b): a chat without a gift. Each entry is { their line, Dante's reply }; one is picked at random, a few open with the bond.
    private static readonly string[][] IcoChat =
    {
        new[] { "De novo você? Eu estava quase sentindo sua falta. Quase.",
                "Dante: Ico, você passa o dia inteiro no meu braço." },
        new[] { "Dica de quem mora no seu braço: desvia antes de apanhar. Funciona melhor nessa ordem.",
                "Dante: Anotado. Na próxima eu testo nessa ordem." },
        new[] { "Se aparecer um lago calmo no meio do caminho, pesca. Às vezes vem coisa boa. Às vezes vem peixe.",
                "Dante: Parar cinco minutos já seria coisa boa." },
        new[] { "Aquele sujeito do terminal me dá arrepios. E eu nem tenho pele.",
                "Dante: Dá um desconto. Ele ainda está… se encontrando." },
        new[] { "Eu conto os seus socos, sabia? Não te digo o número pra você não ficar convencido.",
                "Dante: Então é um número bom. Pronto, já fiquei convencido." },
    };
    private static readonly string[][] IcoChatClose =
    {
        new[] { "Sabe que eu já não me imagino em outro braço? Não espalha.",
                "Dante: Fica entre nós. Eu também ia estranhar o braço vazio." },
        new[] { "Quando a gente sair daqui, você me deve um descanso. Uma prateleira bonita. Com vista.",
                "Dante: Do lado do meu monitor. A vista é um post-it, mas é toda sua." },
    };
    private static readonly string[][] UnknownChat =
    {
        new[] { "Eu fico aqui. É o que eu sei fazer por enquanto.",
                "Dante: Já ajuda. É bom ter alguém aqui quando eu volto." },
        new[] { "Tem horas em que eu abro a boca e a frase não vem. Como se faltasse o resto do arquivo.",
                "Dante: Comigo é às três da manhã. Uma hora o resto aparece." },
        new[] { "Os Fragmentos que você traz têm um cheiro familiar. Não sei de onde.",
                "Dante: Café frio e madrugada, provavelmente." },
    };
    private static readonly string[][] UnknownChatLayered =
    {
        new[] { "Hoje eu acordei sabendo uma palavra nova. Não vou gastar ela agora.",
                "Dante: Guarda pra uma hora boa. Depois me conta qual é." },
        new[] { "Ontem eu reparei que não tenho sobrenome. Antes eu nem sentia falta.",
                "Dante: A gente pensa num bom. Com calma, dessa vez." },
    };

    /// <summary>A single chat line from Ico; the closer lines join the pool from bond level 3.</summary>
    public static string IcoChatLine(int level, double roll) => Chat(IcoChat, level >= 3 ? IcoChatClose : null, roll)[0];
    /// <summary>A single chat line from the Desconhecido; he has more to say once at least one layer is back.</summary>
    public static string UnknownChatLine(int layers, double roll) => Chat(UnknownChat, layers >= 1 ? UnknownChatLayered : null, roll)[0];

    /// <summary>The same pick as <see cref="IcoChatLine"/> for the same roll, followed by Dante's reply.</summary>
    public static IReadOnlyList<string> IcoChatExchange(int level, double roll) => Chat(IcoChat, level >= 3 ? IcoChatClose : null, roll);
    /// <summary>The same pick as <see cref="UnknownChatLine"/> for the same roll, followed by Dante's reply.</summary>
    public static IReadOnlyList<string> UnknownChatExchange(int layers, double roll) => Chat(UnknownChat, layers >= 1 ? UnknownChatLayered : null, roll);

    private static string[] Chat(string[][] basePool, string[][] extra, double roll)
    {
        int count = basePool.Length + (extra?.Length ?? 0);
        int index = Math.Min(count - 1, Math.Max(0, (int)(roll * count)));
        return index < basePool.Length ? basePool[index] : extra[index - basePool.Length];
    }

    public static IReadOnlyList<string> Ico(int giftsGiven) => Pick(IcoLines, giftsGiven);
    public static IReadOnlyList<string> Unknown(int giftsGiven) => Pick(UnknownLines, giftsGiven);

    private static IReadOnlyList<string> Pick(string[][] table, int index) =>
        index >= 0 && index < table.Length ? table[index] : Array.Empty<string>();

    /// <summary>One line the Desconhecido's "file" shows per revealed layer (weapon-card style summary).</summary>
    public static string UnknownLayerSummary(int layers)
    {
        switch (layers)
        {
            case 0: return "Um personagem sem ficha. Só o nome provisório.";
            case 1: return "Gosta de pescar. Ou foi feito para gostar.";
            case 2: return "Era para ser um guia deste mundo.";
            default: return "Alguém o fazia com cuidado, e parou no meio.";
        }
    }
}
