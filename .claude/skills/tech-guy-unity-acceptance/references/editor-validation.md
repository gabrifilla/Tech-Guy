# Procedimento de validação e armadilhas conhecidas

Editor do projeto: Unity 6000.5 (confira `ProjectSettings/ProjectVersion.txt`). Assemblies de teste: `TechGuy.Tests.EditMode`, `TechGuy.Tests.PlayMode`, `TechGuy.Tests.Support` (em `Assets/_Project/Scripts/Tests/`).

## Armadilhas que já custaram tempo
- **Quarentena F0:** testes PlayMode marcados com `[Explicit("QUARENTENA-F0: motivo")]` ficam fora da execução padrão. `grep -r QUARENTENA-F0 Assets` lista todos; o motivo de cada grupo está no `STATUS.md`. Não altere o runtime para fazê-los passar sem pedido.
- **Suíte completa suja o git:** ela grava em `Docs/validation/artifacts/` (caminhos fixos). Depois de rodá-la, confira o `git status`.
- **"Failed to capture screen shot":** os testes visuais 09/09B falham se o Game view estiver num segundo monitor. Peça para mover para o monitor principal antes de concluir que é regressão.
- **Fast Script Reload:** já gerou falha espúria por reload no meio do teste. Repita o teste isolado, uma vez, antes de culpar o código.
- **Input virtual vazado:** testes abortados deixam teclados/mouses virtuais no Editor e o jogador para de andar no Play. `Scripts/Core/EditorInputDeviceGuard.cs` corrige ao entrar no Play.
- **Ordem dos testes:** algumas falhas de input/pausa/mapa só aparecem na suíte completa e passam isoladas. Rode isolado uma vez, com a mudança: se passar, siga em frente.
- **F9** (Editor/Development): na escolha de rota do FirstSector, pula para o boss.

## Execução proporcional
| Mudança | Verificar |
|---|---|
| Combate/input | estados e ranks afetados, cancelamento, pausa/hitstop, cleanup em morte e fim de encontro |
| Inimigos/salas | composição e seeds das salas 09/09B intactas; papel visível em Play Mode |
| Boons | elegibilidade e tamanho da oferta, ordem de aquisição, efeito no encontro |
| Meta-progressão | gravação e carga do perfil, migração de perfil antigo, saldo após morte/abandono |
| UI/HUD | Game View com dados reais e resolução representativa |

## Fontes
- [STATUS](../../../../Docs/STATUS.md) → "Saúde técnica": últimos resultados e quarentena.
- `Docs/validation/` (matriz, captura, telemetria, checklist) é material da era RUN-EXP: consulte para critérios específicos, mas não siga o ritual de registro dela.
