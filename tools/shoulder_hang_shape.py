# Hang correctives for the 28 older Mixamo characters.
# Those bodies were raised from an A-pose into a T-pose with linear blend skinning.
# The bind mesh lost deltoid and armpit volume, and every later hang or swing pose
# inherits that collapse: the shoulder shears back, the chest juts, and the arm
# attachment pinches. Dual quaternion skinning restores the T-pose bind. This script
# adds two pose correctives, ShoulderHangL and ShoulderHangR, that put the authored
# hang shape back when that arm drops. Runtime drives each side from the upper arm.
#
# Run restore_shoulder_volume.py first, then:
#   blender -b -P tools/shoulder_hang_shape.py -- <source_root> <repo_root> [slug]
import bpy
import os
import sys
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

argv = sys.argv[sys.argv.index("--") + 1 :]
source_root, repo_root = argv[0], argv[1]
only = argv[2] if len(argv) > 2 else None

BODIES = {
    "player": ("v3", "Player"),
    "unc": ("v3", "Unc"),
    "cop-m-1": ("v3", "Cops"),
    "cop-m-2": ("v3", "Cops"),
    "ped-m-1": ("v3", "Peds"),
    "ped-m-2": ("v3", "Peds"),
    "ped-f-1": ("v3", "Peds"),
    "ped-f-2": ("v3", "Peds"),
    "player-f-1": ("v4", "Player"),
    "player-f-4": ("v4", "Player"),
    "player-m-2": ("v4", "Player"),
    "player-m-3": ("v4", "Player"),
    "blues-f-2": ("v4", "Crews"),
    "blues-m-3": ("v4", "Crews"),
    "golds-f-2": ("v4", "Crews"),
    "golds-m-3": ("v4", "Crews"),
    "reds-f-2": ("v4", "Crews"),
    "reds-m-3": ("v4", "Crews"),
    "boss-bluehand": ("wavea", "Named"),
    "boss-goldline": ("wavea", "Named"),
    "boss-redkings": ("wavea", "Named"),
    "contact-fence": ("wavea", "Named"),
    "ped-f-3": ("wavea", "Peds"),
    "ped-f-4": ("wavea", "Peds"),
    "ped-f-5": ("wavea", "Peds"),
    "ped-m-3": ("wavea", "Peds"),
    "ped-m-4": ("wavea", "Peds"),
    "ped-m-5": ("wavea", "Peds"),
}

MAP = {
    "pelvis": "mixamorig:Hips",
    "spine_01": "mixamorig:Spine",
    "spine_02": "mixamorig:Spine1",
    "spine_03": "mixamorig:Spine2",
    "neck_01": "mixamorig:Neck",
    "Head": "mixamorig:Head",
    "clavicle_l": "mixamorig:LeftShoulder",
    "upperarm_l": "mixamorig:LeftArm",
    "lowerarm_l": "mixamorig:LeftForeArm",
    "hand_l": "mixamorig:LeftHand",
    "clavicle_r": "mixamorig:RightShoulder",
    "upperarm_r": "mixamorig:RightArm",
    "lowerarm_r": "mixamorig:RightForeArm",
    "hand_r": "mixamorig:RightHand",
    "thigh_l": "mixamorig:LeftUpLeg",
    "calf_l": "mixamorig:LeftLeg",
    "foot_l": "mixamorig:LeftFoot",
    "thigh_r": "mixamorig:RightUpLeg",
    "calf_r": "mixamorig:RightLeg",
    "foot_r": "mixamorig:RightFoot",
}
# Parent to child. Matching these directions puts the source torso and arms in the
# same idle as the shipped rig. Aiming the arms alone left some bodies, ped-f-1 in
# particular, with the source chest still in its authored lean, and the corrective
# then pulled the arm in.
CHAIN = (
    ("mixamorig:Hips", "mixamorig:Spine"),
    ("mixamorig:Spine", "mixamorig:Spine1"),
    ("mixamorig:Spine1", "mixamorig:Spine2"),
    ("mixamorig:Spine2", "mixamorig:Neck"),
    ("mixamorig:Neck", "mixamorig:Head"),
    ("mixamorig:LeftShoulder", "mixamorig:LeftArm"),
    ("mixamorig:LeftArm", "mixamorig:LeftForeArm"),
    ("mixamorig:LeftForeArm", "mixamorig:LeftHand"),
    ("mixamorig:RightShoulder", "mixamorig:RightArm"),
    ("mixamorig:RightArm", "mixamorig:RightForeArm"),
    ("mixamorig:RightForeArm", "mixamorig:RightHand"),
    ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg"),
    ("mixamorig:LeftLeg", "mixamorig:LeftFoot"),
    ("mixamorig:RightUpLeg", "mixamorig:RightLeg"),
    ("mixamorig:RightLeg", "mixamorig:RightFoot"),
)
LEFT_CHAIN = {
    "mixamorig:LeftShoulder",
    "mixamorig:LeftArm",
    "mixamorig:LeftForeArm",
    "mixamorig:LeftHand",
}
RIGHT_CHAIN = {
    "mixamorig:RightShoulder",
    "mixamorig:RightArm",
    "mixamorig:RightForeArm",
    "mixamorig:RightHand",
}
SHOULDER = LEFT_CHAIN | RIGHT_CHAIN | {"mixamorig:Spine2", "mixamorig:Spine1"}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_fbx(path):
    bpy.ops.export_scene.fbx(
        filepath=path,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        path_mode="STRIP",
        embed_textures=False,
        bake_anim=False,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_armature_deform_only=True,
    )


def clear_pose(arm):
    if arm.animation_data:
        arm.animation_data.action = None
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.transforms_clear()
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()


def world_rot(arm, pb):
    return (arm.matrix_world @ pb.matrix).to_quaternion()


def bone_dir(arm, name):
    pb = arm.pose.bones[name]
    return ((arm.matrix_world @ pb.tail) - (arm.matrix_world @ pb.head)).normalized()


def pose_clip(arm, clip, frame, clips_fbx):
    clear_pose(arm)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=clips_fbx, automatic_bone_orientation=False)
    src = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
    clear_pose(src)
    act = next(a for a in bpy.data.actions if clip in a.name)
    src.animation_data_create()
    src.animation_data.action = act
    src_rest = {b.name: (src.matrix_world @ b.bone.matrix_local).to_quaternion() for b in src.pose.bones}
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    src_pose = {b.name: world_rot(src, b) for b in src.pose.bones}
    inv = {v: k for k, v in MAP.items()}
    tgt_rest = {pb.name: (arm.matrix_world @ pb.bone.matrix_local).to_quaternion() for pb in arm.pose.bones}
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for tname in MAP.values():
        sname = inv.get(tname)
        pb = arm.pose.bones.get(tname)
        if not sname or pb is None or sname not in src_pose:
            continue
        delta = src_pose[sname] @ src_rest[sname].inverted()
        want = delta @ tgt_rest[tname]
        bpy.context.view_layer.update()
        mw = arm.matrix_world @ pb.matrix
        loc = mw.to_translation()
        new_mw = want.to_matrix().to_4x4()
        new_mw.translation = loc
        pb.matrix = arm.matrix_world.inverted() @ new_mw
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    for obj in list(bpy.data.objects):
        if obj != arm and obj.type == "ARMATURE":
            bpy.data.objects.remove(obj, do_unlink=True)
        elif obj.type == "MESH" and obj.parent != arm:
            bpy.data.objects.remove(obj, do_unlink=True)


def aim_bone(arm, name, target_dir):
    pb = arm.pose.bones.get(name)
    if pb is None:
        return
    bpy.context.view_layer.update()
    head = pb.head.copy()
    cur = (pb.tail - pb.head).normalized()
    local = (arm.matrix_world.inverted().to_3x3() @ Vector(target_dir)).normalized()
    q = cur.rotation_difference(local)
    pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ pb.matrix
    bpy.context.view_layer.update()


def eval_world(mesh):
    deps = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(deps)
    me = ev.to_mesh()
    mw = mesh.matrix_world
    pts = [mw @ v.co.copy() for v in me.vertices]
    ev.to_mesh_clear()
    return pts


def uvs(mesh):
    uv = mesh.data.uv_layers.active
    if uv is None:
        return None
    out = [None] * len(mesh.data.vertices)
    for loop in mesh.data.loops:
        if out[loop.vertex_index] is None:
            out[loop.vertex_index] = uv.data[loop.index].uv.copy()
    return out


def lbs_matrix(mesh, arm, vert):
    mesh_to_arm = arm.matrix_world.inverted() @ mesh.matrix_world
    arm_to_mesh = mesh_to_arm.inverted()
    acc = Matrix(((0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0)))
    wsum = 0.0
    for g in vert.groups:
        name = mesh.vertex_groups[g.group].name
        pb = arm.pose.bones.get(name)
        if pb is None or g.weight <= 0.0:
            continue
        deform = pb.matrix @ pb.bone.matrix_local.inverted()
        acc += g.weight * deform
        wsum += g.weight
    if wsum < 1e-8:
        return Matrix.Identity(4)
    if abs(wsum - 1.0) > 1e-5:
        acc = acc * (1.0 / wsum)
    acc[3][3] = 1.0
    return arm_to_mesh @ acc @ mesh_to_arm


def chain_weight(mesh, vert, names):
    w = 0.0
    for g in vert.groups:
        if mesh.vertex_groups[g.group].name in names:
            w += g.weight
    return w


def load_ship(path):
    reset()
    bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    # A previous export can leave the idle pose on the armature. Rest stays T-pose,
    # but the next bake must start from that rest.
    clear_pose(arm)
    return arm, mesh


def child_dir(arm, bone, child):
    head = arm.matrix_world @ arm.pose.bones[bone].head
    tip = arm.matrix_world @ arm.pose.bones[child].head
    return (tip - head).normalized()


def aim_child(arm, bone, child, direction):
    pb = arm.pose.bones.get(bone)
    kid = arm.pose.bones.get(child)
    if pb is None or kid is None:
        return
    bpy.context.view_layer.update()
    head = pb.head.copy()
    cur = (kid.head - head).normalized()
    local = (arm.matrix_world.inverted().to_3x3() @ Vector(direction)).normalized()
    q = cur.rotation_difference(local)
    pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ pb.matrix
    bpy.context.view_layer.update()


def source_idle(glb, want):
    reset()
    bpy.ops.import_scene.gltf(filepath=glb, bone_heuristic="TEMPERANCE")
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    clear_pose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for bone, child in CHAIN:
        if bone in want:
            aim_child(arm, bone, child, want[bone])
    bpy.ops.object.mode_set(mode="OBJECT")
    pts = eval_world(mesh)
    left = (arm.matrix_world @ arm.pose.bones["mixamorig:LeftArm"].head).copy()
    right = (arm.matrix_world @ arm.pose.bones["mixamorig:RightArm"].head).copy()
    return pts, uvs(mesh), (left + right) * 0.5


def match_targets(ship_mesh, src_pts, src_uv):
    ship_uv = uvs(ship_mesh)
    if len(ship_mesh.data.vertices) == len(src_pts) and ship_uv and src_uv:
        du = [(a - b).length for a, b in zip(ship_uv, src_uv) if a is not None and b is not None]
        if du and (sum(du) / len(du)) < 0.002:
            return list(range(len(src_pts))), "index"
    if not ship_uv or not src_uv:
        raise SystemExit("cannot match vertices without UVs")
    tree = KDTree(len(src_uv))
    for i, uv in enumerate(src_uv):
        if uv is None:
            continue
        tree.insert(Vector((uv.x, uv.y, 0.0)), i)
    tree.balance()
    index = []
    missed = 0
    for uv in ship_uv:
        if uv is None:
            missed += 1
            index.append(0)
            continue
        _co, idx, dist = tree.find(Vector((uv.x, uv.y, 0.0)))
        if dist > 0.02:
            missed += 1
        index.append(idx)
    if missed:
        raise SystemExit(f"{missed} vertices had no UV match")
    return index, "uv"


def build(slug, folder, group, clips_fbx):
    glb = os.path.join(source_root, folder, slug + ".glb")
    fbx = os.path.join(repo_root, "Assets/Art/Models/Characters", group, slug + ".fbx")
    if not os.path.isfile(glb):
        raise SystemExit("missing source " + glb)
    if not os.path.isfile(fbx):
        raise SystemExit("missing fbx " + fbx)

    arm, mesh = load_ship(fbx)
    if len([b for b in arm.data.bones if b.name.startswith("mixamorig:")]) != 52:
        raise SystemExit(f"{slug}: expected 52 mixamo bones")
    pose_clip(arm, "Idle_Loop", 10, clips_fbx)
    want = {bone: child_dir(arm, bone, child).copy() for bone, child in CHAIN if bone in arm.pose.bones and child in arm.pose.bones}
    ship_idle = eval_world(mesh)
    left = (arm.matrix_world @ arm.pose.bones["mixamorig:LeftArm"].head).copy()
    right = (arm.matrix_world @ arm.pose.bones["mixamorig:RightArm"].head).copy()
    ship_mid = (left + right) * 0.5

    src_pts, src_uv, src_mid = source_idle(glb, want)
    offset = ship_mid - src_mid
    aligned = [p + offset for p in src_pts]

    arm, mesh = load_ship(fbx)
    pose_clip(arm, "Idle_Loop", 10, clips_fbx)
    index, how = match_targets(mesh, aligned, src_uv)
    imw = mesh.matrix_world.inverted()
    basis = [v.co.copy() for v in mesh.data.vertices]
    left_co = []
    right_co = []
    moved = 0
    max_mm = 0.0
    for i, vert in enumerate(mesh.data.vertices):
        skin = lbs_matrix(mesh, arm, vert)
        try:
            inv = skin.inverted()
        except ValueError:
            left_co.append(vert.co.copy())
            right_co.append(vert.co.copy())
            continue
        target = inv @ (imw @ aligned[index[i]])
        w = chain_weight(mesh, vert, SHOULDER)
        if w < 0.15:
            left_co.append(vert.co.copy())
            right_co.append(vert.co.copy())
            continue
        blended = vert.co.lerp(target, min(1.0, (w - 0.15) / 0.55))
        delta = blended - vert.co
        dist = delta.length
        if dist > 0.045:
            blended = vert.co + delta * (0.045 / dist)
            dist = 0.045
        if dist > 0.0004:
            moved += 1
            max_mm = max(max_mm, dist * 1000.0)
        lw = chain_weight(mesh, vert, LEFT_CHAIN)
        rw = chain_weight(mesh, vert, RIGHT_CHAIN)
        total = lw + rw
        if total < 1e-5:
            # chest bridge: split so both hanging arms restore the full delta
            share_l = 0.5
        else:
            share_l = lw / total
        left_co.append(vert.co + (blended - vert.co) * share_l)
        right_co.append(vert.co + (blended - vert.co) * (1.0 - share_l))

    if mesh.data.shape_keys:
        mesh.shape_key_clear()
    mesh.shape_key_add(name="Basis")
    key_l = mesh.shape_key_add(name="ShoulderHangL")
    key_r = mesh.shape_key_add(name="ShoulderHangR")
    for i in range(len(basis)):
        key_l.data[i].co = left_co[i]
        key_r.data[i].co = right_co[i]
    key_l.value = 0.0
    key_r.value = 0.0
    mesh.data.update()
    clear_pose(arm)
    export_fbx(fbx)
    print(f"{slug}: {how} moved {moved} verts, max {max_mm:.1f}mm, wrote {fbx}")


clips = os.path.join(repo_root, "Assets/Art/Animations/ual-clips.fbx")
count = 0
for slug, (folder, group) in BODIES.items():
    if only and slug != only:
        continue
    build(slug, folder, group, clips)
    count += 1
print("shaped", count, "bodies")
