#!/usr/bin/env python3
"""The supercars and luxury cars (Matthew, Dec 30, branch asset-handoff/supercars-luxury), made from his untouched models. In those,
all of a car shares one picture whose pieces touch, so any smaller copy of it ran one piece's color into the next (red and black
shards round the arches and the roof). Here each body gets its picture packed anew with room between the pieces, the windows are cut
out along straight traced lines, and one clean wheel stands at all four corners (two cars had wheels grown into the body).
  python3 tools/cars/exotic_cars.py HANDOFF_DIR [kind ...]      (from the project's root; HANDOFF_DIR is that branch's cars folder)
Writes Models/Cars/V2/<kind>.glb, its LOD1, and Textures/Cars/V2/<kind>_body.jpg, _gloss.png (red metal, alpha smoothness), _normal.jpg, _wheel.jpg, _wheel_gloss.png."""
import bpy, sys, os, io, json, struct, math, numpy as np, cv2
from PIL import Image
from shapely.geometry import Polygon
from shapely import constrained_delaunay_triangles
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
M, T = 'Assets/Art/Models/Cars/V2/', 'Assets/Art/Textures/Cars/V2/'
LEN = {'supercar-wedge': 4.55, 'supercar-gt': 4.70, 'supercar-hyper': 4.65, 'luxury-coupe': 4.95, 'luxury-convertible': 5.05, 'luxury-suv': 5.15}
both = lambda half: half + [(-x, y) for x, y in reversed(half) if x]      # a pane seen from ahead or behind, given as its right half from the top middle to the bottom middle
# windows: (z, y) seen from the side, (x, y) seen from ahead and from behind, in meters; and how far out a side window can lie (past it is the mirror)
PANES = {
    'supercar-wedge': (9, [[(-.33, .80), (-.33, .965), (.1, .965), (.22, .94), (.38, .86), (.56, .75), (.3, .752), (.05, .768)]], [(0, 1.015), (.42, 1.005), (.50, .985), (.63, .752), (0, .748)], [(0, 1.02), (.26, 1.018), (.385, .78), (0, .782)]),
    'supercar-gt': (.79, [[(-1.02, 1.02), (-.97, 1.05), (-.8, 1.10), (-.69, 1.13), (-.625, .952), (-.72, .967), (-.9, .997)], [(-.60, .947), (-.66, 1.137), (-.5, 1.155), (-.3, 1.163), (-.1, 1.148), (.1, 1.098), (.25, 1.04), (.4, .98), (.5, .922), (0, .92), (-.3, .932)]],
                    [(0, 1.203), (.3, 1.196), (.50, 1.184), (.55, 1.17), (.66, .98), (.70, .902), (.4, .905), (0, .906)], [(0, 1.196), (.3, 1.188), (.54, 1.163), (.553, 1.08), (.55, 1.02), (.53, .985), (.50, .966), (.4, .961), (0, .967)]),
    'supercar-hyper': (9, [[(-.30, .862), (-.34, .982), (-.2, 1.006), (0, 1.02), (.2, 1.02), (.27, .995), (.4, .91), (.52, .818), (.56, .787), (.3, .786), (.1, .799), (-.1, .824)]], [(0, 1.048), (.3, 1.042), (.54, 1.01), (.65, .792), (.5, .768), (.3, .75), (0, .745)], None),
    'luxury-coupe': (.85, [[(-1.12, 1.056), (-1.09, 1.097), (-1.0, 1.18), (-.85, 1.225), (-.70, 1.25), (-.677, 1.252), (-.655, 1.022), (-.9, 1.028), (-1.1, 1.046)], [(-.645, 1.02), (-.665, 1.255), (-.5, 1.275), (-.3, 1.283), (-.1, 1.275), (.05, 1.245), (.2, 1.185), (.35, 1.105), (.5, 1.018), (.52, 1.008), (0, 1.013)]],
                     [(0, 1.322), (.25, 1.317), (.5, 1.302), (.62, 1.278), (.68, 1.13), (.728, 1.008), (.4, 1.012), (0, 1.017)], [(0, 1.317), (.3, 1.302), (.53, 1.273), (.555, 1.25), (.565, 1.2), (.54, 1.07), (.51, 1.048), (.3, 1.046), (0, 1.048)]),
    'luxury-convertible': (9, [], [(0, 1.372), (.3, 1.367), (.55, 1.352), (.62, 1.332), (.745, 1.05), (.3, 1.063), (0, 1.068)], None),
    'luxury-suv': (.89, [[(-1.92, 1.275), (-1.9, 1.253), (-1.25, 1.248), (-1.135, 1.635), (-1.4, 1.617), (-1.68, 1.583), (-1.79, 1.47)], [(-1.215, 1.243), (-1.10, 1.642), (-.275, 1.647), (-.245, 1.24)], [(-.085, 1.64), (0, 1.23), (.5, 1.22), (.90, 1.205), (.75, 1.352), (.6, 1.452), (.45, 1.542), (.3, 1.598), (.15, 1.628)]],
                   [(0, 1.643), (.5, 1.637), (.63, 1.622), (.76, 1.243), (0, 1.24)], [(0, 1.577), (.6, 1.567), (.645, 1.54), (.685, 1.27), (.67, 1.243), (0, 1.239)]),
}
# how far back and forward the windshield and the back window reach, so that a cut finds nothing else at that height; and the lettering that goes (x, y at the tail, and how wide around it to take the color from)
REACH = {'supercar-wedge': ((.1, 1.35), (-2.1, -.4)), 'supercar-gt': ((0, 1.1), (-1.9, -.75)), 'supercar-hyper': ((.25, 1.3), None), 'luxury-coupe': ((.1, 1.05), (-2.05, -.95)), 'luxury-convertible': ((.12, 1.1), None), 'luxury-suv': ((.35, 1.35), (-2.58, -1.95))}
BLANK = {'luxury-convertible': ((-.275, .265, .740, .858), 0), 'luxury-coupe': ((-.045, .055, .71, .79), .09)}
D, K = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}, {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

def read(f):
    b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); b = b[28 + n:]
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = np.dtype(D[a['componentType']]); k = K[a['type']]; return np.ndarray((a['count'], k), t, b, v.get('byteOffset', 0) + a.get('byteOffset', 0), (v.get('byteStride', t.itemsize * k), t.itemsize)).copy()
    return j, b, acc

def raw(folder, kind):
    """The untouched model in the game's space (x right, y up, z the nose, meters) and its pictures."""
    j, b, acc = read(f'{folder}/{kind}/{kind}-meshy-raw.glb'); p = j['meshes'][0]['primitives'][0]; A = p['attributes']; mat = j['materials'][0]['pbrMetallicRoughness']; bump = j['materials'][0]['normalTexture']
    turn = lambda X: np.stack([X[:, 2], X[:, 1], -X[:, 0]], 1).astype(float); P, N = turn(acc(A['POSITION'])), turn(acc(A['NORMAL'])); P *= LEN[kind] / np.ptp(P[:, 2]); P -= [(P[:, 0].max() + P[:, 0].min()) / 2, P[:, 1].min(), (P[:, 2].max() + P[:, 2].min()) / 2]
    def pic(t): v = j['bufferViews'][j['images'][j['textures'][t['index']]['source']]['bufferView']]; o = v.get('byteOffset', 0); return np.array(Image.open(io.BytesIO(b[o:o + v['byteLength']])).convert('RGB'))
    return np.concatenate([P, N, acc(A['TEXCOORD_0'])], 1)[acc(p['indices']).reshape(-1, 3).astype(int)], pic(mat['baseColorTexture']), pic(mat['metallicRoughnessTexture']), pic(bump)

def shells(S):
    _, i = np.unique(np.round(S[:, :, :3].reshape(-1, 3), 4), axis=0, return_inverse=True); i = i.reshape(-1, 3); n = i.max() + 1
    _, l = connected_components(coo_matrix((np.ones(len(i) * 2), (np.r_[i[:, 0], i[:, 1]], np.r_[i[:, 1], i[:, 2]])), (n, n)), False); return l[i[:, 0]]

def split_wheels(folder, kind, S):
    """Which faces are wheels, and one whole wheel to use at every corner."""
    j, b, acc = read(f'{folder}/{kind}/{kind}-current.glb'); lab = np.full(len(S), -1); mid = S[:, :, :3].mean(1); hubs = []
    body = [i for i, n in enumerate(j['nodes']) if n.get('name') == 'body'][0]; near = {}
    for i, n in enumerate(j['nodes']):
        if 'mesh' not in n or 'glass' in n.get('name', ''): continue
        p = j['meshes'][n['mesh']]['primitives'][0]; Q = acc(p['attributes']['POSITION'])[acc(p['indices']).reshape(-1, 3).astype(int)] + np.array(n.get('translation', [0, 0, 0])); near[i] = cKDTree(Q.mean(1)).query(mid)[0]
        if i != body: hubs.append((i, np.array(n['translation'], float)))
    best = np.array([near[i] for i in near]).argmin(0); order = list(near); r = np.zeros(len(S))
    for k, (i, h) in enumerate(hubs): lab[(np.array(order)[best] == i)] = k
    sh = shells(S); out = []
    for k, (i, h) in enumerate(hubs):
        w = S[lab == k]; ids, c = np.unique(sh[lab == k], return_counts=True); alone = (sh == ids[c.argmax()]); own = alone.sum() < 3500 and c.max() / (lab == k).sum() > .75
        if own: lab[alone] = k; w = S[alone]
        q = w[:, :, :3].reshape(-1, 3); lo, hi = q.min(0), q.max(0); out.append(dict(hub=(lo + hi) / 2, r=(hi[1] - lo[1]) / 2, wide=hi[0] - lo[0], own=own, faces=w, k=k))
    # a wheel grown into the body: only what lies within the round of a true one is wheel, the rest is the body's again
    true = max((w for w in out if w['own']), key=lambda w: len(w['faces']))
    for w in out:
        if w['own']: continue
        q = S[:, :, :3] - w['hub']; q[:, :, 1] = S[:, :, 1] - true['r']; m = lab == w['k']; m &= (np.hypot(q[:, :, 1], q[:, :, 2]).max(1) < true['r'] * 1.035); lab[(lab == w['k']) & ~m] = -1; p = S[m][:, :, :3].reshape(-1, 3); w['hub'] = np.array([w['hub'][0], true['r'], (p[:, 2].min() + p[:, 2].max()) / 2]); w['r'] = true['r']
    # loose bits that lie wholly within a wheel are the wheel's
    for s in np.unique(sh):
        m = sh == s
        if m.sum() > 400 or (lab[m] >= 0).all(): continue
        for w in out:
            q = S[m][:, :, :3].reshape(-1, 3) - w['hub']
            if np.hypot(q[:, 1], q[:, 2]).max() < w['r'] * 1.02 and abs(q[:, 0]).max() < w['wide']: lab[m] = w['k']
    src = max((w for w in out if w['own']), key=lambda w: len(w['faces'])); return lab, out, src

def cut(S, poly, axes, facing, limit, reach=(-9, 9)):
    """Cuts the faces that look along facing by a drawn outline: (inside, outside)."""
    P = Polygon(poly); a, b = axes; f = np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]); f /= np.linalg.norm(f, axis=1, keepdims=True) + 1e-12
    q = S[:, :, [a, b]]; lo, hi = q.min(1), q.max(1); x0, y0, x1, y1 = P.bounds; mid = S[:, :, :3].mean(1); d = 0 if a == 2 else 2; sg = np.sign(facing[d]); t = (f @ facing > (.12 if a == 2 else .62)) & (mid[:, 2] > reach[0]) & (mid[:, 2] < reach[1]) & (lo[:, 0] < x1) & (hi[:, 0] > x0) & (lo[:, 1] < y1) & (hi[:, 1] > y0) & (np.abs(mid[:, 0]) < limit) & (mid[:, d] * sg > 0 if a == 2 else True)
    ins, outs = [], [S[~t]]
    for s in S[t]:
        tri = Polygon(s[:, [a, b]]); 
        if tri.area < 1e-9: outs.append(s[None]); continue
        A = np.linalg.inv(np.vstack([s[:, [a, b]].T, np.ones(3)])); n = np.cross(s[1, :3] - s[0, :3], s[2, :3] - s[0, :3])
        if P.contains(tri): ins.append(s[None]); continue
        i_ = tri.intersection(P)
        if i_.area < 1e-9: outs.append(s[None]); continue
        for g, to in ((i_, ins), (tri.difference(P), outs)):
            for piece in getattr(g, 'geoms', [g]):
                if piece.geom_type != 'Polygon' or piece.area < 1e-10: continue
                for k in constrained_delaunay_triangles(piece).geoms:
                    c = np.array(k.exterior.coords)[:3]; v = (A @ np.vstack([c.T, np.ones(3)])).T @ s
                    if np.cross(v[1, :3] - v[0, :3], v[2, :3] - v[0, :3]) @ n < 0: v = v[::-1]
                    to.append(v[None])
    return (np.concatenate(ins) if ins else S[:0]), np.concatenate(outs)

def obj(name, S, tag=None):
    X = S.reshape(-1, 8); key, first, inv = np.unique(np.round(X[:, :3], 5) + 0., axis=0, return_index=True, return_inverse=True); F = inv.reshape(-1, 3); good = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2]); _, u = np.unique(np.sort(F, 1), axis=0, return_index=True); k = np.zeros(len(F), bool); k[u] = True; good &= k
    F, S = F[good], S[good]; V = X[first, :3]; me = bpy.data.meshes.new(name); me.from_pydata(np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1).tolist(), [], F.tolist()); assert len(me.polygons) == len(F)
    uv = me.uv_layers.new(name='old'); uv.data.foreach_set('uv', np.stack([S[..., 6], 1 - S[..., 7]], -1).astype(np.float32).ravel()); me.uv_layers.new(name='sheet').data.foreach_set('uv', np.stack([S[..., 6], 1 - S[..., 7]], -1).astype(np.float32).ravel())
    a = me.attributes.new('piece', 'INT', 'FACE'); a.data.foreach_set('value', (np.zeros(len(F)) if tag is None else tag[good]).astype(np.int32)); me.polygons.foreach_set('use_smooth', [True] * len(F))
    R = S[..., 3:6].reshape(-1, 3); R = R / np.maximum(1e-6, np.linalg.norm(R, axis=1, keepdims=True)); me.normals_split_custom_set(np.stack([R[:, 0], -R[:, 2], R[:, 1]], 1).tolist()); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o

def only(o): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o

def pack(o, S_hidden, gap):
    """Its pieces of the picture packed anew with room between them; what nobody looks at gets less of it."""
    me = o.data; U = np.empty(len(me.loops) * 2, np.float32); lay = me.uv_layers['sheet']; lay.data.foreach_get('uv', U); U = U.reshape(-1, 2); q = np.round(U, 5); _, i = np.unique(q, axis=0, return_inverse=True); i = i.reshape(-1, 3); n = i.max() + 1
    _, l = connected_components(coo_matrix((np.ones(len(i) * 2), (np.r_[i[:, 0], i[:, 1]], np.r_[i[:, 1], i[:, 2]])), (n, n)), False); isl = l[i[:, 0]]
    me.calc_loop_triangles(); area = np.array([p.area for p in me.polygons]); hid = np.bincount(isl, S_hidden * area) / (np.bincount(isl, area) + 1e-12)
    # every piece at the size it has on the car
    t = U.reshape(-1, 3, 2); e, f = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]; ua = np.bincount(isl, np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]) / 2); s = np.sqrt((np.bincount(isl, area) + 1e-9) / (ua + 1e-12)); s = np.clip(s, np.median(s) * .3, np.median(s) * 3) / 10 * np.where(hid > .6, .3, 1.)
    # pieces may lie on each other in the old picture: each goes to a place of its own first
    k = np.repeat(isl, 3); c = np.stack([np.bincount(k, U[:, 0]), np.bincount(k, U[:, 1])], 1) / np.bincount(k)[:, None]; U = (U - c[k]) * s[k, None] + np.stack([k % 40, k // 40], 1) * 1.; lay.data.foreach_set('uv', U.astype(np.float32).ravel())
    me.uv_layers.active = lay; only(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(shape_method='CONCAVE', rotate=True, margin_method='FRACTION', margin=gap, scale=True); bpy.ops.object.mode_set(mode='OBJECT')

def filled(img, S):
    """What no face uses in the old picture takes the color beside it, so an edge never reads the black between the pieces."""
    h, w = img.shape[:2]; m = np.zeros((h, w), np.uint8)
    for t in S[:, :, 6:8]: cv2.fillConvexPoly(m, np.round((t * [w, h] - .5) * 16).astype(np.int32), 1, shift=4)
    m = cv2.erode(m, np.ones((2, 2), np.uint8)); _, lab = cv2.distanceTransformWithLabels(1 - m, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL); at = np.zeros(lab.max() + 1, int); u = np.nonzero(m.ravel())[0]; at[lab.ravel()[u]] = u; return img.reshape(-1, 3)[at[lab.ravel()]].reshape(img.shape)

def baker(objs):
    sc = bpy.context.scene; m = bpy.data.materials.new('m'); m.use_nodes = True; nt = m.node_tree; em = nt.nodes.new('ShaderNodeEmission'); tx = nt.nodes.new('ShaderNodeTexImage'); uv = nt.nodes.new('ShaderNodeUVMap'); uv.uv_map = 'old'; at = nt.nodes.new('ShaderNodeAttribute'); at.attribute_name = 'piece'; nt.links.new(uv.outputs[0], tx.inputs[0]); nt.links.new(em.outputs[0], nt.nodes['Material Output'].inputs[0]); tgt = nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active = tgt
    geo = nt.nodes.new('ShaderNodeNewGeometry'); nm = nt.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'old'; df = nt.nodes.new('ShaderNodeBsdfDiffuse'); nt.links.new(tx.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], df.inputs['Normal'])
    for o in objs: o.data.materials.append(m)
    def bake(o, what, size, samples=1, margin=16, kind='EMIT'):
        im = bpy.data.images.new('to', size, size, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; tgt.image = im; [nt.links.remove(x) for x in list(em.inputs[0].links)]
        if isinstance(what, np.ndarray):
            px = np.ones((*what.shape[:2], 4), np.float32); px[..., :3] = what[::-1] / 255; src = bpy.data.images.new('from', what.shape[1], what.shape[0], float_buffer=True); src.colorspace_settings.name = 'Non-Color'; src.pixels.foreach_set(px.ravel()); src.pack(); tx.image = src; nt.links.new(tx.outputs[0], em.inputs[0])
        elif what == 'place': nt.links.new(geo.outputs['Position'], em.inputs[0])
        elif what == 'piece': nt.links.new(at.outputs['Fac'], em.inputs[0])
        nt.links.new((df if kind == 'NORMAL' else em).outputs[0], nt.nodes['Material Output'].inputs[0]); sc.cycles.samples = samples; only(o); sc.render.bake.margin = margin; sc.render.bake.margin_type = 'EXTEND'; bpy.ops.object.bake(type='AO' if isinstance(what, str) and what == 'AO' else kind, use_clear=True, uv_layer='sheet'); a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(size, size, 4)[::-1, :, :3].copy()
    return bake

def soup(o):
    """Back out of Blender: corners as (place, normal, picture place) and each face's piece."""
    me = o.data; n = len(me.loops); P = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', P); vi = np.empty(n, np.int32); me.loops.foreach_get('vertex_index', vi); P = P.reshape(-1, 3)[vi]; N = np.array([c.vector for c in me.corner_normals], np.float32); U = np.empty(n * 2, np.float32); me.uv_layers['sheet'].data.foreach_get('uv', U); U = U.reshape(-1, 2); W = np.empty(len(me.polygons), np.int32); me.attributes['piece'].data.foreach_get('value', W)
    return np.concatenate([P[:, [0, 2, 1]] * [1, 1, -1], N[:, [0, 2, 1]] * [1, 1, -1], U[:, :1], 1 - U[:, 1:]], 1).reshape(-1, 3, 8), W

def fewer(o, name, ratio):
    c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.scene.collection.objects.link(c); only(c); d = c.modifiers.new('d', 'DECIMATE'); d.ratio = ratio; d.use_collapse_triangulate = True; d.delimit = {'UV'}; bpy.ops.object.modifier_apply(modifier='d'); return c

def write(path, nodes):
    """nodes: [(name, place, material, soup)]"""
    out, views, accs, meshes, ns = bytearray(), [], [], [], []; mats = ['body', 'glass', 'wheel']
    def put(a, kind, comp, target):
        while len(out) % 4: out.append(0)
        views.append(dict(buffer=0, byteOffset=len(out), byteLength=a.nbytes, target=target)); out.extend(a.tobytes()); d = dict(bufferView=len(views) - 1, componentType=comp, count=len(a), type=kind)
        if kind == 'VEC3': d['min'], d['max'] = a.min(0).tolist(), a.max(0).tolist()
        accs.append(d); return len(accs) - 1
    for name, at, mat, S in nodes:
        X, inv = np.unique(np.round(S.reshape(-1, 8), 5).astype(np.float32), axis=0, return_inverse=True); assert len(X) < 65536; nm = X[:, 3:6] / np.maximum(1e-6, np.linalg.norm(X[:, 3:6], axis=1, keepdims=True))
        meshes.append(dict(name=name, primitives=[dict(attributes=dict(POSITION=put(X[:, :3].copy(), 'VEC3', 5126, 34962), NORMAL=put(nm.astype(np.float32), 'VEC3', 5126, 34962), TEXCOORD_0=put(X[:, 6:8].copy(), 'VEC2', 5126, 34962)), indices=put(inv.reshape(-1).astype(np.uint16), 'SCALAR', 5123, 34963), material=mats.index(mat))])); n = dict(name=name, mesh=len(meshes) - 1)
        if at is not None: n['translation'] = [float(v) for v in at]
        ns.append(n)
    kind = os.path.basename(path)[:-4]; ns.append(dict(name=kind, children=list(range(len(ns))))); j = dict(asset=dict(version='2.0', generator='tools/cars/exotic_cars.py'), scene=0, scenes=[dict(nodes=[len(ns) - 1])], nodes=ns, meshes=meshes, materials=[dict(name=m, pbrMetallicRoughness=dict(baseColorFactor=[1, 1, 1, 1], metallicFactor=0, roughnessFactor=.4)) for m in mats], accessors=accs, bufferViews=views, buffers=[dict(byteLength=len(out))])
    h = json.dumps(j, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4); out += b'\0' * (-len(out) % 4); open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 20 + len(h) + 8 + len(out)) + struct.pack('<II', len(h), 0x4E4F534A) + h + struct.pack('<II', len(out), 0x004E4942) + out)

def make(folder, kind):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.use_denoising = False; w = bpy.data.worlds.new('w'); sc.world = w; w.light_settings.distance = .5
    S, color, mr, bump = raw(folder, kind); lab, wheels, src = split_wheels(folder, kind, S); body = S[lab < 0]; print(kind, 'faces', len(S), 'body', len(body), 'wheels', [(np.round(w['hub'], 2).tolist(), round(float(w['r']), 3), len(w['faces']), w['own']) for w in wheels], flush=True)
    far, side, front, rear = PANES[kind]; glass = []
    for poly in side:
        for sg in (1, -1): g, body = cut(body, poly, (2, 1), np.array([sg, 0, 0.]), far); glass.append(g)
    for half, sg, at in ((front, 1, REACH[kind][0]), (rear, -1, REACH[kind][1])):
        if half: g, body = cut(body, both(half), (0, 1), np.array([0, .71, sg * .71]), 9, at); glass.append(g)
    print(kind, 'panes', [len(g) for g in glass]); pane = np.concatenate(glass) if glass else body[:0]; All = np.concatenate([body, pane]); tag = np.r_[np.zeros(len(body)), np.ones(len(pane))]
    o = obj('body', All, tag); color, mr, bump = filled(color, S), filled(mr, S), filled(bump, S)
    # which faces nobody sees: those that look down, and those with the car all round them
    from mathutils.bvhtree import BVHTree; from mathutils import Vector
    me = o.data; tree = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons]); rays = np.random.default_rng(3).normal(size=(14, 3)); rays[:, 2] = np.abs(rays[:, 2]) * .6 - .05; rays /= np.linalg.norm(rays, axis=1, keepdims=True); hid = np.zeros(len(me.polygons))
    for i, p in enumerate(me.polygons):
        c, n = p.center, p.normal; hid[i] = not any(n.dot(d := Vector(r)) > .12 and tree.ray_cast(c + n * .004, d)[0] is None for r in rays)
    pack(o, hid, .003)
    whl = src['faces'].copy(); whl[:, :, :3] -= src['hub']
    if src['hub'][0] < 0: whl[:, :, [0, 3]] *= -1; whl = whl[:, ::-1]      # outer face toward +x
    wo = obj('wheel', whl); pack(wo, np.zeros(len(wo.data.polygons)), .006); bake = baker([o, wo]); wo.hide_render = True
    down = lambda a, n: cv2.resize(a, (n, n), interpolation=cv2.INTER_AREA); c = down(bake(o, color, 4096, margin=40), 2048); m = down(bake(o, mr, 2048), 1024); ao = bake(o, 'AO', 2048, 48)[..., 0]; nrm = bake(o, bump, 2048, 4, 24, 'NORMAL'); is_pane = bake(o, 'piece', 2048)[..., 0]
    blank = np.zeros((2048, 2048), bool)
    if kind in BLANK:
        (x0, x1, y0, y1), r = BLANK[kind]; p = bake(o, 'place', 2048); at = lambda k: (p[..., 0] > x0 - k) & (p[..., 0] < x1 + k) & (p[..., 2] > y0 - k * .5) & (p[..., 2] < y1 + k * .5) & (p[..., 1] > LEN[kind] / 2 - .35); blank = at(0); c[blank] = np.median(c[at(r) & ~blank] if r else c[blank], 0); print(kind, 'blank', blank.sum())
    # tinted glass: one dark even tone with a trace of what was drawn behind it (it was light gray in the middle, dark at the rim)
    lum = c @ np.array([.3, .6, .1], np.float32); dark = np.array([.030, .036, .042], np.float32) + (c - lum[..., None]) * .12 + np.clip(lum, 0, .5)[..., None] * .07; g = cv2.GaussianBlur((is_pane > .5).astype(np.float32), (0, 0), .8)[..., None]; c = c * (1 - g) + dark * g
    shade = .42 + .58 * np.clip(cv2.GaussianBlur(ao, (0, 0), 1.) * 1.08, 0, 1); c = c * np.where(is_pane > .5, 1, shade)[..., None]; to8 = lambda a: np.clip(a * 255, 0, 255).astype(np.uint8); os.makedirs(T, exist_ok=True); J = [cv2.IMWRITE_JPEG_QUALITY, 92]; cv2.imwrite(f'{T}{kind}_body.jpg', to8(c[..., ::-1]), J)
    nrm[blank] = (.5, .5, 1); nrm = down(nrm, 1024) * 2 - 1; nrm /= np.maximum(1e-3, np.linalg.norm(nrm, axis=2, keepdims=True)); cv2.imwrite(f'{T}{kind}_normal.jpg', to8((nrm * .5 + .5)[..., ::-1]), [cv2.IMWRITE_JPEG_QUALITY, 94])
    g1 = cv2.resize(g[..., 0], (1024, 1024), interpolation=cv2.INTER_AREA); metal, smooth = m[..., 2], 1 - m[..., 1]; print(kind, 'metal', np.percentile(metal, [5, 50, 95]).round(2), 'smooth', np.percentile(smooth, [5, 50, 95]).round(2))
    metal = np.clip(metal, 0, .85) * (1 - g1); smooth = np.clip(smooth, 0, .9) * (1 - g1) + .92 * g1; z = np.zeros((1024, 1024), np.uint8); cv2.imwrite(f'{T}{kind}_gloss.png', np.dstack([z, z, to8(metal), to8(smooth)]), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    o.hide_render = True; wo.hide_render = False; wc = down(bake(wo, color, 2048, margin=24), 1024); wa = down(bake(wo, 'AO', 1024, 48), 1024)[..., :1]; cv2.imwrite(f'{T}{kind}_wheel.jpg', to8((np.clip(wc, 0, .78) * (.4 + .6 * np.clip(wa * 1.1, 0, 1)))[..., ::-1]), J)
    wm = cv2.resize(bake(wo, mr, 1024), (512, 512), interpolation=cv2.INTER_AREA); z = np.zeros((512, 512), np.uint8); cv2.imwrite(f'{T}{kind}_wheel_gloss.png', np.dstack([z, z, to8(np.clip(wm[..., 2], 0, .8)), to8(np.clip(1 - wm[..., 1], 0, .8))]), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    for lod, (br, faces) in enumerate(((1, 1350), (.36, 380))):
        b_ = o if br == 1 else fewer(o, 'far', br); w_ = fewer(wo, f'w{lod}', min(1, faces / len(wo.data.polygons))); B, W = soup(b_); Q, _ = soup(w_); nodes = [('body', None, 'body', B[W == 0])]
        if (W == 1).any(): nodes.append(('glass', None, 'glass', B[W == 1]))
        for w in wheels:
            q = Q.copy(); q[:, :, :3] *= [w['wide'] / src['wide'] if w['own'] else 1., w['r'] / src['r'], w['r'] / src['r']]
            if w['hub'][0] < 0: q[:, :, [0, 3]] *= -1; q = q[:, ::-1]
            nodes.append((f"wheel_{'f' if w['hub'][2] > 0 else 'r'}{'l' if w['hub'][0] > 0 else 'r'}", w['hub'], 'wheel', q))
        path = f"{M}{'LOD1/' if lod else ''}{kind}.glb"; write(path, nodes); print(path, 'faces', sum(len(n[3]) for n in nodes), os.path.getsize(path), flush=True)

if __name__ == '__main__':
    for k in sys.argv[2:] or LEN: make(sys.argv[1], k)
