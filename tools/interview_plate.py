#!/usr/bin/env python3
"""The interview room's pictures (JobStageInterview.cs): the wall with the board, the wall with the one-way mirror, both without
the lamp that hangs in them (the game hangs its own), and the floor under both as one sheet seen from above, as
Assets/Resources/plate-interview-{board,mirror,floor}.bytes (JPEG).
  python3 tools/interview_plate.py board.jpg mirror.jpg Assets/Resources"""
import sys, os, numpy as np, cv2
F, D, H, MID = 800., 4.85, 1.067, (640., 357.)      # both pictures: the lens, how far the wall is, how high the camera, its middle
X, Z = (-2.3, 2.3), (-2.3, 2.1)                     # the room, as in JobStageInterview.cs

def lampless(im):
    """The lamp in front of the wall goes: the light runs smoothly across from what is round it, with the grain of the wall beside it."""
    f = im.astype(np.float32); hole = np.zeros(im.shape[:2], np.uint8)
    cv2.rectangle(hole, (631, 0), (649, 84), 1, -1); cv2.fillPoly(hole, [np.int32([(620, 74), (660, 74), (668, 98), (690, 112), (704, 138), (706, 152), (690, 164), (640, 168), (590, 164), (574, 152), (576, 138), (590, 112), (612, 98)])], 1)
    g = cv2.inpaint(im, hole, 5, cv2.INPAINT_TELEA).astype(np.float32); m = hole[..., None] > 0
    w = cv2.GaussianBlur(1. - hole, (0, 0), 3)[..., None]; low = np.where(m, g, cv2.GaussianBlur(f * (1 - hole[..., None]), (0, 0), 3) / np.maximum(w, 1e-3))
    for _ in range(4000): low = np.where(m, cv2.blur(low, (3, 3)), low)
    y, x = np.mgrid[0:im.shape[0], 0:im.shape[1]]; side = np.where(x < 640, x - 140, x + 140); grain = f - cv2.GaussianBlur(f, (0, 0), 3)
    return np.where(m, low + grain[y, np.clip(side, 0, 1279)], f)

def save(im, name): cv2.imwrite(name + ".jpg", np.clip(im, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90]); os.replace(name + ".jpg", name + ".bytes")

if __name__ == "__main__":
    board, mirror = [cv2.imread(f) for f in sys.argv[1:3]]; out = sys.argv[3] + "/plate-interview-"; assert board.shape == mirror.shape == (720, 1280, 3), "the numbers here are for 1280 x 720 pictures"
    save(lampless(board), out + "board"); save(lampless(mirror), out + "mirror")
    n = 1024; x, z = np.meshgrid(np.linspace(*X, n), np.linspace(Z[1], Z[0], n)); tot = np.zeros((n, n, 3), np.float32); ws = np.zeros((n, n, 1), np.float32)
    # each picture looks at its own wall: how far a spot on the floor is from it, and how far to the side
    for im, d, s in ((board, z - (Z[1] - D), x), (mirror, (X[0] + D) - x, z - (Z[0] + Z[1]) / 2)):
        d = np.maximum(d, 0.2); u, v = MID[0] + F * s / d, MID[1] + F * H / d
        w = np.clip(np.minimum.reduce([u, 1279 - u, 719 - v]) / 90, 0.0005, 1)[..., None].astype(np.float32)
        tot += cv2.remap(im, np.clip(u, 0, 1279).astype(np.float32), np.clip(v, 0, 719).astype(np.float32), cv2.INTER_CUBIC) * w; ws += w
    # the corner neither picture shows: the light runs on from what is beside it, with the grain of the opposite corner
    fl = tot / ws; edge = 26; seen = np.clip((ws[..., 0] - 0.05) / 0.3, 0, 1); k = (seen > 0.5).astype(np.float32); k = cv2.erode(k, np.ones((9, 9))); k[:, -edge:] = 0; k[:, :edge] = 0; k[:edge] = 0; k[-edge:] = 0
    blur = lambda q, d: cv2.GaussianBlur(q, (0, 0), d); low = blur(fl * k[..., None], 9) / np.maximum(blur(k, 9), 1e-3)[..., None]
    s = 8; kk, ll = cv2.resize(k, (n // s, n // s), interpolation=cv2.INTER_NEAREST)[..., None], cv2.resize(low, (n // s, n // s)); mean = (ll * kk).sum((0, 1)) / kk.sum(); q = ll * kk + mean * (1 - kk)
    for _ in range(6000): q = np.where(kk > 0, ll, cv2.blur(q, (3, 3)))
    grain = fl - blur(fl, 9); fill = cv2.resize(q, (n, n), interpolation=cv2.INTER_CUBIC) + grain[::-1, ::-1] * k[::-1, ::-1, None]; t = blur(k, 5)[..., None]; save(fl * t + fill * (1 - t), out + "floor")
