// A round palm trunk. The trunks were eight flat sides and five rings with a foot nearly a meter across, and up
// close read as a stack of faceted blocks (phone, build 1dc9528). This rebuilds the bark as a smooth tube on the
// same center line: 14 sides, a ring every 0.75 m, shared normals, a slimmer foot with a short flare. Same
// material and map, the same texture scale up the trunk.
// usage: node palm_trunk.mjs in.glb out.glb
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath] = process.argv.slice(2);
const doc = await io.read(inPath);
const bark = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).find((p) => p.getMaterial().getName().includes("bark"));
const pa = bark.getAttribute("POSITION"), ua = bark.getAttribute("TEXCOORD_0");
// the old rings: height, center, mean radius, v
const by = new Map();
for (let i = 0; i < pa.getCount(); i++) { const p = pa.getElement(i, [0, 0, 0]), k = Math.round(p[1] * 20) / 20; if (!by.has(k)) by.set(k, []); by.get(k).push([p[0], p[2], ua.getElement(i, [0, 0])[1]]); }
const rings = [...by.entries()].sort((a, b) => a[0] - b[0]).map(([y, pts]) => { const cx = pts.reduce((s, p) => s + p[0], 0) / pts.length, cz = pts.reduce((s, p) => s + p[1], 0) / pts.length;
  return { y, cx, cz, r: pts.reduce((s, p) => s + Math.hypot(p[0] - cx, p[1] - cz), 0) / pts.length, v: pts[0][2] }; });
const H = rings[rings.length - 1].y;
const at = (y) => { let i = 0; while (i < rings.length - 2 && rings[i + 1].y < y) i++; const a = rings[i], b = rings[i + 1], t = Math.min(Math.max((y - a.y) / (b.y - a.y), 0), 1), s = t * t * (3 - 2 * t);
  return { cx: a.cx + (b.cx - a.cx) * s, cz: a.cz + (b.cz - a.cz) * s, r: a.r + (b.r - a.r) * t, v: a.v + (b.v - a.v) * t }; };
// the foot: the radius the trunk has a ring up, flared a third over the first 0.8 m (the old foot was swollen to 0.47 m)
const up = rings[1].r, radius = (y) => { const base = y < rings[1].y ? up + (up * 1.06 - up) * (1 - y / rings[1].y) : at(y).r; return base * (y < 0.8 ? 1 + 0.32 * Math.pow(1 - y / 0.8, 2) : 1); };
const SIDES = 14, STEP = 0.75, levels = Math.round(H / STEP), pos = [], nrm = [], uv = [], idx = [];
for (let l = 0; l <= levels; l++) { const y = H * l / levels, c = at(y), r = radius(y), slope = (radius(Math.max(0, y - 0.1)) - radius(Math.min(H, y + 0.1))) / 0.2;
  for (let k = 0; k <= SIDES; k++) { const a = (k / SIDES) * Math.PI * 2, ca = Math.cos(a), sa = Math.sin(a), n = Math.hypot(1, slope);
    pos.push(c.cx + ca * r, y, c.cz + sa * r); nrm.push(ca / n, slope / n, sa / n); uv.push((k / SIDES) * 2, c.v); } }
for (let l = 0; l < levels; l++) for (let k = 0; k < SIDES; k++) { const a = l * (SIDES + 1) + k, b = a + 1, c = a + SIDES + 1, d = c + 1; idx.push(a, c, b, b, c, d); }
const buf = doc.getRoot().listBuffers()[0];
for (const sem of bark.listSemantics()) bark.setAttribute(sem, null);
bark.setAttribute("POSITION", doc.createAccessor().setType("VEC3").setArray(new Float32Array(pos)).setBuffer(buf));
bark.setAttribute("NORMAL", doc.createAccessor().setType("VEC3").setArray(new Float32Array(nrm)).setBuffer(buf));
bark.setAttribute("TEXCOORD_0", doc.createAccessor().setType("VEC2").setArray(new Float32Array(uv)).setBuffer(buf));
bark.setIndices(doc.createAccessor().setType("SCALAR").setArray(new Uint16Array(idx)).setBuffer(buf));
await io.write(outPath, doc); console.log(`trunk: ${H.toFixed(1)} m, ${SIDES} sides, ${levels + 1} rings, ${idx.length / 3} triangles, foot ${radius(0).toFixed(2)} m`);
