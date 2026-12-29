#!/usr/bin/env python3
"""What every car has inside (Matthew, Dec 29: "make the interior of every car photorealistic using code"): seats, a back bench, a
dash with its gauges and radio, the wheel, a door card, a console, the carpet and the roof lining, modelled here once and painted by
light (Cycles bakes the cloth, the grain and the shade in the seams into one picture). CabinKit.cs reads it and fits it to each car.
  python3 tools/cars/cabin_kit.py car-interior.jpg Assets/Resources [picture size, 2048]
cabin-kit.bytes: count of parts; per part its name (16 bytes), corners, indices (int32), then per corner 8 floats (place, normal, uv).
Everything is in metres the way Unity has it: x right, y up, z forward."""
import bpy, bmesh, sys, struct, math, numpy as np, cv2
from mathutils import Vector
PHOTO, OUT = sys.argv[1], sys.argv[2]; SIZE = int(sys.argv[3]) if len(sys.argv) > 3 else 2048
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; scene.render.engine = 'CYCLES'; scene.cycles.use_denoising = False
parts = {}

# ------------------------------------------------------------------ stuff
def stuff(name, color, rough=0.8, grain=None, vary=0.0, vscale=30, bump=0.0, second=None, image=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; N, L = t.nodes, t.links; b = N['Principled BSDF']; b.inputs['Roughness'].default_value = rough
    co = N.new('ShaderNodeTexCoord'); base = None
    if image is not None:
        i = N.new('ShaderNodeTexImage'); i.image = image; i.extension = 'EXTEND'; u = N.new('ShaderNodeUVMap'); u.uv_map = 'pic'; L.new(u.outputs[0], i.inputs[0]); L.new(i.outputs[0], b.inputs['Base Color']); return m
    c = N.new('ShaderNodeMix'); c.data_type = 'RGBA'; c.inputs[6].default_value = (*color, 1); c.inputs[7].default_value = (*(second or [x * 0.6 for x in color]), 1)
    f = N.new('ShaderNodeTexNoise'); f.inputs['Scale'].default_value = vscale; f.inputs['Detail'].default_value = 6; L.new(co.outputs['Object'], f.inputs[0]); s = N.new('ShaderNodeMath'); s.operation = 'MULTIPLY'; s.inputs[1].default_value = vary; L.new(f.outputs[0], s.inputs[0])
    if grain:
        kind, scale = grain
        if kind == 'weave':
            w1 = N.new('ShaderNodeTexWave'); w1.bands_direction = 'X'; w2 = N.new('ShaderNodeTexWave'); w2.bands_direction = 'DIAGONAL'
            for w in (w1, w2): w.inputs['Scale'].default_value = scale; w.inputs['Distortion'].default_value = 3; w.inputs['Detail'].default_value = 3; L.new(co.outputs['Object'], w.inputs[0])
            g = N.new('ShaderNodeMath'); g.operation = 'MULTIPLY'; L.new(w1.outputs[1], g.inputs[0]); L.new(w2.outputs[1], g.inputs[1]); height = g.outputs[0]
        elif kind == 'grain': g = N.new('ShaderNodeTexVoronoi'); g.inputs['Scale'].default_value = scale; L.new(co.outputs['Object'], g.inputs['Vector']); height = g.outputs[0]
        else: g = N.new('ShaderNodeTexNoise'); g.inputs['Scale'].default_value = scale; g.inputs['Detail'].default_value = 4; L.new(co.outputs['Object'], g.inputs[0]); height = g.outputs[0]
        add = N.new('ShaderNodeMath'); add.operation = 'ADD'; k = N.new('ShaderNodeMath'); k.operation = 'MULTIPLY'; k.inputs[1].default_value = 0.35; L.new(height, k.inputs[0]); L.new(s.outputs[0], add.inputs[0]); L.new(k.outputs[0], add.inputs[1]); L.new(add.outputs[0], c.inputs[0])
        bp = N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = bump; bp.inputs['Distance'].default_value = 0.002; L.new(height, bp.inputs['Height']); L.new(bp.outputs[0], b.inputs['Normal'])
    else: L.new(s.outputs[0], c.inputs[0])
    L.new(c.outputs[2], b.inputs['Base Color']); return m

def picture(name, px):
    h, w = px.shape[:2]; i = bpy.data.images.new(name, w, h); f = np.ones((h, w, 4), np.float32); f[..., :3] = px[::-1, :, ::-1] / 255.; i.pixels.foreach_set(f.ravel()); i.pack(); return i

def gauges():
    s = 3; im = np.full((160 * s, 420 * s, 3), 14, np.uint8); W = (225, 228, 232); f = cv2.FONT_HERSHEY_SIMPLEX
    def dial(cx, cy, r, n, labels, needle, red=None):
        cv2.circle(im, (cx * s, cy * s), r * s, (26, 26, 28), -1, cv2.LINE_AA); cv2.circle(im, (cx * s, cy * s), r * s, (120, 122, 125), s, cv2.LINE_AA); at = lambda a, q: (int((cx - math.sin(a) * q) * s), int((cy + math.cos(a) * q) * s)); A = lambda u: math.radians(40 + 280 * u)
        for k in range(n * 5 + 1): u = k / (n * 5); big = k % 5 == 0; cv2.line(im, at(A(u), r - 4), at(A(u), r - (11 if big else 7)), (60, 60, 230) if red and u > red else W, s if big else 1, cv2.LINE_AA)
        for k in range(n + 1):
            t = str(labels(k)); (tw, th), _ = cv2.getTextSize(t, f, 0.26 * s, 1); p = at(A(k / n), r - 19); cv2.putText(im, t, (p[0] - tw // 2, p[1] + th // 2), f, 0.26 * s, W, 1 if s < 3 else 2, cv2.LINE_AA)
        cv2.line(im, at(A(needle), -8), at(A(needle), r - 9), (40, 90, 250), 2 * s, cv2.LINE_AA); cv2.circle(im, (cx * s, cy * s), 7 * s, (40, 40, 42), -1, cv2.LINE_AA)
    dial(140, 80, 68, 8, lambda k: k, 0.0, 0.8); dial(280, 80, 68, 7, lambda k: k * 20, 0.0); dial(38, 92, 32, 2, lambda k: 'EHF'[0 if k == 0 else 1 if k == 9 else 2] if k != 1 else '', 0.6); dial(382, 92, 32, 2, lambda k: 'C H'[k], 0.45)
    cv2.rectangle(im, (252 * s, 112 * s), (308 * s, 124 * s), (6, 6, 6), -1); cv2.putText(im, '184206', (256 * s, 122 * s), f, 0.3 * s, (200, 205, 210), 2, cv2.LINE_AA)
    for k, c in enumerate(((40, 60, 200), (30, 150, 230), (60, 170, 60), (40, 60, 200))): cv2.circle(im, ((180 + k * 20) * s, 148 * s), 3 * s, tuple(int(x * 0.45) for x in c), -1, cv2.LINE_AA)
    return im
photo = cv2.imread(PHOTO); radio = cv2.convertScaleAbs(photo[632:712, 536:752], alpha=1.25)
cloth = stuff('cloth', (0.46, 0.42, 0.37), 0.95, ('noise', 260), 0.45, 11, 0.9, (0.085, 0.076, 0.066)); side = stuff('side', (0.150, 0.138, 0.124), 0.7, ('grain', 150), 0.5, 7, 0.6); vinyl = stuff('vinyl', (0.088, 0.083, 0.078), 0.6, ('grain', 150), 0.5, 6, 0.6)
hard = stuff('hard', (0.062, 0.060, 0.059), 0.5, ('grain', 260), 0.4, 8, 0.25); black = stuff('black', (0.008, 0.008, 0.009), 0.4); carpet = stuff('carpet', (0.17, 0.157, 0.143), 1, ('noise', 240), 0.5, 14, 1.0, (0.03, 0.028, 0.026)); rubber = stuff('rubber', (0.034, 0.034, 0.034), 0.8, ('noise', 60), 0.6, 20, 0.2)
lining = stuff('lining', (0.33, 0.31, 0.275), 1, ('noise', 500), 0.35, 8, 0.3, (0.22, 0.205, 0.18)); chrome = stuff('chrome', (0.42, 0.42, 0.43), 0.25); silver = stuff('silver', (0.17, 0.17, 0.175), 0.4, None, 0.3, 40); thread = stuff('thread', (0.24, 0.22, 0.195), 0.9); grille = stuff('grille', (0.018, 0.018, 0.018), 0.7, ('grain', 190), 0.3, 9, 1.0); mark = stuff('mark', (0.5, 0.5, 0.5), 0.6)
gauge = stuff('gauge', 0, image=picture('gauges', gauges()), rough=0.3); deck = stuff('deck', 0, image=picture('radio', radio), rough=0.4)

# ------------------------------------------------------------------ shapes, in Unity's axes; Blender gets (x, z, y)
def add(part, verts, faces, mat, uv=None, sheet=None, smooth=True):
    """uv: a picture's place per corner point. sheet: where each face's corners lie on the shared sheet, in metres (its own when not given)."""
    me = bpy.data.meshes.new(part); me.from_pydata([(v[0], v[2], v[1]) for v in verts], [], [tuple(reversed(f)) for f in faces]); me.uv_layers.new(name='pic'); lay = me.uv_layers.new(name='sheet')
    if sheet is None: sheet = [square(verts, f) for f in faces]
    k = 0
    for f in sheet:
        for q in reversed(f): lay.data[k].uv = q; k += 1
    if uv is not None:
        for l in me.loops: me.uv_layers['pic'].data[l.index].uv = uv[l.vertex_index]
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(part, me); scene.collection.objects.link(o); parts.setdefault(part, []).append(o); return o

def square(verts, f):
    """A flat face laid on the sheet as it is."""
    P = np.array([verts[i] for i in f], float); a = P[1] - P[0]; a /= np.linalg.norm(a) + 1e-9; n = np.cross(a, P[2] - P[0]); n /= np.linalg.norm(n) + 1e-9; b = np.cross(n, a); square.at += 5; return [(square.at + (p - P[0]) @ a, (p - P[0]) @ b) for p in P]
square.at = 100

def turn(v, e):
    a, b, c = [math.radians(q) for q in e]; X = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]]); Y = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]]); Z = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]]); return v @ (Y @ X @ Z).T

def pad(part, at, size, mat, r=0.03, n=6, puff=0.0, tilt=(0, 0, 0), bend=None, skip=()):
    """A box with round edges, its faces swollen by puff like a cushion. skip: faces nobody sees ('-y' ...)."""
    h = np.array(size) / 2; r = min(r, h.min() * 0.98); k0 = 1 if n < 5 else 2 if n < 7 else 3; mid = 1 if n < 7 else n - 5
    # cells: a few round each edge (by angle, so the round is even), the rest across the face
    g = [(-1, 1 - j / k0) for j in range(k0)] + [(0, j / mid) for j in range(mid + 1)] + [(1, j / k0) for j in range(1, k0 + 1)]; n = len(g) - 1; V, F, S, key = [], [], [], {}
    for a in range(3):
        for s in (-1, 1):
            if ('-' if s < 0 else '+') + 'xyz'[a] in skip: continue
            ids = np.zeros((n + 1, n + 1), int); u, w = (a + 1) % 3, (a + 2) % 3; far = lambda q, c: (h[q] - r) * (2 * c[1] - 1) if c[0] == 0 else c[0] * (h[q] - r + r * math.pi / 4 * c[1]); square.at += 5
            for i in range(n + 1):
                for j in range(n + 1):
                    p = np.zeros(3); p[a] = s
                    for q, (side_, t) in ((u, g[i]), (w, g[j])):
                        e = min(0.98, r / h[q]); p[q] = (1 - e) * (2 * t - 1) if side_ == 0 else side_ * (1 - e + e * math.tan(t * math.pi / 4))
                    k = tuple(np.round(p, 5))
                    if k not in key:
                        c = np.clip(p * h, -(h - r), h - r); d = p * h - c; l = np.linalg.norm(d); q = c + (d / l * r if l > 1e-9 else 0)
                        q = q + np.array([(puff * p[m] if abs(p[m]) > 0.999 else 0) * np.prod([1 - p[o] ** 2 for o in range(3) if o != m]) for m in range(3)]); key[k] = len(V); V.append(q)
                    ids[i, j] = key[k]
            for i in range(n):
                for j in range(n): f = [ids[i, j], ids[i + 1, j], ids[i + 1, j + 1], ids[i, j + 1]]; q = [(square.at + far(u, g[x]), far(w, g[y])) for x, y in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]; F.append(f if s < 0 else f[::-1]); S.append(q if s < 0 else q[::-1])
    V = np.array(V)
    if bend: V = np.array([bend(*q) for q in V])
    return add(part, turn(V, tilt) + np.array(at), F, mat, None, S)

def tube(part, path, r, mat, n=8, closed=False):
    P = np.array(path, float); m = len(P); V, F = [], []; up = np.array([0.13, 0.97, 0.21])
    for i in range(m):
        d = (P[(i + 1) % m] - P[i - 1]) if closed or 0 < i < m - 1 else (P[1] - P[0] if i == 0 else P[-1] - P[-2]); d /= np.linalg.norm(d); a = np.cross(up, d); a /= np.linalg.norm(a); b = np.cross(d, a)
        V += [P[i] + r * (math.cos(t) * a + math.sin(t) * b) for t in np.arange(n) / n * 2 * math.pi]
    S, along, c = [], 0.0, 2 * math.pi * r / n; square.at += 5
    for i in range(m if closed else m - 1):
        A, B = i * n, (i + 1) % m * n; step = np.linalg.norm(P[(i + 1) % m] - P[i])
        if along + step > 0.6: square.at += 5; along = 0.0
        for k in range(n): F.append([A + k, B + k, B + (k + 1) % n, A + (k + 1) % n]); S.append([(square.at + along, k * c), (square.at + along + step, k * c), (square.at + along + step, (k + 1) * c), (square.at + along, (k + 1) * c)])
        along += step
    if not closed:
        F += [list(range(n))[::-1], [(m - 1) * n + k for k in range(n)]]; S += [square(V, f) for f in F[-2:]]
    return add(part, V, F, mat, None, S)

def disc(part, at, r, deep, mat, tilt=(0, 0, 0), n=20, lip=0.15):
    """A knob, its face to -z before the tilt."""
    V, F = [], []
    for q, z in ((0, -deep), (r * (1 - lip), -deep), (r, -deep * (1 - lip)), (r, 0)): V += [(q * math.cos(t), q * math.sin(t), z) for t in np.arange(n) / n * 2 * math.pi]
    for i in range(3):
        for k in range(n): F.append([i * n + k, (i + 1) * n + k, (i + 1) * n + (k + 1) % n, i * n + (k + 1) % n])
    square.at += 5; out = lambda i: (0, r * (1 - lip), r * (1 + 0.2 * lip), r + deep)[i // n]; put = lambda i: (square.at + out(i) * math.cos(i % n / n * 2 * math.pi), out(i) * math.sin(i % n / n * 2 * math.pi))
    return add(part, turn(np.array(V), tilt) + np.array(at), F, mat, None, [[put(i) for i in f] for f in F])

def card(part, at, w, h, mat, tilt=(0, 0, 0)):
    """A flat picture, its face to -z before the tilt."""
    V = np.array([(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)]); return add(part, turn(V, tilt) + np.array(at), [[0, 3, 2, 1]], mat, [(0, 0), (1, 0), (1, 1), (0, 1)])

def loft(part, rows, mat):
    V = [p for r in rows for p in r]; w = len(rows[0]); G = np.array(rows, float); square.at += 5; F = [[i * w + k, (i + 1) * w + k, (i + 1) * w + k + 1, i * w + k + 1] for i in range(len(rows) - 1) for k in range(w - 1)]
    a = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=2).max(1))]); b = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(G, axis=1), axis=2).max(0))]); return add(part, V, F, mat, None, [[(square.at + a[i // w], b[i % w]) for i in f] for f in F])

def curve(P, n):
    P = np.array(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); out = []
    for i in range(1, len(Q) - 2):
        for t in np.arange(n) / n: a, b, c, d = Q[i - 1:i + 3]; out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(out + [P[-1]])

# ---- a front seat: the floor under it is y 0, its middle is 0, the hips go at z 0
def seat():
    s = 'seat'; T = -13
    pad(s, (0, 0.335, 0.04), (0.30, 0.13, 0.50), cloth, 0.045, 8, 0.018, (-5, 0, 0)); pad(s, (0, 0.315, 0.285), (0.31, 0.13, 0.09), cloth, 0.042, 6, 0.008, (-12, 0, 0))
    for q in (-1, 1):
        pad(s, (q * 0.205, 0.345, 0.04), (0.115, 0.165, 0.54), side, 0.05, 7, 0.01, (-5, 0, q * -9)); tube(s, [(q * 0.150, 0.402 + 0.012 * math.sin(t * math.pi), -0.18 + 0.46 * t) for t in np.linspace(0, 1, 9)], 0.0035, thread, 5)
    up = lambda y, z: (0.38 + y * math.cos(math.radians(-T)) + z * math.sin(math.radians(-T)), -0.17 - y * math.sin(math.radians(-T)) + z * math.cos(math.radians(-T)))      # along the back and out from it
    def on(x, y, z): a, b = up(y, z); return (x, a, b)
    for y, h, p in ((0.115, 0.215, 0.02), (0.325, 0.20, 0.014), (0.50, 0.15, 0.012)): pad(s, on(0, y, 0.015), (0.285, h, 0.10), cloth, 0.036, 7, p, (T, 0, 0))
    for q in (-1, 1):
        pad(s, on(q * 0.195, 0.28, 0.03), (0.115, 0.56, 0.155), side, 0.05, 8, 0.008, (T, q * 13, q * 2)); tube(s, [on(q * 0.143, 0.05 + 0.5 * t, 0.071 + 0.004 * math.sin(9 * t)) for t in np.linspace(0, 1, 9)], 0.0035, thread, 5)
        tube(s, [on(q * 0.06, 0.55, -0.005), on(q * 0.06, 0.66, 0.0)], 0.0065, chrome, 8)
    pad(s, on(0, 0.585, 0.0), (0.42, 0.09, 0.13), side, 0.042, 7, 0.006, (T, 0, 0)); pad(s, on(0, 0.70, 0.015), (0.27, 0.165, 0.105), side, 0.05, 8, 0.012, (T + 4, 0, 0)); pad(s, on(0, 0.70, 0.058), (0.20, 0.115, 0.03), cloth, 0.014, 6, 0.006, (T + 4, 0, 0))
    pad(s, on(0, 0.29, -0.055), (0.44, 0.60, 0.07), vinyl, 0.033, 7, 0.014, (T, 0, 0)); pad(s, on(0, 0.20, -0.095), (0.32, 0.26, 0.012), hard, 0.006, 5, 0.012, (T, 0, 0))
    pad(s, (0, 0.225, 0.03), (0.44, 0.10, 0.48), hard, 0.02, 5); pad(s, (0.255, 0.27, -0.06), (0.03, 0.13, 0.34), hard, 0.014, 5); pad(s, (-0.255, 0.27, -0.06), (0.03, 0.13, 0.34), hard, 0.014, 5); disc(s, (-0.27, 0.30, -0.17), 0.045, 0.02, hard, (0, 90, 0)); disc(s, (0.27, 0.30, -0.17), 0.045, 0.02, hard, (0, -90, 0))
    for q in (-1, 1): pad(s, (q * 0.19, 0.09, 0.02), (0.04, 0.03, 0.56), silver, 0.008, 4); pad(s, (q * 0.19, 0.14, 0.02), (0.03, 0.10, 0.42), black, 0.008, 4)
    tube(s, [(-0.10, 0.15, 0.30), (-0.10, 0.13, 0.345), (0.10, 0.13, 0.345), (0.10, 0.15, 0.30)], 0.007, black, 6)
seat()

def bench():
    s = 'bench'; T = -16; c, n = math.cos(math.radians(16)), math.sin(math.radians(16)); on = lambda x, y, z: (x, 0.36 + y * c + z * n, -0.19 - y * n + z * c)
    for q in (-1, 1):
        pad(s, (q * 0.36, 0.315, 0.05), (0.52, 0.16, 0.54), cloth, 0.05, 8, 0.022, (-7, 0, 0)); pad(s, on(q * 0.36, 0.17, 0), (0.50, 0.30, 0.13), cloth, 0.045, 8, 0.02, (T, 0, 0)); pad(s, on(q * 0.36, 0.42, -0.005), (0.50, 0.20, 0.13), cloth, 0.045, 7, 0.012, (T, 0, 0))
        pad(s, (q * 0.645, 0.33, 0.04), (0.08, 0.15, 0.55), side, 0.036, 6, 0.004, (-7, 0, q * -6)); pad(s, on(q * 0.64, 0.28, 0.02), (0.085, 0.52, 0.15), side, 0.04, 7, 0.004, (T, q * 10, 0)); pad(s, on(q * 0.36, 0.575, 0.0), (0.26, 0.12, 0.10), side, 0.045, 7, 0.01, (T, 0, 0))
        tube(s, [(q * 0.10, 0.396 + 0.01 * math.sin(t * math.pi), -0.18 + 0.48 * t) for t in np.linspace(0, 1, 8)], 0.0035, thread, 5)
    pad(s, (0, 0.33, 0.05), (0.20, 0.15, 0.53), side, 0.045, 7, 0.014, (-7, 0, 0)); pad(s, on(0, 0.27, -0.004), (0.215, 0.50, 0.12), side, 0.04, 7, 0.012, (T, 0, 0)); pad(s, on(0, 0.17, 0.055), (0.17, 0.27, 0.035), side, 0.016, 6, 0.008, (T, 0, 0))
    pad(s, (0, 0.15, 0.03), (1.34, 0.22, 0.50), carpet, 0.02, 5)
    for q in (-1, 1): pad(s, (q * 0.13, 0.385, -0.13), (0.035, 0.05, 0.03), black, 0.008, 4, 0, (-20, 0, 0)); pad(s, (q * 0.13, 0.402, -0.124), (0.02, 0.012, 0.02), stuff('buckle', (0.22, 0.012, 0.01), 0.5), 0.004, 4, 0, (-20, 0, 0))
bench()

# ---- the dash: its top edge toward the seats is y 0, z 0; the wheel's side is -x
def dash():
    s = 'dash'; W = 0.70; P = curve([(0.52, -0.035), (0.34, 0.0), (0.17, 0.012), (0.05, 0.002), (0.005, -0.03), (0.0, -0.065), (0.03, -0.105), (0.045, -0.15), (0.045, -0.24), (0.08, -0.31), (0.17, -0.37), (0.30, -0.40)], 4); rows = []
    for x in np.linspace(-W, W, 41):
        e = max(0, (abs(x) - 0.55) / 0.15); brow = math.exp(-((x + 0.35) / 0.21) ** 4); r = []
        for z, y in P: k = max(0, 1 - abs(z - 0.09) / 0.16); r.append((x, y + 0.055 * brow * k * k * (3 - 2 * k) - 0.012 * e * e, z + 0.05 * e * e + 0.02 * (x / W) ** 2))
        rows.append(r)
    loft(s, rows, vinyl)
    # its ends, closed: one sees them when a door is off
    for r, flip in ((rows[0], False), (rows[-1], True)): e = list(r) + [(r[0][0], r[-1][1], r[0][2])]; f = list(range(len(e))); add(s, e, [f[::-1] if flip else f], hard, smooth=False)
    # the gauges under their hood
    pad(s, (-0.35, 0.028, 0.03), (0.43, 0.035, 0.15), vinyl, 0.016, 7, 0.006, (0, 0, 0), lambda x, y, z: (x, y - 0.35 * x * x * 1.6, z)); pad(s, (-0.35, -0.055, 0.02), (0.40, 0.155, 0.05), black, 0.02, 5, 0, (14, 0, 0)); card(s, (-0.35, -0.052, -0.0075), 0.37, 0.141, gauge, (14, 0, 0))
    tube(s, [(-0.35 + 0.2 * math.copysign(abs(math.cos(t)) ** 0.35, math.cos(t)), -0.054 + 0.08 * math.copysign(abs(math.sin(t)) ** 0.35, math.sin(t)), -0.012 - 0.02 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 44)[:-1]], 0.008, hard, 6, True)
    # the middle: vents, his radio, three knobs, a cubby
    pad(s, (0.03, -0.21, 0.065), (0.27, 0.38, 0.14), hard, 0.025, 7, 0.004, (-7, 0, 0))
    F = lambda x, y, z=0: (x, y, -0.0125 - (y + 0.21) * 0.122 + z)
    def vent(x, y, w, h, z, t=-7):
        pad(s, (x, y, z + 0.014), (w, h, 0.03), black, 0.008, 4, 0, (t, 0, 0)); tube(s, [(x + w / 2 * math.copysign(abs(math.cos(a)) ** 0.3, math.cos(a)), y + h / 2 * math.copysign(abs(math.sin(a)) ** 0.3, math.sin(a)), z - 0.002 - h / 2 * math.sin(a) * math.tan(math.radians(-t))) for a in np.linspace(0, 2 * math.pi, 32)[:-1]], 0.0045, silver, 6, True)
        for k in range(5): pad(s, (x, y + (k - 2) * h * 0.17, z - 0.003), (w * 0.93, 0.0035, 0.016), hard, 0.0015, 4, 0, (28, 0, 0))
        pad(s, (x, y, z - 0.012), (0.012, 0.016, 0.01), hard, 0.003, 4)
    for q in (-1, 1): p = F(0.03 + q * 0.062, -0.068); vent(p[0], p[1], 0.108, 0.058, p[2])
    vent(0.60, -0.066, 0.115, 0.06, 0.012, 6); vent(-0.615, -0.066, 0.10, 0.06, 0.016, 6)
    p = F(0.03, -0.142); card(s, (p[0], p[1], p[2] - 0.004), 0.21, 0.075, deck, (-7, 0, 0)); tube(s, [(p[0] + 0.107 * math.copysign(abs(math.cos(a)) ** 0.25, math.cos(a)), p[1] + 0.039 * math.copysign(abs(math.sin(a)) ** 0.25, math.sin(a)), p[2] - 0.002 - 0.039 * math.sin(a) * 0.12) for a in np.linspace(0, 2 * math.pi, 32)[:-1]], 0.004, silver, 6, True)
    for k in range(3): p = F(0.03 + (k - 1) * 0.078, -0.232); disc(s, (p[0], p[1], p[2] + 0.004), 0.031, 0.004, black, (-7, 0, 0), 24); disc(s, p, 0.024, 0.022, hard, (-7, 0, 0), 24); pad(s, (p[0], p[1] + 0.010, p[2] - 0.0225), (0.003, 0.013, 0.002), mark, 0.0009, 4, 0, (-7, 0, 0))
    p = F(0.03, -0.325); pad(s, (p[0], p[1], p[2] + 0.02), (0.20, 0.07, 0.05), black, 0.012, 5, 0, (-7, 0, 0))
    # the glove box and a strip of trim
    pad(s, (0.42, -0.215, 0.038), (0.40, 0.155, 0.05), vinyl, 0.018, 7, 0.005, (-4, 0, 0)); pad(s, (0.42, -0.165, 0.008), (0.075, 0.022, 0.014), hard, 0.006, 5); pad(s, (0.42, -0.112, 0.022), (0.42, 0.012, 0.02), silver, 0.005, 5); pad(s, (-0.35, -0.235, 0.05), (0.42, 0.12, 0.05), hard, 0.018, 6, 0.004, (-10, 0, 0))
dash()

def wheel():
    s = 'wheel'; R = 0.186; bump = lambda t: 0.0145 + 0.0012 * max(0, math.cos(2 * t)) + 0.0006 * math.sin(26 * t)
    tube(s, [(R * math.cos(t), R * 0.98 * math.sin(t), 0) for t in np.linspace(0, 2 * math.pi, 57)[:-1]], 0.0155, vinyl, 10, True)
    pad(s, (0, -0.008, 0.026), (0.165, 0.125, 0.055), vinyl, 0.027, 8, 0.012); pad(s, (0, 0.0, -0.013), (0.045, 0.022, 0.006), silver, 0.003, 5, 0.002)
    for q in (-1, 1): pad(s, (q * 0.125, 0.004, 0.018), (0.125, 0.036, 0.022), hard, 0.01, 6, 0.002, (0, q * 9, q * 4)); pad(s, (q * 0.105, 0.006, 0.0025), (0.035, 0.022, 0.006), black, 0.003, 4, 0, (0, q * 9, q * 4))
    for q in (-1, 1): pad(s, (q * 0.034, -0.115, 0.018), (0.028, 0.14, 0.02), silver, 0.009, 6, 0, (6, 0, q * 8))
    pad(s, (0, -0.012, 0.15), (0.095, 0.10, 0.24), hard, 0.035, 7); tube(s, [(-0.04, 0.005, 0.085), (-0.13, 0.03, 0.07), (-0.185, 0.045, 0.06)], 0.0075, hard, 8); tube(s, [(0.04, 0.005, 0.085), (0.13, 0.03, 0.07), (0.185, 0.045, 0.06)], 0.0075, hard, 8)
    for q in (-1, 1): pad(s, (q * 0.195, 0.047, 0.058), (0.04, 0.018, 0.018), black, 0.008, 5, 0, (0, 0, q * 14))
wheel()

# ---- the door's inside, seen from -x (the car's right door seen from in the car): its middle is 0, one metre long, the hinges at +z, flat at x 0 toward the sheet
def door():
    s = 'door'; pad(s, (-0.012, 0, 0), (0.028, 0.50, 1.0), vinyl, 0.013, 7, 0, bend=lambda x, y, z: (x, y + 0.02 * z, z)); pad(s, (-0.032, 0.21, 0), (0.055, 0.085, 0.985), vinyl, 0.026, 8, 0.004, bend=lambda x, y, z: (x, y + 0.02 * z, z)); pad(s, (-0.028, 0.095, -0.03), (0.028, 0.125, 0.80), cloth, 0.013, 8, 0.008)
    tube(s, [(-0.036, 0.095 + 0.064 * math.copysign(abs(math.sin(t)) ** 0.3, math.sin(t)), -0.03 + 0.402 * math.copysign(abs(math.cos(t)) ** 0.3, math.cos(t))) for t in np.linspace(0, 2 * math.pi, 48)[:-1]], 0.0032, thread, 5, True)
    pad(s, (-0.055, -0.005, -0.10), (0.085, 0.055, 0.58), side, 0.025, 8, 0.006, bend=lambda x, y, z: (x * (1 - 0.35 * max(0, z / 0.29) ** 2), y + 0.05 * max(0, z / 0.29) ** 2, z)); pad(s, (-0.065, 0.028, 0.055), (0.045, 0.008, 0.16), hard, 0.004, 5)
    for k in range(3): pad(s, (-0.065, 0.034, 0.015 + k * 0.04), (0.022, 0.008, 0.026), black, 0.003, 4, 0, (8, 0, 0))
    pad(s, (-0.034, 0.10, 0.415), (0.012, 0.055, 0.12), black, 0.006, 5); pad(s, (-0.046, 0.102, 0.405), (0.012, 0.024, 0.085), chrome, 0.006, 6); pad(s, (-0.028, -0.155, -0.04), (0.055, 0.15, 0.66), hard, 0.022, 7, 0.006); pad(s, (-0.050, -0.085, -0.04), (0.03, 0.012, 0.60), black, 0.005, 5)
    disc(s, (-0.018, -0.115, 0.40), 0.082, 0.022, hard, (0, 90, 0), 28, 0.1); disc(s, (-0.036, -0.115, 0.40), 0.070, 0.008, grille, (0, 90, 0), 28, 0.3); pad(s, (-0.045, -0.225, 0.40), (0.012, 0.012, 0.035), stuff('red lens', (0.35, 0.01, 0.01), 0.3), 0.004, 4)
door()

def console():
    s = 'console'; pad(s, (0, 0.13, 0.0), (0.21, 0.26, 0.98), hard, 0.03, 7, bend=lambda x, y, z: (x, y - (0.05 * max(0, z) if y > 0 else 0), z)); pad(s, (0, 0.285, -0.30), (0.19, 0.075, 0.33), side, 0.032, 8, 0.008); pad(s, (0, 0.245, 0.16), (0.15, 0.03, 0.24), black, 0.012, 6, 0, (3, 0, 0))
    V = [[(q * (0.055 - 0.040 * t) * math.cos(a), 0.255 + 0.075 * t + 0.004 * math.sin(t * 22), 0.17 + (0.075 - 0.058 * t) * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 21) for q in (1,)] for t in np.linspace(0, 1, 9)]; loft(s, V, side)
    tube(s, [(0, 0.32, 0.17), (0, 0.375, 0.155)], 0.007, chrome, 8); pad(s, (0, 0.40, 0.150), (0.048, 0.065, 0.05), side, 0.023, 7, 0.002); pad(s, (0, 0.434, 0.149), (0.022, 0.004, 0.022), silver, 0.002, 4)
    for z in (-0.02, -0.105):
        n = 24; loft(s, [[(r * math.cos(a), y, z + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, n + 1)] for r, y in ((0.047, 0.262), (0.045, 0.267), (0.040, 0.264), (0.038, 0.20), (0.0, 0.20))], black)
    tube(s, [(0.075, 0.25, -0.20), (0.078, 0.29, -0.09), (0.078, 0.31, 0.03)], 0.013, side, 9); disc(s, (0.078, 0.312, 0.036), 0.008, 0.012, silver, (0, 180, 0), 12)
console()

# ---- the floor: one metre half width stands for the car's own, from the pedals at +z back
def floor():
    s = 'floor'; rows = []
    for z in np.linspace(-1.0, 1.0, 21):
        rise = 0.24 * max(0, (z - 0.78) / 0.22) ** 1.5; rows.append([(x, 0.005 + 0.10 * math.exp(-(x / 0.13) ** 4) + 0.05 * max(0, (abs(x) - 0.62) / 0.08) ** 2 + rise + 0.004 * math.sin(x * 31) * math.sin(z * 19), z) for x in np.linspace(-0.70, 0.70, 37)])
    loft(s, rows, carpet)
    for q in (-1, 1):
        pad(s, (q * 0.38, 0.016, 0.52), (0.42, 0.012, 0.50), rubber, 0.005, 6)
        for k in range(9): pad(s, (q * 0.38, 0.024, 0.34 + k * 0.045), (0.34, 0.006, 0.014), rubber, 0.0028, 4)
        pad(s, (q * 0.69, 0.055, 0.0), (0.045, 0.10, 1.96), hard, 0.02, 5)
    for x, w, h, z in ((-0.30, 0.05, 0.13, 0.80), (-0.40, 0.10, 0.06, 0.79)): pad(s, (x, 0.17, z), (w, h, 0.014), rubber, 0.006, 5, 0.002, (-28, 0, 0)); tube(s, [(x, 0.18, z + 0.01), (x, 0.32, z + 0.10)], 0.007, black, 6)
floor()

def roof():
    s = 'roof'; loft(s, [[(x, -0.045 * (x / 0.6) ** 4 - 0.02 * z ** 4, z) for x in np.linspace(0.6, -0.6, 19)] for z in np.linspace(-1, 1, 15)], lining)
    for q in (-1, 1): pad(s, (q * 0.30, -0.035, 0.86), (0.40, 0.02, 0.15), lining, 0.009, 7, 0.002, (6, 0, 0)); tube(s, [(q * 0.52, -0.05, -0.10), (q * 0.515, -0.085, -0.06), (q * 0.515, -0.085, 0.06), (q * 0.52, -0.05, 0.10)], 0.009, lining, 8)
    pad(s, (0, -0.022, 0.55), (0.16, 0.03, 0.10), lining, 0.012, 6); pad(s, (0, -0.038, 0.55), (0.09, 0.008, 0.055), mark, 0.003, 5); tube(s, [(0, -0.02, 0.93), (0, -0.085, 0.89)], 0.008, black, 8); pad(s, (0, -0.11, 0.875), (0.24, 0.065, 0.03), black, 0.014, 7); pad(s, (0, -0.11, 0.859), (0.215, 0.048, 0.004), chrome, 0.0018, 5)
roof()

# ------------------------------------------------------------------ one object a part, one sheet for all, and the light baked in
obs = []
for name, os_ in parts.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in os_: o.select_set(True)
    bpy.context.view_layer.objects.active = os_[0]
    if len(os_) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.uv_layers.active = o.data.uv_layers['sheet']; obs.append(o)
bpy.ops.object.select_all(action='DESELECT')
for o in obs: o.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(shape_method='AABB', rotate=True, margin=0.0008, scale=True); bpy.ops.object.mode_set(mode='OBJECT')
print({o.name: len([1 for p in o.data.polygons for _ in range(len(p.vertices) - 2)]) for o in obs})
for i, o in enumerate(obs): o.location.x = i * 4          # out of each other's shade
w = bpy.data.worlds.new('w'); scene.world = w; w.light_settings.distance = 0.22
def bake(kind, samples, linear):
    im = bpy.data.images.new(kind, SIZE, SIZE, float_buffer=True); im.colorspace_settings.name = 'Non-Color' if linear else 'Linear Rec.709'
    for m in bpy.data.materials:
        if m.use_nodes: n = m.node_tree.nodes.get('bake') or m.node_tree.nodes.new('ShaderNodeTexImage'); n.name = 'bake'; n.image = im; m.node_tree.nodes.active = n
    print(kind, flush=True); scene.cycles.samples = samples; scene.render.bake.margin = 6; scene.render.bake.use_pass_direct = scene.render.bake.use_pass_indirect = False; bpy.ops.object.bake(type=kind, use_clear=True)
    a = np.empty(SIZE * SIZE * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(SIZE, SIZE, 4)[::-1, :, :3]
color = bake('DIFFUSE', 6, False); shade = bake('AO', 48, True); bump = bake('NORMAL', 4, True)
srgb = lambda v: np.where(v <= 0.0031308, v * 12.92, 1.055 * np.clip(v, 1e-6, 1) ** (1 / 2.4) - 0.055); shade = cv2.GaussianBlur(shade, (0, 0), 0.8); lit = np.clip(color * 1.75, 0, 0.9) * (0.16 + 0.88 * np.clip(shade, 0, 1) ** 1.1)
for name, im, size, q in (('cabin-kit-color', srgb(lit), SIZE, 90), ('cabin-kit-normal', bump, SIZE // 2, 90)):
    ok, e = cv2.imencode('.jpg', cv2.resize((np.clip(im, 0, 1)[..., ::-1] * 255).astype(np.uint8), (size, size), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, q]); open(f'{OUT}/{name}.bytes', 'wb').write(e.tobytes())
out = struct.pack('<i', len(obs))
for o in obs:
    me = o.data; me.calc_loop_triangles(); n = len(me.loops); P = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); vi = np.empty(n, np.int32); me.loops.foreach_get('vertex_index', vi)
    Q = np.array([c.vector for c in me.corner_normals], np.float32); U = np.empty(n * 2, np.float32); me.uv_layers['sheet'].data.foreach_get('uv', U); V = np.concatenate([P[vi], Q, U.reshape(-1, 2)], 1)[:, [0, 2, 1, 3, 5, 4, 6, 7]]
    T = np.array([t.loops for t in me.loop_triangles], np.int32)[:, ::-1]; W, inv = np.unique(np.round(V, 5), axis=0, return_inverse=True); T = inv.reshape(-1)[T]; f = np.cross(W[T[:, 1], :3] - W[T[:, 0], :3], W[T[:, 2], :3] - W[T[:, 0], :3]); good = (np.einsum('ij,ij->i', f, W[T, 3:6].mean(1)) > 0).mean(); print(o.name, len(W), 'corners', len(T), 'triangles, faces out', round(float(good), 3)); assert good > 0.97
    out += o.name.encode().ljust(16, b'\0') + struct.pack('<ii', len(W), T.size) + W.astype('<f4').tobytes() + T.astype('<i4').tobytes()
open(OUT + '/cabin-kit.bytes', 'wb').write(out); bpy.ops.wm.save_as_mainfile(filepath='/tmp/kit/kit.blend')
