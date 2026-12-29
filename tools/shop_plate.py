#!/usr/bin/env python3
"""Closes two pictures of one garage, taken from its two ends, into a whole room (Assets/Resources/plate-shop.bytes, a JPEG
atlas) for ChopRoomPlate.cs. A looks at the bench wall with the roll door on its left; B is turned round, with the same
door on its right. Each wall, the floor and the ceiling is unwrapped flat from the picture that sees it, and the two halves
melt together in the middle, so the camera can go anywhere. The painted lamps come out: the shop has real ones.
  python3 tools/shop_plate.py bench.jpg shelves.jpg Assets/Resources
In the shop's space the car points at +z and the door is behind it: the door wall is at -z, the bench wall (A) at -x, the
shelves (B) at +x and the plain wall at +z.
Atlas, 2048 square, from the top: bench wall | shelf wall (512 high), door wall | plain wall (512 high), floor | ceiling."""
import sys, os, numpy as np, cv2
FAR = 9.7      # metres from the eye to the wall it looks at, in the shop
LONG = 9.4     # bench wall to shelf wall
# the far wall's corners, then where the edges of the side walls run to: (x, y) in the picture
A = dict(bl=(398, 437), br=(962, 440), tl=(398, 95), tr=(960, 95), Lb=(0, 533), Rb=(1280, 541), Lt=(205, 0), Rt=(1110, 0), vx=660)
B = dict(bl=(332, 447), br=(965, 450), tl=(332, 92), tr=(965, 90), Lb=(0, 535), Rb=(1280, 538), Lt=(185, 0), Rt=(1095, 0), vx=645)

def patch(im, x0, x1, y0, y1, dx):
    """Lay the same rows from dx to the side over a hole, with the light that falls round the hole."""
    h, w = im.shape[:2]; out = im.astype(np.float32); m = np.zeros((h, w), np.uint8); m[y0:y1, x0:x1] = 255
    s = (w // 4, h // 4); low = cv2.inpaint(cv2.resize(im, s, interpolation=cv2.INTER_AREA), cv2.dilate(cv2.resize(m, s, interpolation=cv2.INTER_NEAREST), np.ones((3, 3))), 9, cv2.INPAINT_TELEA)
    low = cv2.GaussianBlur(cv2.resize(low, (w, h), interpolation=cv2.INTER_CUBIC).astype(np.float32), (0, 0), 10)
    src = np.roll(out, -dx, 1); fill = low * np.clip((src + 5) / (cv2.GaussianBlur(src, (0, 0), 10) + 5), 0.4, 1.8)
    a = cv2.GaussianBlur((cv2.erode(m, np.ones((9, 9))) / 255.).astype(np.float32), (0, 0), 4)[..., None]
    if y0 == 0: a[:12] = a[12:13]
    return np.clip(out * (1 - a) + fill * a, 0, 255).astype(np.uint8)

def edge(c, k, d):
    """The point on one of the four long edges, d metres out from the far wall."""
    p = np.array(c[{'Lb': 'bl', 'Rb': 'br', 'Lt': 'tl', 'Rt': 'tr'}[k]], float); q = np.array(c[k], float); w = 1 - np.asarray(d) / FAR
    x = c['vx'] + (p[0] - c['vx']) / w; return np.stack([x, p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])], -1)

def grab(im, p):
    pad = 400; big = cv2.copyMakeBorder(im, pad, pad, pad, pad, cv2.BORDER_REPLICATE)
    return cv2.remap(big, (p[..., 0] + pad).astype(np.float32), (p[..., 1] + pad).astype(np.float32), cv2.INTER_LANCZOS4).astype(np.float32)

def lerp(a, b, t): return a + (b - a) * t[..., None]

def one_door(wall):
    """The roll door is half in each picture and the slats do not meet: B's half, mirrored, makes the whole of it."""
    w = wall.shape[1]; mid, left = int(0.525 * w), int(0.292 * w); out = wall.copy()
    x = np.arange(left, mid); half = wall[:, mid:2 * mid - left][:, ::-1]
    t = np.clip((x - left) / 10., 0, 1)[None, :, None]; out[:, left:mid] = out[:, left:mid] * (1 - t) + half * t
    top = int(0.19 * wall.shape[0]); fade = np.clip((np.arange(wall.shape[0]) - top + 10) / 20., 0, 1)[:, None, None]
    return wall * (1 - fade) + out * fade

def concrete(floor, near):
    """Keep where the light falls; put the grain of the near concrete, which is sharp, over all of it. What stood on the floor goes."""
    n = floor.shape[0]; hole = np.zeros((n, n), np.uint8)
    hole[0:150, 0:560] = 255; hole[840:1000, 0:40] = 255; hole[790:960, 880:n] = 255; hole[140:240, 0:40] = 255
    s = 256; low = cv2.inpaint(cv2.resize(np.clip(floor, 0, 255).astype(np.uint8), (s, s), interpolation=cv2.INTER_AREA), cv2.resize(hole, (s, s), interpolation=cv2.INTER_NEAREST), 7, cv2.INPAINT_TELEA)
    low = cv2.GaussianBlur(cv2.resize(low, (n, n), interpolation=cv2.INTER_CUBIC).astype(np.float32), (0, 0), 14)
    g = near.mean(2); g = (g + 4) / (cv2.GaussianBlur(g, (0, 0), 30) + 4); h, w = g.shape
    ty = np.abs((np.arange(n) + h) % (2 * h) - h).clip(0, h - 1); tx = np.abs((np.arange(n) + w) % (2 * w) - w).clip(0, w - 1)
    return low * np.clip(g[ty][:, tx], 0.45, 1.7)[..., None]

def main(fa, fb, out):
    a, b = cv2.imread(fa), cv2.imread(fb); assert a.shape == b.shape == (720, 1280, 3), "the corners above are for 1280 x 720 pictures"
    a = patch(patch(a, 590, 716, 0, 98, 150), 610, 702, 84, 182, 100); b = patch(patch(b, 582, 704, 0, 98, 150), 596, 688, 82, 180, -110)
    def grid(w, h): xs, ys = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h); return xs, 1 - ys   # u to the right, v up
    def blend(x, half=0.7): t = np.clip((x * LONG - LONG / 2 + half) / (2 * half), 0, 1); return (t * t * (3 - 2 * t))[..., None]   # 0 at the bench end, 1 at the shelves
    u, v = grid(1024, 512)
    # an end wall as its own picture shows it, left to right
    def end(im, c): P = {k: np.array(c[k], float) for k in ('bl', 'br', 'tl', 'tr')}; return grab(im, lerp(lerp(P['bl'], P['br'], u), lerp(P['tl'], P['tr'], u), v))
    # a long wall: u runs from the bench end (0) to the shelf end (1)
    def side(im, c, s, d): return grab(im, lerp(edge(c, s + 'b', d), edge(c, s + 't', d), v))
    k = blend(u); da, db = np.minimum(u * LONG, 6.2), np.minimum((1 - u) * LONG, 6.2)
    door = side(a, A, 'L', da) * (1 - k) + side(b, B, 'R', db) * k; plain = side(a, A, 'R', da) * (1 - k) + side(b, B, 'L', db) * k
    U, V = grid(1024, 1024); K = blend(U); Da, Db = np.minimum(U * LONG, 6.6), np.minimum((1 - U) * LONG, 6.6)   # V runs from the door wall (0) to the plain wall (1)
    def flat(e): return grab(a, lerp(edge(A, 'L' + e, Da), edge(A, 'R' + e, Da), V)) * (1 - K) + grab(b, lerp(edge(B, 'R' + e, Db), edge(B, 'L' + e, Db), V)) * K
    nu, nv = np.meshgrid(np.linspace(4.0, 6.4, 262), np.linspace(0.12, 0.88, 780)); near = grab(a, lerp(edge(A, 'Lb', nu), edge(A, 'Rb', nu), nv))
    door, floor = one_door(door), concrete(flat('b'), near)
    atlas = np.vstack([np.hstack([end(a, A), end(b, B)]), np.hstack([door, plain]), np.hstack([floor, flat('t') * 0.8])])
    soft = cv2.GaussianBlur(atlas, (0, 0), 1.6); atlas = atlas + 0.5 * (atlas - soft) + np.random.default_rng(5).normal(0, 1.5, atlas.shape[:2])[..., None]
    cv2.imwrite(f"{out}/plate-shop.jpg", np.clip(atlas, 0, 255), [cv2.IMWRITE_JPEG_QUALITY, 88]); os.replace(f"{out}/plate-shop.jpg", f"{out}/plate-shop.bytes")

if __name__ == "__main__": main(*sys.argv[1:4])
