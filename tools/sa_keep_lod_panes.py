#!/usr/bin/env python3
"""Copy near glass, lamp and marking primitives onto a LOD1 GLB.

The simplifier tears panes, lamps and painted stripes. Body and wheels stay simplified.
  python3 tools/sa_keep_lod_panes.py <near.glb> <lod1.glb>
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sa_mesh_integrity import read_glb, write_glb, read_accessor, append_accessor, mat_name

KEEP = ("glass", "light", "marking", "window")


def keep(name):
    n = (name or "").lower()
    return any(k in n for k in KEEP)


def prims(js):
    out = []
    for mesh in js.get("meshes", []):
        for i, p in enumerate(mesh["primitives"]):
            out.append((mesh, i, p, mat_name(js, p), mesh.get("name") or ""))
    return out


def copy_prim(src_js, src_blob, dst_js, dst_blob, src_p, dst_p):
    for sem, acc in src_p["attributes"].items():
        data = read_accessor(src_js, src_blob, acc)
        typ = src_js["accessors"][acc]["type"]
        ctype = 5126
        dst_p["attributes"][sem] = append_accessor(dst_js, dst_blob, data, typ, ctype)
    if "indices" in src_p:
        idx = read_accessor(src_js, src_blob, src_p["indices"])
        nverts = src_js["accessors"][src_p["attributes"]["POSITION"]]["count"]
        ctype = 5123 if nverts < 65000 else 5125
        dst_p["indices"] = append_accessor(dst_js, dst_blob, idx, "SCALAR", ctype)


def main():
    near_path, far_path = sys.argv[1], sys.argv[2]
    near_js, near_blob = read_glb(near_path)
    far_js, far_blob = read_glb(far_path)
    src = [p for p in prims(near_js) if keep(p[3]) or keep(p[4])]
    used = set()
    copied = 0
    for mesh, i, p, mat, mname in prims(far_js):
        if not (keep(mat) or keep(mname)):
            continue
        hit = None
        for j, s in enumerate(src):
            if j in used:
                continue
            if s[4] == mname and s[3] == mat:
                hit = j
                break
        if hit is None:
            continue
        used.add(hit)
        copy_prim(near_js, near_blob, far_js, far_blob, src[hit][2], p)
        copied += 1
    write_glb(far_path, far_js, far_blob)
    print("copied", copied, "pane prims onto", far_path)


if __name__ == "__main__":
    main()
