#!/usr/bin/env python3
"""Two pictures of one street, one looking straight across it and one looking down it, made into the wide view round the
broken down car (JobStageStreet.cs): one picture of every direction from the spot the camera works from (Assets/Resources/
plate-street-night.bytes and plate-street-day.bytes, JPEG).
  python3 tools/street_plate.py across.jpg down.jpg Assets/Resources/plate-street-night
In the set's space the car points at +z in its lane; "across" looks at +x, "down" looks at -z. What the pictures show is put
back where it stood: the road (y = 0), the fronts across the road (x = WALL) and the fronts on this side (x = NEAR)."""
import sys, os, numpy as np, cv2
C = np.array([-2.2, 1.5, 3.5])                    # the spot the wide view is seen from; JobStageStreet.cs has the same numbers
AZ, EL = (-45., 125.), (-65., 35.); W, H = 3072, 1792   # degrees: 0 is +x, 90 is -z; up is up
F = 900.; CURB, MID, WALL, NEAR = 7.5, 2., 11.69, -7.69
EA = np.array([-7.17, 2.2, -2.2]); YA = 385.      # where "across" was taken from, and its horizon
EB = np.array([2., 1.1, -0.7]); YB = 362.         # the same for "down"
SEAM = -14.2                                      # along the far fronts, where the one hands over to the other

def cast(o, d):
    """How far along each ray the street is."""
    with np.errstate(divide='ignore', invalid='ignore'):
        t = np.full(d.shape[:-1], 400.)
        for axis, at in ((1, 0.), (0, WALL), (0, NEAR), (2, -400.)):
            s = (at - o[axis]) / d[..., axis]; t = np.where((s > 1e-3) & (s < t), s, t)
    return t

def across(p): d = np.maximum(p[..., 0] - EA[0], 0.5); return 640 - F * (p[..., 2] - EA[2]) / d, YA - F * (p[..., 1] - EA[1]) / d
def down(p): d = np.maximum(EB[2] - p[..., 2], 0.5); return 640 - F * (p[..., 0] - EB[0]) / d, YB - F * (p[..., 1] - EB[1]) / d

def grab(im, x, y):
    h, w = im.shape[:2]; return cv2.remap(im, np.clip(x, 0, w - 1.001).astype(np.float32), np.clip(y, 0, h - 1.001).astype(np.float32), cv2.INTER_CUBIC)
def ramp(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def grain(a):
    """The asphalt closest to the lens, flattened to its grain only: a tile of 1.25 m by 2 m (the lens draws it long, so it goes in short), mirrored so it joins."""
    g = a[560:720, 320:960].mean(2); g = (g + 6) / (cv2.GaussianBlur(g, (0, 0), 9) + 6)
    g = np.clip(g, 0.62, 1.8); g = g / g.mean(); return np.block([[g, g[:, ::-1]], [g[::-1], g[::-1, ::-1]]]).astype(np.float32)

def view(fa, fb):
    a, b = [cv2.imread(f).astype(np.float32) for f in (fa, fb)]; assert a.shape == b.shape == (720, 1280, 3), "the numbers above are for 1280 x 720 pictures"
    az, el = np.meshgrid(np.radians(np.linspace(*AZ, W)), np.radians(np.linspace(EL[1], EL[0], H)))
    d = np.stack([np.cos(el) * np.cos(az), np.sin(el), -np.cos(el) * np.sin(az)], -1); p = C + d * cast(C, d)[..., None]
    x, y, z = p[..., 0], p[..., 1], p[..., 2]; ground = y < 1e-3
    # this side's walk and fronts, past the edge of "down": what the picture does show of them, in the mirror along the road
    q = p.copy(); edge = EB[2] - np.abs(x - EB[0]) / 0.69; q[..., 2] = np.where((x < 2 * MID - CURB) & (z > edge), 2 * edge - z, z)
    xa, ya = across(p); xb, yb = down(q); pa, pb = grab(a, xa, ya), grab(b, xb, yb)
    # past the edge of a picture only its soft light goes on, not streaks of its last pixels
    sa, sb = cv2.GaussianBlur(a, (0, 0), 28), cv2.GaussianBlur(b, (0, 0), 28)
    out = lambda u, v: np.clip(np.maximum.reduce([-u, u - 1279, -v, v - 719]) / 8. + 1, 0, 1)[..., None]
    g = grain(a); gh, gw = g.shape; tile = lambda q, m, n: np.mod(q, m) / m * (n - 1)
    gg = cv2.remap(g, tile(z, 4., gw).astype(np.float32), tile(x, 2.5, gh).astype(np.float32), cv2.INTER_LINEAR)
    road = ground & (x < CURB - .1) & (x > 2 * MID - CURB + .1); gg = np.where(road, gg, 1.)[..., None]
    # close by, where a pixel of the pictures is stretched long, their light stays and the grain is laid over it
    la, lb = cv2.GaussianBlur(a, (0, 0), 4), cv2.GaussianBlur(b, (0, 0), 4)
    na, nb = (road * ramp(-x, -4.5, -1.5))[..., None], (road * ramp(z, -11, -6))[..., None]
    pa = pa + (grab(la, xa, ya) * gg - pa) * na; pb = pb + (grab(lb, xb, yb) * gg - pb) * nb
    pa = pa + (grab(sa, xa, ya) * gg - pa) * out(xa, ya); ob = np.maximum(out(xb, yb), (ramp(z, -4.2, -3.4) * (x > 2 * MID - CURB))[..., None]); pb = pb + (grab(sb, xb, yb) * gg - pb) * ob
    # who shows what: along the fronts it changes at the seam, on the road along a line from the seam to the camera
    line = SEAM + (WALL - np.clip(x, -2, WALL)) * 0.75; wide = 0.25 + (WALL - np.clip(x, -2, WALL)) * 0.16
    wg = np.maximum(ramp(-(z - line), -wide, wide), ramp(-x, CURB - 2 * MID - .02, CURB - 2 * MID + .06)); ws = ramp(-z, -SEAM - 0.12, -SEAM + 0.12); wt = ramp(-z, -SEAM - 1.6, -SEAM + 1.6)
    high = ramp(y, 3.9, 4.6); w = np.where(ground, wg, ws * (1 - high) + wt * high); w = np.where(x < WALL - 0.05, np.where(ground, w, 1.), w)
    # the two skies are not quite one colour: each leans to the other toward the seam
    far = x > WALL - .1; hs = np.arange(4.5, 14., 0.5)
    def sky(im, m): return np.array([np.median(im[m & far & (np.abs(y - h) < 0.35)], 0) for h in hs])
    lean = sky(pb, (z < SEAM - 0.4) & (z > SEAM - 2.5)) - sky(pa, (z > SEAM - 0.4) & (z < SEAM + 1.2))
    lean = np.stack([np.interp(y, hs, cv2.GaussianBlur(lean[:, i:i + 1].astype(np.float32), (1, 5), 0)[:, 0]) for i in range(3)], -1)
    lift = (ramp(y, 3.5, 6) * (~ground))[..., None]
    pa = pa + lean * 0.5 * lift * ramp(-z, 0, -SEAM)[..., None]; pb = pb - lean * 0.5 * lift * (1 - ramp(-z, -SEAM, 60))[..., None]
    im = pa * (1 - w[..., None]) + pb * w[..., None]
    soft = cv2.GaussianBlur(im, (0, 0), 1.4); im = im + 0.35 * (im - soft)
    return np.clip(im + np.random.default_rng(5).normal(0, 1.2, im.shape[:2])[..., None], 0, 255)

def look(pano, eye, at, fov, size=(1170, 540)):
    """What the game's camera sees of it, to check it here."""
    w, h = size; f = h / 2 / np.tan(np.radians(fov / 2)); e, a = np.array(eye, float), np.array(at, float); fw = a - e; fw /= np.linalg.norm(fw); r = np.cross([0, 1, 0], fw); r /= np.linalg.norm(r); u = np.cross(fw, r)
    X, Y = np.meshgrid(np.arange(w) - w / 2 + .5, h / 2 - np.arange(h) - .5); d = fw * f + X[..., None] * r + Y[..., None] * u; d /= np.linalg.norm(d, axis=-1, keepdims=True)
    q = e + d * cast(e, d)[..., None] - C; q /= np.linalg.norm(q, axis=-1, keepdims=True)
    az, el = np.degrees(np.arctan2(-q[..., 2], q[..., 0])), np.degrees(np.arcsin(q[..., 1]))
    return cv2.remap(pano.astype(np.uint8), ((az - AZ[0]) / (AZ[1] - AZ[0]) * (W - 1)).astype(np.float32), ((EL[1] - el) / (EL[1] - EL[0]) * (H - 1)).astype(np.float32), cv2.INTER_LINEAR)

if __name__ == "__main__":
    im = view(sys.argv[1], sys.argv[2]); out = sys.argv[3]
    cv2.imwrite(out + ".jpg", im, [cv2.IMWRITE_JPEG_QUALITY, 88]); os.replace(out + ".jpg", out + ".bytes")
    if len(sys.argv) > 4:
        cv2.imwrite(sys.argv[4], np.vstack([look(im, (-2.5, 1.55, 4.5), (0, .95, 1.8), 50), look(im, (-1.55, 1.72, 3.15), (.12, .95, 2.0), 54), look(im, (-3.6, 1.45, 3.9), (-.35, .75, 1.1), 50)]))
