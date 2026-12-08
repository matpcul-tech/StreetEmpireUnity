// Glazes an opening in a body: finds the open edge of the body mesh inside a box, and lays one glass sheet across
// it whose rim is the opening's own rim, so the glass sits flush in its frame. The minivan's rear side windows
// were an open hole with shards over it; flat panes laid on top stood proud like boards (phone, build 622753b).
// usage: node fill_opening.mjs in.glb out.glb spec.json
// spec: { "openings": [ { "min": [x,y,z], "max": [x,y,z], "view": "x" } ] }   view: the axis the window faces
import { readFileSync } from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath, specPath] = process.argv.slice(2);
const spec = JSON.parse(readFileSync(specPath, "utf8")), doc = await io.read(inPath);
const prims = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives().map((p) => ({ m, p })));
const glass = prims.find(({ p }) => /(^|_)glass$/i.test(p.getMaterial().getName()))?.p; if (!glass) throw new Error("no glass part");
// the body's open edges: an edge that only one triangle uses, with points welded by place
const key = (v) => v.map((c) => Math.round(c * 1000)).join(","), place = new Map(), edges = new Map();
for (const { m, p } of prims)
{
    if (m.getName() !== "body") continue;
    const pa = p.getAttribute("POSITION"), ix = p.getIndices().getArray();
    const id = (i) => { const v = pa.getElement(i, [0, 0, 0]), k = key(v); if (!place.has(k)) place.set(k, v); return k; };
    for (let t = 0; t < ix.length; t += 3) { const a = id(ix[t]), b = id(ix[t + 1]), c = id(ix[t + 2]); for (const [u, v] of [[a, b], [b, c], [c, a]]) if (u !== v) { const e = u < v ? u + "|" + v : v + "|" + u; edges.set(e, (edges.get(e) || 0) + 1); } }
}
const sems = glass.listSemantics(), old = Object.fromEntries(sems.map((s) => [s, glass.getAttribute(s)])), add = Object.fromEntries(sems.map((s) => [s, []]));
const idx = [...glass.getIndices().getArray()]; let n = old.POSITION.getCount();
for (const o of spec.openings)
{
    const inside = (v) => v.every((c, i) => c >= o.min[i] && c <= o.max[i]), rim = new Map();
    for (const [e, count] of edges) { if (count !== 1) continue; for (const k of e.split("|")) { const v = place.get(k); if (inside(v)) rim.set(k, v); } }
    const pts = [...rim.values()]; if (pts.length < 3) throw new Error("no opening found in " + JSON.stringify(o));
    const ax = "xyz".indexOf(o.view), [u, w] = [0, 1, 2].filter((i) => i !== ax), mid = [0, 1, 2].map((i) => pts.reduce((s, p) => s + p[i], 0) / pts.length);
    // only the outer rim: the convex hull of the open edge's points as seen along the view axis. Loose shards
    // inside the hole have open edges too, and they fall inside the hull.
    const cross = (a, b, c) => (b[u] - a[u]) * (c[w] - a[w]) - (b[w] - a[w]) * (c[u] - a[u]);
    const sorted = [...pts].sort((a, b) => a[u] - b[u] || a[w] - b[w]), lower = [], upper = [];
    for (const p of sorted) { while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], p) <= 0) lower.pop(); lower.push(p); }
    for (const p of sorted.reverse()) { while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], p) <= 0) upper.pop(); upper.push(p); }
    const ring = lower.slice(0, -1).concat(upper.slice(0, -1));
    for (const i of [0, 1, 2]) mid[i] = ring.reduce((t, p) => t + p[i], 0) / ring.length;
    const nrm = [0, 0, 0]; nrm[ax] = Math.sign(mid[ax]) || 1;
    const push = (p, face) => { for (const s of sems) add[s].push(...(s === "POSITION" ? p : s === "NORMAL" ? nrm.map((c) => c * face) : old[s].getElement(0, []))); return n++; };
    for (const face of [1, -1])
    {
        const c = push(mid, face), r = ring.map((p) => push(p, face));
        for (let i = 0; i < r.length; i++) { const a = r[i], b = r[(i + 1) % r.length]; idx.push(...(face === 1 ? [c, a, b] : [c, b, a])); }
    }
    console.log(`opening ${o.view}: ${pts.length} rim points, ${ring.length} used, middle ${mid.map((c) => c.toFixed(2))}`);
}
const buf = doc.getRoot().listBuffers()[0];
for (const s of sems)
{
    const a = old[s], arr = new (a.getArray().constructor)(a.getArray().length + add[s].length); arr.set(a.getArray()); arr.set(add[s], a.getArray().length);
    glass.setAttribute(s, doc.createAccessor().setType(a.getType()).setNormalized(a.getNormalized()).setArray(arr).setBuffer(buf));
}
glass.setIndices(doc.createAccessor().setType("SCALAR").setArray(n > 65535 ? new Uint32Array(idx) : new Uint16Array(idx)).setBuffer(buf));
await io.write(outPath, doc);
