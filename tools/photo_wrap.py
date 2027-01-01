# Lays photo scans over a building that was painted by a picture generator: real brick at life size, clean trim.
#   python3 tools/photo_wrap.py <folder with the ambientCG scans> <repo> <out folder>
# The building's shape, its layout in the picture and the sizes of its files stay as they are. Scans: docs/TEXTURE-CREDITS.md
# It reads the pictures it replaces, so <repo> must be a copy from before the wrap (the commit before "Photo wrap test").
import sys, os, json, struct
import numpy as np, cv2
from scipy import ndimage as ndi


def load(p):
    d = open(p, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]; out = {}
    def g(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = np.dtype({5126: '<f4', 5123: '<u2', 5125: '<u4'}[a['componentType']]); c = {'VEC3': 3, 'VEC2': 2, 'SCALAR': 1, 'VEC4': 4}[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride') or t.itemsize * c
        r = np.frombuffer(b, np.uint8, st * (a['count'] - 1) + t.itemsize * c, o); return np.lib.stride_tricks.as_strided(r, (a['count'], t.itemsize * c), (st, 1)).copy().view(t).reshape(a['count'], c)
    for m in j['meshes']:
        for p_ in m['primitives']: A = p_['attributes']; I = g(p_['indices']).ravel().astype(int); name = j['materials'][p_['material']]['name']; new = [g(A[k])[I].reshape(-1, 3, c).astype(np.float64) for k, c in (('POSITION', 3), ('NORMAL', 3), ('TEXCOORD_0', 2))]; out[name] = [np.concatenate(q) for q in zip(out[name], new)] if name in out else new
    return out


def texels(P, N, U, S):
    """For every texel of the picture: where it is on the building, which way it faces, and which way the picture runs there."""
    pos, nor, tan, bit = (np.zeros((S, S, 3), np.float32) for _ in range(4)); hit = np.zeros((S, S), bool)
    for p, n, u in zip(P, N, U * S - .5):
        x0, y0 = np.floor(u.min(0)).astype(int) - 1; x1, y1 = np.ceil(u.max(0)).astype(int) + 1; x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, S - 1), min(y1, S - 1); a, b, c = u; d = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(d) < 1e-9 or x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); v = ((X - a[0]) * (c[1] - a[1]) - (Y - a[1]) * (c[0] - a[0])) / d; w = ((b[0] - a[0]) * (Y - a[1]) - (b[1] - a[1]) * (X - a[0])) / d; e = .8 / max(1e-6, np.sqrt(abs(d)))
        q = (v > -e) & (w > -e) & (v + w < 1 + e); k = 1 - v - w; inside = (v >= 0) & (w >= 0) & (k >= 0); yy, xx = Y[q], X[q]; free = inside[q] | ~hit[yy, xx]; yy, xx = yy[free], xx[free]; W = np.stack([k[q], v[q], w[q]], 1)[free]
        pos[yy, xx] = W @ p; nor[yy, xx] = W @ n; e1, e2 = p[1] - p[0], p[2] - p[0]; du1, dv1 = b - a; du2, dv2 = c - a; tan[yy, xx] = (e1 * dv2 - e2 * dv1) / d; bit[yy, xx] = -(e2 * du1 - e1 * du2) / d; hit[yy, xx] |= inside[q][free]
    ok = np.abs(nor).sum(2) > 0
    for v in (nor, tan, bit): v /= np.linalg.norm(v, axis=2, keepdims=True) + 1e-9
    return pos, nor, tan, bit, ok


def brick_sheet(folder, tone, mortar, seed=5, many=4, px=512, size=.98, vary=1.):
    """The scan laid four by four, every brick in it a shade of its own: color, the scan's normal, and what is brick. px a meter tile."""
    def pic(n): return cv2.resize(cv2.imread(f'{folder}/Bricks051/Bricks051_1K-JPG_{n}.jpg'), (px, px), interpolation=cv2.INTER_AREA)[..., ::-1].astype(np.float32) / 255
    c, n = pic('Color') ** 2.2, pic('NormalGL') * 2 - 1; red = np.clip((c[..., 0] - c[..., 2]) / (c.sum(2) + 1e-4) * 3.2 - .35, 0, 1); lum = c @ np.array([.3, .5, .2], np.float32)
    red = np.tile(red, (many, many)); lum = np.tile(lum, (many, many)); lab, m = ndi.label(ndi.binary_erosion(red > .55, iterations=2)); near = ndi.distance_transform_edt(lab == 0, return_distances=False, return_indices=True); lab = lab[near[0], near[1]]
    r = np.random.default_rng(seed); shade = r.normal(1, .13 * vary, m + 1).astype(np.float32); warm = r.normal(0, .045 * vary, m + 1).astype(np.float32); dark = r.random(m + 1) < .07; shade[dark] *= 1 - .38 * vary
    face = lum / ndi.mean(lum, red > .55, 1) if False else lum / lum[red > .55].mean(); joint = lum / lum[red < .25].mean(); tint = np.stack([shade[lab] * (1 + warm[lab]), shade[lab], shade[lab] * (1 - 1.6 * warm[lab])], 2)
    col = np.array(tone, np.float32) * (face ** 1.25)[..., None] * tint * red[..., None] + np.array(mortar, np.float32) * joint[..., None] * (1 - red[..., None]); return col, np.tile(n, (many, many, 1)), red, size * many


def noise(p, scale, seed):
    """Slow stains that run across the building, not the picture."""
    r = np.random.default_rng(seed); g = r.standard_normal((32, 32, 32)).astype(np.float32); return ndi.map_coordinates(g, (p / scale).reshape(-1, 3).T % 32, order=1, mode='grid-wrap').reshape(p.shape[:2])


def planes(pos, nor):
    """The wall's own right and up at every texel, and where that is in meters."""
    ax = np.abs(nor[..., 0]) > np.abs(nor[..., 2]); s = np.where(ax, np.sign(nor[..., 0]), np.sign(nor[..., 2])); right = np.zeros_like(nor); right[..., 2] = np.where(ax, -s, 0); right[..., 0] = np.where(ax, 0, s); up = np.zeros_like(nor); up[..., 1] = 1
    flat = np.abs(nor[..., 1]) > .75; right[flat] = (1, 0, 0); up[flat] = (0, 0, -1); return (pos * right).sum(2), (pos * up).sum(2), right, up


def look(sheet, x, y, meters):
    S = sheet.shape[0]; u = (x / meters * S) % S; v = (-y / meters * S) % S; return cv2.remap(np.pad(sheet, ((0, 1), (0, 1)) + ((0, 0),) * (sheet.ndim - 2), mode='wrap').astype(np.float32), u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR)


def fine(sheet, x, y, meters, step):
    """The sheet seen at the picture's own coarseness, so thin joints do not sparkle."""
    k = max(1, int(round(step / (meters / sheet.shape[0])))); return look(cv2.blur(sheet, (k, k), borderType=cv2.BORDER_WRAP) if False else ndi.uniform_filter(sheet, (k, k) + (1,) * (sheet.ndim - 2), mode='wrap'), x, y, meters)


def spread(a, ok):
    i = ndi.distance_transform_edt(~ok, return_distances=False, return_indices=True); return a[i[0], i[1]]


srgb = lambda v: np.where(v <= .0031308, v * 12.92, 1.055 * np.clip(v, 1e-6, 1) ** (1 / 2.4) - .055)


def barber(scans, repo, out):
    base = f'{repo}/Assets/Art/Textures/Buildings/store-barber__'; M = load(f'{repo}/Assets/Art/Models/Buildings/store-barber.glb')
    def save(name, col, nrm, smooth, metal, ok, nz):
        S = col.shape[0]; cv2.imwrite(f'{out}/store-barber__{name}_basecolor.jpg', (np.clip(srgb(spread(col, ok)), 0, 1)[..., ::-1] * 255 + .5).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90])
        q = spread(nrm, ok); cv2.imwrite(f'{out}/store-barber__{name}_normal.jpg', cv2.resize(((q * .5 + .5)[..., ::-1] * 255 + .5).clip(0, 255).astype(np.uint8), (nz, nz), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
        g = np.zeros((S, S, 4), np.uint8); g[..., 0] = g[..., 1] = g[..., 2] = np.clip(spread(metal, ok) * 255, 0, 255); g[..., 3] = np.clip(spread(np.round(smooth * 32) / 32, ok) * 255, 0, 255); cv2.imwrite(f'{out}/store-barber__{name}_metalsmooth.png', g, [cv2.IMWRITE_PNG_COMPRESSION, 9])
    # the walls: brick, and behind the window bars plain dark
    old = cv2.imread(base + 'walls_basecolor.jpg')[..., ::-1].astype(np.float32) / 255; S = old.shape[0]; nz = cv2.imread(base + 'walls_normal.jpg').shape[0]; pos, nor, tan, bit, ok = texels(*M['walls'], S); x, y, right, up = planes(pos, nor)
    col, n, red, size = brick_sheet(scans, (.47, .335, .185), (.40, .37, .32)); step = .0052; c = fine(col, x, y, size, step); r = fine(red, x, y, size, step); nn = fine(n, x, y, size, step)
    soft = cv2.GaussianBlur(old, (0, 0), 7); hole = np.clip(1.35 - (soft[..., 0] - soft[..., 2]) / .16, 0, 1); hole = np.clip((hole - .35) * 3, 0, 1)
    c *= np.clip(1 + .07 * noise(pos, .9, 1) + .05 * noise(pos, .28, 2), .6, 1.4)[..., None]; foot = np.clip(1 - pos[..., 1] / .55, 0, 1) ** 1.5; drip = np.clip((pos[..., 1] - 3.5) / .9, 0, 1) * np.clip(.5 + .8 * noise(pos * np.array([1, .12, 1], np.float32), .16, 3), 0, 1); c *= (1 - .38 * foot * np.clip(.8 + .3 * noise(pos, .2, 4), 0, 1.2) - .22 * drip)[..., None]
    c = c * (1 - hole[..., None]) + np.array((.012, .013, .015), np.float32) * hole[..., None]; k = 1.5; w = right * (nn[..., :1] * k) + up * (nn[..., 1:2] * k) + nor * nn[..., 2:3]; w = w * (1 - hole[..., None]) + nor * hole[..., None]; w /= np.linalg.norm(w, axis=2, keepdims=True) + 1e-9
    t = np.stack([(w * tan).sum(2), (w * bit).sum(2), np.clip((w * nor).sum(2), .05, 1)], 2); t /= np.linalg.norm(t, axis=2, keepdims=True); save('walls', c, t, (.10 + .14 * r) * (1 - hole) + .55 * hole, np.zeros_like(x), ok, nz)
    # everything else on it: painted steel, cast stone, the sign's board; the pole keeps its stripes
    old = cv2.imread(base + 'Material_0_basecolor.jpg')[..., ::-1].astype(np.float32) / 255; S = old.shape[0]; nz = cv2.imread(base + 'Material_0_normal.jpg').shape[0]; U = [np.concatenate([M['Material_0'][i], M['door'][i]]) for i in range(3)]; pos, nor, tan, bit, ok = texels(*U, S); x, y, right, up = planes(pos, nor)
    paint = cv2.cvtColor(cv2.resize(cv2.imread(f'{scans}/PaintedWood009C/PaintedWood009C_1K-JPG_Color.jpg'), (512, 512), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2GRAY).astype(np.float32); stone = cv2.cvtColor(cv2.resize(cv2.imread(f'{scans}/Concrete034/Concrete034_1K-JPG_Color.jpg'), (512, 512), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2GRAY).astype(np.float32); paint /= paint.mean(); stone /= stone.mean()
    lin = old ** 2.2; lum = lin @ np.array([.3, .5, .2], np.float32); hi, lo = old.max(2), old.min(2); sat = (hi - lo) / (hi + .02); yellow = (old[..., 0] > old[..., 2] * 1.22) & (old[..., 1] > old[..., 2] * 1.12) & (sat > .18); Z = pos[..., 2] > 1.9
    H, X = pos[..., 1], pos[..., 0]; pole = (np.abs(X + .33) < .105) & (pos[..., 2] > 2.245) & (H > 1.38) & (H < 2.27); glassy = pole & (H > 1.57) & (H < 2.09)      # its striped glass, and a steel cap at each end
    pale = (lum > .30) & (sat < .25) & Z & (H > 3.0); roof = nor[..., 1] > .8; entry = (X > -.36) & (X < 1.02) & Z; step_ = (H < .176) & entry; transom = entry & (X > -.066) & (X < .80) & (H > 2.365) & (H < 2.465)
    cast = (H > 4.12) | ((H > .72) & (H < 1.09) & (np.abs(X) > 2.515)) | ((H < .30) & ~entry) | ((H > .72) & (H < .878) & Z & ~entry)      # cornice, sills and the course at the foot
    a = fine(paint, x, y, 1.6, .02); b = fine(stone, x, y, 1.4, .02); shade = np.clip(lum / (cv2.GaussianBlur(lum, (0, 0), 5) + 1e-3), .72, 1.25)
    c = np.array((.050, .058, .064), np.float32) * (a ** .6 * shade ** .5)[..., None]; smooth = np.full(x.shape, .42, np.float32); glass = (cv2.GaussianBlur(lum, (0, 0), 1.5) < .05) & ~yellow & (np.abs(nor[..., 1]) < .5) & Z & (H > .5) & (H < 2.6) & (np.abs(X) < 2.2); c[glass] = lin[glass] * np.array((.9, 1, 1.06), np.float32); c[transom] = (.006, .008, .010); smooth[glass | transom] = .6
    for m, tone, s, tex in ((cast, (.40, .37, .31), .14, b), (pale, (.62, .60, .55), .30, a ** .5), (step_, (.26, .25, .235), .12, b), (roof & (H > 3.6) & (H < 4.12), (.10, .098, .095), .10, b)): m = m & ~pole; c[m] = (np.array(tone, np.float32) * (tex * shade)[..., None])[m]; smooth[m] = s
    turn = (np.arctan2(X + .33, pos[..., 2] - 2.335) / (2 * np.pi) + (H - 1.36) / .42) % 1; stripe = np.where((turn < .25)[..., None], np.array((.42, .018, .022), np.float32), np.where(((turn > .5) & (turn < .75))[..., None], np.array((.016, .05, .24), np.float32), np.array((.72, .71, .68), np.float32)))
    c[pole] = (.34, .35, .36); smooth[pole] = .7; c[glassy] = stripe[glassy]; smooth[glassy] = .8; c *= np.clip(1 + .05 * noise(pos, .5, 6), .7, 1.3)[..., None]; t = np.zeros_like(pos); t[..., 2] = 1; h = cv2.GaussianBlur(b, (0, 0), .8); t[..., 0] = np.gradient(h, axis=1) * -.6; t[..., 1] = np.gradient(h, axis=0) * .6; t /= np.linalg.norm(t, axis=2, keepdims=True)
    for name in ('Material_0', 'door'): save(name, c, t, smooth, np.zeros_like(x), ok, nz)


def scan(folder, name, kind='Color', px=512):
    a = cv2.resize(cv2.imread(f'{folder}/{name}/{name}_1K-JPG_{kind}.jpg'), (px, px), interpolation=cv2.INTER_AREA)[..., ::-1].astype(np.float32) / 255; return a * 2 - 1 if kind != 'Color' else a


def even(folder, name, px=512, k=1.):
    a = scan(folder, name, 'Color', px) ** 2.2 @ np.array([.3, .5, .2], np.float32); a = a / (ndi.gaussian_filter(a, px / 6, mode='wrap') + 1e-4); return np.clip(1 + (a - a.mean()) * k, .3, 1.9)


def tires(scans, repo, out, kind, size='P195/65R15  89H'):
    """Real rubber on a built car's tires: the ribs and the raised lettering of a sidewall, a worn tread, road dust."""
    base = f'{repo}/Assets/Art/Textures/Cars/V2/{kind}_wheel'; M = load(f'{repo}/Assets/Art/Models/Cars/V2/{kind}.glb')['wheel']; old = cv2.imread(base + '.jpg')[..., ::-1].astype(np.float32) / 255; S = old.shape[0]; pos, nor, tan, bit, ok = texels(*M, S); R = np.hypot(pos[..., 1], pos[..., 2]); top = R[ok].max(); a = np.arctan2(pos[..., 2], pos[..., 1]); f = R / top; x = pos[..., 0]
    lin = old ** 2.2; lum = lin.mean(2); rubber = ok & (f > .672) & (lum < .06); side = rubber & (np.abs(nor[..., 0]) > .5); grain = fine(even(scans, 'Rubber004', 512, 1.2), a * top, x + R, .5, .0025)
    c = np.array((.029, .029, .030), np.float32) * (grain * np.where(side, 1, np.clip(lum / (np.median(lum[rubber & ~side]) + 1e-4), .35, 1.5)))[..., None]; ring = np.zeros_like(f)
    for at, w, k in ((.705, .006, .7), (.735, .004, -.4), (.905, .005, .8), (.925, .004, .8), (.945, .004, .8)): ring += k * np.exp(-((f - at) / w) ** 2)
    W, H = 3000, 120; im = np.zeros((H, W), np.uint8)
    for text, u in (('EASTSIDE', 0), (size, .25), ('ROAD KING', .5), (size, .75)): (w, h), _ = cv2.getTextSize(text, cv2.FONT_HERSHEY_DUPLEX, 2.6 if u in (0, .5) else 1.7, 6); cv2.putText(im, text, (int((u + .125) * W - w / 2), 60 + h // 2), cv2.FONT_HERSHEY_DUPLEX, 2.6 if u in (0, .5) else 1.7, 255, 7 if u in (0, .5) else 4, cv2.LINE_AA)
    turn = (np.where(x > 0, a, -a) / (2 * np.pi)) % 1; word = cv2.remap(cv2.GaussianBlur(im, (0, 0), 2).astype(np.float32) / 255, (turn * (W - 1)).astype(np.float32), ((.880 - f) / (.880 - .755) * H).astype(np.float32), cv2.INTER_LINEAR, borderValue=0)
    raised = side * np.clip(ring + word, -1, 1.2); c *= (1 + 1.1 * raised)[..., None]; dust = np.where(side, .05 + .28 * np.clip((f - .80) / .2, 0, 1) - .10 * raised, .34) * np.clip(1 + .35 * noise(pos, .05, 3) + .25 * noise(pos, .11, 4), 0, 2); dust = np.clip(dust, 0, .6)[..., None]
    c = c * (1 - dust * .45) + np.array((.105, .088, .068), np.float32) * dust * .45; new = np.where(rubber[..., None], c, lin); every = spread(np.where(ok[..., None], new, 0), ok); keep = ok[..., None]; cv2.imwrite(f'{out}/{kind}_wheel.jpg', (srgb(np.where(keep, new, every))[..., ::-1].clip(0, 1) * 255 + .5).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90])


def cabin(scans, repo, out):
    """Knit cloth on the seats, carpet on the floor, grain on the hard parts. The kit is one for every car."""
    b = open(f'{repo}/Assets/Resources/cabin-kit.bytes', 'rb').read(); o = 4; K = {}
    for _ in range(struct.unpack('<i', b[:4])[0]): nm = b[o:o + 16].rstrip(b'\0').decode(); v, t = struct.unpack('<ii', b[o + 16:o + 24]); o += 24; V = np.frombuffer(b, '<f4', v * 8, o).reshape(-1, 8); o += v * 32; T = np.frombuffer(b, '<i4', t, o); o += t * 4; X = V[T].reshape(-1, 3, 8).astype(np.float64); K[nm] = (X[..., :3], X[..., 3:6], X[..., 6:8])
    pic = lambda n: cv2.imdecode(np.fromfile(f'{repo}/Assets/Resources/{n}.bytes', np.uint8), 1)[..., ::-1].astype(np.float32) / 255; col, nrm = pic('cabin-kit-color') ** 2.2, pic('cabin-kit-normal') * 2 - 1; S = col.shape[0]; add = np.zeros((S, S, 2), np.float32)
    knit, knit_n = even(scans, 'Fabric019', 512, 2.6), scan(scans, 'Fabric019', 'NormalGL'); pile = even(scans, 'Carpet011', 512, .75); hard, hard_n = even(scans, 'Plastic007', 512, .8), scan(scans, 'Rubber004', 'NormalGL')
    for name, tri in K.items():
        u = tri[2].copy(); u[..., 1] = 1 - u[..., 1]; pos, nor, tan, bit, ok = texels(tri[0], tri[1], u, S); up = nor[..., 1]; ax = np.argmax(np.abs(nor), 2); x = np.where(ax == 0, pos[..., 2], pos[..., 0]); y = np.where(ax == 1, pos[..., 2], pos[..., 1]); lum = col.mean(2); cloth = ok & (lum > .035) & (name in ('seat', 'bench', 'door')); floor = ok & (name == 'floor') & (up > .3); rest = ok & ~cloth & ~floor & (name != 'roof')
        k = fine(knit, x, y, .42, .0028); wear = 1 + .07 * noise(pos, .16, 8) + .05 * noise(pos, .05, 9); col[cloth] *= (k * wear)[cloth][:, None]; col[floor] *= (fine(pile, x, y, .55, .0028) * (1 + .12 * noise(pos, .22, 10)))[floor][:, None]; col[rest] *= fine(hard, x, y, .8, .0028)[rest][:, None]
        n = fine(knit_n, x, y, .42, .0028); add[cloth] = n[cloth][:, :2] * .8; n = fine(hard_n, x, y, .2, .0028); add[rest] = n[rest][:, :2] * .5
    q = nrm.shape[0]; add = cv2.resize(add, (q, q), interpolation=cv2.INTER_AREA); nrm[..., :2] += add; nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    for n, a in (('cabin-kit-color', srgb(col)), ('cabin-kit-normal', nrm * .5 + .5)): e = cv2.imencode('.jpg', (a[..., ::-1].clip(0, 1) * 255 + .5).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90])[1]; open(f'{out}/{n}.bytes', 'wb').write(e.tobytes())


def rgb(a): return a[..., 0], a[..., 1], a[..., 2]


# The stores whose walls were one flat painted color. Each says which texels are wall (r, g, b of the old picture, where
# the texel is, which way it faces), and what the wall is made of: a brick tone and its joints, or plaster.
STORES = {
    'store-bodega': dict(brick=((.29, .088, .062), (.25, .225, .20)), wall=lambda r, g, b, p, n: (r > g * 1.18) & (r > b * 1.10) & (r < .6) & (r > .27), patches=2048),
    'store-pawn': dict(brick=((.27, .105, .065), (.30, .275, .245)), cap=4.22, patches=2048,
        wall=lambda r, g, b, p, n: ((r > g * 1.18) & (r > b * 1.18) & (r < .62)) | ((p[..., 1] > 3.06) & (n[..., 2] > .7) & (r < b * 1.3) & (r < .62))),
    'store-laundromat': dict(brick=((.60, .535, .42), (.47, .415, .325)), vary=.28, wall=lambda r, g, b, p, n: (r > b * 1.17) & (r > .58)),
    'store-takeout': dict(brick=((.66, .645, .60), (.50, .485, .445)), dado=(1.38, (.25, .024, .024), (.13, .014, .014)), vary=.28, wall=lambda r, g, b, p, n: ((r > .62) & (g > .6)) | ((r > g * 2.2) & ((p[..., 1] < 1.45) | (np.abs(p[..., 2]) < 2.2)))),
    'store-check-cashing': dict(plaster=(.56, .315, .150), wall=lambda r, g, b, p, n: (r > .56) & (r > b * 1.35) & (r < g * 1.45) & (b > r * .445)),
}


def store(scans, repo, out, name):
    """A storefront's walls in one real material, at life size and by where each texel is, so the picture's patches meet."""
    cfg = STORES[name]; base = f'{repo}/Assets/Art/Textures/Buildings/{name}__'; M = load(f'{repo}/Assets/Art/Models/Buildings/{name}.glb'); front = max(m[0][..., 2].max() for m in M.values())
    paint, stone = (even(scans, n, 512, k) for n, k in (('PaintedWood009C', .9), ('Concrete034', 1.1)))
    if 'brick' in cfg: col, bump, red, size = brick_sheet(scans, *cfg['brick'], vary=cfg.get('vary', 1)); low = brick_sheet(scans, *cfg['dado'][1:], vary=cfg['vary'])[0] if 'dado' in cfg else None
    else: size = 2.4; f = even(scans, 'PaintedPlaster004', 1024, 1.1); col = np.array(cfg['plaster'], np.float32) * (f ** .8)[..., None]; bump = scan(scans, 'PaintedPlaster004', 'NormalGL', 1024); red = np.ones(f.shape, np.float32); low = None
    for mat in ('walls', 'Material_0'):
        old = cv2.imread(f'{base}{mat}_basecolor.jpg')[..., ::-1].astype(np.float32) / 255; S = old.shape[0]; nz = cv2.imread(f'{base}{mat}_normal.jpg').shape[0]
        if mat != 'walls' and 'patches' in cfg: nz = nz * cfg['patches'] // S; S = cfg['patches']; old = cv2.resize(old, (S, S), interpolation=cv2.INTER_NEAREST)      # most of its front is in the patches: room for the joints
        was = cv2.imread(f'{base}{mat}_metalsmooth.png', cv2.IMREAD_UNCHANGED); was = cv2.resize(was, (S, S)).astype(np.float32) / 255
        P, N, U = M[mat]; pos, nor, tan, bit, ok = texels(P, N, U, S); x, y, right, up = planes(pos, nor); e = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1).sum(); u = np.abs(np.cross(np.pad(U[:, 1] - U[:, 0], ((0, 0), (0, 1))), np.pad(U[:, 2] - U[:, 0], ((0, 0), (0, 1))))[:, 2]).sum(); step = float(np.sqrt(e / u) / S)
        soft = cv2.GaussianBlur(old, (0, 0), 2.5) if mat == 'walls' else old; side = np.abs(nor[..., 1]) < .6; wall = cfg['wall'](*rgb(soft), pos, nor) & side
        if mat == 'walls': lum = soft.mean(2); wall = side & ~((lum < .24) & (nor[..., 2] > .5) & (pos[..., 2] > front - 1.2)) & ~((soft[..., 2] < soft[..., 0] * .445) & (soft[..., 1] > .55)) if name != 'store-pawn' else side
        inside = ((nor[..., 2] > .5) | (np.sign(pos[..., 0]) * nor[..., 0] < -.5)) & (pos[..., 2] < front - .9) & (mat == 'walls'); wall &= ~inside      # seen through the window bars: dark
        if 'cap' in cfg: wall &= pos[..., 1] < cfg['cap']
        w = (cv2.GaussianBlur(wall.astype(np.float32), (0, 0), .7) if mat == 'walls' else wall.astype(np.float32))[..., None]
        c = fine(col, x, y, size, step)
        if low is not None: c = np.where((pos[..., 1] < cfg['dado'][0])[..., None], fine(low, x, y, size, step), c)
        H = pos[..., 1]; top = H.max(); foot = np.clip(1 - H / .6, 0, 1) ** 1.5; streak = np.clip(.5 + .8 * noise(pos * np.array([1, .12, 1], np.float32), .16, 3), 0, 1)
        c = c * np.clip(1 + .07 * noise(pos, .9, 1) + .05 * noise(pos, .28, 2), .6, 1.4)[..., None] * (1 - .34 * foot * np.clip(.8 + .3 * noise(pos, .2, 4), 0, 1.2) - .16 * streak * np.clip((H - 3.) / 1.2, 0, 1))[..., None]
        lin = old ** 2.2; grey = (old.max(2) - old.min(2)) < .14; grain = np.where(grey, fine(stone, x, y, 1.4, step), fine(paint, x, y, 1.6, step) ** .6); rest = lin * np.clip(grain, .6, 1.4)[..., None]
        rest[inside] = (.012, .013, .015)
        new = c * w + rest * (1 - w); k = 1.4; nn = fine(bump, x, y, size, step); d = right * (nn[..., :1] * k) + up * (nn[..., 1:2] * k) + nor * nn[..., 2:3]; d /= np.linalg.norm(d, axis=2, keepdims=True) + 1e-9
        t = np.stack([(d * tan).sum(2), (d * bit).sum(2), np.clip((d * nor).sum(2), .05, 1)], 2); flat = cv2.resize(cv2.imread(f'{base}{mat}_normal.jpg')[..., ::-1].astype(np.float32) / 127.5 - 1, (S, S)); t = t * w + flat * (1 - w); t /= np.linalg.norm(t, axis=2, keepdims=True) + 1e-9
        smooth = (.10 + .12 * fine(red, x, y, size, step)) * w[..., 0] + was[..., 3] * (1 - w[..., 0]); metal = was[..., 2] * (1 - w[..., 0]); keep(f'{out}/{name}__{mat}', new, t, smooth, metal, ok, nz)


def keep(path, col, nrm, smooth, metal, ok, nz):
    S = col.shape[0]; jpg = [cv2.IMWRITE_JPEG_QUALITY, 88]; cv2.imwrite(path + '_basecolor.jpg', (np.clip(srgb(spread(col, ok)), 0, 1)[..., ::-1] * 255 + .5).astype(np.uint8), jpg)
    cv2.imwrite(path + '_normal.jpg', cv2.resize(((spread(nrm, ok) * .5 + .5)[..., ::-1] * 255 + .5).clip(0, 255).astype(np.uint8), (nz, nz), interpolation=cv2.INTER_AREA), jpg)
    g = np.zeros((S, S, 4), np.uint8); g[..., 0] = g[..., 1] = g[..., 2] = np.clip(spread(metal, ok) * 255, 0, 255); g[..., 3] = np.clip(spread(np.round(smooth * 32) / 32, ok) * 255, 0, 255); cv2.imwrite(path + '_metalsmooth.png', g, [cv2.IMWRITE_PNG_COMPRESSION, 9])


if __name__ == '__main__':
    os.makedirs(sys.argv[3], exist_ok=True); barber(*sys.argv[1:4]); tires(*sys.argv[1:4], 'sedan-clean'); cabin(*sys.argv[1:4])
    for name in STORES: store(*sys.argv[1:4], name)
