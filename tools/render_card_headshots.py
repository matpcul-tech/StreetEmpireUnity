# Offline headshots for the SHIFTS cards: each card body is posed with the game's idle clip (arms relaxed at the sides),
# lit the same way, and framed from above the hair to the upper chest, then laid on its role color card.
import bpy, sys, os, math
from mathutils import Vector, Matrix
ROOT = str(__import__('pathlib').Path(__file__).resolve().parents[1])
OUT = sys.argv[sys.argv.index('--') + 1]
SLUGS = sys.argv[sys.argv.index('--') + 2].split(',')
FRAME = 30
RENDER = 2048
FINAL = 1024
os.makedirs(OUT, exist_ok=True)
TOP = {
    'blue-rp-f-1': (40, 72, 123), 'blue-rp-m-1': (40, 72, 123),
    'bus-f-1': (186, 141, 30), 'bus-m-1': (186, 141, 30),
    'cab-f-1': (192, 123, 40), 'cab-m-1': (192, 123, 40),
    'cop-rp-f-1': (76, 109, 181), 'cop-rp-m-1': (76, 109, 181),
    'det-f-1': (76, 109, 181), 'det-m-1': (76, 109, 181),
    'elder-f-1': (108, 72, 83),
    'ems-f-1': (26, 141, 123), 'ems-m-1': (26, 141, 123),
    'gold-rp-f-1': (186, 141, 30), 'gold-rp-m-1': (186, 141, 30),
    'mech-m-1': (72, 123, 57),
    'office-f-1': (91, 99, 116),
    'orange-rp-f-1': (200, 97, 26), 'orange-rp-m-1': (200, 97, 26),
    'reds-f-2': (160, 40, 40), 'reds-m-3': (160, 40, 40),
    'swat-f-1': (62, 90, 129), 'swat-m-1': (62, 90, 129), 'swat-m-2': (61, 91, 129),
    'vendor-m-1': (116, 83, 46),
}

def pairs():
    p = [('spine_01','mixamorig:Spine'),('spine_02','mixamorig:Spine1'),('spine_03','mixamorig:Spine2'),('neck_01','mixamorig:Neck'),('Head','mixamorig:Head'),
         ('clavicle_l','mixamorig:LeftShoulder'),('upperarm_l','mixamorig:LeftArm'),('lowerarm_l','mixamorig:LeftForeArm'),('hand_l','mixamorig:LeftHand'),
         ('clavicle_r','mixamorig:RightShoulder'),('upperarm_r','mixamorig:RightArm'),('lowerarm_r','mixamorig:RightForeArm'),('hand_r','mixamorig:RightHand')]
    for s, S in (('l','Left'),('r','Right')):
        for f, F in (('index','HandIndex'),('middle','HandMiddle'),('ring','HandRing'),('pinky','HandPinky')):
            for i in ('01','02','03'):
                p.append((f'{f}_{i}_{s}', f'mixamorig:{S}{F}{int(i)}'))
        for i in ('01','02','03'):
            p.append((f'thumb_{i}_{s}', f'mixamorig:{S}HandThumb{int(i)}'))
    return p

def src_deltas():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=ROOT + '/Assets/Art/Animations/ual-clips.fbx')
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    act = next(a for a in bpy.data.actions if a.name.endswith('|Idle_Loop_Armature'))
    arm.animation_data_create(); arm.animation_data.action = act
    if hasattr(arm.animation_data, 'action_slot') and len(act.slots): arm.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_set(FRAME); bpy.context.view_layer.update()
    out = {}
    for sb in arm.pose.bones:
        rest = (arm.matrix_world @ sb.bone.matrix_local).to_quaternion()
        posed = (arm.matrix_world @ sb.matrix).to_quaternion()
        out[sb.name] = posed @ rest.inverted()
    return out

D = src_deltas()

def apply(arm):
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    want = {t: s for s, t in pairs()}
    for pb in sorted(arm.pose.bones, key=lambda b: len(b.parent_recursive)):
        s = want.get(pb.name)
        if s is None or s not in D: continue
        rest_w = arm.matrix_world @ pb.bone.matrix_local
        target_w = D[s].to_matrix().to_4x4() @ rest_w
        bpy.context.view_layer.update()
        head = pb.head.copy()
        m = arm.matrix_world.inverted() @ target_w
        pb.matrix = Matrix.Translation(head) @ m.to_quaternion().to_matrix().to_4x4()
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode='OBJECT')

def find(slug):
    for d in ('Crews','Cops','Drivers','Peds','Player','Named','Unc'):
        p = f'{ROOT}/Assets/Art/Models/Characters/{d}/{slug}.fbx'
        if os.path.exists(p): return p
    raise Exception('missing ' + slug)

def look_at(obj, target):
    d = Vector(target) - obj.location; obj.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

def render(slug):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    p = find(slug)
    bpy.ops.import_scene.fbx(filepath=p)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    apply(arm)
    folder = os.path.dirname(p)
    img = bpy.data.images.load(os.path.join(folder, slug + '_basecolor.jpg')); img.colorspace_settings.name = 'sRGB'
    npath = os.path.join(folder, slug + '_normal.jpg')
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in meshes:
        mat = bpy.data.materials.new('m'); mat.use_nodes = True; nt = mat.node_tree
        b = nt.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = 0.82
        b.inputs['Specular IOR Level'].default_value = 0.18
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = img
        nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
        if os.path.exists(npath):
            ni = bpy.data.images.load(npath); ni.colorspace_settings.name = 'Non-Color'
            tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = ni
            nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = 0.6
            nt.links.new(tn.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs[0], b.inputs['Normal'])
        o.data.materials.clear(); o.data.materials.append(mat)
        for poly in o.data.polygons: poly.use_smooth = True
    # posed bounds
    dg = bpy.context.evaluated_depsgraph_get()
    verts = []
    for o in meshes:
        ev = o.evaluated_get(dg); me = ev.to_mesh()
        verts += [ev.matrix_world @ v.co for v in me.vertices]
    top = max(v.z for v in verts)
    P = lambda n: arm.matrix_world @ arm.pose.bones[n].head
    head = P('mixamorig:Head'); neck = P('mixamorig:Neck')
    la = P('mixamorig:LeftArm'); ra = P('mixamorig:RightArm')
    sh_z = (la.z + ra.z) * 0.5
    cx = head.x
    # head and upper chest: a little air above the hair, down to just under the shoulder line
    frame_top = top + 0.075
    frame_bot = sh_z - 0.20
    span = frame_top - frame_bot
    cz = (frame_top + frame_bot) * 0.5
    cy = head.y
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE_NEXT'
    sc.eevee.taa_render_samples = 64
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'
    # Keep light skin and white clothing from washing out under the portrait lights.
    sc.view_settings.exposure = -0.8
    w = bpy.data.worlds.new('w'); w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.45, 0.45, 0.47, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = 0.55
    sc.world = w
    aim = Vector((cx, cy, cz))
    for name, off, e, col, size in (
        ('key', (0.9, -1.8, 0.9), 160, (1.0, 0.96, 0.9), 2.2),
        ('fill', (-1.3, -1.6, 0.2), 70, (0.88, 0.92, 1.0), 2.6),
        ('rim', (-0.6, 1.6, 0.9), 120, (1.0, 0.97, 0.92), 1.6),
        ('rim2', (1.0, 1.5, 0.6), 80, (0.95, 0.97, 1.0), 1.6)):
        ld = bpy.data.lights.new(name, 'AREA'); ld.energy = e; ld.color = col; ld.size = size
        ob = bpy.data.objects.new(name, ld); sc.collection.objects.link(ob)
        ob.location = aim + Vector(off); look_at(ob, aim)
    c = bpy.data.cameras.new('c'); c.type = 'ORTHO'; c.ortho_scale = span
    co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
    co.location = aim + Vector((0, -5, 0)); look_at(co, aim)
    sc.render.resolution_x = RENDER; sc.render.resolution_y = RENDER
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
    sc.render.filepath = os.path.join(OUT, slug + '__clear.png')
    bpy.ops.render.render(write_still=True)
    lh = arm.matrix_world @ arm.pose.bones['mixamorig:LeftHand'].head
    rh = arm.matrix_world @ arm.pose.bones['mixamorig:RightHand'].head
    print('SHOT', slug, 'top', round(top, 3), 'span', round(span, 3), 'shoulder_w', round(abs(la.x - ra.x), 3),
          'Lhand', tuple(round(v, 2) for v in lh), 'Rhand', tuple(round(v, 2) for v in rh))

for s in SLUGS:
    render(s)
