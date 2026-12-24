"""Recorta o fundo branco de um desenho de carta, encaixa na escama e gera uma prévia no tamanho real.
Uso: blender -b --factory-startup --python preparar.py -- nome escala x y claridade [limiar .62] [raio 7, menor pega frestas brancas menores]
  escala: largura do desenho em tamanhos de carta; x, y: centro do desenho a partir do centro da carta (y para baixo)."""
import bpy, numpy as np, os, sys
AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..', '..'))
HAB = os.path.join(RAIZ, 'Assets/_Project/Resources/UI/Habilidades')
nome, escala, px, py, clar = sys.argv[sys.argv.index('--') + 1:][:5]; escala, px, py, clar = map(float, (escala, px, py, clar))
LUZ = np.array([0x9a, 0x7c, 0xe0]) / 255.; N = 1024

def ler(p):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)[::-1].copy()
def gravar(a, p):
    im = bpy.data.images.new('s', a.shape[1], a.shape[0], alpha=True); im.colorspace_settings.name = 'Non-Color'
    im.alpha_mode = 'STRAIGHT'
    im.pixels.foreach_set(np.clip(a, 0, 1)[::-1].astype(np.float32).ravel()); im.filepath_raw = p; im.file_format = 'PNG'; im.save()
def viz(m):
    r = m.copy(); r[1:] |= m[:-1]; r[:-1] |= m[1:]; r[:, 1:] |= m[:, :-1]; r[:, :-1] |= m[:, 1:]; return r
def media(a, r):  # desfoque de caixa
    for eixo in (0, 1):
        larg = [(0, 0)] * a.ndim; larg[eixo] = (r + 1, r); c = np.cumsum(np.pad(a, larg, mode='edge'), axis=eixo)
        n = a.shape[eixo]; a = (np.take(c, np.arange(n) + 2 * r + 1, eixo) - np.take(c, np.arange(n), eixo)) / (2 * r + 1)
    return a
def amostra(a, x, y):  # bilinear em alfa pré-multiplicado; fora = transparente
    h, w = a.shape[:2]; p = np.zeros((h + 2, w + 2, 4), np.float32); p[1:-1, 1:-1] = a; p[..., :3] *= p[..., 3:]
    x = np.clip(x + 1, 0, w + .999); y = np.clip(y + 1, 0, h + .999); i, j = x.astype(int), y.astype(int); fx, fy = (x - i)[..., None], (y - j)[..., None]
    return (p[j, i] * (1 - fx) + p[j, i + 1] * fx) * (1 - fy) + (p[j + 1, i] * (1 - fx) + p[j + 1, i + 1] * fx) * fy
def por(base, a, cx, cy, w, h, cor=(1, 1, 1), alfa=1., caixa=False):  # desenha a em base (opaca), como a tela do jogo
    H, W = base.shape[:2]; yy, xx = np.mgrid[0:H, 0:W] + .5; k = max(1, int(a.shape[1] / w / 2))
    if k > 1:
        q = a.copy(); q[..., :3] *= q[..., 3:]; q = media(q, k); q[..., :3] /= np.maximum(q[..., 3:], 1e-4); a = q
    s = amostra(a, (xx - cx + w / 2) / w * a.shape[1] - .5, (yy - cy + h / 2) / h * a.shape[0] - .5) * alfa
    return base * (1 - s[..., 3:]) + s[..., :3] * np.array(cor)

# 1. fundo branco: só o que está ligado à borda por tons claros
orig = os.path.join(AQUI, 'recebidas', nome); a = ler(orig + ('.png' if os.path.exists(orig + '.png') else '.jpeg')); rgb = a[..., :3]; claro = rgb.min(-1)
extra = sys.argv[sys.argv.index('--') + 6:]; passa = claro > (float(extra[0]) if extra else .62)
fundo = (media(claro, int(extra[1]) if len(extra) > 1 else 7) > .965)  # inclui o branco preso entre as formas
fundo[0] = fundo[-1] = True; fundo[:, 0] = fundo[:, -1] = True; fundo &= passa
while True:
    n = viz(fundo) & passa
    if (n == fundo).all(): break
    fundo = n
borda = viz(viz(viz(fundo)))
alfa = np.where(borda, np.clip((1 - claro) / np.where(fundo, .82, .55), 0, 1), 1.); alfa[(fundo) & (claro > .965)] = 0
cor = np.clip((rgb - (1 - alfa[..., None])) / np.maximum(alfa[..., None], .02), 0, 1)
cor = np.clip(cor, 0, 1) ** (1 / clar)
arte = np.dstack([cor, alfa]).astype(np.float32)
h = arte.shape[0]; sobe = np.clip(np.arange(h) / (h * .14), 0, 1); arte[..., 3] *= (sobe * sobe * (3 - 2 * sobe))[:, None]
# 2. encaixe no quadro que a tela usa: 1,3 tamanho de lado, centro 0,06 acima da carta
yy, xx = np.mgrid[0:N, 0:N] + .5; ux = xx / N * 1.3 - .65; uy = yy / N * 1.3 - .71
s = amostra(arte, (ux - px + escala / 2) / escala * arte.shape[1] - .5, (uy - py + escala / 2) / escala * h - .5)
# 3. luz da Ico atrás do desenho, para o escuro não sumir na escama escura
g = s[..., 3].copy()
for _ in range(3): g = media(g, 34)
g = np.clip(g * .8, 0, .42); alfaF = s[..., 3] + g * (1 - s[..., 3])
corF = (s[..., :3] + LUZ * (g * (1 - s[..., 3]))[..., None]) / np.maximum(alfaF, 1e-4)[..., None]
final = np.dstack([corF, alfaF]); gravar(final, os.path.join(AQUI, 'recortadas', nome + '.png'))
# 4. prévia: carta selecionada (300) e parada (196), como na tela de 1920x1080
base = np.zeros((470, 760, 3)); base[:] = (.025, .035, .075)
L = {k: ler(os.path.join(HAB, 'escama_' + k + '.png')) for k in ('halo', 'moldura', 'fundo', 'luz', 'mascara')}
hx = lambda v: np.array([v >> 16 & 255, v >> 8 & 255, v & 255]) / 255.
CORES = {1: (hx(0x5b78b4), hx(0x1b2743)), 0: (hx(0x232f4c), hx(0x19233e))}; luz = hx(0xa9c8d8)
for foco, cx, cy, t in ((1, 200, 260, 300), (0, 560, 260, 196)):
    cont, ench = CORES[foco]; q = (cx, cy - .2 * t, 1.24 * t, 1.4 * t)
    if foco: base = por(base, L['halo'], cx, cy, 2.04 * t, 2.04 * t, luz)
    base = por(base, L['moldura'], *q, cont); base = por(base, L['fundo'], *q, ench); base = por(base, L['luz'], *q, luz, 1 if foco else .66)
    m = amostra(L['mascara'], (ux + .62) / 1.24 * L['mascara'].shape[1] - .5, (uy + .9) / 1.4 * L['mascara'].shape[0] - .5)[..., 3]
    r = final.copy(); r[..., 3] *= m; base = por(base, r.astype(np.float32), cx, cy - .06 * t, 1.3 * t, 1.3 * t, (1, 1, 1) if foco else (.659, .659, .659))
gravar(np.dstack([base, np.ones(base.shape[:2])]), os.path.join(AQUI, 'previa_' + nome + '.png'))
print('PRONTO', nome)
