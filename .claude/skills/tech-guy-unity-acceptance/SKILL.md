---
name: tech-guy-unity-acceptance
description: Use para validar mudanças do Tech Guy no Unity — compilar, ler o Console, rodar testes EditMode/PlayMode focados pelo Unity MCP, conferir cenas, prefabs, ScriptableObjects e saves, e escrever o relatório de uma página. Também para diagnosticar o Unity MCP desconectado, testes que falham por ambiente (screenshot, input virtual, Fast Script Reload) e a quarentena F0.
---

# Tech Guy: validação no Unity

## 1. Conexão
- O projeto usa o pacote **MCP for Unity** (`com.coplaydev.unity-mcp`) e o servidor `UnityMCP`. Confira se as ferramentas estão de fato expostas na sessão; não invente nomes de ferramenta.
- Se o MCP não conectar, **diga isso** ao desenvolvedor (o Editor precisa estar aberto com a ponte ativa). Faça o que dá para checar sem Unity e marque o resto como pendente.
- `dotnet build` só ajuda: não valida importação, AssetDatabase, MonoBehaviours, física nem cenas.
- Não rode batchmode no mesmo checkout aberto no Editor.

## 2. O que rodar
- **Só testes focados na mudança, uma vez.** Passaram, siga em frente; falharam, corrija e rode só o que falhou, mais uma vez. A suíte completa e o resto são do desenvolvedor, jogando.
- Escolha testes pelo nome. Selecionar uma classe grande (`BasicAttackR1PlayModeTests`, `RunExp03FirstSectorTests`) roda centenas de casos e a quarentena junto: não faça.
- Antes: `git status`, erros já existentes no Console. Nunca limpe o Console para parecer verde.
- Depois: compilação, Console, testes focados (EditMode/PlayMode), e Play Mode quando a mudança é de runtime. Saia do Play Mode e preserve a cena aberta.
- Dados serializados (assets, prefabs, `.meta`): confira no Editor; ler o YAML não substitui.
- Saves (`MetaProgress.json`) e PlayerPrefs: mudança de formato exige migração e teste de carga de perfil antigo.

Armadilhas e detalhes: [procedimento](references/editor-validation.md).

## 3. Relatório (uma página, PT-BR)
- **Feito** — o que mudou.
- **Não feito** — o que ficou de fora e por quê.
- **Não testado** — com o motivo concreto (MCP fora, teste em quarentena, depende de jogar).
- **O que jogar para validar** — passos curtos no jogo.

Cite job ou contagem real dos testes rodados. Passar teste não prova sensação: só o desenvolvedor jogando aprova. Atualize o `Docs/STATUS.md`; não crie relatório em `Docs/decisions/` nem use o ritual da matriz RUN-EXP.
