# Author the mechanic repair clip on the Mixamo rig, outside the game, then export an FBX
# the same way the other character clips are imported (Humanoid, in place, looping).
# Usage: blender -b --python tools/author_repair_clip.py -- <mech.fbx> <out.fbx> <preview-dir>
import bpy, math, os, sys
from mathutils import Matrix, Vector

src, dst, preview = sys.argv[sys.argv.index('--') + 1:][:3]
os.makedirs(preview, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mesh = next(o for o in bpy.data.objects if o.type == 'MESH')
MW = arm.matrix_world
P = arm.pose.bones
sc = bpy.context.scene
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
for pb in P:
    pb.rotation_mode = 'QUATERNION'

def upd():
    bpy.context.view_layer.update()

def wpos(name):
    return (MW @ P[name].head).copy()

def aim(name, child, world_dir):
    pb = P[name]
    upd()
    h = pb.head.copy()
    cur = P[child].head - h
    if cur.length < 1e-6:
        return
    cur.normalize()
    t = (MW.inverted().to_3x3() @ Vector(world_dir)).normalized()
    q = cur.rotation_difference(t)
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    upd()

def bone_len(a, b):
    return (wpos(a) - wpos(b)).length

# rest lengths, feet planted where the T-pose put them
for pb in P:
    pb.matrix_basis = Matrix.Identity(4)
upd()
UPPER = bone_len('mixamorig:RightArm', 'mixamorig:RightForeArm')
LOWER = bone_len('mixamorig:RightForeArm', 'mixamorig:RightHand')
THIGH = bone_len('mixamorig:RightUpLeg', 'mixamorig:RightLeg')
SHIN = bone_len('mixamorig:RightLeg', 'mixamorig:RightFoot')
FOOT_Z = {s: wpos(f'mixamorig:{s}Foot').z for s in ('Right', 'Left')}
FOOT_XY = {s: wpos(f'mixamorig:{s}Foot').xy.copy() for s in ('Right', 'Left')}
print('lens upper', round(UPPER, 3), 'lower', round(LOWER, 3), 'thigh', round(THIGH, 3), 'shin', round(SHIN, 3))

def two_bone(shoulder, elbow, hand, target, pole):
    s = wpos(shoulder)
    upper = UPPER if 'Arm' in shoulder else THIGH
    lower = LOWER if 'Arm' in shoulder else SHIN
    t = Vector(target)
    delta = t - s
    dist = delta.length
    reach = max(abs(upper - lower) + 0.02, min(dist, upper + lower - 0.02))
    if delta.length < 1e-6:
        return
    t = s + delta.normalized() * reach
    along = (t - s).normalized()
    cos_a = max(-1.0, min(1.0, (upper * upper + reach * reach - lower * lower) / (2 * upper * reach)))
    bend = upper * math.sqrt(max(0.0, 1.0 - cos_a * cos_a))
    pole_v = Vector(pole) - s
    pole_v = pole_v - along * pole_v.dot(along)
    if pole_v.length < 1e-4:
        pole_v = Vector((0, -1, 0))
    pole_v.normalize()
    elbow_at = s + along * (upper * cos_a) + pole_v * bend
    aim(shoulder, elbow, elbow_at - wpos(shoulder))
    aim(elbow, hand, t - wpos(elbow))

def world_to_bone(w):
    # Pose-bone matrix translation on this rig is (world x, world z, -world y).
    return Vector((w.x, w.z, -w.y))

def add_ik(bone, target, chain, pole):
    c = P[bone].constraints.new('IK')
    c.target = target
    c.chain_count = chain
    c.pole_target = pole
    c.pole_angle = 0.0
    return c

def empty(name, loc):
    o = bpy.data.objects.new(name, None)
    sc.collection.objects.link(o)
    o.empty_display_size = 0.05
    o.location = loc
    return o

# IK targets. The car is in front (-Y). Elbows bow out. Knees bow forward.
hand_r = empty('HandR', (-0.20, -0.40, 0.78))
pole_r = empty('PoleR', (-0.55, 0.15, 0.8))
hand_l = empty('HandL', (0.12, -0.36, 0.70))
pole_l = empty('PoleL', (0.55, 0.15, 0.8))
foot_r = empty('FootR', (FOOT_XY['Right'].x, FOOT_XY['Right'].y, FOOT_Z['Right'] + 0.10))
knee_r = empty('KneeR', (FOOT_XY['Right'].x - 0.05, FOOT_XY['Right'].y - 0.55, 0.4))
foot_l = empty('FootL', (FOOT_XY['Left'].x, FOOT_XY['Left'].y, FOOT_Z['Left'] + 0.10))
knee_l = empty('KneeL', (FOOT_XY['Left'].x + 0.05, FOOT_XY['Left'].y - 0.55, 0.4))
iks = [
    add_ik('mixamorig:RightHand', hand_r, 2, pole_r),
    add_ik('mixamorig:LeftHand', hand_l, 2, pole_l),
    add_ik('mixamorig:RightFoot', foot_r, 2, knee_r),
    add_ik('mixamorig:LeftFoot', foot_l, 2, knee_l),
]

def pose(phase):
    for pb in P:
        pb.matrix_basis = Matrix.Identity(4)
    upd()
    drop = 0.34
    hips = P['mixamorig:Hips']
    w = wpos('mixamorig:Hips')
    w.z -= drop
    m = hips.matrix.copy()
    m.translation = world_to_bone(w)
    # pitch the chest toward the car: positive X rotation tilts +Z toward -Y
    m = Matrix.Translation(m.translation) @ Matrix.Rotation(math.radians(28), 4, 'X') @ Matrix.Translation(Vector((0, 0, 0))) @ m.to_3x3().to_4x4()
    # keep the lowered translation; apply lean on top of the current rotation
    base = hips.matrix.copy()
    base.translation = world_to_bone(w)
    lean = Matrix.Rotation(math.radians(20), 4, 'X')
    hips.matrix = Matrix.Translation(base.translation) @ lean @ base.to_3x3().to_4x4()
    upd()
    for bone in ('mixamorig:Spine', 'mixamorig:Spine1', 'mixamorig:Head'):
        pb = P[bone]
        b = pb.matrix.copy()
        pb.matrix = Matrix.Translation(b.translation) @ lean @ b.to_3x3().to_4x4()
        upd()
    s = math.sin(phase * math.pi * 2.0)
    # both ends of the stroke stay in front of him, on the panel
    hand_r.location = (-0.28 - s * 0.10, -0.40 - s * 0.08, 0.66 + s * 0.16)
    hand_l.location = (0.10, -0.34, 0.68)
    upd()
    if phase < 0.01:
        ik = P['mixamorig:RightHand'].constraints[0]
        print('ik', ik.type, 'chain', ik.chain_count, 'target', ik.target.name if ik.target else None,
              'hand', tuple(round(v, 3) for v in wpos('mixamorig:RightHand')),
              'parent', P['mixamorig:RightHand'].parent.name if P['mixamorig:RightHand'].parent else None)
    return Vector(hand_r.location)

# action
if arm.animation_data is None:
    arm.animation_data_create()
act = bpy.data.actions.new('Repair_Loop')
arm.animation_data.action = act
sc.render.fps = 24
sc.frame_start = 1
sc.frame_end = 25
keyed = ['mixamorig:Hips', 'mixamorig:Spine', 'mixamorig:Spine1', 'mixamorig:Spine2', 'mixamorig:Neck', 'mixamorig:Head',
         'mixamorig:RightArm', 'mixamorig:RightForeArm', 'mixamorig:RightHand',
         'mixamorig:LeftArm', 'mixamorig:LeftForeArm', 'mixamorig:LeftHand',
         'mixamorig:RightUpLeg', 'mixamorig:RightLeg', 'mixamorig:RightFoot',
         'mixamorig:LeftUpLeg', 'mixamorig:LeftLeg', 'mixamorig:LeftFoot']
report = []
for frame in range(1, 26):
    phase = 0.0 if frame == 25 else (frame - 1) / 24.0
    sc.frame_set(frame)
    target = pose(phase)
    # IK is evaluated into the matrices. Mute it and write those matrices into the bone
    # basis so the exported clip is ordinary bone keys, not a constraint.
    visuals = {name: P[name].matrix.copy() for name in keyed}
    for ik in iks:
        ik.mute = True
    upd()
    for name in keyed:
        P[name].matrix = visuals[name]
        upd()
    for name in keyed:
        P[name].keyframe_insert('rotation_quaternion', frame=frame)
    P['mixamorig:Hips'].keyframe_insert('location', frame=frame)
    for ik in iks:
        ik.mute = False
    if frame in (1, 7, 13, 19):
        hand = wpos('mixamorig:RightHand')
        hip = wpos('mixamorig:Hips')
        foot = wpos('mixamorig:RightFoot')
        report.append(f'f{frame} hand {tuple(round(v,3) for v in hand)} hip {tuple(round(v,3) for v in hip)} footz {foot.z:.3f} target {tuple(round(v,3) for v in target)}')
print('POSES')
for line in report:
    print(line)

# preview: a steel wrench parented in the grip, not exported
def box(name, loc, scale, color):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = color
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    if bsdf:
        bsdf.inputs['Base Color'].default_value = color
        bsdf.inputs['Metallic'].default_value = 0.6
        bsdf.inputs['Roughness'].default_value = 0.35
    o.data.materials.append(mat)
    return o

cloth = bpy.data.materials.new('cloth')
cloth.use_nodes = True
bs = cloth.node_tree.nodes.get('Principled BSDF')
if bs:
    bs.inputs['Base Color'].default_value = (0.12, 0.16, 0.28, 1)
mesh.data.materials.clear()
mesh.data.materials.append(cloth)

handle = box('WrenchHandle', (0, 0, 0), (0.028, 0.028, 0.26), (0.72, 0.74, 0.78, 1))
head = box('WrenchHead', (0, 0, 0.16), (0.09, 0.022, 0.055), (0.78, 0.80, 0.84, 1))
head.parent = handle

bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
ground = bpy.context.active_object
gmat = bpy.data.materials.new('ground')
gmat.use_nodes = True
gbs = gmat.node_tree.nodes.get('Principled BSDF')
if gbs:
    gbs.inputs['Base Color'].default_value = (0.45, 0.45, 0.42, 1)
ground.data.materials.append(gmat)

sun_data = bpy.data.lights.new('Sun', 'SUN')
sun_data.energy = 4.5
sun = bpy.data.objects.new('Sun', sun_data)
sc.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), 0, math.radians(-40))

cam_data = bpy.data.cameras.new('Cam')
cam_data.lens = 38
cam = bpy.data.objects.new('Cam', cam_data)
sc.collection.objects.link(cam)
# his right side, a little behind, the same kind of view as the game camera
cam.location = (-1.7, 0.9, 1.25)
look = Vector((0.0, -0.25, 0.7)) - cam.location
cam.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
sc.camera = cam

def place_wrench():
    hand = wpos('mixamorig:RightHand')
    finger = wpos('mixamorig:RightHandMiddle1')
    along = finger - hand
    if along.length < 1e-4:
        along = Vector((0, -1, 0))
    along.normalize()
    # shaft along the fingers, head past the knuckles, so the tool is in the grip
    z = along
    x = z.cross(Vector((0, 0, 1)))
    if x.length < 1e-4:
        x = Vector((1, 0, 0))
    x.normalize()
    y = z.cross(x)
    m = Matrix.Identity(4)
    m.col[0] = (x.x, x.y, x.z, 0)
    m.col[1] = (y.x, y.y, y.z, 0)
    m.col[2] = (z.x, z.y, z.z, 0)
    m.translation = hand + along * 0.02
    handle.matrix_world = m

sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x = 720
sc.render.resolution_y = 480
sc.render.film_transparent = False
world = bpy.data.worlds.new('W')
sc.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get('Background')
if bg:
    bg.inputs['Color'].default_value = (0.55, 0.62, 0.7, 1)
    bg.inputs['Strength'].default_value = 0.6

if os.environ.get('SKIP_RENDER') == '1':
    print('skip render')
else:
  for frame, tag in ((1, 'out'), (7, 'mid'), (13, 'back'), (19, 'rise')):
    sc.frame_set(frame)
    upd()
    pose(0.0 if frame == 25 else (frame - 1) / 24.0)
    place_wrench()
    sc.render.filepath = os.path.join(preview, f'repair-{tag}.png')
    bpy.ops.render.render(write_still=True)
    print('shot', tag)

# export the rig and the mesh only. The wrench is a prop parented to the hand in the game.
bpy.data.objects.remove(head, do_unlink=True)
bpy.data.objects.remove(handle, do_unlink=True)
bpy.data.objects.remove(ground, do_unlink=True)
bpy.data.objects.remove(sun, do_unlink=True)
bpy.data.objects.remove(cam, do_unlink=True)
bpy.ops.export_scene.fbx(
    filepath=dst,
    object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_all_actions=False,
    bake_anim_use_nla_strips=False,
    bake_anim_simplify_factor=0.0,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z',
    axis_up='Y',
    use_armature_deform_only=True,
    path_mode='STRIP',
    embed_textures=False,
)
print('wrote', dst)
