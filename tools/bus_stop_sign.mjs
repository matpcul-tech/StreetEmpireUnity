// The school bus's stop arm. The model carried it as a red smear painted over a lump, with glass shards round it
// (phone, build d35420e: "the stop sign needs work"). A real sign is drawn into a free square of the body's colour
// map (tools note: the square at 406,98, 128 px, covered by no triangle of the near or far model) and a flat octagon
// stands just proud of the old lump on each side, reading that square. The loose glass round the lump goes.
// usage: node bus_stop_sign.mjs in.glb out.glb u0 v0 u1 v1
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath, U0, V0, U1, V1] = process.argv.slice(2).map((x, i) => i < 2 ? x : parseFloat(x));
const doc = await io.read(inPath);
const C = [1.068, 1.68, 3.28], R = 0.33, YELLOW = [0.0703, 0.8984];   // across, up, along: where the lump sits, and the sign's half width
let done = 0;
for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) {
  const name = prim.getMaterial() ? prim.getMaterial().getName() : "";
  const pa = prim.getAttribute("POSITION");
  if (mesh.getName() === "body" && name === "glass") {
    const ia = Array.from(prim.getIndices().getArray()), keep = [];
    for (let t = 0; t < ia.length; t += 3) { const near = [0, 1, 2].every((k) => { const p = pa.getElement(ia[t + k], [0, 0, 0]); return Math.abs(p[0]) > 0.9 && Math.abs(p[1] - C[1]) < 0.45 && Math.abs(p[2] - C[2]) < 0.5; }); if (!near) keep.push(ia[t], ia[t + 1], ia[t + 2]); }
    // a part left with no triangle is taken off the mesh: the importer refuses an empty one (PR 82's first run)
    if (keep.length === 0) { mesh.removePrimitive(prim); continue; }
    prim.getIndices().setArray(pa.getCount() > 65535 ? Uint32Array.from(keep) : Uint16Array.from(keep));
  }
  if (mesh.getName() !== "body" || name !== "paint" || done) continue;
  const pos = [], nrm = [], uv = [], idx = [], n0 = pa.getCount();
  for (const sd of (process.env.ONE_SIDE ? [1] : [-1, 1])) {   // ONE_SIDE: the kerb side's lump is taken off by bus_dress and a door stands there
    const base = pos.length / 3;
    const put = (dz, dy) => { pos.push(sd * (sd < 0 ? C[0] - 0.03 : C[0]), C[1] + dy, C[2] + dz); nrm.push(sd, 0, 0);
      // read from outside, left to right: looking at the +x side the bus's length runs right to left
      // the arm is on the driver's side only (+x). The other side's lump gets a plain patch of body yellow: a sign
      // there was half buried in the fender (phone, build 45a1464) and no bus carries one on that side.
      if (sd < 0) uv.push(YELLOW[0], YELLOW[1]); else
      uv.push(U0 + (0.5 - sd * dz / (2 * R)) * (U1 - U0), V0 + (0.5 - dy / (2 * R)) * (V1 - V0)); };
    put(0, 0);
    for (let i = 0; i < 8; i++) { const a = (22.5 + 45 * i) * Math.PI / 180, r = R / Math.cos(Math.PI / 8); put(r * Math.cos(a), r * Math.sin(a)); }
    for (let i = 0; i < 8; i++) { const a = base + 1 + i, b = base + 1 + (i + 1) % 8; if (sd > 0) idx.push(n0 + base, n0 + b, n0 + a); else idx.push(n0 + base, n0 + a, n0 + b); }
  }
  const extra = pos.length / 3, total = n0 + extra;
  for (const sem of prim.listSemantics()) { const acc = prim.getAttribute(sem), size = acc.getElementSize(), b = new Float32Array(total * size); b.set(acc.getArray());
    if (sem === "POSITION") b.set(pos, n0 * size); else if (sem === "NORMAL") b.set(nrm, n0 * size); else if (sem === "TEXCOORD_0") b.set(uv, n0 * size);
    else if (sem === "TANGENT") for (let k = 0; k < extra; k++) b.set([0, 0, 1, 1], (n0 + k) * size);
    acc.setArray(b); }
  const old = prim.getIndices().getArray(), all = new Uint32Array(old.length + idx.length); all.set(old); all.set(idx, old.length);
  prim.getIndices().setArray(total > 65535 ? all : Uint16Array.from(all)); done = 1;
}
await io.write(outPath, doc); console.log(done ? "stop sign on" : "no paint found");
