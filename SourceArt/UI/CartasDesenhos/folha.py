"""Junta as prévias numa folha. Uso: blender -b --factory-startup --python folha.py -- saida.png colunas nome1 nome2 ..."""
import bpy, numpy as np, os, sys
AQUI = os.path.dirname(os.path.abspath(__file__)); saida, col, *nomes = sys.argv[sys.argv.index('--') + 1:]; col = int(col)
def ler(p):
    im = bpy.data.images.load(p); im.colorspace_settings.name = 'Non-Color'; a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(im.size[1], im.size[0], 4)[::-1]
ims = [ler(os.path.join(AQUI, n if n.endswith('g') else 'previa_' + n + '.png')) for n in nomes]; ims = [i[::2, ::2] if i.shape[0] > 1000 else i for i in ims]; h, w = ims[0].shape[:2]; lin = -(-len(ims) // col)
f = np.zeros((h * lin, w * col, 4), np.float32); f[..., :] = (.025, .035, .075, 1)
for k, i in enumerate(ims): f[k // col * h:k // col * h + h, k % col * w:k % col * w + w] = i
im = bpy.data.images.new('f', f.shape[1], f.shape[0], alpha=True); im.colorspace_settings.name = 'Non-Color'; im.pixels.foreach_set(f[::-1].ravel()); im.filepath_raw = os.path.join(AQUI, saida); im.file_format = 'PNG'; im.save()
