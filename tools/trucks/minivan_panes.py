# Side glass for the minivan, as a spec for tools/pane.mjs. The body's front door window is painted grey on its skin,
# and the rear side window is painted with a torn hole through it. Both get a pane on a smooth curve fitted to the skin
# round the window, never below the skin itself, 7 mm proud, with normals from the curve so it shades as one sheet
# (the point-by-point pane of build 622753b shaded facet by facet, read black beside a grey front window and left a
# wavy top edge, phone build 8d23def). Every pane takes the windshield's own tint (one uv), so all the glass matches.
# Run it on the near and the far model each: their skins differ.
# usage: python3 minivan_panes.py dump.json out.json     (dump.json from the dump tool: positions per part)
import json, sys
import numpy as np
d = json.load(open(sys.argv[1]))
T = []
for p in d:
    if p['mesh'] != 'body': continue
    P = np.array(p['pos']); I = np.array(p['idx']).reshape(-1, 3)
    tri = P[I]; T.append(tri[(tri[:, :, 0] > 0.35).all(1)])
T = np.concatenate(T)

def skin(y, z):
    """The outermost x of the skin at (y, z), or None over a hole."""
    a, b, c = T[:, 0], T[:, 1], T[:, 2]
    d0 = (b[:, 1] - a[:, 1]) * (c[:, 2] - a[:, 2]) - (b[:, 2] - a[:, 2]) * (c[:, 1] - a[:, 1])
    ok = np.abs(d0) > 1e-9
    w1 = ((y - a[:, 1]) * (c[:, 2] - a[:, 2]) - (z - a[:, 2]) * (c[:, 1] - a[:, 1])) / np.where(ok, d0, 1)
    w2 = ((b[:, 1] - a[:, 1]) * (z - a[:, 2]) - (b[:, 2] - a[:, 2]) * (y - a[:, 1])) / np.where(ok, d0, 1)
    hit = ok & (w1 >= -1e-6) & (w2 >= -1e-6) & (w1 + w2 <= 1 + 1e-6)
    if not hit.any(): return None
    return float((a[:, 0] + w1 * (b[:, 0] - a[:, 0]) + w2 * (c[:, 0] - a[:, 0]))[hit].max())

def window(edges, y0, y1, rows, cols, lift=0.007):
    """A pane between y0 and y1; edges(y) gives the rear and front z of the row at height y."""
    ys = np.linspace(y0, y1, rows + 1)
    zr, zf = zip(*[edges(float(y)) for y in ys])
    V = np.array([v for t in T for v in t if y0 - 0.12 < v[1] < y1 + 0.12 and min(zr) - 0.12 < v[2] < max(zf) + 0.12])
    F = lambda y, z: np.c_[np.ones_like(y), y, y * y, z, z * z, y * z]
    coef = np.linalg.lstsq(F(V[:, 1], V[:, 2]), V[:, 0], rcond=None)[0]
    fit = lambda y, z: float((F(np.array([y]), np.array([z])) @ coef)[0])
    grid, norm = {}, {}
    for j, y in enumerate(ys):
        for i in range(cols + 1):
            z = zr[j] + (zf[j] - zr[j]) * i / cols
            x = fit(float(y), z)
            s = skin(float(y), z)
            if s is not None and x - 0.05 < s: x = max(x, s)
            grid[i, j] = [round(x + lift, 4), round(float(y), 4), round(float(z), 4)]
            # the curve's own normal: x out, tipped by its slope in y and z
            dy = coef[1] + 2 * coef[2] * y + coef[5] * z; dz = coef[3] + 2 * coef[4] * z + coef[5] * y
            n = np.array([1.0, -dy, -dz]); n /= np.linalg.norm(n)
            norm[i, j] = [round(float(c), 4) for c in n]
    quads, normals = [], []
    for i in range(cols):
        for j in range(rows):
            k = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            quads.append([grid[c] for c in k]); normals.append([norm[c] for c in k])
    return quads, normals

panes, normals = [], []
def add(q):
    panes.extend(q[0]); normals.extend(q[1])

# rear side window: tail post to the middle post, the top rear corner cut on the slope of the tail
def rear(y):
    cut = max(0.0, (y - 1.50) / 0.17) * 0.16
    return -1.90 + cut, -0.07
add(window(rear, 1.15, 1.665, 6, 16))
# the torn hole runs on under the middle post and just below the pane: a strip over each, on its own fit
add(window(lambda y: (-0.09, 0.06), 1.13, 1.66, 6, 1))
add(window(lambda y: (-1.86, -0.05), 1.12, 1.165, 1, 12))
# front door window: over the painted grey, the front edge leaning back up the windshield post
def door(y):
    t = (y - 1.16) / 0.46
    return 0.21, 1.06 + (0.44 - 1.06) * t
add(window(door, 1.16, 1.62, 6, 8))

# tailgate glass: the model's own was a patchwork of overlapping pieces that showed as darker facets. Dropped (see
# minivan-drop.json) and laid again as one pane each side of the middle bar, on the lean of the old glass.
G = np.array([v for p in d if p['mat'] == 'glass' for v in p['pos'] if v[2] < -1.95 and 1.02 < v[1] < 1.73])
Fg = np.c_[np.ones(len(G)), G[:, 0] ** 2, G[:, 1], G[:, 1] ** 2]; cg = np.linalg.lstsq(Fg, G[:, 2], rcond=None)[0]
back = float(np.percentile(G[:, 2] - Fg @ cg, 4)) - 0.006
Z = lambda x, y: float(cg[0] + cg[1] * x * x + cg[2] * y + cg[3] * y * y) + back
ys = np.linspace(1.07, 1.69, 5); cols = 4
def R(i, j):
    y = float(ys[j]); x0, x1 = 0.035, 0.635 - 0.105 * (y - 1.07) / 0.62; x = x0 + (x1 - x0) * i / cols
    if i == cols and j in (0, 4): x -= 0.07
    return [round(x, 4), round(y, 4), round(Z(x, y), 4)]
def RN(x, y):
    # the tailgate faces back (-z), tipped by the lean
    n = np.array([-2 * cg[1] * x, -(cg[2] + 2 * cg[3] * y), 1.0]); n = -n / np.linalg.norm(n)
    return [round(float(c), 4) for c in n]
for i in range(cols):
    for j in range(4):
        q = [R(i, j), R(i + 1, j), R(i + 1, j + 1), R(i, j + 1)]
        panes.append(q); normals.append([RN(c[0], c[1]) for c in q])

# the tint: the windshield's own place on the glass map, so every pane reads like it
W = [(u, v) for p in d if p['mat'] == 'glass' and 'uv' in p for (x, y, z), (u, v) in zip(p['pos'], p['uv']) if z > 0.9 and abs(x) < 0.3]
uv = [round(float(np.mean([w[0] for w in W])), 4), round(float(np.mean([w[1] for w in W])), 4)] if W else None
json.dump({'mirror': True, 'uv': uv, 'panes': panes, 'normals': normals}, open(sys.argv[2], 'w'))
print(len(panes), 'quads a side, uv', uv)
