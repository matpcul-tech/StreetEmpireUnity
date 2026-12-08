# Side glass for the minivan, as a spec for tools/pane.mjs. The body's side windows are painted on its skin with a
# torn hole through the rear one. The pane is a grid dropped onto the skin point by point (5 mm proud), carried across
# the hole from the skin either side, with its corners cut. Run it on the near and the far model each: their skins differ.
# usage: python3 minivan_panes.py dump.json out.json     (dump.json from the dump tool: positions per part)
import json, sys
import numpy as np
d = json.load(open(sys.argv[1]))
# the body's skin on the +x side, as triangles: a pane point is dropped onto it along x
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
def pane(z0, z1, y0, y1, cols, rows, chamfer, lift=0.005):
    ys = np.linspace(y0, y1, rows + 1); zs = np.linspace(z0, z1, cols + 1)
    X = np.array([[skin(float(y), float(z)) or np.nan for y in ys] for z in zs])
    # what the skin should be doing there: a smooth curve through the skin's own points round the window. A hit well
    # inside it is something within the car seen through the hole; those points and the misses ride the curve, moved
    # by however far the true skin sits off it.
    V = np.array([v for t in T for v in t if y0 - 0.12 < v[1] < y1 + 0.12 and z0 - 0.12 < v[2] < z1 + 0.12])
    F = lambda y, z: np.c_[np.ones_like(y), y, y * y, z, z * z, y * z]
    coef = np.linalg.lstsq(F(V[:, 1], V[:, 2]), V[:, 0], rcond=None)[0]
    YY, ZZ = np.meshgrid(ys, zs); fit = (F(YY.ravel(), ZZ.ravel()) @ coef).reshape(X.shape)
    X[X < fit - 0.05] = np.nan
    bias = float(np.nanmedian(X - fit)) if np.isfinite(X).any() else 0.0
    X = np.where(np.isnan(X), fit + bias, X) + lift
    def P(i, j):
        z = float(zs[i])
        if i in (0, cols) and j in (0, rows): z += chamfer if i == 0 else -chamfer
        return [round(float(X[i, j]), 4), round(float(ys[j]), 4), round(z, 4)]
    return [[P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)] for i in range(cols) for j in range(rows)]
panes = []
# rear side window: one pane from the tail post to the middle post, lying on the skin point for point
panes += pane(-2.0, 0.04, 1.13, 1.67, 14, 6, 0.08)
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
panes += [[R(i, j), R(i + 1, j), R(i + 1, j + 1), R(i, j + 1)] for i in range(cols) for j in range(4)]
json.dump({'mirror': True, 'panes': panes}, open(sys.argv[2], 'w'))
print(len(panes), 'quads a side')
