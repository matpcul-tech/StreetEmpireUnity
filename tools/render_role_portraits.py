# Pose each role body off the T pose using the idle clip's arm swing, then render a head and shoulders still.
import bpy, bmesh, math, os, sys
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

def load_srgb(path):
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = "sRGB"
    img.alpha_mode = "NONE"
    return img

def load_data(path):
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = "Non-Color"
    return img

def fix_textures(mesh, folder, slug):
    mat = mesh.material_slots[0].material if mesh.material_slots else None
    if mat is None or not mat.use_nodes:
        return
    color_path = os.path.join(folder, slug + "_basecolor.jpg")
    normal_path = os.path.join(folder, slug + "_normal.jpg")
    principled = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if principled:
        # Cloth, not plastic. Specular stays low so the face is not a gray sheen.
        if "Specular IOR Level" in principled.inputs:
            principled.inputs["Specular IOR Level"].default_value = 0.18
        principled.inputs["Roughness"].default_value = 0.62
    for n in mat.node_tree.nodes:
        if n.type != "TEX_IMAGE" or n.image is None:
            continue
        name = n.image.name.lower()
        if "normal" in name and os.path.exists(normal_path):
            n.image = load_data(normal_path)
        elif "normal" not in name and os.path.exists(color_path):
            n.image = load_srgb(color_path)

def pose(arm, swing):
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    # Farther than the clip's own swing so the hands hang below the shoulders.
    drop = max(swing, math.radians(82))

    def rot(name, euler):
        pb = arm.pose.bones.get(name)
        if pb is None:
            return
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = euler
        pb.location = (0, 0, 0)

    def hang(upper, fore, hand):
        # Some rigs flip the local Z axis. Keep the sign that puts the hand lowest.
        best = None
        for sign in (-1, 1):
            rot(upper, (0, 0, sign * drop))
            rot(fore, (0, 0, sign * math.radians(36)))
            bpy.context.view_layer.update()
            hb = arm.pose.bones.get(hand)
            z = hb.head.z if hb is not None else arm.pose.bones[upper].tail.z
            if best is None or z < best[0]:
                best = (z, sign)
        rot(upper, (0, 0, best[1] * drop))
        rot(fore, (0, 0, best[1] * math.radians(36)))

    # Mixamo rest arms run out along X. A local Z turn drops them. Fingers stay on the hand.
    hang("mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand")
    hang("mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand")
    cut_limbs(arm)
    rot("mixamorig:Spine", (math.radians(2), 0, 0))
    rot("mixamorig:Head", (math.radians(6), math.radians(4), 0))
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

def cut_limbs(arm):
    # Hands and outer arms are deleted in the bind pose, where they stick out past the head.
    # A posed hand that swings back up beside the face is the same vertices, so it is already gone.
    mesh = None
    for o in bpy.context.scene.objects:
        if o.type == "MESH" and not o.hide_render:
            mesh = o
            break
    if mesh is None:
        return
    bone = arm.data.bones.get("mixamorig:Head")
    if bone is None:
        return
    origin = arm.matrix_world @ bone.head_local
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(mesh.data)
    mw = mesh.matrix_world
    kill = []
    for v in bm.verts:
        p = mw @ v.co
        if abs(p.x - origin.x) > 0.145 or p.z < origin.z - 0.20:
            kill.append(v)
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    bmesh.update_edit_mesh(mesh.data)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")

def lights_and_camera(head, key_scale):
    scene = bpy.context.scene
    # The world is not a light. A gray world at strength 1 was the milky veil on every face.
    scene.world = bpy.data.worlds.new("Dark")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bg.inputs[1].default_value = 0.0
    if hasattr(scene, "eevee"):
        scene.eevee.use_gtao = False
    cam_data = bpy.data.cameras.new("Cam")
    # Tight on the head so sleeves and hands stay outside the frame.
    cam_data.lens = 85
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    # The head bone sits low. Aim above it so the hair stays in frame and the shoulders fall out.
    aim = head + Vector((0.0, 0.0, 0.055))
    cam.location = aim + Vector((0.0, -0.62, 0.0))
    cam.rotation_euler = (aim - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    def lamp(name, pos, energy, color, size):
        light = bpy.data.lights.new(name, "AREA")
        light.energy = energy * key_scale
        light.color = color
        light.size = size
        obj = bpy.data.objects.new(name, light)
        scene.collection.objects.link(obj)
        obj.location = pos
    lamp("Key", head + Vector((0.48, -0.85, 0.36)), 110, (1.0, 0.95, 0.88), 0.7)
    lamp("Fill", head + Vector((-0.55, -0.75, 0.08)), 75, (0.86, 0.9, 1.0), 0.9)
    lamp("Face", head + Vector((0.0, -0.55, 0.04)), 36, (1.0, 0.96, 0.92), 0.3)
    lamp("Rim", head + Vector((-0.05, 0.55, 0.22)), 40, (1.0, 0.96, 0.9), 0.45)

def backdrop(size):
    img = bpy.data.images.new("RoleBackdrop", size, size, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Linear Rec.709"
    # Linear values. 0.03 is a dark warm gray once the sRGB encode is applied, not a milky mid gray.
    top = (0.030, 0.026, 0.022)
    bot = (0.004, 0.0035, 0.003)
    px = [0.0] * (size * size * 4)
    for y in range(size):
        v = y / (size - 1)
        for x in range(size):
            u = x / (size - 1)
            dx = u - 0.5
            dy = v - 0.5
            vig = max(0.0, 1.0 - (dx * dx + dy * dy) * 1.35)
            r = bot[0] + (top[0] - bot[0]) * v
            g = bot[1] + (top[1] - bot[1]) * v
            b = bot[2] + (top[2] - bot[2]) * v
            i = (y * size + x) * 4
            px[i] = r * vig
            px[i + 1] = g * vig
            px[i + 2] = b * vig
            px[i + 3] = 1.0
    img.pixels.foreach_set(px)
    return img

def render_to(path, size):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.use_nodes = True
    nt = scene.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    layers = nt.nodes.new("CompositorNodeRLayers")
    plate = nt.nodes.new("CompositorNodeImage")
    plate.image = backdrop(size)
    over = nt.nodes.new("CompositorNodeAlphaOver")
    nt.links.new(plate.outputs[0], over.inputs[1])
    nt.links.new(layers.outputs[0], over.inputs[2])
    comp = nt.nodes.new("CompositorNodeComposite")
    nt.links.new(over.outputs[0], comp.inputs[0])
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.display_settings.display_device = "sRGB"
    # Standard is the sRGB encode. Saving that PNG is what a phone should show.
    # AgX or a linear file write was lifting the blacks into gray.
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_management = "FOLLOW_SCENE"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

def key_scale(folder, slug):
    # Dark cloth and darker skin need more light. The backdrop stays the same.
    path = os.path.join(ROOT, "Assets/Art/Models/Characters", folder, slug + "_basecolor.jpg")
    if not os.path.exists(path):
        return 1.7 if slug.startswith("swat") or slug.startswith("ems") else 1.15
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = "sRGB"
    w, h = img.size
    buf = [0.0] * (w * h * 4)
    img.pixels.foreach_get(buf)
    total = 0.0
    n = 0
    step = max(1, w // 24)
    x0, x1 = w // 3, 2 * w // 3
    y0, y1 = h // 2, 7 * h // 8
    for y in range(y0, y1, step):
        row = y * w
        for x in range(x0, x1, step):
            i = (row + x) * 4
            total += 0.2126 * buf[i] + 0.7152 * buf[i + 1] + 0.0722 * buf[i + 2]
            n += 1
    luma = total / max(1, n)
    if luma < 0.08:
        return 1.75
    if luma < 0.16:
        return 1.35
    return 1.0

def one(folder, slug, swing):
    fresh()
    path = os.path.join(ROOT, "Assets/Art/Models/Characters", folder, slug + ".fbx")
    objs = imported(path)
    arm = next(o for o in objs if o.type == "ARMATURE")
    mesh = next(o for o in objs if o.type == "MESH")
    fix_textures(mesh, os.path.dirname(path), slug)
    pose(arm, swing)
    head_b = arm.pose.bones.get("mixamorig:Head")
    head = arm.matrix_world @ head_b.matrix.to_translation()
    boost = 1.4 if slug in ("swat-m-1", "swat-m-2", "ems-m-1", "mech-m-1") else 1.0
    lights_and_camera(head, boost)
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(THUMB, exist_ok=True)
    render_to(os.path.join(OUT, slug + ".png"), 512)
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
