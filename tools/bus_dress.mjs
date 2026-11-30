// Flat dressing for a bus: panels, rails, doors, lamps and lettering laid over the model as axis-aligned quads in the
// body's paint, each reading one swatch or one lettered rectangle of the body's colour map. The models came with
// torn skins, smeared stripes, no door and no grille (phone, build e77b962: "the rear still doesn't look right",
// "can't tell front from back", "the door is missing", "grill needs work"); a flat skin a centimetre proud with its
// own crisp parts stands in for what the sculpt could not give.
// usage: node bus_dress.mjs in.glb out.glb spec.json
// spec: { drop: [{ min:[x,y,z], max:[x,y,z], mats:[...] }], quads: [{ n:"x+|x-|z+|z-", d, a:[lo,hi], y:[lo,hi], uv:[u,v] | rect:[u0,v0,u1,v1] }] }
// n is the way the quad faces, d where it stands on that axis, a its span along the other level axis. A rect is laid
// so its lettering reads left to right from outside. t makes it a box that deep (side: its edges' colour), disc a
// round lamp of that many sides. A drop box may name mesh: "glass" to reach the glass mesh, and all: true to take
// only triangles wholly inside it.
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
import fs from "fs";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath, specPath] = process.argv.slice(2);
const doc = await io.read(inPath), spec = JSON.parse(fs.readFileSync(specPath, "utf8"));
let dropped = 0, placed = 0;
for (const mesh of doc.getRoot().listMeshes()) {
  for (const prim of mesh.listPrimitives()) {
    const name = prim.getMaterial() ? prim.getMaterial().getName() : "", pa = prim.getAttribute("POSITION");
    // what the dressing replaces and would poke through it (a lump the stop arm was sculpted on, say)
    const boxes = (spec.drop || []).filter((b) => (b.mesh || "body") === mesh.getName() && (!b.mats || b.mats.includes(name)));
    if (boxes.length) { const ia = Array.from(prim.getIndices().getArray()), keep = [];
      for (let t = 0; t < ia.length; t += 3) { const hit = boxes.some((b) => [0, 1, 2][b.all ? "every" : "some"]((k) => { const p = pa.getElement(ia[t + k], [0, 0, 0]); return p.every((x, i) => x >= b.min[i] && x <= b.max[i]); }));
        if (hit) dropped++; else keep.push(ia[t], ia[t + 1], ia[t + 2]); }
      if (keep.length === 0) { mesh.removePrimitive(prim); continue; }
      prim.getIndices().setArray(pa.getCount() > 65535 ? Uint32Array.from(keep) : Uint16Array.from(keep)); }
    if (mesh.getName() !== "body" || name !== "paint" || placed) continue;
    const pos = [], nrm = [], uv = [], idx = [], n0 = pa.getCount();
    // one flat face: four corners in order round it, the way it faces, and its colour (a swatch, or a lettered
    // rectangle given corner by corner)
    const face = (c, N, uvs) => {
      const base = pos.length / 3; c.forEach((p, i) => { pos.push(...p); nrm.push(...N); uv.push(...uvs[i]); });
      const e1 = c[1].map((x, k) => x - c[0][k]), e2 = c[2].map((x, k) => x - c[0][k]);
      const f = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]];
      const out = f[0]*N[0] + f[1]*N[1] + f[2]*N[2] > 0;
      for (const o of out ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2]) idx.push(n0 + base + o);
    };
    for (const q of spec.quads) {
      const ax = q.n[0] === "x" ? 0 : 2, sg = q.n[1] === "+" ? 1 : -1, other = ax === 0 ? 2 : 0;
      // the viewer's right, standing outside and looking at the face
      const right = ax === 0 ? -sg : sg, N = [0, 0, 0]; N[ax] = sg;
      const at = (s, t, d) => { const p = [0, 0, 0]; p[ax] = d; const lo = right > 0 ? q.a[0] : q.a[1], hi = right > 0 ? q.a[1] : q.a[0]; p[other] = lo + (hi - lo) * s; p[1] = q.y[0] + (q.y[1] - q.y[0]) * t; return p; };
      const flat = [q.uv, q.uv, q.uv, q.uv], side = q.side ? [q.side, q.side, q.side, q.side] : flat;
      const st = [[0, 0], [1, 0], [1, 1], [0, 1]];
      if (q.disc) {
        // a round lamp: a fan of q.disc sides in the rectangle's inscribed circle, standing q.t proud with a rim
        const n = q.disc, cs = 0.5, ring = []; for (let i = 0; i < n; i++) { const an = (i + 0.5) / n * 2 * Math.PI; ring.push([cs + 0.5 * Math.cos(an), cs + 0.5 * Math.sin(an)]); }
        for (let i = 0; i < n; i++) { const a0 = ring[i], a1 = ring[(i + 1) % n];
          const tx = (p) => q.rect ? [q.rect[0] + (q.rect[2] - q.rect[0]) * (0.5 + (p[0] - 0.5) * 1.08), q.rect[3] + (q.rect[1] - q.rect[3]) * (0.5 + (p[1] - 0.5) * 1.08)] : q.uv;
          face([at(cs, cs, q.d), at(a0[0], a0[1], q.d), at(a1[0], a1[1], q.d), at(cs, cs, q.d)], N, [tx([cs, cs]), tx(a0), tx(a1), tx([cs, cs])]);
          if (q.t) { const back = q.d - sg * q.t, m = at((a0[0] + a1[0]) / 2, (a0[1] + a1[1]) / 2, q.d), c0 = at(cs, cs, q.d), R = m.map((x, k) => x - c0[k]), l = Math.hypot(...R) || 1;
            face([at(a0[0], a0[1], q.d), at(a1[0], a1[1], q.d), at(a1[0], a1[1], back), at(a0[0], a0[1], back)], R.map((x) => x / l), side); } }
        continue;
      }
      face(st.map(([s, t]) => at(s, t, q.d)), N, q.rect ? st.map(([s, t]) => [q.rect[0] + (q.rect[2] - q.rect[0]) * s, q.rect[3] + (q.rect[1] - q.rect[3]) * t]) : flat);
      if (q.t) {
        // a box: the face stands q.t proud of where it meets the body, with its four edges closed, so it takes light
        // and shade as a part and not as a sticker
        const back = q.d - sg * q.t, U = [0, 0, 0]; U[other] = right;
        const edge = (s0, t0, s1, t1, n2) => face([at(s0, t0, q.d), at(s1, t1, q.d), at(s1, t1, back), at(s0, t0, back)], n2, side);
        edge(0, 1, 1, 1, [0, 1, 0]); edge(0, 0, 1, 0, [0, -1, 0]); edge(1, 0, 1, 1, U); edge(0, 0, 0, 1, U.map((x) => -x));
      }
    }
    const extra = pos.length / 3, total = n0 + extra;
    for (const sem of prim.listSemantics()) { const acc = prim.getAttribute(sem), size = acc.getElementSize(), b = new Float32Array(total * size); b.set(acc.getArray());
      if (sem === "POSITION") b.set(pos, n0 * size); else if (sem === "NORMAL") b.set(nrm, n0 * size); else if (sem === "TEXCOORD_0") b.set(uv, n0 * size);
      else if (sem === "TANGENT") for (let k = 0; k < extra; k++) b.set([0, 0, 1, 1], (n0 + k) * size);
      acc.setArray(b); }
    const old = prim.getIndices().getArray(), all = new Uint32Array(old.length + idx.length); all.set(old); all.set(idx, old.length);
    prim.getIndices().setArray(total > 65535 ? all : Uint16Array.from(all)); placed = extra;
  } }
await io.write(outPath, doc); console.log(`${placed} corners on, ${dropped} triangles dropped`);
