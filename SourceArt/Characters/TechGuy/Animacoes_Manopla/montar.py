"""Gera .blend, FBX, JSON e quadros das previas. Uso no cabecalho de golpes.py."""
import sys, os, json; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import golpes; from golpes import *; from previa import *
TMP = sys.argv[-1]; os.makedirs(TMP, exist_ok=True); sc = bpy.context.scene
def novo(p):
    if os.path.exists(p): raise SystemExit('ja existe: '+p)
    return p
acts = constroi()
ALVO, RAIO = 1.7, .16
BAS = 'Assets/_Project/Resources/Weapons/Melee/Gauntlet/Gauntlet.asset (attackSpeed 0.2; _basicProfile impacto 0.4; hitstop 0.05) + Scripts/Characters/Player/Actions/CharControlScript.cs (duracao limitada ao attackInterval)'
SHO = 'Assets/_Project/ScriptableObjects/Abilities/Weapon/BreakerShock.asset (activeTime 0.8; impactos 0.34 e 0.64; hitstop 0.04 e 0.12) + BreakerGauntletCombat.cs (PresentationEnd: golpe anterior termina em contato + 0.04)'
LIB = 'Assets/_Project/Resources/Combat/SkillAnimations.asset'
TEMPO = {'Manopla_Jab': (.08, .12, .05, BAS, 'PunchRight (motion 1), contact 0.3333'), 'Manopla_Cruzado': (.08, .12, .05, BAS, 'PunchLeft (motion 0), contact 0.3333'),
 'Manopla_Uppercut': (.08, .12, .05, BAS, 'sem entrada hoje: o terceiro golpe usa PunchRight; precisa de entrada nova, contact 0.3333'), 'Manopla_Abalo': (.2, .288, .12, SHO, '_poses[1] (motion 2), contact 0.55')}
js = []
for n, g in GOLPES.items():
    a, d, h, o, l = TEMPO[n]; m = g['med']
    js.append(dict(clipe=n, arquivo=n+'.fbx', fps=60, quadros=g['n'], duracao_clipe_s=round(g['n']/60, 4), quadro_contato=g['c'], segundo_contato_clipe=round(g['c']/60, 4), fase_contato=round(g['c']/g['n'], 4),
     no_jogo=dict(antes_do_contato_s=a, depois_do_contato_s=d, hitstop_s=h, velocidade_antes=round(g['c']/60/a, 2), velocidade_depois=round((g['n']-g['c'])/60/d, 2)),
     mao='esquerda (mao livre)' if g['mao'] == 'Left' else 'direita (Ico)', alcance_frente_m=round(m['frente'], 3), altura_ponta_m=round(m['z'], 3), distancia_ate_centro_do_alvo_m=round(ALVO-m['frente'], 3), distancia_ate_superficie_do_alvo_m=round(ALVO-RAIO-m['frente'], 3),
     altura_minima_ico_no_contato_m=round(m['min_ico'], 4)+0., altura_minima_ico_no_clipe_m=round(g['min_ico'], 4)+0., origem_do_tempo=o, onde_trocar=SHO.split(' ')[0]+' (_poses)' if n == 'Manopla_Abalo' else LIB, entrada=l))
json.dump(dict(alvo='centro a 1.7 m, raio 0.16 m (CapsuleCollider do Grunt: 0.32 x escala 0.5)', medidas='malha do Dante_Jogo no Blender, nao no Unity', clipes=js), open(novo(AQUI+'/quadros_de_contato.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
# FBX: so a armacao, uma acao por arquivo
for o in bpy.data.objects: o.select_set(o == arm)
bpy.context.view_layer.objects.active = arm; nome0 = sc.name
for n, g in GOLPES.items():
    arm.animation_data.action = acts[n]; sc.frame_start, sc.frame_end = 0, g['n']; sc.name = n; sc.frame_set(0)
    bpy.ops.export_scene.fbx(filepath=novo(f'{AQUI}/{n}.fbx'), use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1, bake_anim_simplify_factor=0, mesh_smooth_type='OFF', use_armature_deform_only=False, axis_forward='-Z', axis_up='Y', path_mode='RELATIVE')
sc.name = nome0; arm.animation_data.action = acts['Manopla_Jab']; sc.frame_end = 36
bpy.ops.wm.save_as_mainfile(filepath=novo(AQUI+'/Manopla_Golpes.blend'), copy=True, relative_remap=True)
# folhas
co = luz_e_piso()
for n, fs in {'Manopla_Jab': (4, 9, 12, 26), 'Manopla_Cruzado': (4, 9, 12, 26), 'Manopla_Uppercut': (5, 9, 12, 26), 'Manopla_Abalo': (11, 18, 22, 34)}.items():
    arm.animation_data.action = acts[n]
    for i, f in enumerate(fs):
        sc.frame_set(f); cam_lado(co); tira(f'{TMP}/{n}_L{i}.png', 480, 480); cam_jogo(co, -60, 240); tira(f'{TMP}/{n}_J{i}.png', 480, 480); tira(f'{TMP}/{n}_R{i}.png', 240, 240)
# video: mesma conta do SkillAnimationPlayer, um quadro a cada 1/240 s
seq = []
def parte(n, ini=0.):
    a, d, h, _, _ = TEMPO[n]; g = GOLPES[n]; N = g['n']; c = g['c']
    seq.extend((n, c*i/(a*240)) for i in range(round(a*240))); seq.extend([(n, c)]*round(h*240)); seq.extend((n, c+(N-c)*i/(d*240)) for i in range(round(d*240)))
seq += [('Manopla_Jab', 0)]*60
for n in ('Manopla_Jab', 'Manopla_Cruzado', 'Manopla_Uppercut'): parte(n)
seq += [('Manopla_Uppercut', 36)]*60; parte('Manopla_Abalo'); seq += [('Manopla_Abalo', 40)]*60
ant = None; k = 0; idx = []
for n, f in seq:
    if (n, f) != ant:
        arm.animation_data.action = acts[n]; sc.frame_set(int(f), subframe=f-int(f)); cam_lado(co); tira(f'{TMP}/vL{k:04d}.png', 480, 480); cam_jogo(co, -60, 240); tira(f'{TMP}/vJ{k:04d}.png', 480, 480); k += 1; ant = (n, f)
    idx.append(k-1)
json.dump(idx, open(TMP+'/idx.json', 'w')); print('GG fim', len(idx), k)
