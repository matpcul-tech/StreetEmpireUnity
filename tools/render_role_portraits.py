# Pose each role body off the T pose using the idle clip's arm swing, then render a head and shoulders still.
import bpy, math, os, sys
from pathlib import Path
from mathutils import Vector

ROOT = str(Path(__file__).resolve().parents[1])
# Dec 15 (v76z29): the roster cards are 1024 and framed wider than the old head shots.
SIZE = 1024
FRAME_ZOOM = 1.2
FRAME_DROP = 0.07
CLEAR_PLATE = True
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
    ("Crews", "reds-m-3"), ("Crews", "reds-f-2"),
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
    # These bodies ship as a blended material, so the dark cloth writes almost no alpha and disappears on the plate.
    mat.blend_method = "OPAQUE"
    principled = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if principled:
        alpha = principled.inputs.get("Alpha")
        if alpha is not None:
            if alpha.is_linked:
                mat.node_tree.links.remove(alpha.links[0])
            alpha.default_value = 1.0
        # Cloth, not plastic. Specular stays low so the face is not a gray sheen.
        if "Specular IOR Level" in principled.inputs:
            principled.inputs["Specular IOR Level"].default_value = 0.08
        principled.inputs["Roughness"].default_value = 0.78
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

    def rot(name, euler):
        pb = arm.pose.bones.get(name)
        if pb is None:
            return
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = euler
        pb.location = (0, 0, 0)

    def hang(upper, fore, hand):
        # The armature sits on its side, so local Z is not down. Score the hand in world space.
        ub = arm.pose.bones.get(upper)
        fb = arm.pose.bones.get(fore)
        hb = arm.pose.bones.get(hand)
        if ub is None or hb is None:
            return
        ub.rotation_mode = "XYZ"
        if fb is not None:
            fb.rotation_mode = "XYZ"
        best = None
        for axis in range(3):
            for deg in range(-120, 121, 8):
                eu = [0.0, 0.0, 0.0]
                eu[axis] = math.radians(deg)
                ub.rotation_euler = tuple(eu)
                if fb is not None:
                    fe = [0.0, 0.0, 0.0]
                    fe[axis] = math.radians(deg * 0.22)
                    fb.rotation_euler = tuple(fe)
                bpy.context.view_layer.update()
                w = arm.matrix_world @ hb.head
                # Low, and close to the ribs. A hand stuck out to the side loses.
                score = w.z + 0.7 * abs(w.x)
                if best is None or score < best[0]:
                    best = (score, axis, deg, w.z, w.x)
        eu = [0.0, 0.0, 0.0]
        eu[best[1]] = math.radians(best[2])
        ub.rotation_euler = tuple(eu)
        if fb is not None:
            fe = [0.0, 0.0, 0.0]
            fe[best[1]] = math.radians(best[2] * 0.22)
            fb.rotation_euler = tuple(fe)
    hang("mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand")
    hang("mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand")
    rot("mixamorig:Spine", (math.radians(2), 0, 0))
    rot("mixamorig:Head", (math.radians(3), 0, 0))
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

def lights_and_camera(mesh, head):
    scene = bpy.context.scene
    # The world is not a light. A gray world at strength 1 was the milky veil on every face.
    scene.world = bpy.data.worlds.new("Dark")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes["Background"]
    # The plate hides the world, so this only fills the black cloth. It does not tint the backdrop.
    bg.inputs[0].default_value = (0.62, 0.58, 0.52, 1)
    bg.inputs[1].default_value = 1.1
    if hasattr(scene, "eevee"):
        if hasattr(scene.eevee, "use_gtao"):
            scene.eevee.use_gtao = False
    arm = mesh.parent if mesh.parent and mesh.parent.type == "ARMATURE" else None
    head_b = arm.pose.bones.get("mixamorig:Head") if arm else None
    hip_b = arm.pose.bones.get("mixamorig:Hips") if arm else None
    if head_b is not None and hip_b is not None:
        hw = arm.matrix_world @ head_b.head
        hip = arm.matrix_world @ hip_b.head
        # Head bone to hips is about two fifths of a standing body. Frame hair to mid chest from that.
        torso = max(0.4, hw.z - hip.z)
        frame_top = hw.z + torso * 0.34
        frame_bot = hw.z - torso * 0.55
        cx = hw.x
        cy = hw.y
    else:
        frame_top = head.z + 0.22
        frame_bot = head.z - 0.38
        cx = head.x
        cy = head.y
    span = frame_top - frame_bot
    # Roster framing: hair at the top tenth, down to the chest, like the rp crew cards.
    cz = (frame_top + frame_bot) * 0.5 - span * FRAME_DROP
    height = span / 0.42
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = span * FRAME_ZOOM
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    aim = Vector((cx, cy, cz))
    cam.location = aim + Vector((0.0, -4.0, 0.0))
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
    # One soft setup, scaled with the body so a centimeter rig and a meter rig match.
    # No hard white key, so light skin keeps detail.
    unit = height / 1.75
    power = unit * unit
    lamp("Key", aim + Vector((0.42 * unit, -1.05 * unit, 0.32 * unit)), 36 * power, (1.0, 0.93, 0.86), 1.4 * unit)
    lamp("Fill", aim + Vector((-0.5 * unit, -1.0 * unit, 0.08 * unit)), 24 * power, (0.84, 0.88, 1.0), 1.6 * unit)
    lamp("Rim", aim + Vector((0.05 * unit, 1.05 * unit, 0.3 * unit)), 22 * power, (1.0, 0.96, 0.9), 1.2 * unit)

def backdrop(size):
    # v76z29: a clear plate. The PNG keeps the character alpha, and tools/role_portrait_backdrop.py lays the
    # role color card behind it, the same gradient the rp crew cards use.
    if CLEAR_PLATE:
        img = bpy.data.images.new("RoleBackdrop", size, size, alpha=True, float_buffer=True)
        img.pixels.foreach_set([0.0] * (size * size * 4))
        return img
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
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.use_nodes = True
    nt = scene.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    layers = nt.nodes.new("CompositorNodeRLayers")
    plate = nt.nodes.new("CompositorNodeImage")
    plate.image = backdrop(size)
    # Curve the character only, then lay it on the dark plate. Curving the plate is what turned the backdrop gray.
    curve = nt.nodes.new("CompositorNodeCurveRGB")
    for channel in curve.mapping.curves:
        channel.points[0].location = (0.0, 0.0)
        channel.points[1].location = (1.0, 0.74)
        channel.points.new(0.45, 0.45)
        channel.points.new(0.7, 0.63)
    curve.mapping.use_clip = True
    curve.mapping.clip_min_x = 0.0
    curve.mapping.clip_min_y = 0.0
    curve.mapping.clip_max_x = 1.0
    curve.mapping.clip_max_y = 0.74
    curve.mapping.update()
    nt.links.new(layers.outputs[0], curve.inputs[1])
    set_alpha = nt.nodes.new("CompositorNodeSetAlpha")
    nt.links.new(curve.outputs[0], set_alpha.inputs[0])
    nt.links.new(layers.outputs[1], set_alpha.inputs[1])
    over = nt.nodes.new("CompositorNodeAlphaOver")
    nt.links.new(plate.outputs[0], over.inputs[1])
    nt.links.new(set_alpha.outputs[0], over.inputs[2])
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
    scene.view_settings.exposure = -0.15
    scene.view_settings.gamma = 1.0
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_management = "FOLLOW_SCENE"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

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
    lights_and_camera(mesh, head)
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(THUMB, exist_ok=True)
    render_to(os.path.join(OUT, slug + ".png"), SIZE)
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
