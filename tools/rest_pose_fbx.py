# These GLBs are already standing in a T-pose. tools/tpose_fbx.py is for the older files that were
# bound mid stride. Running it here swings the legs out, so this step only:
#   lifts a Mixamo bone off a generic helper that was sitting in the chain,
#   bakes the armature scale to 1,
#   and writes that T-pose as the FBX rest pose.
import bpy
import sys

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
lifted = 0
for bone in list(arm.data.edit_bones):
    if not bone.name.startswith("mixamorig:"):
        continue
    parent = bone.parent
    if parent is None or parent.name.startswith("mixamorig:"):
        continue
    ancestor = parent
    while ancestor is not None and not ancestor.name.startswith("mixamorig:"):
        ancestor = ancestor.parent
    if ancestor is None:
        print("no mixamo ancestor", bone.name)
        continue
    print("lifted", bone.name, "off", parent.name, "onto", ancestor.name)
    bone.use_connect = False
    bone.parent = ancestor
    lifted += 1
bpy.ops.object.mode_set(mode="OBJECT")
bpy.context.view_layer.update()
for obj in list(bpy.data.objects):
    if obj.type != "MESH" or obj.parent is None:
        continue
    kept = obj.matrix_world.copy()
    obj.parent = None
    obj.matrix_world = kept
bpy.context.view_layer.update()
for obj in bpy.data.objects:
    if obj.type not in ("ARMATURE", "MESH"):
        continue
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bpy.ops.export_scene.fbx(
    filepath=dst, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
    path_mode="COPY", embed_textures=False, bake_anim=False,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    use_armature_deform_only=True)
print("lifted", lifted, "wrote", dst)
