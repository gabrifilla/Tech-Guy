# Catálogo de boons: código e fontes

Caminhos relativos a `Assets/_Project/`. Confira se ainda existem antes de citar.

## Código e dados
| Assunto | Onde |
|---|---|
| Catálogo de autoria | `ScriptableObjects/Run/BoonReworkCatalog.asset`; `Scripts/Core/Run/BoonReworkCatalog.cs`, `BoonDefinition.cs`, `BoonCatalogDefinition.cs` |
| Catálogos por arma | `Scripts/Core/Run/GauntletExpansionCatalog.cs`, `EclipseBoonCatalog.cs` (Spear/Bow pausados) |
| Grafo de capacidades e compatibilidade | `Scripts/Core/Run/BoonCapabilityGraph.cs`, `BoonOfferCompatibility.cs` |
| Sorteio de ofertas | `Scripts/Core/Run/BoonOfferDraw.cs`, `RunBoonOfferCatalog.cs`, `RunRewardPolicy.cs`, `ManualRewardCatalog.cs` |
| Inventário da run | `Scripts/Core/RunBoons.cs`, `Scripts/Core/Run/RunBoons.Manual.cs`, `RunBoons.Protocols.cs`, `BoonExpansionInventory.cs` |
| Protocols (Ignite, Frost, Conductor, Detonation) | `Scripts/Characters/Combat/Protocols/` |
| Titanic Fists | `Scripts/Core/Run/TitanicFistsDefinition.cs`, `Protocols/ProtocolRuntime.TitanicFists.cs` |
| Execução na Manopla | `Scripts/Abilities/Weapon/BreakerGauntletCombat*.cs`, `GauntletMutationSelection.cs` |
| Boons liberados por rapport | `Scripts/Core/Meta/Rapport.cs`, `Scripts/Core/Run/ProgressionDirector.Rapport.cs` |
| Tela C05 | `Scripts/UI/Rewards/`, `RunRewardUI.cs`, `ProtocolOfferPresentation.cs` |

Quantidade no asset não prova elegibilidade numa run nem aceite do desenvolvedor.

## Fontes
- [STATUS](../../../../Docs/STATUS.md) — pool atual, rapport e retorno de playtest.
- [Plano](../../../../Docs/plano/TECH_GUY_PLANO_RESET_DE_LOOP.md) e [Roteiro](../../../../Docs/plano/ROTEIRO_PROXIMAS_ETAPAS.md) — Fase 2 e boons por rapport.
- [Boons](../../../../Docs/systems/04_BOONS.md) — taxonomia, contratos, limites e gates. Acrescente informação durável aqui, não nesta skill.
- Histórico, não usar como estado atual: `Docs/02_ESTADO_E_LACUNAS.md`, `Docs/decisions/`, os arquivos `BoonRework*` citados no `AGENTS.md`.
