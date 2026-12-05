// Puts one part of the near model into its far (LOD1) file. The simplifier tore holes in the fire engine's body
// paint (dark wedges along the box side, phone build 1dc9528); the near part is whole and only 2,800 triangles more.
// usage: node lod_part_from_near.mjs near.glb far.glb out.glb [material name, default paint]
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [nearPath, farPath, outPath, mat = "paint"] = process.argv.slice(2);
const near = await io.read(nearPath), far = await io.read(farPath);
const find = (doc) => { for (const m of doc.getRoot().listMeshes()) for (const p of m.listPrimitives()) if ((m.getName() === "body" || m.getName() === "glass") && p.getMaterial().getName().endsWith(mat)) return p; };
const src = find(near), dst = find(far); if (!src || !dst) throw new Error(`no body or glass part named ${mat} in one of the files`);
const buf = far.getRoot().listBuffers()[0];
const copy = (a) => far.createAccessor().setType(a.getType()).setNormalized(a.getNormalized()).setArray(a.getArray().slice()).setBuffer(buf);
const before = dst.getIndices().getCount() / 3;
for (const sem of dst.listSemantics()) dst.setAttribute(sem, null);
for (const sem of src.listSemantics()) dst.setAttribute(sem, copy(src.getAttribute(sem)));
dst.setIndices(copy(src.getIndices()));
await io.write(outPath, far); console.log(`${mat}: ${before} -> ${dst.getIndices().getCount() / 3} triangles`);
