# Finish a T-posed character FBX: add any missing finger chains (unweighted, so the mesh does not change)
# and bring the body inside the 1.65 to 1.95 m range with its soles near the ground.
# Usage: blender -b --python tools/fit_character_fbx.py -- <in.fbx> <out.fbx> [target height]
import bpy, sys
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
target = float(args[2]) if len(args) > 2 else 0.0
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
mesh = max(meshes, key=lambda o: len(o.data.vertices))

bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones
added = []
for side in ('Left', 'Right'):
    hand = eb.get(f'mixamorig:{side}Hand')
    mid = [eb.get(f'mixamorig:{side}HandMiddle{i}') for i in (1, 2, 3)]
    if hand is None or any(b is None for b in mid):
        continue
    base = mid[0].head.copy()
    along = (mid[2].tail - base)
    length = along.length
    fwd = along.normalized()
    # T-pose palms face down and thumbs point forward (-Y)
    front = Vector((0, -1, 0))
    down = Vector((0, 0, -1))
    layout = {
        'Index': (0.28, 0.92), 'Ring': (-0.26, 0.94), 'Pinky': (-0.50, 0.78),
    }
    for finger, (off, k) in layout.items():
        if eb.get(f'mixamorig:{side}Hand{finger}1'):
            continue
        start = base + front * (off * length) - fwd * (0.05 * length if finger == 'Pinky' else 0.0)
        parent = hand
        at = start
        for i, seg in enumerate((0.45, 0.30, 0.25)):
            b = eb.new(f'mixamorig:{side}Hand{finger}{i + 1}')
            b.head = at
            at = at + fwd * (seg * k * length)
            b.tail = at
            b.parent = parent
            b.roll = mid[i].roll
            b.use_deform = True
            parent = b
            added.append(b.name)
    if not eb.get(f'mixamorig:{side}HandThumb1'):
        at = hand.head + fwd * (0.25 * (base - hand.head).length) + front * (0.35 * length) + down * (0.1 * length)
        dirn = (fwd + front * 0.8 + down * 0.3).normalized()
        parent = hand
        for i, seg in enumerate((0.35, 0.30, 0.25)):
            b = eb.new(f'mixamorig:{side}HandThumb{i + 1}')
            b.head = at
            at = at + dirn * (seg * length)
            b.tail = at
            b.parent = parent
            b.use_deform = True
            parent = b
            added.append(b.name)

zs = [(mesh.matrix_world @ v.co).z for v in mesh.data.vertices]
lo, hi = min(zs), max(zs)
h = hi - lo
if target <= 0 and h > 1.93:
    target = 1.92
if target <= 0 and h < 1.67:
    target = 1.70
s = target / h if target > 0 else 1.0
lift = 0.0
if abs(lo * s) > 0.05:
    lift = -lo * s
M = Matrix.Translation((0, 0, lift)) @ Matrix.Scale(s, 4)
if s != 1.0 or lift != 0.0:
    # read every joint first: moving a parent's tail also moves a connected child's head
    joints = [(b, M @ b.head, M @ b.tail) for b in eb]
    for b, head, tail in joints:
        b.head = head
        b.tail = tail
bpy.ops.object.mode_set(mode='OBJECT')
if s != 1.0 or lift != 0.0:
    for m in meshes:
        m.data.transform(M)
        m.data.update()
for m in meshes:
    for n in added:
        if m.vertex_groups.get(n) is None:
            m.vertex_groups.new(name=n)
zs = [(mesh.matrix_world @ v.co).z for v in mesh.data.vertices]
print('fit', 'bones', len(arm.data.bones), 'added', len(added), 'height', round(max(zs) - min(zs), 3), 'feet', round(min(zs), 3))
bpy.ops.export_scene.fbx(filepath=dst, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, path_mode='STRIP',
    embed_textures=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    use_armature_deform_only=False)
print('wrote', dst)
