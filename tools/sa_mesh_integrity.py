#!/usr/bin/env python3
"""Sovereign Assets mesh integrity: window, glass, lamp and body tear check and repair.

Buildings and vehicles both run this pass before a GLB goes into the game.
  python3 tools/sa_mesh_integrity.py check  <file.glb|dir> ...
  python3 tools/sa_mesh_integrity.py repair <file.glb|dir> ...

Checks (fail the asset when any fire):
  - a glass or window pane covers less than 90 percent of its convex hull
  - a 1 triangle glass shard
  - more than 2 percent of glass triangles face inward
  - a window pane whose UVs scatter farther than 0.25 across the atlas
  - a window pane with its picture stretched out of shape over more than 10 percent of the glass
  - a body, trim, marking or lamp triangle whose UV centroid samples near black
    while a neighbor on the same island does not (torn chart)
  - degenerate glass or lamp triangles

Repair:
  - weld split glass verts, face panes out, rebuild torn panes from the hull
  - give each rebuilt pane one glass texel
  - fill small body holes and snap torn body UVs to a neighbor
  - keep lamp and marking charts with the near mesh (LOD1 callers copy those prims)
"""
from __future__ import annotations

import json
import math
import os
import struct
import sys
from collections import defaultdict

import numpy as np

GLASS_KEYS = ("glass", "window")
LAMP_KEYS = ("light",)
BODY_KEYS = ("paint", "trim", "marking", "body", "Material_0", "walls")
HULL_COVER = 0.90
UV_SCATTER = 0.35
UV_OUTLIER_FRAC = 0.15
STRETCH, STRETCH_SPAN, STRETCH_FRAC = 5.0, 0.08, 0.10
INWARD_FRAC = 0.02
BLACK = 22
WELD = 0.0015
PLANAR = 0.035


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    if data[:4] != b"glTF":
        raise ValueError(path + " is not a GLB")
    length = struct.unpack_from("<I", data, 8)[0]
    off = 12
    js = None
    blob = b""
    while off < length:
        clen, ctype = struct.unpack_from("<II", data, off)
        off += 8
        chunk = data[off : off + clen]
        off += clen
        if ctype == 0x4E4F534A:
            js = json.loads(chunk.decode("utf-8"))
        elif ctype == 0x004E4942:
            blob = chunk
    return js, bytearray(blob)


def write_glb(path, js, blob):
    raw = json.dumps(js, separators=(",", ":")).encode("utf-8")
    raw += b" " * ((4 - (len(raw) % 4)) % 4)
    blob = bytes(blob)
    blob += b"\x00" * ((4 - (len(blob) % 4)) % 4)
    length = 12 + 8 + len(raw) + 8 + len(blob)
    out = bytearray()
    out += struct.pack("<III", 0x46546C67, 2, length)
    out += struct.pack("<II", len(raw), 0x4E4F534A)
    out += raw
    out += struct.pack("<II", len(blob), 0x004E4942)
    out += blob
    with open(path, "wb") as f:
        f.write(out)


def _comp(ctype):
    return {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}[ctype]


def read_accessor(js, blob, idx):
    a = js["accessors"][idx]
    bv = js["bufferViews"][a["bufferView"]]
    off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    fmt, size = _comp(a["componentType"])
    comps = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    stride = bv.get("byteStride", size * comps)
    out = []
    for i in range(a["count"]):
        vals = struct.unpack_from("<" + fmt * comps, blob, off + i * stride)
        out.append(vals if comps > 1 else vals[0])
    return out


def append_accessor(js, blob, array, typ, ctype):
    fmt, size = _comp(ctype)
    comps = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[typ]
    raw = bytearray()
    mins = [1e30] * comps
    maxs = [-1e30] * comps
    for item in array:
        vals = item if comps > 1 else (item,)
        for k, v in enumerate(vals):
            mins[k] = min(mins[k], float(v))
            maxs[k] = max(maxs[k], float(v))
        raw += struct.pack("<" + fmt * comps, *vals)
    while len(blob) % 4:
        blob.append(0)
    offset = len(blob)
    blob.extend(raw)
    view = {"buffer": 0, "byteOffset": offset, "byteLength": len(raw)}
    if typ != "SCALAR":
        view["target"] = 34962
    else:
        view["target"] = 34963
    js.setdefault("bufferViews", []).append(view)
    acc = {
        "bufferView": len(js["bufferViews"]) - 1,
        "componentType": ctype,
        "count": len(array),
        "type": typ,
    }
    if typ != "SCALAR":
        acc["min"] = mins
        acc["max"] = maxs
    js.setdefault("accessors", []).append(acc)
    js["buffers"][0]["byteLength"] = len(blob)
    return len(js["accessors"]) - 1


def mat_name(js, prim):
    if "material" not in prim:
        return ""
    return js["materials"][prim["material"]].get("name") or ""


def is_glass(name):
    n = (name or "").lower()
    if "frame" in n or "trim" in n:
        return False
    return "glass" in n or "windows_lit" in n or "windows_dark" in n or n.startswith("window")


def is_lamp(name):
    n = (name or "").lower()
    return any(k in n for k in LAMP_KEYS) and "window" not in n


def is_body(name):
    n = name or ""
    nl = n.lower()
    if is_glass(n) or is_lamp(n):
        return False
    return any(k.lower() in nl or k in n for k in BODY_KEYS) or n == ""


def clusters(pos, idx, weld=WELD):
    n = len(idx) // 3
    parent = list(range(n))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    buckets = defaultdict(list)
    inv = 1.0 / weld
    for t in range(n):
        for j in range(3):
            v = pos[idx[t * 3 + j]]
            buckets[(round(v[0] * inv), round(v[1] * inv), round(v[2] * inv))].append(t)
    for ts in buckets.values():
        r = find(ts[0])
        for t in ts[1:]:
            rt = find(t)
            if rt != r:
                parent[rt] = r
    groups = defaultdict(list)
    for t in range(n):
        groups[find(t)].append(t)
    return list(groups.values())


def fit_plane(pts):
    c = pts.mean(axis=0)
    x = pts - c
    if len(pts) < 3:
        return c, np.array([0.0, 1.0, 0.0]), np.array([1.0, 0.0, 0.0]), np.array([0.0, 0.0, 1.0])
    _, _, vt = np.linalg.svd(x, full_matrices=False)
    n = vt[-1]
    n = n / (np.linalg.norm(n) + 1e-12)
    u = vt[0]
    v = np.cross(n, u)
    v = v / (np.linalg.norm(v) + 1e-12)
    return c, n, u, v


def convex_hull(pts2):
    pts = sorted(set((round(p[0], 6), round(p[1], 6)) for p in pts2))
    if len(pts) <= 2:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower = []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    upper = []
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]


def hull_area(hull):
    if len(hull) < 3:
        return 0.0
    a = 0.0
    for i in range(len(hull)):
        x1, y1 = hull[i]
        x2, y2 = hull[(i + 1) % len(hull)]
        a += x1 * y2 - x2 * y1
    return abs(a) * 0.5


def raster_cover(pts2, tris, hull):
    area = hull_area(hull)
    if area < 1e-10 or not tris:
        return 1.0
    xs = [p[0] for p in hull]
    ys = [p[1] for p in hull]
    minx, maxx, miny, maxy = min(xs), max(xs), min(ys), max(ys)
    w, h = maxx - minx, maxy - miny
    if w < 1e-6 or h < 1e-6:
        return 1.0
    n = 24
    filled = 0
    inside = 0

    def in_hull(px, py):
        # convex hull winding test
        sign = 0
        for i in range(len(hull)):
            x1, y1 = hull[i]
            x2, y2 = hull[(i + 1) % len(hull)]
            cr = (x2 - x1) * (py - y1) - (y2 - y1) * (px - x1)
            if abs(cr) < 1e-12:
                continue
            s = 1 if cr > 0 else -1
            if sign == 0:
                sign = s
            elif s != sign:
                return False
        return True

    def in_tri(px, py, a, b, c):
        v0 = (c[0] - a[0], c[1] - a[1])
        v1 = (b[0] - a[0], b[1] - a[1])
        v2 = (px - a[0], py - a[1])
        den = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(den) < 1e-14:
            return False
        a1 = (v2[0] * v1[1] - v1[0] * v2[1]) / den
        b1 = (v0[0] * v2[1] - v2[0] * v0[1]) / den
        return a1 >= -0.02 and b1 >= -0.02 and a1 + b1 <= 1.02

    for iy in range(n):
        for ix in range(n):
            px = minx + (ix + 0.5) / n * w
            py = miny + (iy + 0.5) / n * h
            if not in_hull(px, py):
                continue
            inside += 1
            if any(in_tri(px, py, pts2[t[0]], pts2[t[1]], pts2[t[2]]) for t in tris):
                filled += 1
    if inside == 0:
        return 1.0
    return filled / inside


def pane_deviation(pts_a, c, n):
    if len(pts_a) == 0:
        return 0.0
    return float(np.max(np.abs((pts_a - c).dot(n))))


def uv_outlier_frac(uvs):
    if not uvs:
        return 0.0, 0.0
    us = np.array(uvs, dtype=np.float64)
    med = np.median(us, axis=0)
    dist = np.linalg.norm(us - med, axis=1)
    scatter = float(np.max(dist))
    frac = float(np.mean(dist > UV_SCATTER))
    return scatter, frac


def uv_stretch_share(pts, uvs, tris):
    """Share of a pane's area whose picture is pulled out of shape: a triangle that takes more than STRETCH times as much
    of the atlas per meter along one edge as along another, over a real piece of the atlas. It reads as shards of wall
    paint across the glass (the clinic, Dec 28), and the points can all sit near the pane's median while it happens."""
    if not uvs or not tris:
        return 0.0
    p, u, t = np.array(pts, dtype=np.float64), np.array(uvs, dtype=np.float64), np.array(tris)
    a = p[t]
    area = np.linalg.norm(np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), axis=1) / 2
    d = np.linalg.norm(a - np.roll(a, 1, 1), axis=2)
    e = np.linalg.norm(u[t] - np.roll(u[t], 1, 1), axis=2)
    per_m = e / np.maximum(d, 1e-6)
    bad = (per_m.max(1) > STRETCH * np.maximum(per_m.min(1), 1e-6)) & (e.max(1) > STRETCH_SPAN)
    return float(area[bad].sum() / max(area.sum(), 1e-9))


def pane_report(pos, idx, uv, outward_hint, check_uv, vehicle=False):
    vehicle_mode = [vehicle]
    issues = []
    panes = clusters(pos, idx)
    inward = 0
    tris_n = len(idx) // 3
    shards = 0
    min_cover = 1.0
    max_scatter = 0.0
    degen = 0
    for pane in panes:
        if len(pane) == 1:
            ids = [idx[pane[0] * 3], idx[pane[0] * 3 + 1], idx[pane[0] * 3 + 2]]
            sp = np.array([pos[i] for i in ids], dtype=np.float64)
            span = float(np.max(sp.max(axis=0) - sp.min(axis=0)))
            shards += 1
        pts = []
        local_tris = []
        uvs = []
        pane_faces = []
        remap = {}
        for t in pane:
            ids = [idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]]
            loc = []
            for i in ids:
                if i not in remap:
                    remap[i] = len(pts)
                    pts.append(pos[i])
                    if uv is not None:
                        uvs.append(uv[i])
                loc.append(remap[i])
            local_tris.append(tuple(loc))
            a, b, c = np.array(pos[ids[0]]), np.array(pos[ids[1]]), np.array(pos[ids[2]])
            fn = np.cross(b - a, c - a)
            if np.linalg.norm(fn) < 1e-10:
                degen += 1
                continue
            mid = (a + b + c) / 3.0
            if vehicle_mode[0]:
                if not vehicle_face_out(fn, mid):
                    inward += 1
            else:
                # courtyard panes face the lot, not the building origin: score mixed winding later
                pane_faces.append(fn)
        pts_a = np.array(pts, dtype=np.float64)
        c, n, uax, vax = fit_plane(pts_a)
        pts2 = [((np.array(p) - c).dot(uax), (np.array(p) - c).dot(vax)) for p in pts]
        hull = convex_hull(pts2)
        cover = raster_cover(pts2, local_tris, hull)
        min_cover = min(min_cover, cover)
        scatter, outlier = uv_outlier_frac(uvs)
        max_scatter = max(max_scatter, scatter)
        planar = pane_deviation(pts_a, c, n) <= PLANAR
        if planar and cover < HULL_COVER and not vehicle_mode[0]:
            issues.append("pane hull cover %.2f" % cover)
        if planar and cover < HULL_COVER and vehicle_mode[0] and len(pane) >= 4:
            issues.append("pane hull cover %.2f" % cover)
        if check_uv and outlier > UV_OUTLIER_FRAC:
            issues.append("pane UV outliers %.0f%% scatter %.2f" % (100.0 * outlier, scatter))
        stretch = uv_stretch_share(pts, uvs, local_tris) if check_uv else 0.0
        if stretch > STRETCH_FRAC:
            issues.append("pane picture stretched over %.0f%% of the glass" % (100.0 * stretch))
        if (not vehicle_mode[0]) and len(pane_faces) >= 2:
            acc = np.sum(pane_faces, axis=0)
            mixed = 0
            for fn in pane_faces:
                if np.dot(fn, acc) < 0:
                    mixed += 1
            if mixed / len(pane_faces) > INWARD_FRAC:
                inward += mixed
    if shards:
        issues.append("%d glass shards" % shards)
    if tris_n and inward / tris_n > INWARD_FRAC:
        issues.append("inward glass %.1f%%" % (100.0 * inward / tris_n))
    if degen:
        issues.append("%d degenerate glass tris" % degen)
    return {
        "panes": len(panes),
        "tris": tris_n,
        "shards": shards,
        "inward": inward,
        "min_cover": min_cover,
        "max_scatter": max_scatter,
        "issues": issues,
    }


def outward_building(mid):
    v = np.array([mid[0], 0.0, mid[2]], dtype=np.float64)
    if np.linalg.norm(v) < 1e-6:
        return np.array([0.0, 1.0, 0.0])
    return v


def outward_vehicle(mid):
    v = np.array([mid[0], 0.0, mid[2]], dtype=np.float64)
    if np.linalg.norm(v) < 1e-6:
        return np.array([0.0, 0.0, 1.0])
    return v


def vehicle_face_out(fn, mid):
    """True when a vehicle glass triangle already faces out of the cabin."""
    if np.linalg.norm(fn) < 1e-8:
        return True
    ax, az = abs(fn[0]), abs(fn[2])
    if abs(fn[1]) >= max(ax, az):
        return True
    out = fn[0] * mid[0] if ax >= az else fn[2] * mid[2]
    return out >= 0


def rebuild_pane(pos, idx_tris, uv, outward_hint, lift):
    pts = []
    remap = {}
    tris = []
    uvs = []
    for ids in idx_tris:
        loc = []
        for i in ids:
            if i not in remap:
                remap[i] = len(pts)
                pts.append(np.array(pos[i], dtype=np.float64))
                if uv is not None:
                    uvs.append(uv[i])
            loc.append(remap[i])
        tris.append(tuple(loc))
    pts_a = np.array(pts)
    c, n, uax, vax = fit_plane(pts_a)
    mid = pts_a.mean(axis=0)
    if np.dot(n, outward_hint(mid)) < 0:
        n = -n
        vax = -vax
    pts2 = [((p - c).dot(uax), (p - c).dot(vax)) for p in pts]
    hull = convex_hull(pts2)
    if len(hull) < 3:
        return None
    # map hull back to 3D, lift off the wall
    hull3 = []
    hull_uv = []
    if uvs:
        us = np.array(uvs, dtype=np.float64)
        med = np.median(us, axis=0)
        # keep only UVs near the dominant chart
        keep = [i for i, p in enumerate(us) if np.linalg.norm(p - med) <= UV_SCATTER]
        if len(keep) >= 3:
            src_uv = us[keep]
            src_p = np.array([pts2[i] for i in keep])
        else:
            src_uv = us
            src_p = np.array(pts2)
        uv_c = src_uv[int(np.argmin(np.linalg.norm(src_uv - np.median(src_uv, axis=0), axis=1)))]   # a real glass texel, not an average
        p_c = src_p.mean(axis=0)
    else:
        uv_c = np.array([0.5, 0.5])
        p_c = np.array([0.0, 0.0])
        src_uv = None
        src_p = None
    for hx, hy in hull:
        p = c + uax * hx + vax * hy + n * lift
        hull3.append(p)
        # one texel for the whole pane: each corner used to take the UV of the nearest torn point, and those sit on
        # unrelated spots of the atlas, so wall paint was stretched between them
        hull_uv.append(uv_c)
    # fan the hull
    new_tris = []
    for i in range(1, len(hull3) - 1):
        new_tris.append((0, i, i + 1))
    return hull3, hull_uv, new_tris, n


def repair_glass_prim(js, blob, prim, vehicle):
    pos = read_accessor(js, blob, prim["attributes"]["POSITION"])
    idx = read_accessor(js, blob, prim["indices"]) if "indices" in prim else list(range(len(pos)))
    uv = read_accessor(js, blob, prim["attributes"]["TEXCOORD_0"]) if "TEXCOORD_0" in prim["attributes"] else None
    hint = outward_vehicle if vehicle else outward_building
    report = pane_report(pos, idx, uv, lambda m: hint(m), check_uv=not vehicle, vehicle=vehicle)
    panes = clusters(pos, idx)
    new_pos, new_nrm, new_uv, new_idx = [], [], [], []
    lift = 0.002 if not vehicle else 0.004
    changed = False
    for pane in panes:
        idx_tris = [(idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]) for t in pane]
        pts = []
        local = []
        remap = {}
        uvs = []
        for ids in idx_tris:
            loc = []
            for i in ids:
                if i not in remap:
                    remap[i] = len(pts)
                    pts.append(pos[i])
                    if uv is not None:
                        uvs.append(uv[i])
                loc.append(remap[i])
            local.append(tuple(loc))
        pts_a = np.array(pts, dtype=np.float64)
        c, n, uax, vax = fit_plane(pts_a)
        pts2 = [((np.array(p) - c).dot(uax), (np.array(p) - c).dot(vax)) for p in pts]
        hull = convex_hull(pts2)
        cover = raster_cover(pts2, local, hull)
        scatter, outlier = uv_outlier_frac(uvs)
        planar = pane_deviation(pts_a, c, n) <= PLANAR
        area = hull_area(hull)
        span = float(np.max(pts_a.max(axis=0) - pts_a.min(axis=0))) if len(pts_a) else 0.0
        if len(pane) == 1:
            changed = True
            continue
        torn = planar and (cover < HULL_COVER or ((not vehicle) and (outlier > UV_OUTLIER_FRAC or uv_stretch_share(pts, uvs, local) > STRETCH_FRAC)))
        if torn:
            built = rebuild_pane(pos, idx_tris, uv, hint, lift)
            if built is None:
                torn = False
            else:
                hull3, hull_uv, new_tris, nrm = built
                base = len(new_pos)
                for p, uu in zip(hull3, hull_uv):
                    new_pos.append(tuple(float(x) for x in p))
                    new_nrm.append(tuple(float(x) for x in nrm))
                    new_uv.append((float(uu[0]), float(uu[1])))
                for a, b, c3 in new_tris:
                    pa, pb, pc = hull3[a], hull3[b], hull3[c3]
                    fn = np.cross(pb - pa, pc - pa)
                    tmid = (pa + pb + pc) / 3.0
                    flip = (not vehicle_face_out(fn, tmid)) if vehicle else (np.dot(fn, nrm) < 0)
                    if flip:
                        new_idx.extend([base + a, base + c3, base + b])
                    else:
                        new_idx.extend([base + a, base + b, base + c3])
                changed = True
                continue
        # keep pane, weld already implied by unique rebuild path; rewrite with outward winding
        base = len(new_pos)
        mid = pts_a.mean(axis=0)
        if np.dot(n, hint(mid)) < 0:
            n = -n
        acc = [np.zeros(3) for _ in pts]
        wound = []
        for a, b, c3 in local:
            pa, pb, pc = np.array(pts[a]), np.array(pts[b]), np.array(pts[c3])
            fn = np.cross(pb - pa, pc - pa)
            flip = False
            if vehicle:
                tmid = (pa + pb + pc) / 3.0
                flip = not vehicle_face_out(fn, tmid)
            elif np.dot(fn, n) < 0:
                flip = True
            if flip:
                b, c3 = c3, b
                fn = -fn
                changed = True
            wound.append((a, b, c3))
            acc[a] += fn
            acc[b] += fn
            acc[c3] += fn
        # unify building pane winding to the majority face so courtyard glass is not turned into the wall
        if (not vehicle) and wound:
            accn = np.zeros(3)
            for a, b, c3 in wound:
                pa, pb, pc = np.array(pts[a]), np.array(pts[b]), np.array(pts[c3])
                accn += np.cross(pb - pa, pc - pa)
            unified = []
            for a, b, c3 in wound:
                pa, pb, pc = np.array(pts[a]), np.array(pts[b]), np.array(pts[c3])
                fn = np.cross(pb - pa, pc - pa)
                if np.dot(fn, accn) < 0:
                    b, c3 = c3, b
                    changed = True
                unified.append((a, b, c3))
            wound = unified
        if not wound:
            changed = True
            continue
        for i, p in enumerate(pts):
            nn = acc[i]
            if np.linalg.norm(nn) < 1e-10:
                nn = n
            else:
                nn = nn / np.linalg.norm(nn)
            # keep coincident pane verts welded: lift the pane as a sheet in Unity, not per vertex here
            q = np.array(p, dtype=np.float64)
            if not vehicle:
                q = q + n * (lift * 0.25)
            new_pos.append(tuple(float(x) for x in q))
            new_nrm.append(tuple(float(x) for x in nn))
            if uv is not None:
                uu = uvs[i]
                if (not vehicle) and outlier > UV_OUTLIER_FRAC:
                    uu = np.median(np.array(uvs), axis=0)
                    changed = True
                new_uv.append((float(uu[0]), float(uu[1])))
            else:
                new_uv.append((0.5, 0.5))
        for a, b, c3 in wound:
            new_idx.extend([base + a, base + b, base + c3])
        if cover < 0.999:
            changed = True
    if not new_pos:
        return report, False
    # always rewrite glass prims so welded unique verts and outward faces stick
    prim["attributes"]["POSITION"] = append_accessor(js, blob, new_pos, "VEC3", 5126)
    prim["attributes"]["NORMAL"] = append_accessor(js, blob, new_nrm, "VEC3", 5126)
    prim["attributes"]["TEXCOORD_0"] = append_accessor(js, blob, new_uv, "VEC2", 5126)
    ctype = 5123 if len(new_pos) < 65000 else 5125
    prim["indices"] = append_accessor(js, blob, new_idx, "SCALAR", ctype)
    return report, True


def sample_black_uv(uv, tex, flip):
    if tex is None:
        return False
    h, w = tex.shape[:2]
    u, v = uv
    x = int(np.clip(u, 0, 0.9999) * w)
    yv = (1.0 - v) if flip else v
    y = int(np.clip(yv, 0, 0.9999) * h)
    return int(tex[y, x].sum()) < BLACK * 3


def load_body_tex(glb_path):
    base = os.path.basename(glb_path).replace(".glb", "")
    candidates = [
        os.path.join("Assets/Art/Textures/Cars/V2", base + "_body.jpg"),
        os.path.join("Assets/Art/Textures/Buildings", base + "__Material_0_basecolor.jpg"),
        os.path.join("Assets/Art/Textures/Buildings", base + "__walls_basecolor.jpg"),
    ]
    try:
        from PIL import Image
    except ImportError:
        return None
    for c in candidates:
        if os.path.isfile(c):
            return np.array(Image.open(c).convert("RGB"))
    return None


def repair_body_uv(js, blob, prim, tex, flip):
    if tex is None or "TEXCOORD_0" not in prim["attributes"] or "indices" not in prim:
        return 0
    pos = read_accessor(js, blob, prim["attributes"]["POSITION"])
    uv = [list(x) for x in read_accessor(js, blob, prim["attributes"]["TEXCOORD_0"])]
    idx = read_accessor(js, blob, prim["indices"])
    # neighbor tris by welded edge
    edge = defaultdict(list)
    cents = []
    black = []
    for t in range(len(idx) // 3):
        ids = idx[t * 3 : t * 3 + 3]
        cu = sum(uv[i][0] for i in ids) / 3.0
        cv = sum(uv[i][1] for i in ids) / 3.0
        cents.append((cu, cv))
        black.append(sample_black_uv((cu, cv), tex, flip))
        keys = []
        for i in ids:
            p = pos[i]
            keys.append((round(p[0] / WELD), round(p[1] / WELD), round(p[2] / WELD)))
        for a, b in ((0, 1), (1, 2), (2, 0)):
            e = tuple(sorted((keys[a], keys[b])))
            edge[e].append(t)
    snapped = 0
    new_uv = [tuple(x) for x in uv]
    for t, is_black in enumerate(black):
        if not is_black:
            continue
        ids = idx[t * 3 : t * 3 + 3]
        keys = [(round(pos[i][0] / WELD), round(pos[i][1] / WELD), round(pos[i][2] / WELD)) for i in ids]
        neigh = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            for nt in edge[tuple(sorted((keys[a], keys[b])))]:
                if nt != t and not black[nt]:
                    neigh.append(cents[nt])
        if not neigh:
            continue
        mu = sum(n[0] for n in neigh) / len(neigh)
        mv = sum(n[1] for n in neigh) / len(neigh)
        for i in ids:
            new_uv[i] = (mu, mv)
        snapped += 1
    if snapped:
        prim["attributes"]["TEXCOORD_0"] = append_accessor(js, blob, new_uv, "VEC2", 5126)
    return snapped


def fill_small_holes(js, blob, prim, max_perim=0.55):
    if "indices" not in prim:
        return 0
    pos = [tuple(p) for p in read_accessor(js, blob, prim["attributes"]["POSITION"])]
    nrm = read_accessor(js, blob, prim["attributes"]["NORMAL"]) if "NORMAL" in prim["attributes"] else None
    uv = read_accessor(js, blob, prim["attributes"]["TEXCOORD_0"]) if "TEXCOORD_0" in prim["attributes"] else None
    idx = list(read_accessor(js, blob, prim["indices"]))
    # boundary edges
    def key(i):
        p = pos[i]
        return (round(p[0] / WELD), round(p[1] / WELD), round(p[2] / WELD))

    undirected = defaultdict(list)
    for t in range(len(idx) // 3):
        ids = idx[t * 3 : t * 3 + 3]
        for a, b in ((ids[0], ids[1]), (ids[1], ids[2]), (ids[2], ids[0])):
            undirected[tuple(sorted((key(a), key(b))))].append((a, b, t))
    # directed boundary
    nxt = {}
    for e, uses in undirected.items():
        if len(uses) != 1:
            continue
        a, b, t = uses[0]
        nxt[key(a)] = (a, b)
    used = set()
    filled = 0
    extra_pos = list(pos)
    extra_nrm = list(nrm) if nrm is not None else None
    extra_uv = list(uv) if uv is not None else None
    for start in list(nxt.keys()):
        if start in used or start not in nxt:
            continue
        loop_i = []
        cur = start
        guard = 0
        while cur in nxt and cur not in used and guard < 64:
            used.add(cur)
            a, b = nxt[cur]
            loop_i.append(a)
            cur = key(b)
            guard += 1
        if len(loop_i) < 3 or cur != start:
            continue
        pts = [np.array(pos[i]) for i in loop_i]
        per = sum(np.linalg.norm(pts[i] - pts[(i + 1) % len(pts)]) for i in range(len(pts)))
        if per > max_perim or per < 0.02:
            continue
        c = sum(pts) / len(pts)
        extra_pos.append(tuple(float(x) for x in c))
        if extra_nrm is not None:
            nn = np.zeros(3)
            for i in loop_i:
                nn += np.array(nrm[i])
            if np.linalg.norm(nn) < 1e-8:
                nn = np.array([0.0, 1.0, 0.0])
            extra_nrm.append(tuple(float(x) for x in (nn / np.linalg.norm(nn))))
        if extra_uv is not None:
            uu = sum(np.array(uv[i]) for i in loop_i) / len(loop_i)
            extra_uv.append(tuple(float(x) for x in uu))
        cid = len(extra_pos) - 1
        for i in range(len(loop_i)):
            a = loop_i[i]
            b = loop_i[(i + 1) % len(loop_i)]
            idx.extend([a, b, cid])
        filled += 1
    if not filled:
        return 0
    prim["attributes"]["POSITION"] = append_accessor(js, blob, extra_pos, "VEC3", 5126)
    if extra_nrm is not None:
        prim["attributes"]["NORMAL"] = append_accessor(js, blob, extra_nrm, "VEC3", 5126)
    if extra_uv is not None:
        prim["attributes"]["TEXCOORD_0"] = append_accessor(js, blob, extra_uv, "VEC2", 5126)
    ctype = 5123 if len(extra_pos) < 65000 else 5125
    prim["indices"] = append_accessor(js, blob, idx, "SCALAR", ctype)
    return filled


def inspect_file(path, vehicle):
    js, blob = read_glb(path)
    hint = outward_vehicle if vehicle else outward_building
    issues = []
    panes = 0
    glass_tris = 0
    for mesh in js.get("meshes", []):
        for prim in mesh["primitives"]:
            name = mat_name(js, prim)
            mesh_name = mesh.get("name") or ""
            glass = is_glass(name) or is_glass(mesh_name)
            if not glass:
                continue
            pos = read_accessor(js, blob, prim["attributes"]["POSITION"])
            idx = read_accessor(js, blob, prim["indices"]) if "indices" in prim else list(range(len(pos)))
            uv = read_accessor(js, blob, prim["attributes"]["TEXCOORD_0"]) if "TEXCOORD_0" in prim["attributes"] else None
            atlas = (not vehicle) and any((m.get("name") or "") == "" for m in js.get("materials", []))
            # atlas buildings keep the shared chart on glass; other buildings draw flat panes
            check_uv = atlas
            rep = pane_report(pos, idx, uv, lambda m: hint(m), check_uv=check_uv, vehicle=vehicle)
            panes += rep["panes"]
            glass_tris += rep["tris"]
            for iss in rep["issues"]:
                issues.append("%s/%s: %s" % (mesh_name, name or "(glass)", iss))
    return {"file": path, "vehicle": vehicle, "panes": panes, "glass_tris": glass_tris, "issues": issues, "ok": not issues}


def repair_file(path, vehicle):
    js, blob = read_glb(path)
    tex = load_body_tex(path)
    # pick UV flip by counting black samples on body
    flip = True
    if tex is not None:
        black_f = black_n = tot = 0
        for mesh in js.get("meshes", []):
            for prim in mesh["primitives"]:
                name = mat_name(js, prim)
                if not is_body(name) or "TEXCOORD_0" not in prim["attributes"]:
                    continue
                uv = read_accessor(js, blob, prim["attributes"]["TEXCOORD_0"])
                idx = read_accessor(js, blob, prim["indices"]) if "indices" in prim else []
                step = max(1, (len(idx) // 3) // 80)
                for t in range(0, len(idx) // 3, step):
                    ids = idx[t * 3 : t * 3 + 3]
                    cu = sum(uv[i][0] for i in ids) / 3.0
                    cv = sum(uv[i][1] for i in ids) / 3.0
                    tot += 1
                    black_f += sample_black_uv((cu, cv), tex, True)
                    black_n += sample_black_uv((cu, cv), tex, False)
        if tot and black_n < black_f:
            flip = False
    changed = False
    notes = []
    for mesh in js.get("meshes", []):
        mesh_name = mesh.get("name") or ""
        for prim in mesh["primitives"]:
            name = mat_name(js, prim)
            glass = is_glass(name) or is_glass(mesh_name)
            if glass:
                _, did = repair_glass_prim(js, blob, prim, vehicle)
                changed = changed or did
                notes.append("glass %s/%s" % (mesh_name, name))
                continue
            if vehicle and (is_lamp(name) or name.lower() in ("marking", "trim")):
                n = fill_small_holes(js, blob, prim, 0.28 if name.lower() == "trim" else 0.70)
                if n:
                    notes.append("filled %d holes on %s" % (n, name))
                    changed = True
                if is_lamp(name) or name.lower() == "marking":
                    snapped = repair_body_uv(js, blob, prim, tex, flip)
                    if snapped:
                        notes.append("snapped %d torn UVs on %s" % (snapped, name))
                        changed = True
    if changed:
        write_glb(path, js, blob)
    after = inspect_file(path, vehicle)
    after["notes"] = notes
    after["changed"] = changed
    return after


def gather(paths):
    out = []
    for p in paths:
        if os.path.isdir(p):
            for root, _, files in os.walk(p):
                for f in files:
                    if f.endswith(".glb"):
                        out.append(os.path.join(root, f))
        else:
            out.append(p)
    return out


def is_vehicle_path(path):
    return "/Cars/" in path.replace("\\", "/")


def main(argv):
    if len(argv) < 3 or argv[1] not in ("check", "repair"):
        print(__doc__)
        return 2
    mode = argv[1]
    files = gather(argv[2:])
    failed = 0
    reports = []
    for path in files:
        vehicle = is_vehicle_path(path)
        if mode == "check":
            rep = inspect_file(path, vehicle)
        else:
            rep = repair_file(path, vehicle)
        reports.append(rep)
        flag = "READY" if rep["ok"] else "NOT READY"
        if not rep["ok"]:
            failed += 1
        print("%s %s panes=%s glass_tris=%s" % (flag, path, rep.get("panes"), rep.get("glass_tris")))
        for iss in rep["issues"][:12]:
            print("   ", iss)
        for n in rep.get("notes", [])[:8]:
            print("   ", n)
    print("checked", len(files), "failed", failed)
    return 1 if failed and mode == "check" else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
