# Restore shoulder and armpit volume on the 28 older Mixamo characters.
# The first A-pose to T-pose bake used linear blend skinning, which collapsed the
# deltoid and pulled the armpit up into the arm. Dual quaternion skinning keeps that
# volume. This script rebakes each source GLB with the same T-pose, then copies only
# the corrected vertex positions onto the shipped FBX. Bones, bone rolls, weights,
# UVs, and the 52-bone skeleton stay as they are.
#
# Usage:
#   blender -b -P tools/restore_shoulder_volume.py -- <source_root> <repo_root>
import bpy
import os
import sys
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1 :]
source_root, repo_root = argv[0], argv[1]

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
    pose_tpose(arm)
    bake_dqs()
    export_fbx(dst)
    try:
        os.remove(raw)
    except OSError:
        pass


def restore(slug, folder, group):
    glb = os.path.join(source_root, folder, slug + ".glb")
    current = os.path.join(repo_root, "Assets/Art/Models/Characters", group, slug + ".fbx")
    if not os.path.isfile(glb):
        raise SystemExit("missing source " + glb)
    if not os.path.isfile(current):
        raise SystemExit("missing fbx " + current)
    baked = os.path.join("/tmp/shoulder-restore", slug + ".fbx")
    os.makedirs("/tmp/shoulder-restore", exist_ok=True)
    bake_source(glb, baked)
    _, dqs_mesh = load_fbx(baked)
    dqs_pos = world_positions(dqs_mesh)
    arm, mesh = load_fbx(current)
    if len([b for b in arm.data.bones if b.name.startswith("mixamorig:")]) != 52:
        raise SystemExit(f"{slug}: expected 52 mixamo bones")
    inv = mesh.matrix_world.inverted()
    same_count = len(mesh.data.vertices) == len(dqs_pos)
    index_ok = False
    if same_count:
        close = 0
        for i, vert in enumerate(mesh.data.vertices):
            if ((mesh.matrix_world @ vert.co) - dqs_pos[i]).length < 0.002:
                close += 1
        index_ok = close > len(dqs_pos) * 0.8
    moved = 0
    max_mm = 0.0
    if index_ok:
        for i, vert in enumerate(mesh.data.vertices):
            world = mesh.matrix_world @ vert.co
            delta = (world - dqs_pos[i]).length
            if delta > 0.0005:
                moved += 1
                max_mm = max(max_mm, delta * 1000.0)
            vert.co = inv @ dqs_pos[i]
        how = "index"
    else:
        # ped-m-1 has two extra seam vertices from the crotch UV fix, so match by position.
        from mathutils.kdtree import KDTree
        tree = KDTree(len(dqs_pos))
        for i, p in enumerate(dqs_pos):
            tree.insert(p, i)
        tree.balance()
        missed = 0
        for vert in mesh.data.vertices:
            world = mesh.matrix_world @ vert.co
            co, idx, dist = tree.find(world)
            if dist > 0.045:
                missed += 1
                continue
            if dist > 0.0005:
                moved += 1
                max_mm = max(max_mm, dist * 1000.0)
            vert.co = inv @ co
        if missed:
            raise SystemExit(f"{slug}: {missed} vertices had no baked match within 45mm")
        how = "nearest"
    mesh.data.update()
    export_fbx(current)
    print(f"{slug}: {how} moved {moved} verts, max {max_mm:.1f}mm, wrote {current}")


for slug, (folder, group) in BODIES.items():
    restore(slug, folder, group)
print("restored", len(BODIES), "bodies")
