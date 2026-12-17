// Lays flat glass panes on a model: four corners each, any lean. For a side window the glass tool could not save
// (the minivan's rear side glass was a few shards over a hole, phone build f8b661d). The panes join the model's own
// glass part, so they take its material; both faces are drawn so a pane reads from inside the car too.
// usage: node pane.mjs in.glb out.glb spec.json
// spec: { "mirror": true, "panes": [ [[x,y,z],[x,y,z],[x,y,z],[x,y,z]], ... ] }   corners in order round the pane;
// mirror lays each pane again on the other side of the car (x negated).
// optional: "normals": one [n0,n1,n2,n3] per pane, pointing out of the car, so a curved sheet shades smooth instead of
// quad by quad; "uv": [u,v] for every new point, a place on the glass map (the tint).
import { readFileSync } from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath, specPath] = process.argv.slice(2);
const spec = JSON.parse(readFileSync(specPath, "utf8")), doc = await io.read(inPath);
const glass = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).find((p) => /(^|_)glass$/i.test(p.getMaterial().getName()));
if (!glass) throw new Error("no glass part");
const panes = [...spec.panes]; if (spec.mirror) for (const q of spec.panes) panes.push(q.map(([x, y, z]) => [-x, y, z]));
const given = spec.normals ? [...spec.normals] : null; if (given && spec.mirror) for (const q of spec.normals) given.push(q.map(([x, y, z]) => [-x, y, z]));
const sems = glass.listSemantics(), old = Object.fromEntries(sems.map((s) => [s, glass.getAttribute(s)])), n0 = old.POSITION.getCount();
const add = Object.fromEntries(sems.map((s) => [s, []])), idx = [...glass.getIndices().getArray()];
let n = n0;
for (let k = 0; k < panes.length; k++)
{
    const q = panes[k], gn = given ? given[k] : null;
    const u = [q[1][0] - q[0][0], q[1][1] - q[0][1], q[1][2] - q[0][2]], v = [q[3][0] - q[0][0], q[3][1] - q[0][1], q[3][2] - q[0][2]];
    let nm = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]; const l = Math.hypot(...nm); nm = nm.map((c) => c / l);
    // the given normals point out of the car; the face whose winding looks out takes them, the other face the reverse
    const sgn = gn ? Math.sign(gn.reduce((a, c) => a + c[0] * nm[0] + c[1] * nm[1] + c[2] * nm[2], 0)) || 1 : 1;
    for (const face of [1, -1])
    {
        for (let c = 0; c < 4; c++) for (const s of sems)
            add[s].push(...(s === "POSITION" ? q[c] : s === "NORMAL" ? (gn ? gn[c].map((x) => x * face * sgn) : nm.map((x) => x * face)) : s === "TEXCOORD_0" && spec.uv ? spec.uv : old[s].getElement(0, [])));
        idx.push(...(face === 1 ? [n, n + 1, n + 2, n, n + 2, n + 3] : [n, n + 2, n + 1, n, n + 3, n + 2])); n += 4;
    }
}
const buf = doc.getRoot().listBuffers()[0];
for (const s of sems)
{
    const a = old[s], arr = new (a.getArray().constructor)(a.getArray().length + add[s].length); arr.set(a.getArray()); arr.set(add[s], a.getArray().length);
    glass.setAttribute(s, doc.createAccessor().setType(a.getType()).setNormalized(a.getNormalized()).setArray(arr).setBuffer(buf));
}
glass.setIndices(doc.createAccessor().setType("SCALAR").setArray(n > 65535 ? new Uint32Array(idx) : new Uint16Array(idx)).setBuffer(buf));
await io.write(outPath, doc); console.log(`${panes.length} panes on (${n - n0} points)`);
