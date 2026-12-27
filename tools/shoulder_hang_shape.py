# Hang shape slots for the 28 older Mixamo characters.
# The earlier ShoulderHangL and ShoulderHangR correctives pulled upper-back
# vertices rearward when the arm hung. That made the walk setback worse, and
# the shapes turn off in a punch or a fight stance, so they never fixed the
# crease. The upper back now stays on the spine through the skin weights.
# This script keeps the two shape names and writes identity deltas, so a
# rerun cannot put the rearward pull back.
#
# Usage:
#   blender -b -P tools/shoulder_hang_shape.py -- <source_root> <repo_root> [slug]
import bpy
import os
import sys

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


def build(slug, group):
    fbx = os.path.join(repo_root, "Assets/Art/Models/Characters", group, slug + ".fbx")
    if not os.path.isfile(fbx):
        raise SystemExit("missing fbx " + fbx)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx, automatic_bone_orientation=False)
    mesh = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    if mesh.data.shape_keys:
        mesh.shape_key_clear()
    mesh.shape_key_add(name="Basis")
    left = mesh.shape_key_add(name="ShoulderHangL")
    right = mesh.shape_key_add(name="ShoulderHangR")
    left.value = 0.0
    right.value = 0.0
    export_fbx(fbx)
    print(f"{slug}: identity hang shapes, wrote {fbx}")


count = 0
for slug, (_folder, group) in BODIES.items():
    if only and slug != only:
        continue
    build(slug, group)
    count += 1
print("shaped", count, "bodies")
