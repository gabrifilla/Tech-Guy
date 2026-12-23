---
name: tech-guy-game-vision
description: Use ao decidir, revisar ou implementar design de produto do Tech Guy (ARPG roguelite isométrico em Unity) — meta-progressão (Fragmentos, terminal do Nexus, rapport por presentes, artefatos, NPCs resgatados), universos, estrutura e duração de run, identidade das armas, narrativa, HUD ou direção visual. Mantém o trabalho alinhado ao plano "Reset de Loop" e às decisões já tomadas pelo desenvolvedor.
---

# Tech Guy: visão de produto e fase atual

Use para decisões de produto. O código mostra o que existe; não aprova design.

## 1. Leia nesta ordem (e só o necessário)
1. `CLAUDE.md` — regras vigentes; prevalece sobre o `README.md` e documentos antigos.
2. `Docs/plano/ROTEIRO_PROXIMAS_ETAPAS.md` — ordem das etapas e o que falta decidir.
3. `Docs/STATUS.md` — estado real, números atuais e retorno dos playtests.
4. `Docs/plano/TECH_GUY_PLANO_RESET_DE_LOOP.md` — fases 0–3 e decisões (seção 7).
5. `Docs/00_VISAO.md` → Narrativa (10/11/2026), quando tocar história, NPCs ou falas.

Mapa completo e o que é histórico: [fontes](references/vision-and-constraints.md).

## 2. O que já está decidido (não reabrir sem pedido)
- **Prioridade:** motivo para jogar a próxima run (meta-progressão) e variedade entre runs. O combate base já é considerado divertido.
- **Uma arma em foco:** a Manopla. Lança e Arco estão pausados; liberação planejada ao vencer universos.
- **Universos = fases** (1 tecnológico, fixo; os demais entram todos na run, em ordem sorteada), ~10 min cada; arma escolhida no Nexus vale a run inteira; protagonista com o mesmo estilo em todos.
- **Meta:** Fragmentos de Dados (ficam na morte) + rapport subindo **só por presentes** entregues aos NPCs; artefatos estilo Keepsake, 1 slot, que **direcionam a build** em vez de dar +X%.
- **NPCs resgatados** povoam o Nexus e cada um traz uma função clara. Diálogo em texto curto, sem voz.
- **Pausados:** Lança, Arco, arte 2.5D/pictórica, protótipos G1/G2/G3.
- **Prólogo narrativo** (13/11/2026): início da história com o protagonista **Dante**, antes do Universo 2. Roteiro e decisões em `Docs/plano/ROTEIRO_PROLOGO.md`.
- **Preservar:** combo Titanic Fists → Conductor → Detonation; salas RUN-EXP-09/09B; tela de escolha de habilidades (silhueta do Dante com a Ico, 23/12/2026); controles WASD + mouse + Q/E/R + RMB especial/Asura + dash remapeável.

## 3. Como propor e entregar
- Escolha relevante de design, escopo, prioridade ou economia → pergunte **com opções clicáveis**, recomendação primeiro e o trade-off de cada uma. Detalhe óbvio: decida e avise.
- Uma frente por vez. Cada etapa termina **jogável**; o desenvolvedor joga antes da próxima.
- Protótipo pode ser descartável. Item meta que seja só "+X% dano" contraria o pilar.
- Registre decisões no plano e no `STATUS.md`. Não crie arquivos em `Docs/decisions/` nem subdocumentos por etapa.
- Diferencie: implementado, testado (com evidência), jogado pelo desenvolvedor, aprovado. Aceite de relatório antigo não vale para código novo.
