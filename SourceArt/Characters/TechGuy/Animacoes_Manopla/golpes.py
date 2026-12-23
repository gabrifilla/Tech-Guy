"""Animacoes da Manopla sobre o TG_Rig (Dante_Jogo.blend). Rodar:
blender -b --factory-startup ../Dante_Jogo/Dante_Jogo.blend --python montar.py -- <pasta de quadros temporarios>
(montar.py nao grava por cima de arquivo existente)
Eixos das poses: d = direita do Dante, f = frente, z = altura (metros). Blender: frente = -Y, direita = -X."""
import bpy, math, sys, os, json
from mathutils import Matrix, Vector as V, Quaternion as Q
AQUI = os.path.dirname(os.path.abspath(__file__)); FPS = 60
arm = bpy.data.objects['TG_Rig']; BN = arm.data.bones
REST = {b.name: b.matrix_local.to_3x3() for b in BN}; HEAD = {b.name: b.head_local.copy() for b in BN}
def W(d, f, z): return V((-d, -f, z))
X, Z = V((1, 0, 0)), V((0, 0, 1))
rad = math.radians
def giro(a): return Q(Z, rad(a))          # + = lado direito vai para a frente
def frente(a): return Q(X, rad(a))        # + = dobra para a frente
def lado(a): return Q(V((0, -1, 0)), rad(a))  # + = inclina para a direita
def base(a, b):
    a = a.normalized(); b = (b - a*b.dot(a)).normalized(); return Matrix((a, b, a.cross(b))).transposed()
def leva(a0, b0, a1, b1): return (base(a1, b1) @ base(a0, b0).transposed()).to_quaternion()

# ---------------------------------------------------------------- poses-chave
# q = quadril (d, f, queda, giro, inclinacao p/ frente, inclinacao lateral); t = tronco somado ao quadril (giro, frente, lado)
# pe/pd = pe esquerdo/direito (d, f da bola do pe, giro da ponta, calcanhar levantado em graus)
# me/md = punho esquerdo/direito: pulso (d, f, z); de/dd = direcao do punho; ce/cd = para onde o cotovelo aponta; oe/od = costas da mao
def P(**k): return k
GUARDA = P(q=(.0, .03, .10, -18, 6, 0), t=(-10, 12, 0), pe=(-.15, .27, 8, 0), pd=(.17, -.12, -38, 18), cab=(0, 6),
    me=(-.09, .40, 1.41), de=(.2, .25, 1), ce=(-.45, .1, -1), oe=(-.5, 1, -.2),
    md=(.10, .27, 1.41), dd=(-.2, .25, 1), cd=(.45, 0, -1), od=(.5, 1, -.2))
def G(**k): r = dict(GUARDA); r.update(k); return r
BAIXA = G(q=(.0, .01, .07, -14, 4, 0), t=(-8, 8, 0), me=(-.13, .37, 1.29), md=(.15, .26, 1.28))
GOLPES = {
 'Manopla_Jab': dict(n=36, c=12, mao='Left', k=[
  (0, BAIXA),
  (4, G(q=(.03, -.02, .14, -10, 5, 0), t=(4, 12, 0), me=(-.12, .26, 1.27), de=(.1, .8, .5), pd=(.17, -.12, -38, 10))),
  (12, G(q=(-.02, .28, .23, -36, 14, 0), t=(-32, 16, 0), pe=(-.12, .54, 2, 0), pd=(.17, -.12, -46, 38), me=(-.02, 1.23, 1.06), de=(0, 1, -.08), ce=(-.75, 0, -1), oe=(-.35, 0, 1), md=(.13, .36, 1.34))),
  (18, G(q=(-.02, .29, .23, -37, 14, 0), t=(-33, 16, 0), pe=(-.12, .54, 2, 0), pd=(.17, -.12, -46, 38), me=(-.02, 1.24, 1.05), de=(0, 1, -.08), ce=(-.75, 0, -1), oe=(-.35, 0, 1), md=(.13, .37, 1.34))),
  (26, G(q=(-.01, .12, .14, -25, 8, 0), t=(-18, 13, 0), pe=(-.14, .36, 5, 6), me=(-.10, .64, 1.26), de=(.1, .8, .5), pd=(.17, -.12, -42, 28))),
  (36, GUARDA)]),
 'Manopla_Cruzado': dict(n=36, c=12, mao='Right', k=[
  (0, GUARDA),
  (4, G(q=(.05, -.03, .16, -36, 6, 4), t=(-22, 10, 2), md=(.26, .02, 1.22), dd=(-.1, .8, .5), pd=(.17, -.12, -40, 6), me=(-.06, .42, 1.38))),
  (12, G(q=(-.03, .36, .28, 36, 16, 0), t=(34, 20, -4), pe=(-.16, .60, 14, 0), pd=(.17, -.08, 4, 52), md=(.00, 1.29, .98), dd=(0, 1, -.14), cd=(.85, 0, -1), od=(.35, 0, 1), me=(-.20, .46, 1.24), de=(.3, .2, 1))),
  (18, G(q=(-.03, .37, .285, 37, 16, 0), t=(35, 20, -4), pe=(-.16, .60, 14, 0), pd=(.17, -.08, 4, 52), md=(.00, 1.30, .97), dd=(0, 1, -.14), cd=(.85, 0, -1), od=(.35, 0, 1), me=(-.20, .46, 1.24), de=(.3, .2, 1))),
  (26, G(q=(-.01, .14, .16, 6, 9, 0), t=(8, 14, 0), pe=(-.155, .38, 10, 6), pd=(.17, -.10, -20, 34), md=(.10, .64, 1.22), dd=(-.1, .8, .5), me=(-.12, .42, 1.34))),
  (36, GUARDA)]),
 'Manopla_Uppercut': dict(n=36, c=12, mao='Right', k=[
  (0, GUARDA),
  (5, G(q=(.09, .04, .36, -34, 16, 8), t=(-20, 20, 6), pe=(-.16, .34, 10, 0), pd=(.20, -.12, -36, 12), md=(.32, .10, .74), dd=(-.05, .9, -.25), cd=(.3, -1, -.1), od=(.6, .2, -1), me=(-.10, .46, 1.22))),
  (12, G(q=(-.03, .42, .22, 36, 6, 0), t=(34, 6, -6), pe=(-.16, .62, 16, 0), pd=(.17, -.06, 8, 54), md=(.00, .95, 1.22), dd=(-.02, .62, 1), cd=(.25, -.1, -1), od=(.1, 1, -.62), me=(-.22, .42, 1.24), de=(.35, .2, 1))),
  (18, G(q=(-.03, .35, .17, 42, -4, 0), t=(38, -8, -8), pe=(-.16, .62, 16, 0), pd=(.17, -.06, 10, 60), md=(-.03, .80, 1.60), dd=(-.05, .15, 1), cd=(.25, .2, -1), od=(.1, 1, -.15), me=(-.24, .32, 1.26), de=(.35, .2, 1))),
  (27, G(q=(-.01, .14, .09, 6, 4, 0), t=(6, 8, 0), pe=(-.155, .38, 10, 6), pd=(.17, -.10, -20, 34), md=(.12, .46, 1.44), dd=(-.15, .3, 1), me=(-.15, .39, 1.32))),
  (36, BAIXA)]),
 'Manopla_Abalo': dict(n=40, c=22, mao='Right', k=[
  (0, GUARDA),
  (11, G(q=(.03, -.04, .05, -24, -8, 2), t=(-18, -14, 4), pe=(-.16, .36, 10, 10), pd=(.18, -.20, -34, 8), md=(.30, .02, 1.90), dd=(-.1, -.35, 1), cd=(.75, .5, -.1), od=(.2, -1, -.3), me=(-.16, .52, 1.42), de=(.1, .7, .7), cab=(0, -4))),
  (14, G(q=(.02, .02, .12, -14, 2, 2), t=(-8, 2, 2), pe=(-.17, .44, 10, 0), pd=(.18, -.22, -28, 22), md=(.26, .32, 1.84), dd=(-.05, .6, .8), cd=(.8, .3, -.2), od=(.1, -.8, .6), me=(-.22, .46, 1.20), de=(.1, .7, .7))),
  (22, G(q=(.0, .22, .60, 28, 38, 2), t=(28, 44, 4), pe=(-.20, .52, 14, 0), pd=(.18, -.32, -6, 62), md=(.06, .84, .15), dd=(0, .10, -1), cd=(.9, -.25, .3), od=(.15, 1, .1), me=(-.46, .02, .82), de=(-.45, -.55, -.5), ce=(-.4, -.6, .6), oe=(-.5, .2, .8), cab=(0, -26))),
  (27, G(q=(.0, .22, .60, 28, 38, 2), t=(28, 44, 4), pe=(-.20, .52, 14, 0), pd=(.18, -.32, -6, 62), md=(.06, .84, .15), dd=(0, .10, -1), cd=(.9, -.25, .3), od=(.15, 1, .1), me=(-.46, .02, .81), de=(-.45, -.55, -.5), ce=(-.4, -.6, .6), oe=(-.5, .2, .8), cab=(0, -26))),
  (34, G(q=(.0, .10, .24, 2, 14, 0), t=(4, 20, 0), pe=(-.16, .38, 10, 6), pd=(.17, -.20, -24, 32), md=(.18, .46, .80), dd=(-.1, .8, -.2), od=(.4, .3, .8), me=(-.26, .28, 1.02), de=(.1, .6, .8), cab=(0, -8))),
  (40, BAIXA)]),
}

# ---------------------------------------------------------------- interpolacao monotona (sem passar da pose)
def curva(ks, vs, fr):
    i = 0
    while i < len(ks)-2 and fr > ks[i+1]: i += 1
    def m(j):
        if j in (0, len(ks)-1): return 0.
        a = (vs[j]-vs[j-1])/(ks[j]-ks[j-1]); b = (vs[j+1]-vs[j])/(ks[j+1]-ks[j]); return 0. if a*b <= 0 else 2*a*b/(a+b)
    h = ks[i+1]-ks[i]; t = min(1, max(0, (fr-ks[i])/h)); a, b = vs[i], vs[i+1]
    m0, m1 = m(i), m(i+1)
    # impacto: chega ao contato em velocidade, sem desacelerar
    if IMP is not None and ks[i+1] == IMP: m1 = 1.6*(b-a)/h
    return (2*t**3-3*t**2+1)*a+(t**3-2*t**2+t)*h*m0+(3*t**2-2*t**3)*b+(t**3-t**2)*h*m1
IMP = None
def pose_em(g, fr):
    global IMP
    IMP = g['c']; ks = [k for k, _ in g['k']]; r = {}
    for n in GUARDA: r[n] = [curva(ks, [p[n][i] for _, p in g['k']], fr) for i in range(len(GUARDA[n]))]
    return r

# ---------------------------------------------------------------- corpo
FOLGA = {}
def membro(raiz, alvo, polo, a, b, quem):
    d = alvo-raiz; L = d.length; m = a+b-.010
    if L > m: FOLGA[quem] = max(FOLGA.get(quem, 0), L-m); L = m
    u = d.normalized(); p = (polo-u*polo.dot(u)).normalized(); x = (a*a-b*b+L*L)/(2*L); return raiz+u*x+p*math.sqrt(max(0, a*a-x*x)), raiz+u*L
def resolve(p):
    D = {}; H = {}
    qd, qf, qq, qg, qi, ql = p['q']; tg, ti, tl = p['t']
    D['Root'] = Q(); H['Root'] = HEAD['Root'].copy()
    D['Hips'] = giro(qg) @ frente(qi) @ lado(ql); H['Hips'] = HEAD['Hips']+W(qd, qf+.03, -qq)
    def fk(n):
        pai = BN[n].parent.name; H[n] = H[pai]+D[pai] @ (HEAD[n]-HEAD[pai])
    for n, s in (('Spine', .35), ('Chest', .7), ('UpperChest', 1.)):
        fk(n); D[n] = giro(qg+tg*s) @ frente(qi+ti*s) @ lado(ql+tl*s)
    olha = (qg+tg)*.12+p['cab'][0]; fk('Neck'); D['Neck'] = giro((qg+tg)*.5+olha*.5) @ frente((qi+ti)*.5+p['cab'][1]*.5)
    fk('Head'); D['Head'] = giro(olha) @ frente((qi+ti)*.12+p['cab'][1])
    for S, s, m, d_, c, o in (('Left', -1, 'me', 'de', 'ce', 'oe'), ('Right', 1, 'md', 'dd', 'cd', 'od')):
        fk(S+'Shoulder'); alvo = W(*p[m]); t = D['UpperChest']
        # ombro acompanha o soco (ate 22 graus para a frente e um pouco para cima)
        solto = H[S+'Shoulder']+t @ (HEAD[S+'UpperArm']-HEAD[S+'Shoulder']); v = t.inverted() @ (alvo-solto)
        av = max(0, min(1, (-v.y-.25)/.30)); al = max(0, min(1, (v.z+.05)/.35))
        D[S+'Shoulder'] = t @ Q(Z, rad(22*av*s)) @ Q(V((0, 1, 0)), rad(14*al*s))
        fk(S+'UpperArm'); polo = W(*p[c]); a = BN[S+'UpperArm'].length; b = (HEAD[S+'Hand']-HEAD[S+'LowerArm']).length
        co, pu = membro(H[S+'UpperArm'], alvo, polo, a, b, S+'Arm'); eixo = V((-s, 0, 0)); costas = V((0, 1, 0))
        u1, u2 = co-H[S+'UpperArm'], pu-co
        n1 = (pu-H[S+'UpperArm']).normalized(); cot = polo-n1*polo.dot(n1)
        D[S+'UpperArm'] = leva(eixo, costas, u1, cot); D[S+'LowerArm'] = leva(eixo, costas, u2, cot)
        D[S+'Hand'] = leva(eixo, Z, W(*p[d_]), W(*p[o])); H[S+'LowerArm'] = co; H[S+'Hand'] = pu
        # metade do giro da mao vai para o antebraco
        rel = D[S+'LowerArm'].inverted() @ D[S+'Hand']; tw = Q((rel.w, rel.x, 0, 0)); tw.normalize()
        if tw.w < 0: tw.negate()
        D[S+'LowerArm'] = D[S+'LowerArm'] @ Q().slerp(tw, .55)
    for S, pe in (('Left', 'pe'), ('Right', 'pd')):
        fk(S+'UpperLeg'); d, f, g, h = p[pe]; bola = W(d, f, HEAD[S+'Toes'].z+.006)
        D[S+'Foot'] = giro(g) @ frente(h); D[S+'Toes'] = giro(g)
        tor = bola+D[S+'Foot'] @ (HEAD[S+'Foot']-HEAD[S+'Toes']); polo = giro(g) @ V((0, -1, 0))+W(-.18 if S == 'Left' else .18, .25, 0)
        jo, to = membro(H[S+'UpperLeg'], tor, polo, BN[S+'UpperLeg'].length, (HEAD[S+'Foot']-HEAD[S+'LowerLeg']).length, S+'Leg')
        fr0 = V((0, -1, 0)); D[S+'UpperLeg'] = leva(-Z, fr0, jo-H[S+'UpperLeg'], polo); D[S+'LowerLeg'] = leva(-Z, fr0, to-jo, polo)
        H[S+'Foot'] = to
    for S, s in (('Left', 1), ('Right', -1)):   # punho fechado (a Ico ja vem fechada; serve a mao humana)
        for d in ('Index', 'Middle', 'Ring', 'Little'):
            for e, a in (('Proximal', 52), ('Intermediate', 62), ('Distal', 38)): D[S+d+e] = D[BN[S+d+e].parent.name] @ Q(V((0, 1, 0)), rad(a*s))
        for e, a in (('Proximal', 22), ('Intermediate', 25), ('Distal', 25)): D[S+'Thumb'+e] = D[BN[S+'Thumb'+e].parent.name] @ Q(Z, rad(a*s))
    return D, H
def aplica(D, H, fr, ant):
    for b in BN:
        n = b.name; pb = arm.pose.bones[n]; pai = b.parent
        dp = D[pai.name] if pai else Q(); q = (REST[n].transposed() @ (dp.inverted() @ D.get(n, dp)).to_matrix() @ REST[n]).to_quaternion()
        if n in ant and ant[n].dot(q) < 0: q.negate()
        ant[n] = q; pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = q; pb.keyframe_insert('rotation_quaternion', frame=fr)
        if n == 'Hips': pb.location = REST[n].transposed() @ (H[n]-HEAD[n]); pb.keyframe_insert('location', frame=fr)

# ---------------------------------------------------------------- medidas na malha
def pontos(nome):
    o = bpy.data.objects[nome]; dg = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(dg); m = e.to_mesh(); r = [e.matrix_world @ v.co for v in m.vertices]; e.to_mesh_clear(); return r
def mede(g, act, frs):
    arm.animation_data.action = act; out = []
    for fr in frs:
        bpy.context.scene.frame_set(int(fr), subframe=fr-int(fr)); ico = pontos('Ico_Fechada'); body = pontos('Dante_Body')
        esq = [v for v, w in zip(body, MAOE) if w]; s = ico if g['mao'] == 'Right' else esq
        ti = max(s, key=lambda v: -v.y); out.append(dict(q=fr, frente=-ti.y, d=-ti.x, z=ti.z, min_ico=min(v.z for v in ico), min_corpo=min(v.z for v in body)))
    return out
_b = bpy.data.objects['Dante_Body']; _g = {g.index for g in _b.vertex_groups if g.name.startswith('Left') and any(k in g.name for k in ('Hand', 'Index', 'Middle', 'Ring', 'Little', 'Thumb'))}
MAOE = [any(g.group in _g and g.weight > .5 for g in v.groups) for v in _b.data.vertices]

def assenta():
    """desce/sobe o pulso do Abalo ate o ponto mais baixo da Ico tocar z = 0 no contato"""
    g = GOLPES['Manopla_Abalo']; act = bpy.data.actions.new('tmp'); arm.animation_data.action = act
    for _ in range(6):
        for k, p in g['k']:
            if k in (22, 27): aplica(*resolve(p), k, {})
        m = mede(g, act, [22, 27])
        for (k, p), r in zip([x for x in g['k'] if x[0] in (22, 27)], m): p['md'] = (*p['md'][:2], p['md'][2]-r['min_ico'])
    print('GG assenta', [round(r['min_ico'], 4) for r in m]); arm.animation_data.action = None; bpy.data.actions.remove(act)
def constroi():
    sc = bpy.context.scene; sc.render.fps = FPS; arm.animation_data_create(); acts = {}; assenta()
    for nome, g in GOLPES.items():
        act = bpy.data.actions.new(nome); act.use_fake_user = True; arm.animation_data.action = act; ant = {}; FOLGA.clear()
        for fr in range(g['n']+1): aplica(*resolve(pose_em(g, fr)), fr, ant)
        act.use_frame_range = True; act.frame_start = 0; act.frame_end = g['n']; acts[nome] = act
        c = mede(g, act, [g['c']])[0]; todos = mede(g, act, range(g['n']+1))
        print('GG', nome, 'contato f%.3f d%.3f z%.3f icoMin %.3f' % (c['frente'], c['d'], c['z'], c['min_ico']), 'menor ico %.3f' % min(t['min_ico'] for t in todos), 'corpo min %.3f..%.3f' % (min(t['min_corpo'] for t in todos), max(t['min_corpo'] for t in todos)), 'folga', {k: round(v, 3) for k, v in FOLGA.items()})
        g['med'] = c; g['min_ico'] = min(t['min_ico'] for t in todos)
    return acts
