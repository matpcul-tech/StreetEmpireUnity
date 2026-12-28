# Take the red shop rag off the mechanic (mech-m-1). It was modeled as one skin with his overalls and hangs off the left
# thigh, right where his left hand swings, so on a phone it read as a red can stuck in a frozen hand and it went through
# his leg and the cars. The rag's faces go, the trouser under it is closed to the shape of the other leg, and the rig,
# the other weights and the picture stay as they are.
#   python3 tools/remove_mechanic_rag.py IN.fbx basecolor.jpg OUT.fbx      (needs bpy)
import sys
import bpy
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

src, pic, dst = sys.argv[1:4]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
ob = next(o for o in bpy.data.objects if o.type == 'MESH'); M = ob.matrix_world; inv = M.inverted()
im = bpy.data.images.load(pic); W, H = im.size; px = np.array(im.pixels[:]).reshape(H, W, 4)
was = {tuple(round(c, 5) for c in p.center): p.normal.copy() for p in ob.data.polygons}
bm = bmesh.new(); bm.from_mesh(ob.data); uv = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table()
at = lambda v: M @ v.co

def color(f):
    u = sum((l[uv].uv for l in f.loops), Vector((0, 0))) / len(f.loops); return px[int(u.y % 1 * (H - 1)), int(u.x % 1 * (W - 1))][:3]

near = lambda f: (lambda c: 0.17 < c.x < 0.40 and 0.64 < c.z < 1.0)(M @ f.calc_center_median())
rag = {f for f in bm.faces if near(f) and color(f)[0] > 1.5 * color(f)[1] and color(f)[0] > 0.13}
for _ in range(2):   # its dark folds and hem: anything mostly surrounded by it, or sticking out past the leg with it
    rag |= {f for f in bm.faces if near(f) and f not in rag and (sum(g in rag for e in f.edges for g in e.link_faces) >= 2 or (M @ f.calc_center_median()).x > 0.245 and any(g in rag for v in f.verts for g in v.link_faces))}
print('rag faces', len(rag))
plain = [f for f in bm.faces if f not in rag and abs((M @ f.calc_center_median()).z - 0.8) < 0.08 and -0.25 < (M @ f.calc_center_median()).x < -0.1]
tone = np.array([color(f) for f in plain]).sum(1); mid = plain[int(np.argsort(tone)[len(tone) // 2])]; spot = sum((l[uv].uv for l in mid.loops), Vector((0, 0))) / len(mid.loops)
bmesh.ops.delete(bm, geom=list(rag), context='FACES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
# a scrap left loose in the hole goes too
def island(f):
    seen, todo = {f}, [f]
    while todo:
        for e in todo.pop().edges:
            for g in e.link_faces:
                if g not in seen: seen.add(g); todo.append(g)
    return seen
left = set(bm.faces); small = []
while left:
    i = island(next(iter(left))); left -= i
    if len(i) < 60 and all(near(f) for f in i): small += i
bmesh.ops.delete(bm, geom=small, context='FACES')
box = lambda v: 0.1 < at(v).x < 0.42 and 0.6 < at(v).z < 1.05
bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if box(v) and v.is_boundary], dist=1e-4)
other = BVHTree.FromPolygons([Vector((-at(v).x, at(v).y, at(v).z)) for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces]) if not bm.verts.index_update() else None
edges = [e for e in bm.edges if e.is_boundary and all(box(v) for v in e.verts)]; print('open edges', len(edges))
new = [f for f in bmesh.ops.holes_fill(bm, edges=edges, sides=0)['faces']]
new = bmesh.ops.triangulate(bm, faces=new)['faces']; tag = set(new)
for _ in range(2):
    inner = [e for e in {e for f in tag for e in f.edges} if len(e.link_faces) == 2 and all(f in tag for f in e.link_faces) and e.calc_length() > 0.02]
    if not inner: break
    r = bmesh.ops.subdivide_edges(bm, edges=inner, cuts=1); tag |= {g for g in r['geom'] if isinstance(g, bmesh.types.BMFace)}; tag = {f for f in tag if f.is_valid}
    t = bmesh.ops.triangulate(bm, faces=[f for f in tag if len(f.verts) > 3])['faces']; tag = {f for f in tag if f.is_valid} | set(t)
mine = {v for f in tag for v in f.verts if all(g in tag for g in v.link_faces)}
for v in mine:
    p, n, i, d = other.find_nearest(at(v))
    if p is not None and d < 0.05: v.co = inv @ p
for _ in range(6): bmesh.ops.smooth_vert(bm, verts=list(mine), factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
for f in tag:
    f.smooth = True
    for l in f.loops: l[uv].uv = spot
# the red bled a little into the picture round the rag: faces that touch any of it read plain cloth too
def bled(f):
    q = [l[uv].uv for l in f.loops]; c = sum(q, Vector((0, 0))) / len(q)
    return any(px[int(u.y % 1 * (H - 1)), int(u.x % 1 * (W - 1))][0] > 1.35 * px[int(u.y % 1 * (H - 1)), int(u.x % 1 * (W - 1))][1] + 0.02 for k in q for u in (k, k.lerp(c, 0.35), k.lerp(c, 0.7), c))
for f in bm.faces:
    if near(f) and f not in tag and bled(f):
        for l in f.loops: l[uv].uv = spot
# only the patch is turned to face out, by the leg it copies. Never the whole body: it has open and doubled skin, and asking
# Blender to work out its outside turned 5,933 of 14,225 faces inward, so the phone drew straight through him (build ec143d1)
bm.normal_update()
turn = [f for f in tag if (M.to_3x3() @ f.normal).dot(-other.find_nearest(M @ f.calc_center_median())[1]) < 0]
bmesh.ops.reverse_faces(bm, faces=turn); bm.normal_update()
print('patch faces', len(tag), 'still open', sum(e.is_boundary and all(box(v) for v in e.verts) for e in bm.edges))
bm.to_mesh(ob.data); bm.free(); ob.data.update()
turned = sum(1 for p in ob.data.polygons if (n := was.get(tuple(round(c, 5) for c in p.center))) and n.dot(p.normal) < 0)
if turned: raise SystemExit(f'{turned} faces of the body were turned inside out')
bpy.ops.export_scene.fbx(filepath=dst, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, path_mode='STRIP', embed_textures=False, bake_anim=False,
                         apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', use_armature_deform_only=False)
