#!/usr/bin/env python3
"""The sedan's lamps drawn properly, and its lower bumper edge straight (Matthew, Dec 29: "the sedan has a head light that has a
triangle off"). The body wears plain color swatches, one to a face, so where amber met clear the line ran along the faces, in
teeth. Here the lamp faces get a picture of a lamp, laid over them as one piece, the same on both sides.
  python3 tools/cars/sedan_lamps.py      (from the project's root; works on sedan-clean, its LOD1 and its five body sheets)
Run once on the files as clean_cars.py leaves them."""
import json, struct, glob, numpy as np, cv2
ROOT = 'Assets/Art/Models/Cars/V2/'; SHEETS = 'Assets/Art/Textures/Cars/V2/sedan-clean_body*.jpg'
HEAD, TAIL = (32, 320, 512, 192), (32, 560, 512, 144)          # where the drawings go on the 1024 sheet: x, y, w, h
D = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}; N = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}

def load(f):
    b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; return json.loads(b[20:20 + n]), b[20 + n + 8:]
def read(j, b, i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; assert 'byteStride' not in v
    return np.frombuffer(b, D[a['componentType']], a['count'] * N[a['type']], v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(a['count'], -1).copy()

def split(P, A, keep, axis, at):
    """Cut the kept triangles along the plane axis = at. P (n,3,3) corners, A (n,3,k) what goes with them."""
    outP, outA = [P[~keep]], [A[~keep]]
    for p, a in zip(P[keep], A[keep]):
        d = p[:, axis] - at
        if (d >= 0).all() or (d <= 0).all(): outP.append(p[None]); outA.append(a[None]); continue
        hi, lo = [], []
        for k in range(3):
            l = (k + 1) % 3; (hi if d[k] >= 0 else lo).append((p[k], a[k]))
            if (d[k] >= 0) != (d[l] >= 0): t = d[k] / (d[k] - d[l]); m = (p[k] + (p[l] - p[k]) * t, a[k] + (a[l] - a[k]) * t); hi.append(m); lo.append(m)
        for poly in (hi, lo):
            for i in range(1, len(poly) - 1): outP.append(np.stack([poly[q][0] for q in (0, i, i + 1)])[None]); outA.append(np.stack([poly[q][1] for q in (0, i, i + 1)])[None])
    return np.concatenate(outP), np.concatenate(outA)

def on_sheet(u, v, box): x, y, w, h = box; return np.stack([(x + np.clip(u, 0.01, 0.99) * w) / 1024, (y + np.clip(v, 0.01, 0.99) * h) / 1024], -1)

def model(f):
    j, b = load(f); prim = next(m for m in j['meshes'] if m['name'] == 'body')['primitives'][0]; at = prim['attributes']
    P, Nn, U, I = [read(j, b, k) for k in (at['POSITION'], at['NORMAL'], at['TEXCOORD_0'], prim['indices'])]; I = I.reshape(-1, 3).astype(int)
    T, A = P[I].astype(np.float64), np.concatenate([Nn[I], U[I]], -1).astype(np.float64); sw = lambda A: (A[..., 3:5].mean(1) * 8).astype(int); IS = lambda s, *c: np.any([(s == k).all(1) for k in c], 0)
    # the bumpers' lower edge: ragged where dark trim met paint face by face. Straight now, dark under it
    c = T.mean(1); s = sw(A); lip = IS(s, (0, 0), (3, 0)) & (T[..., 1].min(1) < 0.31) & (np.abs(c[:, 2]) > 1.75) & (c[:, 1] < 0.36)
    T, A = split(T, A, lip, 1, 0.272); c = T.mean(1); s = sw(A); lip = IS(s, (0, 0), (3, 0)) & (np.abs(c[:, 2]) > 1.75) & (c[:, 1] < 0.33) & (T[..., 1].min(1) < 0.31)
    A[lip & (c[:, 1] < 0.272), :, 3:5] = [(3.5) / 8, .5 / 8]; A[lip & (c[:, 1] >= 0.272), :, 3:5] = [.5 / 8, .5 / 8]
    # head lamps: everything clear or amber at the nose, along the lamp from the grille round to the fender
    s = sw(A); c = T.mean(1); head = IS(s, (4, 0), (5, 0)) & (c[:, 2] > 1.9); q = T[head]; print(f, 'head faces', head.sum())
    run = lambda q: np.abs(q[..., 0]) * 0.86 - q[..., 2] * 0.51
    r = run(q); lo, hi = r.min(), r.max(); y0, y1 = q[..., 1].min(), q[..., 1].max(); A[head, :, 3:5] = on_sheet((r - lo) / (hi - lo), (y1 - q[..., 1]) / (y1 - y0), HEAD)
    # tail lamps: the red and the clear beside it (the license plate, in the middle, stays as it is)
    tail = IS(s, (6, 0), (7, 0)) & (c[:, 2] < -2.05) & (np.abs(c[:, 0]) > 0.3); q = T[tail]; r = np.abs(q[..., 0]) * 0.86 + q[..., 2] * 0.51; lo, hi = r.min(), r.max(); y0, y1 = q[..., 1].min(), q[..., 1].max(); print(' tail faces', tail.sum(), 'x', np.abs(q[..., 0]).min().round(2), np.abs(q[..., 0]).max().round(2))
    A[tail, :, 3:5] = on_sheet((r - lo) / (hi - lo), (y1 - q[..., 1]) / (y1 - y0), TAIL)
    # back into one mesh, each shared corner once
    V = np.concatenate([T, A], -1).reshape(-1, 8).astype(np.float32); V[:, 3:6] /= np.maximum(1e-6, np.linalg.norm(V[:, 3:6], axis=1, keepdims=True)); W, idx = np.unique(np.round(V, 5), axis=0, return_inverse=True); W = W.astype(np.float32); idx = idx.reshape(-1); print(' corners', len(P), '->', len(W), 'faces', len(I), '->', len(T)); assert len(W) < 65536
    new = {at['POSITION']: W[:, :3], at['NORMAL']: W[:, 3:6], at['TEXCOORD_0']: W[:, 6:8], prim['indices']: idx.astype(np.uint16)}; out = b''
    for i, v in enumerate(j['bufferViews']):
        d = b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]
        for k, a in enumerate(j['accessors']):
            if a['bufferView'] == i and k in new: d = new[k].tobytes(); a['count'] = len(new[k]) if new[k].ndim > 1 else new[k].size
            if a['bufferView'] == i and k == at['POSITION']: a['min'], a['max'] = W[:, :3].min(0).tolist(), W[:, :3].max(0).tolist()
        v['byteOffset'] = len(out); v['byteLength'] = len(d); out += d + b'\0' * (-len(d) % 4)
    j['buffers'][0]['byteLength'] = len(out); h = json.dumps(j, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4)
    open(f, 'wb').write(struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(h) + 8 + len(out)) + struct.pack('<II', len(h), 0x4E4F534A) + h + struct.pack('<II', len(out), 0x004E4942) + out)

def lamp(w=512, h=192, k=4):
    """A head lamp: a chrome bowl round the bulb behind fine flutes, and the amber corner behind its seam. BGR; the grille is on the left."""
    W, H = w * k, h * k; X, Y = np.meshgrid((np.arange(W) + .5) / W, (np.arange(H) + .5) / H); im = np.zeros((H, W, 3), np.float32)
    im[:] = np.array([198, 190, 184], np.float32) * (0.62 + 0.38 * (1 - Y))[..., None]
    d = np.hypot((X - 0.33) * w / h, (Y - 0.52)) ; bowl = np.clip((0.47 - d) / 0.03, 0, 1)[..., None]; ring = np.exp(-((d - 0.47) / 0.02) ** 2)[..., None]
    shade = (0.45 + 0.55 * np.clip((0.55 - Y) * 1.7 + 0.4 + 0.25 * np.sin(np.arctan2(Y - .52, (X - .33) * w / h) * 9), 0, 1))[..., None]; im = im * (1 - bowl) + np.array([236, 228, 222], np.float32) * shade * bowl; im = im * (1 - 0.6 * ring) + 40 * 0.6 * ring
    im += np.array([190, 235, 255], np.float32) * np.exp(-(d / 0.10) ** 2)[..., None]; im = im * (1 - 0.35 * np.exp(-((d - 0.13) / 0.02) ** 2))[..., None]
    im *= (0.93 + 0.07 * np.cos(X * 2 * np.pi * 46))[..., None]                                                     # flutes
    amber = np.clip((X - 0.735) / 0.004, 0, 1)[..., None]; o = np.array([24, 122, 236], np.float32) * (0.72 + 0.34 * (1 - Y) + 0.12 * np.cos(X * 2 * np.pi * 34))[..., None]; o += np.array([60, 90, 60], np.float32) * np.exp(-(np.hypot((X - .86) * w / h, Y - .5) / .16) ** 2)[..., None]; im = im * (1 - amber) + o * amber
    im *= (1 - 0.85 * np.exp(-((X - 0.735) / 0.007) ** 2))[..., None]                                                # the seam
    im += (55 * np.exp(-((Y - 0.13 - 0.05 * X) / 0.035) ** 2))[..., None]                                            # light along the top of the glass
    edge = np.minimum.reduce([Y, 1 - Y]); im *= np.clip(0.35 + edge / 0.05, 0, 1)[..., None]
    return cv2.resize(np.clip(im, 0, 255), (w, h), interpolation=cv2.INTER_AREA)

def tail(w=512, h=144, k=4):
    W, H = w * k, h * k; X, Y = np.meshgrid((np.arange(W) + .5) / W, (np.arange(H) + .5) / H)
    im = np.array([18, 14, 168], np.float32) * (0.75 + 0.35 * (1 - Y) + 0.10 * np.cos(Y * 2 * np.pi * 9))[..., None] * np.ones((H, W, 1), np.float32)
    white = np.clip((0.24 - X) / 0.004, 0, 1)[..., None]; im = im * (1 - white) + np.array([222, 220, 216], np.float32) * (0.75 + 0.3 * (1 - Y) + 0.08 * np.cos(X * 2 * np.pi * 60))[..., None] * white
    im += np.array([30, 40, 90], np.float32) * np.exp(-(np.hypot((X - .62) * w / h, Y - .5) / .3) ** 2)[..., None]
    for at in (0.24, 0.80): im *= (1 - 0.8 * np.exp(-((X - at) / 0.006) ** 2))[..., None]
    im += (45 * np.exp(-((Y - 0.14) / 0.04) ** 2))[..., None]; im *= np.clip(0.4 + np.minimum(Y, 1 - Y) / 0.06, 0, 1)[..., None]
    return cv2.resize(np.clip(im, 0, 255), (w, h), interpolation=cv2.INTER_AREA)

if __name__ == "__main__":
    for f in (ROOT + 'sedan-clean.glb', ROOT + 'LOD1/sedan-clean.glb'): model(f)
    for f in glob.glob(SHEETS):
        im = cv2.imread(f); assert im.shape == (1024, 1024, 3)
        for (x, y, w, h), p in ((HEAD, lamp()), (TAIL, tail())): im[y - 12:y + h + 12, x - 12:x + w + 12] = cv2.copyMakeBorder(p, 12, 12, 12, 12, cv2.BORDER_REPLICATE)
        cv2.imwrite(f, im, [cv2.IMWRITE_JPEG_QUALITY, 93])
