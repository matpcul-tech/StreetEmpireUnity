# Meshy rigged FBX (Mixamo skeleton) -> FBX with the armature object rotation applied, matching the
# output of tools/glb_to_fbx.py, plus the FBX's own base color and normal maps as PNG files.
# Usage: blender -b --python tools/fbx_stage.py -- <in.fbx> <out.fbx> <texture dir>
import bpy, os, sys

src, dst, tex = sys.argv[sys.argv.index('--') + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
for o in bpy.data.objects:
    if o.animation_data:
        o.animation_data_clear()
for o in list(bpy.data.objects):
    if o.type == 'MESH' and not o.vertex_groups:
        bpy.data.objects.remove(o, do_unlink=True)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
for pb in arm.pose.bones:
    pb.matrix_basis.identity()
bpy.context.view_layer.update()

os.makedirs(tex, exist_ok=True)
found = {}
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    for node in mat.node_tree.nodes:
        if node.type != 'BSDF_PRINCIPLED':
            continue
        for socket, name in (('Base Color', 'basecolor'), ('Normal', 'normal')):
            stack = [l.from_node for l in node.inputs[socket].links]
            while stack and name not in found:
                n = stack.pop()
                if n.type == 'TEX_IMAGE' and n.image:
                    found[name] = n.image
                for inp in n.inputs:
                    stack.extend(l.from_node for l in inp.links)
for name, img in found.items():
    path = os.path.join(tex, name + '.png')
    if img.packed_file and img.file_format == 'PNG':
        with open(path, 'wb') as f:
            f.write(img.packed_file.data)
    else:
        img.filepath_raw = path
        img.file_format = 'PNG'
        img.save()
    print('texture', name, img.name)

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
bpy.ops.export_scene.fbx(filepath=dst, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, path_mode='STRIP',
    embed_textures=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    use_armature_deform_only=True)
print('wrote', dst)
