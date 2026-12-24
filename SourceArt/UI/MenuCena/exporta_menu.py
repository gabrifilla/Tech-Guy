"""Prepara a cena do menu para o Unity a partir de SourceArt/Conceitos/2026-12-24/fontes/menu (que nao e alterada). Rodar:
blender -b --factory-startup --python exporta_menu.py -- [poses|tudo] <pasta temporaria>
Sai: Menu_Cenario.fbx, Menu_*_Luz.png (cor ja iluminada do cenario parado), Menu_Tela.png, menu_dados.json, Menu_Cena_Jogo.blend.
Unity = (-x, z, -y) do Blender. Dante olha para +Z no Unity."""
import sys, os, json, copy; sys.dont_write_bytecode = True
AQUI = os.path.dirname(os.path.abspath(__file__)); FONTE = os.path.normpath(AQUI+'/../../Conceitos/2026-12-24/fontes/menu'); sys.path.insert(0, FONTE)
from cena import *
import cena, poses, numpy as np
modo, TMP = sys.argv[-2:]
TECLADO_X = -.30      # teclado mais para a direita do Dante, embaixo da Ico
# melhorias pedidas: Ico pousada no teclado, olho virado para a camera em Configuracoes
poses.PRINCIPAL['Rarm'].update(w=(-.49, -.45, .86), dir=(-.42, -.90, -.26), dorso=(-.22, .66, .75), pole=(-.5, .9, -.5)); poses.PRINCIPAL['curlR'] = 20
poses.CONFIG['Rarm'].update(w=(-.27, -.40, .78), dir=(-.05, -.75, -.9), dorso=(-.35, -.9, .6))
s, rig, piv, cam = build()
for o in bpy.data.objects:
    if o.name.startswith('tecl'): o.location.x += TECLADO_X
FIM_CAM = ((0, -1.6, 1.30), (0, -6, 1.27), 30, 0, 0, 4)
NOMES = [('Principal', 'PRINCIPAL', 'PRINCIPAL'), ('Configuracoes', 'CONFIG', 'CONFIG'), ('Controles', 'CONTROLES', 'CONTROLES'), ('Recuo', 'CONTROLES_B', 'CONTROLES'), ('Entrada1', 'ENTRADA1', 'ENTRADA1'), ('Entrada2', 'ENTRADA2', 'ENTRADA2'), ('Entrada3', 'ENTRADA3', 'ENTRADA3'), ('Fim', 'FIM', None)]
u = lambda v: [round(-v[0], 5), round(v[2], 5), round(-v[1], 5)]
uq = lambda q: [round(q.x, 6), round(-q.z, 6), round(q.y, 6), round(q.w, 6)]
def ver(nome, p, c):
    key(rig, p); piv.rotation_euler = (0, 0, rad(p['cadeira'])); cad = bpy.data.objects['Cadeira']; cad.rotation_euler = [rad(a) for a in p.get('cad_r', (0, 0, p['cadeira']))]; cad.location = p.get('cad', (0, 0, 0)); mira(cam, *c[:4]); bpy.data.objects['luz_rosto'].data.energy = c[5]
    bpy.data.objects['Ico_Aberta'].hide_render = not p['aberta']; bpy.data.objects['Ico_Fechada'].hide_render = bool(p['aberta'])
    aplica(fluxo(p.get('t', 2.5), p.get('abre', 0), p.get('suga', 0))); s.render.filepath = f'{TMP}/{nome}.png'; bpy.ops.render.render(write_still=True)
if modo == 'poses':
    s.render.resolution_percentage = 50; s.eevee.taa_render_samples = 12
    for n, p, c in NOMES[:2]: ver('p_'+n, getattr(poses, p), CAMS[c])
    raise SystemExit
# ---------------------------------------------------------------- dados
ossos = [b.name for b in rig.data.bones]; dados = dict(ossos=ossos, poses=[], pecas=[], vertices=[], normais=[], uvs=[], peca=[], tela=[], escama=[], fresta=[])
for n, p, c in NOMES:
    P = getattr(poses, p); M, rest = solve(rig, P); C_ = CAMS[c] if c else FIM_CAM; q = []
    for b in ossos: q += uq((M[b].to_3x3() @ rest[b].to_3x3().inverted()).to_quaternion())
    e = Euler([rad(a) for a in P.get('cad_r', (0, 0, P['cadeira']))]).to_quaternion()
    dados['poses'].append(dict(nome=n, giro=-P['cadeira'], quadril=u(M['Hips'].translation), rotacoes=q, cadeira=u(P.get('cad', (0, 0, 0))), cadeiraGiro=uq(e), icoAberta=bool(P['aberta']), abre=P.get('abre', 0), suga=P.get('suga', 0),
        camera=u(C_[0]), alvo=u(C_[1]), lente=C_[2], desvio=C_[3], rosto=C_[5]))
for k, (o, h, uu, vv, r, p, ax) in enumerate(cena.TL):
    dados['pecas'].append(dict(casa=u(h), u=round(uu, 5), v=round(vv, 5), r=round(r, 5), fase=round(p, 5), eixo=[round(x, 5) for x in (ax.x, -ax.z, ax.y)]))
    me = o.data; uv = me.uv_layers.active
    for f in me.polygons:
        i0 = len(dados['vertices'])//3; m = me.materials[f.material_index].name; nm = V(u(f.normal)); alvo = dados['tela' if m == 'tela' else 'fresta' if m == 'fresta' else 'escama']
        for li in f.loop_indices:
            dados['vertices'] += u(me.vertices[me.loops[li].vertex_index].co); dados['normais'] += [round(x, 4) for x in nm]; dados['uvs'] += [round(x, 5) for x in uv.data[li].uv] if uv else [0, 0]; dados['peca'].append(k)
        for j in range(1, len(f.loop_indices)-1): alvo += [i0, i0+j, i0+j+1]
json.dump(dados, open(AQUI+'/menu_dados.json', 'w'), separators=(',', ':')); print('GG pecas', len(cena.TL), 'vertices', len(dados['vertices'])//3)
import shutil; shutil.copyfile(FONTE+'/tela_pc.png', AQUI+'/Menu_Tela.png')
# ---------------------------------------------------------------- cenario parado: junta, desdobra, assa a luz e aplica a conta do toon
key(rig, poses.PRINCIPAL)
for o in list(bpy.data.objects):
    if o.name.startswith(('par_', 'piso')):      # o que fica fora do quadro nao precisa de textura
        for v in o.data.vertices: v.co.x = max(-8, min(8, v.co.x)); v.co.y = min(4.5, v.co.y)
def pega(f): return [o for o in bpy.data.objects if o.type == 'MESH' and f(o.name)]
GR = dict(Cenario=(pega(lambda n: n.startswith(('tampo', 'perna', 'tecl', 'caneca', 'asa', 'moldura', 'pe_monitor'))), 2048), Cadeira=(pega(lambda n: n.startswith(('assento', 'encosto', 'haste', 'coluna', 'braco')) or n.split('.')[0] == 'pe'), 512),
    Sala=(pega(lambda n: n.startswith(('par_', 'piso'))), 1024), Tunel=(pega(lambda n: n.startswith('bloco')), 1024))
COR = dict(parede='#4d5790', chao='#3b4470', mesa='#5b6296', movel='#2c3354', preto='#1a1f36', caneca='#8b93c0', tecla='#59629a', bloco='#4a55a0'); LO0 = ('parede', 'chao', 'mesa', 'bloco'); HI3 = ('parede', 'chao')
JO = {}
for g, (L, tam) in GR.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in L:
        o.hide_viewport = False; mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw; o.select_set(True)
    bpy.context.view_layer.objects.active = L[0]; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); bpy.ops.object.join(); j = bpy.context.object; j.name = j.data.name = 'Menu_'+g; JO[g] = (j, tam)
    if g == 'Sala':
        uv = j.data.uv_layers.new(name='uv')
        for li in j.data.loops:
            c = j.data.vertices[li.vertex_index].co; chao = abs(c.z) < 1e-4 and c.y > -1.08; uv.data[li.index].uv = ((c.x+8)/16, (c.y+1.1)/5.6*.48 if chao else .52+(c.z+.2)/5.2*.48)
    else:
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=rad(50), island_margin=.0015 if tam > 1000 else .006); bpy.ops.object.mode_set(mode='OBJECT')
for o in bpy.data.objects:
    if o.type == 'MESH' and o not in [x[0] for x in JO.values()]: o.hide_render = True
bpy.data.objects['luz_rosto'].data.energy = 0; bpy.data.objects['luz_ico'].data.energy = 0
s.render.engine = 'CYCLES'; s.cycles.samples = 256; s.cycles.use_denoising = False; s.world.node_tree.nodes['Background'].inputs[1].default_value = 0 if 'Background' in s.world.node_tree.nodes else 0
try:
    pr = bpy.context.preferences.addons['cycles'].preferences
    for t in ('OPTIX', 'CUDA', 'HIP'):
        try: pr.compute_device_type = t; pr.get_devices(); [setattr(d, 'use', True) for d in pr.devices]; s.cycles.device = 'GPU'; print('GG gpu', t); break
        except TypeError: pass
except Exception as e: print('GG cpu', e)
def assa(j, tam, tipo, faz):
    im = bpy.data.images.new('b', tam, tam, float_buffer=True, alpha=True); im.colorspace_settings.name = 'Non-Color'; orig = list(j.data.materials); novos = []
    for m in orig:
        n = bpy.data.materials.new('b_'+m.name); n.use_nodes = True; t = n.node_tree; t.nodes.clear(); o = t.nodes.new('ShaderNodeOutputMaterial'); faz(t, o, m.name.split('.')[0]); ti = t.nodes.new('ShaderNodeTexImage'); ti.image = im; t.nodes.active = ti; novos.append(n)
    for i, n in enumerate(novos): j.data.materials[i] = n
    bpy.ops.object.select_all(action='DESELECT'); j.select_set(True); bpy.context.view_layer.objects.active = j
    if tipo == 'DIFFUSE': bpy.ops.object.bake(type='DIFFUSE', pass_filter={'DIRECT'}, margin=6)
    else: bpy.ops.object.bake(type='EMIT', margin=6)
    for i, m in enumerate(orig): j.data.materials[i] = m
    a = np.empty(tam*tam*4, np.float32); im.pixels.foreach_get(a); return a.reshape(tam, tam, 4)
def dif(t, o, n): d = t.nodes.new('ShaderNodeBsdfDiffuse'); d.inputs[0].default_value = (1, 1, 1, 1); t.links.new(d.outputs[0], o.inputs[0])
def emi(f):
    def g(t, o, n): e = t.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = f(n); t.links.new(e.outputs[0], o.inputs[0])
    return g
def salva(nome, rgb):
    a = np.clip(rgb, 0, 1); a = np.where(a <= .0031308, a*12.92, 1.055*np.power(np.maximum(a, 1e-9), 1/2.4)-.055); t = a.shape[0]
    a = a+(np.random.default_rng(1).random(a.shape)-.5)/255     # ruido de 1 nivel contra faixas no escuro
    im = bpy.data.images.new(nome, a.shape[1], t, alpha=False); px = np.ones((t, a.shape[1], 4), np.float32); px[..., :3] = np.clip(a, 0, 1); im.pixels.foreach_set(px.ravel()); im.filepath_raw = f'{AQUI}/{nome}.png'; im.file_format = 'PNG'; im.save(); return im
for g, (j, tam) in JO.items():
    lz = assa(j, tam, 'DIFFUSE', dif)[..., :3]; co = assa(j, tam, 'EMIT', emi(lambda n: lin(COR[n])))[..., :3]; pa = assa(j, tam, 'EMIT', emi(lambda n: (0 if n in LO0 else .03, .30 if n in HI3 else .16, 1 if n == 'parede' else 0, 1)))
    lo, hi = pa[..., :1], np.maximum(pa[..., 1:2], .05); x = np.clip((lz-lo)/(hi-lo), 0, 1); rgb = (x*x*(3-2*x)*.42+.55*lz+np.array([.75, .9, 1.6])*.03)*co
    if g == 'Sala':
        w = pa[..., 2]; yy, xx = np.mgrid[0:tam, 0:tam]; X_ = (xx+.5)/tam*16-8; Z_ = ((yy+.5)/tam-.52)/.48*5.2-.2; d = np.sqrt((X_*.8)**2+((Z_-SZ)*1.15)**2); q = np.clip((2.3-d)/(2.3-.15), 0, 1); q = q**3*(q*(6*q-15)+10); rgb = rgb+(w*q)[..., None]*np.array([.030, .040, .175])
    im = salva(f'Menu_{g}_Luz', rgb); print('GG', g, 'faces', len(j.data.polygons), 'luz max %.2f' % lz.max(), 'cor media', rgb.mean((0, 1)))
    m = bpy.data.materials.new('Menu_'+g); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); o = t.nodes.new('ShaderNodeOutputMaterial'); e = t.nodes.new('ShaderNodeEmission'); ti = t.nodes.new('ShaderNodeTexImage'); ti.image = im; t.links.new(ti.outputs[0], e.inputs[0]); t.links.new(e.outputs[0], o.inputs[0])
    j.data.materials.clear(); j.data.materials.append(m)
    for f in j.data.polygons: f.material_index = 0
# halo do fim do tunel: a mesma rampa radial, em textura
n = 512; yy, xx = np.mgrid[0:n, 0:n]; r = np.sqrt((xx+.5-n/2)**2+(yy+.5-n/2)**2)/(n/2); pts = [(.10, '#c9c8ff'), (.22, '#6f68e8'), (.45, '#2f2f8c'), (.85, '#0e1138')]
im = salva('Menu_Halo', np.stack([np.interp(r, [p for p, _ in pts], [lin(c)[k] for _, c in pts]) for k in range(3)], -1))
for nome, alvo in (('fim', 'Menu_Fim'), ('fim_halo', 'Menu_Halo')):
    o = bpy.data.objects[nome]; mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw; o.name = o.data.name = alvo; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    cx, cz, R_ = 0, SZ, max(v.co.x for v in o.data.vertices); uv = o.data.uv_layers.new(name='uv')
    for li in o.data.loops: c = o.data.vertices[li.vertex_index].co; uv.data[li.index].uv = (.5+(c.x-cx)/R_/2, .5+(c.z-cz)/R_/2)
    m = bpy.data.materials.new(alvo); m.use_nodes = True; o.data.materials.clear(); o.data.materials.append(m); JO[alvo] = (o, 0)
bpy.ops.object.select_all(action='DESELECT')
for o, _ in JO.values(): o.hide_render = False; o.hide_viewport = False; o.select_set(True)
bpy.ops.export_scene.fbx(filepath=AQUI+'/Menu_Cenario.fbx', use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_UNITS', bake_anim=False, mesh_smooth_type='FACE', axis_forward='-Z', axis_up='Y', path_mode='STRIP')
# conferencia: mesma cena com o cenario ja assado
s.render.engine = 'BLENDER_EEVEE'; s.render.resolution_percentage = 50; s.eevee.taa_render_samples = 12
def cor_viva(o, img, k): t = o.data.materials[0].node_tree; t.nodes.clear(); out = t.nodes.new('ShaderNodeOutputMaterial'); e = t.nodes.new('ShaderNodeEmission'); e.inputs[1].default_value = k; t.links.new(e.outputs[0], out.inputs[0]); e.inputs[0].default_value = lin('#dfe6ff'); \
    img and t.links.new((lambda ti: (setattr(ti, 'image', img), ti.outputs[0])[1])(t.nodes.new('ShaderNodeTexImage')), e.inputs[0])
cor_viva(JO['Menu_Fim'][0], None, 3.2); cor_viva(JO['Menu_Halo'][0], im, 1)
for o in bpy.data.objects:
    if o.type == 'MESH' and not o.name.startswith('Ico_'): o.hide_render = False
JO['Cadeira'][0].parent = bpy.data.objects['Cadeira']; bpy.data.objects['luz_ico'].data.energy = .45
for n, p, c in NOMES: ver('f_'+n, getattr(poses, p), CAMS[c] if c else FIM_CAM)
bpy.data.orphans_purge(do_recursive=True); bpy.ops.wm.save_as_mainfile(filepath=AQUI+'/Menu_Cena_Jogo.blend', compress=True); print('GG fim')
