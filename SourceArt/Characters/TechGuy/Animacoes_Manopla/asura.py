"""Asura de um soco so. Usa golpes.py e previa.py sem mexer nos quatro golpes. Rodar:
blender -b --factory-startup ../Dante_Jogo/Dante_Jogo.blend --python asura.py -- [teste|final] <pasta de quadros temporarios>
Nao grava por cima de arquivo existente; acrescenta a entrada ao quadros_de_contato.json."""
import sys, os, json; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import golpes; from golpes import *; from previa import *
NOME = 'Manopla_Asura'; ARMADO, PUXADO, CONTATO, FIM = 18, 35, 39, 54
PE = dict(pe=(-.20, .50, 12, 0), pd=(.24, -.40, -62, 10))
G_ = golpes.G
A = dict(n=FIM, c=CONTATO, mao='Right', k=[
 (0, golpes.GUARDA),
 # recolhe: os dois punhos se juntam no peito
 (5, G_(q=(.0, .0, .22, -14, 12, 0), t=(-6, 20, 0), pe=(-.17, .36, 10, 0), pd=(.20, -.24, -46, 14), me=(-.07, .33, 1.20), de=(.3, .3, 1), md=(.09, .30, 1.19), dd=(-.3, .3, 1), cab=(0, 14))),
 # abre: a Ico sobe atras, a esquerda aponta para a frente
 (ARMADO, G_(q=(.02, -.02, .22, -48, -6, 6), t=(-44, -8, 4), **PE, md=(.30, -.56, 1.66), dd=(.35, -.55, .75), cd=(.6, -.2, -1), od=(.3, .8, .5), me=(-.10, .68, 1.44), de=(0, 1, .06), ce=(-.7, 0, -1), oe=(-.4, 0, 1), cab=(0, 0))),
 # puxa: afunda na perna de tras e leva a Ico ainda mais para tras
 (PUXADO, G_(q=(.03, -.12, .38, -62, -4, 10), t=(-52, -4, 8), pe=(-.20, .50, 12, 0), pd=(.24, -.40, -72, 0), md=(.22, -.80, 1.22), dd=(.15, -1, .10), cd=(.7, .1, -.6), od=(.3, .2, 1), me=(-.05, .66, 1.24), de=(0, 1, .10), ce=(-.7, 0, -1), oe=(-.4, 0, 1), cab=(0, 4))),
 (CONTATO, G_(q=(-.03, .34, .40, 50, 10, 0), t=(40, 10, -4), pe=(-.20, .70, 16, 0), pd=(.24, -.23, 6, 60), md=(-.02, 1.36, 1.08), dd=(0, 1, -.03), cd=(.9, 0, -.8), od=(.35, 0, 1), me=(-.24, .30, 1.30), de=(.3, .1, 1), ce=(-.8, -.4, -.8))),
 (CONTATO+3, G_(q=(-.03, .36, .41, 52, 10, 0), t=(41, 10, -4), pe=(-.20, .70, 16, 0), pd=(.24, -.23, 6, 62), md=(-.02, 1.38, 1.07), dd=(0, 1, -.03), cd=(.9, 0, -.8), od=(.35, 0, 1), me=(-.25, .29, 1.30), de=(.3, .1, 1), ce=(-.8, -.4, -.8))),
 (47, G_(q=(-.01, .16, .20, 10, 8, 0), t=(8, 12, 0), pe=(-.17, .44, 10, 6), pd=(.20, -.24, -20, 36), md=(.10, .62, 1.22), dd=(-.1, .8, .5), me=(-.13, .40, 1.34))),
 (FIM, golpes.BAIXA)])
def tremor(p, fr):
    """tensao viva enquanto segura: cresce ate o soco e some antes dele"""
    if not ARMADO < fr < PUXADO+1: return p
    a = (fr-ARMADO)/(PUXADO-ARMADO); f = min(1, a*1.2)*min(1, max(0, (PUXADO+1-fr)/1.5)); s = math.sin(fr*2.2)*f; c = math.cos(fr*1.7)*f
    p['md'] = [p['md'][0]+.014*s, p['md'][1]+.010*c, p['md'][2]+.020*c]; p['me'] = [p['me'][0]+.008*c, p['me'][1], p['me'][2]+.012*s]
    p['t'][0] += 1.6*s; p['q'][2] += .006*c; p['cab'][0] += 1.2*c; return p
def cam_lado(co): co.data.sensor_fit = 'VERTICAL'; co.data.angle = rad(27); mira(co, (-5.6, -1.2, 1.5), (0, -.35, .95))
def faz():
    act = bpy.data.actions.new(NOME); act.use_fake_user = True; arm.animation_data_create(); arm.animation_data.action = act; ant = {}; FOLGA.clear(); bpy.context.scene.render.fps = FPS
    for fr in range(FIM+1): aplica(*resolve(tremor(pose_em(A, fr), fr)), fr, ant)
    act.use_frame_range = True; act.frame_start = 0; act.frame_end = FIM; todos = mede(A, act, range(FIM+1)); print('GG folga perna', [(f, round(FOLGA['RightLeg'], 3)) for f in range(FIM+1) if not FOLGA.clear() and resolve(tremor(pose_em(A, f), f)) and FOLGA.get('RightLeg', 0) > .003]); A['med'] = todos[CONTATO]; A['min_ico'] = min(t['min_ico'] for t in todos)
    print('GG', {k: round(v, 3) for k, v in A['med'].items()}, 'menor ico %.3f corpo %.3f..%.3f' % (A['min_ico'], min(t['min_corpo'] for t in todos), max(t['min_corpo'] for t in todos)), 'folga', {k: round(v, 3) for k, v in FOLGA.items()}); return act
# tempos do jogo (BreakerAsura.asset, _asuraVolley) e a conta de BreakerGauntletCombat.AsuraScales.cs, PoseAsura
IMP_S, DUR, STOP = .7, .95, .14
def fase(t, wind, hold, rel):
    c = CONTATO/FIM; hold = min(hold, c); sai = max(IMP_S*.5, IMP_S-rel); arma = max(.01, min(wind, sai*.8))
    if t >= IMP_S: u = min(1, (t-IMP_S)/(DUR-IMP_S)); return c+(1-c)*u*u
    if t < arma: u = t/arma; return hold*u*(2-u)
    return hold+(c-hold)*min(1, max(0, (t-sai)/(IMP_S-sai)))
CAMPOS = (.28, ARMADO/FIM, .35)

if __name__ == '__main__':
    modo, TMP = sys.argv[-2:]; act = faz(); sc = bpy.context.scene
    if modo == 'final':
        js = json.load(open(AQUI+'/quadros_de_contato.json', encoding='utf-8')); fbx, blend = f'{AQUI}/{NOME}.fbx', AQUI+'/Manopla_Asura.blend'
        if os.path.exists(fbx) or os.path.exists(blend) or any(c['clipe'] == NOME for c in js['clipes']): raise SystemExit('ja existe')
        for o in bpy.data.objects: o.select_set(o == arm)
        bpy.context.view_layer.objects.active = arm; n0 = sc.name; sc.name = NOME; sc.frame_start, sc.frame_end = 0, FIM; sc.frame_set(0)
        bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1, bake_anim_simplify_factor=0, mesh_smooth_type='OFF', use_armature_deform_only=False, axis_forward='-Z', axis_up='Y', path_mode='RELATIVE')
        sc.name = n0; bpy.ops.wm.save_as_mainfile(filepath=blend, copy=True, relative_remap=True); m = A['med']
        js['clipes'].append(dict(clipe=NOME, arquivo=NOME+'.fbx', fps=60, quadros=FIM, duracao_clipe_s=FIM/60, quadro_contato=CONTATO, segundo_contato_clipe=CONTATO/60, fase_contato=round(CONTATO/FIM, 4),
            no_jogo=dict(antes_do_contato_s=IMP_S, depois_do_contato_s=.25, hitstop_s=STOP), campos_propostos=dict(poseWindUp=CAMPOS[0], poseHold=round(CAMPOS[1], 4), poseRelease=CAMPOS[2]), mao='direita (Ico)',
            alcance_frente_m=round(m['frente'], 3), altura_ponta_m=round(m['z'], 3), distancia_ate_centro_do_alvo_m=round(1.7-m['frente'], 3), distancia_ate_superficie_do_alvo_m=round(1.54-m['frente'], 3), altura_minima_ico_no_contato_m=round(m['min_ico'], 4), altura_minima_ico_no_clipe_m=round(A['min_ico'], 4),
            origem_do_tempo='BreakerAsura.asset (_asuraVolley: impact 0.7, duration 0.95, hitStop 0.14) + BreakerGauntletCombat.AsuraScales.cs (PoseAsura)', onde_trocar='Assets/_Project/ScriptableObjects/Abilities/Weapon/BreakerAsura.asset (_poses)', entrada='_poses[0] (motion 1), contact 0.7222'))
        json.dump(js, open(AQUI+'/quadros_de_contato.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    co = luz_e_piso()
    fs = (5, 18, 27, 35, 37, 39, 47) if modo == 'teste' else (5, 18, 34, 39, 47)
    for i, f in enumerate(fs):
        sc.frame_set(f); cam_lado(co); tira(f'{TMP}/L{i}.png', 480, 480); cam_jogo(co, -60, 240); tira(f'{TMP}/J{i}.png', 480, 480)
        if modo == 'final': tira(f'{TMP}/R{i}.png', 240, 240)
        cam_jogo(co, 180, 240); tira(f'{TMP}/F{i}.png', 480, 480)
    if modo == 'final':
        N = round(IMP_S*240); seq = [0.]*60+[fase(i/240, *CAMPOS)*FIM for i in range(N)]+[float(CONTATO)]*round(STOP*240)+[fase(IMP_S+i/240, *CAMPOS)*FIM for i in range(round(.25*240)+1)]+[float(FIM)]*60
        ant = None; k = 0; idx = []
        for f in seq:
            if f != ant:
                sc.frame_set(int(f), subframe=f-int(f)); cam_lado(co); tira(f'{TMP}/vL{k:04d}.png', 480, 480); cam_jogo(co, -60, 240); tira(f'{TMP}/vJ{k:04d}.png', 480, 480); k += 1; ant = f
            idx.append(k-1)
        json.dump(idx, open(TMP+'/idx.json', 'w')); print('GG fim', len(idx), k)
