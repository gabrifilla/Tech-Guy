# Consolidação documental e revisão de exclusões

Esta página registra o escopo da consolidação documental anterior. O pedido posterior autorizou a infraestrutura de observação, documentada em [captura](validation/02_CAPTURA_E_INSPECAO_VISUAL.md); as restrições sobre gameplay, assets e exclusões continuam aplicáveis.

## Limpeza de 21/12/2026 (pedida pelo desenvolvedor)

Objetivo: deixar no repositório só o que a versão atual usa, para não confundir as ideias durante o desenvolvimento. Tudo o que saiu continua no histórico do Git.

| O que saiu | Por quê |
|---|---|
| `Docs/validation/artifacts/` (10.377 arquivos, ~1,9 GB) | Saídas de teste já ignoradas pelo `.gitignore`, mas rastreadas de antes. Os testes só gravam ali e vários exigem que o arquivo ainda não exista. |
| `Docs/decisions/` exceto ADRs e README (116 relatórios GPR, RUN-EXP, autorizações) | O ritual de relatórios por etapa foi substituído pelo `STATUS.md` (CLAUDE.md, 09/11/2026). |
| `Docs/gameplay/`, `02_ESTADO_E_LACUNAS.md`, `03_PRIORIDADES.md`, prompts das fases 0, 1a e 1b, templates exceto ADR, `MANIFEST.json` | Históricos, marcados como não atualizados ou já executados. |
| `Tools/RunExp02` a `Tools/RunExp09B` | Geradores de relatório das fases RUN-EXP, sem uso no código do jogo. |
| `UnityValidation/` e `UIElementsSchema/` | Capturas soltas na raiz e esquema gerado pelo Unity (agora no `.gitignore`). |
| 51 texturas e materiais do STYLIZED MALE CHARACTER (~250 MB), `DEMO_COLLECTION.fbx`, `COMBINED_7.prefab` | Sem referência em cena, prefab, asset ou código. Os materiais eram alcançados só pelos remaps de `RA_STYLIZED_MALE.fbx.meta` e `MESH_HANDS.fbx.meta`, que foram limpos junto. |
| `Assets/Tree.prefab`, `Assets/Tree_Textures/`, `NestedParentArmature_Unpack.prefab`, `PlayerFollowCamera.prefab`, `Rogue.obj`, `DamageMultiplierExample.asset` | Sem nenhuma referência por GUID ou por nome no código. |
| 532 overrides órfãos na `Playground.unity` | Apontavam para prefabs antigos que não fazem parte da instância. Equivale ao Remove unused overrides do Unity. |

Como foi verificado: análise de referências por GUID a partir de ProjectSettings, cenas, pastas `Resources`, código e caminhos literais em C# e Python, e busca pelo nome de cada asset no código. Os links para documentos removidos viraram texto simples. **Não foi aberto no Unity**: falta importar, compilar e rodar os testes focados pelo Unity MCP.

Ficou de fora de propósito: prefabs e arte do protagonista em andamento (`TechGuy.prefab`, `TechGuy_HD`), protótipos citados por testes (`Prototypes/RunExp02`), cenas do build e `SourceArt/`.

## Decisão vigente — 18/10/2026

O desenvolvedor confirmou que removeu a documentação antiga intencionalmente para reduzir redundância, obsolescência e conflitos. **CLAUDE.md e a estrutura atual de Docs são a base oficial** (o AGENTS.md foi removido em 19/11/2026). Ausência de arquivos antigos não é motivo para restaurá-los, recriar requirements/design/tasks/relatórios ou bloquear manutenção. O roteiro anterior de recuperação integral foi substituído por esta decisão explícita.

O escopo autorizado desta consolidação é atualizar documentos existentes e referências de skills/captura/validação. Não inclui alterar gameplay, tuning, saves, cenas, prefabs, ScriptableObjects ou confirmar exclusões pendentes. Nenhum documento antigo foi restaurado.

## Política permanente

- Uma fonte principal por tema, conforme [README](README.md). Skills encaminham aos canônicos; README do projeto resume e aponta; catálogos e parâmetros mutáveis são conferidos no código/assets.
- Atualizar seções existentes com implementação/fonte, resultado de teste, aceite do desenvolvedor ou proposta claramente separados. Requisito de design aceito não vira comportamento entregue por simples redação.
- Conflitos ficam em 02_ESTADO_E_LACUNAS.md e no canônico do sistema; não mudar código nem intenção automaticamente.
- Caminhos de captura/validação seguem [02_CAPTURA_E_INSPECAO_VISUAL.md](validation/02_CAPTURA_E_INSPECAO_VISUAL.md). Corrigir produtores e consumidores juntos, sem alterar asserts ou o comportamento dos fixtures.
- Resultados históricos úteis estão sintetizados na [matriz](validation/01_MATRIZ_DE_VALIDACAO.md). Logs locais são proveniência opcional, não dependência documental obrigatória. Não reexecutar exporters de Library para recriar relatórios antigos.

## Exclusões pendentes: revisão separada de código e assets

Leitura de `git status`, blobs do HEAD, usos C# e referências textuais/GUID em 18/10/2026, base `3a3f0ee`, branch `gameplayOverhaul`. Antes desta consolidação havia 546 exclusões: 36 em Docs, 79 em .kiro e 431 fora dessas árvores. **Nenhuma foi revertida, adicionada ao index ou confirmada por esta tarefa.**

| Grupo excluído antes da tarefa | Constatação e risco |
|---|---|
| 193 arquivos C# de testes EditMode | Os nomes removidos não reaparecem entre os 114 arquivos C# de testes restantes (incluem helpers/rigs, não 114 casos). Há perda aparente de testes diretos de cache/pool/throttle/UI/gates/budget; cobertura indireta pode existir. **Revisar a cobertura antes de confirmar a remoção em uma tarefa própria.** |
| `Assets/_Project/Scripts/Weapons/PlayerWeaponBootstrap.cs` | O script antigo reequipava CurrentWeapon em Start. A inicialização atual em [PlayerActor](../Assets/_Project/Scripts/Characters/Player/PlayerActor.cs) já chama EquipWeapon com seleção de WeaponLoadout. Não foram encontrados callsites ou referências serializadas ao GUID removido. Substituição aparenta coerente; isso não certifica equivalência em todas as cenas. |
| `Assets/_Project/Scripts/Core/Run/ProtocolRewardSelection.cs` | A seleção antiga sequenciava Protocols. O fluxo atual de [RunBoons.Manual](../Assets/_Project/Scripts/Core/Run/RunBoons.Manual.cs) usa [ManualRewardCatalog](../Assets/_Project/Scripts/Core/Run/ManualRewardCatalog.cs) com a política de tickets. Sem uso C#/GUID localizado, mas a compatibilidade do caminho legado não foi revalidada no Editor. |
| Duas cenas `Assets/InitTestScene*.unity` | Nomes de cenas transitórias do Test Runner; ausentes dos Build Settings atuais e sem referências serializadas aos GUIDs. Não restaurar ou atestar descarte só pelo nome; geração de fixtures precisa ser verificada se os testes afetados forem executados. |
| 16 PNG de screenshots e seus metas | Não foram localizadas referências serializadas aos GUIDs removidos. A documentação não exige essas imagens antigas; novas capturas usam destinos oficiais. Isso não comprova que uma evidência visual anterior tenha sido reproduzida. |
| 218 arquivos .meta | Incluem pares das fontes/cenas/imagens acima e metas de diretório. Scan de 1.677 arquivos textuais/serializados vivos em Assets, ProjectSettings e Packages encontrou zero referências aos GUIDs excluídos; não cobre reflexão, strings de Resources, estado do Editor ou código externo. |
| Prefabs, ScriptableObjects, Packages e ProjectSettings | Nenhuma exclusão desses arquivos foi encontrada no status desta revisão. Modificações locais já existentes nessas áreas não foram revertidas nem aprovadas. |
| `.kiro/settings/mcp.json` | Configuração de ferramenta removida junto da árvore antiga. Não restaurada. Sua ausência não elimina o pacote Unity MCP; conexão atual deve ser descoberta pelas ferramentas disponíveis, sem supor que configuração antiga ainda é válida. |

Os grupos se sobrepõem em pares de .meta; não somar cada linha como artefatos independentes. Entre os 195 C# excluídos fora de Docs/.kiro, 193 são testes e dois são os scripts acima.

### Cobertura que precisa de revisão

Os tipos `WeaponLoadout.WeaponCache`, `SimpleObjectPool`, `FrameThrottle`, `UiValueCache`, `RunSelectionReleaseGate`, `ControlLockGate` e `ProtocolBudget` continuam no código; a busca por seus nomes não encontrou menções diretas nas fontes de testes restantes. Isso é sinal de risco, **não prova de ausência de toda cobertura indireta**. Não recriar testes removidos ou relaxar asserts como efeito colateral desta documentação.

## Verificação da consolidação

Conferir links Markdown locais, referências de skills, produtores/consumidores de artefatos e manifest documental; comparar a lista de exclusões e os hashes dos arquivos de gameplay com o estado inicial. Alterações permitidas em C#/Python nesta tarefa limitam-se a caminhos/diretórios de saída de captura e validação; não são validação de compilação Unity nem mudança de funcionalidade do jogo.

## Segunda passada (21/12/2026, depois da junção com o trabalho de novembro)
Critério: sem referência por GUID a partir de cenas, prefabs, `Resources` ou `ProjectSettings`, e sem uso por nome ou caminho em código, testes e ferramentas. Removidos 90 arquivos (87 MB); todos continuam no histórico do Git.
- Pinturas intermediárias do Nexus (`-1`, `-2`, `-ds-*`, `-hd-*`, `-teste-*`). Ficam as `-uhd` (usadas no jogo), as `-hd` (fonte do upscale) e `References/`.
- Personagem antigo: `TechGuy.fbx`, `TechGuy_HD.fbx`, seus prefabs e materiais, e os mapas normais e metálicos do `Armature`.
- Materiais Toon, `NexusBlockout*` e `Void glow` sem uso.
- Scripts sem uso: `ThirdPersonController`, `BasicRigidBodyPush`, `RagdollController`, `StatModifierPassiveAbility`, `ComboAreaAttackAbility`.

Mantidos de propósito: `Prototypes/RunExp02`, `Art/RunExp03` a `RunExp08` e `Scenes/Review`, porque testes e ferramentas do Editor ainda os carregam.
