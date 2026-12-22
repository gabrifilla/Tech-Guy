# Fontes de visão: vigentes e históricas

## Vigentes (atualizadas a cada etapa)

| Questão | Fonte |
|---|---|
| Regras e decisões do desenvolvedor | `CLAUDE.md` (raiz) |
| Próxima etapa e pendências de decisão | [Roteiro](../../../../Docs/plano/ROTEIRO_PROXIMAS_ETAPAS.md) |
| Estado real, números, playtests, quarentena de testes | [STATUS](../../../../Docs/STATUS.md) |
| Fases, meta-progressão, artefatos, NPCs, papéis de inimigos | [Plano Reset de Loop](../../../../Docs/plano/TECH_GUY_PLANO_RESET_DE_LOOP.md) |
| Narrativa (10/11/2026) | [Visão](../../../../Docs/00_VISAO.md) → Narrativa |

## Referência de contrato (podem estar atrás do STATUS)
Os documentos de sistema descrevem contratos e invariantes, mas foram escritos antes do Reset de Loop. Se divergirem do STATUS ou do plano, os dois últimos prevalecem; aponte a divergência.

| Questão | Fonte |
|---|---|
| Pilares | [Pilares](../../../../Docs/01_PILARES.md) |
| Combate | [Combate](../../../../Docs/systems/01_COMBATE.md) |
| Armas | [Armas](../../../../Docs/systems/02_ARMAS.md) |
| Inimigos (anterior às reformas de 10–11/11) | [Inimigos](../../../../Docs/systems/03_INIMIGOS.md) |
| Boons | [Boons](../../../../Docs/systems/04_BOONS.md) |
| Run (anterior à meta-progressão) | [Run e progressão](../../../../Docs/systems/05_RUN_E_PROGRESSAO.md) |
| HUD e UI | [HUD e UI](../../../../Docs/systems/06_HUD_E_UI.md) |
| Direção visual (pausada) | [Direção visual](../../../../Docs/art/01_DIRECAO_VISUAL.md) |

## Históricos (não atualizar, não usar como estado atual)
- `Docs/02_ESTADO_E_LACUNAS.md` e `Docs/03_PRIORIDADES.md` foram removidos na limpeza de 21/12/2026; o STATUS os substitui.
- `Docs/decisions/` — relatórios das fases RUN-EXP.
- Sinopse "developer trapped inside his own computer" do `README.md` e de documentos antigos; trechos com click-to-move, Q/W/E/R ou E para interagir.

## Onde a meta-progressão vive no código
- `Assets/_Project/Scripts/Core/Meta/` — `MetaProgressStore` (JSON `MetaProgress.json` em `Application.persistentDataPath`, migra o v1), `MetaUpgrades`, `Rapport`, `NexusDialogues`.
- `Core/Run/ProgressionDirector.Fragments.cs`, `.Rapport.cs`, `RescueCapsule.cs`, `FishingSpot.cs`, `RunSummary*.cs`.
- `UI/NexusUpgradeTerminal.cs`, `UI/ArtifactCabinet.cs`, `UI/RunResults*.cs`, `UI/RunFragmentsCounter.cs`.

Saves e PlayerPrefs (por exemplo `TechGuy.Loadout.Unlocked.*`, bindings) são dados do jogador: mudança de formato exige migração.
