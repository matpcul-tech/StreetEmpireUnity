#!/usr/bin/env python3
"""Turns a picture of an empty room into a stage plate (Assets/Resources/plate-*.bytes, a JPEG) for JobStage's rooms.
The painted lamp comes out (the set has a real one), the edges are carried on into the dark so the camera can drift, and
the shadows of the table and the two chairs go into the floor, where the camera model says they fall.
The camera model is in RoomPlate.cs (BackRoom) and has to match: the lens, the eye and the room in the set's space.
  python3 tools/room_plate.py room.jpg Assets/Resources"""
import sys, numpy as np, cv2
F, VX, VY = 772.0, 610.0, 320.0            # lens in picture pixels, and where the eye looks
EYE = np.array([-0.147, 1.10, -3.77])      # the eye in the set's space (the table is at 0, 0)
L, R, T, B = 240, 240, 60, 100             # how far the picture is carried on past each edge

def lamp_out(im):
    """The lamp and its cord: the wall beside them, laid over with soft edges."""
    out = im.astype(np.float32); h, w = im.shape[:2]
    x0, x1, y1 = 556, 728, 214
    src = out[0:y1, x1 + 6:x1 + 6 + (x1 - x0)][:, ::-1].copy()
    # keep the light the lamp throws on the wall: the low frequencies come from either side of the hole
    m = np.zeros((h, w), np.uint8); m[0:y1, x0:x1] = 255
    small = cv2.resize(im, (w // 4, h // 4), interpolation=cv2.INTER_AREA)
    low = cv2.resize(cv2.inpaint(small, cv2.resize(m, (w // 4, h // 4), interpolation=cv2.INTER_NEAREST), 9, cv2.INPAINT_TELEA), (w, h), interpolation=cv2.INTER_CUBIC).astype(np.float32)
    low = cv2.GaussianBlur(low, (0, 0), 14)[0:y1, x0:x1]
    fill = np.clip(low * (src + 6) / (cv2.GaussianBlur(src, (0, 0), 14) + 6), 0, 255)
    a = np.zeros((h, w), np.float32); a[0:y1 - 16, x0 + 16:x1 - 16] = 1; a = cv2.GaussianBlur(a, (0, 0), 7); a[:20] = a[20:21]
    a = a[0:y1, x0:x1, None]
    out[0:y1, x0:x1] = out[0:y1, x0:x1] * (1 - a) + fill * a
    return np.clip(out, 0, 255).astype(np.uint8)

def floor_shadow(h, w):
    """How much light the floor keeps, per pixel: under the table, the chairs and the people on them."""
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32); below = ys > VY + 20
    z = np.where(below, F * EYE[1] / np.maximum(ys - VY, 1), 0); X = EYE[0] + (xs - VX) * z / F; Z = EYE[2] + z
    def soft(cx, cz, hx, hz, edge):
        dx = np.maximum(np.abs(X - cx) - hx, 0); dz = np.maximum(np.abs(Z - cz) - hz, 0)
        t = np.clip(1 - np.sqrt(dx * dx + dz * dz) / edge, 0, 1); return t * t * (3 - 2 * t)
    k = 1 - 0.80 * soft(0, 0, 0.66, 0.32, 0.34)
    k *= 1 - 0.72 * soft(-0.1, -0.95, 0.16, 0.18, 0.34)
    k *= 1 - 0.72 * soft(0, 0.92, 0.16, 0.18, 0.34)
    return np.where(below, k, 1).astype(np.float32)

def main(src, out):
    im = cv2.imread(src); h, w = im.shape[:2]; assert (w, h) == (1280, 720), "the camera model is for a 1280 x 720 picture"
    im = lamp_out(im); im = np.clip(im * floor_shadow(h, w)[..., None], 0, 255).astype(np.uint8)
    big = cv2.copyMakeBorder(im, T, B, L, R, cv2.BORDER_REFLECT_101).astype(np.float32); H, W = big.shape[:2]
    xs = np.arange(W); ys = np.arange(H)
    fx = np.clip(np.maximum(L - xs, xs - (L + w - 1)) / L, 0, 1); fy = np.clip(np.maximum((T - ys) / T, (ys - (T + h - 1)) / B), 0, 1)
    fall = np.clip(1 - 1.0 * fx, 0, 1)[None, :] ** 1.6 * np.clip(1 - 0.75 * fy, 0, 1)[:, None]
    big = cv2.resize(big * fall[..., None], (2048, 1024), interpolation=cv2.INTER_LANCZOS4)
    # a breath of grain hides that it was enlarged
    big += np.random.default_rng(7).normal(0, 1.6, big.shape[:2])[..., None]
    cv2.imwrite(f"{out}/plate-backroom.jpg", np.clip(big, 0, 255), [cv2.IMWRITE_JPEG_QUALITY, 90])

def props(out):
    rng = np.random.default_rng(3)
    def noise(h, w, sy, sx): return cv2.GaussianBlur(rng.normal(0, 1, (h, w)).astype(np.float32), (0, 0), sigmaX=sx, sigmaY=sy)
    def unit(a): return (a - a.mean()) / a.std()
    # an old table top: long grain, plank joints, rings and scratches
    h, w = 512, 1024; v = 0.42 + 0.05 * unit(noise(h, w, 1.1, 60)) + 0.05 * unit(noise(h, w, 5, 90)) + 0.06 * unit(noise(h, w, 50, 60))
    for y in (128, 256, 384): v[y - 1:y + 2] *= 0.35
    for i, k in enumerate((1.0, 0.86, 1.08, 0.93)): v[i * 128:(i + 1) * 128] *= k
    mark = np.zeros((h, w), np.float32)
    for _ in range(9): cv2.ellipse(mark, (int(rng.integers(60, w - 60)), int(rng.integers(60, h - 60))), (27, 34), 0, int(rng.integers(0, 90)), int(rng.integers(200, 360)), 0.5, 3)
    for _ in range(70):
        p = rng.integers(0, (w, h)); q = p + rng.normal(0, 60, 2).astype(int); cv2.line(mark, tuple(int(a) for a in p), tuple(int(a) for a in q), float(rng.uniform(-0.5, 0.4)), 1, cv2.LINE_AA)
    v *= 1 - 0.45 * cv2.GaussianBlur(mark, (0, 0), 0.8); v = np.clip(v, 0.04, 1)
    cv2.imwrite(f"{out}/plate-wood.jpg", np.clip(np.stack([v * 0.30, v * 0.50, v * 0.80], -1) * 255, 0, 255), [cv2.IMWRITE_JPEG_QUALITY, 90])
    # play money: a frame, a plain medallion and a paper band. No words, no numbers, nobody's face
    h, w = 256, 512; n = np.full((h, w, 3), (168, 196, 182), np.float32); ink = (74, 104, 82)
    cv2.rectangle(n, (14, 14), (w - 15, h - 15), ink, 5); cv2.rectangle(n, (28, 28), (w - 29, h - 29), ink, 2)
    for r in range(20, 78, 6): cv2.ellipse(n, (w // 2, h // 2), (r, int(r * 1.15)), 0, 0, 360, ink, 2, cv2.LINE_AA)
    for cx in (84, w - 84):
        for a in range(0, 180, 12): cv2.ellipse(n, (cx, h // 2), (46, 16), a, 0, 360, ink, 1, cv2.LINE_AA)
    n[:, 205:307] = n[:, 205:307] * 0.12 + np.array((196, 222, 236)) * 0.88
    n *= (1 + 0.05 * unit(noise(h, w, 2, 2)))[..., None]
    cv2.imwrite(f"{out}/plate-cash.jpg", np.clip(n, 0, 255), [cv2.IMWRITE_JPEG_QUALITY, 90])

if __name__ == "__main__":
    import os
    main(sys.argv[1], sys.argv[2]); props(sys.argv[2])
    for n in ("backroom", "wood", "cash"): os.replace(f"{sys.argv[2]}/plate-{n}.jpg", f"{sys.argv[2]}/plate-{n}.bytes")
