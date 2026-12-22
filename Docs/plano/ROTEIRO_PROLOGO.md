# Tech Guy — Roteiro do prólogo (rascunho)

**Data:** 13/11/2026 · **Status:** rascunho com as decisões de formato tomadas (seção 6). A voz dos personagens é do desenvolvedor; as falas abaixo são ponto de partida. Nada implementado. **Próxima etapa de implementação, antes da Etapa 5.**
**Pedido:** o prólogo deixa de ser só um tutorial de controles e vira o **início da história**: o crunch, o despertar dentro do jogo e o encontro com o objeto que vira a Manopla (Ico).
**Base:** `Docs/00_VISAO.md` → Narrativa (10/11/2026) e as falas atuais da Ico e do Desconhecido em `Core/Meta/NexusDialogues.cs`.

---

## 1. Objetivo e regras

- **O que o jogador sente ao terminar:** "eu sou um dev preso no meu próprio jogo quebrado, essa coisa no meu braço me ensinou a lutar e fala demais, e a saída fica do outro lado dos universos".
- **Duração-alvo:** 8 a 12 min na primeira vez. Cutscenes somadas: no máximo ~3 min.
- **Jogável quase o tempo todo.** Cada cutscene é curta (15–45 s) e o jogador volta ao controle logo depois. Ensinar jogando, não lendo.
- **Ensina os controles vigentes:** WASD, mouse para mirar, LMB básico (jab, cross, uppercut), dash, Q/E/R, RMB Asura e a tecla de interação. Os prompts leem os bindings atuais (remapeáveis), nunca um texto fixo.
- **Protagonista: Dante.** Fala em voz alta, com a Ico e com quem aparecer (inclusive sozinho, resmungando). Texto curto em balões, sem voz gravada.
- **Obrigatório na primeira vez, cutscenes puláveis.** Cada cutscene pode ser pulada; o prólogo inteiro, não, na primeira vez. Depois dele, o MainMenu leva direto ao Nexus, como hoje, e "Repetir prólogo" continua no menu.
- **Cutscenes em formato misto:** painéis 2D estáticos para o mundo real (cena 0); câmera no motor para tudo que acontece dentro do jogo.
- **Gray-box primeiro.** A arte final está pausada; o prólogo usa as salas, inimigos e VFX que já existem, mais placeholders. A "feiura de placeholder" é parte da história aqui (o jogo está inacabado), então o gray-box já funciona como intenção.

---

## 2. Estrutura (6 cenas)

| # | Cena | Tipo | Duração | O jogador aprende |
|---|---|---|---|---|
| 0 | Madrugada de crunch | cutscene (mundo real) | ~45 s | quem ele é |
| 1 | Despertar no build quebrado | jogável | ~1,5 min | WASD, mouse, câmera |
| 2 | Sem arma | jogável | ~1 min | dash; que inimigos são perigosos |
| 3 | O objeto | jogável + cutscene da fusão | ~1,5 min | tecla de interação |
| 4 | Primeira luta, com a Ico narrando | jogável | ~3 min | básico, Q/E/R, Asura, telegraph |
| 5 | O apagador e a saída | jogável + cutscene | ~1,5 min | boon (tela C05), fuga, portal |
| 6 | Chegada ao Nexus | jogável curto | ~1 min | onde fica o lugar seguro e o objetivo |

---

## 3. Cenas

### Cena 0 — Madrugada de crunch *(cutscene)*
**Onde:** quarto/escritório escuro, 3h47 da manhã. Só a luz do monitor.
**Apresentação (decidido):** painéis estáticos estilo storyboard (3–5 quadros, câmera com leve movimento). É barato e separa visualmente o mundo real do mundo do jogo.

**Quadros:**
1. Close no monitor: o editor do jogo aberto. Título da janela: `TechGuy — build_0347`. Console com uma pilha de erros vermelhos.
2. Mesa: três copos de café, um post-it "DEMO SEXTA!!", o relógio do sistema marcando 03:47.
3. No monitor, de relance, uma pasta do projeto: `Personagens/NPC_desconhecido (TODO)`. *(Plante isso: é o Desconhecido. O jogador só vai entender depois.)*
4. Dante esfrega os olhos e fala sozinho: *"Só mais esse bug. Depois eu durmo."*
5. A visão embaça. O cursor pisca. Tela vai para o preto com um som de "build failed".

**Texto (opcional, um só cartão):** *"Ninguém viu quando ele desmaiou. Nem ele."*

---

### Cena 1 — Despertar no build quebrado *(jogável)*
**Onde:** uma sala do Universo 1 (tecnológico) **incompleta**: pedaços de chão faltando, blocos cinza sem textura, uma parede com o material rosa-magenta de "textura faltando", luzes piscando. Flutuando no ar, rótulos de debug esquecidos: `// TODO: colisão`, `spawn_point_03`.
**Abertura:** câmera desce do alto até o protagonista caído; ele se levanta (animação de levantar, ou fade se não houver).

**Jogador:** anda (WASD) e olha em volta (mouse). Prompt discreto: *[WASD] mover · [mouse] mirar*.

**Dante, falando sozinho (balões ao passar por pontos da sala):**
- Ao levantar: *"…Onde eu tô?"*
- Perto da parede magenta: *"Textura faltando?! Eu jurava que tinha corrigido essa."*
- Perto do rótulo `spawn_point_03`: *"Espera. Essa sala é minha. Eu fiz esse layout semana passada."*
- Na borda do chão quebrado: *"Isso não devia estar aberto. Eu nunca terminei essa parte."*

**Saída:** uma porta que se abre sozinha com um glitch. Corredor curto até a próxima sala.

---

### Cena 2 — Sem arma *(jogável)*
**Onde:** sala média, com cobertura.
**O que acontece:** inimigos aparecem com efeito de spawn quebrado (meio desenhados). São os do Universo 1: alguns **Swarm** e um **Grunt**. O protagonista não tem arma: os golpes dele não fazem nada (ou nem existem nesta cena).

**Jogador aprende o dash:**
- **Dante**, quando os inimigos aparecem: *"Eles não parecem amigáveis. E eu não tenho nada pra bater neles."*
- O Grunt prepara o golpe (telegraph visível). Prompt: *[Dash] esquivar*.
- **Dante**, depois do primeiro dash: *"Ok. Isso eu programei. O dash funciona… ufa. Pelo menos isso funciona."*
- **Dante**, ao ver a saída: *"Tem uma luz ali do lado. Qualquer lugar é melhor que aqui."*
- A sala se fecha atrás; o único caminho é seguir em frente, desviando. Inimigos perseguem, mas não dá para morrer aqui: abaixo de 30% de vida o jogador fica protegido (sem avisar), para ninguém travar no prólogo.

**Saída:** um corredor que leva para baixo, até uma câmara silenciosa. Os inimigos param na entrada, como se não pudessem entrar.

---

### Cena 3 — O objeto *(jogável + cutscene)*
**Onde:** câmara pequena, quase vazia, luz fria. No centro, flutuando, **o objeto**.
**Como ele é (decidido):** **não tem forma de manopla**. É um aglomerado de geometria que nunca termina de se montar: cubos e fios que se rearranjam o tempo todo, como um asset sem malha final. Pulsa devagar. Faz um som baixo.

**Jogador:** se aproxima. Prompt: *[Interagir] tocar*.
**Dante, ao chegar perto:** *"Isso eu não fiz. Tenho certeza que isso eu não fiz."*

**Cutscene da fusão (~40 s):**
1. A mão dele toca o objeto. O objeto **agarra a mão** de volta. *(Eco do nível 4 do rapport: "alguém me levava pela mão". Não explique agora.)*
2. Fios entram pelo pulso e sobem pelo braço, por baixo da pele, com luz correndo pelas veias até a cabeça. Câmera treme. Ele cai de joelhos e grita em balões: *"AAAH—"*, *"MEU BRAÇO!"*, *"PARA! PARA!"* (a dor aparece na tela antes da primeira piada da Ico).
3. **Flashes rápidos** (meio segundo cada, imagens em alto contraste): um saco de pancada balançando; luvas sendo amarradas; um jab, um cross, um uppercut em silhueta; um ringue vazio. É o boxe sendo "instalado".
4. Silêncio. O objeto agora **tem forma de manopla** no braço dele. A tela volta.
5. Primeira fala da Ico (balão saindo da manopla, não da boca dele; até dizer o nome, ela aparece como "??? (na sua mão)"):
   - **Dante:** *"…Ah… ah… O que… o que é isso grudado no meu braço?!"*
   - **Ico:** *"…Ai. Isso doeu em você ou em mim? Acho que nos dois. Ótimo começo."*
   - **Dante:** *"Você… fala?"*
   - **Ico:** *"Falo, soco e julgo. Nessa ordem, normalmente."*
   - **Ico:** *"Eu sou a Ico. Sim, a manopla. Não pergunta de onde eu vim, eu também não sei. E você?"*
   - **Dante:** *"Dante. Eu… acho que eu fiz este lugar."*
   - **Ico:** *"Então foi você que deixou o chão cheio de buraco. Que beleza. Tem gente lá fora querendo te desmontar na porrada, Dante."*
   - **Ico:** *"E agora você sabe boxe. De nada."*

---

### Cena 4 — Primeira luta, com a Ico narrando *(jogável)*
**Onde:** volta para a sala da cena 2 (ou uma parecida), agora para lutar. Os inimigos que ficaram na entrada estão esperando.
**Estrutura:** três ondas curtas. Cada onda ensina uma coisa. A Ico comenta em balões curtos, sem parar o jogo.

**Onda 1 — Básico.** Poucos Swarm.
- Prompt: *[LMB] golpe*.
- **Ico:** *"Jab, direto, uppercut. Igual no saco de pancada, só que esse saco bate de volta."*
- Depois do primeiro combo completo: *"Viu? Você tem talento. Ou eu tenho. Vamos dividir o crédito: 90 pra mim."*

**Onda 2 — Skills.** Grunts + Swarm.
- As skills Q, E e R aparecem uma por vez (prompt por skill, com ícone no HUD). Uma frase da Ico para cada, explicando **o que fazer**, não o nome técnico.
  - Skill de avanço: *"Aquele ali tá longe? Então vai até ele. Com força."*
  - Sequência de socos: *"Agora ele tá perto. Não deixa ele respirar."*
  - Skill de choque: *"Cercado? Empurra todo mundo de uma vez."*
  - Lembrete, se o jogador demorar: *"Tô esperando. Aquele botão não morde."*

**Onda 3 — Telegraph e Asura.** Um **Heavy** + Swarm.
- Quando o Heavy entra: **Ico:** *"Esse é dos grandes. Olha o chão quando ele levantar o braço."*
- Quando o Heavy prepara o slam: **Ico:** *"Tá vendo o chão brilhando? Isso é um 'sai daí' universal."*
- Se o jogador levar o slam: *"…Eu avisei. Com cores e tudo."*
- O medidor de Asura enche durante a onda. Quando enche: prompt *[RMB] Asura*.
  - **Ico:** *"Tá sentindo isso? Sou eu, cheia. Solta tudo no grandão."*
- Depois do Heavy cair: **Dante:** *"Eu… fiz isso?"* · **Ico:** *"Nós fizemos. Eu fiz a parte difícil."*

**Regras:** sem morte (mesma proteção da cena 2). Se o jogador demorar a usar uma skill, a Ico repete o lembrete uma vez, com outra frase.

---

### Cena 5 — O apagador e a saída *(jogável + cutscene)*
**Primeiro boon.** Ao fim da luta, aparece a tela de recompensas (C05) com 3 opções.
- **Ico:** *"Isso aí é código solto. Se eu engolir um, ele reescreve um golpe nosso. Só até a gente cair, então escolhe bem."*
- Depois da escolha: *"Hm. Gostei. Ou não. Vamos descobrir batendo em alguém."*

**O apagador (cutscene curta, ~30 s).** Prenúncio do boss final, sem mostrar quem é.
1. O som some. A sala inteira começa a ser **apagada** a partir de uma borda: o chão vira grade, depois vazio, avançando na direção do jogador.
2. Por um instante, uma **silhueta enorme** no fundo do vazio, sem rosto. Uma fala só, em letras diferentes das outras:
   - **???:** *"Mais um arquivo que não devia existir."*
3. **Ico:** *"Eu não sei o que é isso. E não quero saber de perto. CORRE."*

**Fuga (jogável, ~45 s).** Corredor em linha reta com o chão sumindo atrás. Alguns Swarm no caminho para bater correndo; um dash obrigatório sobre um buraco. No fim, um **portal** instável.
- **Ico**, durante a fuga: *"Não olha pra trás! Quer dizer, olha, mas corre enquanto olha!"*
- **Dante:** *"Pra onde isso leva?"* · **Ico:** *"Pra longe daqui. É a melhor oferta do dia."*

---

### Cena 6 — Chegada ao Nexus *(jogável curto)*
**Onde:** `NexusBlockout`, como já existe, mas **escuro e vazio**: sem NPCs, terminal apagado (como hoje antes do primeiro resgate).
**Jogador:** anda pelo hub. Prompts mínimos.

**Diálogo (ao chegar ao centro):**
- **Ico:** *"Silêncio. Nada tentando me socar. Acho que é aqui que a gente respira."*
- **Dante:** *"Isso é o Nexus. Era pra ser o hub do jogo. Eu desenhei isso num guardanapo."*
- **Ico:** *"Então você é o culpado disso tudo?"*
- **Dante:** *"…Talvez. Eu desmaiei trabalhando. Acho que ainda estou lá, dormindo na mesa."*
- **Ico:** *"Então a gente acha o caminho pra você acordar. E pra eu descobrir o que eu sou."*
- **Ico:** *"Aqueles portais levam pra outros pedaços desse mundo. Cada um puxa pra um lugar que eu quase reconheço."*
- **Ico:** *"Primeiro passo: entrar ali e não morrer. Segundo passo: a gente vê."*

**Fim do prólogo:** o portal do First Sector acende. Salva "prólogo concluído". O jogo segue como hoje.

---

## 4. O que muda no que já existe

- **Primeira conversa da Ico no Nexus** (`NexusDialogues`, chave `ico.presente.0`) hoje é a apresentação dela ("Eu sou a Ico…"). Com o prólogo, essa apresentação já aconteceu. Reescrever o texto como **continuação** (ela comentando a primeira run), **sem renomear a chave**, que fica salva no perfil.
- **Desconhecido:** a pasta `NPC_desconhecido (TODO)` na cena 0 prepara o reconhecimento. A fala dele de nível 3 ("o autor caiu no sono em cima do teclado") passa a fechar esse arco. Nada a mudar no código dele.
- **`TutorialDirector` e a cena `PrologueTutorial`:** o tutorial atual ensina click-to-move e W, que não existem mais. Ele seria **substituído**, não ajustado. A cena e o fluxo do MainMenu (`_tutorialScene`, "Repetir prólogo", pular) podem ser reaproveitados.
- **Saves:** quem já tem perfil não é obrigado a jogar o prólogo; o menu oferece "Repetir prólogo".

## 5. O que precisa existir (gray-box)

- Painéis da cena 0 (5 imagens; pode ser rascunho desenhado ou capturas montadas).
- Objeto misterioso: cubos/fios animados com primitivas, que se rearranjam.
- VFX da fusão: fios subindo pelo braço (linhas brilhantes), tremor de câmera, flashes de boxe (silhuetas).
- Sistema de cutscene simples: sequência de câmera + balões de texto + pular. Reaproveitar o `DialoguePanel`/balões do Nexus se servirem.
- Efeito de "apagar" a sala (chão sumindo por faixas) e uma silhueta.
- Proteção contra morte no prólogo.
- Prompts de controle que leem os bindings atuais.

## 6. Decisões (13/11/2026)

1. **Cutscenes:** formato misto. Painéis 2D estáticos para o mundo real (cena 0); câmera no motor para o resto.
2. **Protagonista:** chama-se **Dante** (alusão a *Devil May Cry*, em forma de homenagem, como o easter egg da Ico: só o nome, sem assets, visual, personagens ou marca). Por coincidência, também ecoa a *Divina Comédia*, uma travessia por mundos, o que combina com os universos. Ele fala em voz alta com todos.
3. **Objeto:** geometria inacabada que se rearranja, como um asset sem malha final.
4. **Vilão no prólogo:** silhueta sem rosto + uma fala ("Mais um arquivo que não devia existir").
5. **Ordem:** o prólogo **sai da pausa** e é a próxima etapa de implementação, **antes da Etapa 5** (Universo 2), depois dos playtests pendentes das Etapas 1–4b.
6. **Obrigatório** na primeira vez, com cada cutscene pulável.

## 7. Ainda em aberto
- Aparência do Dante (o "protagonista com o mesmo estilo em todos os universos" ainda não tem bíblia de arte; no prólogo, usar o modelo atual do jogador).
- Revisão das falas pelo desenvolvedor (a voz é dele).
