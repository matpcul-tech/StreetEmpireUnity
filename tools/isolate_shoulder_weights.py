# Hold the upper back and the medial chest on the spine and the shoulder.
# Older Mixamo bodies kept A-pose arm weights after the T-pose raise. Later
# T-pose bodies can carry the same leak. When a walk, a fight stance, or a
# punch moves the arm, those upper-back vertices follow the arm and the
# shoulder collapses. mech-m-1 stays clean because that skin is already on
# the spine and the shoulder. This script moves the leaked arm weight off
# the torso and leaves the sleeve and the outer deltoid on the arm.
# Hang correctives that pull the upper back rearward are cleared to identity.
# Vertex positions, UVs, bones, and the bind pose stay as they are.
#
# Usage:
#   blender -b -P tools/isolate_shoulder_weights.py -- <repo_root> [fbx]
import bpy
import os
import sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1 :]
repo_root = argv[0]
only = argv[1] if len(argv) > 1 else None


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
        use_armature_deform_only=False,
    )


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
        group.add([vert.index], weight / total, "REPLACE")


def isolate_torso(arm, mesh):
    if arm.data.bones.get("mixamorig:Spine2") is None:
        return 0
    mw = mesh.matrix_world
    chest = arm.matrix_world @ arm.data.bones["mixamorig:Spine2"].head_local
    neck = arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local
    hips = arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local
    up = (neck - hips).normalized()
    forward = Vector((0.0, -1.0, 0.0))
    sides = []
    for side in ("Left", "Right"):
        arm_bone = arm.data.bones.get(f"mixamorig:{side}Arm")
        elbow_bone = arm.data.bones.get(f"mixamorig:{side}ForeArm")
        if arm_bone is None or elbow_bone is None:
            return 0
        shoulder = arm.matrix_world @ arm_bone.head_local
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
        arm_w = sum(
            weight
            for name, weight in old.items()
            if side in name and ("Arm" in name or "ForeArm" in name or "Hand" in name)
        )
        if arm_w < 0.03:
            continue
        axis = elbow - shoulder
        axis_n = axis.normalized() if axis.length > 1e-6 else outward
        along = (point - shoulder).dot(axis_n)
        radial = ((point - shoulder) - axis_n * along).length
        behind = (point - chest).dot(forward) < 0.005
        # Front sleeve stays on the arm. A rear wrap beside and just outside the joint is still the upper back.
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
            # Upper back: almost no arm weight. The rear shoulder wrap keeps a small share.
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
            if side in name and ("Arm" in name or "ForeArm" in name or "Hand" in name):
                stay = weight * keep
                moved += weight - stay
                if stay > 1e-5:
                    new[name] = stay
            else:
                new[name] = new.get(name, 0.0) + weight
        if moved <= 1e-5:
            continue
        dest = f"mixamorig:{side}Shoulder" if lat > joint_lat * 0.86 else "mixamorig:Spine2"
        if arm.data.bones.get(dest) is None:
            dest = "mixamorig:Spine2"
        new[dest] = new.get(dest, 0.0) + moved
        set_weights(mesh, vert, new)
        changed += 1
    return changed


def identity_hang_shapes(mesh):
    keys = mesh.data.shape_keys
    if keys is None:
        return 0
    basis = keys.key_blocks[0]
    cleared = 0
    for key in keys.key_blocks:
        if not key.name.startswith("ShoulderHang"):
            continue
        for i in range(len(mesh.data.vertices)):
            if (key.data[i].co - basis.data[i].co).length > 1e-6:
                key.data[i].co = basis.data[i].co
                cleared += 1
    return cleared


def process(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm is None or not meshes:
        raise SystemExit("no armature or mesh in " + path)
    mesh = max(meshes, key=lambda o: len(o.data.vertices))
    before_v = len(mesh.data.vertices)
    before_b = len(arm.data.bones)
    held = 0
    for body in meshes:
        held += isolate_torso(arm, body)
    cleared = identity_hang_shapes(mesh)
    if len(mesh.data.vertices) != before_v or len(arm.data.bones) != before_b:
        raise SystemExit(path + ": isolate changed vertex or bone count")
    export_fbx(path)
    print(f"{os.path.basename(path)}: held {held}, hang verts cleared {cleared}, wrote {path}")


root = os.path.join(repo_root, "Assets/Art/Models/Characters")
count = 0
if only:
    process(only)
    count = 1
else:
    for dirpath, _, files in os.walk(root):
        for name in sorted(files):
            if name.endswith(".fbx"):
                process(os.path.join(dirpath, name))
                count += 1
print("isolated", count, "bodies")
