# O que foi instalado para gerar a arte do Nexus (e como remover)

Criado em 14/11/2026 (Etapa 5N). Tudo abaixo é **opcional** para o jogo: só serve para gerar as pinturas 2.5D. O jogo não depende de nada disto.

## Programas e arquivos fora do projeto

| O quê | Onde | Tamanho aprox. | Como remover |
|---|---|---|---|
| ComfyUI portátil (inclui o Python dele, PyTorch e CUDA) | `C:\Tools\ComfyUI_windows_portable` | ~6 GB | apagar a pasta inteira |
| Modelo Stable Diffusion XL base 1.0 (`sd_xl_base_1.0.safetensors`) | `C:\Tools\ComfyUI_windows_portable\ComfyUI\models\checkpoints` | 6,9 GB | vai junto ao apagar a pasta acima |
| Modelo DreamShaper XL Turbo v2.1 (`DreamShaperXL_Turbo_v2_1.safetensors`, de `Lykon/dreamshaper-xl-v2-turbo` no Hugging Face) | `C:\Tools\ComfyUI_windows_portable\ComfyUI\models\checkpoints` | 6,9 GB | vai junto ao apagar a pasta acima |
| ControlNet Union para SDXL (`controlnet-union-sdxl-promax.safetensors`, de `xinsir/controlnet-union-sdxl-1.0` no Hugging Face) | `C:\Tools\ComfyUI_windows_portable\ComfyUI\models\controlnet` | 2,5 GB | vai junto ao apagar a pasta acima |
| Modelo de ampliação Real-ESRGAN x4plus (`RealESRGAN_x4plus.pth`, de `xinntao/Real-ESRGAN` no GitHub, licença BSD-3; baixado em 15/11/2026) | `C:\Tools\ComfyUI_windows_portable\ComfyUI\models\upscale_models` | 64 MB | vai junto ao apagar a pasta acima |
| Imagens geradas e enviadas ao ComfyUI (cópias) | `C:\Tools\ComfyUI_windows_portable\ComfyUI\output` e `\input` | poucos MB | vai junto ao apagar a pasta acima |
| Pasta `C:\Tools` | `C:\Tools` | — | apagar se ficar vazia |
| Variável de ambiente `RUNWARE_API_KEY` (você criou para o Runware) | variáveis do usuário no Windows | — | no PowerShell: `[Environment]::SetEnvironmentVariable('RUNWARE_API_KEY', $null, 'User')` |

Nada foi instalado no Registro, no menu Iniciar nem como serviço: o ComfyUI portátil é só uma pasta. Para remover tudo de uma vez (PowerShell):

```powershell
Remove-Item -Recurse -Force C:\Tools\ComfyUI_windows_portable
if (-not (Get-ChildItem C:\Tools)) { Remove-Item C:\Tools }
[Environment]::SetEnvironmentVariable('RUNWARE_API_KEY', $null, 'User')
```

Se o ComfyUI estiver aberto, feche antes (ou encerre o processo `python.exe` que roda de `C:\Tools\ComfyUI_windows_portable\python_embeded`).

## Dentro do projeto (ficam versionados, não ocupam espaço relevante)

- `Tools/Art/comfy_paint.py`, `Tools/Art/comfy_tile_upscale.py` e `Tools/Art/runware_paint.py` — scripts de geração e ampliação.
- `Tools/Art/nexus_rooms.json` — os textos de cada sala.
- `Assets/_Project/Art/Nexus/References` e `Assets/_Project/Art/Nexus/Painted` — referências e pinturas (estas sim são usadas pelo jogo depois de aprovadas).
