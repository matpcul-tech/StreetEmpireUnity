# Put an A-posed Mixamo rig into a T-pose and make that the rest pose, so Unity Humanoid retargets cleanly.
# Arms level; legs straight down under the hip joints with the feet forward (the Meshy ped and cop rigs were
# bound mid stride, knees bent about 100 deg, which Humanoid took as straight and every clip came out as a
# lunge or a squat); spine with the neck straight above the hips, the head keeping its own look.
# The mesh is baked with dual quaternion skinning. Linear blend skinning collapses the armpit and
# deltoid when the A-pose arms are raised, and that torn T-pose is what later hang and swing poses
# inherit: shoulders sit back, the chest juts, and the arm attachment pinches.
# Dual quaternion skinning alone is not enough. The A-pose weights still leave chest and upper-back
# vertices on the arm bones, so a later walk or punch drags that skin with the arm. Before the raise,
# and again on the T-pose bind, those torso weights move onto the spine and the shoulder. The sleeve
# and the outer deltoid stay on the arm.
import bpy, sys
from mathutils import Matrix, Vector
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')

def weight_map(mesh, vert):
    return {mesh.vertex_groups[g.group].name: g.weight for g in vert.groups}

def set_weights(mesh, vert, weights):
    for g in list(vert.groups):
        mesh.vertex_groups[g.group].remove([vert.index])
    items = sorted(((n, w) for n, w in weights.items() if w > 1e-5), key=lambda item: -item[1])[:4]
    total = sum(w for _, w in items)
    if total <= 1e-8:
        return
    for name, weight in items:
        group = mesh.vertex_groups.get(name) or mesh.vertex_groups.new(name=name)
        group.add([vert.index], weight / total, 'REPLACE')

def isolate_torso(arm, mesh):
    mw = mesh.matrix_world
    chest_bone = arm.data.bones.get('mixamorig:Spine2')
    neck_bone = arm.data.bones.get('mixamorig:Neck')
    hips_bone = arm.data.bones.get('mixamorig:Hips')
    if chest_bone is None or neck_bone is None or hips_bone is None:
        return 0
    chest = arm.matrix_world @ chest_bone.head_local
    neck = arm.matrix_world @ neck_bone.head_local
    hips = arm.matrix_world @ hips_bone.head_local
    up = (neck - hips).normalized()
    forward = Vector((0.0, -1.0, 0.0))
    sides = []
    for side in ('Left', 'Right'):
        bone = arm.data.bones.get(f'mixamorig:{side}Arm')
        elbow_bone = arm.data.bones.get(f'mixamorig:{side}ForeArm')
        if bone is None or elbow_bone is None:
            return 0
        shoulder = arm.matrix_world @ bone.head_local
        elbow = arm.matrix_world @ elbow_bone.head_local
        outward = shoulder - chest
        outward = outward - outward.project(up)
        if outward.length < 1e-5:
            return 0
        outward.normalize()
        sides.append((side, shoulder, elbow, outward, (shoulder - chest).dot(outward)))
    changed = 0
    for vert in mesh.data.vertices:
        point = mw @ vert.co
        old = weight_map(mesh, vert)
        if not old:
            continue
        side, shoulder, elbow, outward, joint_lat = max(sides, key=lambda item: (point - chest).dot(item[3]))
        lat = (point - chest).dot(outward)
        arm_w = sum(weight for name, weight in old.items() if side in name and ('Arm' in name or 'ForeArm' in name or 'Hand' in name))
        if arm_w < 0.03:
            continue
        axis = elbow - shoulder
        axis_n = axis.normalized() if axis.length > 1e-6 else outward
        along = (point - shoulder).dot(axis_n)
        radial = ((point - shoulder) - axis_n * along).length
        behind = (point - chest).dot(forward) < 0.005
        if not behind and lat > joint_lat * 1.06:
            continue
        if behind and lat > joint_lat * 1.70:
            continue
        if not behind and along > 0.01 and radial < 0.10 and lat > joint_lat * 0.90:
            continue
        if not behind:
            if lat > joint_lat * 0.92:
                continue
            keep = 0.0 if lat < joint_lat * 0.70 else max(0.0, min(1.0, (lat - joint_lat * 0.70) / (joint_lat * 0.28)))
        else:
            if lat < joint_lat * 0.78:
                keep = 0.0
            else:
                t = max(0.0, min(1.0, (lat - joint_lat * 0.78) / (joint_lat * 0.28)))
                keep = 0.28 * t
        if keep > 0.98:
            continue
        new = {}
        moved = 0.0
        for name, weight in old.items():
            if side in name and ('Arm' in name or 'ForeArm' in name or 'Hand' in name):
                stay = weight * keep
                moved += weight - stay
                if stay > 1e-5:
                    new[name] = stay
            else:
                new[name] = new.get(name, 0.0) + weight
        if moved <= 1e-5:
            continue
        dest = f'mixamorig:{side}Shoulder' if lat > joint_lat * 0.86 else 'mixamorig:Spine2'
        if arm.data.bones.get(dest) is None:
            dest = 'mixamorig:Spine2'
        new[dest] = new.get(dest, 0.0) + moved
        set_weights(mesh, vert, new)
        changed += 1
    return changed

held = 0
for o in bpy.data.objects:
    if o.type == 'MESH':
        held += isolate_torso(arm, o)
print('held', held, 'torso vertices on the spine')
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
def align(name, target):
    pb = arm.pose.bones.get(name)
    if not pb: print('missing', name); return
    bpy.context.view_layer.update()
    head = pb.head.copy(); cur = (pb.tail - pb.head).normalized()
    q = cur.rotation_difference(Vector(target).normalized())
    R = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head)
    pb.matrix = R @ pb.matrix
    bpy.context.view_layer.update()
for side, sx in (('Left', 1), ('Right', -1)):
    for b in ('Arm', 'ForeArm', 'Hand'):
        align(f'mixamorig:{side}{b}', (sx, 0, 0))
def head_of(name):
    return arm.pose.bones[name].head.copy()
def aim(name, child, target):
    # turn bone `name` about its head so the direction to bone `child`'s head is `target`
    pb = arm.pose.bones.get(name)
    if not pb or child not in arm.pose.bones: print('missing', name, child); return
    bpy.context.view_layer.update()
    h = pb.head.copy(); cur = (head_of(child) - h).normalized()
    q = cur.rotation_difference(Vector(target).normalized())
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()
down, fwd = Vector((0, 0, -1)), Vector((0, -1, 0))   # the imported rigs face -Y in Blender
for side in ('Left', 'Right'):
    up, leg, foot, toe = (f'mixamorig:{side}{b}' for b in ('UpLeg', 'Leg', 'Foot', 'ToeBase'))
    aim(up, leg, down)
    aim(leg, foot, down)
    aim(foot, toe, fwd * 0.67 + down * 0.74)   # a standing Mixamo foot, about 48 deg below level
head = arm.pose.bones.get('mixamorig:Head')
if head:
    look = head.matrix.to_3x3().copy()
    aim('mixamorig:Spine', 'mixamorig:Neck', (0, 0, 1))
    head.matrix = Matrix.Translation(head.matrix.translation) @ look.to_4x4()
    bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    mods = [m for m in o.modifiers if m.type == 'ARMATURE']
    for m in mods:
        m.use_deform_preserve_volume = True
        bpy.context.view_layer.objects.active = o
        keep = o.modifiers.new('ArmatureKeep', 'ARMATURE'); keep.object = m.object
        keep.use_deform_preserve_volume = True
        bpy.ops.object.modifier_apply(modifier=m.name)
        keep.name = 'Armature'
        keep.use_deform_preserve_volume = False
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')
held_bind = 0
for o in bpy.data.objects:
    if o.type == 'MESH':
        held_bind += isolate_torso(arm, o)
print('held', held_bind, 'torso vertices on the T-pose bind')
bpy.ops.export_scene.fbx(filepath=dst, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, path_mode='COPY',
    embed_textures=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', use_armature_deform_only=True)
print('wrote', dst)
