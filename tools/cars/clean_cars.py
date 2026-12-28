# Clean rebuild of the skins of the maroon sedan (sedan-clean), the minivan and the ambulance (phone builds f214e54, 866a10e).
# The scans are painted by a mosaic map, so every painted edge (stripe, lamps, window rims) was torn along its triangles.
# Here the shape stays and the paint goes: each colored area is cut out of the skin along exact straight lines and reads
# one flat swatch, each window is one smooth pane over a black rubber frame, and the ambulance gets a new box.
#   python3 tools/cars/clean_cars.py SRC_DIR OUT_DIR TEX_DIR
# SRC_DIR holds the scans KIND.glb and LOD1/KIND.glb as they were at commit 921690b (git show); the output is not a valid input.
import json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.spatial import cKDTree

# ---------- glb in and out ----------
CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

def read(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]
    return json.loads(b[20:20 + n]), b[28 + n:]

def acc(j, bin_, i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; c = NC[a['type']]; t = CT[a['componentType']]
    o = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride', 0); w = c * np.dtype(t).itemsize
    if st and st != w: return np.stack([np.frombuffer(bin_, t, c, o + st * k) for k in range(a['count'])])
    return np.frombuffer(bin_, t, a['count'] * c, o).reshape(-1, c)

def soup(j, bin_, p):
    A = p['attributes']; I = acc(j, bin_, p['indices']).ravel().astype(int)
    V = [acc(j, bin_, A[k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0') if k in A]
    if len(V) < 3: V.append(np.zeros((len(V[0]), 2)))      # wheels and wells carry a plain color and no uv
    return np.concatenate(V, 1)[I].reshape(-1, 3, 8).astype(float)

def write(path, j, bin_, parts):
    """parts: {mesh name: [(material name, soup)]} replaces those meshes; every other mesh is carried over."""
    out, views, accs = bytearray(), [], []
    def put(a, typ, ct, target):
        while len(out) % 4: out.append(0)
        views.append({'buffer': 0, 'byteOffset': len(out), 'byteLength': a.nbytes, 'target': target}); out.extend(a.tobytes())
        d = {'bufferView': len(views) - 1, 'componentType': ct, 'count': len(a), 'type': typ}
        if typ == 'VEC3': d['min'] = a.min(0).tolist(); d['max'] = a.max(0).tolist()
        accs.append(d); return len(accs) - 1
    mats = [m['name'] for m in j['materials']]
    for m in j['meshes']:
        new = parts.get(m['name'])
        old = [(p['material'], soup(j, bin_, p)) for p in m['primitives']] if new is None else [(mats.index(n), s) for n, s in new if len(s)]
        m['primitives'] = []
        for mat, s in old:
            V, I = np.unique(np.round(s.reshape(-1, 8), 5).astype(np.float32), axis=0, return_inverse=True); I = I.ravel()
            small = len(V) < 65535
            m['primitives'].append({'attributes': {'POSITION': put(V[:, :3].copy(), 'VEC3', 5126, 34962), 'NORMAL': put(V[:, 3:6].copy(), 'VEC3', 5126, 34962),
                'TEXCOORD_0': put(V[:, 6:].copy(), 'VEC2', 5126, 34962)}, 'indices': put(I.astype(np.uint16 if small else np.uint32).reshape(-1, 1).copy(), 'SCALAR', 5123 if small else 5125, 34963), 'material': mat})
    while len(out) % 4: out.append(0)
    j['accessors'], j['bufferViews'], j['buffers'] = accs, views, [{'byteLength': len(out)}]
    js = json.dumps(j, separators=(',', ':')).encode(); js += b' ' * (-len(js) % 4)
    open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(js) + len(out)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(out), 0x004E4942) + bytes(out))

# ---------- the color sheet: flat swatches plus lettering tiles ----------
SW = {}          # swatch name -> uv; tiles -> (u0, v0, u1, v1)
SIZE = 1024
SWATCHES = ['paint', 'seam', 'rubber', 'dark', 'lens', 'amber', 'red', 'white', 'chrome', 'blue', 'lamp', 'plate', 'box', 'grey', 'yellow', 'step']
for i, n in enumerate(SWATCHES): SW[n] = (((i % 8) * 128 + 64) / SIZE, ((i // 8) * 128 + 64) / SIZE)
COL = dict(rubber=(14, 15, 17), dark=(27, 28, 30), lens=(214, 220, 226), amber=(226, 128, 28), red=(176, 18, 22), white=(236, 238, 240), chrome=(150, 154, 160),
           blue=(24, 52, 120), lamp=(120, 10, 12), plate=(206, 210, 214), box=(238, 240, 242), grey=(96, 100, 106), yellow=(228, 190, 40), step=(44, 46, 49))
FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'

def sheet(path, paint, tiles=()):
    im = Image.new('RGB', (SIZE, SIZE), paint); d = ImageDraw.Draw(im)
    c = dict(COL, paint=paint, seam=tuple(int(v * 0.42) for v in paint))
    for i, n in enumerate(SWATCHES): d.rectangle([(i % 8) * 128, (i // 8) * 128, (i % 8) * 128 + 127, (i // 8) * 128 + 127], fill=c[n])
    for draw in tiles: draw(im, d)
    im.save(path, quality=94, subsampling=0)

def lettering(text, box, fill, ground):
    """Text fitted to fill the pixel box (x0, y0, x1, y1), drawn large and scaled so its shape follows the panel."""
    def draw(im, d):
        f = ImageFont.truetype(FONT, 200); b = f.getbbox(text); g = Image.new('RGB', (b[2] - b[0] + 24, b[3] - b[1] + 24), ground)
        ImageDraw.Draw(g).text((12 - b[0], 12 - b[1]), text, font=f, fill=fill)
        im.paste(g.resize((box[2] - box[0], box[3] - box[1]), Image.LANCZOS), box[:2])
    return draw

# ---------- cutting ----------
def halves(T, n, o):
    """Split triangles by the plane n.p = o: (n.p <= o, the rest)."""
    if not len(T): return T, T
    d = T[:, :, :3] @ np.asarray(n, float) - o; d[np.abs(d) < 1e-6] = 0
    inn = (d <= 0).all(1); outn = (d >= 0).all(1) & ~inn; A, B = [], []
    for t, e in zip(T[~inn & ~outn], d[~inn & ~outn]):
        P, Q = [], []
        for k in range(3):
            a, b, da, db = t[k], t[(k + 1) % 3], e[k], e[(k + 1) % 3]
            if da <= 0: P.append(a)
            if da >= 0: Q.append(a)
            if da * db < 0: m = a + (b - a) * (da / (da - db)); P.append(m); Q.append(m)
        for S, L in ((P, A), (Q, B)):
            for k in range(1, len(S) - 1): L.append([S[0], S[k], S[k + 1]])
    z = np.zeros((0, 3, 8)); A = np.array(A) if A else z; B = np.array(B) if B else z
    return np.concatenate([T[inn], A]), np.concatenate([T[outn], B])

def turn(P): a, b = P[1] - P[0], P[2] - P[1]; return a[0] * b[1] - a[1] * b[0]

VIEW = {'R': (2, 1, 0, 1), 'L': (2, 1, 0, -1), 'F': (0, 1, 2, 1), 'B': (0, 1, 2, -1), 'T': (0, 2, 1, 1)}   # u axis, v axis, depth axis, facing sign

def fnormal(T):
    n = np.cross(T[:, 1, :3] - T[:, 0, :3], T[:, 2, :3] - T[:, 0, :3]); return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)

def carve(T, view, poly, near=-9, facing=0.2, far=9):
    """(inside, rest): the skin seen from one side through a convex outline, cut exactly on its edges."""
    u, v, w, s = VIEW[view]; P = np.asarray(poly, float)
    if turn(P) < 0: P = P[::-1]
    lo, hi = T[:, :, [u, v]].min(1), T[:, :, [u, v]].max(1)
    ok = (hi > P.min(0)).all(1) & (lo < P.max(0)).all(1) & (fnormal(T)[:, w] * s > facing) & ((T[:, :, w] * s).min(1) > near) & ((T[:, :, w] * s).max(1) < far)
    rest, live = [T[~ok]], T[ok]
    for a, b in zip(P, np.roll(P, -1, 0)):
        e = b - a; n = np.zeros(3); n[u], n[v] = e[1], -e[0]; n /= np.linalg.norm(n)
        live, out = halves(live, n, n[u] * a[0] + n[v] * a[1]); rest.append(out)
    return live, np.concatenate(rest)

def to(T, uv): T = T.copy(); T[:, :, 6:] = uv; return T
def rect(a, b, c, d): return [(a, b), (c, b), (c, d), (a, d)]

class Car:
    def __init__(s, j, b, names):
        s.P = {n: [] for n in names}; s.glass = []; s.j, s.b, s.far = j, b, 9
    def skin(s): return np.concatenate([np.concatenate(v) for v in s.P.values() if v])
    def each(s, f):
        for n in s.P: s.P[n] = [t for t in (f(x) for x in s.P[n]) if len(t)]
    def paint(s, view, poly, sw, part=None, near=-9, facing=0.2):
        """Color the skin inside the outline. sw is a swatch, or a tile (u0, v0, u1, v1) laid over the outline's box."""
        got = []
        def f(T):
            i, r = carve(T, view, poly, near, facing); got.append(i); return r
        s.each(f); i = np.concatenate(got)
        if isinstance(sw, str): i = to(i, SW[sw])
        else:
            u, v, _, sg = VIEW[view]; P = np.asarray(poly, float); lo, hi = P.min(0), P.max(0); q = (i[:, :, [u, v]] - lo) / (hi - lo)
            left = view in 'RB'     # seen from outside, does +u run right to left
            i = i.copy(); i[:, :, 6] = sw[0] + (1 - q[:, :, 0] if left else q[:, :, 0]) * (sw[2] - sw[0]); i[:, :, 7] = sw[3] + q[:, :, 1] * (sw[1] - sw[3])
        s.P[part or s.main].append(i)
    def both(s, poly, sw, part=None, near=-9, facing=0.2):
        for v in 'RL': s.paint(v, poly, sw, part, near, facing)
    def line(s, view, a, b, w=0.009, sw='seam', near=-9):
        a, b = np.array(a, float), np.array(b, float); d = b - a; n = np.array([-d[1], d[0]]) / np.linalg.norm(d) * w / 2
        s.paint(view, [a - n, b - n, b + n, a + n], sw, None, near)
    def cut(s, view, poly, near=-9, facing=0.05): s.each(lambda T: carve(T, view, poly, near, facing, s.far if view in 'RL' else 9)[1])
    def clear(s, view, poly, D, near, over=0.06, under=0.14):
        """Take away every scrap of skin lying near the sheet, whichever way it faces: the scans have loose inner layers."""
        u, v, w, sg = VIEW[view]
        if view in 'FB': over, under = 0.3, 0.25      # nothing belongs in front of a windshield, and its slope stretches the depth
        def f(T):
            i, r = carve(T, view, poly, near, -2, s.far if view in 'RL' else 9); C = i[:, :, :3].mean(1); d = (C[:, w] - D(C[:, u], C[:, v])) * sg if len(i) else np.zeros(0)
            return np.concatenate([r, i[(d > over) | (d < -under)]])
        s.each(f)
    def fit(s, view, poly, extra, near=-9):
        """A smooth sheet through the skin and the old glass in and just round an outline: depth = quadratic(u, v)."""
        u, v, w, sg = VIEW[view]; P = np.asarray(poly, float); T = np.concatenate([s.skin(), extra])
        V = T[(fnormal(T)[:, w] * sg > 0.15)].reshape(-1, 8); V = V[(V[:, w] * sg > near) & (V[:, w] * sg < (s.far if view in 'RL' else 9))]
        V = V[((V[:, [u, v]] > P.min(0) - 0.05) & (V[:, [u, v]] < P.max(0) + 0.05)).all(1)]
        # the outermost point of each 4 cm cell, so inner layers do not pull the sheet in
        k = np.round(V[:, [u, v]] / 0.04).astype(int); best = {}
        for key, p in zip(map(tuple, k), V):
            if key not in best or p[w] * sg > best[key][w] * sg: best[key] = p
        V = np.array(list(best.values())); F = lambda a, b: np.stack([np.ones_like(a), a, b, a * a, a * b, b * b], -1); W = np.ones(len(V))
        for _ in range(12):
            c = np.linalg.lstsq(F(V[:, u], V[:, v]) * W[:, None], V[:, w] * W, rcond=None)[0]; r = V[:, w] - F(V[:, u], V[:, v]) @ c; W = 1 / (1 + (r / 0.012) ** 2)
        s.res = float(np.percentile(np.abs(r), 80)); return s.hug(view, P, c, near)
    def hit(s, view, q, near):
        """Depth of the outermost skin at each (u, v), nan over a hole."""
        u, v, w, sg = VIEW[view]; T = s.skin(); far = s.far if view in 'RL' else 9; d = T[:, :, w] * sg
        T = T[(fnormal(T)[:, w] * sg > 0.05) & (d.min(1) > near) & (d.max(1) < far)]; T = T[((T[:, :, [u, v]].max(1) > q.min(0)) & (T[:, :, [u, v]].min(1) < q.max(0))).all(1)]
        A, B, C = T[:, 0], T[:, 1], T[:, 2]; k = (B[:, u] - A[:, u]) * (C[:, v] - A[:, v]) - (B[:, v] - A[:, v]) * (C[:, u] - A[:, u]); k[np.abs(k) < 1e-10] = 1e-10; out = []
        for x, y in q:
            b = ((x - A[:, u]) * (C[:, v] - A[:, v]) - (y - A[:, v]) * (C[:, u] - A[:, u])) / k; g = ((B[:, u] - A[:, u]) * (y - A[:, v]) - (B[:, v] - A[:, v]) * (x - A[:, u])) / k
            m = (b >= -1e-6) & (g >= -1e-6) & (b + g <= 1 + 1e-6); z = (A[:, w] + b * (B[:, w] - A[:, w]) + g * (C[:, w] - A[:, w]))[m]; out.append((z * sg).max() * sg if len(z) else np.nan)
        return np.array(out)
    def hug(s, view, P, c, near):
        """Bend the fitted sheet so its rim meets the skin all round: the misses along the rim, evened out, fade inward."""
        F = lambda a, b: c[0] + c[1] * a + c[2] * b + c[3] * a * a + c[4] * a * b + c[5] * b * b
        ring = lambda Q: np.concatenate([a + (b - a) * np.linspace(0, 1, 14, endpoint=False)[:, None] for a, b in zip(Q, np.roll(Q, -1, 0))])
        rim, res = ring(grow(P, 0)), []
        for o in (0.0, 0.012, 0.025): q = ring(grow(P, o)); res.append(s.hit(view, q, near) - F(q[:, 0], q[:, 1]))
        with np.errstate(all='ignore'): r = np.nanmedian(np.array(res), 0)
        r[(np.abs(r) > 0.09) if view in 'FB' else (r * VIEW[view][3] < -0.015) | (np.abs(r) > 0.04)] = np.nan; ok = ~np.isnan(r); n = len(r)
        if ok.sum() < 8: return F
        i = np.arange(n); r = np.interp(i, i[ok], r[ok], period=n); L = np.linalg.norm(np.roll(rim, -1, 0) - rim, axis=1); t = np.r_[0, np.cumsum(L)[:-1]]; tot = L.sum()
        dt = np.abs(t[:, None] - t[None]); dt = np.minimum(dt, tot - dt); K = np.exp(-(dt / 0.05) ** 2) * L; r = (K @ r) / K.sum(1)
        def D(a, b):
            a, b = np.asarray(a, float), np.asarray(b, float); d2 = (a[..., None] - rim[:, 0]) ** 2 + (b[..., None] - rim[:, 1]) ** 2 + 4e-4; W = L / d2 ** 1.5; return F(a, b) + (W * r).sum(-1) / W.sum(-1)
        return D
    def sheet(s, view, poly, c, lift, uv, skirt=0.0, cell=0.12):
        """The outline filled with the fitted sheet, lifted off the skin; skirt folds its rim inward so no gap shows."""
        u, v, w, sg = VIEW[view]; P = np.asarray(poly, float); lo, hi = P.min(0), P.max(0); n = np.maximum(np.ceil((hi - lo) / cell).astype(int), 1)
        F, h = c, 0.01
        def vert(a, b, back=0.0, nr=None):
            g = np.zeros(3); g[w] = 1; g[u] = -(F(a + h, b) - F(a - h, b)) / (2 * h); g[v] = -(F(a, b + h) - F(a, b - h)) / (2 * h); g *= sg / np.linalg.norm(g)
            p = np.zeros(3); p[u], p[v], p[w] = a, b, F(a, b); p += g * (lift - back); return np.r_[p, g if nr is None else nr, uv]
        flat = lambda a, b: np.r_[_place(u, v, a, b), 0, 0, 0, uv]
        G = []
        xs, ys = np.linspace(lo[0], hi[0], n[0] + 1), np.linspace(lo[1], hi[1], n[1] + 1)
        for a0, a1 in zip(xs, xs[1:]):
            for b0, b1 in zip(ys, ys[1:]):
                q = [flat(a0, b0), flat(a1, b0), flat(a1, b1), flat(a0, b1)]; G += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
        T = np.array(G); Q = P if turn(P) > 0 else P[::-1]
        for a, b in zip(Q, np.roll(Q, -1, 0)):
            e = b - a; m = np.zeros(3); m[u], m[v] = e[1], -e[0]; T, _ = halves(T, m, m[u] * a[0] + m[v] * a[1])
        out = [[vert(p[u], p[v]) for p in t] for t in T]
        if skirt:
            for a, b in zip(Q, np.roll(Q, -1, 0)):
                k = max(int(np.linalg.norm(b - a) / cell), 1); e = (b - a) / np.linalg.norm(b - a); o = np.zeros(3); o[u], o[v] = e[1], -e[0]
                for i in range(k):
                    p, q = a + (b - a) * i / k, a + (b - a) * (i + 1) / k
                    A, B, C, D = vert(*p, 0, o), vert(*q, 0, o), vert(*q, skirt, o), vert(*p, skirt, o); out += [[A, B, C], [A, C, D]]
        out = np.array(out); bad = np.einsum('ij,ij->i', fnormal(out), out[:, :, 3:6].mean(1)) < 0; out[bad] = out[bad][:, ::-1]; return out
    def window(s, view, frame, panes, part, near=-9, lift=0.004, extra=None):
        ex = extra if extra is not None else np.zeros((0, 3, 8)); c = s.fit(view, frame, ex, near); s.clear(view, frame, c, near)
        s.P[part].append(s.sheet(view, frame, c, lift, SW['rubber'], 0.13 if view in 'FB' else 0.07))
        for p in panes: s.glass.append(s.sheet(view, p, c, lift + 0.005, GLASS))
        return c
    def patch(s, view, poly, sw, part, near=-9, lift=0.002):
        c = s.fit(view, poly, np.zeros((0, 3, 8)), near); s.cut(view, poly, near); s.P[part].append(s.sheet(view, poly, c, lift, SW[sw], 0.05))
    def smooth(s, r=0.05, crease=0.82):
        """One shading normal per patch of skin: the area-weighted mean of nearby faces that point the same way."""
        T = s.skin(); n = fnormal(T); ar = np.linalg.norm(np.cross(T[:, 1, :3] - T[:, 0, :3], T[:, 2, :3] - T[:, 0, :3]), axis=1); C = T[:, :, :3].mean(1)
        # faces sampled at their corners' midpoints too, so a big flat triangle counts all over itself
        pts = np.concatenate([C, T[:, :, :3].reshape(-1, 3)]); idx = np.concatenate([np.arange(len(T)), np.repeat(np.arange(len(T)), 3)]); tree = cKDTree(pts)
        for name in s.P:
            for X in s.P[name]:
                fn = fnormal(X); V = X[:, :, :3].reshape(-1, 3); near = tree.query_ball_point(V, r)
                for k, q in enumerate(near):
                    f = idx[np.unique(q)] if len(q) else []; m = fn[k // 3]
                    if len(f) == 0: continue
                    f = np.unique(f); g = n[f]; ok = g @ m > crease
                    if ok.any(): a = (g[ok] * ar[f][ok, None]).sum(0); L = np.linalg.norm(a); X[k // 3, k % 3, 3:6] = a / L if L > 1e-9 else m

def fine(T, most=0.3):
    """Halve long triangles, so a later cut only splits what is near it instead of slivering a whole wall."""
    while True:
        E = np.linalg.norm(np.roll(T[:, :, :3], -1, 1) - T[:, :, :3], axis=2); k = E.argmax(1); big = E.max(1) > most
        if not big.any(): return T
        B, k = T[big], k[big]; r = np.arange(len(B)); a, b, c = B[r, k], B[r, (k + 1) % 3], B[r, (k + 2) % 3]; m = (a + b) / 2
        T = np.concatenate([T[~big], np.stack([a, m, c], 1), np.stack([m, b, c], 1)])

def merge(T):
    """The flat faces of a built part, welded back into as few triangles as their outlines need."""
    import mapbox_earcut, shapely
    from shapely.ops import unary_union
    n = fnormal(T); o = np.einsum('ij,ij->i', n, T[:, 0, :3]); out = []
    e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]
    keys = np.concatenate([np.round(n, 2) + 0.0, np.round(o, 3)[:, None]], 1); _, g = np.unique(keys, axis=0, return_inverse=True)
    for k in np.unique(g):
        F = T[g == k]; m = fnormal(F)[0]; a = np.eye(3)[np.abs(m).argmin()]; x = np.cross(m, a); x /= np.linalg.norm(x); y = np.cross(m, x); c0 = F[0, 0, :3]
        XY = np.stack([(F[:, :, :3] - c0) @ x, (F[:, :, :3] - c0) @ y], -1); area = np.abs(np.cross(np.c_[XY[:, 1] - XY[:, 0], 0 * o[:len(F)]], np.c_[XY[:, 2] - XY[:, 0], 0 * o[:len(F)]])[:, 2])
        left = area > 1e-9
        while left.any():
            i = np.where(left, area, 0).argmax(); H = np.c_[XY[i], np.ones(3)]; M = np.linalg.solve(H, F[i, :, 6:])      # its uv map
            same = left & (np.abs(np.concatenate([XY, np.ones(XY.shape[:2] + (1,))], -1) @ M - F[:, :, 6:]).max((1, 2)) < 2e-3); same[i] = True; left &= ~same
            U = unary_union([shapely.Polygon(np.round(p, 5)).buffer(1e-5, join_style=2) for p in XY[same]]).buffer(-1e-5, join_style=2).simplify(2e-5)
            for P in getattr(U, 'geoms', [U]):
                if P.area < 1e-7: continue
                R = [np.array(r.coords)[:-1] for r in [P.exterior, *P.interiors]]; V = np.concatenate(R); I = mapbox_earcut.triangulate_float64(V, np.cumsum([len(r) for r in R]).astype(np.uint32)).reshape(-1, 3)
                W = np.concatenate([c0 + V[:, :1] * x + V[:, 1:] * y, np.tile(m, (len(V), 1)), np.c_[V, np.ones(len(V))] @ M], 1); t = W[I]; bad = fnormal(t) @ m < 0; t[bad] = t[bad][:, ::-1]; out.append(t)
    return np.concatenate(out)

def _place(u, v, a, b): p = np.zeros(3); p[u], p[v] = a, b; return p
GLASS = np.zeros(2)

def grow(P, d):
    """An outline pushed outward by d on every edge."""
    P = np.asarray(P, float)
    if turn(P) < 0: P = P[::-1]
    e = np.roll(P, -1, 0) - P; n = np.stack([e[:, 1], -e[:, 0]], 1); n /= np.linalg.norm(n, axis=1, keepdims=True); o = (n * P).sum(1) + d; out = []
    for i in range(len(P)): out.append(np.linalg.solve(np.array([n[i - 1], n[i]]), [o[i - 1], o[i]]))
    return np.array(out)

def block(lo, hi, uv, bevel=0.0):
    """A closed box with flat faces; bevel cuts its twelve edges."""
    lo, hi = np.array(lo, float), np.array(hi, float); T = []
    c, h = (lo + hi) / 2, (hi - lo) / 2
    def poly(pts, n):
        pts = np.array(pts); n = np.array(n, float) / np.linalg.norm(n)
        if np.dot(np.cross(pts[1] - pts[0], pts[2] - pts[0]), n) < 0: pts = pts[::-1]
        for k in range(1, len(pts) - 1): T.append([np.r_[c + p, n, uv] for p in (pts[0], pts[k], pts[k + 1])])
    b = bevel
    for a in range(3):
        u, v = (a + 1) % 3, (a + 2) % 3
        for s in (1, -1):
            q = []
            for x, y in ((1, 1), (-1, 1), (-1, -1), (1, -1)): p = np.zeros(3); p[a] = s * h[a]; p[u] = x * (h[u] - b); p[v] = y * (h[v] - b); q.append(p)
            n = np.zeros(3); n[a] = s; poly(q, n)
            if b:
                for t in (1, -1):   # edge between faces a and u
                    q = []
                    for y in (1, -1):
                        p = np.zeros(3); p[a] = s * h[a]; p[u] = t * (h[u] - b); p[v] = y * (h[v] - b); r = p.copy(); r[a] = s * (h[a] - b); r[u] = t * h[u]; q += [p, r] if y == 1 else [r, p]
                    n = np.zeros(3); n[a], n[u] = s, t; poly(q, n)
    if b:
        for x in (1, -1):
            for y in (1, -1):
                for z in (1, -1):
                    g = np.array([x, y, z]); q = []
                    for a in range(3): p = g * (h - b); p[a] = g[a] * h[a]; q.append(p)
                    poly(q, g)
    return np.array(T)

def start(path):
    global GLASS
    j, b = read(path); mats = [m['name'] for m in j['materials']]; M = {m['name']: m for m in j['meshes']}
    names = [mats[p['material']] for p in M['body']['primitives']]; car = Car(j, b, names); car.main = 'paint' if 'paint' in names else 'body'
    for p in M['body']['primitives']: car.P[mats[p['material']]].append(soup(j, b, p))
    old = np.concatenate([soup(j, b, p) for p in M['glass']['primitives']]); return car, old

def parts(T):
    """Connected pieces of a soup."""
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    _, I = np.unique(np.round(T[:, :, :3].reshape(-1, 3), 4), axis=0, return_inverse=True); I = I.reshape(-1, 3); n = I.max() + 1
    g = coo_matrix((np.ones(len(I) * 2), (np.r_[I[:, 0], I[:, 1]], np.r_[I[:, 1], I[:, 2]])), (n, n)); l = connected_components(g, False)[1][I[:, 0]]
    return [T[l == k] for k in np.unique(l)]

def finish(car, out):
    write(out, car.j, car.b, {'body': [(n, np.concatenate(v)) for n, v in car.P.items() if v], 'glass': [('glass', np.concatenate(car.glass))]})
    print(' '.join(f'{n}={sum(map(len, v))}' for n, v in car.P.items()), end='  '); print(os.path.relpath(out), 'body', sum(len(x) for v in car.P.values() for x in v), 'glass', sum(map(len, car.glass)))

def shell(car, wells, sill, bottom, keep=()):
    """One paint over the whole skin, dark in the wheel wells and underneath, nothing left hanging below the sills round the wheels."""
    for n in car.P:
        if n in ('wheel', 'well'): continue
        for i, T in enumerate(car.P[n]):
            T = to(T, SW['paint']); fn = fnormal(T); C = T[:, :, :3].mean(1)
            dark = (fn[:, 1] < -0.6) & (C[:, 1] < bottom)
            for z, r in wells:
                d = np.stack([0.36 - C[:, 1], z - C[:, 2]], 1); L = np.linalg.norm(d, axis=1)
                dark |= (L < r + 0.05) & ((fn[:, [1, 2]] * d).sum(1) / np.maximum(L, 1e-6) > 0.45) & (np.abs(fn[:, 0]) < 0.8)
            for z, r in wells: dark |= (np.hypot(0.36 - C[:, 1], z - C[:, 2]) < r + 0.03) & (np.abs(C[:, 0]) < car.inner)      # seen between the spokes
            T[dark, :, 6:] = SW['dark']; car.P[n][i] = T
    for z, r in wells:
        def f(T):
            C = T[:, :, :3]; m = (np.abs(C[:, :, 2] - z).max(1) < r + 0.12) & (C[:, :, 1].min(1) < sill)
            return np.concatenate([T[~m], halves(T[m], (0, -1, 0), -sill)[0]])
        car.each(f)

def sedan(src, out):
    car, old = start(src); near = 0.35; car.far = 0.835; car.inner = 0.72; global GLASS
    GLASS = np.median(old[:, :, 6:].reshape(-1, 2), 0)
    shell(car, [(1.44, 0.38), (-1.27, 0.38)], 0.25, 0.45); car.smooth()
    B = 'body'
    side = [(0.80, 1.015), (0.27, 1.425), (0.10, 1.468), (-0.76, 1.468), (-0.93, 1.435), (-1.18, 1.15), (-1.18, 1.02)]
    front = [(0.70, 1.04), (0.245, 1.392), (0.09, 1.443), (-0.17, 1.443), (-0.17, 1.04)]; rear = [(-0.225, 1.04), (-0.225, 1.443), (-0.75, 1.443), (-0.91, 1.41), (-1.15, 1.14), (-1.15, 1.045)]
    screen = [(-0.75, 1.05), (0.75, 1.05), (0.60, 1.42), (0.55, 1.448), (0.28, 1.468), (-0.28, 1.468), (-0.55, 1.448), (-0.60, 1.42)]; back = [(-0.705, 1.155), (0.705, 1.155), (0.595, 1.42), (0.54, 1.448), (0.28, 1.468), (-0.28, 1.468), (-0.54, 1.448), (-0.595, 1.42)]
    up = lambda T, a, s: T[fnormal(T)[:, a] * s > 0.3]
    for v, s in (('R', 1), ('L', -1)): car.window(v, side, [front, rear], B, near, extra=up(old, 0, s))
    car.window('F', grow(screen, 0.022), [screen], B, 0.1, extra=up(old, 2, 1)); car.window('B', grow(back, 0.035), [back], B, 0.8, extra=up(old, 2, -1))
    car.P[B] += [block((-0.42, 0.95, -1.05), (0.42, 1.34, 0.30), SW['rubber']), block((-0.60, 0.45, -1.9), (0.60, 0.95, 1.0), SW['rubber'])]      # a dark core: no gap shows daylight
    # doors, handles, sill
    for v in 'RL':
        for a, b in (((0.86, 0.33), (0.86, 1.0)), ((-0.2, 0.30), (-0.2, 1.01)), ((-1.05, 0.72), (-1.17, 1.01)), ((0.86, 0.33), (-0.85, 0.33))): car.line(v, a, b, near=0.5)
        car.paint(v, rect(-0.17, 0.865, -0.04, 0.892), 'rubber', near=0.5); car.paint(v, rect(-1.06, 0.865, -0.93, 0.892), 'rubber', near=0.5)
        car.paint(v, rect(0.98, 0.50, -0.86, 0.535), 'rubber', near=0.5)
    # head lamps wrap the corner: a dark surround, the lens, an amber corner
    for s in (1, -1):
        X = lambda q: [(s * x, y) for x, y in q]
        car.paint('F', X([(0.37, 0.65), (0.395, 0.745), (0.54, 0.80), (0.95, 0.80), (0.95, 0.65)]), 'rubber', near=1.95)
        car.paint('F', X([(0.40, 0.663), (0.42, 0.738), (0.55, 0.787), (0.70, 0.787), (0.70, 0.663)]), 'lens', near=1.95)
        car.paint('F', X([(0.715, 0.663), (0.715, 0.787), (0.95, 0.787), (0.95, 0.663)]), 'amber', near=1.95)
        car.paint('B', X([(0.395, 0.775), (0.395, 0.935), (0.95, 0.935), (0.95, 0.775)]), 'rubber', near=2.05)
        car.paint('B', X([(0.41, 0.788), (0.41, 0.922), (0.50, 0.922), (0.50, 0.788)]), 'white', near=2.05)
        car.paint('B', X([(0.512, 0.788), (0.512, 0.922), (0.95, 0.922), (0.95, 0.788)]), 'red', near=2.05)
    for v in 'RL':
        car.paint(v, rect(2.4, 0.65, 2.02, 0.80), 'rubber', near=0.5, facing=0.3); car.paint(v, rect(2.4, 0.663, 2.035, 0.787), 'amber', near=0.5, facing=0.3)
        car.paint(v, rect(-2.4, 0.775, -2.12, 0.935), 'rubber', near=0.5, facing=0.3); car.paint(v, rect(-2.4, 0.788, -2.135, 0.922), 'red', near=0.5, facing=0.3)
    car.paint('F', [(-0.23, 0.645), (-0.29, 0.73), (0.29, 0.73), (0.23, 0.645)], 'rubber', near=1.9)
    for y in (0.672, 0.70): car.line('F', (-0.24, y), (0.24, y), 0.007, 'chrome', 1.9)
    car.paint('F', rect(-0.50, 0.40, 0.50, 0.455), 'rubber', near=1.9); car.paint('F', rect(-0.46, 0.325, 0.46, 0.375), 'rubber', near=1.9)
    car.paint('B', rect(-0.38, 0.79, 0.38, 0.92), 'rubber', near=1.9); car.paint('B', rect(-0.17, 0.80, 0.17, 0.91), 'plate', near=1.9)
    car.line('B', (-0.62, 0.70), (0.62, 0.70), 0.008); car.paint('B', rect(-0.6, 0.605, 0.6, 0.64), 'rubber', near=1.9)
    finish(car, out)

def minivan(src, out):
    car, old = start(src); near = 0.3; car.far = 0.765; car.inner = 0.62; global GLASS
    GLASS = np.median(old[:, :, 6:].reshape(-1, 2), 0)
    mirrors = [p for p in parts(old) if np.abs(p[:, :, 0]).max() > 0.80]
    shell(car, [(1.59, 0.40), (-1.44, 0.40)], 0.24, 0.45); car.smooth()
    for n in car.P:     # the mirror shells
        for T in car.P[n]: T[np.abs(T[:, :, 0]).min(1) > 0.765, :, 6:] = SW['dark']
    front = [(1.20, 1.135), (1.18, 1.185), (0.62, 1.60), (0.46, 1.65), (0.205, 1.66), (0.205, 1.135)]
    slide = [(0.045, 1.14), (0.045, 1.665), (-0.93, 1.67), (-0.93, 1.14)]; quarter = [(-0.985, 1.14), (-0.985, 1.67), (-1.80, 1.665), (-1.92, 1.58), (-2.00, 1.22), (-1.96, 1.14)]
    rear = [(0.09, 1.105), (0.09, 1.705), (-1.86, 1.705), (-1.985, 1.60), (-2.075, 1.21), (-2.04, 1.105)]
    lead = [(1.24, 1.105), (1.205, 1.20), (0.63, 1.628), (0.465, 1.68), (0.148, 1.69), (0.148, 1.105)]
    screen = [(-0.62, 1.22), (0.62, 1.22), (0.515, 1.61), (0.45, 1.640), (0.25, 1.655), (-0.25, 1.655), (-0.45, 1.640), (-0.515, 1.61)]; back = [(-0.585, 1.10), (0.585, 1.10), (0.59, 1.30), (0.47, 1.675), (-0.47, 1.675), (-0.59, 1.30)]
    up = lambda T, a, s: T[fnormal(T)[:, a] * s > 0.3]; g = np.concatenate([p for p in parts(old) if np.abs(p[:, :, 0]).max() <= 0.80])
    for v, s in (('R', 1), ('L', -1)):
        car.window(v, lead, [front], 'trim', near, extra=up(g, 0, s)); car.window(v, rear, [slide, quarter], 'trim', near, extra=up(g, 0, s))
    car.window('F', grow(screen, 0.045), [screen], 'trim', 0.3, extra=up(g, 2, 1)); car.window('B', grow(back, 0.04), [back], 'trim', 1.6, extra=up(g, 2, -1))
    for m in mirrors: car.P['trim'].append(to(m, SW['dark']))
    car.P['trim'] += [block((-0.45, 1.05, -1.95), (0.45, 1.58, 0.70), SW['rubber']), block((-0.55, 0.5, -2.05), (0.55, 1.05, 1.2), SW['rubber'])]      # a dark core
    for v in 'RL':
        car.patch(v, rect(0.085, 1.03, 0.155, 1.715), 'paint', 'paint', 0.3, 0.003); car.patch(v, rect(0.13, 1.03, 0.36, 1.112), 'paint', 'paint', 0.3, 0.002)
        car.patch(v, rect(-0.16, 0.88, -0.03, 1.05), 'paint', 'paint', 0.5, 0.001)
        for a, b in (((1.13, 0.78), (1.13, 1.10)), ((0.137, 0.30), (0.137, 1.70)), ((-0.96, 0.80), (-0.96, 1.11)), ((1.10, 0.31), (-0.98, 0.31))): car.line(v, a, b, near=0.5)
        car.line(v, (-1.0, 0.985), (-2.0, 0.985), 0.012, near=0.5)
        car.paint(v, rect(0.18, 0.95, 0.33, 0.985), 'rubber', near=0.5); car.paint(v, rect(-0.12, 0.90, -0.07, 1.03), 'rubber', near=0.5)
        car.paint(v, rect(1.17, 0.50, -1.0, 0.545), 'rubber', near=0.5)
    for s in (1, -1):
        X = lambda q: [(s * x, y) for x, y in q]
        car.paint('F', X([(0.345, 0.645), (0.40, 0.85), (0.95, 0.85), (0.95, 0.645)]), 'rubber', 'trim', 1.95)
        car.paint('F', X([(0.375, 0.715), (0.413, 0.838), (0.95, 0.838), (0.95, 0.715)]), 'lens', 'lights', 1.95)
        car.paint('F', X([(0.362, 0.658), (0.374, 0.705), (0.95, 0.705), (0.95, 0.658)]), 'amber', 'lights', 1.95)
        car.paint('B', X([(0.64, 0.75), (0.64, 1.04), (0.95, 1.04), (0.95, 0.75)]), 'rubber', 'trim', 2.0)
        car.paint('B', X([(0.652, 0.872), (0.652, 1.028), (0.95, 1.028), (0.95, 0.872)]), 'red', 'lights', 2.0)
        car.paint('B', X([(0.652, 0.762), (0.652, 0.862), (0.95, 0.862), (0.95, 0.762)]), 'white', 'lights', 2.0)
    for v in 'RL':
        car.paint(v, rect(2.45, 0.645, 2.0, 0.85), 'rubber', 'trim', 0.5, 0.15); car.paint(v, rect(2.45, 0.715, 2.013, 0.838), 'lens', 'lights', 0.5, 0.15); car.paint(v, rect(2.45, 0.658, 2.013, 0.705), 'amber', 'lights', 0.5, 0.3)
        car.paint(v, rect(-2.33, 0.75, -2.17, 1.04), 'rubber', 'trim', 0.66, 0.2); car.paint(v, rect(-2.33, 0.872, -2.182, 1.028), 'red', 'lights', 0.66, 0.2); car.paint(v, rect(-2.33, 0.762, -2.182, 0.862), 'white', 'lights', 0.66, 0.2)
    car.paint('F', [(-0.30, 0.665), (-0.345, 0.81), (0.345, 0.81), (0.30, 0.665)], 'rubber', near=1.9)
    for y in (0.70, 0.737, 0.774): car.line('F', (-0.30, y), (0.30, y), 0.010, 'chrome', 1.9)
    car.paint('F', rect(-0.38, 0.30, 0.38, 0.385), 'rubber', near=1.9); car.paint('F', rect(-0.16, 0.43, 0.16, 0.535), 'plate', near=1.9)
    car.patch('B', rect(-0.36, 0.83, 0.36, 1.045), 'rubber', 'trim', 1.9, 0.003); car.paint('B', rect(-0.16, 0.87, 0.16, 0.98), 'plate', near=1.9)
    car.paint('B', rect(-0.62, 0.43, 0.62, 0.47), 'rubber', near=1.9); car.line('B', (-0.62, 0.70), (0.62, 0.70), 0.009)
    finish(car, out)

TILE = lambda x0, y0, x1, y1: (x0 / SIZE, y0 / SIZE, x1 / SIZE, y1 / SIZE)
EMS, TOWN, AMB, UNIT, BEAT = (16, 280, 496, 520), (16, 540, 1008, 660), (16, 680, 1008, 800), (520, 280, 760, 380), (520, 400, 1008, 520)

def beat(im, d):
    """The town's own mark: a red pulse line (no cross, no star: both of those are protected emblems)."""
    x0, y0, x1, y1 = BEAT; w, h = x1 - x0, y1 - y0; g = Image.new('RGB', (w * 2, h * 2), COL['box'])
    q = [(0, .55), (.30, .55), (.36, .38), (.42, .55), (.47, .55), (.52, .08), (.58, .95), (.63, .55), (.70, .55), (.75, .42), (.80, .55), (1, .55)]
    ImageDraw.Draw(g).line([(a * w * 2, b * h * 2) for a, b in q], fill=COL['red'], width=26, joint='curve'); im.paste(g.resize((w, h), Image.LANCZOS), (x0, y0))

AMB_TILES = [lettering('EMS', EMS, COL['blue'], COL['box']), lettering('PORT CALDER', TOWN, COL['blue'], COL['box']), lettering('AMBULANCE', AMB, COL['red'], COL['box']), lettering('UNIT 7', UNIT, COL['blue'], COL['box']), beat]

def ambulance(src, out):
    car, old = start(src); car.far = 1.03; car.inner = 0.86; global GLASS
    GLASS = np.median(old[:, :, 6:].reshape(-1, 2), 0)
    mirrors = [p for p in parts(old) if np.abs(p[:, :, 0]).max() > 1.05 and p[:, :, 2].min() > 1.2]
    # off comes the old box, everything behind the cab above the frame rails, and the light bar
    def off(T):
        C = T[:, :, :3].mean(1); keep = ~((C[:, 2] < 1.09) & (C[:, 1] > 0.36)) & ~((C[:, 1] > 2.135) & (C[:, 2] < 1.62)) & ~((C[:, 2] < -3.05)); return T[keep]
    car.each(off); shell(car, [(2.54, 0.40), (-0.73, 0.40), (-1.53, 0.40)], 0.36, 0.55); car.smooth()
    for n in car.P:
        for i, T in enumerate(car.P[n]):
            a, b = halves(T, (0, 1, 0), 0.44); a = to(a, SW['dark']); T = np.concatenate([a, b])     # the frame, black
            C = T[:, :, :3].mean(1); T[(np.abs(C[:, 0]) > 1.0) & (C[:, 1] > 1.35) & (C[:, 2] > 1.4), :, 6:] = SW['dark']     # mirrors
            T[(C[:, 1] > 1.44) & (C[:, 2] > 2.52), :, 6:] = SW['dark']      # wipers
            car.P[n][i] = T
    for m in mirrors: car.P['trim'].append(to(m, SW['dark']))
    door = [(2.19, 1.425), (2.17, 1.52), (1.76, 1.915), (1.62, 1.955), (1.37, 1.955), (1.37, 1.425)]
    screen = [(-0.93, 1.475), (0.93, 1.475), (0.80, 2.005), (-0.80, 2.005)]; up = lambda T, a, s: T[fnormal(T)[:, a] * s > 0.3]
    g = np.concatenate([p for p in parts(old) if np.abs(p[:, :, 0]).max() <= 1.05 and p[:, :, 2].min() > 1.09])
    for v, s in (('R', 1), ('L', -1)): car.window(v, grow(door, 0.045), [door], 'trim', 0.55, extra=up(g, 0, s))
    car.window('F', grow(screen, 0.05), [screen], 'trim', 1.6, extra=up(g, 2, 1))
    # cab: bumper, grille, lamps, the stripe, the doors
    car.paint('F', rect(-1.3, 0.3, 1.3, 0.70), 'dark', 'trim', 2.7, -2)
    for v in 'RL': car.paint(v, rect(3.4, 0.3, 2.90, 0.70), 'dark', 'trim', 0.3, -2)
    car.paint('F', rect(-1.3, 1.06, 1.3, 1.20), 'red', 'marking', 1.12, 0.02); car.both(rect(3.4, 1.06, 1.09, 1.20), 'red', 'marking', 0.55, 0.02)
    car.both(rect(2.27, 1.225, 1.09, 1.25), 'blue', 'marking', 0.55, 0.02)
    car.paint('F', [(-0.50, 0.73), (-0.60, 1.03), (0.60, 1.03), (0.50, 0.73)], 'rubber', 'trim', 2.8)
    for y in (0.79, 0.85, 0.91, 0.97): car.line('F', (-0.49, y), (0.49, y), 0.014, 'grey', 2.8)
    for s in (1, -1):
        X = lambda q: [(s * x, y) for x, y in q]
        car.paint('F', X([(0.565, 0.835), (0.625, 1.04), (1.3, 1.04), (1.3, 0.835)]), 'rubber', 'trim', 2.8); car.paint('F', X([(0.60, 0.855), (0.65, 1.02), (0.845, 1.02), (0.845, 0.855)]), 'lens', 'lights', 2.8)
        car.paint('F', X([(0.865, 0.855), (0.865, 1.02), (1.3, 1.02), (1.3, 0.855)]), 'amber', 'lights', 2.8)
    for v in 'RL':
        car.paint(v, rect(3.4, 0.835, 3.0, 1.04), 'rubber', 'trim', 0.5, 0.25); car.paint(v, rect(3.4, 0.855, 3.02, 1.02), 'amber', 'lights', 0.5, 0.25)
        car.line(v, (2.27, 0.80), (2.27, 1.40), 0.011, near=0.6); car.line(v, (1.29, 0.50), (1.29, 2.0), 0.011, near=0.6); car.line(v, (2.12, 0.50), (1.29, 0.50), 0.011, near=0.6)
        car.paint(v, rect(1.36, 1.285, 1.52, 1.325), 'rubber', 'trim', 0.6)
    # the new box: one body with a notch over the rear axles
    X, F, B, Y0, Y1 = 1.17, 1.07, -3.10, 0.42, 2.56; wb, bx = SW['box'], Car(car.j, car.b, ['paint', 'trim', 'marking', 'lights']); bx.main = 'paint'
    top = block((-X, 0.86, B), (X, Y1, F), wb, 0.035); nose = block((-X, Y0, -0.30), (X, 0.93, F), wb, 0.035); tail = block((-X, Y0, B), (X, 0.93, -1.98), wb, 0.035)
    # the three share their seam at 0.86 to 0.93: drop the hidden faces there so the sides read as one sheet
    top = np.concatenate([top[(top[:, :, 1].min(1) > 0.90)], halves(halves(top[top[:, :, 1].min(1) <= 0.90], (0, -1, 0), -0.90)[0], (0, 1, 0), 9)[0]])
    lower = [halves(t, (0, 1, 0), 0.90)[0] for t in (nose, tail)]
    bx.P['paint'] = [fine(top)] + [fine(t) for t in lower]
    roof = lambda z0, z1: block((-X + 0.004, 0.80, z1), (X - 0.004, 0.902, z0), wb)     # the strip over the wheels
    bx.P['paint'].append(roof(-0.27, -2.01)); bx.P['trim'].append(block((-0.72, 0.36, -2.0), (0.72, 0.84, -0.28), SW['dark'])); bx.P['trim'].append(block((-X + 0.01, 0.792, -1.99), (X - 0.01, 0.802, -0.29), SW['dark']))
    bx.P['trim'].append(block((-0.95, 0.34, B + 0.1), (0.95, 0.43, F - 0.1), SW['dark']))
    for v in 'RL':
        bx.paint(v, rect(F, 1.06, B, 1.20), 'red', 'marking'); bx.paint(v, rect(F, 1.225, B, 1.25), 'blue', 'marking')
        bx.paint(v, rect(F, Y0, B, 0.47), 'dark', 'trim')
        for z0, z1, y0, y1 in ((0.98, 0.42, 0.52, 2.30), (0.34, -0.22, 0.52, 1.03), (-2.12, -2.98, 0.52, 2.30)):
            for a, b in (((z0, y0), (z0, y1)), ((z1, y0), (z1, y1)), ((z0, y0), (z1, y0)), ((z0, y1), (z1, y1))): bx.line(v, a, b, 0.012, 'grey')
        for z, y in ((0.52, 0.80), (-0.12, 0.80), (-2.24, 0.80)): bx.paint(v, rect(z - 0.05, y - 0.05, z + 0.05, y + 0.05), 'dark', 'trim')
        bx.paint(v, rect(0.90, 1.60, 0.50, 2.12), 'rubber', 'trim'); bx.paint(v, rect(0.10, 1.55, -1.10, 2.15), TILE(*EMS), 'marking'); bx.paint(v, rect(-1.18, 1.62, -2.04, 2.08), TILE(*BEAT), 'marking')
        bx.paint(v, rect(0.30, 1.30, -1.96, 1.50), TILE(*TOWN), 'marking'); bx.paint(v, rect(-2.30, 1.55, -2.80, 1.75), TILE(*UNIT), 'marking')
        s = 1 if v == 'R' else -1
        bx.glass.append(flatpane('x', s * (X + 0.002), rect(0.875, 1.625, 0.525, 2.095)))
        for z in (0.80, -2.86): lamp(bx, (s * X, 2.43, z), 'x', s, 0.13, 0.055, 'red')
        lamp(bx, (s * X, 2.43, -1.03), 'x', s, 0.13, 0.055, 'amber')
    bx.paint('F', rect(-X, 1.06, X, 1.20), 'red', 'marking'); bx.paint('F', rect(-0.55, 2.40, 0.55, 2.50), TILE(*AMB), 'marking')
    for s in (1, -1): lamp(bx, (s * 0.95, 2.44, F), 'z', 1, 0.12, 0.055, 'red')
    # the back: two doors with windows, the name, chevrons, lamps
    bx.paint('B', rect(-X, 1.06, X, 1.20), 'red', 'marking'); bx.paint('B', rect(-X, 1.225, X, 1.25), 'blue', 'marking'); bx.paint('B', rect(-X, Y0, X, 0.47), 'dark', 'trim')
    bx.paint('B', rect(-0.80, 2.19, 0.80, 2.33), TILE(*AMB), 'marking')
    for a, b in (((-0.88, 0.50), (-0.88, 2.16)), ((0.88, 0.50), (0.88, 2.16)), ((0, 0.50), (0, 2.16)), ((-0.88, 2.16), (0.88, 2.16)), ((-0.88, 0.50), (0.88, 0.50))): bx.line('B', a, b, 0.013, 'grey')
    for s in (1, -1):
        bx.paint('B', [(s * 0.14, 1.52), (s * 0.74, 1.52), (s * 0.74, 2.08), (s * 0.14, 2.08)], 'rubber', 'trim'); bx.glass.append(flatpane('z', B - 0.002, [(s * 0.165, 1.545), (s * 0.715, 1.545), (s * 0.715, 2.055), (s * 0.165, 2.055)]))
        bx.paint('B', [(s * 0.05, 1.30), (s * 0.10, 1.30), (s * 0.10, 1.47), (s * 0.05, 1.47)], 'dark', 'trim')
        for i in range(5):  # chevrons: red over white, falling outward
            x = 0.06 + i * 0.165; bx.paint('B', [(s * x, 1.02), (s * (x + 0.08), 1.02), (s * (x + 0.26), 0.54), (s * (x + 0.18), 0.54)] if x + 0.26 < 0.87 else [(s * x, 1.02), (s * (x + 0.08), 1.02), (s * 0.86, 1.02 - (0.86 - x - 0.08) / 0.18 * 0.48), (s * 0.86, max(0.54, 1.02 - (0.86 - x) / 0.18 * 0.48))], 'red', 'marking')
        lamp(bx, (s * 1.02, 2.43, B), 'z', -1, 0.12, 0.055, 'red'); lamp(bx, (s * 1.02, 0.86, B), 'z', -1, 0.09, 0.06, 'red'); lamp(bx, (s * 1.02, 0.72, B), 'z', -1, 0.09, 0.05, 'amber'); lamp(bx, (s * 1.02, 0.60, B), 'z', -1, 0.09, 0.05, 'white')
    bx.P['trim'].append(block((-1.10, 0.37, -3.35), (1.10, 0.47, B + 0.02), SW['step'], 0.015))
    # the light bar on the cab roof; EmergencyLights lays its two flashing lenses over the red ends (keep the numbers in step)
    bx.P['trim'].append(block((-0.70, 2.10, 1.20), (0.70, 2.19, 1.50), SW['rubber'], 0.01)); bx.P['marking'].append(block((-0.18, 2.19, 1.21), (0.18, 2.34, 1.49), SW['white'], 0.02))
    for s in (1, -1): bx.P['marking'].append(block((min(s * 0.19, s * 0.70), 2.19, 1.21), (max(s * 0.19, s * 0.70), 2.34, 1.49), SW['red'], 0.02))
    print('box', len(bx.skin()), end=' to '); bx.P = {n: [merge(np.concatenate(v))] for n, v in bx.P.items() if v}; print(len(bx.skin()))
    for n in bx.P: car.P[n] += [t for t in bx.P[n] if len(t)]
    car.glass += bx.glass; finish(car, out)

def flatpane(axis, at, poly):
    P = np.asarray(poly, float); s = np.sign(at); T = []
    def v(p): return np.r_[(at, p[1], p[0]) if axis == 'x' else (p[0], p[1], at), (s, 0, 0) if axis == 'x' else (0, 0, s), GLASS]
    for k in range(1, len(P) - 1): T.append([v(P[0]), v(P[k]), v(P[k + 1])])
    T = np.array(T); bad = np.einsum('ij,ij->i', fnormal(T), T[:, 0, 3:6]) < 0; T[bad] = T[bad][:, ::-1]; return T

def lamp(c, at, axis, s, w, h, sw):
    """A lamp in a dark bezel standing off a wall."""
    a = 0 if axis == 'x' else 2; o = 2 - a
    for grow_, d, name, part in ((0.018, 0.018, 'rubber', 'trim'), (0, 0.034, sw, 'marking')):
        lo, hi = np.array(at, float), np.array(at, float); lo[o] -= w + grow_; hi[o] += w + grow_; lo[1] -= h + grow_; hi[1] += h + grow_; lo[a], hi[a] = sorted((at[a] - s * 0.01, at[a] + s * d)); c.P[part].append(block(lo, hi, SW[name], 0.006))

PAINT = dict(maroon=(104, 18, 28), black=(24, 25, 28), silver=(158, 162, 168), white=(226, 228, 230))

def far(near, src, out, angle=16.0):
    """The far car from the clean near one: neighbors of one color that lie nearly flat become one face. The colored edges
    and the panes stay exactly as they are; the wheels come from the old far model."""
    import bpy, math
    j, b = read(near); j1, b1 = read(src); mats = [m['name'] for m in j['materials']]; body = {}
    for p in next(m for m in j['meshes'] if m['name'] == 'body')['primitives']: body[mats[p['material']]] = soup(j, b, p)
    for n, T in body.items():
        if n in ('wheel', 'well', 'marking', 'lights') or len(T) < 50: continue
        V, I = np.unique(np.round(T[:, :, :3].reshape(-1, 3), 4), axis=0, return_inverse=True); I = I.reshape(-1, 3); ok = (I[:, 0] != I[:, 1]) & (I[:, 1] != I[:, 2]) & (I[:, 0] != I[:, 2])
        keys, col = np.unique(np.round(T[:, 0, 6:], 3), axis=0, return_inverse=True); flat = (np.abs(T[:, :, 6:] - T[:, :1, 6:]).max((1, 2)) < 1e-4)
        me = bpy.data.meshes.new(n); me.from_pydata(V.tolist(), [], I[ok & flat].tolist()); fc = col.ravel()[ok & flat]
        for _ in range(int(fc.max()) + 1): me.materials.append(None)
        if len(me.polygons) != len(fc): raise SystemExit('faces lost')
        me.polygons.foreach_set('material_index', fc.astype(np.int32)); import bmesh
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(angle), verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'}); bmesh.ops.triangulate(bm, faces=bm.faces)
        P = np.array([[v.co[:] for v in f.verts] for f in bm.faces]); c = np.array([f.material_index for f in bm.faces]); bm.free()
        X = np.concatenate([P, np.zeros(P.shape[:2] + (3,)), np.repeat(keys[c][:, None], 3, 1)], 2); fn = fnormal(X); q = T.reshape(-1, 8); tree = cKDTree(q[:, :3])
        for k, near_ in enumerate(tree.query_ball_point(P.reshape(-1, 3), 3e-4)):     # each corner keeps the near car's own shading
            m = fn[k // 3]; g = q[near_, 3:6]; X[k // 3, k % 3, 3:6] = g[(g @ m).argmax()] if len(g) and (g @ m).max() > 0.5 else m
        body[n] = np.concatenate([X, T[~flat]])
    glass = soup(j, b, next(m for m in j['meshes'] if m['name'] == 'glass')['primitives'][0])
    write(out, j1, b1, {'body': list(body.items()), 'glass': [('glass', glass)]}); print(os.path.relpath(out), 'body', sum(map(len, body.values())))

if __name__ == '__main__':
    src, out, tex = sys.argv[1:4]
    os.makedirs(f'{out}/LOD1', exist_ok=True)
    for kind, f in (('sedan-clean', sedan), ('minivan', minivan), ('ambulance', ambulance)):
        f(f'{src}/{kind}.glb', f'{out}/{kind}.glb'); far(f'{out}/{kind}.glb', f'{src}/LOD1/{kind}.glb', f'{out}/LOD1/{kind}.glb')
    own = np.array(Image.open(f'{sys.argv[4]}/sedan-clean_body.jpg').convert('RGB')).reshape(-1, 3) if len(sys.argv) > 4 else None
    sheet(f'{tex}/sedan-clean_body.jpg', (150, 154, 158) if own is None else tuple(int(v) for v in np.median(own[own.max(1) > 45], 0)))
    for n, c in PAINT.items(): sheet(f'{tex}/sedan-clean_body_{n}.jpg', c)
    sheet(f'{tex}/minivan_body.jpg', (98, 16, 34)); sheet(f'{tex}/ambulance_body.jpg', COL['box'], AMB_TILES)
