# Mapa de código e contratos de combate

Caminhos relativos a `Assets/_Project/Scripts/`. Confira se ainda existem antes de citar.

## Jogador e Manopla
| Assunto | Onde |
|---|---|
| Movimento WASD, input direto, impacto do básico | `Characters/Player/Actions/CharControlScript*.cs` |
| Puxão externo (Hooker) no jogador | `Characters/Player/PlayerActor.cs`, `HookPullModel.cs` |
| Dash (cooldown, direção) | `Abilities/Dash/DashScript.cs` |
| Manopla: combos, skills, Eclipse, expansões | `Abilities/Weapon/BreakerGauntletCombat*.cs`, `BreakerGauntletAbility.cs`, `GauntletLoopSteps.cs` |
| Asura | `Abilities/Weapon/AsuraMomentum.cs`, `Core/AsuraSurge.cs` |
| Fases de ação, cancelamento, buffer | `Characters/Combat/Core/` (`ActionTimeline`, `ActionPhase`, `CancelResolver`, `BasicAttackDriver`) |
| Reações, postura, rank | `Characters/Combat/` (`CombatReactionController`, `PostureReactionState`, `ReactionPolicy`, `RankReactionDefaults`, `EnemyRank`) |
| Transação de impacto da Manopla | `Characters/Combat/GauntletImpactTransaction.cs`, `GauntletImpactContext.cs` |
| Protocols e Titanic Fists | `Characters/Combat/Protocols/`, `Core/Run/TitanicFistsDefinition.cs` |
| Remapeamento | `UI/ControlRemappingPanel.cs`, `Input/StarterAssetsInputs.cs` |

## Inimigos
| Assunto | Onde |
|---|---|
| IA, navegação, perfil e arquétipo | `Characters/Enemy/EnemyAI.cs`, `EnemyNavigation.cs`, `EnemyProfile.cs`, `EnemyArchetype.cs`, `ArchetypeId.cs`, `CombatRole.cs` |
| Ataques, telegraphs, projéteis | `EnemyCombatActions.cs`, `EnemyAttackExecution.cs`, `EnemyAttackPatterns.cs`, `TelegraphBeat.cs`, `EnemyProjectile.cs` |
| Limite de atacantes melee | `SwarmAttackCoordinator.cs`, `AttackSlotPool.cs` |
| Comportamentos de papel | `HookerTactics.cs`, `VolatileBehavior.cs`, `FrontalReflector.cs` (Guarda), `HazardCasterBehavior.cs`, `HealerBehavior.cs`, `ShieldSupportBehavior.cs`, `SpawnerBehavior.cs` |
| Modificadores e variantes | `EnemyModifier.cs`, `EnemyVariant.cs`, `EnemyVisualStyle.cs` |
| Boss do Universo 1 | `Characters/Enemy/SectorBoss.cs` |
| Composição de sala, salas-pacote | `Core/Run/ProgressionDirector.RoomPacks.cs`, `.EnemyVariety.cs`, `.Encounter.cs`, `ManualRunRandomizer.cs` |

## Fontes de design
- Papéis, camadas de ameaça, pacotes e direção do boss: seção "Inimigos" do [plano](../../../../Docs/plano/TECH_GUY_PLANO_RESET_DE_LOOP.md).
- Números atuais e retorno de playtest: [STATUS](../../../../Docs/STATUS.md).
- Contratos de vocabulário, impacto e lifecycle: [Combate](../../../../Docs/systems/01_COMBATE.md), [Armas](../../../../Docs/systems/02_ARMAS.md). [Inimigos](../../../../Docs/systems/03_INIMIGOS.md) é anterior às reformas de 10–11/11.

## Contrato de uma habilidade ou ataque novo
Antes de criar subsistema novo, escreva: função tática; press/hold/release; startup/active/recovery; cancelamento; geometria e LOS; custo/cooldown; tipo e origem do impacto; reação por rank (Common/Heavy/Elite/Boss); cleanup em morte, fim de encontro e pausa; feedback visual e sonoro. Compare com a infraestrutura acima.
