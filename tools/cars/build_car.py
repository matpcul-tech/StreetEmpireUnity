#!/usr/bin/env python3
"""Cars built from nothing in Blender (Matthew, Dec 30: "just blender and a photorealistic wrap"). No scan: each car is a handful of
measures and drawn lines. The body is one smooth sheet lofted from nose to tail; wheel arches, windows, lamps and grille are cut
into it along exact lines; doors, hood and trunk are real gaps pressed into the sheet; glass, lamps, handles, mirrors and wheels
are parts of their own. The paint, the shade in the gaps and the grain are then baked to the car's own pictures.
  python3 tools/cars/build_car.py KIND OUT_DIR [look]        look: only build, and render it to OUT_DIR
Space: the game's own: x right, y up, z to the nose, in metres; wheels on 0."""
import bpy, bmesh, sys, os, math, numpy as np
from mathutils import Vector, Matrix
from scipy.interpolate import PchipInterpolator, CubicSpline
from scipy.spatial import cKDTree
pi = math.pi
B = lambda p: Vector((p[0], p[2], p[1]))

# ------------------------------------------------------------------ the cars: every line is (z, value) from tail to nose
def curve(pts):
    q = []; [q.append(p) for p in sorted((float(a), float(b)) for a, b in pts) if not q or p[0] - q[-1][0] > .004]; z, v = np.array(q, float).T; f = PchipInterpolator(z, v); return lambda x: f(np.clip(x, z[0], z[-1]))

def design(L, W, H, front, rear, r=.33, tire=.205, nose=.62, hood=.78, cowl=(1.10, .96), roof=(.40, -.82), back=(-1.62, 1.02), deck=.98, tail=.82, belt=.90, low=.215, tumble=.70, box=0., crown=.045, crease=(.66, .60, .665),
           pillars=(-.29,), last=None, doors=2, round_=(.22, .18), tip=(.70, .74), glass_back=True, side_back=None, lamp=(.36, .82, .10), tail_lamp=(.40, .83, .17), grille=(.31, .10), amber=.13, plate=(.455, .735), strip=.515, rim='alloy', rails=False, bed=None, vent=None, **more):
    """A whole car from its measures. L length, W half width, H height; cowl the foot of the windshield (z, y); roof where it is flat (front, back); back the foot of the back glass (z, y), or None for a car
    that is all cabin; box from 0 to 1: how square its edges are; pillars between the side windows; last: where the last side window ends."""
    h = L / 2; n = lambda *p: sorted(p); zf, zr = roof; zc, yc = cowl; sq = 1 - box; drop = .062 * sq + .022; hd = .050 * sq + .016
    if back: zb, yb = back; rear_ = [(-h, tail - .02), (-h + .05, deck - .07 * sq - .012), (-h + .18, deck - .02 * sq), (zb - .30, deck + .005), (zb - .04, yb - .012), (zb, yb), (zr - .20, H - .10 - .02 * sq), (zr, H - .035)]
    else: zb, yb = -h + .06, belt + .10; rear_ = [(-h, belt + .03), (-h + .03, belt + .16), (-h + .10 + .06 * sq, H - .20), (-h + .17 + .10 * sq, H - .075), (-h + .34 + .1 * sq, H - .03)]
    top = rear_ + [((zr + zf) / 2, H), (zf - .10, H - .012), (zf, H - .045), (zc - .06, yc + .025), (zc, yc), *[(zc + (h - zc) * f, yc + (hood - yc) * g_) for f, g_ in ((.25, .20), (.50, .46), (.74, .80))], (h - .14, hood - .028), (h - .05, nose + (hood - nose) * .42), (h, nose)]; T = curve(top)
    def e(z):
        t = float(T(z)); cab = 1 if zb < z < zc else 0; k = np.clip(min((z - zb) / .25, (zc - z) / .25), 0, 1); return t - (hd * (1 - k) + drop * k) * (1 if abs(z) < h - .1 else .6)
    zs = sorted({round(float(z), 3) for z, _ in top}); edge = [(z, e(z)) for z in zs]; E = curve(edge)
    wr = W * tumble; hw = W * (.865 + .06 * box); bw = W * (.955 + .02 * box)
    cabin = [(zb - .06, hw), (zb + .14, hw * .80 + wr * .20), (zr - .05, wr + .012)] if back else [(-h, wr + .03), (-h + .3, wr + .01)]
    we = ([(-h, hw * .98), (zb - .3, hw)] if back else []) + cabin + [((zr + zf) / 2, wr), (zf, wr + .006), ((zf + zc) / 2, wr * .55 + hw * .45), (zc - .04, hw * .985), (zc + .12, hw), (max(h - .5, zc + .2), hw * .985), (h - .2, hw * .95), (h, hw * .90)]
    rl = lambda f, m, a: [(-h, a), (-h * .55, m), (0, m), (h * .55, m * .992), (h, f)]
    wide = dict(w_crease=rl(W * .93, W, W * .965), w_belt=rl(W * .88, bw, W * .925), w_low=rl(W * .90, W * .945, W * .92)); by = [(-h, min(belt, tail - .068 - hd * .6)), (-h + .3, belt + .008), (0, belt), (zc - .1, belt - .012), (max(h - .5, zc + .1), min(belt - .03, hood - .07)), (h - .2, min(belt - .06, hood - .115)), (h, nose - .05)]
    s = dict(length=L, wheel_r=r, tire_w=tire, track=W * .985 - tire / 2, front=front, rear=rear, arch=r + .052, top=top, edge=edge, belt=by, crease=[(-h, crease[2] - .035), (rear - .45, crease[2] - .025), (rear, crease[0] + .02), (0, crease[0]), (front, crease[0] - .015), (front + .42, crease[1]), (h, crease[1] - .025)], low=[(-h, low + .10), (-h + .1, low + .03), (rear, low + .01), (front, low), (h - .1, low + .015), (h, low + .08)], w_edge=we, **wide,
             round=round_, tip=tip, bumper=(front + r + .13, rear - r - .15, .024 + .012 * box), bow=.012 * sq + .004, rim=rim, rails=rails, bed=bed, soft=.012 + .03 * sq, square=box)
    Y0 = belt + .035; up = lambda z: float(E(z)) - (.050 if box > .5 else .042)
    zs = np.linspace(-h + .1, zc, 400); ok = [z for z in zs if up(z) > Y0 + .05]; a0, a1 = max(ok) - .02, min(ok) + .02
    if not back: a1 = -h + .16
    if last is not None: a1 = max(a1, last)
    cuts = [a0] + sum([[p + .036, p - .036] for p in pillars], []) + [a1]; panes = []
    for a, b in zip(cuts[::2], cuts[1::2]):
        q = np.linspace(a, b, 9 if a - b > .3 else 4); tops = [(float(z), up(z)) for z in q]; panes.append([(a, Y0)] + ([] if tops[0][1] < Y0 + .06 else []) + tops + [(b, Y0)])
    s['side_glass'] = panes; WE = curve(we)
    # the windshield and the back glass, seen from ahead and from behind
    def pane(z0, z1, inset=.035):
        g = []; 
        for z in np.linspace(z1, z0, 8): g.append((float(WE(z)) - inset, float(T(z)) - (.030 if z == z1 else 0)))
        y1, y0 = g[0][1], g[-1][1]; return [(0, y1 + crown * .3), (g[0][0] * .6, y1 + crown * .2)] + [(x, y - drop * .55 * (0 if y in (y0,) else 1)) for x, y in g] + [(g[-1][0] * .6, y0 + .004), (0, y0 + .006)]
    s['front_glass'] = pane(zc - .07, zf - .02); s['rear_glass'] = None if not glass_back else (pane(zb + .09, zr + .02) if back else [(0, H - .16), (wr * .6, H - .165), (wr - .10, H - .185), (W * .86 - .06, belt + .14), (0, belt + .13)])
    lx0, lx1, lh = lamp; ly = crease[1] + .012 + lh / 2; o = W * .97; s['headlamp'] = [(lx0, ly - lh / 2), (lx0 + .005, ly + lh / 2), (lx1 * .8, ly + lh / 2 + .012 * sq), (o, ly + lh / 2), (o, ly - lh / 2)]; s['amber'] = lx1 - amber
    tx0, tx1, th = tail_lamp; ty = crease[2] + .012 + th / 2; s['taillamp'] = [(tx0, ty - th / 2), (tx0, ty + th / 2), (o, ty + th / 2 - .008), (o, ty - th / 2)]; s['reverse'] = (ty - th * .16, ty + th * .16, tx0 + (tx1 - tx0) * .5)
    gx, gh = grille; s['grille'] = [(0, ly + gh / 2), (gx, ly + gh / 2), (gx + .008, ly + gh / 2 - .015), (gx - .012, ly - gh / 2), (0, ly - gh / 2)]; iy = low + .11; s['intake'] = [(0, iy + .042), (W * .50, iy + .042), (W * .54, iy + .02), (W * .50, iy - .042), (0, iy - .042)]; s['fog'] = (W * .69, iy + .015, .042) if box < .5 else None
    s['plate_front'] = ((0, min(plate[0], crease[1] - .075)), .28, .070); s['plate_rear'] = ((0, plate[1]), .28, .085)
    # doors: one behind the front wheel under each window, their back edges round the back wheel
    fz = front - r - .055; sill = low + .085; marks = []; back_ = []; g = list(pillars[:doors - 1]) if doors > 1 else []; ends_ = g + [None]; a = fz
    for i, p in enumerate(ends_):
        fr = [(a, sill), (a + .014, belt * .62), (a, belt - .02)] if i == 0 else [(a, sill)]; tp0 = min(a0 + .02, a - .10) if i == 0 else a
        if p is None: p = s_end = (more.get('door_end') if more.get('door_end') is not None else max(a1 - .03, a - 1.05))
        line = fr + ([(tp0, Y0 - .005)] if i == 0 else []) + [(float(z), min(up(z) + .034, float(E(z)) - .004)) for z in np.linspace(tp0, p, 8)]; wheel_back = rear + r + .05
        if p < wheel_back + .02: line += [(p, belt + .02), (rear + (r + .052) * .80, r + (r + .052) * .75), (wheel_back + .012, r + .06), (wheel_back + .02, sill)]
        else: line += [(p, sill)]
        marks.append(line); back_.append(p); a = p - .012
    s['doors'] = marks; s['handles'] = [(p + .125, belt - .055) for p in back_]
    if back or bed: s['trunk'] = [(zb - .09, 0), (zb - .08, hw * .68), (zb - .14, hw * .845), (-h + .45, hw * .87), (-h + .02, hw * .84)] if not bed else [(9, 9), (9.1, 9)]
    else: s['trunk'] = [(9, 9), (9.1, 9)]
    s['side_lines'] = more.get('side_lines', [] if bed or not back else [[(zb - .02, belt - .10), (zb - .02, belt + .005), (zb - .17, belt + .005), (zb - .17, belt - .10), (zb - .02, belt - .10)]])
    s['back_lines'] = [] if back and not bed else [[(0, H - .10), (wr - .03, H - .115), (W * .86, belt + .12), (W * .88, crease[2] + .02), (0, crease[2] + .018)]] if not bed else [[(0, bed[1] - .02), (W * .84, bed[1] - .02), (W * .84, crease[2] + .01), (0, crease[2] + .01)]]
    s['hood'] = [(zc - .055, 0), (zc - .05, .3), (zc - .02, hw * .80), (zc + .04, hw * .905), (zc + min(.4, .35 * (h - zc)), hw * .895), (max(h - .40, zc + .55 * (h - zc)), hw * .86), (h - .22, hw * .80), (h - .135, hw * .66), (h - .115, .36), (h - .112, 0)]; s['mirror'] = (a0 - .05, belt + .055); s['strip'] = (strip, .036, fz - .03, rear + r + .10) if strip else None; s['wipers'] = True
    for k, v in more.items():
        if k not in ('door_end', 'side_lines'): s[k] = v
    return s

CARS = {
    'sedan-clean': design(4.75, .885, 1.43, 1.335, -1.345, doors=2, colors='blue,maroon,white,silver,black'),
    'sedan': design(5.0, .915, 1.44, 1.52, -1.38, r=.335, box=.72, nose=.70, hood=.86, cowl=(1.12, .985), roof=(.44, -.80), back=(-1.42, 1.03), deck=1.0, tail=.90, belt=.915, tumble=.735, crease=(.63, .58, .62), pillars=(-.22, -1.00), last=-1.16, tip=(.88, .88), round_=(.14, .12), lamp=(.42, .80, .13), tail_lamp=(.38, .86, .20), grille=(.38, .13), rim='steel', plate=(.45, .74), colors='champagne,tan,navy,green,red'),
    'luxury-sedan': design(5.25, .935, 1.44, 1.58, -1.45, r=.345, tire=.225, box=.45, nose=.70, hood=.87, cowl=(1.10, .985), roof=(.42, -.95), back=(-1.62, 1.04), deck=1.02, tail=.88, belt=.925, tumble=.71, crease=(.66, .60, .65), pillars=(-.30, -1.12), last=-1.32, tip=(.80, .80), round_=(.20, .18), lamp=(.42, .80, .12), tail_lamp=(.30, .86, .19), grille=(.36, .15), plate=(.46, .50), colors='black'),
    'limo': design(6.8, .955, 1.48, 2.32, -2.14, r=.36, tire=.235, box=.45, nose=.72, hood=.90, cowl=(1.82, 1.02), roof=(1.14, -1.64), back=(-2.36, 1.07), deck=1.05, tail=.90, belt=.95, tumble=.715, crease=(.67, .61, .66), pillars=(.42, -.60, -1.60), last=-2.04, doors=2, tip=(.80, .80), round_=(.20, .18), lamp=(.42, .82, .12), tail_lamp=(.30, .88, .19), grille=(.36, .15), plate=(.47, .50), strip=.52, colors='black'),
    'coupe': design(4.5, .880, 1.31, 1.30, -1.22, r=.325, tire=.215, box=.12, nose=.58, hood=.74, cowl=(1.02, .905), roof=(.24, -.55), back=(-1.60, .985), deck=.965, tail=.84, belt=.86, tumble=.68, crease=(.62, .56, .63), pillars=(-.62,), last=-1.12, doors=1, door_end=-.62, tip=(.70, .76), round_=(.24, .18), lamp=(.42, .80, .085), tail_lamp=(.34, .84, .13), grille=(.24, .06), strip=None, spoiler=(-2.05, 1.09), plate=(.43, .47), colors='blue,red,green,silver,white'),
    'hatchback': design(4.05, .845, 1.42, 1.22, -1.24, r=.305, tire=.185, box=.30, nose=.64, hood=.82, cowl=(.98, .97), roof=(.26, -1.30), back=None, belt=.90, tumble=.735, crease=(.64, .58, .64), pillars=(-.36, -1.18), last=-1.60, doors=2, tip=(.76, .86), round_=(.20, .16), lamp=(.40, .77, .11), tail_lamp=(.52, .82, .24), grille=(.28, .07), rim='steel', plate=(.44, .74), colors='teal'),
    'lowrider': design(5.35, .955, 1.34, 1.62, -1.42, r=.33, tire=.165, box=.80, nose=.70, hood=.86, cowl=(.98, .955), roof=(.36, -.62), back=(-1.22, .985), deck=.955, tail=.86, belt=.885, tumble=.70, crease=(.62, .57, .62), pillars=(-.46,), last=-.98, doors=1, door_end=-.46, tip=(.94, .94), round_=(.08, .08), lamp=(.52, .90, .15), tail_lamp=(.42, .90, .15), grille=(.50, .13), amber=0, low=.19, strip=.70, chrome=True, rim='wire', plate=(.42, .46), colors='red,black,gold,purple,teal'),
    'minivan': design(4.85, .915, 1.72, 1.55, -1.36, r=.325, box=.28, nose=.68, hood=.90, cowl=(1.36, 1.05), roof=(.42, -1.95), back=None, belt=1.03, tumble=.80, crease=(.68, .62, .70), pillars=(.02, -1.10), last=-2.14, doors=2, tip=(.74, .90), round_=(.24, .14), lamp=(.42, .82, .12), tail_lamp=(.70, .90, .30), grille=(.30, .07), rim='steel', plate=(.46, .84), low=.235, colors='maroon'),
    'suv': design(4.85, .925, 1.76, 1.42, -1.34, r=.37, tire=.235, box=.70, nose=.84, hood=1.03, cowl=(1.02, 1.12), roof=(.40, -1.90), back=None, belt=1.08, tumble=.80, crease=(.76, .70, .78), pillars=(-.16, -1.10), last=-2.10, doors=2, tip=(.90, .94), round_=(.13, .10), lamp=(.44, .84, .15), tail_lamp=(.74, .92, .36), grille=(.40, .14), low=.33, strip=.60, rails=True, plate=(.56, .90), colors='green,black,maroon,navy,silver'),
    'van': design(5.3, .985, 2.08, 1.72, -1.42, r=.355, tire=.225, box=.50, nose=.96, hood=1.16, cowl=(2.04, 1.26), roof=(1.42, -2.20), back=None, belt=1.18, tumble=.87, crease=(.80, .72, .80), pillars=(), last=.72, doors=1, door_end=.684, tip=(.88, .94), round_=(.16, .10), lamp=(.50, .90, .17), tail_lamp=(.80, .97, .34), grille=(.44, .17), low=.33, strip=None, rim='steel', plate=(.56, .92), back_lines=[[(0, 1.95), (.80, 1.93), (.87, 1.30), (.88, .83), (0, .82)], [(0, 1.32), (0, .82)]], side_lines=[[(.50, .46), (.50, 1.86), (-.70, 1.86), (-.70, .46), (.50, .46)], [(-.70, 1.10), (-1.9, 1.10)]], colors='white'),
    'pickup': design(5.3, .955, 1.77, 1.62, -1.42, r=.375, tire=.235, box=.68, nose=.86, hood=1.05, cowl=(1.16, 1.14), roof=(.58, -.12), back=(-.47, 1.24), deck=1.14, tail=1.08, belt=1.10, tumble=.80, crease=(.78, .72, .78), pillars=(), last=-.25, doors=1, door_end=-.286, tip=(.90, .97), round_=(.13, .06), lamp=(.46, .86, .16), tail_lamp=(.82, .95, .30), grille=(.42, .15), low=.35, strip=None, bed=(-.63, 1.12, -2.56, .82, .50), rear_glass=[(0, 1.665), (.50, 1.66), (.62, 1.63), (.70, 1.33), (.66, 1.30), (0, 1.295)], chrome=True, rim='steel', plate=(.58, .60), side_lines=[[(-.555, .45), (-.555, 1.10)]], colors='red,white,blue,green,tan'),
}
CARS['police'] = dict(CARS['sedan'], colors='black', livery='police', bar=True, rim='steel'); CARS['taxi'] = dict(CARS['sedan'], colors='yellow', livery='taxi', sign=True)




sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from exotic_cars import cut, obj, pack, baker, soup, fewer, write, only
SEG = [2, 2, 1, 1, 3, 2, 1, 1, 5, 1, 2, 3]      # how finely each stretch of the section is drawn, from under the middle to the top

def spline(P, seg):
    """A curve through the section's points, not running past them."""
    Q = np.vstack([P[0] * [-1, 1] if P[0][0] > 1e-6 else 2 * P[0] - P[1] * [1, 1], P, [-P[-2][0], P[-2][1]]]); out = []
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = Q[i], Q[i + 1], Q[i + 2], Q[i + 3]; d = lambda a, b: max(1e-4, np.linalg.norm(b - a)) ** .5; t0 = 0; t1 = d(p0, p1); t2 = t1 + d(p1, p2); t3 = t2 + d(p2, p3)
        for k in range(seg[i]):
            t = t1 + (t2 - t1) * k / seg[i]; a1 = (t1 - t) / t1 * p0 + t / t1 * p1; a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2; a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
            b1 = (t2 - t) / t2 * a1 + t / t2 * a2; b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3; out.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    out.append(P[-1]); return np.array(out)

class Car:
    def __init__(s, spec):
        s.c = spec; s.f = {k: curve(spec[k]) for k in ('top', 'edge', 'belt', 'crease', 'low', 'w_crease', 'w_belt', 'w_edge', 'w_low')}; s.L = spec['length'] / 2
    def ring(s, z):
        g = {k: float(f(z)) for k, f in s.f.items()}; bow = s.c.get('bow', .012); q = 0 if z > 0 else 1; e = s.L - abs(z); R = s.c['round'][q]
        if e < R:      # the corner, seen from above: round, and full at the tip
            full = (1 - (1 - e / R) ** 2.6) ** (1 / 2.6); k = s.c['tip'][q]; k = k + (1 - k) * full
            for w in ('w_crease', 'w_belt', 'w_edge', 'w_low'): g[w] = float(s.f[w](np.sign(z) * (s.L - R))) * k * (1 if w != 'w_edge' else .97 + .03 * full)
        return np.array([(0, g['low'] + .012), (g['w_low'] * .55, g['low']), (g['w_low'] - .035, g['low'] + .004), (g['w_low'], g['low'] + .045), ((g['w_low'] * .4 + g['w_crease'] * .6) + .003, (g['low'] + .045) * .45 + g['crease'] * .55), (g['w_crease'], g['crease']), (g['w_belt'] + .006, g['belt'] - .03),
            (g['w_belt'] - .006, g['belt'] + .004), ((g['w_belt'] + g['w_edge']) / 2 + bow, (g['belt'] + g['edge']) / 2), (g['w_edge'], g['edge']), (g['w_edge'] - .05, g['edge'] + (g['top'] - g['edge']) * .45), (g['w_edge'] * .52, g['edge'] + (g['top'] - g['edge']) * .87), (0, g['top'])])
    def sheet(s, step=.055):
        """The whole body as a grid of points and the way each faces."""
        L = s.L; ends = [L - e for e in (0, .012, .03, .055, .09, .135, .19, .25)]; keys = sorted({round(z, 4) for k in ('top',) for z, _ in s.c[k] if abs(z) < L - .27}); zs = sorted(set([-e for e in ends] + ends + keys)); zs = [z for i, z in enumerate(zs) if i == 0 or z - zs[i - 1] > .006]; full = [zs[0]]
        for a, b in zip(zs, zs[1:]): n = max(1, round((b - a) / step)); full += [a + (b - a) * (i + 1) / n for i in range(n)]
        zs = np.array(full); R = np.array([spline(s.ring(z), SEG) for z in zs]); n, m = R.shape[:2]
        P = np.zeros((n, 2 * m - 1, 3)); P[:, :m, 0], P[:, :m, 1] = -R[:, ::-1, 0], R[:, ::-1, 1]; P[:, m - 1:, 0], P[:, m - 1:, 1] = R[:, :, 0], R[:, :, 1]; P[:, :, 2] = zs[:, None]      # from the top down the left, under, up the right
        # the bumpers stand out from the sheet below the crease, with a sharp shoulder: the row at the crease is drawn twice
        cr = sum(SEG[:5]); j0, j1 = m - 1 - cr, m - 1 + cr; b0, b1, out_ = s.c['bumper']; k = np.where((zs > b0) | (zs < b1), 1., 0.); P = np.concatenate([P[:, :j0 + 1], P[:, j0:j1 + 1], P[:, j1:]], 1); lo_ = slice(j0 + 1, j1 + 2)
        ctr = np.stack([np.zeros(n), np.zeros(n), np.clip(zs, -s.L + .55, s.L - .55)], 1)[:, None]; d = P[:, lo_] - ctr; d[..., 1] = 0; d /= np.linalg.norm(d, axis=2, keepdims=True) + 1e-9; fade = np.clip((P[:, lo_, 1] - .20) / .06, 0, 1); P[:, lo_] += d * (k[:, None] * fade * out_)[..., None]; P[:, [j0 + 1, j1 + 1], 1] -= .006 * k[:, None]; W = P.shape[1]
        du, dv = np.gradient(P, axis=0), np.gradient(P, axis=1); N = np.cross(du, dv); N /= np.linalg.norm(N, axis=2, keepdims=True) + 1e-9
        N[:, [0, -1], 0] = 0; N /= np.linalg.norm(N, axis=2, keepdims=True) + 1e-9; c = np.array([0, .6, 0])
        if (N * (P - c)).sum(2).mean() < 0: N = -N
        F = []; 
        def quad(a, b, c_, d): F.append((a, b, c_)); F.append((a, c_, d))
        for a, b in ((j0, j0 + 1), (j1 + 2, j1 + 1)):      # each side of the shoulder keeps its own way of facing
            for q, r in ((a, a - 1 if a == j0 else a + 1), (b, b + 1 if b == j0 + 1 else b - 1)):
                dv_ = (P[:, r] - P[:, q]) * (1 if r > q else -1); c_ = np.cross(np.gradient(P[:, q], axis=0), dv_); c_ /= np.linalg.norm(c_, axis=1, keepdims=True) + 1e-9; c_ *= np.sign((c_ * N[:, r]).sum(1, keepdims=True)); N[:, q] = c_
        V = np.concatenate([P, N, np.zeros((n, W, 2))], 2)
        for i in range(n - 1):
            for j in range(W - 1): quad(V[i, j], V[i + 1, j], V[i + 1, j + 1], V[i, j + 1])
        for i, sg in ((0, -1), (n - 1, 1)):       # the flat of the tail and of the nose, across from side to side
            for j in range(W // 2):
                a, b, c_, d = (V[i, W - 1 - j].copy(), V[i, W - 2 - j].copy(), V[i, j + 1].copy(), V[i, j].copy())
                cols = 6
                for q in range(cols):
                    def at(p, r, u): w = p * (1 - u) + r * u; w[3:6] = [w[0] * .5, (w[1] - .5) * .3, sg]; w[3:6] /= np.linalg.norm(w[3:6]); return w
                    quad(at(a, d, q / cols), at(a, d, (q + 1) / cols), at(b, c_, (q + 1) / cols), at(b, c_, q / cols))
        S = np.array(F); f = np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]); k = np.linalg.norm(f, axis=1) > 1e-9; S, f = S[k], f[k]
        bad = (f * S[:, :, 3:6].mean(1)).sum(1) < 0; S[bad] = S[bad][:, ::-1]; return S

def look(S, out, name, size=900, view=((3.9, 1.5, 6.0), (0, .62, 0)), color=(.55, .56, .58), lens=52, parts=None):
    """A quick picture of soups: {name: (soup, color, metal, rough)}."""
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    for k, (X, c, metal, rough) in (parts or {'body': (S, color, .1, .25)}).items():
        X = X.reshape(-1, 8); me = bpy.data.meshes.new(k); me.from_pydata([B(p) for p in X[:, :3]], [], np.arange(len(X)).reshape(-1, 3)[:, ::-1].tolist()); N = X[:, 3:6].reshape(-1, 3, 3)[:, ::-1].reshape(-1, 3); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.normals_split_custom_set(N[:, [0, 2, 1]].tolist()); o = bpy.data.objects.new(k, me); sc.collection.objects.link(o)
        m = bpy.data.materials.new(k); m.use_nodes = True; p = m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value = (*c, 1); p.inputs['Metallic'].default_value = metal; p.inputs['Roughness'].default_value = rough; p.inputs['Coat Weight'].default_value = .6 if k == 'body' else 0; me.materials.append(m)
    stage(sc, out, name, size, view, lens)

def stage(sc, out, name, size, view, lens=52):
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 12; sc.cycles.use_denoising = True; sc.render.resolution_x = size; sc.render.resolution_y = int(size * .58); sc.view_settings.view_transform = 'AgX'
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; nt = w.node_tree; tc = nt.nodes.new('ShaderNodeTexCoord'); sp = nt.nodes.new('ShaderNodeSeparateXYZ'); r = nt.nodes.new('ShaderNodeValToRGB'); nt.links.new(tc.outputs['Generated'], sp.inputs[0]); nt.links.new(sp.outputs['Z'], r.inputs[0]); e = r.color_ramp.elements; e[0].color = (.10, .09, .085, 1); e[0].position = 0; e[1].color = (.30, .46, .80, 1); e[1].position = .6
    for q, c in ((.012, (.16, .15, .14, 1)), (.03, (.80, .78, .74, 1)), (.2, (.62, .72, .88, 1))): x = r.color_ramp.elements.new(q); x.color = c
    nt.links.new(r.outputs[0], nt.nodes['Background'].inputs[0]); s = bpy.data.lights.new('s', 'SUN'); s.energy = 3.4; s.angle = .02; so = bpy.data.objects.new('s', s); so.rotation_euler = (.7, .45, .5); sc.collection.objects.link(so)
    me = bpy.data.meshes.new('g'); me.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.objects.new('g', me); sc.collection.objects.link(g); m = bpy.data.materials.new('g'); m.use_nodes = True; q = m.node_tree.nodes['Principled BSDF']; q.inputs['Base Color'].default_value = (.085, .085, .088, 1); q.inputs['Roughness'].default_value = .9; me.materials.append(m)
    c = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co; c.lens = lens
    for i, v in enumerate(view if isinstance(view[0][0], (tuple, list)) else [view]):
        p, t = B(v[0]), B(v[1]); co.location = p; co.rotation_euler = (t - p).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{out}/{name}{i}.png'; bpy.ops.render.render(write_still=True)


# ------------------------------------------------------------------ cutting it, and what goes in the holes
PAINT, GLASS, BLACK, CHROME, HEAD, TAIL, AMBER, GRILLE, PLATE, MIRROR, UNDER, REVERSE, STEEL, RUBBER, DISC, BLUE, SIGN = range(17)
from shapely.geometry import Polygon
from shapely import constrained_delaunay_triangles
from mathutils.bvhtree import BVHTree
both = lambda half: half + [(-x, y) for x, y in reversed(half) if x]

def soft(poly, r=.035, n=4):
    """A closed outline with its corners rounded."""
    P = [np.array(p, float) for p in poly]; out = []
    for i in range(len(P)):
        a, b, c = P[i - 1], P[i], P[(i + 1) % len(P)]; u, v = a - b, c - b; lu, lv = np.linalg.norm(u), np.linalg.norm(v)
        if (u @ v) / (lu * lv) < -.97: out.append(tuple(b)); continue
        k = min(r, .4 * lu, .4 * lv); p, q = b + u / lu * k, b + v / lv * k; out += [tuple((1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * q) for t in np.linspace(0, 1, n)]
    return out

def carve(S, poly, axes, sel):
    """The chosen faces cut along a drawn outline, seen along the third axis: (inside, outside)."""
    P = Polygon(poly).buffer(0); a, b = axes; q = S[:, :, [a, b]]; lo, hi = q.min(1), q.max(1); x0, y0, x1, y1 = P.bounds; t = sel & (lo[:, 0] < x1) & (hi[:, 0] > x0) & (lo[:, 1] < y1) & (hi[:, 1] > y0); ins, outs = [], [S[~t]]
    for s in S[t]:
        tri = Polygon(s[:, [a, b]])
        if tri.area < 1e-10: (ins if P.contains(tri.centroid) else outs).append(s[None]); continue
        if P.contains(tri): ins.append(s[None]); continue
        A = np.linalg.inv(np.vstack([s[:, [a, b]].T, np.ones(3)])); n = np.cross(s[1, :3] - s[0, :3], s[2, :3] - s[0, :3]); i_ = tri.intersection(P)
        if i_.area < 1e-10: outs.append(s[None]); continue
        for g, to in ((i_, ins), (tri.difference(P), outs)):
            for piece in getattr(g, 'geoms', [g]):
                if piece.geom_type != 'Polygon' or piece.area < 1e-10: continue
                for k in constrained_delaunay_triangles(piece).geoms:
                    c = np.array(k.exterior.coords)[:3]; v = (A @ np.vstack([c.T, np.ones(3)])).T @ s
                    if np.cross(v[1, :3] - v[0, :3], v[2, :3] - v[0, :3]) @ n < 0: v = v[::-1]
                    to.append(v[None])
    return (np.concatenate(ins) if ins else S[:0]), np.concatenate(outs)

def rim(S):
    """The edges round a patch: pairs of corners, in the order that has the patch on the same side."""
    P = S[:, :, :3].reshape(-1, 3); w = np.arange(len(P))      # corners within a fifth of a millimeter are one corner
    for i, j in sorted(cKDTree(P).query_pairs(2e-4)): w[j] = min(w[j], w[i])
    k = w.reshape(-1, 3); e = {}
    for i in range(len(S)):
        for j in range(3):
            a, b = int(k[i, j]), int(k[i, (j + 1) % 3])
            if a == b: continue
            if (b, a) in e: del e[(b, a)]
            else: e[(a, b)] = (S[i, j], S[i, (j + 1) % 3])
    ends = np.array([a[:3] for a, _ in e.values()]); out = list(e.values())       # and an edge whose other half was split at a corner is not on the rim
    keep = []
    for i, (a, b) in enumerate(out):
        d = b[:3] - a[:3]; L = np.linalg.norm(d); m = (a[:3] + b[:3]) / 2; hit = False
        for j, (p, q) in enumerate(out):
            if j == i or (q[:3] - p[:3]) @ d >= -.98 * L * np.linalg.norm(q[:3] - p[:3]): continue
            pq = q[:3] - p[:3]; t = (m - p[:3]) @ pq / (pq @ pq + 1e-15)
            if 0 <= t <= 1 and np.linalg.norm(p[:3] + pq * t - m) < 4e-4: hit = True; break
            u = ((p[:3] + q[:3]) / 2 - a[:3]) @ d / (L * L + 1e-15)
            if 0 <= u <= 1 and np.linalg.norm(a[:3] + d * u - (p[:3] + q[:3]) / 2) < 4e-4 and L < .02: hit = True; break
        if not hit: keep.append((a, b))
    return keep

def tri(a, b, c, n=None):
    v = np.zeros((3, 8)); v[:, :3] = a, b, c; f = np.cross(v[1, :3] - v[0, :3], v[2, :3] - v[0, :3]); f /= np.linalg.norm(f) + 1e-12
    if n is not None and f @ n < 0: v = v[::-1].copy(); f = -f
    v[:, 3:6] = f if n is None else n / (np.linalg.norm(n) + 1e-12); return v

def sink(S, d, along=None):
    """A patch let into the sheet by d, and the wall round it."""
    T = S.copy(); T[:, :, :3] -= (S[:, :, 3:6] if along is None else np.array(along, float)) * d; wall = []; mid = S[:, :, :3].reshape(-1, 3).mean(0)
    for a, b in rim(S):
        da, db = [(-x[3:6] if along is None else -np.array(along, float)) * d for x in (a, b)]; p, q, r, t = a[:3], b[:3], b[:3] + db, a[:3] + da; n = np.cross(q - p, t - p); n = n / (np.linalg.norm(n) + 1e-12)
        if n @ (mid - (p + q) / 2) < 0: n = -n
        wall += [tri(p, q, r, n), tri(p, r, t, n)]
    return T, (np.array(wall) if wall else S[:0])

class Kit:
    """Everything the car is made of, by what it is made of."""
    def __init__(s): s.S, s.K = [], []
    def add(s, S, k):
        if len(S): s.S.append(np.asarray(S, float)); s.K.append(np.full(len(S), k))
    def all(s): return np.concatenate(s.S), np.concatenate(s.K)

def from_bm(bm, smooth=40):
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); me = bpy.data.meshes.new('t'); bm.to_mesh(me); bm.free(); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(smooth)); P = np.array([v.co[:] for v in me.vertices]); vi = np.array([l.vertex_index for l in me.loops]); N = np.array([c.vector[:] for c in me.corner_normals]); S = np.zeros((len(vi), 8)); S[:, :3] = P[vi][:, [0, 2, 1]]; S[:, 3:6] = N[:, [0, 2, 1]]; bpy.data.meshes.remove(me); return S.reshape(-1, 3, 8)[:, ::-1]

def rbox(at, size, r=.01, turn=(0, 0, 0), seg=2, taper=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    if taper:
        for v in bm.verts:
            if v.co.z > 0: v.co.x *= taper[0]; v.co.y *= taper[1]
    bmesh.ops.scale(bm, vec=(size[0], size[2], size[1]), verts=bm.verts); r = min(r, min(size) * .49)
    if r > 0: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=r, segments=seg, profile=.6, affect='EDGES')
    bm.transform(Matrix.Translation(B(at)) @ Matrix.Rotation(-math.radians(turn[1]), 4, 'Z') @ Matrix.Rotation(-math.radians(turn[0]), 4, 'X') @ Matrix.Rotation(-math.radians(turn[2]), 4, 'Y')); return from_bm(bm)

def lathe(prof, n=32, smooth=35, axis='x'):
    """(x, r) turned round the x axis."""
    bm = bmesh.new(); V = [[bm.verts.new((x, r * math.sin(a), r * math.cos(a))) for a in np.linspace(0, 2 * pi, n, False)] for x, r in prof]
    for a, b in zip(V, V[1:]):
        for i in range(n):
            q = [a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]]
            try: bm.faces.new(q)
            except ValueError: pass
    S = from_bm(bm, smooth); return S

def tube(pts, r, n=8):
    P = np.array(pts, float); bm = bmesh.new(); rings = []
    for i, p in enumerate(P):
        d = P[min(i + 1, len(P) - 1)] - P[max(0, i - 1)]; d /= np.linalg.norm(d); u = np.cross(d, [0, 1, .01]); u /= np.linalg.norm(u); w = np.cross(d, u); rings.append([bm.verts.new(B(p + (u * math.cos(a) + w * math.sin(a)) * r)) for a in np.linspace(0, 2 * pi, n, False)])
    for a, b in zip(rings, rings[1:]): [bm.faces.new([a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]]) for i in range(n)]
    bm.faces.new(rings[0]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); return from_bm(bm)

def outward(S, mid):
    f = np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]); return S

def wheel(R, W, style='alloy'):
    """One wheel, its outer face to +x: tire with shoulders and grooves, the rim's lip and barrel, its spokes, the nuts, the disc and drum behind."""
    k = Kit(); w = W / 2; r = R * .66
    k.add(lathe([(-w * .55, r * 1.0), (-w * .86, r * 1.03), (-w * .99, r + (R - r) * .45), (-w * .93, R * .965), (-w * .80, R * .992), (-w * .46, R), (-w * .45, R * .978), (-w * .38, R * .978), (-w * .37, R), (-.006, R), (-.005, R * .978), (.005, R * .978), (.006, R), (w * .37, R), (w * .38, R * .978), (w * .45, R * .978), (w * .46, R), (w * .80, R * .992), (w * .93, R * .965), (w * .99, r + (R - r) * .45), (w * .93, r * 1.10), (w * .86, r * 1.03), (w * .78, r * .995)], 40, 28), RUBBER)
    k.add(lathe([(w * .76, r * 1.0), (w * .84, r * 1.012), (w * .85, r * .985), (w * .74, r * .955), (w * .60, r * .925), (w * .1, r * .90), (-w * .7, r * .90)], 40, 40), STEEL); k.add(lathe([(-w * .1, .001), (-w * .1, r * .9)], 24), DISC); k.add(lathe([(w * .12, r * .30), (w * .12, r * .76), (w * .05, r * .77)], 32), DISC)
    n = 5 if style == 'alloy' else 0
    if style == 'steel':       # a pressed steel wheel: a dished face with eight holes, and a cap
        k.add(lathe([(w * .72, r * .955), (w * .30, r * .86), (w * .34, r * .78), (w * .52, r * .70), (w * .54, r * .46), (w * .40, r * .34)], 40, 40), STEEL)
        for i in range(8): c = 2 * pi * i / 8; k.add(shift(lathe([(.0, .001), (.0, r * .085)], 10), (w * .548, math.cos(c) * r * .58, math.sin(c) * r * .58)), UNDER)
    if style == 'wire':
        for i in range(36): c = 2 * pi * i / 36; d = c + (.32 if i % 2 else -.32); k.add(tube([(w * (.78 if i % 3 else .55), math.cos(c) * r * .10, math.sin(c) * r * .10), (w * .35, math.cos(d) * r * .92, math.sin(d) * r * .92)], .0045, 4), CHROME)
        k.add(lathe([(w * 1.02, .001), (w * 1.02, r * .10), (w * .5, r * .12)], 16), CHROME)
    for i in range(n):
        a = 2 * pi * i / n
        for off, wide in ((0, .30),):
            bm = bmesh.new(); r0, r1 = r * .12, r * .965; rows = []
            for u in np.linspace(0, 1, 6):
                rr = r0 + (r1 - r0) * u; h = r * (.17 + .05 * abs(u - .45) + .11 * max(0, u - .72) / .28); x = w * (.70 - .20 * math.sin(u * pi) ** 1.5 * .55 + (.06 if u > .9 else 0)); 
                rows.append([bm.verts.new((x + dx, *((math.sin(a) * rr + math.cos(a) * t, math.cos(a) * rr - math.sin(a) * t)))) for t, dx in ((-h, -.030), (-h * .93, -.006), (-h * .5, .0), (h * .5, .0), (h * .93, -.006), (h, -.030))])
            for p, q in zip(rows, rows[1:]): [bm.faces.new([p[j], p[j + 1], q[j + 1], q[j]]) for j in range(5)]
            k.add(from_bm(bm, 50), STEEL)
        for t in (0,): c = 2 * pi * (i + .5) / n; k.add(np.array([]) if False else shift(lathe([(.012, .0085), (.010, .0095), (-.01, .0095)], 6), (w * .62, math.cos(c) * r * .235, math.sin(c) * r * .235)), CHROME)
    if style != 'wire': k.add(lathe([(w * .74, .001), (w * .74, r * .13), (w * .70, r * .155), (w * .62, r * .30), (w * .50, r * .33)], 24, 40), STEEL)
    S, K = k.all(); f = np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]); return face(S, K)

def shift(S, by): S = S.copy(); S[:, :, :3] += by; return S

def face(S, K):
    """Each loose piece of the wheel turned to be seen from outside: away from its own middle ring, and the flat ones to +x."""
    f = np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]); m = S[:, :, :3].mean(1); rad = np.stack([m[:, 0] * 0, m[:, 1], m[:, 2]], 1); rad /= np.linalg.norm(rad, axis=1, keepdims=True) + 1e-9; want = np.zeros_like(m); tire = K == RUBBER
    c = np.stack([np.zeros(len(m)), rad[:, 1] * .27, rad[:, 2] * .27], 1); want[tire] = (m - c)[tire]; rest = ~tire; want[rest] = [1, 0, 0]; barrel = rest & (np.abs(f[:, 0]) < .35 * np.linalg.norm(f, axis=1)) & (K == STEEL); want[barrel] = -rad[barrel]
    small = K == CHROME; want[small] += rad[small] * 0; bad = (f * want).sum(1) < 0; S = S.copy(); S[bad] = S[bad][:, ::-1]; n = np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]); flip = (S[:, :, 3:6].mean(1) * n).sum(1) < 0; S[flip, :, 3:6] *= -1; return S, K

def build(kind):
    spec = CARS[kind]; car = Car(spec); S = car.sheet(); k = Kit(); mid = lambda: S[:, :, :3].mean(1); norm = lambda: (lambda f: f / (np.linalg.norm(f, axis=1, keepdims=True) + 1e-12))(np.cross(S[:, 1, :3] - S[:, 0, :3], S[:, 2, :3] - S[:, 0, :3]))
    X = S.reshape(-1, 8); tree = BVHTree.FromPolygons([Vector(p) for p in X[:, :3]], np.arange(len(X)).reshape(-1, 3).tolist())
    def on(p, d): h = tree.ray_cast(Vector(p), Vector(d)); return (np.array(h[0]), np.array(h[1]) * (-1 if h[1].dot(Vector(d)) > 0 else 1)) if h[0] else (None, None)
    side = lambda z, y, sg=1: on((sg * 3, y, z), (-sg, 0, 0)); nose = lambda x, y, sg=1: on((x, y, sg * 5), (0, 0, -sg)); above = lambda x, z: on((x, 4, z), (0, -1, 0))
    ar = spec['arch']; R = spec['wheel_r']
    # wheel arches: the hole, a lip turned in, the well
    for zw in (spec['front'], spec['rear']):
        lo_ = float(car.f['low'](zw)) + .02; e = -math.asin(min(.95, max(0, (R + .012 - lo_) / ar))); an = np.linspace(e, pi - e, 25); arc = [(zw + math.cos(a) * ar, R + .012 + math.sin(a) * ar) for a in an]; hole = arc + [(arc[-1][0], -.2), (arc[0][0], -.2)]
        for sg in (1, -1):
            _, S = carve(S, hole, (2, 1), (mid()[:, 0] * sg > .5) & (norm()[:, 0] * sg > .1)); _, S = carve(S, [(sg * .5, zw - ar * .93), (sg * 1.2, zw - ar * .93), (sg * 1.2, zw + ar * .93), (sg * .5, zw + ar * .93)], (0, 2), (mid()[:, 1] < .5) & (norm()[:, 1] < -.1))
            ring = []
            for a, (z, y) in zip(an, arc):
                p, n = side(z, max(y, lo_ + .004), sg); p = p if p is not None else np.array([sg * .8, y, z]); ring.append(np.array([p[0], y, z]))
            c = np.array([0, R + .012, zw]); rows = [ring]
            for dx, dr in ((.012, .006), (.030, .004), (.045, -.03)): rows.append([np.array([p[0] - sg * dx, *(c[1:] + (p[1:] - c[1:]) * (1 - dr / ar))]) for p in ring])
            rows.append([np.array([sg * .50, *(c[1:] + (p[1:] - c[1:]) * (1 + .001 / ar))]) for p in ring])
            for j, (r0, r1) in enumerate(zip(rows, rows[1:])):
                T = []
                for (p, q, r, t) in zip(r0, r0[1:], r1[1:], r1): n = c - (p + r) / 2; n[0] = 0; n += [sg * .02, 0, 0]; T += [tri(p, q, r, n), tri(p, r, t, n)]
                k.add(T, PAINT if j < 2 else UNDER)
            T = []; b = rows[-1]; hub = np.array([sg * .50, R, zw]); [T.append(tri(p, q, hub, np.array([sg, 0, 0.]))) for p, q in zip(b, b[1:])]; k.add(T, UNDER)
    # glass, let in a little behind black rubber
    for poly in spec['side_glass']:
        for sg in (1, -1): g, S = carve(S, soft(poly, spec['soft']), (2, 1), (mid()[:, 0] * sg > .3) & (norm()[:, 0] * sg > .3)); g, w = sink(g, .007); k.add(g, GLASS); k.add(w, BLACK)
    for half, sg in ((spec['front_glass'], 1), (spec['rear_glass'], -1)):
        if not half: continue
        y0 = min(y for _, y in half); g, S = carve(S, soft(both(half), .05), (0, 1), (mid()[:, 2] * sg > 0) & (mid()[:, 1] > y0 - .03) & (norm()[:, 2] * sg > .12)); g, w = sink(g, .006); k.add(g, GLASS); k.add(w, BLACK)
    # lamps, the grille and the opening under the bumper
    front = lambda sg=1: (mid()[:, 2] * sg > car.L - .72) & (norm()[:, 2] * sg > .02); round_ = lambda sg: (mid()[:, 2] * sg > car.L - .72) & (norm()[:, 2] * sg > -.2) & (np.abs(norm()[:, 1]) < .93)
    def lamp(S, half, sg, end, wrap):      # drawn from ahead, and ended on the flank by a clean slanted line
        ys = [y for _, y in half]; L = car.L * end; g, S = carve(S, [((x if x < car.c['w_belt'][-1][1] else 2) * sg, y) for x, y in half], (0, 1), round_(end) & (mid()[:, 0] * sg > 0)); y0, y1 = min(ys) - .03, max(ys) + .05
        g, back = carve(g, [(L + end, y0), (L - end * (wrap - .05), y0), (L - end * wrap, y1), (L + end, y1)], (2, 1), np.ones(len(g), bool)); return g, np.concatenate([S, back])
    for sg in (1, -1):
        g, S = lamp(S, spec['headlamp'], sg, 1, spec.get('wrap', .30)); g, w = sink(g, .005); a, g = carve(g, [(sg * spec['amber'], 0), (sg * 2, 0), (sg * 2, 2), (sg * spec['amber'], 2)], (0, 1), np.ones(len(g), bool)); k.add(g, HEAD); k.add(a, AMBER); k.add(w, BLACK)
        g, S = lamp(S, spec['taillamp'], sg, -1, spec.get('wrap_rear', .24)); g, w = sink(g, .005); v0, v1, v2 = spec['reverse']; a, g = carve(g, [(0, v0), (sg * v2, v0), (sg * v2, v1), (0, v1)], (0, 1), np.ones(len(g), bool)); k.add(g, TAIL); k.add(a, REVERSE); k.add(w, BLACK)
    for half in (spec['grille'], spec['intake']): g, S = carve(S, both(half), (0, 1), front()); g, w = sink(g, .06, (0, 0, 1)); k.add(g, UNDER); k.add(w, BLACK)
    gx = max(x for x, _ in spec['grille']); gy = [y for _, y in spec['grille']]; y0, y1 = min(gy), max(gy)
    for y in np.linspace(y0 + .02, y1 - .02, 5):
        P = [nose(x, y) for x in np.linspace(-gx + .012, gx - .012, 9)]; k.add(tube([p + [0, 0, -.016] for p, n in P if p is not None], .0068, 6), GRILLE)
    for x in np.linspace(-gx * .7, gx * .7, 5): P = [nose(x, y)[0] for y in np.linspace(y0 + .004, y1 - .004, 4)]; k.add(tube([p + [0, 0, -.024] for p in P if p is not None], .004, 5), GRILLE)
    P = [nose(x, y) for x, y in both(spec['grille'])]; loop = [p + n * .002 for p, n in P if p is not None]; k.add(tube(loop + loop[:1], .0075, 7), CHROME); p, n = nose(0, y1 - .01); k.add(rbox(p + [0, .004, .006], (.052, .026, .01), .005), CHROME)
    ix = max(x for x, _ in spec['intake']); [k.add(tube([nose(x, y)[0] + [0, 0, -.02] for x in np.linspace(-ix + .02, ix - .02, 7)], .006, 6), GRILLE) for y in np.quantile([y for _, y in spec['intake']], (.30, .70))]
    if spec['bed']:
        b0, by, b1, bx, bd = spec['bed']; g, S = carve(S, soft([(-bx, b0), (-bx, b1), (bx, b1), (bx, b0)], .04), (0, 2), (norm()[:, 1] > .5) & (mid()[:, 1] > .9)); g, w = sink(g, bd, (0, 1, 0)); g[:, :, 1] = by - bd; k.add(g, PAINT); k.add(w, PAINT)
        for sg in (1, -1): k.add(rbox((sg * (bx - .17), by - bd + .115, spec['rear']), (.34, .27, .92), .06, seg=3), PAINT)
        for x in np.linspace(-bx + .1, bx - .1, 11): k.add(rbox((x, by - bd + .004, (b0 + b1) / 2), (.05, .014, b0 - b1 - .04), .004), PAINT)
    k.add(S, PAINT); 
    for sg in (1, -1):
        if spec['fog']: fx, fy, fr = spec['fog']; p, n = nose(sg * fx, fy); k.add(shift(turn_z(lathe([(.0, .001), (.004, fr * .8), (.004, fr), (-.012, fr * 1.08)], 20, 30)), p + n * .001), REVERSE)
        for z, y in spec['handles']:       # a bar on two feet over a shaded cup (the cup is drawn)
            p, n = side(z, y, sg); k.add(rbox(p + n * .021, (.015, .024, .148), .007), PAINT); [k.add(rbox(p + n * .010 + [0, 0, d], (.024, .018, .018), .004), PAINT) for d in (-.055, .055)]
        z, y = spec['mirror']; p, n = side(z, y, sg); k.add(rbox(p + [sg * .035, .012, .0], (.11, .035, .055), .014), BLACK); k.add(rbox(p + [sg * .140, .055, -.004], (.175, .112, .085), .034, (0, sg * 8, 0), 4), PAINT); k.add(rbox(p + [sg * .137, .055, -.047], (.150, .090, .006), .003, (0, sg * 8, 0)), MIRROR)
        # the rub strip along the doors
        if not spec['strip']: continue
        y, h, z1, z0 = spec['strip']; zs = np.linspace(z0, z1, 22); T = []; row = [[side(z, y + d, sg) for z in zs] for d in (-h / 2, h / 2)]
        for i in range(len(zs) - 1):
            a, b, c, d = row[0][i], row[0][i + 1], row[1][i + 1], row[1][i]
            if any(q[0] is None for q in (a, b, c, d)): continue
            A, B_, C, D = [q[0] + np.array([sg, 0, 0]) * .009 for q in (a, b, c, d)]; T += [tri(A, B_, C, np.array([sg, 0, 0.])), tri(A, C, D, np.array([sg, 0, 0.])), *[t for p, q, r, t_, n in ((d[0], c[0], C, D, (0, 1, 0)), (a[0], b[0], B_, A, (0, -1, 0))) for t in (tri(p, q, r, np.array(n, float)), tri(p, r, t_, np.array(n, float)))]]
        k.add(T, CHROME if spec.get('chrome') else BLACK)
    # wipers, on the glass, along its foot
    for x0, x1 in ((.02, .56), (-.52, -.02)):
        yb = min(y for _, y in spec['front_glass']); g_ = [on((x, y, 9), (0, 0, -1)) for x, y in zip(np.linspace(x0 + .04, x1 - .02, 7), np.linspace(yb + .020, yb + .042, 7))]; g_ = [q for q in g_ if q[0] is not None]
        if len(g_) == 7: k.add(tube([p + n * .012 for p, n in g_], .0065, 5), BLACK); m = g_[3]; a = on((x0, yb - .03, 9), (0, 0, -1)); a = a if a[0] is not None else g_[0]; k.add(tube([a[0] + a[1] * .008, (a[0] + m[0]) / 2 + m[1] * .03, m[0] + m[1] * .02], .0055, 5), BLACK)
    for (c, w, h), sg in ((spec['plate_front'], 1), (spec['plate_rear'], -1)): p, n = nose(c[0], c[1], sg); k.add(rbox(p + [0, 0, sg * .008], (w, h * 2 if h < .07 else h * 1.75, .010), .004), PLATE)
    ey = float(car.f['low'](-car.L + .2)) + .012; k.add(tube([(.42, ey, -car.L + .18), (.42, ey, -car.L - .02)], .024, 14), CHROME); k.add(tube([(.42, ey, -car.L - .019), (.42, ey, -car.L - .021)], .019, 14), UNDER); extras(spec, car, k, on, side, nose, above)
    return spec, k

def extras(spec, car, k, on, side, nose, above):
    L = car.L
    if spec.get('chrome'):       # bumpers of their own, bright, over the painted ones
        for sg, z0 in ((1, spec['bumper'][0]), (-1, spec['bumper'][1])):
            y = float(car.f['crease'](sg * (L - .1))) - .085; xs = np.linspace(-1, 1, 25); w = car.c['w_crease'][-1][1]; P = []
            for a in np.linspace(-1.42, 1.42, 41):      # felt for all the way round the corner
                d = np.array([math.sin(a), 0, math.cos(a) * sg]); d[2] *= .55; d /= np.linalg.norm(d); p, n = on(np.array([0, y, sg * (L - .55)]) + d * 4, -d)
                if p is not None: n = np.array([n[0], 0, n[2]]); P.append(p + n / np.linalg.norm(n) * .022)
            C_ = np.array([0, y, sg * (L - .55)])
            for _ in range(8):      # rounder than the corner it goes round, and never inside it
                for _ in range(3): P = [P[0]] + [(a + b * 2 + c) / 4 for a, b, c in zip(P, P[1:], P[2:])] + [P[-1]]
                Q_ = []
                for p in P:
                    d = p - C_; r_ = np.linalg.norm(d); d = d / r_; h, _ = on(C_ + d * 4, -d); Q_.append(C_ + d * max(r_, np.linalg.norm(h - C_) + .020) if h is not None else p)
                P = Q_
            sec = [(-.075, .0), (-.068, .022), (-.02, .040), (.02, .040), (.052, .026), (.062, .0)]; T = []; P = np.array(P); D = np.gradient(P, axis=0); O = np.stack([D[:, 2], 0 * D[:, 0], -D[:, 0]], 1); O /= np.linalg.norm(O, axis=1, keepdims=True); O *= np.sign((O * (P - [0, 0, sg * (L - .55)])).sum(1, keepdims=True)); R_ = [[p + [0, dy, 0] + o * d for dy, d in sec] for p, o in zip(P, O)]
            for i in range(len(P) - 1):
                for j in range(len(sec) - 1): a, b, c, d = R_[i][j], R_[i + 1][j], R_[i + 1][j + 1], R_[i][j + 1]; n = O[i] + [0, (sec[j][0] + sec[j + 1][0]) * 6, 0]; T += [tri(a, b, c, n), tri(a, c, d, n)]
            k.add(T, CHROME)
    if spec['rails']:
        for sg in (1, -1):
            zs = np.linspace(.05, -1.75, 9); P = [above(sg * (float(car.f['w_edge'](-.6)) - .09), z)[0] for z in zs]; k.add(tube([P[0] + [0, .004, 0]] + [p + [0, .045, 0] for p in P[1:-1]] + [P[-1] + [0, .004, 0]], .013, 8), BLACK)
    if spec.get('spoiler'):
        z, y = spec['spoiler']; w = float(car.f['w_edge'](z)); k.add(rbox((0, y, z), (w * 1.9, .026, .17), .012, (6, 0, 0), 3), PAINT); [k.add(rbox((sg * w * .72, y - .06, z), (.03, .12, .11), .01), PAINT) for sg in (1, -1)]
    roof = above(0, -.15)[0]
    if spec.get('bar'):
        k.add(rbox(roof + [0, .035, 0], (1.16, .05, .20), .012), BLACK); [k.add(rbox(roof + [sg * .335, .105, 0], (.47, .10, .27), .035, seg=3), TAIL if sg > 0 else BLUE) for sg in (1, -1)]; k.add(rbox(roof + [0, .10, 0], (.18, .085, .25), .02), REVERSE)
        p, n = nose(0, .5); [k.add(tube([(sg * .24, .33, p[2] + .05), (sg * .24, .72, p[2] + .06), (sg * .22, .80, p[2] + .01)], .03, 8), BLACK) for sg in (1, -1)]; k.add(tube([(-.24, .60, p[2] + .06), (.24, .60, p[2] + .06)], .02, 8), BLACK); k.add(tube([(-.24, .44, p[2] + .055), (.24, .44, p[2] + .055)], .02, 8), BLACK)
        q, n = side(.92, 1.0, -1); 
    if spec.get('sign'): k.add(rbox(roof + [0, .02, .0], (.50, .03, .16), .01), BLACK); k.add(rbox(roof + [0, .105, 0], (.52, .15, .15), .02, taper=(.92, .75)), SIGN)

def turn_z(S): S = S.copy(); T = S.copy(); T[..., 2], T[..., 0] = S[..., 0], -S[..., 2]; T[..., 5], T[..., 3] = S[..., 3], -S[..., 5]; return T

# ------------------------------------------------------------------ the wrap
import cv2
from PIL import Image, ImageDraw, ImageFont
COLORS = {'purple': (.085, .018, .16), 'white': (.80, .80, .78), 'silver': (.44, .46, .48), 'black': (.012, .012, .014), 'maroon': (.20, .012, .020), 'navy': (.016, .035, .105), 'green': (.012, .075, .045), 'red': (.42, .014, .012), 'teal': (.02, .16, .17), 'tan': (.42, .34, .23), 'blue': (.02, .085, .25), 'gold': (.40, .27, .08), 'yellow': (.80, .43, .02), 'gray': (.13, .135, .145), 'champagne': (.36, .31, .25)}

def lines_far(p, lines):
    """How far each point (2D) is from drawn lines."""
    d = np.full(len(p), 9., np.float32)
    for L in lines:
        for a, b in zip(L, L[1:]):
            a, b = np.array(a, np.float32), np.array(b, np.float32); ab = b - a; t = np.clip(((p - a) @ ab) / (ab @ ab + 1e-9), 0, 1); d = np.minimum(d, np.linalg.norm(p - a - t[:, None] * ab, axis=1))
    return d

def round_line(P, r=.045, n=5):
    """A drawn line with its corners rounded."""
    P = [np.array(p, float) for p in P]; out = [P[0]]
    for a, b, c in zip(P, P[1:], P[2:]):
        u, v = a - b, c - b; k = min(r, .45 * np.linalg.norm(u), .45 * np.linalg.norm(v)); p, q = b + u / np.linalg.norm(u) * k, b + v / np.linalg.norm(v) * k; out += [(1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * q for t in np.linspace(0, 1, n)]
    return out + [P[-1]]

def noise(p, scale, seed):
    """Smooth random by place in space, about -1 to 1."""
    r = np.random.default_rng(seed); o = np.zeros(len(p), np.float32)
    for k in range(6): d = r.normal(size=3); d /= np.linalg.norm(d); o += np.sin(p @ (d * scale * (1 + .7 * k)).astype(np.float32) + r.uniform(0, 6.28)) / (1 + .5 * k)
    return o / 2.6

def bake_maps(o, size, ao_samples):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.use_denoising = False; w = bpy.data.worlds.new('w'); sc.world = w; w.light_settings.distance = .35; m = bpy.data.materials.new('m'); m.use_nodes = True; nt = m.node_tree; em = nt.nodes.new('ShaderNodeEmission'); geo = nt.nodes.new('ShaderNodeNewGeometry'); at = nt.nodes.new('ShaderNodeAttribute'); at.attribute_name = 'piece'; tg = nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active = tg; nt.links.new(em.outputs[0], nt.nodes['Material Output'].inputs[0]); o.data.materials.clear(); o.data.materials.append(m); out = {}
    for what, src in (('place', geo.outputs['Position']), ('facing', geo.outputs['Normal']), ('piece', at.outputs['Fac']), ('ao', None)):
        im = bpy.data.images.new('to', size, size, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; tg.image = im
        if src is not None: [nt.links.remove(l) for l in list(em.inputs[0].links)]; nt.links.new(src, em.inputs[0])
        sc.cycles.samples = ao_samples if what == 'ao' else 1; only(o); sc.render.bake.margin = 0 if what == 'piece' else 6; sc.render.bake.margin_type = 'EXTEND'; im.generated_color = (-9, -9, -9, 1); bpy.ops.object.bake(type='AO' if what == 'ao' else 'EMIT', use_clear=what != 'piece', uv_layer='sheet'); a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); out[what] = a.reshape(size, size, 4)[::-1, :, :3].copy(); bpy.data.images.remove(im)
    for k in ('place', 'facing'): v = out[k]; out[k] = np.stack([v[..., 0], v[..., 2], -v[..., 1]], -1)
    out['used'] = out['piece'][..., 0] > -5; return out

def spread(a, used):
    from scipy.ndimage import distance_transform_edt
    _, at = distance_transform_edt(~used, return_indices=True); return a[at[0], at[1]]

def words(text, w, h, bg, fg, size, under=None):
    im = Image.new('RGB', (w, h), bg); d = ImageDraw.Draw(im); f = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf', size); b = d.textbbox((0, 0), text, font=f); d.text(((w - b[2]) / 2, (h - b[3]) / 2 - b[1] / 2 + (6 if under else 0)), text, font=f, fill=fg)
    if under: g = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf', size // 4); b = d.textbbox((0, 0), under, font=g); d.text(((w - b[2]) / 2, 5), under, font=g, fill=(170, 40, 40))
    return np.asarray(im, np.float32) / 255

def stamp(pic, u, v):
    """A picture's color at u, v from 0 to 1 (v up)."""
    h, w = pic.shape[:2]; return pic[np.clip(((1 - v) * h).astype(int), 0, h - 1), np.clip((u * w).astype(int), 0, w - 1)] ** 2.2

def paint_body(spec, M):
    """Every texel painted by where it is on the car: linear color, metal, smooth, height (m), and where the paint shows (for the other colors)."""
    H = M['used'].shape; P = M['place'].reshape(-1, 3).astype(np.float32); N = M['facing'].reshape(-1, 3); K = np.round(M['piece'][..., 0]).reshape(-1).astype(int); n = len(P); X, Y, Z = P.T; ax = np.abs(X); col = np.zeros((n, 3), np.float32); metal, smooth, high = np.zeros(n, np.float32), np.full(n, .5, np.float32), np.zeros(n, np.float32)
    flat = {k: v for k, v in STUFF.items()}
    for k, (c, m, r) in flat.items(): q = K == k; col[q] = c; metal[q] = m; smooth[q] = 1 - r
    sheet = K == PAINT; side_ = sheet & (np.abs(N[:, 0]) > .45); top = sheet & (N[:, 1] > .35); ends = sheet & (np.abs(N[:, 2]) > .35); gap = np.full(n, 9., np.float32); rub = np.full(n, 9., np.float32)
    zy = np.stack([Z, Y], 1); xz = np.stack([Z, ax], 1); xy = np.stack([ax, Y], 1)
    q = side_; gap[q] = np.minimum(gap[q], lines_far(zy[q], [round_line(d + d[:1]) for d in spec['doors']] + [round_line(l, .02) for l in spec['side_lines']]))
    q = top; gap[q] = np.minimum(gap[q], lines_far(xz[q], [round_line(spec['hood']), round_line(spec['trunk'])]))
    # windows sit in black rubber; between the side windows the pillar is black too
    y0_ = min(p[1] for g in spec['side_glass'] for p in g); q = side_ & (Y > y0_ - .05); rub[q] = lines_far(zy[q], [(lambda g: g + g[:1])(soft(g, spec['soft'])) for g in spec['side_glass']])
    q = ends & (Z < 0) if spec['back_lines'] else np.zeros(n, bool); gap[q] = np.minimum(gap[q], lines_far(xy[q], [round_line(l) for l in spec['back_lines']])) if q.any() else gap[q]
    for half, sg in ((spec['front_glass'], 1), (spec['rear_glass'], -1)):
        if not half: continue
        q = sheet & (Z * sg > 0) & (Y > min(y for _, y in half) - .03) & (N[:, 2] * sg > .10); rub[q] = np.minimum(rub[q], lines_far(np.stack([X, Y], 1)[q], [(lambda g: g + g[:1])(soft(both(half), .05))]))
    pil = np.zeros(n, bool); G = spec['side_glass']
    for a, b in zip(G, G[1:]): lo_, hi_ = max(p[0] for p in b), min(p[0] for p in a); pil |= side_ & (Z < hi_ + .02) & (Z > lo_ - .02) & (Y > y0_) & (Y < np.interp((lo_ + hi_) / 2, [0, 1], [0, 1]) * 0 + min(max(p[1] for p in a), max(p[1] for p in b)) + .012)
    is_rub = sheet & ((rub < .016) | pil); col[is_rub] = (.014, .014, .015); smooth[is_rub] = .45; metal[is_rub] = 0
    shoulder = np.clip(1 - gap / .008, 0, 1); high[sheet] -= (shoulder[sheet] ** 1.5) * .0022; crack = sheet & (gap < .0026)
    body = sheet & ~is_rub; shade = np.ones(n, np.float32); shade[sheet] *= 1 - .92 * np.clip((.0034 - gap[sheet]) / .0014, 0, 1); shade[sheet] *= 1 - .25 * np.clip(1 - gap[sheet] / .010, 0, 1); smooth[crack] = .2
    # a cup behind each handle, the keyhole beside it, the drip line along the roof
    for z, y in spec['handles']:
        q = body & (ax > .6); u = np.hypot((Z - z) / .062, (Y - y) / .024); c = q & (u < 1); shade[c] *= .45 + .55 * u[c] ** 3; high[c] -= .006 * (1 - u[c] ** 2)
        r = np.hypot(Z - (z - .10), Y - (y + .002)); c = q & (r < .010); col[c] = (.5, .5, .52); metal[c] = 1; shade[c] = np.where(np.abs(Z[c] - (z - .10)) < .0016, .15, 1); body &= ~c
    # road dust low down, a breath of unevenness in the coat
    low = np.clip((.42 - Y) / .24, 0, 1) * (.6 + .4 * noise(P, 9, 2)); dirt = np.where(body, np.clip(low, 0, 1) * .38, 0)[:, None]; grime = np.array((.085, .072, .058), np.float32); smooth[body] -= .32 * np.clip(low[body], 0, 1); smooth[body] += .015 * noise(P[body], 5, 4)
    # lamps: what one sees through the glass
    q = K == HEAD; am = min(spec['amber'], max(p[0] for p in spec['headlamp'])); hx = [p[0] for p in spec['headlamp']]; hy = [p[1] for p in spec['headlamp']]; cx, cy = (min(hx) + am) / 2, (min(hy) + max(hy)) / 2; w, h = am - min(hx), max(hy) - min(hy); a, b = ax[q], Y[q]; v = .30 + .10 * np.cos(a * 420)
    for ox in (-.24, .24): r = np.hypot(a - (cx + ox * w), (b - cy) * 1.0) / (h * .46); bowl = r < 1; v = np.where(bowl, .92 - .62 * np.abs(np.sin(r * 5.2)) * (1 - r * .3), v); v = np.where((r > .97) & (r < 1.07), .05, v); v = np.where(r < .20, 1., v)
    e = np.minimum(np.minimum(a - min(hx), am - a), np.minimum(b - min(hy), max(hy) - b)); v = np.where(e < .006, .06, v); col[q] = v[:, None] * np.array((.92, .96, 1.)); smooth[q] = .92; metal[q] = .25
    for k, c in ((TAIL, (.42, .006, .010)), (AMBER, (.80, .22, .008)), (REVERSE, (.62, .64, .66))): q = K == k; g_ = .72 + .28 * np.cos(ax[q] * 300) * np.cos(Y[q] * 300); band = 1 - .55 * (np.abs(((Y[q] * 22) % 1) - .5) < .06); col[q] = np.array(c) * (g_ * band)[:, None]; smooth[q] = .92; high[q] += .0004 * np.cos(ax[q] * 300) * np.cos(Y[q] * 300)
    pic = words('4KZ 218', 420, 200, (226, 224, 210), (24, 34, 92), 96, 'EASTSIDE'); q = K == PLATE
    for (c, w, h), sg in ((spec['plate_front'], 1), (spec['plate_rear'], -1)):
        hh = h * 2 if h < .07 else h * 1.75; t = q & (Z * sg > 0); f = t & (N[:, 2] * sg > .5); col[f] = stamp(pic, np.clip((X[f] - c[0]) * sg / w + .5, 0, 1), np.clip((Y[f] - c[1]) / hh + .5, 0, 1)) * .8; smooth[t] = .45
    q = K == UNDER; col[q] = (.010, .010, .010); smooth[q] = .15
    livery(spec, locals())
    ao = np.clip(cv2.GaussianBlur(M['ao'][..., 0], (0, 0), 1.2).reshape(-1) * 1.06, 0, 1); shade = shade * np.where(np.isin(K, (GLASS, HEAD, TAIL, AMBER, REVERSE, BLUE)), 1, .40 + .60 * ao)
    return dict(col=col, metal=metal, smooth=smooth, high=high, body=body, shade=shade, dirt=dirt, grime=grime, shape=H)

def livery(spec, v):
    """What is lettered on it: the cruiser's white doors and roof, the cab's checkers and its lit sign."""
    K, X, Y, Z, N, col, body, side_, zy, smooth, metal = (v[k] for k in ('K', 'X', 'Y', 'Z', 'N', 'col', 'body', 'side_', 'zy', 'smooth', 'metal')); style = spec.get('livery'); white = np.array((.80, .80, .78), np.float32); crease = spec['crease'][3][1]
    if style == 'police':
        d = spec['doors']; z1, z0 = max(p[0] for p in d[0]), min(p[0] for p in d[1]); rail = float(curve(spec['edge'])(0)) - .06; q = body & (np.abs(N[:, 0]) > .45) & (Z < z1) & (Z > z0) & (Y < spec['belt'][2][1] + .02) & (np.array([1] * len(Z), bool)); from matplotlib.path import Path; inside = np.zeros(len(Z), bool); inside[q] = Path(d[0]).contains_points(zy[q]) | Path(d[1]).contains_points(zy[q]); q = (inside | (body & (Y > spec['belt'][2][1] + .03) & (Z < spec['cowl_z'] if 'cowl_z' in spec else (Y > spec['belt'][2][1] + .015) & (Z < spec['hood'][0][0] + .01) & (Z > spec['trunk'][0][0] + .06))))
        col[q] = white; body &= ~q; pic = words('POLICE', 900, 200, (0, 0, 0), (255, 255, 255), 190)
        for sg in (1, -1):
            t = inside & (X * sg > 0); u = (Z[t] - (z0 + z1) / 2 - .02) * -sg / 1.30 + .5; w = (Y[t] - (crease + .10)) / .22 + .5; m = (u > 0) & (u < 1) & (w > 0) & (w < 1); i = np.nonzero(t)[0][m]; on_ = stamp(pic, u[m], w[m])[:, 0] > .3; col[i[on_]] = (.012, .025, .10)
    if style == 'taxi':
        y = crease + .015; q = body & side_ & (np.abs(Y - y) < .040) & (Z < spec['front'] - spec['wheel_r'] - .06) & (Z > spec['rear'] + spec['wheel_r'] + .06); c = (np.floor(Z[q] / .040) + np.floor((Y[q] - y + .040) / .040)) % 2 > .5; i = np.nonzero(q)[0]; col[i] = np.where(c[:, None], .015, .78); body[i] = False; pic = words('EASTSIDE CAB', 900, 130, (0, 0, 0), (255, 255, 255), 120)
        for sg in (1, -1):
            t = side_ & body & (X * sg > 0); u = (Z[t] + .05) * -sg / 1.15 + .5; w = (Y[t] - (crease + .135)) / .125 + .5; m = (u > 0) & (u < 1) & (w > 0) & (w < 1); i = np.nonzero(t)[0][m]; on_ = stamp(pic, u[m], w[m])[:, 0] > .3; col[i[on_]] = (.015, .015, .015); body[i[on_]] = False
    q = K == SIGN
    if q.any():
        pic = words('TAXI', 420, 120, (250, 236, 190), (20, 20, 20), 104); yc = (Y[q].min() + Y[q].max()) / 2; hh = np.ptp(Y[q]); zc_ = (Z[q].min() + Z[q].max()) / 2; f = np.abs(N[q, 2]) > .6; i = np.nonzero(q)[0][f]; sg = np.sign(Z[i] - zc_); col[i] = stamp(pic, np.clip(X[i] * sg / .52 + .5, 0, 1), np.clip((Y[i] - yc) / hh + .5, 0, 1))

def colored(W, paint, pearl=.0):
    c = np.where(W['body'][:, None], np.array(paint, np.float32), W['col']) * W['shade'][:, None]; c = c * (1 - W['dirt']) + W['grime'] * W['dirt'] * (.5 + .5 * W['shade'][:, None]); return c.reshape(*W['shape'], 3)

def bumps(high, M):
    """The height drawn into a normal map: how it changes from texel to texel, over how far those are apart on the car."""
    h = high.reshape(M['used'].shape).astype(np.float32); p = M['place']; out = []
    for ax_ in (1, 0):
        dh = np.roll(h, -1, ax_) - np.roll(h, 1, ax_); d = np.linalg.norm(np.roll(p, -1, ax_) - np.roll(p, 1, ax_), axis=2); med = np.median(d[M['used']]); out.append(np.where((d > med * .3) & (d < med * 3), dh / np.maximum(d, 1e-6), 0))
    n = np.stack([-out[0], out[1], np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=2, keepdims=True); n[~M['used']] = (0, 0, 1); return n

def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-7) ** (1 / 2.4) - .055)
to8 = lambda a: np.clip(a * 255 + .5, 0, 255).astype(np.uint8)
SIZE, FINE = 2048, 4096

def facing(G, T, H, HT):
    """The slim model G faces the way the full one H does at the same place: slimming loses the directions."""
    G = G.copy(); f = np.cross(G[:, 1, :3] - G[:, 0, :3], G[:, 2, :3] - G[:, 0, :3]); f /= np.linalg.norm(f, axis=1, keepdims=True) + 1e-12
    for t in np.unique(T):
        h = H[HT == t]; X = h.reshape(-1, 8); tree = BVHTree.FromPolygons([Vector(p) for p in X[:, :3]], np.arange(len(X)).reshape(-1, 3).tolist())
        for i in np.nonzero(T == t)[0]:
            c = G[i, :, :3].mean(0)
            for j in range(3):
                q, _, k, _ = tree.find_nearest(Vector(G[i, j, :3] * .94 + c * .06))
                if k is None: continue
                a, b, d = h[k, :, :3]; u, v = b - a, d - a; w = np.array(q) - a; uu, uv, vv, wu, wv = u @ u, u @ v, v @ v, w @ u, w @ v; D = uu * vv - uv * uv
                if D < 1e-16: n = h[k, 0, 3:6]
                else: y, z = (vv * wu - uv * wv) / D, (uu * wv - uv * wu) / D; n = h[k, 0, 3:6] * (1 - y - z) + h[k, 1, 3:6] * y + h[k, 2, 3:6] * z
                n = n / (np.linalg.norm(n) + 1e-12); G[i, j, 3:6] = n if n @ f[i] > .2 else f[i]
    return G

def weld(S):
    """Corners at one place that face nearly one way share one direction, so the file keeps them once."""
    X = S.reshape(-1, 8).copy(); X[:, 3:6] /= np.linalg.norm(X[:, 3:6], axis=1, keepdims=True) + 1e-12; _, g = np.unique(np.round(np.c_[X[:, :3] * 1e4, X[:, 6:8] * 2e4]), axis=0, return_inverse=True); g = g.reshape(-1); o = np.argsort(g, kind='stable'); cuts = np.nonzero(np.diff(g[o]))[0] + 1
    for ix in np.split(o, cuts):
        left = list(ix)
        while left:
            n = X[left[0], 3:6]; same = [i for i in left if X[i, 3:6] @ n > .93]; m = X[same, 3:6].sum(0); X[same, 3:6] = m / np.linalg.norm(m); X[same, :3] = X[same[0], :3]; X[same, 6:8] = X[same[0], 6:8]; left = [i for i in left if i not in same]
    return X.reshape(-1, 3, 8)

def back_wall(spec, S):
    """The back of the front wheel's well kept ahead of the door."""
    S = S.copy(); z = spec['front'] - spec['wheel_r'] - .0535; q = (S[..., 5] > .4) & (S[..., 2] < z) & (S[..., 2] > z - .036) & (S[..., 1] < 1.); S[..., 2][q] = z; return S

def needles(S):
    """Triangles thinner than a hair lie in whatever is beside them: the same way of facing and the same place in the picture. On their own they were bright and dark specks."""
    S = S.copy(); P = S[:, :, :3]; mid = np.abs(P[:, :, 0]) < 1e-4; q = mid & (np.abs(S[:, :, 3]) < .5); S[..., 3][q] = 0; S[:, :, 3:6] /= np.linalg.norm(S[:, :, 3:6], axis=2, keepdims=True) + 1e-12
    e = np.roll(P, -1, 1) - P; L = np.linalg.norm(e, axis=2); area = np.linalg.norm(np.cross(e[:, 0], e[:, 1]), axis=1); f = np.cross(e[:, 0], e[:, 1]) / (area[:, None] + 1e-15); high = area / (L.max(1) + 1e-12); bad = high < .0015; done = ~bad; k = np.round(P * 1e4).astype(np.int64); at = {}
    for i in range(len(S)):
        for j in range(3): at.setdefault(tuple(sorted((tuple(k[i, j]), tuple(k[i, (j + 1) % 3])))), []).append(i)
    for _ in range(6):
        new = []
        for i in np.nonzero(~done)[0]:
            for j in np.argsort(-L[i]):
                near = [m for m in at[tuple(sorted((tuple(k[i, j]), tuple(k[i, (j + 1) % 3]))))] if m != i and done[m] and abs(f[m] @ S[i, :, 3:6].mean(0)) > .5]
                if not near: continue
                m = near[0]; a, b, c = P[m]; u, v = b - a, c - a; uu, uv, vv = u @ u, u @ v, v @ v; D = uu * vv - uv * uv
                if D < 1e-18: continue
                for t in range(3): w = P[i, t] - a; y, z = (vv * (w @ u) - uv * (w @ v)) / D, (uu * (w @ v) - uv * (w @ u)) / D; n = S[m, 0, 3:8] * (1 - y - z) + S[m, 1, 3:8] * y + S[m, 2, 3:8] * z; S[i, t, 3:6] = n[:3] / (np.linalg.norm(n[:3]) + 1e-12); S[i, t, 6:8] = n[3:]
                f[i] = f[m]; new.append(i); break
        done[new] = True
        if not new: break
    return S

def dark(B):
    """All the glass is one dark tint: every pane reads the same quiet spot in the middle of the widest one, away from any paint."""
    if not len(B): return B
    m = np.zeros((1024, 1024), np.uint8); [cv2.fillConvexPoly(m, np.round(t * 1024).astype(np.int32), 1) for t in B[:, :, 6:8]]; d = cv2.distanceTransform(np.pad(m, 1), cv2.DIST_L2, 5)[1:-1, 1:-1]; y, x = np.unravel_index(d.argmax(), d.shape); r = d.max() / 1024 * .55
    B = B.copy(); X = B[:, :, :3].reshape(-1, 3); q = np.stack([X[:, 2] + .31 * X[:, 0], X[:, 1] * 1.7 + .23 * X[:, 0]], 1); c = (q.max(0) + q.min(0)) / 2; q = (q - c) / np.abs(q - c).max() * r * .7; B[:, :, 6:8] = (q + [(x + .5) / 1024, (y + .5) / 1024]).reshape(-1, 3, 2); return B

def clean(nodes):
    """Body and glass looked at as one sheet, then welded."""
    A, B = nodes[0][3], nodes[1][3]; both_ = needles(np.concatenate([A, B])); A, B = both_[:len(A)], dark(both_[len(A):]); return [(n, at, m, weld(q)) for (n, at, m, _), q in zip(nodes, [A, B] + [n[3] for n in nodes[2:]])]

def repack(path):
    """A car already written, welded again."""
    import json, struct
    d = open(path, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]; mats = ['body', 'glass', 'wheel']; get = lambda i: (lambda a: np.frombuffer(b, {5126: '<f4', 5123: '<u2'}[a['componentType']], a['count'] * {'VEC3': 3, 'VEC2': 2, 'SCALAR': 1}[a['type']], j['bufferViews'][a['bufferView']]['byteOffset']).reshape(a['count'], -1))(j['accessors'][i]); nodes = []
    for q in j['nodes']:
        if 'mesh' not in q: continue
        r = j['meshes'][q['mesh']]['primitives'][0]; A = r['attributes']; V = np.concatenate([get(A['POSITION']), get(A['NORMAL']), get(A['TEXCOORD_0'])], 1).astype(float); X = V[get(r['indices']).reshape(-1)].reshape(-1, 3, 8); X = back_wall(CARS[os.path.basename(path)[:-4]], X) if r['material'] == 0 else X; nodes.append((q['name'], q.get('translation'), mats[r['material']], X))
    write(path, clean(nodes)); print(path, os.path.getsize(path))

def finish(kind, out, colors):
    """The whole car to files: the pictures, and the model near and far."""
    bpy.ops.wm.read_factory_settings(use_empty=True); spec, k = build(kind); S, K = k.all(); W, WK = wheel(spec['wheel_r'], spec['tire_w'], spec.get('rim', 'alloy')); bpy.ops.wm.read_factory_settings(use_empty=True)
    o = obj('body', S, K); wo = obj('wheel', W, WK)
    for x in (o, wo): x.data.uv_layers.active = x.data.uv_layers['sheet']; only(x); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.001, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')
    A = np.empty(len(o.data.polygons), np.int32); o.data.attributes['piece'].data.foreach_get('value', A); NY = np.array([p.normal.z for p in o.data.polygons]); CY = np.array([p.center.z for p in o.data.polygons]); hid = ((A == UNDER) | ((A == PAINT) & (NY < -.6) & (CY < .3))).astype(float)
    pack(o, hid, .0016); pack(wo, np.zeros(len(wo.data.polygons)), .004); wo.hide_render = True; M = bake_maps(o, SIZE, 48); wo.hide_render = False; o.hide_render = True; Q = bake_maps(wo, 1024, 48); J = [cv2.IMWRITE_JPEG_QUALITY, 93]; os.makedirs(out, exist_ok=True)
    paint = paint_body(spec, M); fill = lambda a: spread(a, M['used'])
    for name, c in colors.items(): cv2.imwrite(f"{out}/{kind}_body{'_' + name if name else ''}.jpg", to8(srgb(fill(colored(paint, c))))[..., ::-1], J)
    n = fill(bumps(paint['high'], M)); cv2.imwrite(f'{out}/{kind}_normal.jpg', to8(n * .5 + .5)[..., ::-1], [cv2.IMWRITE_JPEG_QUALITY, 95]); g = lambda a, sz: cv2.resize(fill(a.reshape(M['used'].shape)), (sz, sz), interpolation=cv2.INTER_AREA); z = np.zeros((1024, 1024), np.uint8); cv2.imwrite(f'{out}/{kind}_gloss.png', np.dstack([z, z, to8(g(paint['metal'], 1024) * .9), to8(np.clip(g(paint['smooth'], 1024), 0, .95))]), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    # the wheel: rubber gray at the shoulder with a ring of raised letters, the metal with brake dust in its corners
    k = np.round(Q['piece'][..., 0]).astype(int); p = Q['place']; r = np.hypot(p[..., 1], p[..., 2]); an = np.arctan2(p[..., 1], p[..., 2]); c = np.zeros((*k.shape, 3), np.float32); me, sm = np.zeros(k.shape, np.float32), np.full(k.shape, .2, np.float32)
    for q, (cc, m_, ro) in STUFF.items(): c[k == q] = cc; me[k == q] = m_; sm[k == q] = 1 - ro
    R = spec['wheel_r']; t = (k == RUBBER); wear = np.clip((r / R - .97) / .03, 0, 1); c[t] = (.020 + .022 * wear[t] + .006 * (np.sin(an[t] * 40) * (np.abs(r[t] / R - .83) < .035) > .2))[:, None]; tread = t & (r > R * .985); c[tread] *= np.where(np.sin(an[tread] * 88 + p[..., 0][tread] * 60) > .35, .45, 1)[:, None]
    ao = np.clip(cv2.GaussianBlur(Q['ao'][..., 0], (0, 0), 1.) * 1.08, 0, 1); dust = (k == STEEL) * (1 - ao); c = c * (.30 + .70 * ao)[..., None]; c = c * (1 - .5 * dust[..., None]) + np.array((.06, .05, .04)) * .5 * dust[..., None]; sm -= .3 * dust; fw = lambda a: spread(a, Q['used'])
    cv2.imwrite(f'{out}/{kind}_wheel.jpg', to8(srgb(fw(c)))[..., ::-1], J); d5 = lambda a: cv2.resize(fw(a), (512, 512), interpolation=cv2.INTER_AREA); z = np.zeros((512, 512), np.uint8); cv2.imwrite(f'{out}/{kind}_wheel_gloss.png', np.dstack([z, z, to8(d5(me) * .85), to8(np.clip(d5(sm), 0, .85))]), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    os.makedirs(f'{out}/LOD1', exist_ok=True)
    for lod, (br, wr) in enumerate(((spec.get('keep', .72), .44), (.16, .11))):
        b = fewer(o, f'b{lod}', br); w_ = fewer(wo, f'w{lod}', wr); G, T = soup(b); G = facing(G, T, *soup(o)); V, VT = soup(w_); V = facing(V, VT, *soup(wo)); nodes = [('body', None, 'body', G[T != GLASS]), ('glass', None, 'glass', G[T == GLASS])]
        for zw, a in ((spec['front'], 'f'), (spec['rear'], 'r')):
            for sg, l in ((1, 'l'), (-1, 'r')):
                q = V.copy()
                if sg < 0: q[:, :, [0, 3]] *= -1; q = q[:, ::-1]
                nodes.append((f'wheel_{a}{l}', (sg * spec['track'], spec['wheel_r'], zw), 'wheel', q))
        path = f"{out}/{'LOD1/' if lod else ''}{kind}.glb"; nodes[0] = (*nodes[0][:3], back_wall(spec, nodes[0][3])); write(path, clean(nodes)); print(path, 'faces', [len(n[3]) for n in nodes][:3], os.path.getsize(path), flush=True)

STUFF = {PAINT: ((.55, .56, .58), .15, .22), GLASS: ((.012, .016, .018), 0, .05), BLACK: ((.018, .018, .02), 0, .5), CHROME: ((.75, .76, .78), 1, .12), HEAD: ((.75, .78, .8), .5, .08), TAIL: ((.35, .008, .01), 0, .1), AMBER: ((.75, .25, .01), 0, .1), GRILLE: ((.03, .03, .032), 0, .4), PLATE: ((.7, .7, .66), 0, .4), MIRROR: ((.6, .65, .7), 1, .02), UNDER: ((.012, .012, .012), 0, .9), REVERSE: ((.8, .82, .84), .3, .1), STEEL: ((.55, .56, .57), .9, .28), RUBBER: ((.022, .022, .022), 0, .85), DISC: ((.10, .10, .10), .6, .5), BLUE: ((.01, .05, .55), 0, .08), SIGN: ((.85, .82, .70), 0, .3)}
VIEWS = [((3.7, 1.7, 5.9), (0, .7, .15)), ((-3.7, 1.9, -5.9), (0, .7, -.15)), ((9.6, 1.2, 0), (0, .75, 0))]

if __name__ == '__main__':
    kind, out = sys.argv[1], sys.argv[2]
    if kind == 'repack': [repack(p) for p in sys.argv[2:]]; sys.exit()
    if 'look' not in sys.argv: finish(kind, out, {'' if i == 0 else c: COLORS[c] for i, c in enumerate(CARS[kind]['colors'].split(','))}); sys.exit()
    spec, k = build(kind); S, K = k.all(); W, WK = wheel(spec['wheel_r'], spec['tire_w'], spec['rim']); print(kind, 'body', len(S), 'wheel', len(W))
    if 'look' in sys.argv:
        for zw in (spec['front'], spec['rear']):
            for sg in (1, -1):
                w = W.copy(); 
                if sg < 0: w[:, :, [0, 3]] *= -1; w = w[:, ::-1]
                S = np.concatenate([S, shift(w, (sg * spec['track'], spec['wheel_r'], zw))]); K = np.concatenate([K, WK])
        look(None, out, kind + '-raw', view=VIEWS, parts={('body' if q == PAINT else f'm{q}'): (S[K == q], *STUFF[q]) for q in np.unique(K)})
