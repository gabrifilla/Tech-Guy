# Tech Guy — STATUS

**Atualizado:** 21/12/2026 (trabalho de novembro junto com a limpeza) · **Branch:** `gameplayOverhaul` · **Fase atual:** Etapa 5N (Nexus em 5 salas pintadas) feita em 15/11/2026, aguardando playtest. Também aguardam playtest: 5b (fusões), 5c (eventos nos corredores), 5d.1 (Maestro) e 5e (loja e desafio). Próxima: Etapa 5f (Golpes). Os avisos "sem commit" nas seções abaixo são da época: tudo foi commitado até 21/12/2026. ([plano](plano/TECH_GUY_PLANO_RESET_DE_LOOP.md))

> Ponto de entrada único.

## Menu, HUD e conversas novos (24/12/2026): no jogo, esperando o playtest
- **Menu:** cena 3D com Dante à mesa e o monitor se desfazendo; ele muda de pose em Configurações e Controles e é puxado para dentro da tela ao entrar no jogo (qualquer tecla pula).
- **HUD:** vida em escamas em cima à esquerda, golpes embaixo à direita, Asura cerca de 30% maior. **Conversas do Nexus:** retratos de Dante, Ico e Desconhecido, com respostas novas do Dante. **Na luta:** fala curta da Ico no canto, sem pausar.
- **Corrigido:** pausar durante a travadinha de impacto podia deixar o jogo congelado.
- **Verificado:** compila; testes focados do HUD, conversas, pausa e menu passaram; páginas, entrada e chegada ao Nexus em Play. **Não verificado:** prólogo inteiro, controle, HUD com Lança/Arco.
- **Dante novo no jogo:** aplicado no Nexus, no Universo 1, no prólogo e no NexusLobby (`DanteVisual`), esperando o desenvolvedor ver. Desfazer: menu `Tech Guy/Arte/Dante novo nas cenas de jogo/Desfazer`. O modelo antigo segue guardado; o build `Builds/TechGuy_2026-12-24b` já tem a troca. Contorno lilás só na silhueta (`Dante_Corpo_Jogo`, `Dante_Ico_Jogo`) para achar o Dante na sala cheia; Asura conferido com o modelo novo. **Falta:** Asura segue de punho fechado. A fala do Desconhecido preso segue no estilo antigo.
- **Contorno do Dante (25/12/2026):** agora é opção, desligada por padrão, em Configurações > Vídeo e na pausa (Controles e tela). Desligado, volta o traço fino e escuro; vale também no noir. Conferido no Editor no Universo 1 e no noir; falta o desenvolvedor ver e um build novo.

## Onde estamos
- **Combate base:** divertido, segundo o desenvolvedor. A Manopla é a única arma em foco.
- **Run (26/12/2026):** `Nexus → Universo 1 → noir → Nexus`, em uma run só, na cena FirstSector. O portal do boss do Universo 1 escurece a tela e monta o noir sorteado; vida, cartas, Golpes, Asura, moedas e estatísticas continuam. No noir, cada luta comum dá carta e a sala sem luta cura 35%. Vencer o Acendedor mostra "UNIVERSO 2 CONCLUÍDO" e abre o portal do Nexus. Ainda sem loja, desafio nem bônus de elite no noir. F9 (só Editor e Development) leva ao boss do universo atual. Código em `ProgressionDirector.Noir.cs` e `NoirUniverse.cs`. Testes PlayMode `RunTwoUniversesPlayModeTests` 3/3 (run inteira, morte e abandono); passagem com quadro de até 1,5 s, no escuro. Sem run jogada à mão. No Universo 1: Boss morto → hit-stop curto + inimigos e perigos restantes da sala removidos → faixa "UNIVERSO 1 CONCLUÍDO" (~2,5 s) → portal (o jogador entra quando quiser) → resultado "VITÓRIA" no Nexus.
- **Meta-progressão:** `MetaProgress` v2 (JSON em `Application.persistentDataPath`, migra o v1 sozinho). Fragmentos de Dados: drops de inimigos (mesmas taxas das moedas), +1 por sala de combate vencida, +2 por elite, +10 na morte do boss (revisado em 10/11); ficam na morte e no abandono. Vitória e universo concluído contam na morte do boss. NPC "Desconhecido" (placeholder) resgatável no Universo 1 abre o terminal do Nexus com 6 melhorias: Vida reforçada 20, Reroll 40, Sala limpa 50, Reparo reforçado 60, Rolagem extra 75, Quarta opção 90 (total 335). "Oferta inicial" foi retirada; quem a possuía recebe 65 de volta ao carregar o perfil. Arco e Lança bloqueados até a Fase 1d. O saldo antigo de moedas (`TechGuy.Currency.Coins`) é legado e não é usado.

## Jogável agora (o que testar)
| O quê | Como |
|---|---|
| Prólogo narrativo (13/11) | MainMenu → **Repetir prólogo** (ou primeira vez) → cena `Prologue` → Nexus com a conversa de chegada. Abrir a cena `Prologue` direto no Editor também funciona |
| Run completa com a Manopla | MainMenu → Nexus → portal First Sector → boss → faixa → portal → resultado "VITÓRIA" |
| Fragmentos, NPC e terminal | Run 1: NPC preso (âmbar) na 2ª sala de combate desde o começo da luta, falando; destrava (ciano) ao vencer a sala; libertar cura 30%. Depois, na 1ª sala. No Nexus, a primeira conversa toca uma vez; depois o G abre o terminal direto |
| Atalho do boss (Editor/Development) | Na escolha de rota do FirstSector, **F9** limpa as salas pela política real e entra na sala do boss |
| Tela nova de escolha de habilidades (23/12) | Qualquer sala de combate |
| Combo protegido | Titanic Fists → Conductor → Detonation |
| Escolha de passagem pelas portas (10/11) | Sem menu: ao concluir a sala, cada porta mostra o ícone/recompensa da sala seguinte (número 1/2, cadeado no Boss sem Mutation); **encostar** na porta confirma. A faixa de percurso aparece no canto superior esquerdo só nesse momento (você → 3 salas; bifurcação com os dois ramos até reencontrarem) com a dica "Encoste em uma porta para seguir". O toque só vale depois de se afastar das portas uma vez |

## Tela de escolha de habilidades (23/12/2026) — no jogo, aguardando playtest
- **O que é:** silhueta do Dante com a Ico para cima, uma escama por carta, textos curtos e **Tab** para detalhes (valores por nível e combinações). Substitui a C05 em toda escolha de carta. Ofertas, sorteio, IDs e save iguais.
- **Desenhos das cartas (24/12):** 27 pintados no jogo (Punho Colossal, Furacão, Abalo Magnético, Avanço em Cadeia, Rastro Elétrico, Uppercut Catapulta, Queda Violenta, Sequência Estendida, Abalo Aéreo, Réplicas, Asura Cadenciado, Bis do Asura, Timing Perfeito, Catapulta Violenta, Punhos Titânicos, Detonação, as quatro da esquiva, Tempestade Titânica, Abalo em Cadeia, Furacão em Brasa, Furacão Magnético, Cadeia Fantasma, Réplica Colossal, Ringue Elétrico). Origem e recorte em `SourceArt/UI/CartasDesenhos/LEIA.txt`.
- **Controles:** clique escolhe direto; setas ou W/S e Enter; 1 a 4 só focam; R troca as opções quando há troca; Backspace decide depois.
- **Verificado:** compila; EditMode 5/5; PlayMode 2/2 (duas runs completas do Nexus ao boss); capturas em 1920x1080 com 3 e 4 cartas e em 1160x600. **Não verificado:** clique, controle, pausa com a tela aberta e ultrawide.
- **Falta:** O código da C05 sai depois da aprovação jogando.
- **Fonte:** Rubik (OFL, licença junto do arquivo), em `Resources/UI/Habilidades`.

## Dante novo (23/12/2026) — em cena de teste, fora do jogo
- **Como abrir:** menu **Tech Guy ▸ Protótipo ▸ Dante novo ▸ Abrir cena de teste** e Play. **1** troca entre o novo e o atual, **2** repõe inimigos, **3** limpa. O personagem do jogo não mudou.
- **Verificado:** esqueleto e avatar compatíveis, sem deformação feia parado, correndo e nos socos; 50.210 triângulos e 2 materiais, contra 102.439 e 6. Golpes disparados por script; ninguém jogou.
- **Material clareado (23/12/2026):** rosto visível nos dois pisos e jaqueta ainda preta. Falta encurtar o cabo do braço, que sobra com o cotovelo dobrado.

## Animações da Manopla (23/12/2026) — no jogo, aguardando playtest
- **O que mudou:** jab (esquerda), cruzado, uppercut no terceiro golpe e Abalo com o punho no chão. Valem para o Dante atual também. Clipes em `Art/Characters/Dante/Animacoes`, fonte em `SourceArt/Characters/TechGuy/Animacoes_Manopla`.
- **Medido na cena de teste:** com o passo ligado, os três socos encostam no Grunt a 1,7 m no quadro do dano. PlayMode 5/5; golpes disparados por script.
- **Pontos fracos:** um quadro da pose antiga aparece entre um soco e outro; com o inimigo colado o punho o atravessa; o pé da frente arrasta na volta. Avanço, Sequência e o primeiro golpe do Abalo ainda usam os clipes antigos.
- **Não usar** o menu "Build Skill Animation Library": ele apaga a entrada do uppercut.

## Etapa 5f.2 — os três Golpes como cartas da run (25/12/2026) — aguardando playtest

- **O que é:** Peso-Pesado, Soco de Ar e Carga Plantada entram nas recompensas de reforço, sem ocupar espaço. **Rajada de Ar** (punho em todo soco básico) só aparece depois do Soco de Ar. A força da Carga não mudou: as sinergias já a aumentam.
- **Sinergias:** Abalo Magnético junta o grupo e a cadeia pega todos; Furacão planta 3 em volta; Avanço em Cadeia planta 2 por salto; Tempestade Titânica faz a explosão conduzir raio; Esquiva Explosiva detona na hora as cargas de quem atinge. O tornado do Titanic tem prioridade: no 3º soco, os Golpes dão dano, mas não gastam a propagação dele.
- **Como jogar:** **Tech Guy ▸ Playtest ▸ Golpes na run**, marcar as cartas e entrar numa run pelo Nexus. Vale até fechar o Editor, e a run grava no save normalmente.
- **Verificado:** 12 testes focados, uma vez, todos passaram. Em Play no Universo 1, com inimigos posicionados e golpes por script: cartas entram, os cinco ataques disparam, detonação pela esquiva, limpeza ao fim da sala e na morte, save intacto.
- **Não verificado:** sensação, Peso-Pesado, Rajada e Avanço em Cadeia numa run real, noir, boss e build. **Risco no build:** a variante com instancing de `IcoScale.shader` pode ser removida e sumir com as escamas.
- **Falta:** desenhos próprios das 4 cartas (usam emprestados), desbloqueio por conquista, níveis e o resto da lista. A cena da 5f.1 usa o mesmo código da run e sai quando os Golpes forem aprovados.

## Etapa 5f.1 — teste de 3 Golpes (24/12/2026) — jogado em 25/12, ajuste do Soco de Ar para rejogar
- **Retorno do Gabriel (25/12/2026):** gostou muito dos três. Soco de Ar em todo soco básico polui a tela: isso tem de vir de um modificador conquistado. Agora o normal solta só no 3º soco, e o reforçado em todos (tecla 2 alterna desligado, normal e reforçado). Carga Plantada está fraca: balancear depois.
- **O que é:** protótipo descartável, só no Editor: **Tech Guy ▸ Protótipo ▸ Golpes ▸ Jogar teste**. Teclas 1 Peso-Pesado, 2 Soco de Ar, 3 Carga Plantada, 4 enche o Asura, 5 repõe os 15 inimigos. Fora das cartas, das runs, do build e do save.
- **Regra:** Peso-Pesado dá 1,5x de dano, é mais lento e empurra; Soco de Ar solta um punho que atravessa (8 no Asura); Carga Plantada explode em 0,9 s e detona as vizinhas (no Asura, de dentro para fora). Combinam por ordem fixa, sem código por dupla. Teto de 32 acertos extras por ataque; nada extra carrega o Asura nem a recarga. Números em `Scripts/Prototypes/Golpes` ▸ `GolpesTuning.asset`.
- **Conferido:** testes 3/3; save e PlayerPrefs iguais depois de sair e morrer; pausa, morte, reposição e desligar não deixam nada preso; 15 inimigos com os três ligados: 6,4 ms de média no Editor (6,0 sem nenhum).
- **Problema visual conhecido:** com os três ligados e Dante cercado, o soco básico vira uma massa roxa, e inimigos e avisos curtos se leem mal. Ajustar depois do playtest.
- **Na 5f.2:** o código dos Golpes foi para `Scripts/Abilities/Weapon/Golpes`; em `Scripts/Prototypes/Golpes` ficou só a cena de teste. `GolpesSave` e `GolpesSaveGuard` também protegem as cenas do noir: não apagar junto.

## Universo noir — cena de teste (24/12/2026, ajustada em 25/12) — aguardando novo playtest
- **O que é:** o design aprovado em 22/12 numa cena separada, só no Editor: **Tech Guy ▸ Protótipo ▸ Noir ▸ Jogar teste**. Fora das runs, do build e do save. Adiantado a pedido do desenvolvedor; a ordem das etapas não mudou.
- **Teclas:** 1 fio na poça, 2 blecaute, 3 bonde, 4 letreiro, 5 segundo blecaute (com Ajudante), 6 O Acendedor (**só a fase 1**); 0 repõe os inimigos; Enter recomeça no fim. As salas também se encadeiam ao vencer.
- **Regra da luz:** o poste tem 3 de vida nas salas de blecaute e 6 no boss: soco básico tira 1, habilidade 2, Asura 3. A vida é um anel de giz no chão, em preto e branco, que só aparece com Dante perto ou quando o poste apanha; nada é desenhado sobre o poste. O último poste aceso não estoura nas salas, mas estoura no boss, onde os postes voltam em 15 s. Números em **Noir ▸ Ajustar números** (`NoirTuning`), `NoirEnemySettings` e `AcendedorSettings`.
- **Ajustes de 25/12/2026, depois do primeiro playtest:** O Acendedor avisa por 0,75 a 1,2 s, espera pelo menos 0,45 s entre golpes e 1,4 s no fim do combo; ele só cai se estiver dentro do círculo de luz do poste estourado, ou se for o poste que ele está apagando, e a borda da luz pulsa em branco quando isso vale; um anel mostra quanto tempo fica de joelhos (3 s), e leva 14 s para poder cair de novo; a sala do bonde tem dois trilhos desenhados, um por sentido, a cada 13 s e 9,5 s. **Dano no Dante, no jogo inteiro:** clarão, contorno vermelho, estrela e escamas no lado do golpe, borda vermelha na tela, escama da vida quebrando e pausa de 0,045 s só em golpe de 8% da vida ou mais; sem tremer a tela. 18 de 18 testes focados passaram antes dos dois últimos consertos do efeito de dano; o resultado foi conferido no Play Mode.
- **Conferido:** compila; 23/23 testes focados (rodados antes dos últimos ajustes de arte, barras e inimigos); as seis salas percorridas em Play com entrada simulada e vida reposta por script; save igual.
- **Não verificado:** luta inteira com O Acendedor (estimativa de 1min25 a 2 min), uma luta no Universo 1 depois das mudanças no código comum (a cena abre sem erros), Asura no último poste do boss. O desenvolvedor jogou em 25/12 e adorou o visual; os ajustes do mesmo dia esperam novo playtest. O efeito de dano não foi visto fora da cena do noir.
- **Build de 25/12/2026:** `Builds/TechGuy_2026-12-25`, sem erros; o menu abriu. As cenas de teste do noir e dos 3 Golpes não entram nele.
- **Provisório:** corpos dos inimigos e do boss, até o diretor de arte propor e o desenvolvedor aprovar.
- **Fora por enquanto:** fases 2 e 3, Fotógrafa e quadro de pistas, segredos, sala de descanso.
- **Antes de entrar na run:** os rótulos de `ProgressionDirector.EnemyLabels.cs` precisam respeitar inimigo escondido; Volátil, Mirror, Healer, Maestro e a aura de gelo dos raros ainda têm cor; a regra do Sniper no escuro não foi feita.

### Run noir sorteada (25/12/2026), aguardando playtest
- **O que é:** cena `Review/NoirRun` (menu Tech Guy ▸ Protótipo ▸ Noir ▸ Jogar run sorteada). Mapa novo a cada Play, com Rua em curva, Esquina, Largo, Rotatória, Cruzamento, Avenida, Retângulo e L em qualquer ângulo, dois blecautes por caminho e o Acendedor numa arena redonda. O bonde passa só na Avenida, com dois trilhos. Não grava no save.
- **Teclas:** 1 próxima sala, 2 boss, 0 repõe inimigos, Enter no fim sorteia outra. `_fixedSeed` no objeto "Run do noir" repete um mapa.
- **Arte:** o visual aprovado da `NoirTest` segue paredes tortas e curvas; aviso vermelho e luz dos postes param na parede da sala. `NoirTest` e os números do playtest não mudaram.
- **Verificado:** 4 testes do plano (100 seeds), três mapas percorridos por script até o boss, capturas. Universo 1 dá os mesmos mapas de antes. Arte sem custo mensurável no quadro.
- **Não testado:** nenhuma luta jogada de verdade, build, texto de ajuda preto no canto (correção feita sem reproduzir o defeito).
- **Cidade em volta (25/12, depois do playtest):** ele gostou das salas, mas se sentiu preso. A sala virou calçada com guia, asfalto, carros, lojas com nome e um marco por família; corredores são beco (grade) ou travessia (carro que sai da frente). Só visual. Não jogado.
- **Bar e interações (25/12):** letreiro em Retângulo ou L vira o interior de um bar, com porta que fecha na luta, balcão, palco e mesas que quebram. Lustre (bar), hidrante (Cruzamento e Largo) e carro (Rua em curva, Esquina e Retângulo), no máximo uma interação por sala. Acionam: habilidade do Dante e golpe pesado do Pesado, não o soco básico (`NoirTuning.triggeredBy`). Dano 120 nos inimigos e 40 no Dante; hidrante 30 e 10, com empurrão e poça que atrasa por 8 s. Plano 4/4 em 100 seeds; interações vistas em Play por script, sem luta jogada. Sem som. Semente 6 mostra tudo: hidrante na sala 1, letreiro na 3, bar na 6, bonde na 7, carro na 9.
- **Aberto:** a Trégua (sala sem inimigos que cura) fica, salvo decisão contrária.

## Habilidades da Manopla (23/12/2026) — no jogo, aguardando playtest
- **Pedido:** impacto como o da Forma Asura, mas no estilo do jogo e com espaço para as cartas mudarem cada golpe. A força vem das escamas roxas da Ico. Imagens aprovadas: `SourceArt/Conceitos/2026-12-23/golpe_*.png`.
- **Esquiva:** weave de boxe com guarda alta e rastro roxo; para os lados é slip, para trás é pull back. 5 m, recarga e i-frames iguais. Arco e Lança seguem com o rolamento.
- **Avanço, Sequência e Abalo:** só a aparência mudou. Arte nova também em Avanço em Cadeia, Rastro Elétrico, Furacão, Réplicas, Abalo Magnético e Abalo Aéreo. Efeito antigo: ecos, Shockwave, Campo de Pressão, fusões, Uppercut Catapulta e cartas de dash.
- **Asura novo (decisão do desenvolvedor):** um único soco que acerta todos em volta, porque a rajada repetia a Sequência. Trava até 16 inimigos em 6 m com linha livre, segura e soca em 0,70 s; 6,2x por alvo e +0,6x por punho extra (um alvo só recebe 8). Comum travado não age até o soco. Atravessa o escudo do Guarda. Sem inimigo, não gasta a barra. Um alvo: cerca de 208, como antes (210).
- **Cartas do Asura (IDs iguais):** Cadenciado são três salvas que travam de novo; Timing Perfeito abre onda no alvo principal; Bis repete o soco nos vivos; Colossal cai no alvo principal; Queda Violenta consome a marca de todos os travados.
- **Combo básico:** passo curto à frente quando falta pouco para o soco encostar (`Gauntlet.asset` ▸ Passo do golpe básico; `Enabled` desliga). `SkillMotion.Uppercut` pronto para o terceiro golpe; repete o jab até o clipe entrar. Sincronia do braço depende das animações novas em `SourceArt/Characters/TechGuy/Animacoes_Manopla`.
- **Também:** quando um golpe quebra mais de 3 inimigos, só o principal mostra o anel; o custo em mana saiu da barra de habilidades, porque a mana está desligada.
- **Ajustes sem código:** instante do dano em `_combatProfile.impactEvents` (Abalo Aéreo e Magnético em `_hitSteps[].delay`; Asura em `_asuraVolley.impact`); pose em `_poses`; visual em `Resources/Combat/IcoScaleLook.asset`.
- **Animações próprias (23/12/2026):** jab, cruzado, uppercut, Abalo e Asura. Avanço é jab e cruzado; a Sequência alterna e fecha com a Ico. A última pose é levada ao próximo soco ou à corrida (`PunchCarry`), sem a pose antiga piscando. O Asura Cadenciado tem tempos de pose próprios nas salvas 2 e 3 (`salvoPose*`). PlayMode 5/5.
- **Pedido do playtest de 23/12/2026 ("ficaram muito legais"):** básico no estilo da Ico e finalizador com mais sensação de impacto. Impacto é sensação, não área; ele odeia tremor de tela; o R já está bom e não muda.
  - **Sequência:** seis socos rápidos (0,36x cada), carga visível a partir de 0,73 s e golpe final em 1,15 s (1,70x); total 3,86x e área como antes. Dash cancela a carga e perde o final. Ajuste em `BreakerFlurry.asset` ▸ `_finisher`. O Furacão mantém o ritmo dele.
  - **Avanço e Asura:** só o impacto cresceu (contorno branco, estrela em dois tempos, lascas, inimigo tremendo); pausa do final do Avanço 0,12 s.
  - **Básico:** punhos de 0,45, 0,65 e 1,2 m; o terceiro acerta um círculo de 1,6 m de raio, 1,2 m à frente, sem atravessar parede (`Gauntlet.asset` ▸ `_basicFist`). A caixa amarela saiu.
  - **Tremor de tela:** opção nova em Configurações ▸ Vídeo e em Pausa ▸ Controles e tela, desligada por padrão (`GamePreferences.ScreenShake`). Todo movimento de câmera dos golpes e do prólogo passa por ela.
  - **Testes:** 5/5, antes do último ajuste visual, que só foi conferido por capturas. **A observar:** cartas que repetem parte do golpe final da Sequência ficaram cerca de 55% mais fortes; Avanço em direção à câmera ainda cobre parte de Dante; punho perto de parede; troca de arma e morte durante a carga.
- **Em aberto:** Sequência e Abalo não têm o passo curto (o punho para a 0,40-0,49 m do inimigo a 1,7 m); a postura do Avanço, Sequência e Abalo é 12 por golpe por esquecimento, porque `poiseDamage` dos assets é ignorado desde 25/09 (os valores antigos são de outra escala, não reativar direto).
- **Testes:** esquiva 2/2; golpes e Asura passaram, com um caso corrigido e repetido; passo e terceiro soco 2/2. Capturas numa sala do Universo 1. 15 inimigos: 6,0 ms por quadro sem o Asura e 6,5 com ele, no Editor.
- **A observar:** na sala de elite, um Asura pode limpar tudo (Marionete tem 120 de vida e o Maestro parece ter o mesmo). Os dois primeiros socos básicos atravessam muro fino, porque a área deles não checa parede; já era assim.
- **Não testado:** Esquiva Dupla e Ritmo de Luta com o weave; passo contra boss e no puxão do Hooker; pausa e morte no meio do passo; build.

## Forma Asura (23/12/2026) — jogada; guardada para um possível boss, fora das runs
- **Retorno (23/12/2026):** sensação, impacto e animações aprovados; não combina com o estilo do jogo nem deixa espaço para boons; sons ruins, sem prioridade. Cena e código ficam como estão.
- **O que é:** cena separada (`Scenes/Review/AsuraFormTest.unity`) para comparar o Asura atual, com o golpe final corrigido, e a Forma Asura. Fora das runs, do Build Settings, das cartas e do save.
- **Como abrir:** menu **Tech Guy ▸ Protótipo ▸ Forma Asura ▸ Abrir cena de teste** e Play. **1** troca o modo, **2** enche a barra, **3** recria os inimigos, **4** chama o boss.
- **Forma:** barra cheia + RMB, 6 s; os braços repetem cada golpe com metade do dano, sem outros efeitos; cada abate soma 0,5 s (até +3 s); RMB de novo solta a chuva e o golpe final, maior com 12 e com 30 acertos. Números provisórios, no componente `AsuraFormTest` do jogador.
- **Defeito que continua nas runs:** em `BreakerAsura.asset`, o golpe final sai em 1,47 s em vez de 1,8 s e sem pausa de impacto. Corrigido só na cópia do teste.
- **Retorno do playtest (23/12/2026):** ideia aprovada; a entrada era fraca e nada épica. Refeita na mesma cena: entrada de 1,12 s (o mundo escurece e quase para, três pares de braços grandes surgem em batidas e estouram numa onda que derruba comuns sem dano), Dante imune só nesse trecho, socos maiores, e um punho gigante no golpe final com três tamanhos de cratera, escuridão e som. Os 6 s contam depois da entrada. Dano, duração e regras iguais. Ajustes em **Look**, no `AsuraFormTest` do jogador (`flash`, `shake`, `volume`).
- **Testes:** compila; PlayMode 3/3 na segunda rodada (a primeira falhou por um erro na rotação das pedras, corrigido). EditMode 4/4 é da versão anterior. Capturas conferidas; pausa na entrada e morte na Forma voltam ao tempo normal. **Ninguém ouviu o som**; troca de arma e recarga da cena no meio da entrada não testadas.
- **A investigar (visto só no código):** pausar durante uma pausa de impacto pode deixar o jogo congelado ao continuar (`HitStopRunner` + `PauseMenuUI`).

## Nomes exibidos (22/12/2026) — aprovados e aplicados
- Kit, boons, fusões e efeitos da Manopla com os nomes novos em cartas, HUD, resultado, rapport e prólogo. IDs, enums e saves iguais; Arco e Lança intocados. Lista antigo → novo: [plano](plano/TECH_GUY_PLANO_RESET_DE_LOOP.md), seção 8, decisão 3. As entradas antigas deste arquivo usam os nomes da época.
- Corrigido depois: o painel de build da pausa mostra as teclas atuais em vez das letras internas (e se atualiza ao remapear), e a tela de resultado mostra o nome das cinco transformações da Manopla em vez do ID.
- **Validado no Unity em 22/12/2026:** compila; testes de cartas, recompensas e resultado passaram (52/52). Falta ver os textos na tela, remapear uma tecla com a build aberta e conferir o nome no resultado.

## Decisões de 21/12/2026
- **Multiverso no centro do replay** (plano, seção 8): Universo 2 = noir, antes do cartoon; toda run passa por todos os universos, com o primeiro fixo e a ordem dos demais **sorteada**; nomes exibidos de boons em mistura de artes marciais e tecnologia (IDs intactos); lista inicial: tecnológico, noir, cartoon, pixel, mangá e realista.
- **Golpes** liberados por conquistas (concluir runs, segredos, combinações), como em Binding of Isaac. **Sem mestres:** só as armas ensinam, enquanto equipadas. **Sem sistema de elementos:** ficam os efeitos dos combos (lentidão que congela, choque que ricocheteia).
- **Retorno sobre as salas:** genéricas, sem cara de jogo, e toda run parece ter as mesmas salas e recompensas. Primeira correção abaixo; a sala de referência visual vem em seguida.
- **Universo noir, design aprovado em 22/12/2026, cena de teste montada em 24/12/2026 (seção acima):** sangue preto; a luz só vira regra em duas salas de blecaute e no boss (O Acendedor); NPC Fotógrafa com quadro de pistas. Resumo no plano, seção 8; primeiro teste jogável no roteiro, Etapa 8.

### Variação entre runs (21/12/2026) — implementada, aguardando playtest
- **Causa medida (500 seeds):** a forma das salas já variava (497 sequências diferentes), mas os inimigos seguiam o número da sala e os tipos de recompensa eram iguais em 500 de 500 runs.
- **Inimigos:** 8 pacotes em vez de 3, sorteados por run e **sem repetir na mesma run** (`RoomPackPlan`). Novos: **Colmeia** (Spawner + 2 Grunt + Sniper), **Fortaleza** (ShieldSupport + Heavy + 2 Grunt + 2 Shooter), **Matilha** (2 Charger + 5 Rush), **Enfermaria** (Healer + 2 Guarda + 3 Grunt) e **Campo Minado** (HazardCaster + Bomber + 4 Volátil + 2 Grunt). A primeira sala só recebe Fornalha, Mira ou Matilha; Campo Minado só aparece depois da primeira bifurcação.
- **Recompensas:** a segunda transformação muda de lugar (salas 2, 5 ou 9). Continuam fixas a da abertura e a da elite; o total por run não muda (`RewardVarietyPlan`).
- **Sem mudança:** mapa e bifurcações, geometria e seeds 09/09B, elite, boss e a quantidade de cartas por categoria (7 transformações e 9 reforços no início, ainda pouco).
- **Testes (Unity MCP):** Console sem erros de compilação. EditMode 114/114. PlayMode: o teste novo luta e conclui os 8 pacotes em runs publicadas; runs, recompensas, loja/desafio, Maestro, rapport e as variantes 09/09B da Manopla passam. **Segue falhando, e já falhava no commit anterior:** `Spatial09Reinforcements…HookRecovery`. `Distribution09BNexusSeed5A/5B/6`, que também falhavam, foram corrigidos: o teste não conhecia a Guarda nem a carta extra da sala-desafio (5e). `Distribution09BNexusGauntlet` falhou uma vez numa confirmação de carta e passou ao repetir, sem causa confirmada. `Spatial09SceneViewInspectionHandshake` depende de uma ferramenta externa. Os testes que matavam inimigos de frente passaram a matar por trás, porque a Guarda agora pode aparecer na primeira sala. Suíte completa não rodada; não jogado.
- **O que jogar para validar:** 2 ou 3 runs seguidas. As lutas parecem diferentes? Algum pacote ficou injusto ou chato?
### Sala de referência visual "Núcleo do Servidor" (22/12/2026) — proposta, aguardando aprovação
- **O que é:** cena separada (`Scenes/Review/ServerCoreRoom.unity`), fora das runs. Núcleo de dados rachado, racks caídos como cobertura, cabos, piso que se desfaz em blocos sobre o vazio, luz ciano e magenta só no que está corrompido. A câmera mostra o núcleo na chegada e volta ao jogador.
- **Faixas elétricas:** avisam por 1 s em âmbar e dão um choque por descarga: 30 no jogador, 60 nos inimigos (números provisórios).
- **Como abrir:** menu **Tech Guy ▸ Protótipo ▸ Sala de referência ▸ Abrir Núcleo do Servidor** e Play. As lutas se repetem com 4 pacotes reais; não mexe em save nem recompensas.
- **Testes:** `ElectricFloorStripPlayModeTests` 1/1 (aviso de 1 s, um único dano no jogador e no inimigo); conferida no Play Mode por capturas. Sem playtest nem medição em build.
- **Só depois da aprovação:** levar o estilo às salas do Universo 1.

### Salas e mapa sorteados do zero no Universo 1 (25/12/2026), aguardando playtest
- **Pedido:** as salas pareciam "um cubo só"; variar salas e ângulos, sem nenhuma run repetir a sequência de outra.
- **Formas:** Reator, Meia-lua, Ampulheta, Leque, Trevo, Ilhas, Diamante e Cratera, mais Retângulo e L (no máximo dois desses por caminho). Tamanho, proporção, ângulo e espelho sorteados. Arena do boss redonda, 28 m.
- **Mapa:** bifurcações, ramos e direção sorteados. O ritmo não mudou: 6 a 8 encontros por caminho, contando o boss.
- **Sem repetir:** o save (`MetaProgress` v3, migra v1 e v2) guarda a sequência de cada caminho já sorteado. Seed pedida à mão é respeitada, mesmo repetida.
- **Arte:** "Núcleo do Servidor" adaptada a paredes e corredores em qualquer ângulo.
- **Código:** `RoomFamilies`, `RoomShape`, `RunMap`, `ManualRunRandomizer.Map`, `ManualStageEnvironment.Shapes`, `ProgressionDirector.Map`.
- **Verificado:** testes do mapa em 300 seeds do Universo 1 e 25 com as formas do noir; arte 2/2; quatro seeds abertas em Play com capturas.
- **Não testado:** percorrer a run a pé, portal de vitória, mapa de pausa e entrada pelo Nexus. Os testes PlayMode antigos das salas (09, 09B, Rooms04 e outros com ids fixos) devem falhar e não foram rodados.
- **Ao abrir a run e voltar ao Nexus:** a tela escurece, segura preta durante a carga (até 1,3 s no Editor) e clareia com a sala pronta (`SceneTransition`). O jogo fica parado no escuro. Teste do portal ida e volta 1/1; volta por morte e por extração não testadas.
- **Aberto:** depois do playtest, apagar as salas 09/09B e os testes delas (autorizado em 25/12). O gerador já foi levado ao noir, numa cena de teste.
- **O que jogar:** duas runs pelo Nexus. A forma da sala se lê de longe? Algum rack esconde inimigo? Dá para lutar bem na Meia-lua e na Ampulheta?

### Salas do Universo 1 no estilo "Núcleo do Servidor" (22/12/2026) — implementada, aguardando playtest
- **O que mudou:** todas as salas e corredores do FirstSector usam o estilo da sala de referência. Só aparência: colisão, NavMesh, portas, nascimentos e sorteio são os mesmos. Coberturas viraram racks caídos; corredores, pontes de dados; portão fechado, barreira de energia.
- **Identidade por sala:** um marco fora do piso, sorteado por run (núcleo rachado, torre partida, nó de cabos, rasgo de corrupção, cascata de blocos, monólito). Início, loja, serena e boss têm marco próprio.
- **Onde ajustar:** `Art/ServerCore/Estilo do Universo 1.asset` (materiais, luz, névoa). Tirar o estilo de `FirstSectorContent` devolve o visual antigo. Código em `Scripts/Effects/ServerCore/`.
- **Custo (Editor, sala cheia, 11 inimigos, seed 101):** quadro mediano de 5,8–6,4 ms sem o estilo e 6,2–6,4 ms com ele; draw calls de 675 para 725; ~0,2 s a mais no carregamento da run. Sem medição em build.
- **Perigos de cenário (22/12/2026; números provisórios, aguardando playtest):** ~70% das lutas têm 1 ou 2 perigos, sorteados por run (`RoomHazardPlan`). Nunca na primeira luta, no boss, na loja ou na sala serena. **Faixa elétrica:** a mesma da sala de referência. **Capacitor (novo):** placa redonda que arma quando alguém pisa, avisa 1 s, descarrega uma vez e recarrega 6 s apagada; serve de isca. Ambos tiram 30 de Dante e 60 dos inimigos, e só funcionam durante a luta da sala atual. Dano de cenário não gasta golpe do INTOCADO.
- **Testes dos perigos:** EditMode 1/1 (500 seeds: 69,6% das lutas com perigo), PlayMode 1/1 (capacitor, liga/desliga, INTOCADO, sala vencida pelo choque). Capturas em `Temp/Universo1/perigos/`.
- **Leitura dos inimigos (23/12/2026; provisório, aguardando playtest):** os inimigos humanoides ganharam contorno claro frio. Cor e espessura ficam só em `Art/Toon/Materials/Contorno dos inimigos.mat`; para desligar, `Ink` (.018, .031, .034) e `Ink width` 0,022. Continuam pequenos: tamanho e desenho ficam para a frente de redesign.
- **O que jogar para validar:** 2 runs seguidas. As salas parecem lugares diferentes? Dá para ler inimigos e avisos no meio da luta?

### Nexus novo: praça com docas (23/12/2026) — é o Nexus do jogo, aguardando playtest
- **O que é:** cena `Scenes/Nexus.unity`, no estilo do Núcleo do Servidor. Praça sobre o vazio com portal, Oficina da Ico (armas e armário), Quarto do Dante (pinturas de novembro nas paredes), treino e doca do Desconhecido (terminal). Menu, prólogo e fim de run abrem esta cena. Plano: https://claude.ai/artifact/EkWTSeZuPGsSeAgu25Fx7G
- **Doca do Desconhecido:** ausente até o resgate; na primeira visita depois dele se monta conforme o jogador anda; depois nasce pronta. O formato do save não mudou: a chave da doca fica na lista de diálogos vistos.
- **Treino:** boneco e faixa elétrica com botão. O choque atinge o boneco e não fere Dante.
- **Onde mexer:** `Editor/NexusPlazaBuilder*.cs` gera a cena (**Tech Guy ▸ Protótipo ▸ Nexus novo ▸ Reconstruir praça com docas**). Para abrir: **Tech Guy ▸ Cenas ▸ Abrir Nexus**. Para rever a montagem em jogo: **Tech Guy ▸ Nexus ▸ Rever montagem da doca (em jogo)**.
- **Nexus antigo:** a cena `NexusBlockout` e o que só ela usava foram apagados, pela regra do desenvolvedor de substituir o antigo pelo novo; estão no histórico do Git até `1922d6d7`. As imagens ficaram. `NexusLobby`, ainda mais antiga, continua porque ferramentas do Editor dependem dela.
- **Testes:** PlayMode 16/16 e EditMode 13/13 em uma rodada; menu → Nexus → run → abandono → Nexus rodou uma vez, com teleporte até o portal. Sem verificar: prólogo jogado do início e build. Ainda não há som.
- **Risco conhecido:** o `PlayerNavigationMotor` trava em vértice interno do NavMesh (borda com normal zero). Resolvido na praça pelo bake; outras cenas não foram verificadas.
- **O que jogar para validar:** entrar pelo menu, andar até a doca, passar por todas as áreas, ligar a faixa do treino, fazer uma run e voltar.
- **Próxima:** doca noir de amostra.

- **Limpeza do repositório** (detalhes em `Docs/05_MIGRACAO_E_LIMPEZA.md`): evidências de teste em `Docs/validation/artifacts/` saíram do Git (~1,9 GB; continuam ignoradas e os testes as recriam); relatórios antigos de etapa (GPR/RUN-EXP) e documentos históricos removidos; ~250 MB de texturas e materiais sem uso do STYLIZED MALE CHARACTER removidos; overrides órfãos da `Playground` limpos. **Não compilado nem testado no Unity** (sem Unity MCP nesta sessão).

- **Junção local (21/12/2026):** o trabalho de 13 a 19/11 não estava no GitHub quando a limpeza foi feita. Os dois lados foram unidos; a ordem das etapas é a de novembro (Universo 1 primeiro) e as decisões do multiverso valem para a Etapa 8. Backup em `backup/antes-da-limpeza`.

## Congelado / pausado
Lança e Arco. A arte 2.5D saiu da pausa no Nexus (Etapa 5N) e o prólogo saiu em 13/11/2026 (Etapa 4c, implementada). Os protótipos G1/G2/G3 (RUN-EXP-10) estão só no branch `proto/run-exp-10-g123`, fora do `gameplayOverhaul`.
Preservar: Titanic → Conductor → Detonation, salas 09/09B, tela de escolha de habilidades e os controles WASD/mouse/Q/E/R.

## Saúde técnica
- **21/12/2026, depois da junção e da limpeza (Editor aberto):** compila, Console sem erros. EditMode focado 106/106 (job `36b7a620`). PlayMode focado: 50 passaram, 5 falharam, 2 pulados (jobs `4cfd4513` e `f146935a`; os pulados são `NexusBlockout.Journey720/1080`, que pedem perfil liberado). Suíte completa não rodada; ninguém jogou ainda.
- **As 5 falhas do fim da run foram corrigidas (21/12/2026):** eram dos testes, não do jogo. Quatro tratavam como combate uma sala que a run converteu em loja ou sala serena; a outra vinha do isolamento do save. Depois da correção: 37/37 (job `d59199d0`), e o fim da run passou de novo com outro sorteio (job `6f42984d`, 36/41).
- **Save isolado nos testes PlayMode (corrigido em 21/12/2026):** havia dois `[SetUpFixture]` globais e o do save não era executado, então os testes gravavam no `MetaProgress.json` real. Agora há um só (`MetaProgressTestIsolation`); não criar outro sem namespace. O save ficou idêntico depois das duas execuções.
- **Abertas no job `6f42984d`:** 3 testes da quarentena F0 e 2 ativos de recompensa, `ManualExhaustedTechnique…` e `ManualRewardStaleInventory…`, já descritos como falhas antigas em `Docs/validation/01_MATRIZ_DE_VALIDACAO.md`.
- `Playground.unity` tem 1 script e 1 prefab ausentes; as mesmas referências já estavam quebradas antes da limpeza. As outras cenas do build e os 55 prefabs do jogo não têm script nem prefab ausente.
- EditMode: 289/289 (10/11/2026, 1b.1: suíte completa 288/289 no job `1109d941`; a falha, um custo antigo fixo no teste, passou após correção no job `e31f058b`, 13/13). PlayMode da 1b: 5/5 (job `d31dd00b`).
- PlayMode completo: último 828/879 (09/11/2026, job `861b5b32`, antes da 1a). Suítes focais da 1a: 43 testes passando (job `da07be45` 26/28; as 2 falhas, um erro do teste novo e um reload do Fast Script Reload, passaram após correção no job `17fa570c`; resultados 15/15 no `07e7e185`).
- Atenção: a suíte completa grava em `Docs/validation/artifacts/` (caminhos fixos). Confira o `git status` antes de commitar depois de rodá-la.

### Quarentena F0 — 44 testes PlayMode
`[Explicit("QUARENTENA-F0: motivo")]`: ficam fora da execução padrão e rodam quando selecionados pelo nome. `grep -r QUARENTENA-F0 Assets` lista todos, com o motivo. Fase 1a triou o grupo de rota/salas: 6 saíram da quarentena (reescritos pela regra 09B ou ambiente corrigido) e 6 seguem com motivo atualizado. Suíte padrão após a quarentena: **não rodada** (meta: verde).

| Motivo | Testes |
|---|---|
| Navegam por clique (removido no C01) — 9 | NexusBlockout/NexusSpatialJourney `Journey720`/`Journey1080`; NexusUsability `CombatHudIsReserved…`, `PedestalKeyEquips…`, `PointerWalkAndInteraction…`, `ResultsBlockPedestalKey…`; ManualRunPlayerFeedback `PublishedFloorClickActuallyMoves…` |
| Esperam efeito síncrono (triagem 10.2B) — 9 | BasicAttackR1 `GauntletPhase3{BasicWithoutRun, CadencedWait, PublicEventOrder, RConsumesOnce, ReentrantRequest}…`, `ManualLastBasicBatch…`, `ManualPlayerDeathInLastLethalBatch…`, `MigratedGauntletBasicInputs…`; ManualRunPlayerFeedback `FirstTwoRooms…` |
| Causa não determinada, Manopla — 7 | BasicAttackR1 `GauntletPhase3{AuthoredZeroChildDelays, DemolishingAdvance, LegacyShockwave, RewardsOfferExecutable, SharedHudGroups}…`, `ManualLastEcho…`, `ManualLastSkillCancels…` |
| Anteriores ao catálogo atual — 5 | BasicAttackR1 `FourPathsAcquireMutationAtC4…`, `RunFocusDiscounts…`, `ManualImpossibleFirstMutation…`, `PauseConfirmedAbortWaits…`; ProtocolPublishedComposition `FiveCompositions…` |
| Salas retangulares fixas / modo fora da produção (triagem 1a) — 5 | RunExp03FirstSector `Archive05Comparison…`, `ConsolidatedRoles…`, `RefinedRoomComparisons…`; ManualAuthoredNavigation `FourAuthoredPaths…`; BoonPublishedEncounter `Gauntlet…` (seed aleatória, causa não determinada) |
| Ambiente de teste vazando / Lança pausada — 4 | BasicAttackR1 `SpearBoon{ContactStake, PathStake, Horizon}…`; ManualAuthoredNavigation `AuthoredClosedGate…` |
| Dependem da ordem (passam em seleção menor) — 5 | `TornadoKeepsCommittedDirection…`, BreakerKitEmission `ConsecutiveNativeSkills…`, Gpr015 `GameViewTriple…`, SpacingRecoil `Recoil_NeverCrossesSolidScenery`, TitanicRoomClear `RoomClearElementalLastKill…` |

Saíram na 1a: `{Gauntlet,Spear,Bow}NaturalSeed…`, `GeneratedPaths…`, BoonPublishedEncounter `Bow…`/`Spear…`.

## Playtest da 1b (10/11/2026)
| Tema | O que o desenvolvedor sentiu | Consequência |
|---|---|---|
| Vontade de jogar de novo | **Não veio** da tela de resultado. Veio da curiosidade pelo NPC (vontade de voltar ao Nexus e falar com ele). | NPC/conversas pesam mais que números. |
| Progressão | O sistema ficou legal. | Manter a estrutura. |
| Melhorias do terminal | Pouco empolgantes; só o **Reroll** empolga. "Oferta inicial" (boon extra) é **quebrada**; uma opção a mais numa oferta é aceitável. | Rever o catálogo: menos números, mais escolha. Trocar "Oferta inicial". |
| Economia | Fragmentos chegam **rápido demais**. | Reduzir ganhos e/ou subir custos. |
| Resgate do NPC | Fácil, mas passa despercebido e sem significado: só aparece depois da sala limpa, sem urgência. | Resgate precisa acontecer **durante** o combate, com risco. |
| Terminal | Bem localizado, junto das armas. Repetir o diálogo toda vez cansa. | Sem diálogo novo, G abre a loja direto. |
| Inimigos | **Entediantes**: só avançam quando você entra no alcance, não dão sensação de perigo; a maioria é ranged e foge quando você se aproxima, o que vira uma perseguição chata com a Manopla. | Problema de combate fora do escopo da 1b; afeta toda run. |

### Ajustes 1b.1 (10/11/2026)
- Economia mais lenta (sala +1, boss +10; custos 20→90, total 335).
- Catálogo: "Oferta inicial" retirada (boon grátis vetado); entra "Rolagem extra" (+1 reroll, soma com o Reroll).
- Resgate: a cápsula não é destruída. Ela já está na sala quando a luta começa, trancada, com o NPC chamando o jogador ("Ei! Aqui!"), reagindo à luta e à vida baixa, e um marcador que fica na borda da tela quando ela está fora de vista. Vencer destrava; libertar cura 30% da vida máxima.
- Terminal: o diálogo do NPC no Nexus fica salvo como visto (`seenDialogues` no MetaProgress); depois o G abre a loja direto ("[G] Terminal de melhorias").

### Passe de inimigos — etapa 1: pressão no encontro (10/11/2026)
Causa medida: todo inimigo do pool do FirstSector tem `sightRange` 7 m em salas de 22–30 × 18–24 m (a maioria patrulhava até o jogador chegar perto), e os ranged recuavam sem limite até a distância preferida (6–14 m), com o kiting do Shooter voltando a cada 2 s.
- Em sala de encontro (`EnemyAI.ConfigureEncounterBounds`), o alcance de visão cobre a arena inteira (1,5 × o lado maior): todos entram na luta desde o começo.
- Recuo com orçamento, só para ranged/controle: 1,2 s por encontro para se afastar do jogador (kiting do Shooter ou distância preferida). Gasto o orçamento, ele fica e luta. O espaçamento curto dos melee (2–2,5 m) não entra no orçamento: na 1ª versão entrava, e os melee se espremiam contra o jogador.
- Linha de tiro: em encontro, um inimigo de tiro direto (Shooter, SpreadShooter, Sniper, Hooker) com a linha bloqueada por geometria **avança** até o jogador em vez de esperar atrás da cobertura. Defeito achado no caminho: o Emissor recuava para 9–11 m, ficava atrás da cobertura sem linha e sem rota, e travava sem atirar.
- Testes 09B: o roteiro `SpatialGameplay09B` assume "centro quieto" (jogador imune; ranged a 6–9 m). Agora ele devolve os outros papéis às posições de spawn, com IA pausada e projéteis em voo recolhidos, só durante as checagens isoladas de golpe básico, skills e dash, e os reativa antes das mortes forçadas. Geometria das salas e asserções intactas. A mensagem de "Ranged reacquisition" ganhou o estado da IA para diagnóstico.
- **Validação (10/11/2026):** compila sem erros. Final: 09B L/Courtyard 24/24 + `RangedFluidityPlayModeTests` 16/16 (novo: Emissor sem orçamento ainda atira) + 1b 5/5, job `c2aa2f5a`. A suíte PlayMode completa foi rodada **antes** das correções finais (job `f8ca1906`: 768/45/45 quarentena); as falhas de input/pausa/mapa passam isoladas com e sem a mudança (dependem da ordem). Suíte completa após as correções: **não rodada**. Não jogado no Editor.
- Não mexido: mix de papéis das salas (sorteio do `ManualRunRandomizer`, preso a seeds/distribuições testadas), limite de 3 atacantes melee simultâneos, dano e cadência.

### Revisão de design dos inimigos (10/11/2026, só análise)
Tabela completa, camadas, mix e boss: plano, seção "Inimigos: papéis e ameaça em camadas".

**Feito:** levantamento por leitura de código, prefabs e assets dos 16 arquétipos, de Emissor/Fragmento e do `SectorBoss`. Nenhum código de gameplay foi alterado. Nada foi jogado nem rodado no Unity.
- Base igual para todos (dano 12, cadência 1,5 s): nenhum inimigo se destaca como o perigoso.
- No máximo 3 atacando em melee, e o Swarm disputa esses lugares. Salas são sorteio uniforme num pool de 18, sem regra de combinação. A elite é o variante legado `Magic_Haste`.
- **Esquisitos achados:**
  - **Charger:** só ataca colado (≤1,8 m), então a investida nunca vem de longe, apesar da distância preferida de 6 m.
  - **Hooker:** puxa sem dano e sem castigo; para a Manopla, isso ajuda.
  - **Healer:** foge e tenta socar ao mesmo tempo.
  - **Mirror:** reflete só projéteis, então com a Manopla é um Grunt mais tanque.
  - **Fragile:** repete Swarm/Rush.
  - **Pool:** Emissor e Fragmento dobram o peso de Sniper e Rush.
  - **Bomber:** escala 0,5, difícil de ler.
- **Boss:** só usa golpes do Heavy e do Charger, fica 1,4 s parado entre ciclos, luta sozinho e não tem fase nova.

**Proposta:** papéis em 6 camadas: bucha → linha → âncora → combinador → prioridade → elite/boss. Cada sala vira um "pacote": 1 âncora + bucha em ondas + 0–1 combinador + 0–1 prioridade. A bucha sai do limite de 3. Elite vira "Comandante", que piora os comuns ao redor. Boss: núcleo exposto + enxame a cada terço, combos sem pausa morta.

**Decisões para o desenvolvedor:**
1. Trocar o sorteio uniforme por pacotes de papéis? (Mexe no `ManualRunRandomizer`; as salas 09/09B ficam intactas.)
2. Fragile: fundir no Swarm ou virar Volátil (explode ao morrer)?
3. Mirror: cortar até o Arco ou virar Guarda (frente imune a golpe, abre com quebra de postura)?
4. Hooker: puxar para zona/aliados ou trocar o puxão por enraizar?
5. SpreadShooter: manter ou virar modificador do Shooter?
6. Emissor/Fragmento: só skins (peso único no pool) ou sair do pool?
7. Boss: direção A (núcleo + enxame), B (arena que encolhe), C (combos) ou A+C (recomendado)?

**Decisões tomadas (10/11/2026):** todas as recomendações aprovadas, com estes ajustes:
1. Pacotes de papéis no lugar do sorteio uniforme (salas 09/09B intactas).
2. Fragile → **Volátil** (explode ao morrer).
3. Mirror → **Guarda** (frente imune, abre com quebra de postura).
4. Hooker → **gancho rápido em linha**, no estilo do hook de inimigos puxadores de MOBA/ARPG (Pudge, Diablo IV): projétil de skillshot com telegraph legível; se acertar, arrasta o jogador rápido até o Hooker, de preferência para perto dos aliados ou de zonas de perigo. Substitui o puxão lento atual.
5. SpreadShooter → modificador do Shooter.
6. Emissor e Fragmento → skins, com peso único no pool.
7. Bosses: **frente separada, depois**. Cada boss terá estilo único e épico, com referências de God of War, Phantom Blade Zero e Wukong adaptadas ao isométrico, e de Lost Ark e Diablo, sem copiar. A direção A+C do boss do Universo 1 vira insumo dessa frente.
- **Novo inimigo (do desenvolvedor):** ranged com metralhadora na cauda que atira **laser em rajadas**. Subcategoria dos Shooters ("Rajada"). O prefab está em desenvolvimento; caminho a confirmar.

**O que prototipar primeiro (uma frente):** sala-pacote com inimigos existentes: *Fornalha* (Heavy + 6 Swarm + HazardCaster) e *Anzol* (Charger corrigido + Bomber + Rush), com Swarm/Rush fora do limite de 3. É o teste mais barato de "o problema é papel, não número". Para validar: jogar 3 salas de cada pacote e responder se algum momento obrigou a sair do lugar ou trocar de alvo. Depois: boss A+C.

### Protótipo: salas-pacote Fornalha e Anzol (10/11/2026, descartável)
- **Como ligar:** menu do Editor **Tech Guy ▸ Protótipo ▸ Salas-pacote (Fornalha · Anzol)**. Fica desligado por padrão, vale a partir da próxima run e só existe no Editor. Com ele ligado, as salas de combate normais trocam o sorteio por pacotes: id ímpar = **Fornalha** (Heavy + 6 Swarm + HazardCaster), id par = **Anzol** (Charger + Bomber + 4 Rush). Elite, boss e as demais salas não mudam. Um rótulo laranja "PROTÓTIPO · sala-pacote …" aparece durante o encontro.
- Nas salas-pacote, Swarm e Rush atacam **fora do limite de 3 atacantes melee**; Heavy, Charger e os outros continuam no limite.
- **Charger corrigido (vale sempre, não só no protótipo):** abre a investida a até 6,5 m (antes, só colado) e investe até 7,5 m.
- Posições: salas espaciais usam os slots seguros do próprio layout; salas retangulares usam uma grade 3×4 afastada das coberturas. O gerador de salas, as seeds e as salas 09/09B não mudam (o pacote é aplicado sobre a cópia da rota da run).
- **Validação:** compila sem erros. Testes focados: `RoomPacksPrototypePlayModeTests` 3/3 (novo), `RangedFluidityPlayModeTests` 17/17 (inclui o Charger investindo de >3 m), `EnemyPhysicalAttackTests` + `ArchetypeIntegrationTests` + 1b 14/14. Não jogado no Editor.
- **Defeito de input no Editor (corrigido em 10/11/2026, sem relação com o protótipo):** execuções de teste abortadas ou com falha deixavam teclados/mouses virtuais registrados no Editor (havia 32), e o último continuava como `Keyboard.current`. O jogo lia o teclado fantasma e o jogador não andava após o Play. Correção: `Core/EditorInputDeviceGuard.cs` (só no Editor) devolve o teclado e o mouse reais como "atuais" ao entrar no Play. Os testes que criam dispositivos virtuais continuam passando (3/3 de input direto). Segundo defeito, a causa do "só anda pelo mouse": o foco do input (`CharControlScript._directHasFocus`) só era atualizado pelo evento `OnApplicationFocus`, que no Editor às vezes não chega com "focado" depois do Play (Play iniciado sem o Game view focado, modo Play Unfocused). Isso deixava WASD, ataques e skills descartados a sessão inteira. Correção: o foco se recupera quando `Application.isFocused` é verdadeiro (só liga, nunca desliga). Testes de input direto 5/5. **Causa raiz:** com a configuração "ResetAndDisableNonBackgroundDevices", o Input System desativa o teclado e o mouse quando o Editor perde o foco e deveria reativá-los ao voltar; nesse Editor a reativação falhava, e os dispositivos ficavam desativados a sessão inteira (só o input antigo, o clicar-para-mover, funcionava). Correção em `Core/EditorInputDeviceGuard.cs` (só no Editor): ao entrar no Play, remove teclados/mouses virtuais que vazaram de testes; durante o Play, com o Editor focado, reativa o teclado e o mouse reais; enquanto um teste usa dispositivos virtuais, desliga os reais para o teste não sofrer interferência. Testes de input direto 5/5 (job `6e8695d2`). A configuração do projeto não mudou (uma tentativa de trocar o "editorInputBehaviorInPlayMode" foi revertida por não ser a causa).
- O bloqueio por corpo **continua** (decisão do desenvolvedor): se o jogador se deixa cercar, o problema é dele.
- **O que jogar para validar:** ligar o protótipo, jogar 3 salas de cada pacote (F9 pula para o boss quando quiser) e responder: algum momento te obrigou a sair do lugar ou a trocar de alvo? A Fornalha passa sensação de poder com risco? O Anzol pune quem fica parado?
- **Playtest (11/11/2026):** aprovado como direção ("mais frenético"). Ficar parado não mata, mas os ranged obrigam a se aproximar. O Anzol pune dash no timing ou direção errada. O único medo real veio de um **loop de puxões do Hooker** (não conseguia sair até o cooldown). Alguns ataques de longe são **rápidos demais** (medido: Shooter e SpreadShooter têm 0,25 s de preparação e nenhum aviso visível; Bomber 0,35 s; HazardCaster 0,25 s). Pedidos do desenvolvedor: **menos vida inicial** (hoje 1000) para o jogador ter cuidado, e **cooldown no dash** (hoje 0 s e custo 0: dash infinito).

### Passe de ameaça 2 (11/11/2026)
- **Salas-pacote viram o padrão:** ligadas em builds e no Editor (o menu Tech Guy ▸ Protótipo ▸ Salas-pacote desliga, para comparar). Rótulo "PROTÓTIPO" removido.
- **Ataques de longe com aviso justo:** Shooter e SpreadShooter preparam em 0,6 s (antes 0,25 s, sem aviso), com linha/cone visível; a mira do Shooter fica travada no início do aviso, então dá para desviar andando de lado. Bomber 0,35 → 0,6 s; HazardCaster 0,25 → 0,6 s.
- **Hooker sem loop:** a janela pós-puxão em que o jogador não pode ser puxado de novo subiu de 0,6 s para 2,5 s.
- **Dash:** cooldown 0 → 1,2 s (`Dash.asset`), mostrado no indicador de dash.
- **Vida inicial:** 1000 → 700 (`Resources/CombatBalanceConfig.asset`); com Vida reforçada, 900.
- **Validação:** compila sem erros. Testes focados, 101 + 1: ranged, projéteis, apresentação inimiga, puxão (RUN00), input direto, dash/cancel, 1b, salas-pacote, arquétipos, ataque físico, 24 variantes 09B e bordas côncavas/gancho. Ajustes de teste: janela de puxão usa a constante nova; o teste de bordas côncavas espera o cooldown do dash e declara foco explícito, como o restante da fixture. Suíte completa não rodada (é do desenvolvedor). Não jogado.
- **O que jogar para validar:** 2–3 runs. Os tiros de longe agora dão para ler e desviar? O Hooker ainda prende? O dash com cooldown obriga a escolher o momento? Com 700 de vida, dá medo sem ficar injusto?

### Frente de legibilidade e ameaça (11/11/2026)
- **Melee atacam de verdade:** confirmado nos prefabs que a escala 0,5 dá alcance de ~1,1 m, enquanto a distância preferida era 1,8–2,5 m. A regra de "aproximar até o próprio alcance" (`EnemyAI.PositioningAttackRange`), antes só do Grunt normal, vale agora para Rush, Grunt, Heavy, Swarm, Fragile e Mirror, em qualquer rank exceto Boss. O teste de escopo foi atualizado para o contrato novo, e um teste novo exige que Rush, Heavy e Swarm acertem um alvo parado.
- **Nomes dos inimigos:** cada inimigo mostra o nome do arquétipo acima dele, colorido por papel (branco = melee, laranja = tiro, roxo = controle, verde = suporte; " · Elite" quando aplicável). Só no Editor, ligado por padrão; menu **Tech Guy ▸ Protótipo ▸ Nomes dos inimigos**.
- **HazardCaster:** a IA genérica disparava um "ataque" dele a cada 1,5 s (aviso sem chão) e podia cancelar a criação real do chão. Agora só o ciclo próprio dele (a cada 6 s) cria o chão. O dano continua vindo de pisar no chão, não da criação.
- **Tiros diretos:** aviso de 0,6 → 0,8 s e linha de mira mais grossa (1 m; o projétil não mudou).
- **Validação:** compila sem erros; testes focados 53/53 (melee, ranged, arquétipos, ataque físico, apresentação, projéteis, salas-pacote, 1b) e 09B + bordas 24/25. A falha, `Distribution09BL270Bow` (o alvo leva 18 de dano antes da checagem de tiro bloqueado), é intermitente: passa isolada e já tinha aparecido antes em outra variante do Arco (arma pausada). Não jogado.

- **Playtest (11/11/2026):** os nomes facilitaram muito o feedback. Os melee atacam, mas **ainda não ameaçam**; 700 de vida ainda parece muito. HazardCaster bem melhor. Tiros diretos não apareceram: os pacotes Fornalha e Anzol não têm Shooter nem SpreadShooter, que só aparecem nas salas de elite.

### Passe de ameaça 3 (11/11/2026)
Decisões do desenvolvedor: dano por papel, vida 500, mais atacantes juntos, terceiro pacote "Mira".
- **Dano por golpe** (base 12 × multiplicador do perfil em `ScriptableObjects/Enemies/Archetypes/*.asset`): Rush, Grunt e Mirror 24; Heavy e Charger 45; Swarm 10; Fragile 18; Shooter 22; Sniper 36; Bomber 30. Hooker sem mudança (o gancho não causa dano).
- **Vida inicial:** 700 → 500 (Vida reforçada: 700).
- **Atacantes melee simultâneos:** 3 → 5 (`_maxConcurrentMeleePerRoom` no FirstSector). Swarm e Rush continuam fora do limite nas salas-pacote.
- **Pacote Mira:** 3 Grunt + 2 Shooter + 1 SpreadShooter. As salas de combate revezam Fornalha, Anzol e Mira pelo id da sala.
- **Validação:** compila sem erros; testes focados 46/46 (melee com dano real por papel, ranged, arquétipos, ataque físico, salas-pacote com os três pacotes, 1b, projéteis). Não jogado.
- **O que jogar:** os melee agora ameaçam? 500 de vida dá medo sem ficar injusto? Na Mira, o aviso dos tiros diretos (0,8 s, linha grossa) dá para ler e desviar?

- **Playtest do passe 3 (11/11/2026):** 500 de vida ficou mais justo; o tiro direto ficou legível. Problemas: andando, o jogador escapa de quase todos (jogador 5,0 contra 2,1–4,2 dos inimigos; só o Rush, 5,25, acompanhava) e 2 socos fracos matam a maioria (vida base 60; Swarm 12, Rush 36).

### Passe de ameaça 4 (11/11/2026)
Decisões: vida por papel e velocidade dos comuns (investida curta e jogador mais lento ficaram de fora).
- **Vida:** Grunt 150, Rush 90, Charger 165, Heavy 330, Mirror 180, atiradores e controle 120 (Sniper 108), Fragile 60. Swarm continua 12 (bucha).
- **Velocidade (jogador 5,0):** Grunt, Swarm, Charger, Fragile, Shooter e SpreadShooter 4,55; Mirror, Bomber, HazardCaster e Hooker 4,2; Sniper 3,85. Rush 5,25 e Heavy 2,1, sem mudança.
- **Testes:** compila sem erros; 41/41 focados. O teste dos melee agora confere vida e velocidade reais. Dois testes que fixavam a vida antiga do Grunt (60) passaram a usar a vida máxima. O teste da animação de recuo do Shooter teve a faixa ajustada para "caminhada, longe de corrida" (0,3–0,65): com o Shooter mais rápido, o valor amortecido ainda está subindo quando é medido.
- **O que jogar:** fugir andando ainda funciona, mas devagar o bastante para o dash ser a saída? Os inimigos aguentam o suficiente para os golpes deles importarem?

- **Playtest do passe 4 (11/11/2026):** ainda dá para fugir andando, sem dash (rever depois). O melee para ao lado do jogador e só então começa o golpe, o que dá tempo de sair. Swarm frágil demais; deve aguentar mais e bater pouco, ser bucha. Mais Swarm. Heavy ainda pouco tanque. HazardCaster perfeito.

### Passe de ameaça 5 (11/11/2026)
- **Golpe quase na chegada:** preparação dos comuns encurtada (`EnemyAttackPatterns.MeleeWindup`): Rush 0,3 → 0,25 s (piso de aviso R2.1); Grunt 0,4 → 0,3 s; Swarm e Fragile 0,7 (padrão) → 0,3 s; Mirror 0,7 → 0,35 s. Heavy e Charger mantêm os avisos longos.
- **Swarm bucha:** vida 12 → 45, dano 10 → 6. **Fornalha:** 6 → 9 Swarm.
- **Heavy:** vida 330 → 600.
- **Testes:** compila sem erros; 41/41 focados (com vida/dano reais de Swarm e Heavy e a Fornalha de 9 Swarm). Não jogado.
- **Playtest (11/11/2026): aprovado.** "Ficou muito melhor": medo de morrer no meio da run; depois de 3 salas, com 282 de 500 de vida, mesmo sem ficar parado batendo. É a run em que o desenvolvedor mais apanhou.
- **Pendente para rever:** fugir andando ainda é fácil (possíveis caminhos: investida curta nos comuns, jogador mais lento, dash com cooldown maior já decidido para a frente de mana/HUD/dash).

### Frente de mana, HUD e dash (11/11/2026)
- **Mana desligada para o jogador:** chave `playerManaEnabled` no `CombatBalanceConfig`, desligada. As skills não exigem nem gastam mana (`PlayerActor.HasMana`/`TrySpendMana`). O HUD esconde o orbe de mana, o valor, a legenda e o ornamento do lado do orbe; os textos das skills mostram só o cooldown. O sistema de mana continua intacto, para ser revisitado.
- **Testes:** `ManaSystemTestDefaults` (assembly PlayMode inteira) religa a mana, para os testes existentes continuarem exercitando o sistema; `PlayerManaSwitchPlayModeTests` (novo) garante o estado do jogo: mana desligada no config, skills sem gasto e orbe escondido.
- **Dash:** cooldown 1,2 → 2,0 s.
- **Validação:** compila sem erros; 45/46 focados (mana, Asura, responsividade, cancelamentos, dash, input direto, 1b, salas-pacote, mutações). A falha, `Spatial09ReinforcementsConcaveEdgesAndHookRecovery`, é "Failed to capture screen shot" na 4ª sala, depois das checagens de jogo: ambiente (a aba Game provavelmente não está visível); o mesmo teste passou mais cedo hoje. Não jogado.
- **Playtest (11/11/2026): aprovado** ("ficou tudo correto").
- **O que jogar:** o HUD sem o orbe de mana ficou bem resolvido ou deixou um vazio estranho? O dash com 2,0 s obriga a escolher o momento? Ainda dá para fugir andando com facilidade?

### Caminhos mais curtos (11/11/2026)
- **Compactação da rota** (`ManualRunRandomizer.Compact`): depois do sorteio, cada nível de profundidade fica a meia-profundidade das maiores salas vizinhas mais **14 m** de corredor; cada ramo de bifurcação fica a meia-largura da sua maior sala mais **16 m**. Considera a rotação das salas espaciais. Sorteio, seeds e conteúdo das salas não mudam; só os centros das salas.
- **Medido em 200 rotas:** corredores com média de 58 → **36 m**, mediana 68 → **41 m**, 90% até 84 → **50 m**.
- **Testes:** EditMode 45/45 (corredores não atravessam outras salas, não dividem chão, aberturas únicas, 09/09B). Um contrato mudou de propósito: a variedade de salas do 09B pode mover a sala, porque agora a posição acompanha o tamanho real; o teste passou a exigir posições iguais para a mesma seed. PlayMode: testes de mundo da run e caminhos gerados passaram.
- **Bloqueio de ambiente:** os testes visuais das salas 09/09B falham com "Failed to capture screen shot", **inclusive no código do último commit, sem estas mudanças** (comparação feita guardando as alterações). Provável causa: o Game view está num segundo monitor. Falhas antigas, sem relação: testes que pedem Arco ou Lança, bloqueados por progressão desde a 1b.
- **O que jogar:** a caminhada entre salas ficou curta o bastante? Alguma sala ou corredor ficou sobreposto, apertado ou estranho, principalmente nas bifurcações?

### Hooker refeito — Etapa 2 (11/11/2026)
Decisões do desenvolvedor (todas as recomendadas): mira curta + projétil rápido; puxão até o Hooker, que se posiciona perto do perigo; estocada + chicotada; recarga de 5 s + 0 a 2,5 s; Hooker entra no Anzol.
- **Gancho:** 0,4 s de preparação com uma seta curta de 3 m (antes: linha de 12 m por 0,6 s e acerto instantâneo). Depois, a cabeça do gancho e a corrente voam a 22 m/s até 12 m; a geometria para o gancho. Só pega se a cabeça encostar no jogador; sair da linha ou dar dash através (imunidade do dash) desvia. Sem dano, como antes.
- **Puxão:** até 1 m do Hooker, em distância/20 m/s (0,15 a 0,6 s; antes 1,5 s). A janela anti-loop de 2,5 s, o fim do puxão se o Hooker for atordoado e a devolução do controle continuam iguais. O Hooker não lança o gancho se o jogador ainda estiver na janela de 2,5 s.
- **Posição:** o Hooker procura ficar logo atrás dos aliados (1,5 m além do centro do grupo), ou no meio de uma zona de perigo ativa, sempre a 4,5–10,5 m do jogador. Um puxão joga o jogador no meio do grupo ou dentro da zona.
- **Na recarga:** *Estocada de corrente* (linha de 6,5 m, aviso 0,45 s) a meia distância; *Chicotada* (arco de 100°, 4,5 m, aviso 0,5 s) quando o jogador chega a menos de 4 m. Dano = o do Hooker (12 × 0,9). Sem puxão.
- **Recarga:** 5 s + 0 a 2,5 s aleatórios depois de cada lançamento; o primeiro gancho do encontro sai entre 0,5 e 2,5 s. Gancho interrompido na preparação não gasta a recarga.
- **Anzol:** Charger + **Hooker** + Bomber + 4 Rush (antes, o Hooker não aparecia em nenhuma sala-pacote).
- **Código:** `HookerTactics.cs` (novo: `HookerCadence`, `HookerPositioning`), `EnemyCombatActions` (gancho em projétil, `ChainThrust`/`ChainSweep` adicionados no fim do enum), `EnemyAI` (escolha e recarga), `PreferredDistanceLayer` (âncora do Hooker), `PlayerActor`/`IExternalPullTarget` (`AcceptsExternalPull`), `ProgressionDirector.RoomPacks`.
- **Testes (Unity MCP):** EditMode `HookerTacticsTests` 4/4. PlayMode RUN00 12/12 (2 novos: o gancho viaja e puxa rápido; desvio andando de lado e com dash), RUN00Published 2/2 (novo: a IA real lança o gancho, puxa, usa a corrente e não repete o gancho antes de 5 s), `ArchetypeIntegrationTests` 4/4, `RoomPacksPrototypePlayModeTests` 3/3. Dois testes antigos ajustados porque o contrato mudou de propósito: o gancho agora tem tempo de voo, e um teste esperava 0,65 s fixos em vez de esperar a janela de 2,5 s acabar. `Spatial09ReinforcementsConcaveEdgesAndHookRecovery` falha no erro conhecido de captura de tela (segundo monitor), **inconclusivo**.
- **O que jogar:** salas Anzol. Dá para ver o gancho vindo e desviar andando de lado ou com dash? O puxão rápido te joga no meio dos Rush ou da bomba? Entre um gancho e outro, a estocada e a chicotada fazem o Hooker valer a pena como ameaça? O intervalo do gancho parece imprevisível sem virar spam?

### Redesenhos de inimigos — Etapa 3 (11/11/2026, à noite, sem o desenvolvedor)
Decisões tomadas por ele antes de sair (registradas no roteiro): Volátil só fere o jogador e pisca cada vez mais rápido; Guarda com frente imune e giro lento; Leque em 1 de 3 Shooters; Emissor e Fragmento viram skins 50%; Rajada como placeholder; investida curta nos comuns; ajuste leve nos pacotes.
- **Volátil** (Fragile, rótulo "Volátil"): ao morrer, deixa no chão um anel vermelho que pisca cada vez mais rápido (4 → 18 piscadas/s) com um anel interno crescendo até a borda; em 0,8 s explode (raio 2,5 m, 30 de dano, **só no jogador**; o dash desvia). Usa o tempo de jogo: a pausa congela o pavio. A bomba some junto com a sala.
- **Guarda** (Mirror, rótulo "Guarda"): com o escudo ativo, o arco frontal de 120° zera o dano de vida de qualquer acerto do jogador vindo da frente e mostra "Bloqueado"; a **postura continua caindo** (canal separado da Manopla). Abre ao quebrar a postura (escudo cai durante o atordoamento) ou pelas costas/flanco. Vira a 90°/s (antes 540°/s), então dá para contornar. Novo `IIncomingDamageFilter` no `Actor`.
- **Shooter · Leque:** o SpreadShooter saiu do sorteio como arquétipo próprio. 1 em cada 3 Shooters sorteados nasce "Leque" (leque de 5, anel amarelo nos pés, rótulo "Shooter · Leque"). Um SpreadShooter que ainda apareça (ex.: sala autoral) vira Shooter · Leque. Enum, IDs e saves preservados (modificador novo em `ManualEnemySpawn`, padrão None).
- **Shooter · Rajada (placeholder):** dos Shooters que não saem Leque, 1 em 4 vira "Rajada": 2 rajadas de 4 tiros laser rápidos (35% do dano cada), cada rajada com sua linha de aviso de 0,45 s; anel rosa nos pés. Corpo do Shooter por enquanto; o campo `_tailMuzzle` em `EnemyCombatActions` recebe a ponta da cauda quando o modelo chegar.
- **Skins:** Emissor e Fragmento saíram do sorteio (peso único por arquétipo). Cada Sniper tem 50% de chance de usar o visual do Emissor, e cada Rush, o do Fragmento (inclusive nos pacotes).
- **Investida curta (fuga a pé):** Grunt e Rush, quando o jogador está a 2,5–5 m **se afastando** (≥1,5 m/s), fazem uma investida com aviso em faixa de 0,3 s, travada no início, de 2,5–4,5 m a 14 m/s; acerta quem está na faixa. Recarga de 4 s por inimigo. Velocidade do jogador sem mudança.
- **Pacotes:** Fornalha = Heavy + 7 Swarm + 2 Volátil + HazardCaster; Anzol = Charger + Hooker + Bomber + 4 Rush (sem mudança); Mira = 2 Grunt + 1 Guarda + 3 Shooter (sempre 1 Leque, 1 Rajada e 1 comum).
- **Código:** `VolatileBehavior.cs`, `EnemyModifier.cs`, `LungeRules.cs`, `ProgressionDirector.EnemyVariety.cs`, `IIncomingDamageFilter.cs` (novos); `FrontalReflector`, `FrontalArcReflection`, `EnemyCombatActions` (`BurstShot`, `Lunge` no fim do enum), `EnemyAI`, `EnemyVariant`, `Actor`, `DamagePopup` (texto), `ManualRunDefinition`, `ManualRunRandomizer`, `ProgressionDirector.RoomPacks`/`EnemyLabels`/`Manual`.
- **Testes (Unity MCP):** EditMode `EnemyRedesignTests` 5/5 e `HookerTacticsTests` 4/4; testes de rota e sorteio (`RunExp03Content`, `RunExp09B`, `RunExp09Spatial`, `RunExp04Encounter`): 8/8. PlayMode `ETAPA3` + `RUN00Published` 5/5 (bomba do Volátil com e sem o jogador no raio, Guarda bloqueia de frente e toma por trás, investida do Grunt na sala real, Hooker). Um teste antigo mudou de propósito: `RunExp03ContentTests` agora exige que Emissor, Fragmento e SpreadShooter **não** sejam sorteados. Outras suítes focais: testes de rota, recompensas e meta-progressão (`Fluidity.EditMode`) 49/49; PlayMode `MeleeEngagement`, `RangedFluidity`, `ArchetypeIntegration` e `RoomPacksPrototype` 31/31; RUN00 14/14. Console sem erros. Suíte completa não rodada.
- **Não testado:** sensação em jogo; a postura caindo na Guarda bloqueada só foi verificada lendo o código (o caminho de postura da Manopla é separado do de vida); Rajada sem teste automático de disparo.
- **O que jogar:** Fornalha: matar o Volátil no meio do grupo e ver se dá tempo de sair. Mira: a Guarda força a contornar ou quebrar a postura? "Bloqueado" aparece? Leque e Rajada são reconhecíveis pelo anel e pelo nome? Fugir andando de um Grunt ou Rush agora custa caro?

### Fase 1c — rapport por presentes, sala serena e artefatos (Etapa 4, 12/11/2026)
Decisões do desenvolvedor em 12/11 (registradas no roteiro): rapport **por presentes entregues aos NPCs** (modelo néctar do Hades), não por uso; presentes raros, vindos de pesca numa sala serena e de drop baixo de elites e boss; sala serena como tipo novo e raro na rota; a Ico fica **na escolha da arma**, com o cartão refeito; a ideia de artefato ligado a Protocol fica para rever.
- **Presente ("Easter Egg", nome provisório — uma constante em `Rapport.GiftName`):** salvo no perfil na hora em que é achado (fica na morte e no abandono). Fontes: pesca 8% por fisgada, elite 4%, boss 10% (≈1 a cada 3 runs). O primeiro da vida é garantido na primeira fisgada. Aviso na tela e linha na tela de resultado.
- **Rapport:** Ico nível 1 de graça (primeira conversa); níveis 2 e 3 custam 1 presente cada, 4 e 5 custam 2 cada (6 no total). Desconhecido: 3 camadas, 1 presente cada. Cada entrega toca uma conversa nova, uma vez. O nível é calculado a partir dos presentes entregues (nada de XP).
- **Sala serena:** em 35% das runs, uma sala de combate de bifurcação (nunca a de Mutation, nunca a oposta ao reparo — hoje, a sala oposta à elite) vira sala de pesca: sem inimigos, cura 15% ao entrar, sem menu. Portas, mapa e faixa de rota mostram "PESCA" com um ícone de anzol. É uma conversão feita depois do sorteio, com semente própria: o sorteio testado das salas 09/09B não muda. Tecnicamente é uma sala do tipo Reparo com a marca `IsSerene`; por isso a política de reparo passou a aceitar uma resolução **por sala** (antes, uma por run).
- **Pesca:** até 3 lançamentos. Tecla de interação lança; a boia espera 1,2 a 3,2 s; quando fisga ("!"), há 0,75 s para puxar. Cedo demais ou tarde demais perde o peixe e o lançamento. Peixe comum: 2 a 4 Fragmentos. Afastar-se recolhe a linha sem gastar o lançamento.
- **Boons por rapport:** só 2 ficaram trancados — Titan Fall (nível 2) e Ritmo Perfeito (nível 3). Trancar também Eco Temporal e Punho Ecoante deixava a primeira oferta de Technique com 2 cartas (o pool inteiro tem 4), inutilizando Reroll e Quarta opção; o desenvolvedor deixou a escolha comigo e disse que os boons iniciais serão refeitos.
- **Artefatos (1 slot, equipado no armário de artefatos desde a Etapa 4b):** Faixa de Sparring (Ico nível 2; **efeito provisório**: +1 rolagem de oferta por run, até a ideia ser revista), Protetor Bucal (nível 4; ofertas de sala elite com 1 opção a mais, **teto de 4 cartas** — sem efeito para quem já tem Quarta opção), Segundo Round (nível 5, assinatura; uma vez por run, levanta do nocaute com 40% da vida e 1,5 s de imunidade), Anzol da Sorte (1º presente do Desconhecido; dobra a chance de presente na pesca).
- **Nexus — cartão da arma refeito:** moldura que evolui com o vínculo (1 aço · 2 circuito, com cantoneiras ciano · 3 pulso · 4 ouro, com borda dupla e losangos · 5 assinatura, com brilho correndo pela borda e halo), marcadores de nível em losango, próximo prêmio, artefato equipado, presentes em mãos piscando, kit sem o custo de mana (mana está desligada). (O painel de tela cheia do vínculo, feito nesta etapa, foi trocado por mini-menus e pelo armário de artefatos na Etapa 4b, abaixo.)
- **Corpo do Desconhecido (24/12, provisório):** modelo em 3 estágios no lugar dos blocos; o 3º presente ainda não muda o corpo (falta o estágio 4). Será refeito quando o estilo do jogo estiver definido.
- **Desconhecido:** recebe presentes (pelo mini-menu, desde a Etapa 4b); cada um revela uma camada. As falas `TODO-TEXTO` saíram: resgate, primeira conversa e as 3 camadas foram reescritas como NPC inacabado.
- **Textos:** primeira versão escrita por mim em `NexusDialogues.cs` (7 conversas da Ico, 4 do Desconhecido), para o desenvolvedor revisar. A homenagem ao *ICO* está na conversa do nível 4 (um castelo de onde ninguém saía sozinho; alguém levado pela mão), sem nome, marca ou assets.
- **Ferramentas de Editor:** Tech Guy ▸ Protótipo ▸ **Sala serena em toda run (teste)** e **Ganhar 1 Easter Egg (teste)**.
- **Perfil:** campos novos e aditivos no `MetaProgress` v2 (`gifts`, `giftsFoundTotal`, `rapport`, `artifacts`, `equippedArtifact`, `giftsFound` por run). Perfis antigos carregam com tudo vazio.
- **Correção de passagem:** a cópia de sala (`ManualNodeDefinition.Copy`) perdia o modificador do inimigo (Leque/Rajada, Etapa 3). Não afetava o jogo hoje, mas foi corrigida.
- **Testes (Unity MCP):** EditMode `Fase1cRapportTests` 10/10 e `Fase1bMetaProgressionTests` 13/13; rota, sorteio e recompensas 58/58 no total do lote. PlayMode `Fase1cRapportPlayModeTests` 4/4 (sala serena numa run real: bifurcação, cura, pesca, primeiro presente garantido e salvo; Segundo Round; painel da Ico no Nexus; presente ao Desconhecido), `Fase1bRunPlayModeTests`, recursos da run e salas-pacote 12/12 no lote; RUN00, ETAPA3 e RUN00Published 16/16. Console sem erros. Suíte completa não rodada.
- **Não testado:** a aparência do cartão e do painel (molduras, animações, encaixe do texto) **não foi vista em tela** — só a lógica foi testada; o drop de elite e de boss só tem teste da regra, não em run; Protetor Bucal sem teste em run; sensação da pesca.
- **O que jogar:** ligar "Sala serena em toda run" e jogar até a bifurcação da elite: a porta mostra PESCA? A sala acalma? A pesca é legível? Usar "Ganhar 1 Easter Egg" algumas vezes e ir ao pedestal da Manopla: o cartão novo agrada? As molduras mudam de nível 1 a 5? As falas da Ico soam como ela? Entregar um presente ao Desconhecido no terminal. Equipar o Segundo Round e morrer de propósito.

### Playtest das Etapas 2–4 (12/11/2026)
- **Aprovado:** as interações da Fase 1c (presentes, conversas). O jogo ficou mais desafiador e divertido: primeira "quase morte" jogando a sério.
- **Bomber rápido demais:** "com um Bomber eu sei que vou tomar dano". Causa: o voo da granada podia durar só 0,15 s de perto (≈0,75 s a 7,5 m), menos do que dá para ler o aviso no chão. **Corrigido:** voo mínimo de 1,1 s (`EnemyProjectile.MinArcFlight`); o aviso fica no chão pelo menos esse tempo. Aguardando novo playtest.
- **Volátil não explodia:** poucos apareceram, e os que morreram não mostraram o anel nem causaram dano. Causa provável: golpes do jogador anunciam a morte depois do hit-stop, quando o inimigo já estava sendo destruído e o Volátil não ouvia mais o aviso (o teste automático matava por dano direto e não pegava isso). **Corrigido:** ele escuta a morte pela vida inteira e, por garantia, deixa a bomba ao ser destruído se morreu. Teste novo cobre a morte anunciada tarde (ETAPA3 3/3). **Não confirmado em combate real** — precisa do novo playtest. Aparecem só na Fornalha (2 por sala) e no sorteio antigo.
- **Pedidos novos (Etapa 4b, ver roteiro):** bancada/armário próprio para os artefatos; conversa por mini-menu ao se aproximar ("Entregar Easter Egg" / "Conversar") em vez de painel de tela cheia; mais adiante, o Desconhecido começar como um modelo incompleto que se reconstrói a cada presente.

### Etapa 4b — Nexus sem painel de tela cheia (12/11/2026)
Pedidos do playtest de 12/11. Substitui partes da Fase 1c descritas acima: **o painel de tela cheia do vínculo com a Ico foi removido** e a linha de presente saiu do terminal.
- **Mini-menu de proximidade** (`ProximityMenu`): caixa pequena na parte de baixo da tela, sem congelar o jogo. Cada opção mostra a própria tecla (tecla de interação = opção principal; 1, 2, 3… = as outras; clique também funciona).
  - **Ico** (pedestal da Manopla equipada): [interação] Conversar · [1] Entregar Easter Egg. A primeira conversa toca uma vez; depois, "Conversar" sorteia uma fala curta (5 falas, mais 2 a partir do vínculo 3). Subir de nível mostra um aviso com o prêmio.
  - **Desconhecido** (terminal): [interação] Terminal de melhorias · [1] Conversar · [2] Entregar Easter Egg.
- **Armário de artefatos:** objeto novo na Oficina do Nexus, em (-7,5; 0; -7,6), longe dos pedestais e do terminal. Quatro nichos: escuro (não encontrado), ciano (guardado), dourado (equipado). Mini-menu: [1]–[4] equipa ou guarda o artefato do nicho; [interação] guarda o equipado. É o único lugar para equipar artefatos.
- **Desconhecido incompleto (gray-box, `UnknownFigure`):** começa só com tronco e cabeça em bloco; os braços, as pernas e o rosto que faltam aparecem como marcadores apagados piscando. 1º presente: braços e uma vara de pesca. 2º: pernas e crachá de guia. 3º: cabeça arredondada, olhos e cor mais viva. As peças são primitivas; quando o prefab real existir, troca-se cada camada pelas peças dele.
- **Cartão da arma:** o Nexus usa o cartão **compacto**, e a moldura por nível e o resumo do vínculo só apareciam na visão de detalhes (falha da entrega anterior). Agora o cartão compacto também tem a moldura, os marcadores de nível, o próximo prêmio e os presentes em mãos.
- **Testes (Unity MCP):** PlayMode `Fase1cRapportPlayModeTests` 6/6 (Ico no pedestal sem painel; Desconhecido ganha peças a cada presente; armário guarda e equipa; sala serena; Segundo Round) e `Fase1bRunPlayModeTests` no mesmo lote 10/10; jornada do Nexus e resultados 16/16 (2 em quarentena antiga). EditMode 51/51 (cartão, integração do personagem, Fase 1b e 1c). Console sem erros.
- **Não testado:** aparência em tela do mini-menu, do armário, do corpo do Desconhecido e do cartão; se a posição do armário atrapalha a circulação; clique do mouse no mini-menu do Desconhecido e do armário também dispara o ataque básico (no pedestal, não).
- **O que jogar:** no Nexus, chegar perto da Manopla, do Desconhecido e do armário: os mini-menus são claros? Entregar Easter Eggs ao Desconhecido e ver o corpo se completar. Equipar e guardar artefatos no armário. O armário está num lugar bom?

### Correções do playtest da Etapa 4b (12/11/2026) — compiladas e testadas; commit `9e27e21f` (do desenvolvedor)
- **Armário inacessível:** eu o tinha posto em (-7,5; -7,6), sobre o vazio entre as plataformas do Nexus (o piso da Oficina vai de x -15 a -6 e de z -5,5 a 3,5). Movido para (-8,6; 0; -4,8), encostado na borda sul da Oficina, de frente para dentro. Raio de interação reduzido de 2,4 para 1,7 m para não sobrepor o terminal e os pedestais. O teste agora exige piso na frente do armário e caminho a pé desde a chegada.
- **Travado depois do dash:** o dash e o puxão do Hooker atravessam inimigos; andar, não. Terminando dentro do corpo de um inimigo, o teste de colisão do movimento já começava sobreposto e bloqueava todas as direções, até a de saída (habilidades e dash continuavam funcionando). `PlayerNavigationMotor` agora sempre deixa o jogador **sair** de uma sobreposição; entrar mais fundo continua bloqueado. Teste novo: jogador sobreposto a um inimigo consegue andar; **sem a correção o mesmo teste falha com 0,0 m andados**, o que confirma o defeito. Falta o desenvolvedor confirmar em jogo que era esse o travamento que ele via.
- **Testes (Unity MCP, 12/11):** compilação sem erros; `Fase1cRapportPlayModeTests` 5/5 (inclui piso e caminho até o armário); ETAPA3 + RUN00 18/18. O lote final de movimento (`GPRDirect`, `SpacingRecoil`, `MeleeEngagement`) foi iniciado, mas o **resultado não foi lido**: o Unity MCP desconectou. Rodar de novo.

### Etapa 4c — Prólogo narrativo em gray-box (13/11/2026) — implementada, aguardando playtest, sem commit
Roteiro e decisões: `plano/ROTEIRO_PROLOGO.md`. Protagonista **Dante**.
- **Feito:** cena nova `Prologue` (construída por **Tools ▸ Tech Guy ▸ Prólogo ▸ Construir cena do prólogo**; player e câmera copiados do FirstSector), logo depois do MainMenu no build. `PrologueTutorial` saiu do fluxo (desligada no build), mas continua no projeto como bancada de `CombatPolishValidation`. Fluxo (`Core/Prologue/PrologueDirector`, falas em `PrologueScript`): 0 painéis da madrugada (placeholders desenhados com retângulos; Enter avança, Esc pula); 1 despertar na sala quebrada (buracos no chão, parede magenta, rótulos `spawn_point_03`/`// TODO`, falas por proximidade); 2 sem arma: Grunt + 4 Swarm, só dash; 3 câmara com o objeto (cubos que nunca terminam de se montar), tecla de interação, fusão (câmera fechada, tremor, fios subindo do pulso à cabeça, JAB/CROSS/UPPERCUT, flash branco) e conversa Ico/Dante; 4 três ondas na mesma arena com a Ico comentando em balões que não param o jogo: básico (4 Swarm), Q → E → R liberadas uma por vez (3 Grunt + 3 Swarm), Heavy + 4 Swarm com o Asura (RMB) liberado quando o medidor enche (completado se o Heavy cair abaixo de 60%); 5 o "apagador" apaga a sala inicial, silhueta + "Mais um arquivo que não devia existir", fuga pelo corredor com o chão sumindo atrás (nunca alcança o jogador) e portal; 6 no Nexus, conversa de chegada (`RunResultsPresenter` + `PrologueHandoff`). Não dá para morrer no prólogo (`PrologueSurvivalGuard`: a vida não cai abaixo de 30%). A primeira conversa da Ico no Nexus (`ico.presente.0`) foi reescrita como continuação; chave mantida.
- **Mudança em código compartilhado:** `AbilityHolder.SetPrologueLocks` (trava básico e skills por slot; padrão = tudo liberado, só o prólogo usa). `MainMenuUI._tutorialScene` = `Prologue`.
- **Não feito:** escolha de boon (C05) no prólogo. As ofertas reais exigem uma sessão de run; a oferta antiga fora de run ainda mostra textos de mana. Proposta: a Ico comentar a primeira oferta C05 da primeira run. Arte final, sons, animação de dor/levantar e o "chão sumindo" com efeito melhor também ficam para depois.
- **Testes (Unity MCP, 13/11):** compilação sem erros novos. EditMode focado 23/23 (`PrologueEditModeTests` + casos novos de rota e de rig em `TGCharacterIntegrationTests`). Play Mode no Editor, com teleporte e golpes injetados por código: todas as fases até a conversa no Nexus; travas e liberação de Q/E/R/Asura; retorno ao Nexus. Dois defeitos achados e corrigidos (Asura não completava porque o componente da Manopla é criado depois; enquadramento do apagador ilegível).
- **Não testado:** jogado com as mãos (ritmo, legibilidade das falas, dificuldade das ondas, se o objetivo na tela é claro); a fusão vista inteira em tempo real; o fluxo pelo MainMenu (a cena foi aberta direto); outras resoluções.
- **O que jogar:** MainMenu → Repetir prólogo, até o Nexus (8–12 min). Perguntas: a história fica clara? A fusão tem impacto? Alguma fala soa errada para a Ico ou o Dante? As ondas ensinam sem cansar? O apagador assusta?

#### Etapa 4c.1 — ajustes do primeiro playtest do prólogo (13/11/2026) — sem commit
- **Playtest (desenvolvedor e esposa):** gostaram muito. Problemas: silhueta do vilão parecia uma cruz num retângulo azul; não dava para entender que a Ico era a manopla; faltava dor antes da piada da Ico; os balões trocavam rápido demais ao andar ou quando inimigos apareciam; Easter Eggs que não chegavam à Ico.
- **Manopla de verdade:** a arma usava o prefab de terceiros `MESH_HANDS Variant`, um par de mãos skinadas que renderizava longe da mão. Agora `Prefabs/Weapons/IcoGauntlet.prefab` (gray-box: bracelete, punho, placa dourada nos nós dos dedos e o "olho" da Ico, que pulsa e ilumina) é o `weaponPrefab` do `Gauntlet.asset` em todas as cenas. Construído por **Tools ▸ Tech Guy ▸ Prólogo ▸ Construir Manopla (Ico)**. O `pickupPrefab` e o hitbox não mudaram.
- **Fusão:** Dante vira para o objeto e a câmera fica do lado da mão direita; segmento de dor (pulsos vermelhos, "AAAH— / MEU BRAÇO! / PARA! PARA!"); depois dos flashes a câmera aproxima do punho enquanto o olho da Ico acende; Dante pergunta o que está grudado no braço; a Ico fala como "??? (na sua mão)" até dizer o nome, e o olho pisca a cada fala dela.
- **Balões em fila:** nenhuma fala corta outra; cada uma fica o tempo de leitura (~15 caracteres/s, mínimo 2,5 s). Antes de cada cena de corte (fusão, fim da luta, portal), o jogo espera a fala em andamento terminar (até 4–5 s).
- **Silhueta:** figura curvada de capa, cabeça torta, um braço caído e outro estendido com garras, halo vermelho, fragmentos apagados flutuando e um brilho redondo ao fundo (sem retângulo).
- **Testes (Unity MCP):** compilação sem erros; EditMode focado 23/23. Play Mode: fila de balões confirmada, a Manopla aparece na mão (Nexus e prólogo), a fusão chega até a conversa com a Manopla visível. Enquadramento da conversa e silhueta conferidos por captura de tela.
- **Easter Eggs para a Ico — corrigido:** com o cursor sobre o cartão da arma ou o mini-menu da Ico (o normal, porque o cartão aparece perto do Dante), o bloqueio de "mouse sobre a interface" deixava o jogador "não pronto" e o `LobbyArsenal` descartava as teclas e os cliques do próprio menu; a tecla 1 nunca entregava. O bloqueio continua impedindo o soco, mas não o menu. O terminal do Desconhecido e o armário não tinham esse bloqueio. Teste novo `KeyOneGivesIcoAnEasterEggWithTheCursorOverHerMenu` (teclado e mouse virtuais, cursor sobre o menu, tecla 1): passa com a correção e **falha sem ela**, com o mesmo sintoma. `Fase1cRapportPlayModeTests` 6/6. O perfil real (10 Easter Eggs, Ico 0) não foi tocado.
- **Não testado:** fusão vista inteira em tempo real com as mãos; a silhueta no fundo preto do jogo (a captura foi no Editor, com céu).

### Playtest de 14/11/2026 e ajustes — sem commit
- **Caminhos entre salas:** comprimento aprovado. Problema: são todos iguais, só caminhada sem nada para fazer → entra em "caminhos com relevância" (Etapa 5).
- **Volátil:** explode corretamente (correção de 12/11 confirmada). O aviso era um anel vermelho gigante desde o primeiro quadro, rápido demais. **Ajuste:** pavio de 0,8 → 1,4 s; o anel começa fino, âmbar e piscando devagar (2/s) e acelera até 14/s, engrossando e ficando vermelho só perto do fim; o anel interno continua crescendo como contagem. Raio (2,5 m) e dano (30) iguais. O teste que fixava 0,8 s foi atualizado para o contrato novo.
- **Vilão do prólogo:** a figura de primitivas ficou feia. **Ajuste (placeholder):** cópia do modelo do Dante, 8,5× maior, toda preta sem luz, braço erguido e cabeça torta, na frente do halo vermelho. Só o contorno aparece. Conferido por captura no Editor (fundo escuro). Reconstruir a cena: **Tech Guy ▸ Prólogo ▸ Construir cena do prólogo** (já reconstruída).
- **Testes (Unity MCP):** EditMode `EnemyRedesignTests` + `PrologueEditModeTests` 15/15; PlayMode ETAPA3 4/4; lote de movimento pendente da 4b (`GPRDirect`, `MeleeEngagement`, `SpacingRecoil`) 28/28. Console sem erros.
- **Não testado:** o aviso novo do Volátil e a silhueta jogados em tempo real.

### Etapa 5a — boons barulhentos da Manopla e de dash (14/11/2026) — jogada e aprovada em 14/11, sem commit
Lista aprovada pelo desenvolvedor em 14/11. Números provisórios. Catálogo em `Core/Run/GauntletLoudBoons.cs`; execução em `Abilities/Weapon/BreakerGauntletCombat.Loud.cs`.
- **Mutations (uma por skill):** Avanço em Cadeia (Q: se acertar, Q de novo em até 1,5 s, 2 vezes, salta ao inimigo mais próximo até 7 m, sem cooldown); Furacão (E: giro de 360° com raio 2,6 m, anda a 3,5 m/s enquanto bate); Meteoro (R: salto de 0,4 s até o cursor, até 6 m, imune no ar, onda de 3 m na queda); Ímã de Choque (R: puxa até 2,5 m em 0,3 s num raio de 4 m antes de explodir; Heavy/Elite/Boss levam ¼ do puxão). Meteoro e Ímã ocupam o mesmo lugar.
- **Augments:** Réplicas (Choque: anéis de 3,4 e 4,6 m aos 0,3 e 0,6 s, 40% cada); Rastro Elétrico (Avanço: faixa de 1,8 m pelo caminho, 4 pulsos de 25% em 2 s); Punho Colossal (Asura: punho gigante cai 3 m à frente aos 0,35 s, raio 3,2 m, 150% do último golpe).
- **Dash (contam como Augments do básico → no máximo 2 por run):** Dash Duplo (2 cargas; HUD mostra "1/2 CARGAS"); Dash Explosivo (anel de 2,5 m no fim do dash, 50% e empurrão de 1,5 m); Ritmo de Luta (básico que acerta tira 0,3 s da recarga); Passo Fantasma (inimigos atravessados ficam marcados 3 s, com anel roxo; o próximo básico neles soma +100%).
- **Regras mantidas:** todo dano extra é derivado (não gera Asura, mesma raiz causal, cancelado com o fim do encontro, morte ou troca de arma). IDs antigos intactos. Punhos Titânicos → Conductor → Detonation continua no pool. **Eco Temporal e Punho Ecoante saíram do sorteio** (continuam executáveis para runs salvas e testes).
- **Compatibilidade:** Rastro Elétrico precisa do avanço do Q; por isso Uppercut do Eclipse deixa de ser oferecida depois dele (e Avanço em Cadeia não aparece com Eclipse). Réplicas vale com Meteoro ou Ímã.
- **Testes (Unity MCP):** compilação limpa; EditMode `LoudBoonOfferTests` + ofertas/compatibilidade/rapport/expansão 58/58 (e Gpr015/Retained no lote anterior); PlayMode `ETAPA5A` 9/9 (cadeia, furacão atrás do jogador, meteoro no ponto pedido, ímã comum × elite, réplicas, rastro, punho colossal, cargas + ritmo, explosivo + fantasma) e regressão de Eclipse, ecos, dash/cancelamento, mana, recompensas manuais, input direto e rapport 73/73. Console sem erros.
- **Testes alterados de propósito:** `BoonOfferCompatibilityTests` (lista esperada inclui os 11; Eclipse só é forçada quando o grafo permite); `EclipseUppercutAndFallAreAcquiredThroughRealManualTickets` (semente 1 → 2, porque o pool maior mudou o sorteio; o teste verifica tickets, não taxa). O dash agora respeita uma recarga armada por fora (usada por testes antigos).
- **Não testado:** nada foi jogado com as mãos. Sensação, legibilidade dos efeitos (são gray-box: anéis, faixa e um cubo como punho), equilíbrio e a frequência com que cada boon aparece numa run real.
- **O que jogar:** 2–3 runs normais pegando os boons novos quando aparecerem. Perguntas: cada um aparece em 10 s de vídeo? A Cadeia dá vontade de encadear? O Furacão e o Meteoro mudam o jeito de lutar? Os boons de dash valem uma escolha no lugar de um boon de skill? Algum ficou forte ou fraco demais?
- **Playtest de 14/11 (desenvolvedor):** gostou de todos, "super divertido"; o favorito é o Punho Colossal. Pediu menos recompensas por sala e mais significativas, e que os elementais deixem de ser bônus soltos e venham misturados nos boons fortes → Etapa 5b.

### Etapa 5b — 1 recompensa por sala e fusões (14/11/2026) — implementada, aguardando playtest, sem commit
Regras e lista de 8 fusões aprovadas pelo desenvolvedor em 14/11. Números provisórios. Catálogo em `Core/Run/GauntletFusions.cs`; execução em `Abilities/Weapon/BreakerGauntletCombat.Fusion.cs`; gelo em `ProtocolRuntime.Fusion.cs`.
- **Recompensas (`ManualRunRandomizer.PlanRewards`):** toda sala de combate dá **uma** escolha. Sala de abertura, a sala de Mutation da rota e as elites dão **transformação**; as elites mostram **4 cartas** (3 + 1; com "Quarta opção" já são 4) e incluem as fusões disponíveis. As demais salas dão **reforço**. A run passa a ter ~8 escolhas em vez de 12–14.
- **Elementais só em fusões:** Ignite, Frost, Conductor e Detonation **não caem mais como carta solta** (nem como alternativa de categoria esgotada, que agora é um reforço ou "continuar"). IDs, runs salvas e o runtime dos Protocols continuam intactos.
- **Portas:** dizem "TRANSFORMAÇÃO", "ELITE · TRANSFORMAÇÃO", "REFORÇO" ou **"FUSÃO"** (quando há uma fusão disponível, ela vem na frente das cartas daquela sala). O mapa e a faixa de rota mantêm as siglas antigas.
- **Fusões (Resonance; no máximo 2 por run, regra antiga do grafo):**
  - **Tempestade Titânica** (Punhos Titânicos + qualquer outra transformação): concede Conductor + Detonation juntos; é o combo Titanic → Conductor → Detonation de antes, numa carta.
  - **Chuva de Meteoros** (Avanço em Cadeia + Meteoro, fogo): Q que acerta deixa cratera em chamas (2 m, 25% a cada 0,5 s por 3 s); o pouso do Meteoro chama um meteoro de fogo (2,6 m, 70%) em cada cratera recente (até 3, últimos 6 s).
  - **Tornado de Fogo** (Furacão + Réplicas, fogo): no fim do giro fica um tornado de 2,2 m que pulsa 30% a cada 0,4 s por 3 s.
  - **Olho do Ciclone** (Furacão + Ímã de Choque, gelo): o giro puxa até 2,5 m num raio de 4 m e congela o que acerta (2,5 s); no fim, cada congelado estilhaça (2 m, 60%).
  - **Caçada Gelada** (Passo Fantasma + Avanço em Cadeia, gelo): o dash congela quem marca (3 s); a Cadeia salta primeiro para os marcados, e cada salto num marcado devolve a carga (e gasta a marca).
  - **Punho do Juízo** (Punho Colossal + Réplicas, raio): quando o punho cai, um raio salta entre até 5 inimigos a até 7 m (35% cada).
  - **Cerca Viva** (Rastro Elétrico + Dash Explosivo, raio): o dash também deixa rastro elétrico; cada rastro novo se liga ao anterior por uma cerca de raios (40% a cada 0,4 s por 2 s, até 9 m).
  - **Queda dos Titãs** (já existia) continua como fusão, sem elemento.
- **Regras mantidas:** dano das fusões é derivado (sem Asura, cancelado com o encontro). O gelo usa o mesmo status do Frost: comuns congelam; Heavy/Elite/Boss só desaceleram (tetos do Frost). Escolher uma fusão numa elite não conta como Mutation.
- **Testes (Unity MCP):** compilação limpa, Console sem erros. EditMode novos `FusionRewardTests` 4/4 e `LoudBoonOfferTests` 4/4. Lote de rota, sorteio, ofertas, rapport e recompensas: 117/131 na primeira passada; as 14 falhas eram da regra antiga e foram ajustadas (53/53 reexecutados; simulações longas Gpr015 e rota real com 300 seeds 6/6). PlayMode `ETAPA5B` 7/7 e `ETAPA5A` 9/9. Regressão de runs, recompensas, Eclipse, expansões e Protocols: 45/50; das 5 falhas, 2 eram da regra antiga (ajustadas) e 3 não são da 5b (abaixo).
- **Testes alterados de propósito (regra antiga):** `ManualRunRandomizerTests` (recompensa não varia mais por seed; elite = 1 transformação; rota sem Protocol solto), `BoonRealRouteSimulationTests` (2–4 oportunidades de transformação, não 1), `Gpr015RewardAccessibilityTests` (≥1 Mutation e 0 Protocol solto), `BoonOfferCompatibilityTests` e `RetainedRunRewardTests` (categoria esgotada oferece "continuar", não Protocol), `BoonRewardSeedTests` (a sala 1 do teste vira reforço, porque agora é a abertura), `Fase1bRunPlayModeTests.OwnedUpgradesShapeTheNextRun` (a primeira sala tem pool maior que 4, então o reroll funciona; passou), `ManualPublishedRunPlayModeTests` (≥1 Mutation na sala 5). O peso máximo de carta (`Offer.SelectionWeight`) subiu de 2 para 1000, usado só pelas fusões.
- **Falhas que não são da 5b:** em `ManualPublishedRunPlayModeTests`, 3 testes de Arco/Lança falham porque essas armas estão travadas até a Fase 1d; o teste dos 4 caminhos para numa sala com a Guarda ("Mirror"), que bloqueia pela frente o golpe de teste (Etapa 3), e depois também passaria por Arco/Lança.
- **Não testado:** nada jogado com as mãos. Sensação, equilíbrio (a run tem ~40% menos boons; talvez a vida dos inimigos precise cair), legibilidade das fusões (gray-box: anéis, esfera de fogo, cilindro laranja, linhas de raio) e a frequência real com que uma fusão fica disponível. O artefato **Protetor Bucal** (+1 carta em elite) agora sobrepõe a regra nova e só vale sem "Quarta opção": precisa de um efeito novo.
- **O que jogar:** 2–3 runs. A porta diz bem o que vem? Uma escolha por sala pesa mais? As elites (4 cartas) dão vontade de lutar contra elas? Conseguiu fechar uma fusão? Ela se vê em 10 s? A run ficou fácil ou difícil demais com menos boons?

### Protetor Bucal — "Guarda alta" (14/11/2026) — implementado, aguardando playtest, sem commit
Efeito novo escolhido pelo desenvolvedor, porque a elite já mostra 4 cartas na 5b. Com o artefato equipado, o primeiro golpe que você levaria em cada sala é bloqueado (sem dano, texto "BLOQUEADO" e anel ciano); o resto da sala segue normal. Usa o mesmo filtro de dano do bloqueio frontal da Guarda, então as i-frames do dash vêm antes. ID do artefato e save intactos. Código em `Core/Run/MouthguardHighGuard.cs`.
- **Testes (Unity MCP):** PlayMode `ETAPA5BMouthguardBlocksOnlyTheFirstHitOfTheRoom` + `Fase1cRapportPlayModeTests` 7/7; EditMode `Fase1cRapportTests` 10/10. Console sem erros.
- **O que jogar:** equipar o Protetor Bucal no armário e entrar numa sala: o primeiro golpe deve sumir com "BLOQUEADO", e o segundo deve doer.

### Etapa 5c — eventos nos corredores (14/11/2026) — implementada, aguardando playtest, sem commit
Pedido do playtest de 14/11 (corredores iguais, sem nada para fazer). Os 4 eventos foram aprovados pelo desenvolvedor. Números provisórios. Plano em `Core/Run/CorridorEventPlan.cs`, objeto em `Core/Run/CorridorEvent.cs`, efeitos em `Core/Run/ProgressionDirector.Corridors.cs`.
- **Regra:** cerca de 60% dos corredores têm um evento, escolhido pela seed da run (a mesma rota sempre tem os mesmos eventos), nunca o mesmo tipo duas vezes seguidas. O evento fica no meio do trecho reto mais longo do corredor, com um anel no chão.
- **Cache de dados** (cubo ciano girando; encostar): +3 a 6 Fragmentos.
- **Memória do Dante** (monitor quebrado; encostar; 1 ou 2 por run, toda run com eventos tem pelo menos uma): uma lembrança curta da vida do Dante e, logo depois, a resposta da Ico. São 6 lembranças (primeira versão escrita por mim, em `DanteMemories`, para você revisar), sem repetir na run.
- **Aposta corrompida** (cubo magenta tremendo; tecla de interação): perder 15% da vida máxima por 10 a 15 Fragmentos. Recusa se a vida estiver baixa demais. O custo é pago, não é um golpe: nunca mata e não é bloqueado pela Guarda alta nem pelas i-frames (`Actor.PayHealth`).
- **Ponto de reparo** (cruz verde; encostar; no máximo 1 por run): +10% da vida máxima.
- **Testes (Unity MCP):** compilação limpa, Console sem erros. EditMode `CorridorEventPlanTests` 2/2 (seed, ~60%, limites, sem repetição, os 4 tipos aparecem). PlayMode `ETAPA5C` 1/1 numa run publicada de verdade (eventos criados nos corredores, cada um resolve uma vez, Fragmentos e vida corretos, pagamento de vida para em 1 HP). Regressão Fase 1b, Fase 1c, recompensas, RUN00 publicado, Etapa 3 e 5b: 26/26.
- **Não testado:** nada jogado com as mãos. Se os eventos se veem bem na câmera, se o encostar dispara sem querer, o texto das lembranças e se 60% é a dose certa.
- **O que jogar:** uma run olhando os corredores. Dá vontade de pegar os caches? As lembranças e a Ico funcionam? Você aceitou a aposta, e o trato pareceu justo?

### Etapa 5d — elite "Maestro das Marionetes" (14/11/2026) — implementada, aguardando playtest, sem commit
Ideia do desenvolvedor (uma elite que comanda os próprios soldados, como um mestre de marionetes), refinada em 14/11: a reposição é lenta e o Maestro ataca só através dos bonecos, com golpes coordenados ou individuais. Números provisórios. Código em `Characters/Enemy/MaestroOfPuppets.cs` e `Core/Run/ProgressionDirector.Maestro.cs`; modo comandado em `EnemyAI` (`SetCommanded`/`TryCommandAttack`).
- **Sala de elite:** depois do sorteio, os comuns da sala viram **5 Marionetes** (Grunts com 60% da vida e 70% do dano, tingidos de lilás) nas posições sorteadas. A elite (o `Magic_Haste` de antes) vira o **Maestro**. O sorteio, as seeds e as salas 09/09B não mudam.
- **Fios:** cada Marionete fica ligada ao Maestro por um fio de luz; o fio fica vermelho e grosso quando ela recebe uma ordem.
- **Marionetes nunca atacam sozinhas:** chegam perto e esperam ordem.
  - **Golpe individual:** a cada 2,5 s, a Marionete mais perto de você soca, com aviso de 0,8 s.
  - **Golpe coordenado:** a cada 7 s, todas preparam o golpe juntas (aviso de 1 s) e batem no mesmo instante.
- **Tropeço:** um dash começado até 0,35 s antes da batida coordenada deixa o Maestro **EXPOSTO** (dano dobrado por 2 s).
- **O Maestro** não ataca. Mantém uns 7 m de distância e foge quando você chega a menos de 5 m.
- **Reposição:** 1 Marionete a cada 12 s, só quando restam menos de 3. As repostas não dão moedas/Fragmentos.
- **Quando o Maestro cai:** "FIOS CORTADOS" e todas as Marionetes desabam na hora.
- **Testes (Unity MCP):** compilação limpa, Console sem erros. EditMode `MaestroRoomPlanTests` 1/1. PlayMode `ETAPA5D` 2/2 com os prefabs reais da elite e do Grunt (comandadas, ataque coordenado sincronizado, tropeço no dash, dano dobrado, todas caem com o Maestro). Regressão PlayMode de IA, arquétipos, salas-pacote, variedade, Etapa 3, RUN00 publicado, Fase 1b/1c, 5b e 5c: 61/61. EditMode de sorteio e rota (Etapa 3, 03/04/09/09B, randomizer, corredores, fusões): 32/32.
- **Não testado:** nada jogado com as mãos. O Maestro anda sem animação de caminhada (a IA dele fica desligada) e a fuga pode prendê-lo num canto; a leitura dos fios na câmera; se o tropeço no ritmo é perceptível; equilíbrio de 5 Marionetes batendo juntas.
- **O que jogar:** numa run normal, escolher a porta "ELITE · TRANSFORMAÇÃO". Dá para ler quem manda? O golpe coordenado é desviável? O tropeço com dash aparece? Matar o Maestro e ver todas caírem dá a sensação certa?

### Playtest da 5d (14/11/2026) e Etapa 5d.1 — Maestro mais pensado e inimigos travados — implementada, aguardando playtest, sem commit
**Playtest:** todos caírem com o Maestro é legal; 5 Marionetes não é injusto, foi **fácil demais**. O Maestro só corria ("inimigo perto, saia de perto") e era chato de alcançar; os golpes das Marionetes não ameaçavam (dava para andar pela sala e nunca ser acertado). Alguns inimigos travavam parados no lugar, mesmo com o jogador perto.

**Inimigos travados — duas causas achadas reproduzindo uma run no Editor:**
- **Investida presa num laço infinito** (`EnemyCombatActions`, Charger e Lunge do Grunt/Rush): quando faltava menos de 1 mm de percurso, o NavMeshAgent não andava e a condição de saída ignorava passos tão pequenos. O inimigo ficava para sempre dentro do ataque. Corrigido: sem progresso, a investida termina.
- **Investida bloqueada repetida no lugar:** encostado numa cobertura (Charger a 0,08 m da borda do NavMesh), o golpe desistia antes do aviso e recomeçava sem fim, parado. Agora o inimigo contorna andando até o jogador por 1,2 s antes de tentar de novo.
- **Rede de segurança:** um ataque que durar mais de 8 s é cancelado com um aviso no Console ("attack stuck"). Se aparecer no seu playtest, me mande a linha.

**Maestro, com a skill `game-ai` (máquina de estados + pontuação de posição):**
- **Reposicionar:** a cada 0,8 s pontua 10 lugares possíveis (ficar a ~6,5 m de você, ter Marionetes entre vocês dois, fugir de paredes e cantos, não atravessar a sala por pouco ganho) e anda até o melhor, a **3,2 m/s** (você anda a 5): dá para alcançá-lo.
- **Reger:** cada ordem planta os pés dele (0,5 s no golpe individual, ~1,2 s no coordenado). É a janela para chegar.
- **Encurralado** (você a menos de 3 m): ele para de reger, chama as 2 Marionetes mais perto para o lado dele e dá passos curtos ao longo da parede, em vez de fugir correndo.
- Ele usa a IA própria só para andar (anima a caminhada); a escolha de para onde ir é dele.

**Marionetes mais ameaçadoras:**
- Entre as ordens, mantêm um **cerco de 3,2 m em volta de você** e acompanham quando você anda (desvio entre elas desligado, porque elas se travavam apertadas em volta do jogador).
- **Golpe individual a cada 1,6 s:** fio vermelho por 0,45 s e então uma **investida curta (até 4,5 m)**; soco se estiver colada.
- **Golpe coordenado a cada 6 s:** fios vermelhos juntos por 0,7 s e todas investem ao mesmo tempo (1 s de aviso no total). Dash no ritmo continua deixando o Maestro **EXPOSTO**.
- Vida 60% → **80%** e dano 70% → **100%** do Grunt.
- **Medição ao vivo (Editor, jogador parado no meio da sala de elite):** ~120 de dano em 6,6 s com as Marionetes antigas presas em volta; depois da correção elas andam até o cerco (~2,5 m/s) e seguem batendo.

- **Testes (Unity MCP):** compilação limpa, Console sem erros. PlayMode `ETAPA5D` 3/3 (cerco, ordem coordenada e aviso juntos, Maestro parado ao reger, encurralado chama 2 guardas, velocidade 3,2, tropeço e queda de todas). Regressão de IA, arquétipos, Hooker, salas-pacote, Etapa 3, RUN00 publicado, Fase 1b/1c, 5b e 5c: 63/64; a falha (`ETAPA3PublishedGruntLungeClosesTheGapAndHits`) passou ao repetir — depende da seed: às vezes o Grunt do teste nasce com a faixa bloqueada pela geometria da sala.
- **Não testado com as mãos:** se o Maestro agora "parece pensar", se alcançá-lo ficou bom, se as investidas das Marionetes são desviáveis e justas, e se a correção dos travados resolveu o que você viu.
- **O que jogar:** uma sala de elite andando em volta do Maestro; e salas normais prestando atenção em inimigos parados (se algum travar, olhe o Console).

### Etapa 5e — salas especiais: loja e desafio (14/11/2026) — implementada, aguardando playtest, sem commit
As duas salas foram aprovadas pelo desenvolvedor. A elite já era opcional (fica numa bifurcação). Números provisórios. Plano em `Core/Run/SpecialRoomPlan.cs`; salas em `Core/Run/ProgressionDirector.SpecialRooms.cs`; balcão em `Core/Run/ShopStand.cs`.
- **Como entram:** depois do sorteio e da sala serena, com seed própria, as salas são convertidas. Salas de transformação, elites e a sala serena nunca são convertidas; o sorteio e as salas 09/09B não mudam.
- **Loja (toda run):** fica numa sala de bifurcação livre; se a sala serena já tiver ficado com ela, numa luta de reforço. A porta e o mapa dizem "LOJA". É uma sala sem luta com um vendedor (uma peça corrompida do Desconhecido). [tecla de interação] abre o menu; [1] cura de 30% por 15, [2] um reforço à escolha entre 3 por 30, [3] +1 nova rolagem para a próxima recompensa por 20. Só gasta os **Fragmentos desta run**, e o que é gasto **sai do saldo do Nexus** (`MetaProgressStore.TrySpendRunFragments`). O contador de Fragmentos da run mostra o saldo que sobra.
- **Sala-desafio (60% das runs):** uma luta de reforço que não esteja na bifurcação da loja. A porta diz "DESAFIO TEMPO/INTOCADO/SÓ SKILLS · ...". Uma regra sorteada aparece no topo da tela durante a luta: **vencer no tempo**, **não passar do limite de golpes** (números na linha de 22/12 abaixo) ou **só dano de skills** (um soco básico que acerta perde o desafio). Cumpriu: depois da recompensa normal, abre uma **transformação extra** à escolha entre 3 (reforço, se não sobrar transformação). Falhou: só a recompensa normal.
- **Desafio mais justo (22/12/2026, após playtest; provisório, falta jogar):** o limite segue os inimigos do início da luta (invocados não contam). INTOCADO: 3 golpes com até 4 inimigos, +1 a cada 2 extras, máximo 6 (11 inimigos = 6); uma rajada de 1 s gasta um golpe só, e a linha do topo fica azul com "rajada não conta". TEMPO: 35 s com até 4 inimigos, +3 s por extra (11 = 56 s). SÓ SKILLS não mudou. Testes focados: EditMode 11/11, PlayMode 3/3.
- **Escolha extra** (desafio e loja): uma escolha de cartas fora da recompensa da sala (`RunBoons.OfferBonusChoice`), na mesma tela C05.
- **Testes (Unity MCP):** compilação limpa, Console sem erros. EditMode `SpecialRoomPlanTests` 1/1 (80 seeds: loja em toda run, desafio em ~60%, as 3 regras aparecem, nunca na bifurcação da loja, nunca em sala de transformação). PlayMode `ETAPA5E` 2/2 numa run publicada (seeds fixas): andar até a loja, comprar cura, rolagem e carta, saldo descontado até acabar; andar até o desafio, cumprir e receber a transformação extra. Regressão: EditMode de rota, mapa, rapport, meta-progressão, corredores, fusões, Maestro 89/89; PlayMode de runs, recompensas, rapport, RUN00 publicado, Etapas 3, 5b, 5c e 5d 36/36.
- **Não testado:** nada jogado com as mãos. Os preços, se a loja vale a pena contra guardar para o terminal, se as regras do desafio são justas (35 s pode ser apertado em sala grande) e a leitura do texto no topo da tela.
- **O que jogar:** uma run passando pela loja e, se aparecer, pelo desafio. Você compraria algo ou guardaria para o Nexus? A regra do desafio é clara na porta e durante a luta? A transformação extra parece um prêmio que vale o risco?

### Playtest da loja (14/11/2026) e ajuste — implementado e testado, aguardando playtest, sem commit
- **Playtest:** compraria a cura e a rolagem; a carta de reforço não valeria a pena. Pediu a chance de vir um Easter Egg por um preço mais alto, e que a loja não apareça nas primeiras salas (não dá tempo de juntar Fragmentos).
- **Feito:** a carta saiu. A loja agora vende [1] cura de 30% (15), [2] mais uma rolagem na próxima recompensa (20) e, em **40% das lojas**, [3] **um Easter Egg (60)**, um por loja, entregue como os outros presentes. A loja só aparece numa sala que, em qualquer caminho, vem depois de **pelo menos 3 lutas** (`SpecialRoomPlan.MinEncountersBeforeShop`); sem sala assim, a run fica sem loja.
- **Testes (Unity MCP, depois de reconectar):** compilação limpa, Console sem erros. Junto com a revisão de textos: EditMode 93/93 (loja, mapa, ofertas, fusões, rapport, corredores) e PlayMode 20/20 (`ETAPA5E`, pausa/mapa, Punhos Titânicos, recompensas, rapport, 5b, 5c). Uma expectativa da revisão de textos foi corrigida: o mapa da pausa espera "Reforço" na primeira sala, mas desde a 5b ela é transformação; agora aceita os dois.

### Revisão dos textos do jogador (14/11/2026) — feita, **não compilada nem testada** (Unity MCP desconectado), sem commit
- **Feito:** passei a skill de humanizer em todo texto visível da Manopla e da run. Cartas com uma frase curta de efeito; "Detalhes" sem jargão interno (Launch, hurtbox, HP/postura, causal, Burn/Chill, Heavy/Elite/Boss, Protocol, Augment, Duo, skill); mapa, legenda e objetivo da run sem nomes em inglês ("Repair", "Boss", "Technique", "Protocol", "Mutation", e a fase/resultado, que apareciam como enum); tela de resultado, HUD, toasts, pausa e cabeçalho da recompensa. Números, IDs, nomes de boons, chaves de diálogo e comportamento não mudaram. Arquivos: `RewardChoicePresentation`, `RunModifierPresentation`, `ProtocolOfferPresentation`, `GauntletAuthoring`, `EclipseBoonCatalog`, `GauntletExpansionCatalog`, `TitanicFistsDefinition`, `ManualRewardCatalog`, `RunBoonOfferCatalog`, `ManualRouteMapPresentation` (novo `KindName`), `RunMapDiscoveryPresentation`, `ManualRunUI`, `RunRewardUI`, `RewardSelectionView.Synthesis05`, `RunResultsModel/View`, `PlayerHUD`, `PauseMenuUI`, `ProgressionDirector.Encounter/Rapport/SpecialRooms` (só toasts), `Rapport` ("Titan Fall" → "Queda dos Titãs"), `PrologueScript` ("nos dois" → "nós dois").
- **Antes / depois (os mais visíveis):**

| Onde | Antes | Depois |
|---|---|---|
| Família da carta | MUTAÇÃO / PROTOCOLO / TÉCNICA | TRANSFORMAÇÃO / EFEITO / REFORÇO |
| Nível da carta nova | NOVA REESCRITA | NOVO |
| Carta Condutor | Seus acertos encadeiam descargas entre inimigos. · Descargas respeitam paredes e alvos válidos. | Seus acertos soltam descargas que pulam entre inimigos. · Paredes bloqueiam as descargas. |
| Carta Detonação | Abates por impacto detonam os inimigos próximos. | Inimigos que você mata explodem e ferem quem está perto. |
| Carta Asura Cadenciada | Conduza a sequência de Asura com três pressionamentos. · …espera sem proteção. | Solte o Asura em três toques, no seu ritmo. · …na espera você fica sem proteção. |
| Detalhes do Epicentro | E: impactos frontais → impactos radiais centrados no jogador… ShockRing é o mesmo conteúdo… | E: os impactos saem em círculo ao seu redor, com +20% de raio… |
| Detalhes de Geada | …de chance de Chill… Heavy/Elite/Boss apenas desaceleram… | …de chance de gelar o alvo… pesados, elites e chefes só ficam lentos… |
| Rodapé de efeito | Protocol • Rank 0 → 1/3 · Efeitos de Protocol não geram energia Asura. | Efeito · nível 0 → 1/3 · Estes efeitos não enchem o Asura. |
| Mapa (resumo) | Technique + 2 Protocol · 1 adversários · Repair · Boss / extração | Reforço + 2 Efeitos · 1 inimigo · Recuperação · Chefe / extração |
| Mapa (bloqueio) | Adquira uma Mutation nesta run antes de enfrentar o Boss. | Pegue uma transformação nesta run antes de enfrentar o chefe. |
| Objetivo da run | C1 · Encounter · [M] mapa / Resultado: Dead | C1 · em combate · [M] mapa / Você caiu · voltando ao Nexus |
| Resultado | Dano efetivo · Nativo · Secundário incluído · Overkill · Crédito letal confirmado | Dano causado · Direto · De efeitos · Dano além da vida do alvo · Inimigos derrotados por você |
| Toast | Sala serena. Respire — e pesque, se quiser. | Sala serena. Respire e, se quiser, pesque. |

- **Testes atualizados de propósito (não rodados):** `ManualRouteMapPresentationTests`, `RunMapDiscoveryPresentationTests`, `PauseMapVisibilityPlayModeTests` (agora "Refor"), `TitanicFistsPlayModeTests` (de "LMB" para "tornado"), `RunExp03RewardTests.Production06` ("SEM ESCOLHA"). Os outros testes de texto que achei por busca continuam batendo ("mais alvos", "tornados", "NÍVEL 1 → 2", "ASURA CADENCIADA", "recompensa pendente", "insuficientes").
- **Não feito:** textos de Arco e Lança (pausados) e os rascunhos desligados de `BoonReworkCatalog`; abreviações do mapa TEC/PRO/MUT; diálogos do Nexus, prólogo, eventos de corredor e Maestro (já estavam bons, só uma correção de digitação); loja (`ShopStand`/`SpecialRoomPlan`, de outra sessão); travessões usados como separador em `MetaUpgrades` e nos artefatos, presos a testes.
- **Testado depois (Unity MCP reconectado):** compilação limpa e os 5 testes acima passaram (um ajustado; ver a seção da loja). Legenda do mapa com "Transformação"/"Recuperação" pode ficar apertada em 103 px.
- **O que jogar:** uma run até o chefe abrindo o mapa (resumo, legenda, bloqueio do chefe), lendo cartas e "Detalhes" de uma transformação e de um efeito (fogo/gelo), olhando o objetivo no topo e a tela de resultado no fim.

### Etapa 5N · N1 — Nexus novo em blockout cinza (14/11/2026) — implementada, aguardando playtest, sem commit
Planta aprovada em 14/11 (ver "Etapa 5N" no roteiro). Construída por **Tech Guy ▸ Nexus ▸ Construir ilha (Etapa 5N · N1)** (`Editor/NexusIslandBuilder.cs`), na cena `NexusBlockout` de sempre.
- **Ilha única de 30 × 18 m**, com a câmera olhando para o norte. Parede alta só ao norte, muretas baixas nos lados e uma borda baixa ao sul (o lado da câmera fica aberto). As placas de texto saíram: cada área se lê pelo piso e pela forma.
- **Onde ficou cada coisa:** chegada no meio da praça (0; −4,5) com o arquivo de resultados ao lado; **portal ao norte**, a 11 m da chegada (uns 2 s andando), sobre um tablado ciano com uma linha no chão até ele; **oficina da Ico a oeste**, com os 3 pedestais a 4 m um do outro (antes 3 m, com as áreas de interação se sobrepondo) e o **armário de artefatos** no canto noroeste; **canto do Desconhecido a leste**, com o terminal; **treino a sudoeste**, com o boneco; **3 vagas corrompidas** (piso magenta e cacos) a sudeste para os futuros NPCs resgatados.
- **Preservado:** todos os objetos de jogo foram só movidos (pedestais, portal, arquivo, boneco, terminal, armário, jogador, câmera, UI), então referências, interações e save continuam os mesmos. O NavMesh foi refeito **no mesmo asset** (mesmo GUID). Sem scripts faltando na cena.
- **Testes (Unity MCP):** compilação limpa, Console sem erros. Caminho a pé da chegada até portal, pedestais, terminal, armário, treino e vagas: todos completos. PlayMode do Nexus, rapport, Fase 1b, prólogo, resultado e interação: 27 passaram, 2 ignorados por perfil; **6 falharam, todos testes de clique para mover que já estão na quarentena F0** (`NexusSpatialJourney` Journey720/1080 e 4 de `NexusUsability`). EditMode de cena e prólogo 36/36. Capturas em `Library/GameplayObservation/5N`.
- **Não feito (fica para N2/N3):** arte 2.5D, silhuetas cobertas para Arco e Lança nos pedestais, presença visual dos NPCs resgatados nas vagas.
- **Não testado:** nada jogado com as mãos. Se a planta se lê sem placas, se a distância até o portal é boa, se a câmera mostra o que precisa, e se a parede alta do norte esconde algo.
- **O que jogar:** entrar no Nexus e ir direto ao portal; depois dar a volta pela oficina (pedestais e armário), pelo Desconhecido e pelo treino. Algo ficou longe, apertado ou difícil de achar?

### Etapa 5N · N1b — o Nexus em 5 salas (14/11/2026) — implementada com pinturas em alta resolução (N2b), aguardando playtest
**Playtest da N1:** a ilha ficou pequena e sem a sensação de andar entre salas com uma apresentação própria; o 2.5D parecia esquecido. Pesquisa do hub do Hades: casa com salas de função clara (salão, quarto, arena de treino com a única saída), que cresce com projetos, com NPCs circulando e cenário pintado em 2D sobre câmera fixa (fontes no resumo da conversa de 14/11). Trazemos os princípios, não a planta nem o visual.
- **Planta aprovada (5 salas ligadas por passagens curtas):** **Saguão de Reconexão** (22 × 16 m, chegada e resultado), **Pátio da Travessia** ao norte (18 × 14, boneco de treino e o portal, a única saída), **Oficina da Ico** a oeste (16 × 12, pedestais a 4 m um do outro e armário), **Laboratório do Desconhecido** a leste (14 × 12, terminal) e **Quarto do Dante** ao norte do Laboratório (10 × 10, mesa com monitor, por enquanto só visual). Duas **portas seladas** (magenta) para as salas que os NPCs resgatados vão abrir.
- **Apresentação por sala:** a câmera enquadra a sala em que você está (`NexusRoomFraming` + `NexusRoom`) e desliza até a próxima quando você passa pela porta; na primeira entrada de cada visita aparece o título e uma frase curta; cada sala tem a sua luz e o seu tom de piso.
- **Construção:** **Tech Guy ▸ Nexus ▸ Construir casa em salas (Etapa 5N · N1b)** (`Editor/NexusHouseBuilder.cs`) na mesma cena `NexusBlockout`. Os objetos de jogo só foram movidos; NavMesh refeito no mesmo asset (mesmo GUID); caminho a pé até todas as estações; as portas seladas não deixam passar.
- **2.5D — pintura com o Runware:** referências de cada sala capturadas no ângulo do jogo em `Assets/_Project/Art/Nexus/References`. O script `Tools/Art/runware_paint.py` (prompts em `Tools/Art/nexus_rooms.json`) envia cada referência ao Runware (imagem para imagem, mantendo planta e perspectiva) e salva as pinturas em `Assets/_Project/Art/Nexus/Painted`. A chave vem só da variável de ambiente `RUNWARE_API_KEY`. Teste a seco feito; **nenhuma imagem gerada ainda**.
- **Pintura gerada localmente (grátis), 14/11 à noite:** o Runware pediu créditos, então instalamos o **ComfyUI** em `C:\Tools` com **SDXL base**, **ControlNet Union** (segura a planta pelos contornos da referência) e **DreamShaper XL Turbo** (modelo de ilustração). Script `Tools/Art/comfy_paint.py`. Melhor ajuste: `--model DreamShaperXL_Turbo_v2_1.safetensors --turbo --strength 0.9 --cn-strength 0.8 --cn-end 0.75`. Resultado em `Assets/_Project/Art/Nexus/Painted/*-ds-*.png`: planta respeitada, visual neon detalhado; o Quarto do Dante ainda confunde a mesa com a sala. Tudo que foi instalado e como remover: `Tools/Art/DESINSTALAR.md`.
- **N2 — pinturas aplicadas (15/11/2026):** o desenvolvedor aprovou a versão 2 de cada sala. Cada pintura é **projetada** sobre o piso e as paredes da sua sala a partir da pose exata da captura (45°, campo de visão de 60° calibrado contra a referência, 16:9), com o shader `TechGuy/ProjectedPainting` (sem luz: a pintura já traz a iluminação). Menu **Tech Guy ▸ Nexus ▸ Aplicar pinturas 2.5D (Etapa 5N · N2)** (`Editor/NexusPaintingApplier.cs`), materiais em `Assets/_Project/Art/Nexus/Materials`. Colisores e NavMesh não mudaram. A matriz do projetor bate com a de uma câmera real (diferença < 0,00001).
- **Testes (Unity MCP):** compilação limpa, Console sem erros; PlayMode do Nexus, rapport, Fase 1b, prólogo, resultado e interação 27/27; capturas pela câmera do jogo das 5 salas em `Library/GameplayObservation/5N`.
- **Problemas vistos nas capturas:** (1) **Quarto do Dante** — a IA pintou a sala como uma mesa gigante com teclados; precisa de outra referência ou outro texto. (2) Objetos pintados no chão (ferramentas e a plataforma ciano da Oficina) não têm colisão: o jogador anda por cima. Pelo contrato do 2.5D, ou ganham colisor, ou a pintura deve deixar o chão livre. (3) Pedestais, armário, terminal, portal e boneco continuam com a aparência cinza por cima da pintura. (4) Quando a câmera chega mais perto que a captura, a pintura fica um pouco borrada (gerar em resolução maior resolve).
- **Testes (Unity MCP):** compilação limpa, Console sem erros. PlayMode do Nexus, rapport, Fase 1b, prólogo, resultado e interação 27/27. Capturas da visão geral e do enquadramento em `Library/GameplayObservation/5N`.
- **N2b — alta resolução e câmera nova (15/11/2026, feita sozinha de madrugada como combinado).**
  - **Feito:**
    - Pinturas em ~2016 × 1152 (antes 1024 × 576). O `comfy_paint.py` ganhou `--hires` (pinta em 1344 × 768, amplia 1,5× e repassa de leve, denoise 0,35) e `--upscale-from` (amplia uma pintura já aprovada com repasse leve 0,3).
    - Saguão e Laboratório são as versões 2 aprovadas, só ampliadas. A figura no meio do Laboratório já estava na versão aprovada.
    - Oficina, Pátio e Quarto foram refeitos com piso limpo e só o que existe no jogo; textos novos em `Tools/Art/nexus_rooms.json`, agora com um `negative` por sala. Oficina: bancada com 3 pedestais, armário e porta magenta. Pátio: portal no tablado, boneco sobre marcas e porta selada. Quarto: piso à vista e mesa pequena com monitor e cadeira na parede do fundo, sem mesa gigante.
    - Escolhi a versão 1 de cada sala; as outras ficaram em `Painted/*-hd-2.png` para comparar. O jogo usa `Painted/*-hd.png`, com textura de até 4096 e sem reduzir para potência de 2.
    - **Câmera** (`NexusRoomFraming`): segue sempre o jogador com amortecimento de 0,15 s, presa ao retângulo da sala atual com margem de 1,5 m. Na troca de sala, o próprio retângulo desliza em 0,6 s (smoothstep), em vez de a câmera "mirar" num ponto novo. Na borda ela continua acompanhando 40 % do movimento, então se inclina para a porta em vez de parar e depois atravessar a sala de uma vez. O foco é atualizado antes da câmera, para nunca ficar um quadro atrasado.
  - **Testes (Unity MCP):**
    - Compilação limpa e Console sem erros novos. PlayMode do rapport, Fase 1b, prólogo, resultado e interação: 27/27.
    - Caminhada do Saguão até a Oficina com `SetDestination`: nenhuma inversão de direção; maior passo 0,07 m por quadro; pico de 9,4 m/s (≈0,16 m por quadro a 60 fps). O único quadro acima de 0,5 m foi uma travada de 0,4 s do próprio Editor durante a medição.
    - Capturas das 5 salas pela Nexus Camera em `Library/GameplayObservation/5N2b`: nítidas, alinhadas e com piso limpo; o Quarto lê como quarto.
  - **Não feito:** pedestais, armário, terminal, portal e boneco ainda são a geometria cinza por cima da pintura. A cadeira pintada no Quarto e a figura do Laboratório não têm colisão.
  - **Não testado:** nada jogado com as mãos; a sensação da câmera nova é com você.
  - **O que jogar:** atravessar Saguão → Oficina → Saguão → Pátio → Laboratório → Quarto. A troca de sala ainda incomoda? Se sim, diga se prefere mais rápida, mais lenta ou com a câmera presa mais firme à sala. A nitidez agora basta?
- **Não testado:** nada jogado com as mãos. A sensação de andar entre salas, o tempo da transição da câmera, o tamanho de cada sala e a leitura dos títulos. O Laboratório ficou escuro demais no cinza (a pintura resolve).
- **O que jogar:** entrar no Nexus e visitar as 5 salas. A câmera enquadrando cada sala agrada? Alguma sala está grande ou pequena demais? O caminho até o portal ficou longo?

### Etapa 5N · N3 — estações pintadas e pinturas em 4032 × 2304 (15/11/2026) — implementada, aguardando playtest, sem commit
- **Decidido com você:** as estações recebem a própria pintura da sala projetada sobre elas, em vez de cartões pintados à parte. O que brilha, se mexe ou mostra estado continua 3D.
- **Feito:**
  - **Nitidez:** as 5 pinturas ampliadas com o **Real-ESRGAN** para 4032 × 2304 (`Painted/*-uhd.png`), pelo novo `Tools/Art/comfy_tile_upscale.py --esrgan`.
    - Testei antes um repasse em blocos com o modelo de pintura: em 0,3 quase não mudou, e em 0,42 começou a inventar (a base da cadeira virou um cabo). Descartado.
    - O modelo foi baixado com sua autorização e está no `DESINSTALAR.md`.
  - **Estações** (`Core/Meta/NexusPaintedStations.cs`): um quadro depois de a cena começar, as peças comuns de cada estação passam a usar a pintura da sala onde estão.
    - Pintadas: pedestais, bancada, portal (arco e base), arquivo, armário, terminal, mesa e cadeira do Dante, parede do console.
    - As passagens usam a sala mais próxima.
    - Continuam 3D: textos, armas, peças que brilham (anéis e varredura do portal, luzes de status, monitor), a tela do terminal, os artefatos dos nichos, o Desconhecido e o boneco de treino (ele reage aos golpes).
    - Hoje são 52 peças.
  - O menu **Aplicar pinturas 2.5D** usa as `-uhd` e configura esse componente.
- **Testes (Unity MCP):**
  - Compilação limpa, Console sem erros.
  - PlayMode do rapport, Fase 1b, prólogo, resultado, interação e Nexus: 27 aprovados e 2 ignorados (jornadas que pedem perfil desbloqueado).
  - Capturas das 5 salas em `Library/GameplayObservation/5N3`.
- **Não feito:**
  - As placas laranja sob as armas da Oficina continuam com a cor chapada (são do tipo "sem luz", que a regra mantém 3D).
  - As bordas das estações seguem o formato das peças cinza (quadradas).
- **Não testado:** nada jogado com as mãos. Na troca entre salas, as passagens podem mostrar a pintura esticada.
- **O que jogar:** andar pelas 5 salas e chegar perto das estações. A nitidez basta? Alguma peça ficou estranha pintada ou deveria ter continuado 3D?

### Travadas no Editor a cada poucos segundos (15/11/2026) — corrigido, sem commit
- **Causa medida (Unity MCP + Profiler, Nexus em Play Mode):**
  - Coletas de lixo de **~0,5 s** a cada ~5–7 s.
  - A coleta incremental estava desligada (`PlayerSettings.gcIncremental = false`) e a memória gerenciada do Editor estava em 1,48 GB. Cada coleta varria tudo de uma vez.
  - O jogo alocava ~18 KB de lixo por quadro.
- **Feito:**
  - Coleta incremental ligada (Player Settings). **Só vale depois de reiniciar o Unity.**
  - `GamePreferences`:
    - Nomes das chaves montados uma vez.
    - Teclas antigas lidas uma vez por quadro.
    - A normalização das teclas WASD só é refeita quando o PlayerPrefs muda.
    - Conversão KeyCode → tecla do Input System guardada em tabela.
    - O jogo continua vendo na hora qualquer mudança no PlayerPrefs.
  - `CameraOcclusionFader`: lembra as paredes que não podem ficar transparentes (as pintadas do Nexus) em vez de criar e descartar um objeto por quadro.
  - Resultado: o jogo caiu de ~18 KB para ~5 KB por quadro. O resto é IMGUI: 2,5 KB do Unity e 2,2 KB do painel-guia do `LobbyInteraction`.
- **Testes:** compilação limpa. EditMode `AsuraFinishControlTests` 15/15. PlayMode de entrada direta, Asura, resultado, Nexus e interação: 16 aprovados e 2 ignorados (os testes de jornada pedem um perfil já desbloqueado).
- **Depois de reiniciar o Unity (medido):** coleta incremental ativa. Em 26 s andando no Nexus (213 fps no Editor): mediana de 4,6 ms por quadro e p99 de 8,3 ms. As coletas agora custam **36–54 ms** (antes ~500 ms), cerca de uma a cada 4 s. A memória do Editor já começa em ~1,2 GB logo após reiniciar, então não é vazamento acumulado.
- **O que jogar:** andar no Nexus por um minuto. A trava a cada ~2 s sumiu? Ainda dá para notar um soluço leve de vez em quando?

## Roteiro de validação antes da próxima etapa (11/11/2026)
Preparação: com o jogo fechado, apagar `MetaProgress.json` (e `MetaProgress.v1.json`, se existir) em `%USERPROFILE%\AppData\LocalLow\DefaultCompany\T.G - Tech Guy\`. Salas-pacote ligadas (padrão). Jogar a partir do MainMenu. F9 pula para o boss.
1. **Input no Editor:** WASD, ataque, especial (botão direito), Q/E/R, dash, Esc. Sair do Unity (Alt+Tab) e voltar: tudo continua respondendo.
2. **Run 1 (morrer de propósito):** vida 700. Salas alternam Fornalha / Anzol. Na 2ª sala de combate, o NPC aparece preso (âmbar) desde o início, falando; vencer destrava (ciano); libertar cura 30%. Anotar os Fragmentos ganhos.
3. **Ameaça:** Shooter e SpreadShooter mostram linha/cone por ~0,6 s e dá para desviar andando de lado; Bomber e HazardCaster têm aviso legível; o Charger investe de longe; depois de um puxão do Hooker, há ~2,5 s sem novo puxão; o dash espera 1,2 s (indicador no HUD); Swarm cerca (bloqueio por corpo mantido).
4. **Nexus:** tela de resultado com Fragmentos e próxima meta; terminal com custos 20/40/50/60/75/90; a conversa toca uma vez e depois o terminal abre direto. Comprar Vida reforçada quando der.
5. **Run 2:** vida 900 com a Vida reforçada; sem cápsula (NPC já resgatado); vencer o boss (+10).
6. **Ao final:** em `MetaProgress.json`, conferir `fragments`, `upgrades`, `rescuedAllies`, `seenDialogues` e `runHistory`.
Perguntas para responder depois: a vida de 700 dá cuidado sem ficar injusta? O cooldown de 1,2 s no dash está certo? Os ataques de longe ficaram justos? O Hooker ainda prende? A economia está no ritmo (1ª compra em 1–2 runs)?

### Playtest do passe de ameaça 2 (11/11/2026)
- **Aprovado:** Vida reforçada funciona; Hooker sem loop, como combinado; dash com cooldown ficou melhor (pode subir mais); 1ª compra sai na 1ª run completa, ou em 2.
- **Melee quase não atacam.** O dano vem só do Bomber. Causa provável, por leitura de código, ainda não confirmada no Unity: a regra que limita a distância de espera ao alcance do golpe (`EnemyAI.PositioningAttackRange`) só vale para o Grunt; Rush (para a 2,0 m), Heavy (2,5 m) e Swarm (1,8 m) param fora do próprio alcance (~1,8 m ou menos) e só acertam se o jogador entrar.
- **Vida 700 ≈ infinita** com os inimigos como estão (consequência do item acima).
- **HazardCaster:** não causa dano no momento em que cria o chão, só quando o chão já existe; ataca rápido demais.
- **Avisos de longe ainda fracos**, exceto Sniper, Hooker e Charger. Bomber e HazardCaster não foram identificados.
- **Identificação:** todos usam o mesmo modelo; o desenvolvedor não consegue dizer qual inimigo é qual. Pedido: identificação visível para dar feedback.
- **Caminhos entre salas longos demais:** encurtar ou dar relevância. Ideias do desenvolvedor para recompensas de dash: cargas extras, golpes básicos que reduzem o cooldown.
- **Mana sem função:** as skills são usadas livremente. O desenvolvedor considera remover a mana e ajustar o HUD; quer opiniões antes.
- **Decisões (11/11/2026):**
  1. **Mana:** sai do jogador (custos 0, orbe fora do HUD; sistema interno mantido desligado). **Revisitar depois**, por exemplo quando Lança e Arco voltarem com recursos próprios.
  2. **Caminhos:** encurtar já; dar relevância depois (Fase 2: Fragmentos, emboscadas ou eventos no caminho).
  3. **Dash:** cooldown 2,0 s. Boons de dash (cargas extras, básico que reduz o cooldown) entram na frente de boons.
  4. **Ordem:** (a) legibilidade e ameaça: rótulo com o nome de cada inimigo, melee atacando dentro do alcance, avisos de longe mais fortes, HazardCaster ajustado; (b) mana, HUD e dash 2,0 s; (c) caminhos mais curtos. Uma frente por vez, cada uma jogável.

## Próxima etapa
**Decisão de 14/11/2026:** o Universo 2 fica para depois. Primeiro o prólogo e o Universo 1 têm de ficar muito bons de jogar; depois entram os próximos universos para fechar uma run completa.
1. ~~Playtests pendentes~~ — feitos em 14/11 (ver "Playtest de 14/11/2026"); lote de movimento 28/28.
2. **Etapa 5 — Fase 2: runs diferentes entre si** (escolhida em 14/11). 5a (boons barulhentos + dash) aprovada no playtest de 14/11. **5b (1 recompensa por sala + fusões) implementada em 14/11, aguardando playtest.** Depois: portas com tipo de recompensa e salas especiais, ~~caminhos com relevância~~ (5c, implementada em 14/11, aguardando playtest), ~~elite Comandante~~ (5d: Maestro das Marionetes, implementada em 14/11, aguardando playtest). ~~Salas especiais~~ (5e: loja e desafio, implementada em 14/11, aguardando playtest). **Etapa 5 completa no código; falta o playtest de 5b–5e.**
3. **Nexus novo (praça com docas):** feito em 23/12/2026; falta o playtest.
   - **Depois: Etapa 5f — Golpes**, começando pelo protótipo descartável 5f.1.
4. **Etapa 6 — boss do Universo 1** (direção A+C).
5. **Etapa 7 — sala de referência visual do U1.**
6. **Etapa 8 — Universo 2 noir** (Fase 1d), só depois disso.
Detalhes em `plano/ROTEIRO_PROXIMAS_ETAPAS.md`.

## Backlog
- Boss do Universo 1 aprovado tecnicamente, mas sem graça no playtest; redesign pendente (diagnóstico e direções A/B/C na revisão de inimigos de 10/11).
- Revive por run → artefato na Fase 1c.
- Inimigos passivos e ranged que fogem (playtest 1b): etapa 1 feita (aggro e orçamento de recuo); mix de papéis em aberto.
- ~~Tela "Escolha sua próxima jornada"~~: substituída em 21/12/2026 pela ordem sorteada dos universos (plano, seção 8).

## Decisões em aberto (do desenvolvedor)
- Nome do Desconhecido, se ele ganhar um ao ser "terminado". *(Decidido em 10/11/2026: o Desconhecido é um NPC inacabado do jogo do protagonista; ver `Docs/00_VISAO.md` → Narrativa.)*
- Terminal fechado até o 1º resgate ou versão mínima desde a 1ª run.

## Regras de processo
Uma frente por vez · cada etapa termina jogável · relatório de 1 página (Feito / Não feito / Não testado / O que jogar) · sem novos arquivos em `Docs/decisions/` por etapa · boon que não aparece em 10 s de vídeo não entra.
