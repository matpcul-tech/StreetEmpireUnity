#!/usr/bin/env python3
"""A flat outer panel is one color: a big face of it that finish_car.py had filled from the black trim beside it (the tow truck's side,
Matthew's screenshot of Dec 29) takes the color and the shine of the faces it lies in one plane with. Only where PANELS says: on the other
cars such faces are window bands and stripes, black on purpose (--look lists them all).
  python3 tools/cars/repaint_panels.py tow-truck [--look]      (from the project's root)"""
import sys, os, numpy as np, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from finish_car import load, M, T
look = '--look' in sys.argv
PANELS = {'tow-truck': ((1.15, 1.1, .3), (1.25, 1.55, 1.))}      # from, to: how far out, up and along
for kind in [k for k in sys.argv[1:] if k[0] != '-']:
    f, g = f'{T}{kind}_body.jpg', f'{T}{kind}_gloss.png'; im, gl = cv2.imread(f), cv2.imread(g, -1); H, W = im.shape[:2]; j, ps = load(f'{M}{kind}.glb'); hit = 0
    for q in ps:
        if 'paint' not in q['mat']: continue
        P, U = q['P'][q['I']], q['U'][q['I']]; n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); l = np.linalg.norm(n, axis=1) + 1e-12; ar = l / 2; n = n / l[:, None]; c = P.mean(1); d = (n * c).sum(1)
        def pix(k, size=(H, W)): m = np.zeros(size, np.uint8); cv2.fillConvexPoly(m, np.round(np.stack([U[k, :, 0] * size[1], U[k, :, 1] * size[0]], 1) - .5).astype(np.int32), 255); return m
        big = np.nonzero((ar > .004) & (np.abs(n[:, 0]) > .9))[0]; col = {k: np.median(im[pix(k) > 0], axis=0) for k in big}
        for k in big:
            if col[k].max() > 60 or ar[k] < .012: continue
            near = [o for o in big if o != k and (n[o] @ n[k]) > .985 and abs(c[o] @ n[k] - c[k] @ n[k]) < .03 and np.linalg.norm(c[o] - c[k]) < 1.1]; bright = [o for o in near if col[o].max() > 110]; a, b = sum(ar[o] for o in near) + ar[k], sum(ar[o] for o in bright)
            if b < .6 * a: continue
            lo, hi = PANELS.get(kind, ((9, 9, 9), (0, 0, 0))); at = (abs(c[k][0]), c[k][1], c[k][2])
            if not look and not all(x <= y <= z for x, y, z in zip(lo, at, hi)): continue
            to = np.median([col[o] for o in bright], axis=0); hit += 1; print(kind, q['mat'], c[k].round(2), 'area', ar[k].round(3), 'was', col[k], 'now', to)
            if look: continue
            m = cv2.dilate(pix(k), np.ones((3, 3), np.uint8)) > 0; dark = m & (im.max(2) < 90); im[dark] = to
            if gl is not None: s = gl.shape[:2]; m = cv2.dilate(pix(k, s), np.ones((3, 3), np.uint8)) > 0; gl[m] = np.median(np.concatenate([gl[pix(o, s) > 0] for o in bright[:6]]), axis=0)
    if hit and not look: cv2.imwrite(f, im, [cv2.IMWRITE_JPEG_QUALITY, 93]); gl is not None and cv2.imwrite(g, gl)
