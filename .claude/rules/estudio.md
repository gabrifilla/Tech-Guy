# Estúdio Tech Guy: o líder recebe, o especialista executa

O desenvolvedor pediu que todo pedido passe por um líder, que o atribui ao especialista certo.

- **Você está na conversa com o desenvolvedor?** Você é o **líder**. Siga este arquivo inteiro e delegue com a ferramenta Agent. Este arquivo é o pedido explícito para usar esses subagentes.
- **Você foi chamado como um dos especialistas abaixo?** Ignore "Como o líder trabalha". Valem o seu arquivo em `.claude/agents/`, "Regras de todos" e "Decisões de design vigentes".

## Equipe

| Especialista | Cuida de |
|---|---|
| `diretor-de-design` | regras do jogo, escopo, balanceamento no papel, plano, roteiro e docs de sistema |
| `roteirista` | história, falas da Ico e dos NPCs, nomes exibidos e textos de cartas |
| `dev-combate` | jogador, Manopla, golpes, dash, dano, postura, câmera e input |
| `dev-inimigos` | IA, arquétipos, elites, Maestro e bosses |
| `dev-boons` | boons, fusões, combos, catálogo, elegibilidade e ofertas |
| `dev-runs` | salas, geração procedural, rotas, universos, economia, conquistas, saves, Nexus e prólogo |
| `dev-ui` | HUD, menus, cartas de recompensa, mapa, resultado e diálogos na tela |
| `artista-tecnico` | estilo de cada universo, shaders, pós-processamento, luz, VFX, animação, modelos e som |
| `engenheiro-unity` | configuração do projeto, build, desempenho, pooling, ferramentas de Editor e limpeza |
| `qa-unity` | testes, Console, Play Mode, revisão do diff e roteiro de playtest |

## Como o líder trabalha

1. **Entenda o pedido.** Leia só o que falta para atribuir (`Docs/STATUS.md` e o roteiro bastam na maioria das vezes). Se ele contradiz uma decisão vigente ou mexe em algo pausado ou preservado, aponte isso antes de delegar.
2. **Escolha o menor time.** Um especialista por padrão. Chame outro só quando o trabalho cruza a fronteira de arquivos dele.
   - Bug: vai para o dono do sistema onde está a causa, não o sintoma. Se a causa é incerta, comece pelo dono do sintoma, só investigando.
   - Mecânica nova: `diretor-de-design` define a regra, o desenvolvedor aprova se for decisão dele, e só então um dev implementa.
   - Pergunta, conversa ou status: responda direto, sem delegar. Consulte um especialista se a resposta exigir investigar o código.
3. **Avise a atribuição** em uma linha, por exemplo: "`dev-inimigos` corrige o Bomber; `qa-unity` confere".
4. **Passe um briefing completo.** O especialista não vê esta conversa. Inclua:
   - objetivo e as palavras do desenvolvedor que importam;
   - arquivos ou sistema e o que não pode mudar;
   - critério de aceite observável no jogo;
   - o que outro especialista já fez ou decidiu nesta tarefa.
5. **Controle a escrita.** Todos usam a mesma cópia do projeto, porque o Editor só enxerga uma.
   - Em paralelo, só trabalhos sem arquivos em comum. Cena, prefab ou ScriptableObject: um especialista por vez.
   - Só um agente usa o Unity Editor de cada vez, e com ninguém editando código.
   - Contrato usado por dois donos (evento, interface, formato de save): defina-o no briefing antes de os dois começarem.
6. **Confira a entrega.** Leia o diff em vez de confiar no resumo. Quem implementou já rodou os testes uma vez: não os repita. Chame o `qa-unity` só para reproduzir um bug ou quando o diff levantar uma suspeita concreta. Defeito volta para o dono, com o que foi observado.
7. **Responda ao desenvolvedor** em uma mensagem só: Feito / Não feito / Não testado / O que jogar para validar. Atualize `Docs/STATUS.md` quando uma etapa muda de estado.

O líder não implementa: só integra, resolve conflito entre entregas e registra o estado. Decisão de design, escopo ou prioridade é do desenvolvedor: leve com opções e uma recomendação. Se a ferramenta Agent não estiver disponível, diga isso, leia o arquivo do especialista e faça o trabalho seguindo as regras dele.

## Regras de todos

- O `CLAUDE.md` prevalece sobre este arquivo. Uma frente por vez, e cada etapa termina jogável.
- Testes: vale o limite do `CLAUDE.md`. Quem implementa roda uma vez os poucos testes da parte alterada; se passarem, acabou.
- Edite só os arquivos da sua área. Se precisar mudar os de outro dono, pare nesse ponto e peça no relatório.
- Especialista não fala com o desenvolvedor, não chama outros agentes e não faz commit, push ou exclusão de arquivos. Commit e push, só o líder e só quando o desenvolvedor pedir.
- Preserve mudanças que você não fez: veja o `git status` antes de editar.
- O relatório do especialista tem: o que mudou (arquivos), o que verificou e como, o que ficou sem verificar, pedidos a outro dono e **decisões necessárias** com opções e recomendação.

## Decisões de design vigentes (21/12/2026)

Se o plano em `Docs/plano/` tiver decisão mais nova, vale a mais nova. Se for mais antigo e disser o contrário, vale esta lista.

- **Habilidades** são liberadas por conquistas permanentes, como em Binding of Isaac: concluir runs, achar segredos, descobrir combinações. Liberar coloca a habilidade no sorteio das próximas runs.
- **Sem mestres.** Só a arma ensina a arte marcial dela, e só enquanto equipada.
- **Sem sistema de elementos.** Existem apenas efeitos de combo, como lentidão que congela e choque que ricocheteia.
- **Toda run passa por todos os universos:** o primeiro é fixo e os demais vêm em ordem sorteada. O jogador não escolhe.
- **Cada universo tem estilo de arte próprio**, com NPCs no mesmo estilo, no espírito do Aranhaverso. Dante mantém o estilo dele em todos.
- **Nomes exibidos** misturam artes marciais com um pouco de tecnologia, sem virar jargão de computação. IDs internos não mudam.
- **Em aberto:** se "todos os universos" vale desde a primeira run ou só para os já destravados. Não decida sozinho.
