"""The player: his own head, cap and bandana on the closer fitting hoodie body (Crews/orange-rp-m-3).
Matthew, Dec 31: "I wanted him back but I wanted his head on the other guys sweater".

  python3 -I tools/player_head_swap.py <Characters folder holding the ORIGINAL Player/player.*> <out folder>

Needs bpy and opencv (pip install bpy opencv-python-headless). Writes player.fbx, player_basecolor.jpg and player_normal.jpg. Both bodies are T-posed on the same 52
bones, so the head comes across by cutting, scaling to the same standing height and keeping its own weights. The two
textures go side by side on one sheet: the body on the left half, the old player on the right."""
import sys, os, numpy as np, bpy, bmesh, cv2, mathutils as M
from mathutils.bvhtree import BVHTree
SRC, OUT = sys.argv[1:3]
K, DZ, DY = .968, .028, .006          # the old body's size in the new one's, and what lifts it onto the same floor
JEANS = np.array((.115, .135, .185))

bpy.ops.wm.read_factory_settings(use_empty=True)
def load(p):
    old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f"{SRC}/{p}.fbx"); new = [o for o in bpy.data.objects if o not in old]
    return next(o for o in new if o.type == 'ARMATURE'), next(o for o in new if o.type == 'MESH')
def picture(p):
    im = bpy.data.images.load(f"{SRC}/{p}.jpg"); im.colorspace_settings.name = 'Non-Color'; w, h = im.size; return np.array(im.pixels[:], np.float32).reshape(h, w, 4)[..., :3]
def luma(c): return c @ np.array((.2126, .7152, .0722), np.float32)
def hue_sat(c):
    mx, mn = c.max(-1), c.min(-1); d = np.maximum(mx - mn, 1e-5); r, g, b = c[..., 0], c[..., 1], c[..., 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60; return h, np.where(mx > 0, d / np.maximum(mx, 1e-5), 0), mx

arm, body = load('Crews/orange-rp-m-3'); arm2, old = load('Player/player')
if old.data.shape_keys: old.shape_key_clear()
T, TN, B, BN = picture('Player/player_basecolor'), picture('Player/player_normal'), picture('Crews/orange-rp-m-3_basecolor'), picture('Crews/orange-rp-m-3_normal')
T0 = T.copy(); S = B.shape[0]; assert T.shape == B.shape == (S, S, 3)
short = lambda n: n.split(':')[-1]

def faces(o, tex):
    """Of every face: its middle, its color, and its strongest bone."""
    me = o.data; uv = me.uv_layers[0].data; names = {g.index: short(g.name) for g in o.vertex_groups}
    co = np.array([v.co for v in me.vertices]); dom = [names[max(v.groups, key=lambda g: g.weight).group] for v in me.vertices]; mid, col, bone = [], [], []
    for p in me.polygons:
        q = np.mean([uv[i].uv for i in p.loop_indices], 0) % 1; c = tex[min(int(q[1] * S), S - 1), min(int(q[0] * S), S - 1)]
        mid.append(co[list(p.vertices)].mean(0)); col.append(c); ds = [dom[v] for v in p.vertices]; bone.append(max(set(ds), key=ds.count))
    return np.array(mid), np.array(col), np.array(bone)
def keep(o, want):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not want[f.index]], context='FACES'); bm.to_mesh(o.data); bm.free()

# a clean line under the jaw first, so the edge is a cut and not whole triangles in or out
JAW = 1.553; bm = bmesh.new(); bm.from_mesh(old.data); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, JAW), plane_no=(0, 0, 1)); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(old.data); bm.free()

# ---- what comes off the old body: the head with its cap. The bandana was part of the old sweater's skin, so a picture of it is taken ----
mid, col, bone = faces(old, T); h, s, v = hue_sat(col); cloth = (s > .52) & (h < 32) & (v > .55)
head = np.isin(bone, ('Head', 'Neck', 'HeadTop_End')) & (mid[:, 2] > JAW) & ~(cloth & (mid[:, 1] > -.06) & (mid[:, 2] < 1.60))
take = head
TOP, TIP, HALF, LEAN = 1.558, 1.358, .078, .022   # the bandana, from the front: its top edge, its point, half its width, and how far the point hangs to his left
me = old.data; uvo = me.uv_layers[0].data; bt = bmesh.new(); bt.from_mesh(me); treeOld = BVHTree.FromBMesh(bt); bt.free()
def old_color(x, z):
    hit, n, i, d = treeOld.ray_cast(M.Vector((x, -1, z)), M.Vector((0, 1, 0)))
    if hit is None: return (1, .6, .45)
    f = me.polygons[i]; a, b, c = [me.vertices[k].co for k in list(f.vertices)[:3]]; w = M.geometry.barycentric_transform(hit, a, b, c, M.Vector((1, 0, 0)), M.Vector((0, 1, 0)), M.Vector((0, 0, 1)))
    q = sum((np.array(uvo[k].uv) * x for k, x in zip(list(f.loop_indices)[:3], w)), np.zeros(2)) % 1 * S - .5; x0, y0 = np.floor(q).astype(int); fx, fy = q - (x0, y0); g = lambda i, j: T[j % S, i % S]
    return (g(x0, y0) * (1 - fx) + g(x0 + 1, y0) * fx) * (1 - fy) + (g(x0, y0 + 1) * (1 - fx) + g(x0 + 1, y0 + 1) * fx) * fy
PW, PH = 150, 190; span = lambda t: (LEAN * (1 - t) - HALF * t, LEAN * (1 - t) + HALF * t)   # t: 0 at the point, 1 at the top
scarfPic = np.array([[old_color(x0 + (x1 - x0) * (i + .5) / PW, TIP + (TOP - TIP) * t) for i in range(PW)] for t in ((j + .5) / PH for j in range(PH)) for x0, x1 in (span(t),)], np.float32)
# one piece only: crumbs left over from the color test go
bm = bmesh.new(); bm.from_mesh(old.data); bm.faces.ensure_lookup_table(); key = lambda v: tuple(round(c, 5) for c in v.co); at = {}
for f in bm.faces:
    if take[f.index]:
        for w in f.verts: at.setdefault(key(w), []).append(f.index)
seen, best = set(), []
for f in np.where(take)[0]:
    if f in seen: continue
    st, g = [f], []; seen.add(f)
    while st:
        i = st.pop(); g.append(i)
        for w in bm.faces[i].verts:
            for j in at[key(w)]:
                if j not in seen: seen.add(j); st.append(j)
    if len(g) > len(best): best = g
bm.free(); take = np.zeros(len(take), bool); take[best] = True; print('head', take.sum(), 'faces')
keep(old, take)

# ---- the new body loses its own head; its neck stays, down inside the hood ----
mid, col, bone = faces(body, B); h, s, v = hue_sat(col); sweater = (h < 30) & (s > .55) & (v > .25)
keep(body, ~(np.isin(bone, ('Head', 'HeadTop_End')) | ((bone == 'Neck') & ~sweater & (mid[:, 2] > 1.50)) | (~sweater & (abs(mid[:, 0]) < .12) & (mid[:, 2] > 1.505))))
for w in old.data.vertices: w.co = (w.co.x * K, w.co.y * K + DY, w.co.z * K + DZ)
# his weights: whatever was the shoulders' goes to the upper spine, so the scarf does not swing with his arms
want = {short(g.name): g.name for g in body.vertex_groups}; W = []
for w in old.data.vertices:
    d = {}
    for g in w.groups:
        n = short(old.vertex_groups[g.group].name); n = n if n in ('Head', 'Neck', 'Spine2') else 'Head' if n == 'HeadTop_End' else 'Spine2'; d[n] = d.get(n, 0) + g.weight
    low = min(1, max(0, (1.50 - w.co.z) / .05)); d = {n: x * (1 - low) for n, x in d.items()}; d['Spine2'] = d.get('Spine2', 0) + low; tot = sum(d.values()); W.append({n: x / tot for n, x in d.items() if x / tot > .01})
old.vertex_groups.clear()
for n in ('Head', 'Neck', 'Spine2'): old.vertex_groups.new(name=want.get(n) or 'mixamorig:' + n)
for i, d in enumerate(W):
    for n, x in d.items(): old.vertex_groups[want.get(n) or 'mixamorig:' + n].add([i], x, 'REPLACE')
for o, off in ((body, 0), (old, .5)):
    for l in o.data.uv_layers[0].data: l.uv = ((l.uv.x % 1) * .5 + off, l.uv.y % 1)
    o.data.uv_layers[0].name = 'UVMap'

def follow(o):
    """The neck and the bandana on it bend as one, or the neck comes through the cloth when he drops his chin."""
    for w in o.data.vertices:
        hd = min(1, max(0, (w.co.z - 1.52) / .04)); sp = min(1, max(0, (1.49 - w.co.z) / .05))
        for n, x in (('Head', hd), ('Spine2', sp), ('Neck', max(0, 1 - hd - sp))):
            if x > 0: o.vertex_groups[want.get(n) or 'mixamorig:' + n].add([w.index], x, 'REPLACE')

# ---- the bandana: a sheet laid over this sweater and neck, 6 mm off the sweater and 12 off the neck ----
bt = bmesh.new(); bt.from_mesh(body.data); tree = BVHTree.FromBMesh(bt); bt.free(); RING = ((1.43, .066, .064, .022), (1.47, .063, .062, .016), (1.505, .061, .061, .004), (1.53, .062, .066, -.010), (1.55, .064, .070, -.018), (1.575, .060, .062, -.018)); rz = [q[0] for q in RING]; NU, NV = 16, 20; Y = np.full((NV + 1, NU + 1), np.nan); XZ = np.zeros((NV + 1, NU + 1, 2))
for j in range(NV + 1):
    t = .02 + .98 * j / NV; x0, x1 = span(t)
    for i in range(NU + 1):
        x, z = (x0 + (x1 - x0) * i / NU) * K, (TIP + (TOP - TIP) * t) * K + DZ; XZ[j, i] = x, z; hit = tree.ray_cast(M.Vector((x, -.6, z)), M.Vector((0, 1, 0)))[0]
        if hit is not None: Y[j, i] = hit.y
        rx, ry, yc = (np.interp(z, rz, [q[k] for q in RING]) for k in (1, 2, 3))   # the neck put in below
        if z > rz[0] and abs(x) < rx: Y[j, i] = np.nanmin((Y[j, i], yc - ry * np.sqrt(1 - (x / rx) ** 2)))
front = np.nanmin(Y); Y = np.where(np.isnan(Y), np.nanmax(Y), Y); soft = cv2.GaussianBlur(np.pad(Y, 3, mode='edge'), (0, 0), 1.6)[3:-3, 3:-3]; Y = np.minimum(Y, soft) - .006 - .006 * np.clip((XZ[..., 1] - 1.44) / .04, 0, 1)
# folds running down to the point, deeper toward it
Y -= .0035 * (np.cos(np.linspace(0, 5 * np.pi, NU + 1))[None] * .5 + .5) * np.linspace(1, .35, NV + 1)[:, None]
sm = bpy.data.meshes.new('scarf'); ids = lambda j, i: j * (NU + 1) + i
sm.from_pydata([(XZ[j, i, 0], Y[j, i], XZ[j, i, 1]) for j in range(NV + 1) for i in range(NU + 1)], [], [(ids(j, i), ids(j, i + 1), ids(j + 1, i + 1), ids(j + 1, i)) for j in range(NV) for i in range(NU)])
for p in sm.polygons: p.use_smooth = True
scarf = bpy.data.objects.new('scarf', sm); bpy.context.scene.collection.objects.link(scarf)
for n in ('Head', 'Neck', 'Spine2'): scarf.vertex_groups.new(name=want.get(n) or 'mixamorig:' + n)
follow(scarf)
# its picture goes where the old sheet has room now: nothing but the head uses it
used = np.zeros((S, S), np.uint8)
for p in old.data.polygons: cv2.fillPoly(used, [np.array([((old.data.uv_layers[0].data[i].uv.x - .5) * 2 * S, (old.data.uv_layers[0].data[i].uv.y % 1) * S) for i in p.loop_indices]).round().astype(np.int32)], 1)
free = cv2.erode(np.pad(1 - cv2.dilate(used, np.ones((9, 9))), 1)[1:-1, 1:-1], np.ones((PH + 8, PW + 8)), borderType=cv2.BORDER_CONSTANT, borderValue=0); spot = np.argwhere(free); assert len(spot), 'no room for the bandana'
cy, cx = spot[0]; y0, x0 = cy - PH // 2, cx - PW // 2; pad = cv2.copyMakeBorder(scarfPic, 4, 4, 4, 4, cv2.BORDER_REPLICATE); T[y0 - 4:y0 + PH + 4, x0 - 4:x0 + PW + 4] = pad; TN[y0 - 4:y0 + PH + 4, x0 - 4:x0 + PW + 4] = (.5, .5, 1)
ul = sm.uv_layers.new(name='UVMap').data
for l in sm.loops: j, i = divmod(l.vertex_index, NU + 1); t = .02 + .98 * j / NV; ul[l.index].uv = (((x0 + i / NU * PW) / S) * .5 + .5, (y0 + t * PH) / S)

# ---- a neck under his jaw, down into the hood: the two cuts do not meet by themselves ----
tone = None; th, ts, tv = hue_sat(T0); tone = np.median(T0[(th > 8) & (th < 32) & (ts > .22) & (ts < .55) & (tv > .5)], 0); print('his skin', tone)
free[max(0, cy - PH):cy + PH, max(0, cx - PW):cx + PW] = 0; ny, nx = np.argwhere(free)[0]; T[ny - 20:ny + 20, nx - 20:nx + 20] = tone; TN[ny - 20:ny + 20, nx - 20:nx + 20] = (.5, .5, 1)
NS = 20
nm = bpy.data.meshes.new('neck'); nm.from_pydata([(rx * np.cos(a), yc + ry * np.sin(a), z) for z, rx, ry, yc in RING for a in np.linspace(0, 2 * np.pi, NS, endpoint=False)], [], [(j * NS + i, j * NS + (i + 1) % NS, (j + 1) * NS + (i + 1) % NS, (j + 1) * NS + i) for j in range(len(RING) - 1) for i in range(NS)])
for p in nm.polygons: p.use_smooth = True
neck = bpy.data.objects.new('neck', nm); bpy.context.scene.collection.objects.link(neck); nl = nm.uv_layers.new(name='UVMap').data
for l in nm.loops: nl[l.index].uv = ((nx / S) * .5 + .5, ny / S)
for n in ('Head', 'Neck', 'Spine2'): neck.vertex_groups.new(name=want.get(n) or 'mixamorig:' + n)
follow(neck)

# ---- colors: his orange, his skin on the hands and neck, dark denim, white shoes ----
h, s, v = hue_sat(B); L = luma(B); sweater = (h < 30) & (s > .55) & (v > .22)
me = body.data; uv = me.uv_layers[0].data; zone = np.zeros((S, S), np.uint8); co = [v.co for v in me.vertices]
for loose in (3, 0):
  for p in me.polygons:
    q = np.array([uv[i].uv for i in p.loop_indices]) * (2 * S, S); c = np.mean([co[i] for i in p.vertices], 0); k = 1 if abs(c[0]) > .60 or c[2] > 1.40 else 3 if c[2] < .085 else 2 if c[2] < .98 else 0
    a, b = np.floor(q.min(0)).astype(int) - 2, np.ceil(q.max(0)).astype(int) + 3; a = np.maximum(a, 0); b = np.minimum(b, S); X, Y = np.meshgrid(np.arange(a[0], b[0]), np.arange(a[1], b[1])); e = q - np.roll(q, 1, 0); g1, g2 = q[1] - q[0], q[2] - q[0]; ar = g1[0] * g2[1] - g1[1] * g2[0]
    if abs(ar) < 1e-9: continue
    ok = np.ones(X.shape, bool)
    for i in range(3): n = e[i] * np.sign(ar); ok &= (n[0] * (Y + .5 - q[i - 1][1]) - n[1] * (X + .5 - q[i - 1][0])) / max(np.hypot(*n), 1e-6) > -loose
    zone[Y[ok], X[ok]] = k
C = B.copy()
def dye(m, c, strength=1): r = L[m] / np.median(L[m]); C[m] = np.clip(c * (1 + (r - 1) * strength)[:, None], 0, 1)
th, ts, tv = hue_sat(T0); mine = (ts > .6) & (th > 8) & (th < 28) & (tv > .6); orange = np.median(T0[mine], 0); print('his orange', orange); dye(sweater, orange, 1.0)
skin = (zone == 1) & ~sweater & (L > .25); dye(skin, tone)
dye((zone == 2) & ~sweater, JEANS, .9); shoe = (zone == 3) & ~sweater; C[shoe] = .80 + .14 * np.clip((L[shoe] - np.median(L[shoe])) / .5, -.6, 1)[:, None]
def sheet(a, b, name):
    im = bpy.data.images.new(name, 2 * S, S); im.colorspace_settings.name = 'Non-Color'; p = np.ones((S, 2 * S, 4), np.float32); p[:, :S, :3] = a; p[:, S:, :3] = b; im.pixels[:] = p.ravel()
    im.file_format = 'JPEG'; im.filepath_raw = f"{OUT}/{name}.jpg"; bpy.context.scene.render.image_settings.quality = 92; im.save(quality=92)
os.makedirs(OUT, exist_ok=True); sheet(C, T, 'player_basecolor'); sheet(BN, TN, 'player_normal')

# ---- one mesh, one material, on the new body's bones ----
mat = bpy.data.materials.new('BakedMaterial')
for o in (body, old, scarf, neck): o.data.materials.clear(); o.data.materials.append(mat)
bpy.ops.object.select_all(action='DESELECT'); old.parent = None; old.modifiers.clear(); old.select_set(True); scarf.select_set(True); neck.select_set(True); body.select_set(True); bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
bpy.data.objects.remove(arm2); body.name = body.data.name = 'TARGET'; arm.name = 'Armature'
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); body.select_set(True); bpy.context.view_layer.objects.active = arm
print('player', len(body.data.vertices), 'vertices', sum(len(p.vertices) - 2 for p in body.data.polygons), 'triangles')
bpy.ops.export_scene.fbx(filepath=f"{OUT}/player.fbx", use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', mesh_smooth_type='OFF')
