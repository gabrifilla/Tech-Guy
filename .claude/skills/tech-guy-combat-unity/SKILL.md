---
name: tech-guy-combat-unity
description: Use ao implementar ou ajustar combate do Tech Guy em Unity C# — Manopla (jab/cross/uppercut, combos, Asura, counters), dash, input WASD/mouse/Q/E/R, dano, postura/stagger, reações por rank, hitstop/pausa, e inimigos (papéis, arquétipos, telegraphs, Hooker, Volátil, Guarda, salas-pacote, boss do Universo 1). Foco em sensação de ARPG com lifecycle robusto.
---

# Tech Guy: combate e inimigos em Unity

## 1. Antes de mexer
1. Leia em `Docs/STATUS.md` a seção do sistema afetado: os números atuais (vida, dano, preparação, cooldowns) e o retorno do último playtest estão lá, não nos documentos de sistema.
2. Abra [o mapa de código e contratos](references/combat-matrix.md) e inspecione as classes reais. Nome em documento não é API garantida.
3. Mudança de papel de inimigo, ritmo do boss ou sensação da Manopla é decisão de design: pergunte com opções antes de ir além do pedido.

## 2. Regras que não mudam
- **Manopla é a única arma em foco.** Código de Lança/Arco existe, mas está pausado: não estender nem "consertar de passagem".
- **Controles vigentes:** WASD move, mouse mira, LMB básico/combos, RMB especial (Asura), Q/E/R skills, dash remapeável. Nada de click-to-move, quarta skill (X/W), F11 ou LMB/RMB por braço. Identidades internas Q/W/E/R e arrays de 4 são legado de compatibilidade.
- **Preservar** o combo Titanic Fists → Conductor → Detonation.
- **Autoridade única:** HP, postura, reação, deslocamento, Asura e cooldowns passam pelos donos existentes. Não force launch/pull/knockback contornando o controlador do alvo, NavMesh, colisão ou imunidade.
- **Reação por rank:** Common pode sofrer stagger; Heavy/Elite/Boss têm resistência e fallback. Boss pode ter a postura quebrada, mas **nunca fica em stun-lock**.
- **Telegraph legível:** nenhum golpe inevitável. O playtest de 11/11 mostrou preparações de 0,25 s sem aviso visível como problema; tiros diretos hoje têm aviso de 0,8 s.
- **Tempo:** pausa e hitstop suspendem timers de gameplay de forma consistente. Escolha o relógio explicitamente.
- **Papéis de inimigo** seguem a ameaça em camadas do plano (Bucha, Linha, Âncora, Combinador, Prioridade, Elite/Boss). Perigo vem de **papel e combinação**, não de multiplicar número.

## 3. Armadilhas conhecidas
- **Input no Editor:** testes abortados deixam teclados/mouses virtuais registrados; o foco do Game view pode descartar WASD. `Core/EditorInputDeviceGuard.cs` trata isso; se o jogador "não anda" no Play, verifique ali antes de culpar o controlador.
- **Salas-pacote e seeds:** `ManualRunRandomizer` está preso a seeds e distribuições testadas (salas 09/09B). Pacotes entram sobre a cópia da rota, sem mudar geometria nem as asserções dessas salas.
- **Ataques síncronos:** vários testes PlayMode antigos esperam efeito no mesmo frame e estão na quarentena F0. Não "corrija" o runtime para satisfazê-los.
- **F9** (Editor/Development) pula para o boss na escolha de rota: use para testar o boss sem jogar a run inteira.

## 4. Fechamento
Rode os testes focados pelo Unity MCP seguindo `tech-guy-unity-acceptance`. Passar teste não prova sensação: diga o que o desenvolvedor deve jogar para validar.
