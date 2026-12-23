# Tech Guy — instruções para Claude Code

ARPG roguelite isométrico em Unity 6 (C#), single-player. Este arquivo é a fonte das regras de trabalho. O `README.md` é só a porta de entrada: se divergir daqui, vale este arquivo.

## O jogo hoje
- **História:** Dante, um dev de jogos, desmaia no crunch e acorda dentro do próprio jogo fragmentado. A Manopla (a Ico) se funde a ele e lhe transmite o boxe; os universos são o caminho de volta. Detalhes em `Docs/00_VISAO.md` → Narrativa e `Docs/plano/ROTEIRO_PROLOGO.md`.
- **Estrutura:** Nexus (hub) → Universo 1 → demais universos, todos na mesma run e em ordem sorteada, até ~10 min cada, boss no fim de cada um. Meta-progressão por Fragmentos, NPCs resgatados, rapport por presentes e artefatos.
- **Arma em foco:** só a **Manopla**, inspirada no Breaker de Lost Ark (jab/cruzado/uppercut, avanços, counters, postura, Asura). O combate base é considerado divertido pelo desenvolvedor.
- **Controles:** WASD move; mouse mira; LMB básico/combos; RMB Asura; **Q/E/R** = três skills (Avanço, Punhos, Choque); dash e bindings remapeáveis.
  - **Não** reintroduzir click-to-move, quarta skill (X/W), F11 ou LMB/RMB por braço.
  - Identidades internas Q/W/E/R, índice 3 e arrays de 4 são legado de compatibilidade, não skill extra.
- **Mana:** desligada para o jogador (`playerManaEnabled`), sistema intacto. Não usar custo de mana como contrapeso de design.

## Direção e onde estão as coisas
- **Plano:** `Docs/plano/TECH_GUY_PLANO_RESET_DE_LOOP.md` (direção, decisões, o que está em aberto).
- **Ordem das etapas:** `Docs/plano/ROTEIRO_PROXIMAS_ETAPAS.md`. Hoje: Nexus 5N fechando → **Etapa 5f (Golpes)** → boss do Universo 1 → sala de referência visual → Universo 2 (noir).
- **Estado, números atuais e retorno de playtest:** `Docs/STATUS.md`.
- **Contratos por sistema:** `Docs/systems/` (combate, armas, inimigos, boons, run, HUD).
- **Pausados** até decisão nova: Lança, Arco e os protótipos G1/G2/G3 (branch `proto/run-exp-10-g123`, fora do pool normal). Código de Lança/Arco existe: não estender nem "consertar de passagem".
- **Preservar:** combo Titanic Fists → Conductor → Detonation; salas RUN-EXP-09/09B (seeds e geometria); tela de escolha de habilidades (silhueta do Dante com a Ico, 23/12/2026); IDs de boons.
- Documentos em `Docs/decisions/`, `Docs/gameplay/`, os `BoonRework*` e as seções "histórico" dos docs de sistema são registro do passado, não estado atual.

## Skills
- Antes de mexer em design, combate, boons, UI/HUD, arte ou validação Unity, carregue a skill `tech-guy-*` pertinente: `tech-guy-game-vision`, `tech-guy-combat-unity`, `tech-guy-boon-design`, `tech-guy-unity-acceptance`.
- As 27 skills genéricas de [awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills) (Apache 2.0, commit `dcf3bbb`) são referência técnica; as `tech-guy-*`, este arquivo e o plano prevalecem.

## Processo
- Uma frente por vez. Cada etapa termina com algo **jogável**; o desenvolvedor joga antes da próxima.
- Decisão de design relevante: perguntar com opções e uma recomendação.
- Relatório de **uma página**, em PT-BR: Feito / Não feito / Não testado / O que jogar para validar.
- Registrar em `Docs/STATUS.md` e no plano/roteiro. Não criar arquivos novos em `Docs/decisions/` nem subdocumentos por subetapa.
- Protótipos podem ser descartáveis: não preservar por padrão o que não foi aprovado.
- Boons: se a mudança não aparece numa gravação de 10 s, não serve.

## Código Unity
- Código do jogo em `Assets/_Project/Scripts` por domínio (`Characters`, `Abilities`, `Weapons`, `Items`, `UI`, `Effects`, `Camera`, `Core`); assets do jogo em `Assets/_Project`; terceiros em `Assets/_ThirdParty`, sem modificar. Não reorganizar pastas fora da tarefa.
- PascalCase para tipos, métodos e propriedades públicas; camelCase para locais; `_camelCase` para campos privados serializados. Preferir `[SerializeField] private`.
- Evitar `FindObjectOfType`, `GameObject.Find` e strings mágicas no gameplay; preferir referências serializadas. Sem singletons/estado global novos quando uma referência local resolve.
- `MonoBehaviour` coordena; lógica que cresce vai para classes C# simples. Nada pesado em `Update` sem necessidade.
- Ao renomear campo serializado, usar `FormerlySerializedAs`. Pasta `Resources` é fronteira de carregamento: conferir `Resources.Load` (inclusive chaves montadas) antes de mover.
- Escolher o relógio de cada timer: pausa e hitstop suspendem timers de gameplay de forma consistente.
- O projeto roda com recarga de domínio desligada: estado estático sobrevive entre Plays.

## Segurança
- Inspecionar o código e o Editor reais antes de mudar; não inventar classes, caminhos, APIs ou resultados de teste.
- Antes de editar, ver o `git status` e preservar mudanças do desenvolvedor.
- Preservar GUIDs/.meta, saves (`MetaProgress.json`), PlayerPrefs e IDs de boons. Mover/renomear asset junto com o `.meta`, de preferência pelo Editor. Mudança de formato de save exige migração.
- Não commitar, fazer push ou apagar arquivos sem pedido explícito do desenvolvedor.
- Mudança que toca Unity: usar o Unity MCP para compilar, ler o Console, rodar **só os testes focados** e conferir cenas/assets (procedimento na `tech-guy-unity-acceptance`). Se o MCP não conectar, dizer isso e marcar o que ficou pendente. Nunca limpar o Console para parecer verde.
- **Limite de testes (22/12/2026):** compilar, ler o Console e rodar **uma vez** os poucos testes da parte alterada. Passou, seguir para a próxima atividade. Falhou, corrigir e rodar **só o que falhou**, mais uma vez; se continuar falhando, registrar e seguir ou avisar. Nada de classes grandes, regressão ampla ou comparação antes/depois. O resto o desenvolvedor testa jogando.
- Distinguir compilou / testes passaram / rodou no Play Mode / o desenvolvedor aprovou jogando. Só o último prova sensação.
