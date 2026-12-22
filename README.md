# Tech Guy

ARPG roguelite top-down em Unity. Um desenvolvedor de jogos desmaia no crunch e acorda dentro do próprio jogo, que está fragmentado. Uma manopla viva, a Ico, se funde à mão dele e transmite o boxe. Para voltar ao mundo real, ele atravessa universos que são literalmente outros mundos, cada um com estilo de arte, regras e habitantes próprios. O protagonista mantém o próprio estilo em todos eles.

## Onde começar

| O quê | Onde |
|---|---|
| Regras para trabalhar no projeto | [CLAUDE.md](CLAUDE.md) (prevalece) e [AGENTS.md](AGENTS.md) |
| Estado atual, o que testar e saúde técnica | [Docs/STATUS.md](Docs/STATUS.md) |
| Direção e fases | [Plano Reset de Loop](Docs/plano/TECH_GUY_PLANO_RESET_DE_LOOP.md) |
| Próximas etapas, em ordem | [Roteiro](Docs/plano/ROTEIRO_PROXIMAS_ETAPAS.md) |
| Visão, narrativa e pilares | [Visão](Docs/00_VISAO.md) e [Pilares](Docs/01_PILARES.md) |
| Mapa de toda a documentação | [Docs/README.md](Docs/README.md) |

## Abrir o projeto

- Unity 6000.5.10f1 com URP 17.5 (ver `ProjectSettings/ProjectVersion.txt` e `Packages/manifest.json`).
- Cena de entrada: `Assets/_Project/Scenes/MainMenu.unity`. O fluxo publicado é `MainMenu → NexusBlockout → FirstSector → NexusBlockout`.
- O `manifest.json` aponta o pacote Tripo3D para uma pasta local em `Downloads`. Em outra máquina, essa pasta precisa existir ou o pacote precisa ser removido.
- Código próprio em `Assets/_Project/Scripts/`, conteúdo em `Assets/_Project/`, dependências externas em `Assets/_ThirdParty/`.

## Controles

| Comando padrão | Ação |
|---|---|
| W/A/S/D | Movimento relativo à câmera |
| Mouse | Mira |
| Mouse esquerdo | Ataque básico e combos |
| Mouse direito | Especial permanente da arma (Asura na Manopla) |
| Q / E / R | Três skills |
| Espaço | Dash (2 s de recarga) |
| G | Interagir |
| Escape | Pausa |

Todos os comandos podem ser remapeados em Settings.

**Desenvolvimento:** Gabriel Filla Camargo.
