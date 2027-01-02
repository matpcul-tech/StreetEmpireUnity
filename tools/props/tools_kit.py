#!/usr/bin/env python3
"""The tools people hold in the job scenes (Matthew, Dec 30: "they still have generic pieces, a long rectangle hangs in the air above
the patient"). Every one is modeled here at its real size and all of a kit share one set of pictures, so a scene draws them with one
material. PropModel.cs reads them (a mesh block each, prop-tool-<name>.bytes; the pictures are prop-kit-<kit>-color/normal/gloss).
  python3 tools/props/tools_kit.py Assets/Resources [ems|road|case] [--look picture-prefix]
Places are the game's: x right, y up, z ahead, metres."""
import time, bpy, bmesh, sys, math, struct, os, numpy as np, cv2
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt
OUT = sys.argv[1]; KIT = sys.argv[2]; pi = math.pi
B = lambda p: Vector((p[0], p[2], p[1]))        # the game's places in Blender's (left-handed to right-handed: y and z change places)

# ---------------------------------------------------------------- what things are made of
#        color, rough, metal, relief, how strong, wear on the edges (color, or none), grime
MATS = {
    'nylon': ((.045, .085, .20), .82, 0, 'weave', .5, (.10, .16, .30), .25), 'web': ((.018, .018, .02), .8, 0, 'web', .8, None, .2), 'foam': ((.52, .53, .52), .9, 0, 'grain', .25, None, .25),
    'gauze': ((.80, .78, .73), .95, 0, 'gauze', .9, None, .12), 'pad': ((.82, .81, .78), .95, 0, 'quilt', .8, None, .1), 'cotton': ((.80, .82, .84), .9, 0, 'linen', .4, None, .1),
    'black': ((.028, .028, .03), .5, 0, 'grain', .25, (.10, .10, .10), .3), 'rubber': ((.02, .02, .021), .75, 0, 'grain', .4, None, .4), 'grey': ((.27, .28, .29), .45, 0, 'grain', .2, (.42, .42, .42), .3),
    'white': ((.72, .73, .73), .4, 0, 'grain', .15, None, .3), 'silicone': ((.30, .52, .66), .25, 0, None, 0, None, .1), 'clear': ((.62, .70, .74), .12, 0, None, 0, None, .05), 'green': ((.05, .34, .30), .35, 0, None, 0, None, .1),
    'red': ((.52, .035, .025), .38, 0, 'grain', .12, (.20, .19, .18), .4), 'yellow': ((.74, .47, .03), .4, 0, 'grain', .12, (.22, .2, .17), .45), 'orange': ((.72, .20, .02), .45, 0, 'grain', .15, None, .3), 'blue': ((.03, .12, .36), .35, 0, 'grain', .1, None, .2),
    'steel': ((.55, .56, .58), .32, 1, 'brush', .25, None, .45), 'dull': ((.33, .33, .34), .5, 1, 'cast', .4, (.6, .6, .6), .55), 'chrome': ((.72, .73, .75), .14, 1, None, 0, None, .35), 'iron': ((.10, .10, .105), .6, .8, 'cast', .7, (.45, .44, .43), .5), 'brass': ((.62, .40, .14), .35, 1, None, 0, None, .3), 'copper': ((.60, .26, .13), .35, 1, None, 0, None, .3),
    'rust': ((.23, .15, .11), .7, .7, 'cast', .7, (.5, .48, .46), .6), 'paper': ((.72, .70, .64), .9, 0, 'grain', .15, None, .15), 'manila': ((.58, .43, .23), .85, 0, 'grain', .2, None, .25), 'tape': ((.42, .40, .33), .6, 0, 'web', .3, None, .3), 'clay': ((.50, .47, .38), .7, 0, 'grain', .4, None, .3),
    'jug': ((.03, .22, .42), .3, 0, 'grain', .1, None, .25), 'milk': ((.66, .68, .66), .3, 0, None, 0, None, .3), 'fins': ((.20, .21, .22), .5, .6, 'fins', 1., None, .5), 'knurl': ((.035, .035, .038), .4, .5, 'knurl', .9, None, .2), 'glass': ((.05, .06, .07), .08, 0, None, 0, None, .1), 'wood': ((.32, .19, .09), .7, 0, 'grain', .3, None, .3),
}
MATS.update({'leather': ((.11, .055, .028), .6, 0, 'cast', .5, (.22, .13, .08), .4), 'hide': ((.05, .047, .045), .65, 0, 'cast', .5, (.13, .12, .11), .35), 'denim': ((.085, .13, .23), .92, 0, 'linen', .7, (.25, .32, .42), .3), 'mud': ((.075, .05, .032), .95, 0, 'cast', .9, None, .3),
    'brass': ((.50, .34, .12), .34, 1, 'brush', .3, (.7, .55, .28), .5), 'cap': ((.055, .075, .14), .9, 0, 'linen', .6, (.14, .17, .26), .25), 'paint': ((.36, .37, .39), .28, .35, 'grain', .1, (.03, .03, .032), .5), 'shard': ((.55, .62, .66), .1, .1, None, 0, None, .1), 'marker': ((.80, .56, .02), .45, 0, 'grain', .12, None, .15)})
LABEL = {}      # name: picture

def label(name, w, h, draw, bg):
    im = Image.new('RGB', (w, h), bg); d = ImageDraw.Draw(im); draw(d, lambda s, bold=True: ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf' % ('-Bold' if bold else ''), s)); LABEL[name] = im

def lines(d, x, y, w, n, gap, c, th=3):
    for i in range(n): d.rectangle([x, y + i * gap, x + w * (1 - .13 * (i * 7 % 4)), y + i * gap + th], fill=c)

class Prop:
    def __init__(s, name, res=1.): s.name, s.res, s.bm = name, res, bmesh.new(); s.bm.loops.layers.uv.new('label'); s.mat = []
    def m(s, name):
        if name not in s.mat: s.mat.append(name)
        return s.mat.index(name)
    def take(s, faces, mat):
        i = s.m(mat)
        for f in faces: f.material_index = i; f.smooth = True
    def grid(s, fn, nu, nv, mat, wrapu=False, wrapv=False, flip=False):
        """A sheet of points fn(u, v), u and v from 0 to 1."""
        v = [[s.bm.verts.new(B(fn(i / nu, j / nv))) for i in range(nu if wrapu else nu + 1)] for j in range(nv if wrapv else nv + 1)]; fs = []
        for j in range(nv):
            for i in range(nu):
                a, b = v[j], v[(j + 1) % len(v)]; q = [a[i], a[(i + 1) % len(a)], b[(i + 1) % len(b)], b[i]]; q = [x for k, x in enumerate(q) if x not in q[:k]]
                if len(q) > 2:
                    try: fs.append(s.bm.faces.new(q[::-1] if flip else q))
                    except ValueError: pass
        s.take(fs, mat); return fs
    def box(s, at, size, mat, r=.004, turn=None, seg=2):
        """A box with rounded edges; turn: a rotation in the game's degrees (about x, y, z)."""
        t = bmesh.new(); bmesh.ops.create_cube(t, size=1); bmesh.ops.scale(t, vec=(size[0], size[2], size[1]), verts=t.verts); r = min(r, min(size) * .49)
        if r > 0: bmesh.ops.bevel(t, geom=t.edges[:], offset=r, segments=seg, profile=.6, affect='EDGES')
        s.add(t, at, turn, mat)
    def add(s, t, at, turn, mat):
        M = Matrix.Translation(B(at))
        if turn: M = M @ Matrix.Rotation(-math.radians(turn[1]), 4, 'Z') @ Matrix.Rotation(-math.radians(turn[0]), 4, 'X') @ Matrix.Rotation(-math.radians(turn[2]), 4, 'Y')
        t.transform(M); me = bpy.data.meshes.new('t'); t.to_mesh(me); t.free(); me.uv_layers.new(name='label'); n = len(s.bm.faces); s.bm.from_mesh(me); bpy.data.meshes.remove(me); s.bm.faces.ensure_lookup_table(); s.take(s.bm.faces[n:], mat)
    def lathe(s, at, axis, prof, mat, n=28, squash=(1, 1), close=True):
        """Turned round an axis ('x', 'y', 'z'): prof is (along, radius)."""
        ax = {'x': 0, 'y': 1, 'z': 2}[axis]; o = [(ax + 1) % 3, (ax + 2) % 3]
        def f(u, v):
            k = min(int(round(v * (len(prof) - 1))), len(prof) - 1); a, r = prof[k]; p = [0, 0, 0]; p[ax] = at[ax] + a; p[o[0]] = at[o[0]] + math.cos(u * 2 * pi) * r * squash[0]; p[o[1]] = at[o[1]] + math.sin(u * 2 * pi) * r * squash[1]; return p
        fs = s.grid(f, n, len(prof) - 1, mat, wrapu=True)
        if close: 
            for end in (0, len(prof) - 1):
                if prof[end][1] > 1e-5:
                    vs = [s.bm.verts.new(B(f(i / n, end / (len(prof) - 1)))) for i in range(n)]; c = s.bm.faces.new(vs); s.take([c], mat); c.smooth = False
    def can(s, at, axis, r, h, mat, bevel=.0015, n=28):
        b = min(bevel, r * .4, h * .4); s.lathe(at, axis, [(-h / 2, r - b), (-h / 2 + b * .3, r - b * .3), (-h / 2 + b, r), (h / 2 - b, r), (h / 2 - b * .3, r - b * .3), (h / 2, r - b)], mat, n)
    def tube(s, pts, r, mat, n=10, smooth=6, taper=None):
        """A pipe along points, rounded through them."""
        P = np.array(pts, float); Q = []
        for i in range(len(P) - 1):
            a, b, c, d = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
            for k in range(smooth): t = k / smooth; Q.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
        Q = np.array(Q + [P[-1]]); T = np.gradient(Q, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-9; ref = np.array([0, 1, 0.]) if abs(T[0][1]) < .9 else np.array([1, 0, 0.]); F = []; u = np.cross(T[0], ref)
        for t in T: u = u - t * (u @ t); u /= np.linalg.norm(u) + 1e-9; F.append((u, np.cross(t, u)))
        rad = lambda k: r * (taper(k / (len(Q) - 1)) if taper else 1)
        s.grid(lambda a, v: Q[int(round(v * (len(Q) - 1)))] + (F[int(round(v * (len(Q) - 1)))][0] * math.cos(a * 2 * pi) + F[int(round(v * (len(Q) - 1)))][1] * math.sin(a * 2 * pi)) * rad(int(round(v * (len(Q) - 1)))), n, len(Q) - 1, mat, wrapu=True)
        for k in (0, len(Q) - 1):
            c = s.bm.faces.new([s.bm.verts.new(B(Q[k] + (F[k][0] * math.cos(a / n * 2 * pi) + F[k][1] * math.sin(a / n * 2 * pi)) * rad(k))) for a in range(n)]); s.take([c], mat)
    def pillow(s, at, size, mat, puff=.5, n=18, flat=.0, turn=None, wrinkle=.0, seed=0):
        """A soft bag: thin at the seams and full in the middle."""
        t = bmesh.new(); w, h, d = size; rng = np.random.default_rng(seed); ph = rng.uniform(0, 6.3, 6)
        def pt(u, v, side):
            a, b = u * 2 - 1, v * 2 - 1; e = max(0, (1 - abs(a) ** 2.6) * (1 - abs(b) ** 2.6)) ** puff; wr = wrinkle * (math.sin(a * 7 + b * 3 + ph[0]) + math.sin(b * 9 - a * 4 + ph[1]) + .6 * math.sin(a * 15 + ph[2]) * math.sin(b * 6 + ph[3])) * e
            k = 1 - .04 * (1 - abs(a)) * abs(b) ** 6; return ((a * w / 2) * k, side * (flat + (h / 2 - flat) * e) + wr, b * d / 2 * (1 - .04 * (1 - abs(b)) * abs(a) ** 6))
        for side in (1, -1):
            V = [[t.verts.new(B(pt(i / n, j / n, side))) for i in range(n + 1)] for j in range(n + 1)]
            for j in range(n):
                for i in range(n): q = [V[j][i], V[j][i + 1], V[j + 1][i + 1], V[j + 1][i]]; t.faces.new(q if side > 0 else q[::-1])
        bmesh.ops.remove_doubles(t, verts=t.verts, dist=1e-5); s.add(t, at, turn, mat)
    def print(s, name, a, right, up, bulge=None, n=1, onto=None):
        """A printed label: its lower left corner, the way right and the way up. bulge(u, v) lifts it over a round face; onto:
        the way it is pressed down on what is already there."""
        if 'label:' + name not in MATS: MATS['label:' + name] = (None, .45, 0, None, 0, None, .12)
        a, r, u = (np.array(k, float) for k in (a, right, up)); i = s.m('label:' + name); V = [[s.bm.verts.new(B(a + r * x / n + u * y / n + (np.array(bulge(x / n, y / n)) if bulge else 0))) for x in range(n + 1)] for y in range(n + 1)]
        if onto:
            t = s.bm.copy(); bmesh.ops.delete(t, geom=[v for v in t.verts if not v.link_faces], context='VERTS'); tree = BVHTree.FromBMesh(t); t.free(); w = B(onto)
            for v in sum(V, []):
                hit = tree.ray_cast(v.co - w * .08, w)[0]
                if hit: v.co = hit - w * .0011
        for y in range(n):
            for x in range(n):
                f = s.bm.faces.new([V[y][x], V[y + 1][x], V[y + 1][x + 1], V[y][x + 1]]); f.material_index = i; f.smooth = True
                lay = s.bm.loops.layers.uv.active
                for l, (p, q) in zip(f.loops, ((x, y), (x, y + 1), (x + 1, y + 1), (x + 1, y))): l[lay].uv = (p / n, q / n)
    def outward(s):
        """Turn every piece the way it is seen from: light let go from its face has to get away. A sheet the wrong way round
        is not drawn in the game at all."""
        s.bm.normal_update(); s.bm.faces.ensure_lookup_table(); s.bm.faces.index_update(); tree = BVHTree.FromBMesh(s.bm); rng = np.random.default_rng(1); D = rng.normal(size=(14, 3)); D = [Vector(d / np.linalg.norm(d)) for d in D]; seen = set(); turned = 0
        def free(f, side):
            n = f.normal * side; c = f.calc_center_median() + n * 2.5e-4; return sum(tree.ray_cast(c, d if d.dot(n) > 0 else -d, 3.)[0] is None for d in D)
        for f0 in s.bm.faces:
            if f0.index in seen: continue
            piece, todo = [], [f0]; seen.add(f0.index)
            while todo:
                f = todo.pop(); piece.append(f)
                for e in f.edges:
                    if len(e.link_faces) == 2 and e.is_contiguous:
                        for g in e.link_faces:
                            if g.index not in seen: seen.add(g.index); todo.append(g)
            some = piece[::max(1, len(piece) // 40)]
            if sum(free(f, -1) - free(f, 1) for f in some) > 0: bmesh.ops.reverse_faces(s.bm, faces=piece); turned += len(piece)
        s.bm.normal_update()
        if turned: print(f'  {s.name}: turned {turned} of {len(s.bm.faces)}', flush=True)
    def done(s, fix=True):
        if fix:   # every closed piece faces out; the labels already do
            fs = [f for f in s.bm.faces if not s.mat[f.material_index].startswith('label')]; bmesh.ops.remove_doubles(s.bm, verts=list({v for f in fs for v in f.verts}), dist=1e-6); fs = [f for f in s.bm.faces if not s.mat[f.material_index].startswith('label')]; bmesh.ops.recalc_face_normals(s.bm, faces=fs)
        bmesh.ops.triangulate(s.bm, faces=s.bm.faces[:]); s.outward(); me = bpy.data.meshes.new(s.name); s.bm.to_mesh(me); s.bm.free(); o = bpy.data.objects.new(s.name, me); bpy.context.scene.collection.objects.link(o)
        for m in s.mat: me.materials.append(material(m))
        print('  made', s.name, len(me.polygons), flush=True)
        me.set_sharp_from_angle(angle=math.radians(42)); o['res'] = s.res; return o

# ---------------------------------------------------------------- the stuff itself, as Blender draws it for the pictures
def material(name):
    if name in bpy.data.materials: return bpy.data.materials[name]
    col, rough, metal, relief, much, wear, grime = MATS[name]; m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N = lambda t, **k: (lambda x: [setattr(x, a, b) for a, b in k.items()] and x or x)(nt.nodes.new(t)); L = nt.links.new
    p = nt.nodes['Principled BSDF']; tc = N('ShaderNodeTexCoord'); ob = tc.outputs['Object']
    def noise(scale, detail=4): n = N('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail; L(ob, n.inputs['Vector']); return n.outputs['Fac']
    def ramp(f, a, b, lo=0., hi=1.): r = N('ShaderNodeMapRange'); L(f, r.inputs[0]); r.inputs[1].default_value = a; r.inputs[2].default_value = b; r.inputs[3].default_value = lo; r.inputs[4].default_value = hi; return r.outputs[0]
    def mix(f, a, b, how='MIX'):
        x = N('ShaderNodeMix', data_type='RGBA', blend_type=how); (L(f, x.inputs[0]) if hasattr(f, 'links') else setattr(x.inputs[0], 'default_value', f))
        for k, c in ((6, a), (7, b)): L(c, x.inputs[k]) if hasattr(c, 'links') else setattr(x.inputs[k], 'default_value', (*c, 1))
        return x.outputs[2]
    def math_(op, a, b): x = N('ShaderNodeMath', operation=op); [(L(v, x.inputs[i]) if hasattr(v, 'links') else setattr(x.inputs[i], 'default_value', v)) for i, v in enumerate((a, b))]; return x.outputs[0]
    if col is None:
        im = LABEL[name[6:]]; w, h = im.size; bi = bpy.data.images.new(name, w, h); px = np.ones((h, w, 4), np.float32); px[..., :3] = (np.asarray(im)[::-1] / 255.); bi.pixels.foreach_set(px.ravel()); bi.pack(); t = N('ShaderNodeTexImage', image=bi, extension='EXTEND'); uv = N('ShaderNodeUVMap', uv_map='label'); L(uv.outputs[0], t.inputs[0]); c = t.outputs[0]
    else: c = mix(ramp(noise(35), .3, .7), tuple(x * .88 for x in col), tuple(min(1, x * 1.1) for x in col))
    if wear:
        g = N('ShaderNodeBevel'); g.samples = 6; g.inputs['Radius'].default_value = .0022; ge = N('ShaderNodeNewGeometry'); dt = N('ShaderNodeVectorMath', operation='DOT_PRODUCT'); L(g.outputs[0], dt.inputs[0]); L(ge.outputs['Normal'], dt.inputs[1]); edge = math_('MULTIPLY', ramp(dt.outputs['Value'], .985, .86), ramp(noise(90, 6), .46, .62)); c = mix(edge, c, wear)
    if grime:
        ao = N('ShaderNodeAmbientOcclusion'); ao.samples = 8; ao.inputs['Distance'].default_value = .03; d = math_('MULTIPLY', ramp(ao.outputs['AO'], .85, .25), ramp(noise(22), .25, .6)); c = mix(math_('MULTIPLY', d, min(1., grime * 1.6)), c, (.035, .03, .025)); c = mix(math_('MULTIPLY', ramp(noise(14, 8), .55, .75), grime * .35), c, (.10, .09, .075))
    r = math_('ADD', math_('MULTIPLY', ramp(noise(40, 6), .3, .7, -1, 1), .1 + grime * .12), rough); nt.links.new(c, p.inputs['Base Color']); L(r, p.inputs['Roughness']); p.inputs['Metallic'].default_value = metal
    if relief:
        def wave(axis, scale, dist=0.): w = N('ShaderNodeTexWave', bands_direction=axis); w.inputs['Scale'].default_value = scale; w.inputs['Distortion'].default_value = dist; L(ob, w.inputs['Vector']); return w.outputs['Fac']
        hgt, step = {'weave': lambda: (math_('MULTIPLY', wave('X', 110), wave('Y', 110)), .0006), 'web': lambda: (wave('DIAGONAL', 160), .0005), 'gauze': lambda: (math_('MAXIMUM', wave('X', 95, .6), wave('Y', 95, .6)), .0009), 'linen': lambda: (math_('ADD', wave('X', 260), noise(18, 6)), .0006), 'quilt': lambda: (math_('ADD', math_('MULTIPLY', wave('X', 14), wave('Y', 14)), math_('MULTIPLY', noise(120), .3)), .002),
                     'grain': lambda: (noise(600, 3), .0003), 'brush': lambda: (wave('Z', 500, 3), .0001), 'cast': lambda: (noise(260, 6), .0008), 'fins': lambda: (wave('X', 90), .004), 'knurl': lambda: (math_('MULTIPLY', wave('DIAGONAL', 150), wave('Z', 150)), .001)}[relief]()
        b = N('ShaderNodeBump'); b.inputs['Strength'].default_value = much; b.inputs['Distance'].default_value = step; L(hgt, b.inputs['Height']); L(b.outputs[0], p.inputs['Normal'])
    return m

# ---------------------------------------------------------------- the ambulance, the traffic stop, the desk and the door
def strap_ring(p, z, rx, ry, w, mat, y=0., a0=0., a1=1., t=.003, n=40):
    """A flat band round something lying along z."""
    def f(u, v):
        a = (a0 + (a1 - a0) * u) * 2 * pi; k = int(round(v * 4)) % 4; r = 0 if k in (0, 1) else t; return (math.sin(a) * (rx + r), y + math.cos(a) * (ry + r), z + (-w / 2 if k in (0, 3) else w / 2))
    p.grid(f, n, 4, mat, wrapu=a1 - a0 > .999, wrapv=False)

def ems():
    out = []; new = lambda n, res=1.: Prop(n, res)
    # a padded leg splint: blue nylon over stiff stays, foam inside, open below so it goes down over the shin; the straps are their own piece
    def shell(p, r, mat, z0, z1, lip):
        def f(u, v):
            z = z0 + (z1 - z0) * v; fat = 1 + .18 * v; a = (u - .5) * 1.16 * pi; q = 1 + .035 * math.cos(u * pi * 10) * (1 if lip else .3); return (math.sin(a) * r * fat * q, (math.cos(a) * r * fat * q) * 1.0 - (.02 * abs(u - .5) ** 2), z)
        return f
    p = new('splint', 1.5); L_ = .23
    a, b = shell(p, .083, 'nylon', -L_, L_, True), shell(p, .066, 'foam', -L_, L_, False); p.grid(a, 40, 16, 'nylon', flip=True); p.grid(b, 40, 16, 'foam')
    edge = [a(0, v / 16) for v in range(17)] + [a(u / 40, 1) for u in range(1, 41)] + [a(1, 1 - v / 16) for v in range(1, 17)] + [a(1 - u / 40, 0) for u in range(1, 40)]; edgein = [b(0, v / 16) for v in range(17)] + [b(u / 40, 1) for u in range(1, 41)] + [b(1, 1 - v / 16) for v in range(1, 17)] + [b(1 - u / 40, 0) for u in range(1, 40)]
    n = len(edge); p.grid(lambda u, v: tuple(np.array(edge[int(round(u * n)) % n]) * (1 - v) + np.array(edgein[int(round(u * n)) % n]) * v), n, 1, 'web', wrapu=True)
    mid = [tuple((np.array(edge[i]) + np.array(edgein[i])) / 2) for i in range(0, n, 2)]; p.tube(mid + [mid[0]], .0095, 'web', 8, 1)
    for s in (-.36, 0, .36): p.box((math.sin(s * pi) * .089, math.cos(s * pi) * .089, 0), (.018, .006, L_ * 1.86), 'nylon', .003, (0, 0, -math.degrees(s * pi)))
    out.append(p.done())
    for nm, z_ in (('splint-straps', (-.155, 0, .155)), ('splint-loose', (-.155, 0, .155))):
        p = new(nm, 1.2)
        for z in z_:
            fat = 1 + .18 * (z + L_) / (2 * L_); r = .093 * fat
            if nm == 'splint-straps': strap_ring(p, z, r, r, .038, 'web')
            else:
                strap_ring(p, z, r, r, .038, 'web', a0=-.27, a1=.27)
                for sx in (-1, 1): p.tube([(sx * r, -.012, z), (sx * (r + .006), -.05, z + .004), (sx * (r - .004), -.10, z - .004), (sx * (r + .01), -.135, z)], .011, 'web', 8, 5)
            p.box((-r * .62, r * .82, z), (.044, .008, .046), 'black', .002, (0, 0, 37)); p.box((-r * .62 - .001, r * .82 + .004, z), (.03, .006, .026), 'grey', .002, (0, 0, 37))
        out.append(p.done())
    # gauze wound round his middle: turns laid over each other, a little uneven; and the roll it comes off
    p = new('wrap', 1.3)
    for k in range(5):
        z0 = -.075 + .03 * k; sk = (-1) ** k * .012; g = .001 * (k % 2 + 1)
        def f(u, v, z0=z0, sk=sk, g=g):
            a = u * 2 * pi; e = .5 * (1 - math.cos(v * 2 * pi)) ; c, s_ = math.cos(a), math.sin(a); q = lambda t: math.copysign(abs(t) ** .8, t); return (q(s_) * (.168 + g + .0035 * e), q(c) * (.112 + g + .0035 * e), z0 + (v - .5) * .046 + sk * s_ + .003 * math.sin(a * 3 + z0 * 90))
        p.grid(f, 56, 6, 'gauze', wrapu=True, flip=True)
    p.box((.06, .117, .02), (.05, .003, .02), 'white', .001, (0, 20, -12)); out.append(p.done())
    p = new('gauze'); p.lathe((0, 0, 0), 'x', [(-.037, .006), (-.037, .028), (-.035, .030), (.035, .030), (.037, .028), (.037, .006), (.030, .005), (-.030, .005), (-.037, .006)], 'gauze', 28, close=False)
    p.grid(lambda u, v: ((u - .5) * .07, .029 - .055 * v ** 1.4 + .004 * math.sin(v * 7), .012 + .085 * v), 6, 12, 'gauze'); p.grid(lambda u, v: ((u - .5) * .07, .0285 - .055 * v ** 1.4 + .004 * math.sin(v * 7), .012 + .085 * v), 6, 12, 'gauze', flip=True); out.append(p.done(False))
    # the trauma pad, soaked through in the middle
    rng = np.random.default_rng(5)
    def seep(d, f):
        for r, c in ((150, (190, 150, 140)), (128, (150, 60, 50)), (105, (112, 16, 14)), (70, (84, 6, 7))):
            pts = [(256 + math.cos(a) * r * (1 + .16 * math.sin(a * 3 + r) + .1 * math.sin(a * 7)), 256 + math.sin(a) * r * (1.05 + .13 * math.cos(a * 4 + r))) for a in np.linspace(0, 2 * pi, 60)]; d.polygon(pts, fill=c)
    label('seep', 512, 512, seep, (214, 211, 203)); LABEL['seep'] = Image.fromarray(cv2.GaussianBlur(np.asarray(LABEL['seep']), (0, 0), 9))
    p = new('pad'); p.pillow((0, 0, 0), (.17, .026, .20), 'pad', .32, 18, wrinkle=.0012); p.print('seep', (-.078, .0125, -.092), (.156, 0, 0), (0, 0, .184), None, 22, (0, -1, 0)); out.append(p.done())
    # the breathing bag: the mask on his face (at 0), the valve, the ribbed bag out to the medic's side, the oxygen reservoir
    p = new('bvm-mask', 1.2); p.lathe((0, 0, 0), 'y', [(-.022, .040), (-.026, .048), (-.018, .056), (-.006, .055), (.002, .047), (.014, .043), (.03, .030), (.04, .017), (.05, .0155), (.058, .0155)], 'silicone', 32, (1, 1.28), False)
    p.lathe((0, 0, 0), 'y', [(-.0225, .039), (.012, .040), (.028, .027), (.038, .012)], 'clear', 32, (1, 1.28), False); p.can((0, .068, 0), 'y', .021, .026, 'clear'); p.can((0, .087, 0), 'y', .017, .014, 'white'); p.can((.024, .068, 0), 'x', .016, .034, 'clear'); p.can((-.022, .068, 0), 'x', .011, .014, 'green'); out.append(p.done())
    p = new('bvm-bag', 1.4); prof = [(.0, .014), (.012, .017)] + [(.02 + .17 * t, .020 + .044 * math.sin(pi * t) ** .55 + (.0016 if i % 2 else -.0008)) for i, t in enumerate(np.linspace(.03, .97, 27))] + [(.196, .02), (.215, .018), (.222, .013)]
    p.lathe((0, 0, 0), 'x', prof, 'silicone', 32); p.can((.228, 0, 0), 'x', .02, .02, 'clear'); p.pillow((.315, -.012, 0), (.17, .05, .085), 'clear', .5, 14, wrinkle=.003, seed=3); p.tube([(.226, -.018, 0), (.228, -.05, .01), (.25, -.10, .03), (.31, -.16, .05)], .0035, 'green', 8); out.append(p.done())
    # what the choices are: glucose gel, a cold pack, a pillow
    label('glucose', 512, 256, lambda d, f: (d.rectangle([0, 0, 512, 70], fill=(196, 40, 28)), d.text((20, 14), 'ORAL GLUCOSE', font=f(40), fill=(255, 255, 255)), d.text((20, 88), 'GEL  15 g', font=f(46), fill=(30, 40, 90)), lines(d, 20, 158, 330, 5, 17, (90, 90, 90), 4), d.rectangle([400, 100, 490, 230], outline=(196, 40, 28), width=6), d.text((412, 136), 'Rx', font=f(44), fill=(196, 40, 28))), (244, 214, 92))
    p = new('glucose', 1.1); p.grid(lambda u, v: ((lambda a, w, h: (math.cos(a) * w, math.sin(a) * h, -.07 + .125 * v))(u * 2 * pi, .026 * (1 - .05 * v), .004 + .014 * v ** .6)), 28, 12, 'yellow', wrapu=True); p.box((0, 0, -.074), (.054, .006, .014), 'yellow', .001); p.lathe((0, 0, .055), 'z', [(0, .02), (.006, .016), (.008, .011), (.012, .0105)], 'yellow', 24, close=False); p.can((0, 0, .076), 'z', .0115, .022, 'white', .001)
    p.print('glucose', (.0215, .0125, -.058), (0, 0, .1), (-.043, 0, 0), None, 14, (0, -1, 0)); out.append(p.done())
    label('cold', 512, 384, lambda d, f: (d.rectangle([0, 0, 512, 96], fill=(24, 96, 178)), d.text((36, 18), 'INSTANT', font=f(56), fill=(255, 255, 255)), d.text((36, 108), 'COLD PACK', font=f(64), fill=(24, 96, 178)), lines(d, 36, 212, 420, 6, 20, (110, 130, 150), 5), d.rectangle([36, 342, 476, 366], fill=(24, 96, 178))), (226, 236, 242))
    p = new('coldpack', 1.1); p.pillow((0, 0, 0), (.15, .034, .22), 'white', .42, 18, wrinkle=.0016, seed=2); p.print('cold', (.055, .0135, -.085), (0, 0, .17), (-.11, 0, 0), None, 22, (0, -1, 0)); out.append(p.done())
    p = new('pillow'); p.pillow((0, 0, 0), (.40, .12, .28), 'cotton', .42, 26, wrinkle=.0035, seed=7); out.append(p.done())
    # a paddle: steel plate, housing, the handle he holds at 0, the button under his thumb, and where the cord goes in
    p = new('paddle', 1.2); p.box((0, -.066, .02), (.082, .008, .108), 'steel', .002); p.box((0, -.053, .02), (.092, .022, .118), 'black', .009); p.box((0, -.040, .02), (.066, .016, .09), 'black', .007)
    for z in (-.026, .066): p.box((0, -.02, z), (.026, .044, .02), 'black', .008)
    p.can((0, 0, .02), 'z', .0165, .122, 'red', .007); p.can((0, .004, .088), 'z', .0095, .012, 'yellow'); p.tube([(0, -.012, -.044), (0, -.014, -.075), (0, -.03, -.10)], .0065, 'rubber', 10); out.append(p.done())
    # the monitor and defibrillator on its bracket: a window for the live screen, a handle, keys, the big knob, printed numbers
    def panel(d, f):
        d.text((22, 24), 'HR', font=f(34), fill=(60, 220, 110)); d.text((22, 60), '118', font=f(64), fill=(60, 220, 110)); d.text((22, 150), 'SpO2', font=f(30), fill=(80, 190, 240)); d.text((22, 184), '94', font=f(64), fill=(80, 190, 240)); d.text((22, 274), 'NIBP', font=f(30), fill=(235, 220, 120)); d.text((22, 308), '104/68', font=f(44), fill=(235, 220, 120))
    label('vitals', 240, 384, panel, (8, 14, 16)); label('keys', 512, 96, lambda d, f: [d.text((16 + i * 100, 34), t, font=f(24), fill=(225, 225, 225)) for i, t in enumerate(('LEAD', 'SIZE', 'NIBP', 'PRINT', 'SYNC'))], (40, 42, 45))
    p = new('monitor', 2.2); W, H = .55, .36; bx = .10
    p.box((bx / 2, -.01, .02), (.76, .52, .15), 'grey', .02, seg=3); y0, y1 = .19, -.17
    for at, sz in (((bx / 2, .215, -.072), (.74, .05, .035)), ((bx / 2, -.215, -.072), (.74, .09, .035)), ((-.295, .01, -.072), (.04, .37, .035)), ((.29, .01, -.072), (.035, .37, .035)), ((.405, .01, -.072), (.035, .37, .035))): p.box(at, sz, 'black', .006)
    p.box((.3475, .01, -.066), (.09, .37, .02), 'glass', .001); p.print('vitals', (.307, -.155, -.0768), (.081, 0, 0), (0, .33, 0))
    for sx in (-.31, .41):
        for sy in (-.245, .225): p.box((sx, sy, .02), (.075, .075, .165), 'rubber', .024, seg=3)
    p.tube([(-.17, .25, .02), (-.15, .295, .02), (0, .312, .02), (.12, .312, .02), (.25, .295, .02), (.27, .25, .02)], .017, 'black', 12); p.print('keys', (-.26, -.196, -.0903), (.45, 0, 0), (0, .032, 0))
    for i in range(5): p.box((-.224 + i * .088, -.218, -.092), (.056, .026, .012), 'grey' if i < 4 else 'yellow', .005)
    p.lathe((.34, -.215, -.09), 'z', [(0, .034), (-.004, .034), (-.006, .027), (-.024, .024), (-.027, .02)], 'black', 32); p.box((.34, -.202, -.117), (.005, .018, .002), 'white', .0005); p.can((.255, -.238, -.092), 'z', .011, .012, 'red')
    p.box((-.02, -.02, .13), (.16, .16, .08), 'dull', .01); out.append(p.done())
    # the drip: hook at 0, a clear bag with its printing, the ports, the chamber
    label('saline', 384, 512, lambda d, f: (d.text((40, 30), '0.9% SODIUM', font=f(38), fill=(20, 50, 130)), d.text((40, 78), 'CHLORIDE', font=f(38), fill=(20, 50, 130)), d.text((40, 126), 'INJECTION', font=f(30), fill=(20, 50, 130)), d.text((230, 180), '1000 mL', font=f(28), fill=(20, 50, 130)), lines(d, 40, 226, 250, 5, 16, (90, 110, 160), 3), [(d.rectangle([344, 40 + i * 48, 376 if i % 2 == 0 else 362, 43 + i * 48], fill=(20, 50, 130))) for i in range(10)], [d.rectangle([40 + i * 9, 400, 43 + i * 9 + (i * 5 % 4), 470], fill=(20, 30, 60)) for i in range(28)]), (196, 208, 214))
    p = new('drip', 1.4); p.tube([(0, 0, 0), (0, -.10, 0), (.012, -.135, 0), (.022, -.155, 0), (.008, -.178, 0), (-.010, -.166, 0)], .004, 'steel', 8); p.pillow((0, -.305, 0), (.125, .05, .24), 'clear', .4, 22, turn=(90, 0, 0), wrinkle=.0012, seed=4); p.box((0, -.185, 0), (.125, .024, .005), 'clear', .002)
    p.print('saline', (-.048, -.40, -.0225), (.096, 0, 0), (0, .175, 0), None, 22, (0, 0, 1)); p.can((-.022, -.436, 0), 'y', .006, .03, 'blue'); p.can((.018, -.436, 0), 'y', .006, .03, 'white'); p.can((.018, -.456, 0), 'y', .009, .012, 'white'); p.lathe((.018, -.49, 0), 'y', [(.03, .006), (.027, .0105), (-.028, .0105), (-.034, .004)], 'clear', 18); out.append(p.done())
    # the officer's: a metal torch along z, the reader (screen to -z), a ticket off the pad; and folded notes
    p = new('torch', 1.1); p.lathe((0, 0, 0), 'z', [(-.05, .010), (-.05, .0135), (-.046, .015), (-.03, .015), (-.028, .0135), (-.026, .015)], 'black', 28); p.can((0, 0, .03), 'z', .0148, .112, 'knurl', .001); p.lathe((0, 0, .086), 'z', [(0, .0148), (.004, .0165), (.02, .0215), (.026, .0235), (.032, .0215), (.036, .0235), (.056, .0235), (.058, .022)], 'black', 32, close=False)
    p.lathe((0, 0, .142), 'z', [(-.012, .004), (-.003, .019), (0, .0205), (.002, .022)], 'chrome', 32); p.can((0, 0, .1405), 'z', .0205, .001, 'glass'); p.can((0, .0155, .062), 'y', .0065, .006, 'rubber'); out.append(p.done())
    p = new('reader', 1.6); p.box((0, 0, 0), (.27, .19, .022), 'black', .009, seg=3)
    for sx in (-1, 1):
        for sy in (-1, 1): p.box((sx * .121, sy * .081, 0), (.044, .044, .03), 'rubber', .011, seg=3)
    p.box((0, .003, -.0118), (.232, .152, .002), 'glass', .0005)
    for i in range(5): p.can((-.05 + i * .025, -.0835, -.0115), 'z', .005, .003, 'grey')
    strap_ring(p, 0, .001, .001, .001, 'black', n=4); p.tube([(-.10, 0, .014), (-.09, 0, .035), (0, 0, .042), (.09, 0, .035), (.10, 0, .014)], .01, 'web', 8); out.append(p.done())
    label('ticket', 320, 512, lambda d, f: (d.text((40, 24), 'CITATION', font=f(46), fill=(20, 20, 30)), d.line([24, 88, 296, 88], fill=(20, 20, 30), width=4), [(d.rectangle([24, 104 + i * 46, 296, 146 + i * 46], outline=(80, 80, 90), width=2), d.line([36, 134 + i * 46, 60 + (i * 53 % 190) + 30, 126 + i * 46], fill=(30, 50, 140), width=4)) for i in range(7)], d.line([60, 474, 110, 452, 150, 478, 210, 450, 260, 470], fill=(30, 50, 140), width=4)), (236, 226, 150))
    p = new('ticket', 1.1); lift = lambda u, v: .012 * math.sin(v * 1.9) + .004 * math.sin(u * 3); p.print('ticket', (-.055, 0, -.09), (.11, 0, 0), (0, 0, .18), lambda u, v: (0, lift(u, v), 0), 10); p.grid(lambda u, v: (-.055 + .11 * u, -.0008 + lift(u, v), -.09 + .18 * v), 10, 10, 'paper'); out.append(p.done(False))
    note = cv2.imdecode(np.fromfile(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/plate-cash.bytes'), np.uint8), 1)[..., ::-1].copy(); note[:, 205:307] = note[:, 60:162][:, ::-1] * .3 + note[:, 160:161] * .7; im = Image.fromarray(note); ImageDraw.Draw(im).ellipse([206, 60, 306, 196], outline=(60, 90, 66), width=5); LABEL['note'] = im
    p = new('bills', 1.2)
    for k in range(5):
        a = math.radians(-16 + 8 * k); c, s_ = math.cos(a), math.sin(a); y = .0022 * k
        q = lambda u, v, y=y, c=c, s_=s_, k=k: ((lambda x, z: (x * c + z * s_, y + .010 * (u - .5) ** 2 * 4 + .003 * math.sin(v * 3 + k), -x * s_ + z * c))((u - .5) * .156, v * .066 - .02))
        base = np.array(q(0, 0)); p.print('note', base, (0, 0, 0), (0, 0, 0), lambda u, v, q=q, b=base: np.array(q(u, v)) - b, 8); p.grid(lambda u, v, q=q: tuple(np.array(q(u, v)) - (0, .0006, 0)), 8, 8, 'paper')
    out.append(p.done(False))
    # the detective's: the case file open on its papers, and the recorder
    label('report', 384, 512, lambda d, f: (d.text((36, 26), 'INCIDENT REPORT', font=f(30), fill=(25, 25, 30)), d.line([36, 72, 348, 72], fill=(25, 25, 30), width=3), lines(d, 36, 92, 300, 19, 20, (70, 70, 78), 5), d.rectangle([228, 96, 344, 214], fill=(96, 94, 90)), d.ellipse([264, 112, 308, 160], fill=(150, 146, 140)), d.pieslice([244, 160, 328, 250], 180, 360, fill=(150, 146, 140))), (222, 219, 208))
    p = new('casefile', 1.4); p.box((0, 0, 0), (.24, .003, .31), 'manila', .001); p.box((.085, .0, .158), (.07, .003, .02), 'manila', .001); p.box((-.236, .012, .0), (.235, .0025, .31), 'manila', .001, (0, 0, -5))
    for k, (x, z, t) in enumerate(((.006, -.004, 2), (-.008, .006, -4), (.004, .0, 1))): p.box((x, .003 + k * .0022, z), (.208, .002, .276), 'paper', .0004, (0, t, 0))
    p.print('report', (-.098, .0092, -.136), (.205, 0, .0036), (-.0048, 0, .27)); p.tube([(.05, .010, .139), (.05, .0115, .10), (.056, .0115, .10), (.056, .010, .142), (.044, .0105, .142), (.044, .0112, .108)], .0009, 'steel', 6); out.append(p.done(False))
    p = new('recorder', 1.1); p.box((0, 0, 0), (.15, .034, .088), 'black', .006); p.box((-.028, .0165, .012), (.074, .003, .05), 'glass', .001)
    for i in range(5): p.box((-.058 + i * .018, .0185, -.029), (.014, .006, .013), 'grey' if i != 1 else 'red', .002)
    for i in range(7):
        for j in range(5): p.can((.032 + i * .0065, .0172, .0 + j * .0065), 'y', .002, .0012, 'dull', .0002, 8)
    out.append(p.done())
    # the charge on the door: a frame of putty strip under tape, the cap in the middle, its wires
    p = new('charge', 1.6)
    for x in (-.2, .2): p.box((x, 0, 0), (.042, .56, .02), 'clay', .008); [p.box((x, y, -.004), (.075, .05, .022), 'tape', .004, (0, 0, 4 * (-1) ** i)) for i, y in enumerate((-.2, 0, .2))]
    for y in (-.26, .26): p.box((0, y, 0), (.40, .042, .02), 'clay', .008); [p.box((x, y, -.004), (.05, .075, .022), 'tape', .004, (0, 0, 5 * (-1) ** i)) for i, x in enumerate((-.12, .12))]
    p.box((0, 0, -.012), (.12, .086, .036), 'black', .006); p.box((-.022, .01, -.031), (.05, .03, .003), 'glass', .001); p.can((.036, -.018, -.032), 'z', .009, .008, 'red'); p.can((-.03, -.024, -.031), 'z', .005, .006, 'chrome')
    for sx, c in ((-1, 'red'), (1, 'yellow')): p.tube([(sx * .055, .02 * sx, -.012), (sx * .09, .05, -.022), (sx * .14, .03, -.016), (sx * .19, .06, -.012)], .0024, c, 6); p.tube([(sx * .03, .04, -.012), (sx * .05, .11, -.024), (sx * .02, .19, -.018), (sx * .04, .25, -.012)], .0024, c, 6)
    out.append(p.done()); return out

# ---------------------------------------------------------------- the roadside and the chop shop
def road():
    out = []; new = lambda n, res=1.: Prop(n, res)
    # the toolbox: pressed steel, a lid with a ridge, two latches, a folding handle, corners worn bare
    p = new('toolbox', 1.5); p.box((0, .098, 0), (.48, .19, .21), 'red', .007); p.box((0, .012, 0), (.488, .02, .218), 'black', .004); p.box((0, .206, 0), (.488, .034, .218), 'red', .010, seg=3); p.box((0, .226, 0), (.44, .014, .11), 'red', .006)
    for x in (-.15, .15):
        for z in (-.111, .111): p.box((x, .176, z), (.034, .062, .007), 'steel', .002); p.box((x, .152, z * 1.03), (.024, .018, .008), 'chrome', .003)
        p.box((x * .72, .238, 0), (.03, .022, .03), 'dull', .003)
    p.tube([(-.108, .238, 0), (-.112, .262, .004), (-.09, .276, .006), (0, .279, .006), (.09, .276, .006), (.112, .262, .004), (.108, .238, 0)], .0085, 'chrome', 10); [p.box((x, .06, 0), (.004, .09, .17), 'red', .001) for x in (-.243, .243)]; out.append(p.done())
    # a bottle jack: base, body, tank, ram and saddle, the pump's socket and its valve
    p = new('jack', 1.4); p.box((0, .010, 0), (.135, .02, .125), 'red', .006); p.lathe((0, 0, 0), 'y', [(.018, .052), (.03, .047), (.15, .047), (.158, .043), (.164, .032)], 'red', 32); p.can((0, .17, 0), 'y', .034, .018, 'dull', .003, 8); p.can((0, .205, 0), 'y', .019, .075, 'chrome'); p.can((0, .243, 0), 'y', .0115, .05, 'steel'); p.lathe((0, .268, 0), 'y', [(-.006, .02), (-.002, .028), (.010, .029), (.012, .026), (.009, .01)], 'dull', 24)
    p.can((-.062, .045, 0), 'y', .015, .06, 'dull'); p.can((-.062, .083, 0), 'y', .009, .03, 'chrome'); p.box((-.062, .102, 0), (.03, .026, .03), 'red', .006); p.tube([(-.062, .102, 0), (-.13, .125, .02), (-.24, .165, .05)], .0095, 'dull', 12); p.tube([(-.21, .154, .043), (-.27, .176, .058)], .0135, 'rubber', 12); p.can((.0, .035, -.052), 'z', .007, .02, 'chrome'); out.append(p.done())
    # the lug wrench and the combination wrench: from his hand at 0 out along z
    p = new('lugwrench', 1.2); p.tube([(0, 0, -.05), (0, 0, .16), (0, 0, .345)], .0088, 'steel', 14, 3); p.can((0, 0, -.005), 'z', .0135, .10, 'rubber', .003); p.lathe((0, 0, .36), 'x', [(-.045, .008), (-.045, .0125), (-.044, .0140), (-.008, .0145), (.008, .0145), (.044, .014), (.045, .0125), (.045, .008), (.03, .0075), (-.03, .0075), (-.045, .008)], 'chrome', 24, close=False); out.append(p.done())
    p = new('wrench', 1.2); p.box((0, 0, .11), (.017, .0065, .17), 'chrome', .003); p.box((0, 0, .11), (.009, .0078, .13), 'steel', .001)
    p.lathe((0, 0, .0), 'y', [(-.006, .0105), (-.006, .017), (-.004, .019), (.004, .019), (.006, .017), (.006, .0105), (-.006, .0105)], 'chrome', 24, close=False); p.can((0, 0, .222), 'y', .019, .0095, 'chrome', .002, 24); [p.box((sx * .0145, 0, .245), (.0095, .0095, .034), 'chrome', .003, (0, sx * -7, 0)) for sx in (-1, 1)]; out.append(p.done())
    p = new('lugnut', .9); p.can((-.0025, 0, 0), 'x', .0132, .025, 'chrome', .0022, 6); p.can((.0105, 0, 0), 'x', .0172, .005, 'chrome', .001, 24); out.append(p.done())
    # what is behind the wheel: a drilled disc with its hat, the five studs, the caliper on its bracket (the outer face to -x)
    p = new('rotor', 1.8); p.lathe((0, 0, 0), 'x', [(.028, .150), (.028, .152), (.008, .152), (.0065, .150), (.0065, .082), (-.028, .076), (-.031, .070), (-.031, .034), (-.040, .032), (-.043, .026), (-.043, .001)], 'rust', 48, close=False); p.lathe((0, 0, 0), 'x', [(.0055, .146), (.0055, .088)], 'steel', 48, close=False); p.lathe((0, 0, 0), 'x', [(.03, .148), (.032, .08), (.05, .06), (.12, .055)], 'iron', 32)
    for i in range(5): a = (.5 + i / 5) * 2 * pi; p.can((-.052, math.cos(a) * .052, math.sin(a) * .052), 'x', .0062, .045, 'dull', .001, 12)
    for i in range(18): a = i / 18 * 2 * pi; r = .102 + .016 * (i % 3); p.can((.0052, math.cos(a) * r, math.sin(a) * r), 'x', .0042, .002, 'iron', .0002, 10)
    p.box((.012, .045, -.135), (.075, .13, .062), 'iron', .014, (20, 0, 0), 3); p.box((-.028, .045, -.135), (.018, .10, .05), 'iron', .007, (20, 0, 0)); [p.can((-.036, .045 + s * .03, -.135 + s * .011), 'x', .009, .012, 'dull', .002, 6) for s in (-1, 1)]; p.tube([(.05, .06, -.16), (.08, .12, -.20), (.12, .14, -.17), (.16, .15, -.10)], .0065, 'rubber', 10); out.append(p.done())
    # the battery: case with ribs, the lid, a handle strap, printed label, lead posts with a red ring and a black one
    label('battery', 512, 160, lambda d, f: (d.rectangle([0, 0, 512, 34], fill=(180, 24, 18)), d.text((20, 44), '12V', font=f(70), fill=(245, 200, 40)), d.text((190, 50), '650 CCA', font=f(46), fill=(235, 235, 235)), lines(d, 190, 112, 280, 3, 14, (150, 150, 150), 4)), (18, 18, 20)); label('caution', 256, 96, lambda d, f: (d.rectangle([0, 0, 256, 34], fill=(20, 20, 20)), d.text((46, 2), 'CAUTION', font=f(26), fill=(245, 200, 40)), lines(d, 14, 44, 220, 4, 12, (30, 30, 30), 4)), (240, 196, 40))
    p = new('battery', 1.4); p.box((0, -.02, 0), (.26, .16, .17), 'black', .006); [p.box((x, -.03, s * .0855), (.007, .11, .004), 'black', .001) for x in np.linspace(-.115, .115, 9) for s in (-1, 1)]; p.box((0, .065, 0), (.268, .03, .178), 'black', .007); p.box((0, .082, .03), (.20, .012, .07), 'black', .004); p.print('battery', (.12, -.082, .0885), (-.24, 0, 0), (0, .095, 0)); p.print('caution', (-.09, .0885, .0), (.18, 0, 0), (0, 0, .058))
    for sx, c in ((1, 'red'), (-1, 'grey')): p.can((sx * .08, .084, -.03), 'y', .017, .006, c); p.lathe((sx * .08, .087, -.03), 'y', [(0, .0105), (.02, .0088), (.021, .0075)], 'dull', 20)
    out.append(p.done())
    # the radiator (1.2 wide, 0.5 tall): core, tanks, side posts, bolts; the neck with its cap; a ribbed hose with clamps
    p = new('radiator', 1.6); p.box((0, 0, 0), (1.10, .40, .034), 'fins', .002); p.box((0, .222, 0), (1.2, .058, .066), 'black', .014, seg=3); p.box((0, -.222, 0), (1.2, .058, .066), 'black', .014, seg=3); [p.box((x, 0, 0), (.026, .42, .046), 'dull', .004) for x in (-.565, .565)]; [p.box((x, .222, 0), (.012, .066, .072), 'black', .003) for x in np.linspace(-.52, .52, 11)]; [p.box((0, y, -.018), (1.10, .004, .004), 'dull', .001) for y in np.linspace(-.18, .18, 9)]; out.append(p.done())
    p = new('neck', 1.1); p.lathe((0, 0, 0), 'y', [(-.05, .025), (.0, .025), (.006, .030), (.010, .030), (.010, .019), (-.02, .018), (-.03, .001)], 'dull', 28, close=False); out.append(p.done()); p = new('radcap', 1.1); p.lathe((0, .012, 0), 'y', [(-.012, .031), (-.010, .034), (.004, .034), (.008, .030), (.009, .018), (.013, .016), (.013, .001)], 'chrome', 28, close=False); [p.box((s * .036, .006, 0), (.018, .008, .026), 'chrome', .003) for s in (-1, 1)]; out.append(p.done())
    p = new('hose'); p.lathe((0, 0, 0), 'y', [(-.13 + .26 * i / 40, .0235 + (.0018 if i % 2 else 0) * (4 < i < 36)) for i in range(41)], 'rubber', 20); [(p.can((0, y, 0), 'y', .0265, .012, 'steel', .001), p.box((.028, y, 0), (.012, .012, .02), 'dull', .002)) for y in (-.112, .112)]; out.append(p.done())
    # the jump starter: a steel cart on two wheels, its handle, louvres, a meter, the switch's box, printed front
    def face(d, f):
        d.rectangle([0, 0, 512, 70], fill=(24, 24, 26)); d.text((26, 10), 'BATTERY CHARGER', font=f(38), fill=(245, 196, 40)); d.ellipse([150, 96, 362, 308], fill=(235, 234, 226), outline=(20, 20, 20), width=9); d.arc([176, 122, 336, 282], 200, 340, fill=(30, 140, 60), width=12); d.arc([176, 122, 336, 282], 305, 340, fill=(190, 30, 20), width=12); d.line([256, 206, 316, 146], fill=(180, 20, 20), width=6); d.text((216, 224), 'AMPS', font=f(26), fill=(20, 20, 20)); d.text((26, 336), '12V  START 200A', font=f(38), fill=(20, 20, 20)); lines(d, 26, 398, 440, 5, 20, (40, 40, 40), 5)
    label('charger', 512, 512, face, (206, 140, 22))
    p = new('charger', 2.); p.box((0, .43, 0), (.35, .56, .30), 'yellow', .012, seg=3); p.box((0, .73, 0), (.36, .05, .31), 'black', .012, seg=3); p.box((0, .135, 0), (.36, .04, .31), 'black', .006)
    for s in (-1, 1): p.print('charger', (.15 * s, .37, s * .1512), (-.30 * s, 0, 0), (0, .30, 0)); [p.box((0, .20 + i * .024, s * .151), (.24, .008, .006), 'black', .002) for i in range(6)]
    for sx in (-1, 1):
        p.can((sx * .195, .10, -.09), 'x', .10, .045, 'rubber', .012, 32); p.can((sx * .212, .10, -.09), 'x', .055, .02, 'grey', .004, 24); p.can((sx * .225, .10, -.09), 'x', .014, .01, 'chrome'); p.tube([(sx * .15, .70, -.15), (sx * .15, .90, -.20), (sx * .15, .99, -.23)], .011, 'chrome', 12)
        p.box((sx * .14, .06, .12), (.03, .12, .03), 'black', .005)
    p.tube([(-.15, .985, -.229), (-.145, 1.0, -.234), (-.12, 1.006, -.236), (.12, 1.006, -.236), (.145, 1.0, -.234), (.15, .985, -.229)], .011, 'chrome', 12); p.can((0, 1.006, -.236), 'x', .0165, .18, 'rubber', .003); p.can((0, .10, -.09), 'x', .009, .39, 'steel')
    p.lathe((-.07, .755, .03), 'y', [(0, .046), (.018, .046), (.022, .042), (.022, .036), (.014, .035)], 'chrome', 28, close=False); p.box((.09, .762, 0), (.07, .018, .09), 'black', .004); p.box((.09, .782, 0), (.026, .034, .04), 'red', .006, (14, 0, 0)); out.append(p.done())
    # the clamps: insulated grips up, copper jaws down, the spring and its pin
    for nm, c in (('clamp-red', 'red'), ('clamp-black', 'black')):
        p = new(nm, 1.1)
        for s in (-1, 1): p.tube([(s * .012, .005, 0), (s * .022, .035, 0), (s * .030, .075, 0), (s * .027, .105, 0)], .0095, c, 12); p.box((s * .012, -.022, 0), (.0065, .06, .022), 'copper', .002, (0, 0, s * -9)); [p.box((s * .0045, -.036 - i * .006, 0), (.004, .0028, .02), 'copper', .0005) for i in range(3)]
        p.can((0, .004, 0), 'z', .0125, .024, 'steel'); p.can((0, .004, 0), 'z', .0045, .034, 'dull'); p.tube([(.027, .10, 0), (.032, .13, 0), (.028, .155, .004)], .0085, c, 10); out.append(p.done())
    # the coolant: a blow-molded jug with its handle, grooves, printed label and neck; the tank in the car with its marks
    label('coolant', 384, 320, lambda d, f: (d.rectangle([0, 0, 384, 84], fill=(18, 96, 60)), d.text((22, 14), 'COOLANT', font=f(62), fill=(255, 255, 255)), d.text((22, 98), 'ANTIFREEZE', font=f(42), fill=(18, 60, 110)), d.ellipse([226, 156, 366, 296], fill=(245, 196, 40)), d.text((250, 196), '50/50', font=f(38), fill=(20, 20, 20)), lines(d, 22, 166, 180, 7, 19, (90, 90, 100), 5)), (238, 240, 240))
    def jug(u, v):
        a = u * 2 * pi; c, s_ = math.cos(a), math.sin(a); q = lambda t, e: math.copysign(abs(t) ** e, t); y = -.15 + .27 * v; k = 1 if v < .72 else 1 - ((v - .72) / .28) ** 2 * .62; g = 1 - .02 * (math.sin(v * 60) > .7) * (v < .12 or .62 < v < .72); return (q(c, .45) * .066 * k * g, y, q(s_, .45) * .096 * k * g - .06 * (1 - k) * 1.0)
    p = new('jug', 1.5); p.grid(jug, 44, 36, 'jug', wrapu=True); p.s = 0; p.grid(lambda u, v: tuple(np.array(jug(u, 0)) * (v, 1, v)), 44, 3, 'jug', wrapu=True); p.can((0, .135, -.058), 'y', .0215, .05, 'jug'); p.lathe((0, .16, -.058), 'y', [(-.012, .019), (.018, .019), (.018, .015), (-.01, .015)], 'milk', 24, close=False); p.tube([(0, .10, .0), (0, .148, .012), (0, .15, .05), (0, .10, .092), (0, .03, .097)], .0135, 'jug', 14)
    for s in (-1, 1): p.print('coolant', (s * .0668, -.12, s * -.072), (0, 0, s * .144), (0, .135, 0))
    out.append(p.done())
    label('marks', 192, 320, lambda d, f: ([d.rectangle([10, 24 + i * 27, 60 if i % 5 == 0 else 40, 28 + i * 27], fill=(20, 20, 24)) for i in range(11)], d.text((74, 50), 'MAX', font=f(38), fill=(20, 20, 24)), d.text((74, 214), 'MIN', font=f(38), fill=(20, 20, 24))), (196, 200, 194))
    p = new('tank', 1.3); p.box((0, .165, -.035), (.20, .34, .062), 'milk', .02, seg=3); p.box((0, .345, -.035), (.13, .03, .055), 'milk', .012, seg=3); p.lathe((0, .355, -.035), 'y', [(0, .034), (.008, .036), (.024, .036), (.028, .032), (.028, .001)], 'black', 28, close=False); [p.box((math.cos(a) * .036, .371, -.035 + math.sin(a) * .036), (.007, .02, .007), 'black', .002, (0, -math.degrees(a), 0)) for a in np.linspace(0, 2 * pi, 12, False)]
    p.box((-.052, .165, -.004), (.006, .33, .010), 'milk', .002); p.box((.052, .165, -.004), (.006, .33, .010), 'milk', .002); p.box((0, .165, -.003), (.098, .325, .003), 'glass', .0005); p.print('marks', (.098, .02, -.0025), (-.04, 0, 0), (0, .29, 0)); p.tube([(-.10, .05, -.04), (-.14, .04, -.05), (-.17, -.02, -.06)], .011, 'rubber', 12); p.can((-.115, .046, -.043), 'x', .0145, .008, 'steel'); out.append(p.done())
    # the shop: an impact driver (its socket turns on its own) and a jack stand 0.4 tall
    p = new('impact', 1.4); p.lathe((0, .03, 0), 'z', [(-.018, .020), (-.014, .032), (.0, .037), (.06, .037), (.074, .036), (.085, .041), (.125, .041), (.135, .038)], 'red', 32); p.lathe((0, .03, 0), 'z', [(.134, .036), (.14, .037), (.175, .034), (.20, .024), (.222, .019), (.226, .013)], 'dull', 32); p.lathe((0, .03, 0), 'z', [(.086, .0425), (.09, .0435), (.12, .0435), (.124, .0425)], 'rubber', 32, close=False); [p.box((s * .036, .03, .01 + i * .009), (.004, .03, .004), 'black', .001) for s in (-1, 1) for i in range(5)]
    def grip(u, v): a = u * 2 * pi; y = .01 - .118 * v; return (math.sin(a) * (.0175 + .002 * math.sin(v * 9)), y, .020 + .024 * v * .35 + math.cos(a) * (.0255 + .0025 * math.sin(v * 8 + 1)))
    p.grid(grip, 24, 14, 'rubber', wrapu=True); p.box((0, -.018, .052), (.013, .036, .013), 'black', .005, (10, 0, 0)); p.box((0, -.112, .034), (.062, .016, .098), 'red', .006); p.box((0, -.138, .036), (.07, .04, .108), 'black', .009, seg=3); p.box((0, -.138, .036), (.0715, .012, .09), 'red', .002); out.append(p.done())
    p = new('jackstand', 1.4); h = .4
    for a in range(4):
        t = (a + .5) * pi / 2; c, s_ = math.cos(t), math.sin(t); p.tube([(c * .035, .22, s_ * .035), (c * .10, .10, s_ * .10), (c * .155, .008, s_ * .155)], .013, 'red', 4, 3); p.box((c * .158, .006, s_ * .158), (.05, .012, .05), 'red', .003, (0, -math.degrees(t), 0))
    p.lathe((0, .20, 0), 'y', [(-.05, .042), (-.045, .046), (.05, .036), (.056, .032)], 'red', 24); p.box((0, .29, 0), (.034, .20, .022), 'dull', .003); [p.box((.0185, .235 + i * .02, 0), (.006, .010, .02), 'dull', .001, (0, 0, 24)) for i in range(7)]; p.box((0, .388, 0), (.13, .014, .05), 'dull', .004); [p.box((s * .06, .40, 0), (.014, .026, .05), 'dull', .004) for s in (-1, 1)]; p.tube([(.04, .225, 0), (.075, .23, 0), (.12, .20, 0)], .006, 'chrome', 10); out.append(p.done()); return out

# ---------------------------------------------------------------- one set of pictures, and the files
# ---------------------------------------------------------------- what a detective finds on the ground (Jan 2, 2027: real things, not yellow squares)
def case():
    out = []; new = lambda n, res=1.: Prop(n, res); rng = np.random.default_rng(4)
    # a glove, palm down, the fingers a little curled
    p = new('glove', 1.3); p.pillow((0, .022, 0), (.105, .044, .125), 'hide', .45, 16, .006, None, .0015, 2)
    for i, (x, l, a) in enumerate(((-.040, .070, -7), (-.014, .086, -2), (.014, .082, 3), (.039, .064, 9))):
        t = math.radians(a); q = lambda k, y: (x + math.sin(t) * k, y, .052 + math.cos(t) * k); p.tube([q(0, .024), q(l * .45, .030), q(l * .8, .022), q(l, .013)], .0125, 'hide', 14, 5, lambda v: 1 - .25 * max(0, v - .8) / .2)
    p.tube([(.045, .022, -.02), (.068, .024, .008), (.078, .018, .036), (.080, .014, .052)], .0135, 'hide', 14, 5, lambda v: 1 - .25 * max(0, v - .8) / .2)
    p.lathe((0, .021, -.095), 'z', [(-.018, .040), (-.016, .0445), (.016, .0445), (.036, .043)], 'nylon', 28, (1, .44)); p.box((0, .0415, -.088), (.052, .005, .024), 'web', .002); out.append(p.done())
    # a padlock forced open: the shackle bent out of its hole
    p = new('lock', 1.2); p.box((0, .014, 0), (.062, .028, .05), 'brass', .005); p.box((0, .014, 0), (.0635, .020, .044), 'dull', .003); p.can((0, .0285, -.004), 'y', .0085, .002, 'dull', .0004); p.box((0, .0298, -.004), (.0018, .001, .010), 'black', .0002)
    p.tube([(-.021, .014, .02), (-.021, .014, .046), (-.012, .016, .066), (.010, .020, .070), (.030, .027, .058), (.037, .031, .036)], .0052, 'chrome', 14, 7); [p.box((x, .0285, z), (.022, .0008, .0016), 'chrome', .0003, (0, a, 0)) for x, z, a in ((.014, .012, 38), (-.016, .016, -24), (.018, -.016, 62))]; out.append(p.done())
    # a wallet, open and empty
    p = new('wallet', 1.2)
    for sx in (-1, 1):
        p.box((sx * .052, .0075 + (.004 if sx > 0 else 0), 0), (.100, .008, .088), 'leather', .0035, (0, 0, 6 if sx > 0 else 0)); [p.box((sx * .054, .0125 + k * .0012 + (.0045 if sx > 0 else 0), -.012 - k * .010), (.086, .0016, .058 - k * .012), 'leather', .0006, (0, 0, 6 if sx > 0 else 0)) for k in range(3)]
    p.box((0, .006, 0), (.016, .006, .088), 'leather', .0025); p.box((-.050, .017, .006), (.084, .0008, .050), 'paper', .0002, (0, 9, 0)); out.append(p.done())
    # a cap on its side of the street
    p = new('cap', 1.2); R = .088
    p.grid(lambda u, v: ((lambda a, e: (math.cos(a) * math.cos(e) * R * (1 - .02 * abs(math.sin(a * 3))), .004 + math.sin(e) * .098, math.sin(a) * math.cos(e) * R * 1.12))(u * 2 * pi, v * pi / 2 * .995)), 36, 14, 'cap', wrapu=True); p.can((0, .102, 0), 'y', .007, .006, 'cap', .002)
    for top in (1, 0): p.grid(lambda u, v, top=top: ((lambda a, k: (math.sin(a) * (R * .97 + k * .012), .010 - .018 * (math.sin(a) ** 2) * .5 + .006 * k + (.0022 if top else -.0022) + .006, math.cos(a) * R * 1.08 + k * .066 * math.cos(a * .95)))((u - .5) * 2.3, v)), 20, 6, 'cap', flip=not top)
    p.grid(lambda u, v: ((lambda a: (math.sin(a) * (R * .97 + .012), .022 - .009 * (math.sin(a) ** 2) + (.0022 if v > .5 else -.0022), math.cos(a) * R * 1.08 + .066 * math.cos(a * .95)))((u - .5) * 2.3)), 20, 1, 'cap')
    for k in range(3): a = k * pi / 3; p.tube([(math.cos(a) * math.cos(e) * R * 1.005, .004 + math.sin(e) * .0990, math.sin(a) * math.cos(e) * R * 1.125) for e in np.linspace(.02, pi - .02, 13)], .0011, 'web', 6, 2)
    out.append(p.done())
    # a phone face up, somebody calling
    label('screen', 300, 620, lambda d, f: (d.rectangle([0, 0, 300, 620], fill=(12, 20, 34)), d.ellipse([95, 110, 205, 220], fill=(64, 92, 130)), d.ellipse([125, 130, 175, 180], fill=(190, 205, 222)), d.pieslice([112, 176, 188, 250], 180, 360, fill=(190, 205, 222)), d.text((150, 270), 'MISSED CALL', font=f(30), fill=(236, 240, 246), anchor='mm'), d.text((150, 50), '9:40', font=f(50), fill=(236, 240, 246), anchor='mm'), d.ellipse([50, 470, 120, 540], fill=(200, 50, 44)), d.ellipse([180, 470, 250, 540], fill=(50, 170, 90))), (12, 20, 34))
    p = new('phone', 1.4); p.box((0, .0048, 0), (.076, .009, .156), 'black', .0042, None, 3); p.print('screen', (-.0345, .0096, -.0735), (.069, 0, 0), (0, 0, .147)); p.box((.0385, .0052, .03), (.0012, .003, .022), 'dull', .0004)
    for a in ((.012, .030, .034, .060), (.012, .030, -.006, .056), (.012, .030, .030, .018)): p.tube([(a[0], .0099, a[1]), ((a[0] + a[2]) / 2 + .003, .0099, (a[1] + a[3]) / 2), (a[2], .0099, a[3])], .0003, 'white', 5, 2)
    out.append(p.done())
    # a sleeve torn off at the shoulder
    p = new('sleeve', 1.2)
    def cloth(u, v): a = u * 2 * pi; w = .062 + .022 * v; rip = (.016 * math.sin(a * 5 + 1) + .010 * math.sin(a * 11)) * max(0, v - .86) / .14; return (math.cos(a) * w * (1 + .05 * math.sin(v * 19 + a)) + .02 * math.sin(v * 3.2), .003 + (.5 + .5 * math.sin(a)) * (.030 + .012 * math.sin(v * 15 + 1) + .008 * math.sin(v * 31 + a * 2)), (v - .5) * .36 + rip)
    p.grid(cloth, 40, 44, 'denim', wrapu=True); p.grid(lambda u, v: tuple(np.array(cloth(u, v)) * (1, 1, 1) + (0, .0012 - .0024 * (.5 + .5 * math.sin(u * 2 * pi)), .0)), 40, 44, 'denim', wrapu=True, flip=True)
    p.lathe((.0, .018, -.176), 'z', [(-.014, .060), (-.012, .064), (.014, .064), (.016, .061)], 'denim', 32, (1, .30), close=False); [p.can((.062 + .0, .020, -.176), 'x', .006, .004, 'brass', .001)]; out.append(p.done(False))
    # a corner off a bumper, the paint cracked at the break
    p = new('bumper', 1.2)
    for k, (m, dy) in enumerate((('paint', 0), ('black', -.005))): p.grid(lambda u, v, dy=dy: ((lambda a, b: (math.sin(a) * (.30 + .02 * b) - .05, .010 + dy + .085 * math.sin(b * 1.45) + .004 * math.sin(a * 23) * (u > .93 or u < .07), .20 - math.cos(a) * .22 + b * .12 + .012 * math.sin(a * 17) * (v > .9)))((u - .4) * 1.5, v)), 36, 14, m, flip=bool(k))
    p.box((-.02, .030, .030), (.12, .016, .014), 'black', .003, (0, -8, 0)); p.tube([(.10, .02, .05), (.13, .012, .10), (.12, .006, .15)], .0035, 'black', 8); out.append(p.done(False))
    # what is left of a headlight, and the corner of a plate
    label('plate', 260, 200, lambda d, f: (d.rectangle([0, 0, 260, 26], fill=(40, 72, 140)), d.text((18, 46), '7K4', font=f(104), fill=(28, 44, 92))), (226, 228, 224))
    p = new('headlight', 1.2); p.grid(lambda u, v: ((lambda a, e: (math.cos(a) * math.sin(e) * .085, .060 - math.cos(e) * .056, math.sin(a) * math.sin(e) * .065))(u * 2 * pi * .72, .12 + v * 1.35)), 30, 10, 'chrome'); p.grid(lambda u, v: ((lambda a, e: (math.cos(a) * math.sin(e) * .088, .060 - math.cos(e) * .059, math.sin(a) * math.sin(e) * .068))(u * 2 * pi * .72, .12 + v * 1.35)), 30, 10, 'black', flip=True); p.can((0, .024, 0), 'y', .010, .026, 'shard')
    for i in range(16):
        a, d_, q = rng.uniform(0, 6.3), rng.uniform(.08, .17), rng.uniform(.012, .032); p.box((math.cos(a) * d_, .004, math.sin(a) * d_ * .8), (q, .0035, q * rng.uniform(.5, 1)), 'shard', .0008, (rng.uniform(-9, 9), rng.uniform(0, 180), rng.uniform(-9, 9)))
    p.box((-.13, .006, .06), (.104, .0022, .080), 'white', .0008, (0, 0, 4)); p.print('plate', (-.181, .0036, .021), (.1018, .0071, 0), (0, 0, .078)); out.append(p.done(False))
    # a shoe print in mud: three soles
    def sole(k): w = .046 - .012 * math.exp(-((k - .42) / .13) ** 2) - .004 * (k > .8); return w * math.sqrt(max(0, 1 - abs(k * 2 - 1) ** 5)), .006 * math.sin(k * 3)
    for nm, step, gap in (('print-boot', .034, .30), ('print-sneaker', .017, .16), ('print-dress', .0, .0)):
        p = new(nm, 1.2); L_ = .30
        if step:
            n = int(L_ / step)
            for i in range(n):
                k = (i + .5) / n; w, c = sole(k)
                if w < .008 or (nm == 'print-boot' and .36 < k < .46): continue
                cells = 2 if nm == 'print-boot' else 1
                for j in range(cells): p.box((c + (j - (cells - 1) / 2) * w, .002, (k - .5) * L_), (2 * w / cells * .86, .005, step * (1 - gap)), 'mud', .0012, (0, (16 if j else -16) if cells > 1 else 10 * math.sin(i * 1.3), 0))
        else:
            for k0, k1 in ((0.005, .30), (.42, .995)): p.grid(lambda u, v, k0=k0, k1=k1: ((lambda k: (sole(k)[1] + (u * 2 - 1) * max(.004, sole(k)[0]) * .86 * (1 if k0 > .1 else .82), .0035, (k - .5) * L_))(k0 + (k1 - k0) * v)), 10, 18, 'mud')
        for i in range(9): a = rng.uniform(0, 6.3); p.pillow((math.cos(a) * rng.uniform(.04, .07), .002, math.sin(a) * rng.uniform(.08, .17)), (.012, .004, .014), 'mud', .5, 4)
        out.append(p.done(False))
    # the store camera's tape, and a locker key on its tag
    label('cam', 320, 120, lambda d, f: (d.text((16, 14), 'CAMERA 2', font=f(40), fill=(30, 30, 34)), d.text((16, 66), '9:30 - 10:00', font=f(32, False), fill=(60, 60, 66))), (232, 229, 216))
    p = new('camtape', 1.2); p.box((0, .0125, 0), (.187, .025, .103), 'black', .003); p.print('cam', (-.06, .0254, .008), (.12, 0, 0), (0, 0, .036)); [p.can((x, .0252, -.022), 'y', .0165, .0012, 'glass', .0003) for x in (-.045, .045)]; [p.can((x, .0256, -.022), 'y', .009, .0012, 'white', .0003, 12) for x in (-.045, .045)]; out.append(p.done(False))
    label('tag', 200, 120, lambda d, f: d.text((100, 60), 'No. 27', font=f(48), fill=(250, 248, 240), anchor='mm'), (176, 60, 22))
    p = new('lockerkey', 1.2); p.can((0, .0035, 0), 'y', .0135, .0028, 'brass', .0008); p.box((0, .0035, .030), (.0085, .0026, .038), 'brass', .0008); [p.box((.0052, .0035, z), (.005, .0024, .0038), 'brass', .0006) for z in (.026, .034, .042)]; p.tube([(math.cos(a) * .014, .0035 + .003 * math.sin(a), -.018 + math.sin(a) * .014) for a in np.linspace(0, 2 * pi, 13)], .0009, 'chrome', 6, 2)
    p.box((.012, .004, -.060), (.062, .0045, .040), 'red', .002, (0, 12, 0)); p.print('tag', (-.0135, .00655, -.0715), (.0555, 0, -.0118), (.0066, 0, .0313)); out.append(p.done(False))
    # a spray can on its side, a stencil torn across, a carton somebody emptied, and the slip somebody signed
    label('krill', 420, 260, lambda d, f: (d.rectangle([0, 150, 420, 200], fill=(232, 226, 210)), d.text((24, 40), 'STREET', font=f(74), fill=(240, 236, 224)), d.text((24, 156), 'FLAT BLACK', font=f(36), fill=(30, 30, 34))), (22, 92, 110))
    p = new('spraycan', 1.3); p.lathe((0, .033, 0), 'x', [(-.095, .026), (-.094, .0315), (-.088, .0325), (.066, .0325), (.070, .0315), (.080, .020), (.083, .012), (.088, .0118)], 'dull', 32); p.can((.094, .033, 0), 'x', .0075, .012, 'white'); p.can((.1005, .033, 0), 'x', .0055, .003, 'black', .0005)
    p.print('krill', (-.080, .033, -.0332), (.138, 0, 0), (0, 0, 0), lambda u, v: np.array([0, math.sin((v - .0) * pi * .9) * .0332, .0332 - math.cos(v * pi * .9) * .0332]), 14); p.pillow((.13, .001, .01), (.09, .003, .06), 'black', .5, 10, 0, None, .001, 5); out.append(p.done(False))
    label('wall', 420, 300, lambda d, f: (d.rectangle([0, 0, 420, 300], fill=(196, 160, 104)), d.polygon([(40, 300), (150, 60), (240, 300)], fill=(18, 18, 20)), d.polygon([(190, 300), (300, 20), (410, 300)], fill=(18, 18, 20)), d.ellipse([20, 20, 96, 96], fill=(18, 18, 20)), [d.ellipse([x, y, x + 9, y + 12], fill=(18, 18, 20)) for x, y in ((120, 200), (260, 250), (330, 120), (90, 250))]), (196, 160, 104))
    p = new('stencil', 1.3); p.box((-.02, .003, 0), (.30, .0025, .21), 'manila', .0006, (0, 0, 1)); p.print('wall', (-.166, .0038, -.10), (.292, .005, 0), (0, 0, .20)); p.box((.165, .010, .03), (.06, .0025, .15), 'manila', .0006, (0, 9, 14)); out.append(p.done(False))
    p = new('carton', 1.3); W_, H_, D_ = .36, .24, .28
    for sx in (-1, 1): p.box((sx * W_ / 2, H_ / 2, 0), (.006, H_, D_), 'manila', .001); p.box((sx * (W_ / 2 + .055), H_ - .012, 0), (.125, .005, D_ * .98), 'manila', .001, (0, 0, sx * -24))
    for sz in (-1, 1): p.box((0, H_ / 2, sz * D_ / 2), (W_, H_, .006), 'manila', .001); p.box((0, H_ + .03, sz * (D_ / 2 + .035)), (W_ * .98, .005, .11), 'manila', .001, (sz * -50, 0, 0))
    p.box((0, .004, 0), (W_, .006, D_), 'manila', .001); p.box((0, H_ * .5, -D_ / 2 - .0036), (.05, H_ * .98, .001), 'tape', .0003); label('store', 300, 170, lambda d, f: (d.text((16, 14), 'DELIVER TO', font=f(26), fill=(40, 40, 44)), d.text((16, 52), 'CORNER STORE', font=f(34), fill=(20, 20, 24)), lines(d, 16, 108, 250, 3, 18, (90, 90, 96), 5)), (236, 232, 220)); p.print('store', (.045, .07, -D_ / 2 - .0038), (.12, 0, 0), (0, .068, 0)); out.append(p.done(False))
    label('signed', 300, 400, lambda d, f: (d.text((22, 20), 'DELIVERY SLIP', font=f(30), fill=(30, 30, 36)), lines(d, 22, 76, 250, 8, 24, (120, 118, 112), 4), d.line([22, 340, 278, 340], fill=(60, 60, 66), width=3), d.line([(40, 322), (62, 282), (78, 330), (100, 290), (118, 326), (150, 300), (170, 328), (204, 292), (222, 326), (262, 306)], fill=(28, 44, 130), width=6)), (240, 236, 214))
    p = new('slip', 1.3); p.grid(lambda u, v: ((u - .5) * .105, .003 + .010 * (u - .5) ** 2 * 4 + .004 * v * v, (v - .5) * .14), 6, 6, 'paper'); base = np.array((-.0525, .0137, -.07)); p.print('signed', base, (0, 0, 0), (0, 0, 0), lambda u, v: np.array(((u - .5) * .105, .0036 + .010 * (u - .5) ** 2 * 4 + .004 * v * v, (v - .5) * .14)) - np.array((-.0525, .0137, -.07)), 6); out.append(p.done(False))
    # the small folded card that stays where something was found
    for k in range(1, 9):
        label('n%d' % k, 160, 200, lambda d, f, k=k: d.text((80, 100), str(k), font=f(150), fill=(20, 20, 22), anchor='mm'), (214, 168, 20)); p = new('marker%d' % k, .8); q = math.degrees(math.atan2(.045, .13))
        for s_ in (-1, 1): p.box((0, .064, s_ * .0235), (.105, .138, .003), 'marker', .001, (s_ * q * -1, 0, 0))
        for s_ in (-1, 1): p.print('n%d' % k, (-.043 * -s_ if s_ > 0 else -.043, .008, s_ * .0465), ((.086 if s_ < 0 else -.086), 0, 0), (0, .112, s_ * -.0385))
        out.append(p.done(False))
    return out

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.use_denoising = False; w = bpy.data.worlds.new('w'); sc.world = w
    obs = {'ems': ems, 'road': road, 'case': case}[KIT](); at = {}; tot = 0
    for i, o in enumerate(obs):   # apart, so no tool darkens another
        at[o.name] = B(((i % 8) * 3., 0, (i // 8) * 3.)); o.location = at[o.name]; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; me = o.data; sheet = me.uv_layers.new(name='sheet'); me.uv_layers.active = sheet
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=0, area_weight=.2, scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
        sheet = me.uv_layers['sheet']; U = np.empty(len(me.loops) * 2, np.float32); sheet.data.foreach_get('uv', U); T = U.reshape(-1, 3, 2); e, f = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]; ua = np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]).sum() / 2; ar = sum(p.area for p in me.polygons); U *= math.sqrt(ar / ua) * o['res']; sheet.data.foreach_set('uv', U); tot += len(me.polygons)
    bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(shape_method='CONCAVE', rotate=True, margin_method='FRACTION', margin=.0016, scale=True); bpy.ops.object.mode_set(mode='OBJECT'); print(KIT, len(obs), 'tools', tot, 'triangles', flush=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.duplicate(); bpy.ops.object.join(); one = bpy.context.view_layer.objects.active; [setattr(o, 'hide_render', True) for o in obs]   # baked as one: a picture this size is slow to fill once per tool
    if len(sys.argv) > 3: return
    mats = [m for m in bpy.data.materials if m.use_nodes]; tg = []
    for m in mats: t = m.node_tree.nodes.new('ShaderNodeTexImage'); m.node_tree.nodes.active = t; t.select = True; tg.append(t)
    def bake(kind, size, samples):
        t0 = time.time()
        im = bpy.data.images.new('to', size, size, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
        for t in tg: t.image = im
        sc.cycles.samples = samples; sc.render.bake.margin = 10; sc.render.bake.margin_type = 'EXTEND'; bpy.ops.object.select_all(action='DESELECT'); one.select_set(True); bpy.context.view_layer.objects.active = one; bpy.ops.object.bake(type=kind, use_clear=True, uv_layer='sheet'); a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); print(f'  {kind} {time.time() - t0:.0f} s', flush=True); return a.reshape(size, size, 4)[::-1, :, :3].copy()
    def as_light(slot):
        for m in mats:
            nt = m.node_tree; p = nt.nodes['Principled BSDF']; o = nt.nodes['Material Output']; e = nt.nodes.get('E') or nt.nodes.new('ShaderNodeEmission'); e.name = 'E'; [nt.links.remove(l) for l in list(e.inputs[0].links)]; s = p.inputs[slot]
            if s.links: nt.links.new(s.links[0].from_socket, e.inputs[0])
            else: v = s.default_value; e.inputs[0].default_value = tuple(v) if hasattr(v, '__len__') else (v, v, v, 1)
            nt.links.new(e.outputs[0], o.inputs[0])
    def full(a):   # a sliver too thin to be baked takes the color next to it, not black
        _, at = distance_transform_edt(a.max(2) <= 1e-5, return_indices=True); return a[at[0], at[1]]
    S = 2048; small = lambda a, n: cv2.resize(a, (n, n), interpolation=cv2.INTER_AREA); to8 = lambda a: np.clip(a * 255 + .5, 0, 255).astype(np.uint8)
    nrm = small(bake('NORMAL', S, 6), 1024) * 2 - 1; nrm /= np.maximum(1e-3, np.linalg.norm(nrm, axis=2, keepdims=True)); w.light_settings.distance = .25; ao = cv2.resize(cv2.GaussianBlur(bake('AO', S // 2, 24), (0, 0), .8), (S, S))[..., :1]
    as_light('Base Color'); col = full(bake('EMIT', S, 8)); as_light('Roughness'); ro = small(bake('EMIT', S, 4), 512)[..., 0]; as_light('Metallic'); mt = small(bake('EMIT', S, 1), 512)[..., 0]
    col = col * (.45 + .55 * np.clip(ao * 1.1, 0, 1)); col = np.where(col <= .0031308, col * 12.92, 1.055 * np.maximum(col, 1e-6) ** (1 / 2.4) - .055)   # from light to the picture's own scale
    z = np.zeros((512, 512), np.uint8); J = cv2.IMWRITE_JPEG_QUALITY; g = np.dstack([z, z, to8(mt * .9), to8(1 - ro)])
    for part, im, how in (('color', to8(col)[..., ::-1], ('.jpg', [J, 90])), ('normal', to8(nrm * .5 + .5)[..., ::-1], ('.jpg', [J, 92])), ('gloss', g, ('.png', [cv2.IMWRITE_PNG_COMPRESSION, 9]))): cv2.imencode(how[0], im, how[1])[1].tofile(f'{OUT}/prop-kit-{KIT}-{part}.bytes')
    for o in obs:
        me = o.data; n = len(me.loops); P = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', P); vi = np.empty(n, np.int32); me.loops.foreach_get('vertex_index', vi); P = P.reshape(-1, 3)[vi]; N = np.array([c.vector for c in me.corner_normals], np.float32); U = np.empty(n * 2, np.float32); me.uv_layers['sheet'].data.foreach_get('uv', U)
        X, inv = np.unique(np.round(np.concatenate([P[:, [0, 2, 1]], N[:, [0, 2, 1]], U.reshape(-1, 2)], 1), 5).astype('<f4'), axis=0, return_inverse=True); I = inv.reshape(-1, 3)[:, ::-1].reshape(-1).astype('<i4'); open(f'{OUT}/prop-tool-{o.name}.bytes', 'wb').write(struct.pack('<ii', len(X), len(I)) + X.tobytes() + I.tobytes())
        t = I.reshape(-1, 3); f = np.cross(X[t[:, 1], :3] - X[t[:, 0], :3], X[t[:, 2], :3] - X[t[:, 0], :3]); print(f"  {o.name:14s} {len(X):6d} corners {len(t):6d} triangles, faces out {(np.einsum('ij,ij->i', f, X[t, 3:6].mean(1)) > 0).mean():.3f}, from {X[:, :3].min(0).round(3)} to {X[:, :3].max(0).round(3)}", flush=True)
main()
