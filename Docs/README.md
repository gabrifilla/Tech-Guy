# Docs — mapa do Tech Guy

Uma fonte por tema. Para saber onde o projeto está e o que vem a seguir, leia nesta ordem:

1. [`../CLAUDE.md`](../CLAUDE.md): regras vigentes. Prevalece sobre o [`../AGENTS.md`](../AGENTS.md).
2. [`STATUS.md`](STATUS.md): estado atual, o que testar, saúde técnica e histórico das etapas.
3. [`plano/TECH_GUY_PLANO_RESET_DE_LOOP.md`](plano/TECH_GUY_PLANO_RESET_DE_LOOP.md): direção, fases e decisões.
4. [`plano/ROTEIRO_PROXIMAS_ETAPAS.md`](plano/ROTEIRO_PROXIMAS_ETAPAS.md): próximas etapas, em ordem.
5. [`00_VISAO.md`](00_VISAO.md) e [`01_PILARES.md`](01_PILARES.md): narrativa, fantasia de jogo e critérios de veto.

## Fonte principal por tema

| Tema | Fonte |
|---|---|
| Narrativa, visão e pilares | [00_VISAO.md](00_VISAO.md), [01_PILARES.md](01_PILARES.md) |
| Estado atual e o que testar | [STATUS.md](STATUS.md) |
| Direção, fases e próximas etapas | [plano/](plano/) |
| Responsabilidades no código e integridade Unity | [04_ARQUITETURA_E_INTEGRIDADE.md](04_ARQUITETURA_E_INTEGRIDADE.md) |
| Política de limpeza e o que já foi removido | [05_MIGRACAO_E_LIMPEZA.md](05_MIGRACAO_E_LIMPEZA.md) |
| Input, dano, reação, cancelamento e recursos | [systems/01_COMBATE.md](systems/01_COMBATE.md) |
| Kits e identidade das armas | [systems/02_ARMAS.md](systems/02_ARMAS.md) |
| IA, arquétipos e telegraphs | [systems/03_INIMIGOS.md](systems/03_INIMIGOS.md) |
| Boons, catálogos e elegibilidade | [systems/04_BOONS.md](systems/04_BOONS.md) |
| Rotas, recompensas e persistência | [systems/05_RUN_E_PROGRESSAO.md](systems/05_RUN_E_PROGRESSAO.md) |
| HUD, pausa, mapa e resultado | [systems/06_HUD_E_UI.md](systems/06_HUD_E_UI.md) |
| Direção de arte e pipeline | [art/](art/) |
| Captura, telemetria e checklist de playtest | [validation/](validation/) |
| Decisões duráveis (ADRs) | [decisions/](decisions/) |
| Papel de cada referência externa | [references/README.md](references/README.md) |

## Regras

- Atualize o documento canônico do tema. Não crie `V2`, `final` ou relatórios por etapa: o resumo de cada etapa vai no `STATUS.md`.
- Design aceito não é implementação verificada. Implementação verificada não é gameplay aprovada. Só o desenvolvedor aprova feel, arte e diversão.
- Os testes gravam evidências em `validation/artifacts/`, que fica fora do Git (`.gitignore`).
- Os documentos de sistema ainda citam etapas antigas (GPR, RUN-EXP) como histórico. Os relatórios dessas etapas foram removidos em 21/12/2026 e continuam no histórico do Git.
