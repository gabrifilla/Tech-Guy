"""Previas (Eevee): importado por montar.py"""
import bpy, math, os
from golpes import *
def luz_e_piso():
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
    sc.view_settings.view_transform = 'Standard'; sc.render.film_transparent = False
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .6, .75, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1.5
    s = bpy.data.lights.new('sol', 'SUN'); s.energy = 4.5; o = bpy.data.objects.new('sol', s); o.rotation_euler = (rad(38), rad(18), rad(-30)); sc.collection.objects.link(o)
    def mat(n, c):
        m = bpy.data.materials.new(n); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = .9; return m
    bpy.ops.mesh.primitive_plane_add(size=40); bpy.context.object.data.materials.append(mat('piso', (.05, .085, .14)))
    # alvo do tamanho da capsula do Grunt (raio .16, altura 1.075), centro a 1,7 m
    bpy.ops.mesh.primitive_cylinder_add(radius=.16, depth=1.075, location=(0, -1.7, .5375)); al = bpy.context.object; al.name = 'alvo'; al.data.materials.append(mat('alvo', (.75, .35, .12)))
    bpy.data.objects['Ico_Aberta'].hide_render = True
    c = bpy.data.cameras.new('cam'); co = bpy.data.objects.new('cam', c); sc.collection.objects.link(co); sc.camera = co; return co
def mira(co, de, para): co.location = de; co.rotation_euler = (V(para)-V(de)).to_track_quat('-Z', 'Y').to_euler()
def cam_lado(co): co.data.sensor_fit = 'VERTICAL'; co.data.angle = rad(24); mira(co, (-5.6, -1.6, 1.5), (0, -.62, .92))
def cam_perto34(co): co.data.sensor_fit = 'VERTICAL'; co.data.angle = rad(24); mira(co, (-4.2, -4.6, 2.6), (0, -.5, .9))
# camera do jogo: 16 m acima e 16 m atras, fov vertical 40, recorte 1:1 de uma tela 1080p. giro = para onde Dante olha na tela
def cam_jogo(co, giro_, recorte=260):
    a = rad(giro_); f = 1080/recorte; co.data.sensor_fit = 'VERTICAL'; co.data.angle = 2*math.atan(math.tan(rad(20))/f)
    d = V((math.sin(a)*16, math.cos(a)*16, 16)); mira(co, d+V((0, -.5, 0)), (0, -.5, .75))
def tira(caminho, w, h):
    r = bpy.context.scene.render; r.resolution_x, r.resolution_y, r.resolution_percentage = w, h, 100; r.filepath = caminho; r.image_settings.file_format = 'PNG'; bpy.ops.render.render(write_still=True)
