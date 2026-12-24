"""Sequencia (E): dois socos curtos que alternam sem salto e um final carregado. Usa golpes.py e previa.py sem mexer neles. Rodar:
blender -b --factory-startup ../Dante_Jogo/Dante_Jogo.blend --python rajada.py -- [teste|final] <pasta de quadros temporarios>
Nao grava por cima de arquivo existente; acrescenta as entradas ao quadros_de_contato.json."""
import sys, os, json, inspect; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import golpes; from golpes import *; from previa import *
# ---------------------------------------------------------------- o que esticar
CARGA, SOCO, VOLTA = 21, 4, 24                 # quadros a 60 fps do final: 0.35 s puxando + 0.067 s socando = 0.42 s; volta 0.40 s
RITMO, PRIMEIRO, QTD = .12, .12, 6             # s: entre contatos rapidos, primeiro contato; quantos
FINAL, RECUPERA = 1.15, .40                    # s da habilidade: contato final e o que vem depois
STOP_R, STOP_F = .03, .14                      # pausas aplicadas pelo codigo (so entram no video)
SOBRA_R, SOBRA_F = min(.04, RITMO*.25), min(.04, (FINAL-PRIMEIRO-(QTD-1)*RITMO)*.25)   # PresentationEnd do codigo
CF = CARGA+SOCO; NF = CF+VOLTA; CR, NR = 12, 36
RAP = [PRIMEIRO+i*RITMO for i in range(QTD)]; DUR = FINAL+RECUPERA
# pe pode sair do chao na passada: mesma conta de golpes.resolve, com altura opcional
_s = inspect.getsource(golpes.resolve); _a = "HEAD[S+'Toes'].z+.006"; assert _a in _s
exec(_s.replace(_a, _a+"+p.get('alto', {}).get(S, 0)").replace('def resolve', 'def resolve_alto'), golpes.__dict__); resolve_alto = golpes.resolve_alto
PES = dict(pe=(-.18, .42, 10, 0), pd=(.20, -.22, -36, 20))
# pose de passagem: fim e comeco dos dois socos e comeco do final
MEIO = G(q=(.0, .10, .25, -6, 12, 0), t=(-4, 16, 0), **PES, me=(-.11, .56, 1.16), de=(.1, 1, .35), md=(.12, .50, 1.14), dd=(-.1, 1, .35), cab=(0, 4))
def M(**k): r = dict(MEIO); r.update(k); return r
E_ = dict(ce=(-.8, 0, -.8), oe=(-.35, 0, 1)); D_ = dict(cd=(.8, 0, -.8), od=(.35, 0, 1))
CLIPES = {
 'Manopla_Rajada_Esq': dict(n=NR, c=CR, mao='Left', k=[(0, MEIO),
  (5, M(q=(.01, .07, .26, 4, 12, 0), t=(8, 16, 0), me=(-.21, .24, 1.12), de=(.1, 1, .1), md=(.13, .44, 1.17))),
  (CR, M(q=(-.01, .20, .28, -28, 14, 0), t=(-30, 18, 0), me=(-.02, 1.065, 1.06), de=(0, 1, -.05), **E_, md=(.20, .20, 1.14), dd=(-.1, 1, .3))),
  (NR, MEIO)]),
 'Manopla_Rajada_Dir': dict(n=NR, c=CR, mao='Right', k=[(0, MEIO),
  (5, M(q=(.02, .07, .26, -20, 12, 0), t=(-18, 16, 0), md=(.23, .16, 1.10), dd=(-.1, 1, .1), me=(-.10, .50, 1.18))),
  (CR, M(q=(-.02, .21, .28, 20, 14, 0), t=(26, 18, 0), md=(.01, 1.075, 1.04), dd=(0, 1, -.05), **D_, me=(-.20, .24, 1.16), de=(.1, 1, .3))),
  (NR, MEIO)])}
_bote = dict(pe=(-.20, 1.00, 12, 0), pd=(.20, .03, -4, 66), dd=(0, 1, -.06), cd=(.9, 0, -.6), od=(.35, 0, 1), ce=(-.7, -.6, .5), de=(-.35, -.7, -.5), oe=(-1, .1, .3), cab=(0, -4))
CLIPES['Manopla_Rajada_Final'] = dict(n=NF, c=CF, mao='Right', k=[(0, MEIO),
  # puxa: torce o corpo e cola a Ico no quadril
  (round(CARGA*.36), M(q=(.05, -.02, .36, -46, 18, 6), t=(-34, 20, 4), pe=(-.17, .36, 6, 10), pd=(.24, -.30, -58, 4), md=(.34, -.24, .92), dd=(.1, 1, -.15), cd=(.5, -1, .2), od=(.8, 0, .6), me=(.06, .40, 1.14), de=(.75, .35, .5), ce=(-.8, .3, -.4), oe=(-.4, 1, .2), cab=(0, 2))),
  # afunda ate o limite, peso na perna de tras
  (CARGA, M(q=(.07, -.12, .47, -64, 24, 10), t=(-46, 26, 6), pe=(-.16, .32, 4, 26), pd=(.24, -.30, -66, 0), md=(.32, -.46, .80), dd=(.15, 1, -.15), cd=(.4, -1, .3), od=(.8, 0, .6), me=(.12, .28, 1.02), de=(.85, .1, .4), ce=(-.7, .5, -.3), oe=(-.3, 1, .2), cab=(0, 0))),
  (CF, M(q=(-.04, .58, .47, 54, 26, -2), t=(34, 20, -4), md=(-.02, 1.42, .95), me=(-.52, .02, 1.02), **_bote)),
  # excesso e retorno, sem quadro parado: a pausa e do codigo
  (CF+3, M(q=(-.04, .62, .50, 60, 29, -2), t=(39, 23, -4), md=(-.03, 1.44, .92), me=(-.49, .06, 1.04), **_bote)),
  # recuperacao pesada: solta o braco, puxa a perna da frente, sobe por ultimo
  (CF+round(VOLTA*.58), M(q=(-.01, .26, .32, 18, 18, 0), t=(14, 24, 0), pe=(-.18, .62, 10, 0), pd=(.19, -.04, -20, 44), md=(.12, .84, .90), dd=(-.05, 1, -.1), me=(-.26, .34, 1.06), de=(.1, 1, .3), cab=(0, 6))),
  (NF, GUARDA)])
def ajusta(nome, p, fr):
    if nome != 'Manopla_Rajada_Final': return p
    if fr < CF:   # tremor que cresce com a carga e some no soco
        f = (fr/CARGA)**1.5*min(1, max(0, (CARGA+1-fr)/1.5)); s = math.sin(fr*2.3)*f; c = math.cos(fr*1.8)*f
        p['md'] = [p['md'][0]+.012*s, p['md'][1]+.012*c, p['md'][2]+.014*c]; p['me'][2] += .010*s; p['t'][0] += 1.8*s; p['q'][2] += .007*c; p['cab'][0] += 1.4*c
    u = (fr-CARGA)/SOCO; v = (fr-CF-3)/(VOLTA-3)
    p['alto'] = {'Left': .05*math.sin(math.pi*u) if 0 < u < 1 else .045*math.sin(math.pi*v) if 0 < v < 1 else 0}; return p
def faz():
    bpy.context.scene.render.fps = FPS; arm.animation_data_create(); acts = {}
    for nome, g in CLIPES.items():
        act = bpy.data.actions.new(nome); act.use_fake_user = True; arm.animation_data.action = act; ant = {}; folga = {}
        for fr in range(g['n']+1):
            FOLGA.clear(); aplica(*resolve_alto(ajusta(nome, pose_em(g, fr), fr)), fr, ant)
            for k, v in FOLGA.items(): folga.setdefault(k, []).append((fr, round(v, 3)))
        act.use_frame_range = True; act.frame_start = 0; act.frame_end = g['n']; acts[nome] = act; t = mede(g, act, range(g['n']+1)); g['med'] = t[g['c']]; g['min_ico'] = min(x['min_ico'] for x in t)
        print('GG', nome, {k: round(v, 3) for k, v in g['med'].items()}, 'menor ico %.3f corpo %.3f..%.3f' % (g['min_ico'], min(x['min_corpo'] for x in t), max(x['min_corpo'] for x in t)), 'folga', {k: (v[0][0], v[-1][0], max(x[1] for x in v)) for k, v in folga.items()})
    return acts
def cam_l(co): co.data.sensor_fit = 'VERTICAL'; co.data.angle = rad(27); mira(co, (-5.6, -1.4, 1.5), (0, -.5, .9))
# a conta de SampleAuthoredPresentation / SkillAnimationPlayer.Strike
def linha():
    r = []; t0 = 0
    for i, c in enumerate(RAP+[FINAL]):
        n = 'Manopla_Rajada_Final' if i == QTD else ('Manopla_Rajada_Dir', 'Manopla_Rajada_Esq')[i % 2]; fim = DUR if i == QTD else c+(SOBRA_F if i == QTD-1 else SOBRA_R)
        r.append((n, t0, c, fim)); t0 = fim
    return r
def video(q=240):
    s = [('Manopla_Rajada_Final', float(NF))]*(q//3)
    for n, a, c, b in linha():
        g = CLIPES[n]; k = round((c-a)*q); s += [(n, g['c']*i/k) for i in range(k)]+[(n, float(g['c']))]*round((STOP_F if n.endswith('Final') else STOP_R)*q)
        k = round((b-c)*q); s += [(n, g['c']+(g['n']-g['c'])*i/k) for i in range(k)]
    return s+[('Manopla_Rajada_Final', float(NF))]*(q//3)

if __name__ == '__main__':
    modo, TMP = sys.argv[-2:]; acts = faz(); sc = bpy.context.scene; L = linha()
    print('GG tempos', [round(x, 3) for x in RAP], 'final %.4f dur %.4f' % (FINAL, DUR), 'at', [round(x/DUR, 4) for x in RAP+[FINAL]])
    if modo == 'final':
        js = json.load(open(AQUI+'/quadros_de_contato.json', encoding='utf-8')); blend = AQUI+'/Manopla_Rajada.blend'
        if os.path.exists(blend) or any(os.path.exists(f'{AQUI}/{n}.fbx') for n in CLIPES) or any(c['clipe'] in CLIPES for c in js['clipes']): raise SystemExit('ja existe')
        for o in bpy.data.objects: o.select_set(o == arm)
        bpy.context.view_layer.objects.active = arm; n0 = sc.name
        for n, g in CLIPES.items():
            arm.animation_data.action = acts[n]; sc.name = n; sc.frame_start, sc.frame_end = 0, g['n']; sc.frame_set(0)
            bpy.ops.export_scene.fbx(filepath=f'{AQUI}/{n}.fbx', use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1, bake_anim_simplify_factor=0, mesh_smooth_type='OFF', use_armature_deform_only=False, axis_forward='-Z', axis_up='Y', path_mode='RELATIVE')
            m = g['med']; fi = n.endswith('Final'); c = g['c']; _, a, k, b = next(x for x in L[1:] if x[0] == n)
            js['clipes'].append(dict(clipe=n, arquivo=n+'.fbx', fps=60, quadros=g['n'], duracao_clipe_s=round(g['n']/60, 4), quadro_contato=c, segundo_contato_clipe=round(c/60, 4), fase_contato=round(c/g['n'], 4),
                no_jogo=dict(antes_do_contato_s=round(k-a, 4), depois_do_contato_s=round(b-k, 4), hitstop_s=STOP_F if fi else STOP_R, situacao='tempos combinados, ainda nao gravados no asset'),
                **(dict(carga=dict(quadro_fim=CARGA, fase_fim=round(CARGA/NF, 4), carga_no_clipe_s=round(CARGA/60, 4), soco_no_clipe_s=round(SOCO/60, 4), recuperacao_no_clipe_s=round(VOLTA/60, 4))) if fi else {}),
                mao='esquerda (mao livre)' if g['mao'] == 'Left' else 'direita (Ico)', alcance_frente_m=round(m['frente'], 3), altura_ponta_m=round(m['z'], 3), distancia_ate_centro_do_alvo_m=round(1.7-m['frente'], 3), distancia_ate_superficie_do_alvo_m=round(1.54-m['frente'], 3), altura_minima_ico_no_contato_m=round(m['min_ico'], 4), altura_minima_ico_no_clipe_m=round(g['min_ico'], 4),
                origem_do_tempo='constantes de rajada.py; leitura por BreakerGauntletCombat.SampleAuthoredPresentation', onde_trocar='Assets/_Project/ScriptableObjects/Abilities/Weapon/BreakerFlurry.asset (_poses)', entrada=f"_poses[{'6] (motion 0)' if fi else '1, 3, 5] (motion 1)' if g['mao'] == 'Left' else '0, 2, 4] (motion 0)'}, contact {round(c/g['n'], 4)}"))
        js['sequencia_proposta'] = dict(activeTime=round(DUR, 4), contatos_s=[round(x, 4) for x in RAP+[FINAL]], at=[round(x/DUR, 4) for x in RAP+[FINAL]])
        sc.name = n0; bpy.ops.wm.save_as_mainfile(filepath=blend, copy=True, relative_remap=True)
        json.dump(js, open(AQUI+'/quadros_de_contato.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    co = luz_e_piso(); F = 'Manopla_Rajada_Final'
    fs = [('Manopla_Rajada_Dir', 0), ('Manopla_Rajada_Dir', CR), ('Manopla_Rajada_Esq', 5), ('Manopla_Rajada_Esq', CR), (F, round(CARGA*.36)), (F, CARGA), (F, CARGA+2), (F, CF), (F, CF+round(VOLTA*.45)), (F, NF)]
    for i, (n, f) in enumerate(fs):
        arm.animation_data.action = acts[n]; sc.frame_set(f); cam_l(co); tira(f'{TMP}/L{i}.png', 480, 480); cam_jogo(co, -60, 240); tira(f'{TMP}/J{i}.png', 480, 480); cam_jogo(co, 180, 240); tira(f'{TMP}/F{i}.png', 480, 480)
    if modo == 'final':
        ant = None; k = 0; idx = []
        for n, f in video():
            if (n, f) != ant:
                arm.animation_data.action = acts[n]; sc.frame_set(int(f), subframe=f-int(f)); cam_l(co); tira(f'{TMP}/vL{k:04d}.png', 480, 480); cam_jogo(co, -60, 240); tira(f'{TMP}/vJ{k:04d}.png', 480, 480); k += 1; ant = (n, f)
            idx.append(k-1)
        json.dump(idx, open(TMP+'/idx.json', 'w')); print('GG fim', len(idx), k)
