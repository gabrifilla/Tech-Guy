---
name: tech-guy-boon-design
description: Use ao criar, mudar, balancear, auditar ou testar boons do Tech Guy — Mutations, Augments, Protocols (Ignite, Frost, Conductor, Detonation), Duos, Mythics, ofertas de recompensa, rerolls, pool liberado por rapport, artefatos que mexem em ofertas, a tela de escolha de habilidades ou o catálogo ScriptableObject de boons em Unity. Preserva IDs, o combo Titanic → Conductor → Detonation e evita combinações inválidas.
---

# Tech Guy: boons e ofertas

## 1. Contexto atual
- **Só a Manopla** está em foco. Catálogos de Lança/Arco existem, mas estão pausados.
- **Fase 2 do plano:** ~10 boons "barulhentos" da Manopla, boons de dash, portas com tipo de recompensa. Os boons iniciais serão refeitos.
- **Rapport libera boons no pool** (por nível da Ico). Trancar boons demais deixa a oferta com poucas cartas: confira o tamanho do pool em cada nível.
- **Preservar:** IDs de boons, o combo Titanic Fists → Conductor → Detonation (livre desde o início) e a tela de escolha de habilidades (silhueta do Dante com a Ico, 23/12/2026).

## 2. Regras de design
- **Teste dos 10 s:** se a mudança não aparece numa gravação de 10 s, não serve.
- Boon transforma comportamento (comando, geometria, alvo, ritmo, risco, interação entre skills). Bônus só numérico é minoria.
- Cada Mutation tem que valer sozinha, sem a Duo ideal. Nenhuma build pode ser a única que funciona.
- Escolha de design relevante (novo boon, troca de efeito, peso de oferta) → pergunte com opções e recomendação.

## 3. Regras de runtime (não negociáveis)
- Asset de autoria e inventário da run são coisas diferentes: **nunca** altere o asset original ao aplicar um boon.
- Limites atuais: 1 Mutation por slot, até 2 Augments por habilidade, até 2 Duos por run. Mudar exige pedido e migração.
- Compatibilidade segue as capacidades do executor atual, não o nome do slot. Uma substituição não pode invalidar em silêncio um Augment/Protocol já adquirido.
- Cada impacto tem causal root. Efeitos derivados (eco, DoT, explosão) não geram Asura/recurso extra, não renovam orçamento e não passam do fim do encontro.
- Ofertas determinísticas por seed. Conteúdo desligado ou Mythic só entra com autorização explícita.
- O card tem que dizer a verdade: confira o texto contra o executor.

Onde fica cada coisa no código: [catálogo e fontes](references/catalog-and-gates.md).

## 4. Fechamento
Testes focados de oferta/elegibilidade e do efeito, via `tech-guy-unity-acceptance`. Relatório de uma página com o que jogar para ver o boon em ação. Registre no `STATUS.md`; mantenha `Docs/systems/04_BOONS.md` como contrato, sem abrir outro catálogo paralelo.
