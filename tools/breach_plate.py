#!/usr/bin/env python3
"""The SWAT breach's pictures (JobStageBreach.cs): the hallway and the room as they are, and the end wall with its door seen
square on, as Assets/Resources/plate-breach-{hall,room,end}.bytes, and the side walls, plate-breach-side.bytes (JPEG).
  python3 tools/breach_plate.py hall.jpg room.jpg door.jpg Assets/Resources
The hallway picture shows the door small, so the end wall comes from door.jpg, close up. It is wider there than our hall, so its
middle is used, laid so that the door leaf falls on the game's opening and the green band meets the one on the side walls."""
import sys, os, numpy as np, cv2
WALL, TALL = 2.54, 2.85                                              # the end wall in metres, as in JobStageBreach.cs
XM, XP = [-1.27, -0.49, 0.49, 1.27], [306, 518, 755, 967]            # metres from the middle, and where that is in door.jpg
YM, YP = [0., 1.04, 2.12, 2.85], [664, 370, 80, -115]                # metres up; the picture stops short of the ceiling, so it folds back
HX, HY = (550, 752), (430, 202)                                      # the same wall in hall.jpg

LONG, FROM, EYE, LENS = 4.7, -3., -6.3, 850.                          # the side walls: how long, where they begin, and hall.jpg's eye and lens

def fold(y):
    """Above the door frame there are 44 clean rows of plaster: past the top they go back and forth."""
    t = np.mod(np.abs(y - 2), 84); return np.where(y < 2, 2 + np.where(t < 42, t, 84 - t), y)

def sides(door, hall, w=1280, h=776):
    """The left and the right wall of the hall, one over the other, from the plain plaster either side of the door, in the
    light the hallway picture has on them. Left to right is into the hall for both."""
    z = (np.arange(w) + .5) / w * LONG; v = (1 - (np.arange(h) + .5) / h) * TALL; y = fold(np.interp(v, YM, YP)); both = []
    # clean stretches of wall in door.jpg, laid end to end: right half, left half, then the same mirrored
    runs = np.concatenate([np.linspace(800, 1172, 372), np.linspace(108, 476, 368)]); runs = np.concatenate([runs, runs[::-1]])
    for s in (-1, 1):
        x = np.interp(np.mod(z * 272 + (0 if s < 0 else 500), len(runs)), np.arange(len(runs)), runs)
        # no blend across a jump from one stretch to the next
        X, Y = np.meshgrid(np.round(x), y); im = cv2.remap(door, X.astype(np.float32), Y.astype(np.float32), cv2.INTER_LINEAR).astype(np.float32)
        for j in np.where(np.abs(np.diff(x)) > 5)[0]:
            for i in range(24):   # melt the join
                a = .5 - i / 48.; im[:, j - i], im[:, min(w - 1, j + 1 + i)] = im[:, j - i] * (1 - a) + im[:, min(w - 1, j + 1 + i)] * a, im[:, min(w - 1, j + 1 + i)] * (1 - a) + im[:, j - i] * a
        d = np.clip(z + FROM - EYE, 4.7, 7.3); D, V = np.meshgrid(d, v)
        light = cv2.remap(hall, (651 + s * LENS * 1.27 / D).astype(np.float32), np.clip(338 - LENS * (V - 1.14) / D, 0, 719).astype(np.float32), cv2.INTER_LINEAR).astype(np.float32)
        lo = lambda i: cv2.GaussianBlur(i, (0, 0), 70) + 4
        both.append(im * np.clip(lo(light) / lo(im), 0.5, 1.8))
    out = np.vstack(both); return out + 0.4 * (out - cv2.GaussianBlur(out, (0, 0), 1.5))

def end(door, hall, w=1024, h=1149):
    u, v = ((np.arange(w) + .5) / w - .5) * WALL, (1 - (np.arange(h) + .5) / h) * TALL
    y = fold(np.interp(v, YM, YP)); X, Y = np.meshgrid(np.interp(u, XM, XP), y)
    out = cv2.remap(door, X.astype(np.float32), Y.astype(np.float32), cv2.INTER_LANCZOS4).astype(np.float32)
    # the light of the hallway picture, so the wall belongs to the walls beside it
    far = cv2.resize(hall[HY[1]:HY[0], HX[0]:HX[1]], (w, h), interpolation=cv2.INTER_CUBIC).astype(np.float32)
    lo = lambda i: cv2.GaussianBlur(i, (0, 0), 110) + 4
    out = out * np.clip(lo(far) / lo(out), 0.5, 1.8)
    soft = cv2.GaussianBlur(out, (0, 0), 1.5); return out + 0.4 * (out - soft)

def save(im, name, q=90):
    cv2.imwrite(name + ".jpg", np.clip(im, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, q]); os.replace(name + ".jpg", name + ".bytes")

if __name__ == "__main__":
    hall, room, door = [cv2.imread(f) for f in sys.argv[1:4]]; out = sys.argv[4]; assert hall.shape == room.shape == door.shape == (720, 1280, 3), "the numbers here and in JobStageBreach.cs are for 1280 x 720 pictures"
    save(hall, out + "/plate-breach-hall"); save(room, out + "/plate-breach-room"); save(end(door, hall), out + "/plate-breach-end"); save(sides(door, hall), out + "/plate-breach-side")
