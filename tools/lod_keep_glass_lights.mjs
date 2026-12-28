// LOD1 simplify tears window panes and collapses lamp meshes (tow-truck lights: 5 triangles down to 1).
// Copy the near glass and lights primitives back onto the far file so a far car still has whole panes
// and lamp shapes. Body and wheels stay simplified. Bikes with neither part are left as they are.
// usage: node lod_keep_glass_lights.mjs <near.glb> <far.glb> <out.glb>
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const [nearPath, farPath, outPath] = process.argv.slice(2);
if (!nearPath || !farPath || !outPath) throw new Error("usage: node lod_keep_glass_lights.mjs near.glb far.glb out.glb");

const keepMat = (name) => {
  const n = (name || "").toLowerCase();
  return n === "glass" || n.endsWith("_glass") || n === "lights" || n.endsWith("_lights") || n === "marking" || n.endsWith("_marking");
};

const near = await io.read(nearPath);
const far = await io.read(farPath);
const buf = far.getRoot().listBuffers()[0];
const copyAcc = (a) => far.createAccessor().setType(a.getType()).setNormalized(a.getNormalized()).setArray(a.getArray().slice()).setBuffer(buf);

function prims(doc) {
  const out = [];
  for (const mesh of doc.getRoot().listMeshes()) {
    let i = 0;
    for (const p of mesh.listPrimitives()) {
      out.push({ mesh: mesh.getName() || "", mat: p.getMaterial()?.getName() || "", i: i++, p });
    }
  }
  return out;
}

const nearPrims = prims(near);
const used = new Set();
let copied = 0;
for (const dst of prims(far)) {
  if (!keepMat(dst.mat)) continue;
  const src = nearPrims.find((s) => !used.has(s) && s.mesh === dst.mesh && s.mat === dst.mat && s.i === dst.i)
    || nearPrims.find((s) => !used.has(s) && s.mesh === dst.mesh && s.mat === dst.mat)
    || nearPrims.find((s) => !used.has(s) && s.mat === dst.mat);
  if (!src) continue;
  used.add(src);
  const before = dst.p.getIndices() ? dst.p.getIndices().getCount() / 3 : 0;
  for (const sem of dst.p.listSemantics()) dst.p.setAttribute(sem, null);
  for (const sem of src.p.listSemantics()) dst.p.setAttribute(sem, copyAcc(src.p.getAttribute(sem)));
  if (src.p.getIndices()) dst.p.setIndices(copyAcc(src.p.getIndices()));
  const after = dst.p.getIndices() ? dst.p.getIndices().getCount() / 3 : 0;
  console.log(`${dst.mesh}/${dst.mat}#${dst.i}: ${before} -> ${after} tris`);
  copied++;
}
// a simplifier can drop a tiny pane entirely (semi-trailer glass: 3 triangles). Put any missing near pane back.
for (const src of nearPrims) {
  if (!keepMat(src.mat) || used.has(src)) continue;
  const mesh = far.getRoot().listMeshes().find((m) => (m.getName() || "") === src.mesh) || far.getRoot().listMeshes()[0];
  if (!mesh) continue;
  const matName = src.mat;
  let mat = far.getRoot().listMaterials().find((m) => m.getName() === matName);
  if (!mat) { mat = far.createMaterial(matName); }
  const prim = far.createPrimitive().setMaterial(mat);
  for (const sem of src.p.listSemantics()) prim.setAttribute(sem, copyAcc(src.p.getAttribute(sem)));
  if (src.p.getIndices()) prim.setIndices(copyAcc(src.p.getIndices()));
  mesh.addPrimitive(prim);
  console.log(`added missing ${src.mesh}/${src.mat}`);
  copied++;
}
if (copied === 0) console.log("no glass or lights on this model");
await io.write(outPath, far);
