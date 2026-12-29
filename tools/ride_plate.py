#!/usr/bin/env python3
"""The bus's and the cab's pictures (JobStageRide.cs) cut into layers, so people can stand and sit between them: what is behind
everyone with the green outside its windows taken out, and what is in front of someone. PNG with alpha, as
Assets/Resources/plate-{bus,cab}-{back,mid,near}.bytes.
  python3 tools/ride_plate.py bus.jpg cab.jpg Assets/Resources"""
import sys, os, numpy as np, cv2

def ungreen(im):
    """The green's share of each pixel gone, and its shine off the trim."""
    f = im.astype(np.float32); b, g, r = [f[..., i] for i in range(3)]; hi = np.maximum(r, b); over = g - hi
    a = 1 - np.clip((over - 14) / 34, 0, 1); a = cv2.GaussianBlur(cv2.erode(a, np.ones((3, 3))), (0, 0), 0.8)
    f[..., 1] = np.minimum(g, hi * 1.03 + 1); return f, a

def cut(im, inside, outside, sure=(), grow=0):
    """What stands inside the outline, found by its edges (grabCut); sure are strokes that surely belong to it."""
    m = np.full(im.shape[:2], cv2.GC_BGD, np.uint8)
    for p in inside: cv2.fillPoly(m, [np.int32(p)], cv2.GC_PR_FGD)
    for p in outside: cv2.fillPoly(m, [np.int32(p)], cv2.GC_BGD)
    for p in sure: cv2.fillPoly(m, [np.int32(p)], cv2.GC_FGD)
    cv2.grabCut(im, m, None, np.zeros((1, 65)), np.zeros((1, 65)), 4, cv2.GC_INIT_WITH_MASK)
    k = ((m == 1) | (m == 3)).astype(np.uint8); k = cv2.morphologyEx(k, cv2.MORPH_CLOSE, np.ones((7, 7))); k = cv2.morphologyEx(k, cv2.MORPH_OPEN, np.ones((3, 3))); return cv2.GaussianBlur(k.astype(np.float32), (0, 0), 0.9)

def poly(shape, *ps):
    k = np.zeros(shape[:2], np.uint8)
    for p in ps: cv2.fillPoly(k, [np.int32(p)], 1, cv2.LINE_AA)
    return cv2.GaussianBlur(k.astype(np.float32), (0, 0), 0.9)

def yellow(im):
    f = im.astype(np.float32); return ((f[..., 2] - f[..., 0] > 60) & (f[..., 1] - f[..., 0] > 35) & (f[..., 2] > f[..., 1])).astype(np.uint8)

def past(rgb, a):
    """The picture only where the cut is and a little round it: that packs small, and no edge goes dark."""
    return rgb * cv2.dilate((a > 0.004).astype(np.uint8), np.ones((25, 25)))[..., None]

def save(rgb, a, name):
    ok, b = cv2.imencode('.png', np.dstack([np.clip(rgb, 0, 255), np.clip(a, 0, 1) * 255]).astype(np.uint8), [cv2.IMWRITE_PNG_COMPRESSION, 9]); open(name + '.bytes', 'wb').write(b.tobytes())

def bus(im):
    f, a = ungreen(im); Y = yellow(im); box = lambda x0, y0, x1, y1: poly(im.shape, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)])
    # the first row of seats on both sides, their bars, the poles that stand at them, and the driver's tall pole
    left = cut(im, [[(312, 296), (558, 296), (560, 580), (500, 582), (312, 495)]], [], [[(365, 335), (445, 335), (440, 480), (350, 480)], [(465, 335), (548, 335), (548, 480), (440, 480)]])
    right = cut(im, [[(734, 296), (912, 296), (912, 500), (780, 580), (734, 500)]], [], [[(748, 335), (832, 335), (850, 480), (745, 480)], [(850, 335), (905, 335), (905, 470), (870, 470)]])
    Yb = cv2.GaussianBlur(cv2.dilate(Y, np.ones((3, 3))).astype(np.float32), (0, 0), 0.8)
    mid = np.maximum.reduce([left, right, Yb * box(505, 60, 556, 330), Yb * box(738, 60, 786, 330), Yb * box(364, 298, 556, 330), Yb * box(736, 298, 868, 330), Yb * box(864, 0, 936, 566)])
    # nearest: the fare box and its pole by the door, and the wheel, the dash and the rail in front of the driver
    fare = np.maximum(cut(im, [[(112, 368), (276, 368), (280, 700), (280, 720), (112, 720)]], [], [[(125, 385), (265, 415), (268, 690), (125, 712)]]), Yb * box(128, 0, 170, 720))
    fare = np.maximum(fare, poly(im.shape, [(78, 446), (166, 446), (166, 490), (78, 484)]))
    # the wheel, drawn round three times its size: its rim, less the opening in it, and the hub
    at = lambda *q: [(990 + x / 3, 280 + y / 3) for x, y in q]
    rim = poly(im.shape, at((72, 390), (80, 350), (110, 310), (180, 255), (270, 205), (370, 150), (470, 108), (560, 84), (625, 78), (665, 90), (680, 118), (672, 155), (640, 195), (590, 240), (520, 285), (430, 330), (330, 375), (230, 405), (150, 420), (95, 418)))
    hole = poly(im.shape, at((118, 372), (125, 345), (170, 300), (250, 250), (350, 195), (450, 150), (540, 120), (610, 112), (630, 120), (615, 150), (565, 190), (500, 232), (420, 280), (330, 325), (230, 362), (150, 378)))
    ring = np.maximum(rim * (1 - hole), poly(im.shape, at((125, 330), (250, 310), (300, 265), (440, 235), (430, 275), (330, 325), (230, 362), (140, 374))))
    dash = poly(im.shape, [(1100, 405), (1163, 375), (1187, 360), (1205, 342), (1240, 346), (1280, 356), (1280, 720), (1120, 720), (1114, 540), (1130, 470)]); near = np.maximum.reduce([fare, ring, dash])
    # and the side in front of the door, with its window: he is outside behind it before he steps in
    near = np.maximum(near, poly(im.shape, [(0, 0), (113, 0), (113, 720), (0, 720)]))
    return f, a, mid * a, near * a

def cab(im):
    f, a = ungreen(im); a[:100, 540:740] = 1   # the dome light only caught some green
    seat = lambda s: [(640 + s * (x - 640), y) for x, y in [(228, 300), (224, 262), (240, 238), (300, 231), (372, 231), (412, 238), (432, 262), (436, 300), (430, 338), (412, 347), (398, 349), (440, 350), (478, 358), (497, 378), (506, 430), (514, 500), (516, 584), (106, 594), (116, 530), (134, 450), (150, 390), (172, 362), (214, 350), (258, 348), (236, 336)]]
    mid = np.maximum(poly(im.shape, seat(1)), poly(im.shape, seat(-1)))
    near = poly(im.shape, [(0, 596), (380, 592), (440, 586), (640, 583), (840, 586), (900, 592), (1280, 596), (1280, 720), (0, 720)])
    return f, a, mid, near

if __name__ == "__main__":
    for name, path, to in (("bus", sys.argv[1], bus), ("cab", sys.argv[2], cab)):
        im = cv2.imread(path); assert im.shape == (720, 1280, 3), "JobStageRide.cs has the lens of 1280 x 720 pictures"
        f, back, mid, near = to(im); out = f"{sys.argv[3]}/plate-{name}-"; save(f, back, out + "back"); save(past(f, mid), mid, out + "mid"); save(past(f, near), near, out + "near")
