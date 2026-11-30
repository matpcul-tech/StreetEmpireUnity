// Flat dressing for a bus: panels, rails, doors, lamps and lettering laid over the model as axis-aligned quads in the
// body's paint, each reading one swatch or one lettered rectangle of the body's colour map. The models came with
// torn skins, smeared stripes, no door and no grille (phone, build e77b962: "the rear still doesn't look right",
// "can't tell front from back", "the door is missing", "grill needs work"); a flat skin a centimetre proud with its
// own crisp parts stands in for what the sculpt could not give.
// usage: node bus_dress.mjs in.glb out.glb spec.json
// spec: { drop: [{ min:[x,y,z], max:[x,y,z], mats:[...] }], quads: [{ n:"x+|x-|z+|z-", d, a:[lo,hi], y:[lo,hi], uv:[u,v] | rect:[u0,v0,u1,v1] }] }
// n is the way the quad faces, d where it stands on that axis, a its span along the other level axis. A rect is laid
// so its lettering reads left to right from outside.
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
import fs from "fs";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath, specPath] = process.argv.slice(2);
const doc = await io.read(inPath), spec = JSON.parse(fs.readFileSync(specPath, "utf8"));
let dropped = 0, placed = 0;
for (const mesh of doc.getRoot().listMeshes()) { if (mesh.getName() !== "body") continue;
  for (const prim of mesh.listPrimitives()) {
    const name = prim.getMaterial() ? prim.getMaterial().getName() : "", pa = prim.getAttribute("POSITION");
    // what the dressing replaces and would poke through it (a lump the stop arm was sculpted on, say)
    const boxes = (spec.drop || []).filter((b) => !b.mats || b.mats.includes(name));
    if (boxes.length) { const ia = Array.from(prim.getIndices().getArray()), keep = [];
      for (let t = 0; t < ia.length; t += 3) { const hit = boxes.some((b) => [0, 1, 2].some((k) => { const p = pa.getElement(ia[t + k], [0, 0, 0]); return p.every((x, i) => x >= b.min[i] && x <= b.max[i]); }));
        if (hit) dropped++; else keep.push(ia[t], ia[t + 1], ia[t + 2]); }
      if (keep.length === 0) { mesh.removePrimitive(prim); continue; }
      prim.getIndices().setArray(pa.getCount() > 65535 ? Uint32Array.from(keep) : Uint16Array.from(keep)); }
    if (name !== "paint" || placed) continue;
    const pos = [], nrm = [], uv = [], idx = [], n0 = pa.getCount();
    for (const q of spec.quads) {
      const ax = q.n[0] === "x" ? 0 : 2, sg = q.n[1] === "+" ? 1 : -1, other = ax === 0 ? 2 : 0;
      // the viewer's right, standing outside and looking at the face
      const right = ax === 0 ? -sg : sg;
      const base = pos.length / 3, N = [0, 0, 0]; N[ax] = sg;
      const corner = (s, t) => { const p = [0, 0, 0]; p[ax] = q.d; const lo = right > 0 ? q.a[0] : q.a[1], hi = right > 0 ? q.a[1] : q.a[0]; p[other] = lo + (hi - lo) * s; p[1] = q.y[0] + (q.y[1] - q.y[0]) * t; pos.push(...p); nrm.push(...N);
        if (q.rect) uv.push(q.rect[0] + (q.rect[2] - q.rect[0]) * s, q.rect[3] + (q.rect[1] - q.rect[3]) * t); else uv.push(q.uv[0], q.uv[1]); return p; };
      const c = [corner(0, 0), corner(1, 0), corner(1, 1), corner(0, 1)];
      const e1 = c[1].map((x, k) => x - c[0][k]), e2 = c[2].map((x, k) => x - c[0][k]);
      const f = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]];
      const order = f[ax] * sg > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
      for (const o of order) idx.push(n0 + base + o);
    }
    const extra = pos.length / 3, total = n0 + extra;
    for (const sem of prim.listSemantics()) { const acc = prim.getAttribute(sem), size = acc.getElementSize(), b = new Float32Array(total * size); b.set(acc.getArray());
      if (sem === "POSITION") b.set(pos, n0 * size); else if (sem === "NORMAL") b.set(nrm, n0 * size); else if (sem === "TEXCOORD_0") b.set(uv, n0 * size);
      else if (sem === "TANGENT") for (let k = 0; k < extra; k++) b.set([0, 0, 1, 1], (n0 + k) * size);
      acc.setArray(b); }
    const old = prim.getIndices().getArray(), all = new Uint32Array(old.length + idx.length); all.set(old); all.set(idx, old.length);
    prim.getIndices().setArray(total > 65535 ? all : Uint16Array.from(all)); placed = spec.quads.length;
  } }
await io.write(outPath, doc); console.log(`${placed} quads on, ${dropped} triangles dropped`);
