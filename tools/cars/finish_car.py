#!/usr/bin/env python3
"""A car finished (Matthew, Dec 29: "take every vehicle and clean it up to look as real as your code will allow"): its body gets a
sheet of its own, one place for every face, with its colors cleaned of blotches, the shade of its seams, sills and underside baked in,
road dirt low down, and a second sheet that says what shines: lacquer, chrome, lamps, dull trim. Its normals are evened out so that a
reflection runs over a panel without breaking. The far model is made anew from the finished near one,
and shares its sheet.
  python3 tools/cars/finish_car.py coupe [more kinds]      (from the project's root; run once on the files as git has them)
Writes over V2/<kind>.glb and LOD1, V2/<kind>_body*.jpg, and adds <kind>_gloss.png (red metal, alpha smoothness)."""
import bpy, bmesh, sys, os, json, math, struct, numpy as np, cv2
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
M, T = 'Assets/Art/Models/Cars/V2/', 'Assets/Art/Textures/Cars/V2/'; SIZE, OUT = 2048, os.environ.get('CAR_OUT')
COLORS = dict(black=(22, 22, 24), white=(225, 225, 220), silver=(150, 155, 160), maroon=(96, 22, 34), navy=(30, 44, 92), tan=(176, 150, 104), green=(28, 72, 50), red=(150, 28, 28), purple=(64, 34, 96), teal=(30, 90, 94), gold=(176, 138, 46), blue=(36, 70, 140))
# the paint in each sheet, how near a color must point the same way and how bright it may be against it (tools/car_paint.mjs), and its other paints
CARS = {
    'sedan-clean': ((34, 64, 72), .975, (.35, 1.8), 'black silver maroon white'), 'sedan': ((116, 138, 138), .992, (.7, 1.45), 'navy tan green red'), 'coupe': ((56, 56, 82), .988, (.72, 1.6), 'red silver white green'),
    'lowrider': ((104, 16, 40), .95, (.3, 2.), 'purple teal black gold'), 'pickup': ((164, 72, 72), .975, (.35, 1.6), 'blue white green tan'), 'suv': ((24, 56, 40), .972, (.35, 2.2), 'black navy maroon silver'),
    'hatchback': ((58, 92, 102), .985, (.55, 1.6), ''), 'minivan': ((98, 16, 32), .95, (.35, 2.), ''), 'van': ((232, 229, 220), .995, (.8, 1.2), ''), 'taxi': ((236, 186, 92), .985, (.6, 1.3), ''), 'police': None, 'luxury-sedan': None, 'limo': None, 'ambulance': None,
    'city-bus': ((62, 146, 224), .985, (.7, 1.3), ''), 'school-bus': None, 'dump-truck': None, 'fire-engine': None, 'garbage-truck': None, 'ice-cream-truck': None, 'armored-truck': None, 'swat-van': None, 'semi-tractor': None, 'tow-truck': None}
D = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}; N = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

def load(f):
    """Every piece of a glb: node, its place, material, corners. Read as it is, so names and order stay."""
    b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); b = b[28 + n:]
    def acc(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = np.dtype(D[a['componentType']]); k = N[a['type']]; return np.ndarray((a['count'], k), t, b, v.get('byteOffset', 0) + a.get('byteOffset', 0), (v.get('byteStride', t.itemsize * k), t.itemsize)).copy()
    out = []
    for mi, m in enumerate(j['meshes']):
        for pi, p in enumerate(m['primitives']):
            at = p['attributes']; P = acc(at['POSITION']); out.append(dict(mesh=mi, prim=pi, mat=j['materials'][p['material']]['name'], P=P, N=acc(at['NORMAL']), U=acc(at['TEXCOORD_0']) if 'TEXCOORD_0' in at else np.zeros((len(P), 2), np.float32), I=acc(p['indices']).reshape(-1, 3).astype(int)))
    return j, out

def save(f, j, parts):
    """The same file with its pieces written anew."""
    j = json.loads(json.dumps(j)); out = b''; views, accs = [], []
    def put(a, kind, comp, target):
        nonlocal out; d = a.tobytes(); views.append(dict(buffer=0, byteOffset=len(out), byteLength=len(d), target=target)); out += d + b'\0' * (-len(d) % 4); x = dict(bufferView=len(views) - 1, componentType=comp, count=a.shape[0] if kind != 'SCALAR' else a.size, type=kind)
        if kind == 'VEC3': x['min'], x['max'] = a.min(0).tolist(), a.max(0).tolist()
        accs.append(x); return len(accs) - 1
    for q in parts:
        p = j['meshes'][q['mesh']]['primitives'][q['prim']]; p['attributes'] = dict(POSITION=put(q['P'].astype('<f4'), 'VEC3', 5126, 34962), NORMAL=put(q['N'].astype('<f4'), 'VEC3', 5126, 34962), TEXCOORD_0=put(q['U'].astype('<f4'), 'VEC2', 5126, 34962)); wide = len(q['P']) > 65535; p['indices'] = put(q['I'].reshape(-1).astype('<u4' if wide else '<u2'), 'SCALAR', 5125 if wide else 5123, 34963)
    j['bufferViews'], j['accessors'], j['buffers'] = views, accs, [dict(byteLength=len(out))]; [j.pop(k, None) for k in ('images', 'textures', 'samplers')]
    for m in j['materials']: m.pop('normalTexture', None); m.get('pbrMetallicRoughness', {}).pop('baseColorTexture', None); m.get('pbrMetallicRoughness', {}).pop('metallicRoughnessTexture', None)
    h = json.dumps(j, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4); open(f, 'wb').write(struct.pack('<III', 0x46546C67, 2, 20 + len(h) + 8 + len(out)) + struct.pack('<II', len(h), 0x4E4F534A) + h + struct.pack('<II', len(out), 0x004E4942) + out)

KEEP = ('sedan-clean', 'minivan', 'ambulance')      # rebuilt by hand before (clean_cars.py): their curves are right already
def slivers(j, parts, kind):
    """Faces thinner than a dot of the sheet have no color there: they showed as black dots along the panels. Each wears what the face at its
    long side wears, right there. A drawn gap or a trim line is wider than that."""
    thin = .0015 if kind in KEEP else .004; todo = [q for q in parts if painted(q['mat'])]; T = [q['I'] for q in todo]; P = np.concatenate([(q['P'] * offset(j, q['mesh'])[1] + offset(j, q['mesh'])[0])[i] for q, i in zip(todo, T)]); N_ = np.concatenate([q['N'][i] for q, i in zip(todo, T)]); U = np.concatenate([q['U'][i] for q, i in zip(todo, T)])
    e = np.stack([np.linalg.norm(P[:, a] - P[:, b], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))], 1); wide = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) / (e.max(1) + 1e-9); ok = wide >= thin; _, at = np.unique(np.round(P, 4).reshape(-1, 3), axis=0, return_inverse=True); at = at.reshape(-1, 3); edge = {}
    for f in range(len(at)):
        for a, b in ((0, 1), (1, 2), (2, 0)): edge.setdefault((min(at[f, a], at[f, b]), max(at[f, a], at[f, b])), []).append(f)
    left = [f for f in np.nonzero(~ok)[0] if len(set(at[f])) == 3]; n = len(left)
    for _ in range(12):
        rest = []; now = []
        for f in left:
            found = False
            for k in np.argsort(-e[f])[:2]:
                a, b = ((0, 1), (1, 2), (2, 0))[k]; c = 3 - a - b; g = [x for x in edge[(min(at[f, a], at[f, b]), max(at[f, a], at[f, b]))] if ok[x]]
                if not g: continue
                g = max(g, key=lambda x: wide[x]); ia, ib = list(at[g]).index(at[f, a]), list(at[g]).index(at[f, b]); d = P[f, b] - P[f, a]; t = float(np.clip((P[f, c] - P[f, a]) @ d / (d @ d + 1e-12), 0, 1)); mid = U[g].mean(0)
                for X in (U, N_): xa, xb = X[g, ia].copy(), X[g, ib].copy(); X[f, a], X[f, b], X[f, c] = xa, xb, xa * (1 - t) + xb * t
                U[f] += (mid - U[f]) * .04; now.append(f); found = True; break
            if not found: rest.append(f)
        ok[now] = True; left = rest
        if not now: break
    k = 0
    for q, i in zip(todo, T):
        m = len(i); C = np.concatenate([q['P'][i], N_[k:k + m], U[k:k + m]], -1).reshape(-1, 8); k += m; Z, inv = np.unique(np.round(C, 5), axis=0, return_inverse=True); q.update(P=Z[:, :3], N=Z[:, 3:6], U=Z[:, 6:8], I=inv.reshape(-1, 3))
    print(kind, 'slivers', n, 'left', len(left))

painted = lambda m: not any(k in m for k in ('glass', 'wheel', 'decal', 'tire'))

def offset(j, mesh):
    for n in j['nodes']:
        if n.get('mesh') == mesh: assert not any(k in n for k in ('rotation', 'matrix')), 'a turned node'; return np.array(n.get('translation', [0, 0, 0]), np.float32), np.array(n.get('scale', [1, 1, 1]), np.float32)

def mesh_of(name, j, parts, fine=False):
    """The painted pieces as one Blender mesh, corners joined where they meet. Each face remembers its piece."""
    V, F, U, W, R = [], [], [], [], []; n = 0
    for k, q in enumerate(parts):
        t, s = offset(j, q['mesh']); P = q['P'] * s + t; V.append(P); F.append(q['I'] + n); U.append(q['U'][q['I']]); R.append(q['N'][q['I']]); W += [k] * len(q['I']); n += len(P)
    V, F, U, R = np.concatenate(V), np.concatenate(F), np.concatenate(U), np.concatenate(R); key, first, inv = np.unique(np.round(V, 4), axis=0, return_index=True, return_inverse=True); F2 = inv.reshape(-1)[F]
    good = (F2[:, 0] != F2[:, 1]) & (F2[:, 1] != F2[:, 2]) & (F2[:, 0] != F2[:, 2]); _, uniq = np.unique(np.sort(F2, 1), axis=0, return_index=True); keep = np.zeros(len(F2), bool); keep[uniq] = True; good &= keep; F2, U, W, R = F2[good], U[good], np.array(W)[good], R[good]; X = V[first]
    me = bpy.data.meshes.new(name); me.from_pydata(np.stack([X[:, 0], -X[:, 2], X[:, 1]], 1).tolist(), [], F2.tolist()); u = me.uv_layers.new(name='old'); assert len(me.polygons) == len(F2); u.data.foreach_set('uv', np.stack([U[..., 0], 1 - U[..., 1]], -1).astype(np.float32).ravel()); a = me.attributes.new('piece', 'INT', 'FACE'); a.data.foreach_set('value', W.astype(np.int32))
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); R = R.reshape(-1, 3); R = R / np.maximum(1e-6, np.linalg.norm(R, axis=1, keepdims=True)); h = me.attributes.new('had', 'FLOAT_VECTOR', 'CORNER'); h.data.foreach_set('vector', np.stack([R[:, 0], -R[:, 2], R[:, 1]], 1).astype(np.float32).ravel()); stitch(o, .0005 if fine else .0022); return o

def stitch(o, near):
    """Where a corner lies on another panel's long edge and is not joined to it, a hairline gap shows as dots. The edge gets a corner there too."""
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); done = 0
    for _ in range(4):
        rim = [e for e in bm.edges if len(e.link_faces) == 1]; vs = list({v for e in rim for v in e.verts}); tree = KDTree(len(vs)); [tree.insert(v.co, i) for i, v in enumerate(vs)]; tree.balance(); join = {}; used = set()
        for e in rim:
            a, b = e.verts; d = b.co - a.co; L = d.length
            if L < .01: continue
            hit = None
            for co, i, _q in tree.find_range((a.co + b.co) / 2, L / 2 + .002):
                v = vs[i]
                if v is a or v is b or v in used: continue
                t = (co - a.co).dot(d) / (L * L)
                if .004 / L < t < 1 - .004 / L and (co - a.co - d * t).length < near and not any(f in e.link_faces for f in v.link_faces): hit = (v, t); break
            if hit: n = bmesh.utils.edge_split(e, a, hit[1])[1]; n.co = hit[0].co; join[n] = hit[0]; used.add(hit[0]); done += 1
        if not join: break
        bmesh.ops.weld_verts(bm, targetmap=join); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(me); bm.free(); print(o.name, 'stitched', done)

def as_was(o):
    me = o.data; R = np.empty(len(me.loops) * 3, np.float32); me.attributes['had'].data.foreach_get('vector', R); R = R.reshape(-1, 3); R = R / np.maximum(1e-6, np.linalg.norm(R, axis=1, keepdims=True)); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.normals_split_custom_set(R.tolist())

def outward(o):
    """Some panels of the trucks face into the truck: baked so, they are black. A face that sees the sky only from behind is turned round."""
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); tree = BVHTree.FromBMesh(bm); rays = np.random.default_rng(5).normal(size=(14, 3)); rays[:, 2] = np.abs(rays[:, 2]) * .7 - .05; rays /= np.linalg.norm(rays, axis=1, keepdims=True); turned, double = [], []
    for f in bm.faces:
        n, front, behind = f.normal, 0, 0; a, b, c = [v.co for v in f.verts]; spots = [(a + b + c) / 3] + ([a * .7 + b * .15 + c * .15, a * .15 + b * .7 + c * .15, a * .15 + b * .15 + c * .7, a * .45 + b * .45 + c * .1, a * .1 + b * .45 + c * .45] if f.calc_area() > .002 else [])
        for q in spots:
            for d in rays:
                k = n.dot(d)
                if abs(k) < .12: continue
                if tree.ray_cast(q + n * (.004 if k > 0 else -.004), Vector(d))[0] is None: front += k > 0; behind += k < 0
        if behind >= 2 * len(spots) ** .5 and behind > front * 1.6 + 1:
            # often it lies on a second sheet that faces the right way: then the two flicker, and this one goes
            twin = sum(any(k != f.index and abs(m.dot(n)) > .97 for _, m, k, _ in tree.find_nearest_range(q, .004)) for q in spots); (double if twin >= len(spots) - 1 else turned).append(f)
    for f in turned: f.normal_flip()
    bmesh.ops.delete(bm, geom=double, context='FACES_ONLY'); bm.to_mesh(me); bm.free(); print(o.name, 'turned', len(turned), 'doubled', len(double))

def even(o):
    """Smooth over a panel, sharp at an edge, big faces leading: what a reflection needs."""
    me = o.data; me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); bm = bmesh.new(); bm.from_mesh(me)
    for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(math.pi) < math.radians(34)
    bm.to_mesh(me); bm.free(); m = o.modifiers.new('w', 'WEIGHTED_NORMAL'); m.keep_sharp = True; m.weight = 60; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier='w')

def finish(kind):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.use_denoising = False
    def tidy(parts):
        """The sedan: a black fin stood beside its back window, between the pillar and the glass. It is the pillar's paint now."""
        panes = [q for q in parts if 'glass' in q['mat']]; near = np.concatenate([(q['P'][q['I']][None] * np.random.default_rng(1).dirichlet((1, 1, 1), 60)[:, None, :, None]).sum(2).reshape(-1, 3)[np.repeat((np.abs(q['N'][q['I']][:, :, 0].mean(1)) > .6)[None], 60, 0).ravel()] for q in panes]) if kind == 'sedan-clean' else None
        for q in parts:
            if kind != 'sedan-clean' or q['mat'] != 'body': continue
            c = q['P'][q['I']]; mid = c.mean(1); f = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0]); f /= np.linalg.norm(f, axis=1, keepdims=True) + 1e-9; cell = (q['U'][q['I']].mean(1) * 8).astype(int); fin = (np.abs(mid[:, 0]) > .55) & (mid[:, 2] < -.85) & (mid[:, 2] > -1.85) & (mid[:, 1] > 1.0) & (np.abs(f[:, 0]) > .55) & (cell[:, 1] == 0) & (cell[:, 0] >= 1) & (cell[:, 0] <= 3)
            for i in np.nonzero(fin)[0]: fin[i] = np.linalg.norm(near - mid[i], axis=1).min() > 0.055      # the trim round the side window stays
            for k in ('P', 'N', 'U'): q[k] = q[k][q['I']].reshape(-1, q[k].shape[1])
            q['I'] = np.arange(len(q['P'])).reshape(-1, 3); q['U'][np.repeat(fin, 3)] = .5 / 8; print('fin faces', int(fin.sum()))
        return parts
    files = [f'{M}{kind}.glb', f'{M}LOD1/{kind}.glb']; models = [load(f) for f in files]; [tidy(ps) for _, ps in models]; obs = [mesh_of(f'lod{i}', j, [q for q in parts if painted(q['mat'])], kind in KEEP) for i, (j, parts) in enumerate(models[:1])]; [(as_was if kind in KEEP else lambda o: (outward(o), even(o)))(o) for o in obs]
    for o in obs: o.data.uv_layers.new(name='sheet'); o.data.uv_layers.active = o.data.uv_layers['sheet']; o.select_set(True)
    # a place for every face; the far model's at half the size
    for i, o in enumerate(obs):
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0, scale_to_bounds=False); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
        me = o.data; U = np.empty(len(me.loops) * 2, np.float32); me.uv_layers['sheet'].data.foreach_get('uv', U); U = U.reshape(-1, 2); P = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); vi = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', vi); tp, tu = P[vi].reshape(-1, 3, 3), U.reshape(-1, 3, 2)
        a3 = np.linalg.norm(np.cross(tp[:, 1] - tp[:, 0], tp[:, 2] - tp[:, 0]), axis=1).sum(); e, f = tu[:, 1] - tu[:, 0], tu[:, 2] - tu[:, 0]; a2 = np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]).sum(); U *= math.sqrt(a3 / a2) * (1 if i == 0 else 0.32) * 0.05
        # what nobody looks at gets less of the sheet: the underside, the insides of the arches and the bumpers (rays out from it hit the car or the road)
        tree = BVHTree.FromPolygons([Vector(v) for v in P], [tuple(t) for t in vi.reshape(-1, 3)]); nrm = np.cross(tp[:, 1] - tp[:, 0], tp[:, 2] - tp[:, 0]); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-12; mid = tp.mean(1); rays = np.random.default_rng(3).normal(size=(12, 3)); rays[:, 2] = np.abs(rays[:, 2]) * .6 - .05; rays /= np.linalg.norm(rays, axis=1, keepdims=True); seen = np.zeros(len(mid))
        for d in rays:
            for k in np.nonzero(nrm @ d > 0.15)[0]:
                if tree.ray_cast(Vector(mid[k] + nrm[k] * .004), Vector(d))[0] is None: seen[k] += 1
        key = np.round(U, 6); _, inv = np.unique(np.concatenate([key, np.repeat(vi[:, None], 1, 1)], 1), axis=0, return_inverse=True); inv = inv.reshape(-1, 3); up = np.arange(inv.max() + 1)
        def top(k):
            while up[k] != k: up[k] = up[up[k]]; k = up[k]
            return k
        for a, b_, c in inv: up[top(a)] = top(b_); up[top(c)] = top(b_)
        isl = np.array([top(k) for k in inv[:, 0]]); _, isl = np.unique(isl, return_inverse=True); ar = np.linalg.norm(np.cross(tp[:, 1] - tp[:, 0], tp[:, 2] - tp[:, 0]), axis=1) + 1e-9; vis = np.bincount(isl, seen * ar) / np.bincount(isl, ar); size = np.where(vis > .35, 1., .3); U *= np.repeat(size[isl], 3)[:, None]; me.uv_layers['sheet'].data.foreach_set('uv', U.ravel())
    [o.select_set(True) for o in obs]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(shape_method='AABB', rotate=True, margin=0.0024, scale=True); bpy.ops.object.mode_set(mode='OBJECT')
    # the old picture, cleaned: paint is one color (its blotches were baked by hand light), lines and lamps as they were
    old = cv2.imread(f'{T}{kind}_body.jpg').astype(np.float32); img = bpy.data.images.new('old', old.shape[1], old.shape[0]); px = np.ones((*old.shape[:2], 4), np.float32); px[..., :3] = old[::-1, :, ::-1] / 255; img.colorspace_settings.name = 'Non-Color'; img.pixels.foreach_set(px.ravel()); img.pack()
    m = bpy.data.materials.new('m'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; em = nt.nodes.new('ShaderNodeEmission'); tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = img; uv = nt.nodes.new('ShaderNodeUVMap'); uv.uv_map = 'old'; nt.links.new(uv.outputs[0], tx.inputs[0]); nt.links.new(tx.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], nt.nodes['Material Output'].inputs[0]); tgt = nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active = tgt
    for o in obs: o.data.materials.append(m)
    ground = bpy.data.meshes.new('g'); ground.from_pydata([(-20, -20, 0), (20, -20, 0), (20, 20, 0), (-20, 20, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.objects.new('g', ground); sc.collection.objects.link(g)
    glass = [q for q in models[0][1] if not painted(q['mat']) and 'decal' not in q['mat']]; extra = mesh_of('rest', models[0][0], glass) if glass else None      # wheels and panes throw shade on the body too
    w = bpy.data.worlds.new('w'); sc.world = w; w.light_settings.distance = 0.55; bpy.ops.object.select_all(action='DESELECT')
    def bake(kind_, samples, by=1, margin=8):
        S = SIZE * by; im = bpy.data.images.new(kind_, S, S, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; tgt.image = im; sc.cycles.samples = samples; sc.render.bake.margin = margin * by; sc.render.bake.margin_type = 'EXTEND'
        for i, o in enumerate(obs):
            for k in obs: k.hide_render = k != o
            bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.bake(type=kind_, use_clear=i == 0, uv_layer='sheet')
        a = np.empty(S * S * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(S, S, 4)[::-1, :, :3].copy(); bpy.data.images.remove(im); return a
    color = bake('EMIT', 1, 2)[..., ::-1] * 255; shade = bake('AO', 40)[..., 0]
    # where each spot is on the car, for the dirt
    geo = nt.nodes.new('ShaderNodeNewGeometry'); nt.links.new(geo.outputs['Position'], em.inputs[0]); place = bake('EMIT', 1); H = place[..., 2]
    info = nt.nodes.new('ShaderNodeValue'); info.outputs[0].default_value = 1; nt.links.new(info.outputs[0], em.inputs[0]); who = np.round(bake('EMIT', 1, 1, 0)[..., 0]).astype(int)
    # and what no face uses takes the color of the closest one, so that nothing dark creeps in over an edge from afar
    _, label = cv2.distanceTransformWithLabels((who == 0).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL); spot = np.zeros(label.max() + 1, np.int64); used = np.nonzero((who > 0).ravel())[0]; spot[label.ravel()[used]] = used; fill = spot[label.ravel()]
    def whole(v):
        return v.reshape(SIZE * SIZE, -1)[fill].reshape(v.shape)
    shade = cv2.GaussianBlur(shade, (0, 0), 1.2)
    spec = CARS[kind]; lum = lambda c: c[..., 0] * .1 + c[..., 1] * .6 + c[..., 2] * .3
    if spec:
        p = np.array(spec[0][::-1], np.float32); cos = (color @ p) / (np.linalg.norm(color, axis=2) * np.linalg.norm(p) + 1e-3); l = lum(color) / lum(p); lo, hi = spec[2]; c0 = spec[1]
        paint = np.clip((cos - c0) / (1 - c0) * 3, 0, 1) * np.clip((l - lo) / (lo * .25), 0, 1) * np.clip((hi - l) / (hi * .15), 0, 1); paint = cv2.medianBlur((paint * 255).astype(np.uint8), 3).astype(np.float32) / 255
        # its edges, where it runs out into the trim: whatever still has the paint's tint, close to paint
        tint = p - lum(p); own = float(tint @ tint)
        if own > 150 and kind not in KEEP: left = np.clip((((color - lum(color)[..., None]) @ tint) / own / np.clip(l, .12, 2) - .22) / .3, 0, 1); paint = np.maximum(paint, left * cv2.dilate(paint, np.ones((25, 25))))
    else: p, paint = None, np.zeros(color.shape[:2], np.float32)
    # worked out at twice the size and taken down, so that a door's gap a few millimetres wide stays a clean line
    down = lambda a: cv2.resize(a, (SIZE, SIZE), interpolation=cv2.INTER_AREA); big = cv2.bilateralFilter(color.astype(np.float32), 5, 12, 3); held = down(big * (1 - paint[..., None])); median = np.median(color[paint > .6], 0) if (paint > .6).any() else p; paint = down(paint); smooth_ = down(big); color = down(color)
    n = cv2.resize(np.random.default_rng(7).random((SIZE // 24, SIZE // 24)).astype(np.float32), (SIZE, SIZE), interpolation=cv2.INTER_CUBIC) * .6 + cv2.resize(np.random.default_rng(8).random((SIZE // 6, SIZE // 6)).astype(np.float32), (SIZE, SIZE), interpolation=cv2.INTER_CUBIC) * .4
    dirt = np.clip((0.52 - H) / 0.40, 0, 1) ** 1.6 * (0.35 + 0.65 * n) * 0.55; dust = np.array((62, 74, 84), np.float32); dark = 0.10 + 0.90 * np.clip(shade * 1.06, 0, 1) ** 1.15
    def sheet(q):
        base = smooth_ if q is None else held + np.array(q, np.float32) * paint[..., None]
        return whole(np.clip((base * (1 - dirt[..., None]) + dust * dirt[..., None]) * dark[..., None], 0, 255).astype(np.uint8))
    # what shines: lacquer, bright metal and clear lamps, colored lamps; dark trim and dirt do not
    sat = (color.max(2) - color.min(2)) / (color.max(2) + 1); L = lum(color); metal = np.clip((L - 120) / 60, 0, 1) * np.clip((.16 - sat) / .08, 0, 1) * (1 - paint); lamp = np.clip((sat - .55) / .2, 0, 1) * np.clip((L - 45) / 30, 0, 1) * (1 - paint)
    if spec is None or (spec and L[paint > .5].size and lum(p) > 150 and np.ptp(p) < 25): metal[:] = 0
    gloss = 0.38 + 0.50 * np.maximum.reduce([paint, metal * .8, lamp]); gloss = np.where(paint + metal + lamp > 0.02, gloss, 0.38 if spec else 0.82 if kind in ('police', 'luxury-sedan', 'limo') else 0.38 + 0.44 * np.clip((L - 24) / 20, 0, 1))      # the black ones are lacquer all over; gloss = gloss * (1 - dirt * .9)
    metal = np.maximum(metal * .75, .24 * np.where(gloss > .7, 1, 0) * (1 - lamp)); metal, gloss = whole(metal), whole(gloss)      # lacquer mirrors a little more than plastic does
    where = OUT or T; os.makedirs(where, exist_ok=True); J = [cv2.IMWRITE_JPEG_QUALITY, 90]
    q0 = median
    cv2.imwrite(f'{where}{kind}_body.jpg', sheet(q0 if spec else None), J)
    if spec:
        for c in spec[3].split(): cv2.imwrite(f'{where}{kind}_body_{c}.jpg', sheet(COLORS[c][::-1]), J)
    g8 = lambda a: np.clip(a * 255, 0, 255).astype(np.uint8); z = np.zeros_like(gloss); cv2.imwrite(f'{where}{kind}_gloss.png', cv2.resize(np.dstack([g8(z), g8(z), g8(metal), g8(gloss)]), (1024, 1024), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    # the far model: the near one with about as many faces as the old far one had, its small hidden pieces gone first
    many = sum(len(q['I']) for q in models[1][1] if painted(q['mat'])); f = obs[0].copy(); f.data = obs[0].data.copy(); sc.collection.objects.link(f); bpy.ops.object.select_all(action='DESELECT'); f.select_set(True); bpy.context.view_layer.objects.active = f
    f.data.normals_split_custom_set([(0, 0, 0)] * len(f.data.loops)); d = f.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, max(.42, many / len(f.data.polygons))); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); even(f); obs.append(f)
    names = lambda ps: [q['mat'] for q in ps if painted(q['mat'])]; assert names(models[0][1]) == names(models[1][1]), (names(models[0][1]), names(models[1][1]))
    # back into the files, each piece where it was
    for i, (j, parts) in enumerate(models):
        me = obs[i].data; nl = len(me.loops); P = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); vi = np.empty(nl, np.int32); me.loops.foreach_get('vertex_index', vi); Q = np.array([c.vector for c in me.corner_normals], np.float32); U = np.empty(nl * 2, np.float32); me.uv_layers['sheet'].data.foreach_get('uv', U); U = U.reshape(-1, 2); W = np.empty(len(me.polygons), np.int32); me.attributes['piece'].data.foreach_get('value', W)
        X = np.concatenate([P[vi][:, [0, 2, 1]] * [1, 1, -1], Q[:, [0, 2, 1]] * [1, 1, -1], U[:, :1], 1 - U[:, 1:]], 1).reshape(-1, 3, 8); k = 0
        for q in parts:
            if not painted(q['mat']): continue
            t, s = offset(j, q['mesh']); Y = X[W == k].reshape(-1, 8); k += 1; Y[:, :3] = (Y[:, :3] - t) / s; Z, inv = np.unique(np.round(Y, 5), axis=0, return_inverse=True); q.update(P=Z[:, :3], N=Z[:, 3:6], U=Z[:, 6:8], I=inv.reshape(-1, 3))
        slivers(j, parts, kind)
        if i:      # lamps, stripes and lettering stay whole from afar
            for q, w_ in zip([q for q in parts if painted(q['mat'])], [q for q in models[0][1] if painted(q['mat'])]):
                if any(x in q['mat'] for x in ('light', 'marking')): (t, s), (t0, s0) = offset(j, q['mesh']), offset(models[0][0], w_['mesh']); q.update(P=((w_['P'] * s0 + t0) - t) / s, N=w_['N'], U=w_['U'], I=w_['I'])
        f = files[i] if not OUT else f'{OUT}{kind}{"" if i == 0 else "-lod1"}.glb'; save(f, j, parts); print(kind, i, 'corners', sum(len(q['P']) for q in parts), 'faces', sum(len(q['I']) for q in parts), 'paint', round(float((paint > .5).mean()), 3), flush=True)

if __name__ == '__main__':
    for k in sys.argv[1:]:
        if k.startswith('+'):       # only the last step, on a car that is finished already
            for f in (f'{M}{k[1:]}.glb', f'{M}LOD1/{k[1:]}.glb'): j, ps = load(f); slivers(j, ps, k[1:]); save(f, j, ps)
        else: finish(k)
