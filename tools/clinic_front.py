# The clinic's front (Matthew, Dec 28: torn windows and a blank sign). Clean rectangular panes take the place of
# the torn glass, the strip of wall across the door and the flaps in the windows are folded away, and it draws the CLINIC board that hangs on the blank
# sign band: a 2-triangle board like the other store signs (docs/sovereign-assets/u75p), no cross on it.
# Run from the repo root: python3 tools/clinic_front.py
import json, struct, sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ART = "Assets/Art/"
CLINIC, CORNER = ART + "Models/Buildings/civic-clinic.glb", np.array([-1.15, 2.81, 3.0])
RAIL = 2.03   # the sash rail across the side windows
W, H = 1024, 112
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


# clean panes, outward faces: (axis the wall faces, its sign, depth, low and high along the wall, low and high up)
PANES = {"windows_dark": [(2, 1, 2.955, -0.31, 2.69, 0.93, 2.80), (2, 1, 2.934, -1.23, -0.30, 0.47, 2.80), (0, -1, -3.153, -2.384, -1.266, 1.132, 1.985), (0, -1, -3.153, -2.384, -1.266, 2.07, 2.582)],
         "windows_lit": [(0, -1, -3.153, 0.394, 1.524, 1.125, 1.985), (0, -1, -3.153, 0.394, 1.524, 2.07, 2.569)]}


def mesh():
    f = open(CLINIC, "rb").read(); n = struct.unpack("<I", f[12:16])[0]; j = json.loads(f[20:20 + n]); f = bytearray(f[28 + n:])
    def view(i):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]
        return a, v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", 0)
    def put(i, rows, fmt):
        a, o, stride = view(i); stride = stride or struct.calcsize(fmt)
        for k, r in enumerate(rows): struct.pack_into(fmt, f, o + k * stride, *r)
        a["count"] = len(rows); return a
    for prim in j["meshes"][0]["primitives"]:
        name = j["materials"][prim["material"]].get("name"); at = prim["attributes"]
        if name not in PANES: continue
        pos, nrm, idx = [], [], []
        for ax, side, depth, l0, l1, y0, y1 in PANES[name]:
            c = [(l0, y0), (l1, y0), (l1, y1), (l0, y1)]
            q = [(u, y, depth) if ax == 2 else (depth, y, u) for u, y in c]; m = (0, 0, side) if ax == 2 else (side, 0, 0)
            face = np.cross(np.subtract(q[1], q[0]), np.subtract(q[2], q[0])); order = (0, 1, 2, 0, 2, 3) if np.dot(face, m) > 0 else (0, 2, 1, 0, 3, 2)
            idx += [len(pos) + k for k in order]; pos += q; nrm += [m] * 4
        a = put(at["POSITION"], pos, "<3f"); a["min"] = [float(v) for v in np.float32(pos).min(0)]; a["max"] = [float(v) for v in np.float32(pos).max(0)]
        put(at["NORMAL"], nrm, "<3f"); put(at["TEXCOORD_0"], [(0.5, 0.5)] * len(pos), "<2f")
        put(prim["indices"], [(k,) for k in idx], {5123: "<H", 5125: "<I"}[j["accessors"][prim["indices"]]["componentType"]])
    prim = j["meshes"][0]["primitives"][0]; a, o, stride = view(prim["attributes"]["POSITION"]); stride = stride or 12
    P = np.array([struct.unpack_from("<3f", f, o + k * stride) for k in range(a["count"])])
    a, o, _ = view(prim["indices"]); t = {5123: "<u2", 5125: "<u4"}[a["componentType"]]
    I = np.frombuffer(bytes(f[o:o + a["count"] * int(t[2])]), t).reshape(-1, 3).copy(); folded = 0
    for k, tri in enumerate(P[I]):
        if I[k][0] == I[k][1]: continue
        c = tri.mean(0); reach = np.linalg.norm(tri - np.roll(tri, 1, 0), axis=1).max()
        strip = np.linalg.norm(tri - CORNER, axis=1).min() < 0.012 and reach > 0.5 and c[1] < 2.75       # across the door
        flap = -0.12 < c[0] < 2.55 and 1.0 < c[1] < 2.7 and c[2] > 2.6                                      # in the front window
        scrap = c[0] < -2.9 and 1.2 < c[1] < 2.5 and abs(c[1] - RAIL) > 0.09 and (0.5 < c[2] < 1.42 or -2.28 < c[2] < -1.37)   # in the side windows, off the rail
        chip = -1.08 < c[0] < -0.45 and 0.62 < c[1] < 2.1 and c[2] > 2.6 and abs(c[1] - 1.32) > 0.14 and tri[:, 2].max() < 2.95   # in the door, off its bar
        if strip or flap or scrap or chip: I[k] = I[k][0]; folded += 1
    f[o:o + I.nbytes] = I.astype(t).tobytes()
    t = json.dumps(j, separators=(",", ":")).encode(); t += b" " * (-len(t) % 4)
    open(CLINIC, "wb").write(struct.pack("<4sII", b"glTF", 2, 28 + len(t) + len(f)) + struct.pack("<I4s", len(t), b"JSON") + t + struct.pack("<I4s", len(f), b"BIN\0") + bytes(f)); print("folded", folded)


def board(prop="clinic-sign", word="CLINIC", ground=(22, 62, 82), edge=(120, 165, 175), light=(120, 200, 220), emissive=(0.75, 0.95, 1), W=1024, H=112, size=92, w=2.95, h=0.66):
    tex = ART + f"Textures/Props/{prop}__sign_lit_"
    mask = Image.new("L", (W, H)); d = ImageDraw.Draw(mask); font = ImageFont.truetype(FONT, size); x = 0
    gap = 26 if word == "CLINIC" else 10; wide = sum(d.textlength(c, font) for c in word) + gap * (len(word) - 1); x = (W - wide) / 2
    for c in word: d.text((x, H / 2 + 2), c, 255, font, anchor="lm"); x += d.textlength(c, font) + gap
    halo = ImageChops.lighter(mask.filter(ImageFilter.GaussianBlur(7)), mask.filter(ImageFilter.GaussianBlur(3)))
    back = Image.new("RGB", (W, H), ground); ImageDraw.Draw(back).rectangle((6, 6, W - 7, H - 7), outline=edge, width=2)
    base = Image.composite(Image.new("RGB", (W, H), (238, 236, 224)), back, mask); base.save(tex + "basecolor.jpg", quality=93)
    glow = Image.composite(Image.new("RGB", (W, H), (255, 255, 255)), Image.composite(Image.new("RGB", (W, H), light), Image.new("RGB", (W, H)), halo.point(lambda v: int(v * .6))), mask)
    glow.save(tex + "emission.jpg", quality=93)
    Image.new("RGB", (64, 8), (128, 128, 255)).save(tex + "normal.jpg", quality=95); Image.new("RGBA", (64, 8), (0, 0, 0, 40)).save(tex + "metalsmooth.png")
    blob = struct.pack("<6H", 0, 1, 2, 0, 2, 3) + struct.pack("<12f", -w, 0, 0, w, 0, 0, w, h, 0, -w, h, 0) + struct.pack("<12f", *([0, 0, 1] * 4)) + struct.pack("<8f", 0, 1, 1, 1, 1, 0, 0, 0)
    views, at = [], 0
    for size in (12, 48, 48, 32): views.append({"buffer": 0, "byteOffset": at, "byteLength": size}); at += size
    acc = [{"bufferView": 0, "componentType": 5123, "count": 6, "type": "SCALAR"}, {"bufferView": 1, "componentType": 5126, "count": 4, "type": "VEC3", "min": [-w, 0, 0], "max": [w, h, 0]},
           {"bufferView": 2, "componentType": 5126, "count": 4, "type": "VEC3"}, {"bufferView": 3, "componentType": 5126, "count": 4, "type": "VEC2"}]
    j = {"asset": {"version": "2.0", "generator": "tools/clinic_front.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": "sign_lit", "mesh": 0}], "buffers": [{"byteLength": at}], "bufferViews": views, "accessors": acc,
         "materials": [{"name": "sign_lit", "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": 0.85}, "emissiveFactor": [1, 1, 1]}],
         "meshes": [{"name": "sign_lit", "primitives": [{"attributes": {"POSITION": 1, "NORMAL": 2, "TEXCOORD_0": 3}, "indices": 0, "material": 0}]}]}
    t = json.dumps(j, separators=(",", ":")).encode(); t += b" " * (-len(t) % 4)
    open(ART + f"Models/Props/{prop}.glb", "wb").write(struct.pack("<4sII", b"glTF", 2, 28 + len(t) + len(blob)) + struct.pack("<I4s", len(t), b"JSON") + t + struct.pack("<I4s", len(blob), b"BIN\0") + blob)
    p = ART + "Textures/Props/manifest.json"; s = open(p, encoding="utf-8").read(); m = json.loads(s)
    if not any(e["prop"] == prop for e in m["materials"]):
        e = {"prop": prop, "material": "sign_lit", "alpha": "OPAQUE", "cutoff": 0.5, "color": [1, 1, 1, 1], "metallic": 0, "roughness": 1, "tiling": [1, 1]}
        e.update({k: f"{prop}__sign_lit_{k}.{x}" for k, x in (("basecolor", "jpg"), ("normal", "jpg"), ("metalsmooth", "png"), ("emission", "jpg"))}); e["emissive"] = list(emissive)
        m["materials"].append(e); open(p, "w", encoding="utf-8").write(json.dumps(m, indent=1, ensure_ascii=False) + ("\n" if s.endswith("\n") else ""))


# the bodega's board was blank too
MARKET = dict(prop="market-sign", word="EASTSIDE MARKET", ground=(18, 58, 40), edge=(150, 170, 120), light=(150, 220, 140), emissive=(0.95, 1, 0.8), H=136, size=80, w=3.02, h=0.80)
if __name__ == "__main__":
    if "market" in sys.argv: board(**MARKET)
    else: mesh(); board()
