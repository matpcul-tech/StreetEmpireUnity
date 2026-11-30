// A fuller palm from the one in the game. The palms stood as a pole with nine thin fronds (phone, build 791d03f:
// "a more realistic pass on the grass street trees"). Here the crown gets two more rings turned between the first:
// a lower one that hangs, as old fronds do, and a short upright one of young growth; the trunk swells at its foot
// and carries a slow curve. Same materials and maps, so nothing else changes.
// usage: node palm_fuller.mjs in.glb out.glb [curve, m at the top]
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const [inPath, outPath, curveArg] = process.argv.slice(2), CURVE = parseFloat(curveArg || "0.5");
const doc = await io.read(inPath);
let H = 0, cx = 0, cz = 0, n = 0;
const prims = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives());
const bark = prims.find((p) => p.getMaterial().getName().includes("bark")), frond = prims.find((p) => p.getMaterial().getName().includes("frond"));
{ const pa = bark.getAttribute("POSITION"); for (let i = 0; i < pa.getCount(); i++) H = Math.max(H, pa.getElement(i, [0, 0, 0])[1]);
  for (let i = 0; i < pa.getCount(); i++) { const p = pa.getElement(i, [0, 0, 0]); if (p[1] > H - 0.05) { cx += p[0]; cz += p[2]; n++; } } cx /= n; cz /= n; }
const bend = (y) => CURVE * Math.pow(Math.min(Math.max(y / H, 0), 1), 2);
{ // the trunk: a swollen foot, a slow curve
  const pa = bark.getAttribute("POSITION"), b = new Float32Array(pa.getArray());
  let fx = 0, fz = 0, fn = 0; for (let i = 0; i < pa.getCount(); i++) if (b[i*3+1] < 0.05) { fx += b[i*3]; fz += b[i*3+2]; fn++; } fx /= fn; fz /= fn;
  for (let i = 0; i < pa.getCount(); i++) { const y = b[i*3+1], t = y / H, ax = fx + (cx - fx) * t, az = fz + (cz - fz) * t;
    const k = y < 1.4 ? 1 + 0.55 * Math.pow(1 - y / 1.4, 2) : 1;
    b[i*3] = ax + (b[i*3] - ax) * k + bend(y); b[i*3+2] = az + (b[i*3+2] - az) * k; }
  pa.setArray(b); }
{ // the crown: the ring that was there, a hanging ring under it, a short upright ring inside it
  const sems = frond.listSemantics(), n0 = frond.getAttribute("POSITION").getCount(), src = {}; for (const s of sems) src[s] = Array.from(frond.getAttribute(s).getArray());
  const idx0 = Array.from(frond.getIndices().getArray()), top = H - 0.1;
  const rings = [[0, 1, 1, 0], [20, 0.95, 0.35, 0.055], [-20, 0.5, 1.5, -0.02]];   // turn (deg), reach, rise, droop per m2
  const out = {}; for (const s of sems) out[s] = []; const idx = [];
  rings.forEach(([deg, reach, rise, droop], r) => { const c = Math.cos(deg * Math.PI / 180), s = Math.sin(deg * Math.PI / 180);
    for (let i = 0; i < n0; i++) {
      const x = src.POSITION[i*3] - cx, y = src.POSITION[i*3+1] - top, z = src.POSITION[i*3+2] - cz, rr = Math.hypot(x, z);
      out.POSITION.push(cx + (x * c + z * s) * reach + CURVE, top + y * rise - droop * rr * rr, cz + (-x * s + z * c) * reach);
      if (src.NORMAL) { const nx = src.NORMAL[i*3], nz = src.NORMAL[i*3+2]; out.NORMAL.push(nx * c + nz * s, src.NORMAL[i*3+1], -nx * s + nz * c); }
      if (src.TANGENT) { const tx = src.TANGENT[i*4], tz = src.TANGENT[i*4+2]; out.TANGENT.push(tx * c + tz * s, src.TANGENT[i*4+1], -tx * s + tz * c, src.TANGENT[i*4+3]); }
      for (const sm of sems) if (!["POSITION", "NORMAL", "TANGENT"].includes(sm)) { const size = frond.getAttribute(sm).getElementSize(); for (let k = 0; k < size; k++) out[sm].push(src[sm][i*size+k]); }
    }
    for (const q of idx0) idx.push(q + r * n0); });
  for (const s of sems) frond.getAttribute(s).setArray(new Float32Array(out[s]));
  frond.getIndices().setArray(Uint16Array.from(idx)); }
await io.write(outPath, doc); console.log(`palm: ${H.toFixed(1)} m, crown of three rings`);
