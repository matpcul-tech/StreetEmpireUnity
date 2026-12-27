# Restore shoulder and armpit volume on the 28 older Mixamo characters.
# Those bodies were authored in an A-pose. Raising the arms into the Humanoid T-pose
# with the A-pose weights pulls chest, armpit, and upper-back vertices along with the
# arm. Dual quaternion skinning keeps more volume than linear blend skinning, but the
# weights still drag that torso skin when a walk, a fight stance, or a punch moves
# the arm. Bodies delivered already in a T-pose, such as mech-m-1, keep the upper
# back on the spine.
# This script holds the torso on the spine and the shoulder, rebakes the source GLB
# into the T-pose with dual quaternion skinning, then copies the corrected vertex
# positions and the cleaned weights onto the shipped FBX. Bones, bone rolls, UVs,
# and the 52-bone skeleton stay as they are. Run tools/isolate_shoulder_weights.py
# after this script so the shipped T-pose bind gets the same upper-back hold.
#
# Usage:
#   blender -b -P tools/restore_shoulder_volume.py -- <source_root> <repo_root> [slug]
import bpy
import os
import sys
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

argv = sys.argv[sys.argv.index("--") + 1 :]
source_root, repo_root = argv[0], argv[1]
only = argv[2] if len(argv) > 2 else None

# slug -> (source folder under source_root, character folder under Assets/Art/Models/Characters)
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
    """Keep arm weights on the sleeve and outer deltoid. Move torso and upper-back arm weight onto the spine and shoulder."""
    mw = mesh.matrix_world
    chest = arm.matrix_world @ arm.data.bones["mixamorig:Spine2"].head_local
    neck = arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local
    hips = arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local
    up = (neck - hips).normalized()
    forward = Vector((0.0, -1.0, 0.0))
    sides = []
    for side in ("Left", "Right"):
        shoulder = arm.matrix_world @ arm.data.bones[f"mixamorig:{side}Arm"].head_local
        elbow = arm.matrix_world @ arm.data.bones[f"mixamorig:{side}ForeArm"].head_local
        outward = shoulder - chest
        outward = outward - outward.project(up)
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


def pose_tpose(arm):
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")

    def align(name, target):
        pb = arm.pose.bones.get(name)
        if not pb:
            return
        bpy.context.view_layer.update()
        head = pb.head.copy()
        cur = (pb.tail - pb.head).normalized()
        q = cur.rotation_difference(Vector(target).normalized())
        pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ pb.matrix
        bpy.context.view_layer.update()

    for side, sx in (("Left", 1), ("Right", -1)):
        for bone in ("Arm", "ForeArm", "Hand"):
            align(f"mixamorig:{side}{bone}", (sx, 0, 0))

    def head_of(name):
        return arm.pose.bones[name].head.copy()

    def aim(name, child, target):
        pb = arm.pose.bones.get(name)
        if not pb or child not in arm.pose.bones:
            return
        bpy.context.view_layer.update()
        h = pb.head.copy()
        cur = (head_of(child) - h).normalized()
        q = cur.rotation_difference(Vector(target).normalized())
        pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
        bpy.context.view_layer.update()

    down, fwd = Vector((0, 0, -1)), Vector((0, -1, 0))
    for side in ("Left", "Right"):
        up, leg, foot, toe = (f"mixamorig:{side}{b}" for b in ("UpLeg", "Leg", "Foot", "ToeBase"))
        aim(up, leg, down)
        aim(leg, foot, down)
        aim(foot, toe, fwd * 0.67 + down * 0.74)
    head = arm.pose.bones.get("mixamorig:Head")
    if head:
        look = head.matrix.to_3x3().copy()
        aim("mixamorig:Spine", "mixamorig:Neck", (0, 0, 1))
        head.matrix = Matrix.Translation(head.matrix.translation) @ look.to_4x4()
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")


def bake_dqs():
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        for mod in [m for m in obj.modifiers if m.type == "ARMATURE"]:
            mod.use_deform_preserve_volume = True
            bpy.context.view_layer.objects.active = obj
            keep = obj.modifiers.new("ArmatureKeep", "ARMATURE")
            keep.object = mod.object
            keep.use_deform_preserve_volume = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            keep.name = "Armature"
            keep.use_deform_preserve_volume = False
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def load_fbx(path):
    reset()
    bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    return arm, mesh


def world_positions(mesh):
    mw = mesh.matrix_world
    return [mw @ v.co for v in mesh.data.vertices]


def bake_source(glb, dst):
    reset()
    bpy.ops.import_scene.gltf(filepath=glb, bone_heuristic="TEMPERANCE")
    raw = dst + ".a.fbx"
    export_fbx(raw)
    reset()
    bpy.ops.import_scene.fbx(filepath=raw, automatic_bone_orientation=False)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    held = isolate_torso(arm, mesh)
    pose_tpose(arm)
    bake_dqs()
    held += isolate_torso(arm, mesh)
    export_fbx(dst)
    try:
        os.remove(raw)
    except OSError:
        pass
    return held


def shipped_name(parents, dst_arm, name):
    if dst_arm.data.bones.get(name) is not None:
        return name
    walk = parents.get(name)
    while walk:
        if dst_arm.data.bones.get(walk) is not None:
            return walk
        walk = parents.get(walk)
    return "mixamorig:Spine2" if dst_arm.data.bones.get("mixamorig:Spine2") else None


def torso_arm_mean(arm, mesh):
    mw = mesh.matrix_world
    chest = arm.matrix_world @ arm.data.bones["mixamorig:Spine2"].head_local
    neck = arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local
    hips = arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local
    up = (neck - hips).normalized()
    total = 0.0
    count = 0
    for side in ("Left", "Right"):
        shoulder = arm.matrix_world @ arm.data.bones[f"mixamorig:{side}Arm"].head_local
        outward = shoulder - chest
        outward = outward - outward.project(up)
        if outward.length < 1e-5:
            continue
        outward.normalize()
        joint_lat = (shoulder - chest).dot(outward)
        for vert in mesh.data.vertices:
            point = mw @ vert.co
            if (point - shoulder).length > 0.22:
                continue
            if (point - chest).dot(outward) >= joint_lat - 0.01:
                continue
            weights = weight_map(mesh, vert)
            total += sum(
                weight
                for name, weight in weights.items()
                if side in name and ("Arm" in name or "ForeArm" in name or "Hand" in name)
            )
            count += 1
    return (total / count) if count else 0.0, count


def restore(slug, folder, group):
    glb = os.path.join(source_root, folder, slug + ".glb")
    current = os.path.join(repo_root, "Assets/Art/Models/Characters", group, slug + ".fbx")
    if not os.path.isfile(glb):
        raise SystemExit("missing source " + glb)
    if not os.path.isfile(current):
        raise SystemExit("missing fbx " + current)
    baked = os.path.join("/tmp/shoulder-restore", slug + ".fbx")
    os.makedirs("/tmp/shoulder-restore", exist_ok=True)
    held = bake_source(glb, baked)
    src_arm, src_mesh = load_fbx(baked)
    src_pos = world_positions(src_mesh)
    src_weights = [weight_map(src_mesh, vert) for vert in src_mesh.data.vertices]
    parents = {bone.name: bone.parent.name if bone.parent else None for bone in src_arm.data.bones}
    arm, mesh = load_fbx(current)
    if len([b for b in arm.data.bones if b.name.startswith("mixamorig:")]) != 52:
        raise SystemExit(f"{slug}: expected 52 mixamo bones")
    before, before_n = torso_arm_mean(arm, mesh)
    inv = mesh.matrix_world.inverted()
    # The rebake moves shoulder vertices, so a same-count file keeps vertex order.
    # ped-m-1 has two extra seam vertices, so that file matches by nearest position.
    same_count = len(mesh.data.vertices) == len(src_pos)
    moved = 0
    max_mm = 0.0
    if same_count:
        index = list(range(len(src_pos)))
        for i, vert in enumerate(mesh.data.vertices):
            world = mesh.matrix_world @ vert.co
            delta = (world - src_pos[i]).length
            if delta > 0.0005:
                moved += 1
                max_mm = max(max_mm, delta * 1000.0)
            vert.co = inv @ src_pos[i]
        how = "index"
    else:
        tree = KDTree(len(src_pos))
        for i, point in enumerate(src_pos):
            tree.insert(point, i)
        tree.balance()
        index = []
        missed = 0
        for vert in mesh.data.vertices:
            world = mesh.matrix_world @ vert.co
            co, idx, dist = tree.find(world)
            index.append(idx)
            if dist > 0.08:
                missed += 1
                continue
            if dist > 0.0005:
                moved += 1
                max_mm = max(max_mm, dist * 1000.0)
            vert.co = inv @ co
        if missed:
            raise SystemExit(f"{slug}: {missed} vertices had no baked match within 80mm")
        how = "nearest"
    mesh.data.update()
    # Reload the baked mesh weights through the saved maps. The source file stays
    # loaded only as positions after the shipped import, so copy from the saved maps.
    for group_name in {name for weights in src_weights for name in weights}:
        mapped = shipped_name(parents, arm, group_name)
        if mapped and mesh.vertex_groups.get(mapped) is None:
            mesh.vertex_groups.new(name=mapped)
    for i, vert in enumerate(mesh.data.vertices):
        folded = {}
        for name, weight in src_weights[index[i]].items():
            mapped = shipped_name(parents, arm, name)
            if mapped is None:
                continue
            folded[mapped] = folded.get(mapped, 0.0) + weight
        if folded:
            set_weights(mesh, vert, folded)
    after, after_n = torso_arm_mean(arm, mesh)
    export_fbx(current)
    print(
        f"{slug}: {how} held {held}, moved {moved} verts, max {max_mm:.1f}mm, "
        f"torso arm {before:.3f} -> {after:.3f} ({before_n}/{after_n}), wrote {current}"
    )


count = 0
for slug, (folder, group) in BODIES.items():
    if only and slug != only:
        continue
    restore(slug, folder, group)
    count += 1
print("restored", count, "bodies")
