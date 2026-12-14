# Pose each role body off the T pose using the idle clip's arm swing, then render a head and shoulders still.
import bpy, math, os, sys
from pathlib import Path
from mathutils import Vector

ROOT = str(Path(__file__).resolve().parents[1])
OUT = os.path.join(ROOT, "Assets/Art/UI/RolePortraits")
THUMB = os.path.join(ROOT, "docs/playtest-v76z23/thumbs")
CLIP = os.path.join(ROOT, "Assets/Art/Animations/ual-clips.fbx")

BODIES = [
    ("Cops", "swat-m-1"), ("Cops", "swat-m-2"), ("Cops", "swat-f-1"),
    ("Cops", "det-m-1"), ("Cops", "det-f-1"),
    ("Cops", "cop-rp-m-1"), ("Cops", "cop-rp-f-1"),
    ("Drivers", "bus-m-1"), ("Drivers", "bus-f-1"),
    ("Drivers", "cab-m-1"), ("Drivers", "cab-f-1"),
    ("Peds", "ems-m-1"), ("Peds", "mech-m-1"),
    ("Peds", "vendor-m-1"), ("Peds", "office-f-1"), ("Peds", "elder-f-1"),
]

def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def imported(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]

def idle_swing():
    objs = imported(CLIP)
    src = next(o for o in objs if o.type == "ARMATURE")
    action = next(a for a in bpy.data.actions if "Idle_Loop_Armature" in a.name and "Talking" not in a.name)
    src.animation_data_create()
    src.animation_data.action = action
    bpy.context.scene.frame_set(18)
    bpy.context.view_layer.update()
    arm = src.pose.bones["upperarm_l"]
    q = arm.rotation_quaternion if arm.rotation_mode == "QUATERNION" else arm.matrix_basis.to_quaternion()
    angle = q.angle
    for o in objs:
        o.hide_render = True
        o.hide_set(True)
    return angle

def fix_textures(mesh, folder, slug):
    mat = mesh.material_slots[0].material if mesh.material_slots else None
    if mat is None or not mat.use_nodes:
        return
    color_path = os.path.join(folder, slug + "_basecolor.jpg")
    normal_path = os.path.join(folder, slug + "_normal.jpg")
    principled = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if principled:
        principled.inputs["Specular IOR Level"].default_value = 0.25
        principled.inputs["Roughness"].default_value = 0.55
    for n in mat.node_tree.nodes:
        if n.type != "TEX_IMAGE" or n.image is None:
            continue
        name = n.image.name.lower()
        if "normal" in name and os.path.exists(normal_path):
            n.image = bpy.data.images.load(normal_path, check_existing=True)
            n.image.colorspace_settings.name = "Non-Color"
        elif "normal" not in name and os.path.exists(color_path) and n.image.size[0] == 0:
            n.image = bpy.data.images.load(color_path, check_existing=True)

def pose(arm, swing):
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    drop = swing if swing > 0.4 else math.radians(68)

    def rot(name, euler):
        pb = arm.pose.bones.get(name)
        if pb is None:
            return
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = euler
        pb.location = (0, 0, 0)

    # Mixamo rest arms run out along X. A local Z turn of the idle clip's swing drops them.
    # Fingers stay on the hand, and the crop is above the hands, including on swat-m-2.
    rot("mixamorig:LeftArm", (0, 0, -drop))
    rot("mixamorig:RightArm", (0, 0, drop))
    rot("mixamorig:LeftForeArm", (0, 0, -math.radians(22)))
    rot("mixamorig:RightForeArm", (0, 0, math.radians(22)))
    rot("mixamorig:Spine", (math.radians(2), 0, 0))
    rot("mixamorig:Head", (math.radians(6), math.radians(4), 0))
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

def lights_and_camera(head):
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("Backdrop")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.11, 0.105, 0.10, 1)
    bg.inputs[1].default_value = 1.0
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 78
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    aim = head + Vector((0, 0, -0.05))
    cam.location = head + Vector((0.04, -1.16, 0.03))
    cam.rotation_euler = (aim - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    def lamp(name, pos, energy, color, size):
        light = bpy.data.lights.new(name, "AREA")
        light.energy = energy
        light.color = color
        light.size = size
        obj = bpy.data.objects.new(name, light)
        scene.collection.objects.link(obj)
        obj.location = pos
    lamp("Key", head + Vector((0.7, -1.2, 0.55)), 260, (1.0, 0.93, 0.84), 0.7)
    lamp("Fill", head + Vector((-0.85, -0.85, 0.1)), 70, (0.75, 0.82, 1.0), 0.9)
    lamp("Rim", head + Vector((-0.15, 0.9, 0.4)), 160, (1.0, 0.97, 0.92), 0.4)

def render_to(path, size):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

def one(folder, slug, swing):
    fresh()
    path = os.path.join(ROOT, "Assets/Art/Models/Characters", folder, slug + ".fbx")
    objs = imported(path)
    arm = next(o for o in objs if o.type == "ARMATURE")
    mesh = next(o for o in objs if o.type == "MESH")
    fix_textures(mesh, os.path.dirname(path), slug)
    # sample the clip in this same file so the angle is real, then pose
    pose(arm, swing)
    head_b = arm.pose.bones.get("mixamorig:Head")
    head = arm.matrix_world @ head_b.matrix.to_translation()
    lights_and_camera(head)
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(THUMB, exist_ok=True)
    render_to(os.path.join(OUT, slug + ".png"), 512)
    render_to(os.path.join(THUMB, slug + ".png"), 160)
    print("SAVED", slug)

def main():
    only = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else ""
    wanted = set(s for s in only.split(",") if s)
    fresh()
    swing = idle_swing()
    print("SWING", round(math.degrees(swing), 1))
    for folder, slug in BODIES:
        if wanted and slug not in wanted:
            continue
        one(folder, slug, swing)

if __name__ == "__main__":
    main()
