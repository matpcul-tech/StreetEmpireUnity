// Flattens the long side glass of a bus or van. Meshy leaves a side window band crushed: creased panes, bent posts,
// torn edges, so up close it reads as dented sheet metal (phone, build 4d5af48, the school bus). Each long side
// of the glass mesh is one sheet in the real thing, so a plane is fitted through its side-facing triangles and every
// point they touch is laid onto it. The outline of the band stays where it is. Normals are then rebuilt, soft across
// a sheet and hard at a real corner. (Relaxing the mesh instead, rim held, did not work: the glass is in too many
// loose pieces, and points wandered a metre.)
// Only the glass positions and normals change: every other byte of the model stays as it was.
// usage: node flat_glass.mjs in.glb out.glb [axis across the vehicle: 0 x, 1 y, 2 z]
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
const [src, dst, stepsArg, paneArg] = process.argv.slice(2);
const PANE = parseFloat(paneArg || "0"), POST = 0.075, RAIL = 0.035;   // pane width in metres: 0 for no posts
const SIDE = parseInt(stepsArg || "0", 10), UP = 1, LONG = SIDE === 0 ? 2 : 0, MIN_AREA = 2.0, CREASE = Math.cos(35 * Math.PI / 180);
await MeshoptDecoder.ready; await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ "meshopt.decoder": MeshoptDecoder, "meshopt.encoder": MeshoptEncoder });
const doc = await io.read(src);
const isGlass = (s) => /(^|_)glass$/i.test(s || "");
let report = [];
const posts = { pos: [], nrm: [], idx: [] };
for (const mesh of doc.getRoot().listMeshes()) {
  for (const prim of mesh.listPrimitives()) {
    const mat = prim.getMaterial();
    if (!(isGlass(mesh.getName()) || isGlass(mat && mat.getName()))) continue;
    if (!isGlass(mesh.getName())) continue;               // glass inside the body mesh (lamp lenses) is left alone
    const posA = prim.getAttribute("POSITION"), idxA = prim.getIndices();
    const n = posA.getCount();
    const P = new Float64Array(n * 3); const tmp = [0, 0, 0];
    for (let i = 0; i < n; i++) { posA.getElement(i, tmp); P[i * 3] = tmp[0]; P[i * 3 + 1] = tmp[1]; P[i * 3 + 2] = tmp[2]; }
    const I = idxA ? Array.from(idxA.getArray()) : Array.from({ length: n }, (_, i) => i);
    // weld by position
    let min = [1e9, 1e9, 1e9], max = [-1e9, -1e9, -1e9];
    for (let i = 0; i < n; i++) for (let k = 0; k < 3; k++) { min[k] = Math.min(min[k], P[i * 3 + k]); max[k] = Math.max(max[k], P[i * 3 + k]); }
    const size = Math.max(max[0] - min[0], max[1] - min[1], max[2] - min[2]), q = size * 2e-5;
    const key = new Map(), w = new Int32Array(n); let wn = 0;
    for (let i = 0; i < n; i++) {
      const k = Math.round(P[i * 3] / q) + "," + Math.round(P[i * 3 + 1] / q) + "," + Math.round(P[i * 3 + 2] / q);
      let id = key.get(k); if (id === undefined) { id = wn++; key.set(k, id); } w[i] = id;
    }
    const W = new Float64Array(wn * 3);
    for (let i = 0; i < n; i++) { W[w[i] * 3] = P[i * 3]; W[w[i] * 3 + 1] = P[i * 3 + 1]; W[w[i] * 3 + 2] = P[i * 3 + 2]; }
    const tris = [];
    for (let t = 0; t < I.length; t += 3) { const a = w[I[t]], b = w[I[t + 1]], c = w[I[t + 2]]; if (a !== b && b !== c && a !== c) tris.push([a, b, c, t]); }
    const edges = new Map(), nb = Array.from({ length: wn }, () => new Set());
    for (const [a, b, c] of tris) for (const [u, v] of [[a, b], [b, c], [c, a]]) {
      const k = u < v ? u + "_" + v : v + "_" + u; edges.set(k, (edges.get(k) || 0) + 1); nb[u].add(v); nb[v].add(u);
    }
    const pinned = new Uint8Array(wn);
    for (const [k, count] of edges) if (count !== 2) { const [u, v] = k.split("_").map(Number); pinned[u] = pinned[v] = 1; }
    const rough = () => {     // mean angle between neighbouring triangles, weighted by nothing: a plain read of the crumple
      const fn = tris.map(([a, b, c]) => { const ux = W[b*3]-W[a*3], uy = W[b*3+1]-W[a*3+1], uz = W[b*3+2]-W[a*3+2], vx = W[c*3]-W[a*3], vy = W[c*3+1]-W[a*3+1], vz = W[c*3+2]-W[a*3+2];
        let x = uy*vz-uz*vy, y = uz*vx-ux*vz, z = ux*vy-uy*vx; const l = Math.hypot(x, y, z) || 1; return [x/l, y/l, z/l]; });
      const by = new Map(); tris.forEach(([a, b, c], ti) => { for (const [u, v] of [[a, b], [b, c], [c, a]]) { const k = u < v ? u + "_" + v : v + "_" + u; (by.get(k) || by.set(k, []).get(k)).push(ti); } });
      let s = 0, m = 0; for (const l of by.values()) if (l.length === 2) { const d = fn[l[0]][0]*fn[l[1]][0] + fn[l[0]][1]*fn[l[1]][1] + fn[l[0]][2]*fn[l[1]][2]; s += Math.acos(Math.max(-1, Math.min(1, d))) * 180 / Math.PI; m++; }
      return m ? s / m : 0;
    };
    const uvA = prim.getAttribute("TEXCOORD_0"); const UVS = new Float32Array(n * 2); if (uvA) for (let k = 0; k < n; k++) { const e = uvA.getElement(k, [0, 0]); UVS[k*2] = e[0]; UVS[k*2+1] = e[1]; }
    const added = { pos: [], nrm: [], uv: [], idx: [] }, dropped = new Set();
    const before = rough();
    // each long side of the glass is one sheet: fit a plane through its side-facing triangles (twice, dropping the
    // dents the second time) and lay every point those triangles touch onto it. The outline of the band stays.
    let sheets = 0;
    for (const sign of [1, -1]) {
      const fn = (t) => { const [a, b, c] = t; const ux = W[b*3]-W[a*3], uy = W[b*3+1]-W[a*3+1], uz = W[b*3+2]-W[a*3+2], vx = W[c*3]-W[a*3], vy = W[c*3+1]-W[a*3+1], vz = W[c*3+2]-W[a*3+2];
        const x = uy*vz-uz*vy, y = uz*vx-ux*vz, z = ux*vy-uy*vx; const l = Math.hypot(x, y, z) || 1; return [x/l, y/l, z/l, l / 2]; };
      const mid = (min[SIDE] + max[SIDE]) / 2;
      let S = tris.filter((t) => { const f = fn(t); return f[SIDE] * sign > 0.72 && (W[t[0]*3+SIDE] - mid) * sign > 0; });
      const areaS = S.reduce((a, t) => a + fn(t)[3], 0);
      if (areaS < MIN_AREA) continue;
      const others = [0, 1, 2].filter((k) => k !== SIDE);
      let plane = null;
      for (let pass = 0; pass < 3; pass++) {
        // least squares: side = a + b*u + c*v, weighted by area
        let m = [[0,0,0],[0,0,0],[0,0,0]], r = [0,0,0];
        for (const t of S) { const wgt = fn(t)[3]; for (const p of t.slice(0, 3)) { const row = [1, W[p*3+others[0]], W[p*3+others[1]]], val = W[p*3+SIDE];
          if (plane && Math.abs(plane[0] + plane[1]*row[1] + plane[2]*row[2] - val) > 0.02) continue;
          for (let a = 0; a < 3; a++) { r[a] += wgt * row[a] * val; for (let b = 0; b < 3; b++) m[a][b] += wgt * row[a] * row[b]; } } }
        const det = (q) => q[0][0]*(q[1][1]*q[2][2]-q[1][2]*q[2][1]) - q[0][1]*(q[1][0]*q[2][2]-q[1][2]*q[2][0]) + q[0][2]*(q[1][0]*q[2][1]-q[1][1]*q[2][0]);
        const d = det(m); if (Math.abs(d) < 1e-12) break;
        plane = [0, 1, 2].map((k) => det(m.map((row, a) => row.map((val, b) => (b === k ? r[a] : val)))) / d);
      }
      if (!plane) continue;
      // everything lying in that sheet goes, and one clean sheet takes its place: the same outline, read off a 2 cm
      // grid of where the old glass was, grown one cell and set a centimetre inward so its rim tucks behind the paint
      const U = LONG, V = UP, CELL = 0.02, dist = (p) => W[p*3+SIDE] - (plane[0] + plane[1]*W[p*3+others[0]] + plane[2]*W[p*3+others[1]]);
      const gone = new Set(tris.filter((t) => t.slice(0, 3).every((p) => Math.abs(dist(p)) < 0.22 && (W[p*3+SIDE] - mid) * sign > 0)));
      if (!gone.size) continue;
      let u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9;
      for (const t of gone) for (const p of t.slice(0, 3)) { u0 = Math.min(u0, W[p*3+U]); u1 = Math.max(u1, W[p*3+U]); v0 = Math.min(v0, W[p*3+V]); v1 = Math.max(v1, W[p*3+V]); }
      const nu = Math.ceil((u1 - u0) / CELL) + 2, nv = Math.ceil((v1 - v0) / CELL) + 2; u0 -= CELL; v0 -= CELL;
      let grid = new Uint8Array(nu * nv);
      for (const t of gone) {
        const [a, b, c] = t, ax = W[a*3+U], ay = W[a*3+V], bx = W[b*3+U], by = W[b*3+V], cx = W[c*3+U], cy = W[c*3+V];
        const d = (bx-ax)*(cy-ay) - (cx-ax)*(by-ay); if (Math.abs(d) < 1e-10) continue;
        const i0 = Math.floor((Math.min(ax, bx, cx) - u0) / CELL), i1 = Math.floor((Math.max(ax, bx, cx) - u0) / CELL), j0 = Math.floor((Math.min(ay, by, cy) - v0) / CELL), j1 = Math.floor((Math.max(ay, by, cy) - v0) / CELL);
        for (let i = i0; i <= i1; i++) for (let j = j0; j <= j1; j++) {
          const px = u0 + (i + 0.5) * CELL, py = v0 + (j + 0.5) * CELL;
          const w1 = ((bx-px)*(cy-py) - (cx-px)*(by-py)) / d, w2 = ((cx-px)*(ay-py) - (ax-px)*(cy-py)) / d, w3 = 1 - w1 - w2;
          if (w1 >= -0.02 && w2 >= -0.02 && w3 >= -0.02) grid[i * nv + j] = 1;
        }
      }
      // close pinholes and cracks (two cells), then grow one cell
      const grow = (g) => { const o = new Uint8Array(g); for (let i = 1; i < nu - 1; i++) for (let j = 1; j < nv - 1; j++) if (!g[i*nv+j] && (g[(i-1)*nv+j] || g[(i+1)*nv+j] || g[i*nv+j-1] || g[i*nv+j+1])) o[i*nv+j] = 1; return o; };
      const shrink = (g) => { const o = new Uint8Array(g); for (let i = 1; i < nu - 1; i++) for (let j = 1; j < nv - 1; j++) if (g[i*nv+j] && !(g[(i-1)*nv+j] && g[(i+1)*nv+j] && g[i*nv+j-1] && g[i*nv+j+1])) o[i*nv+j] = 0; return o; };
      grid = grow(shrink(shrink(grow(grow(grid)))));
      // specks go: a patch under 0.1 square metre is a stray shard, not a window
      { const seen = new Int32Array(nu * nv).fill(-1); let id = 0;
        for (let c0 = 0; c0 < nu * nv; c0++) { if (!grid[c0] || seen[c0] >= 0) continue; const stack = [c0], cells = []; seen[c0] = id;
          while (stack.length) { const c = stack.pop(); cells.push(c); const ci = Math.floor(c / nv), cj = c % nv;
            for (const [di, dj] of [[1,0],[-1,0],[0,1],[0,-1]]) { const ni = ci + di, nj = cj + dj; if (ni < 0 || nj < 0 || ni >= nu || nj >= nv) continue; const q = ni * nv + nj; if (grid[q] && seen[q] < 0) { seen[q] = id; stack.push(q); } } }
          if (cells.length * CELL * CELL < 0.1) for (const c of cells) grid[c] = 0; id++; } }
      // the tint map runs with height: read how from the glass that is going
      let sv = 0, svv = 0, st = 0, svt = 0, cnt = 0;
      for (let k = 0; k < n; k++) { if (Math.abs(dist(w[k])) > 0.15 || (W[w[k]*3+SIDE] - mid) * sign <= 0) continue; const h = W[w[k]*3+V], tv = UVS[k*2+1]; sv += h; svv += h*h; st += tv; svt += h*tv; cnt++; }
      const slope = cnt > 2 && (cnt*svv - sv*sv) > 1e-9 ? (cnt*svt - sv*st) / (cnt*svv - sv*sv) : 0, icpt = cnt ? (st - slope*sv) / cnt : 0.5;
      // columns with the same runs join into one wide quad
      const runsOf = (i) => { const r = []; let s = -1; for (let j = 0; j <= nv; j++) { const on = j < nv && grid[i*nv+j]; if (on && s < 0) s = j; if (!on && s >= 0) { r.push([s, j]); s = -1; } } return r; };
      let start = 0, prev = JSON.stringify(runsOf(0));
      for (let i = 1; i <= nu; i++) {
        const cur = i < nu ? JSON.stringify(runsOf(i)) : null;
        if (cur === prev) continue;
        for (const [ja, jb] of JSON.parse(prev)) {
          const ua = u0 + start * CELL, ub = u0 + i * CELL, va = v0 + ja * CELL, vb = v0 + jb * CELL;
          const at = (uu, vv) => { const p = [0, 0, 0]; p[U] = uu; p[V] = vv; const o = [uu, vv]; const k0 = others[0] === U ? 0 : 1; p[SIDE] = plane[0] + plane[1]*o[k0] + plane[2]*o[1-k0] - sign * 0.01; return p; };
          const nrm = [0, 0, 0]; nrm[SIDE] = sign; nrm[others[0]] = -plane[1] * sign; nrm[others[1]] = -plane[2] * sign; const nl = Math.hypot(...nrm); nrm.forEach((x, k) => nrm[k] = x / nl);
          const quad = [at(ua, va), at(ub, va), at(ub, vb), at(ua, vb)];
          // wound to face out
          const e1 = quad[1].map((x, k) => x - quad[0][k]), e2 = quad[2].map((x, k) => x - quad[0][k]);
          const fx = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]];
          const order = fx[0]*nrm[0] + fx[1]*nrm[1] + fx[2]*nrm[2] > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
          const base = added.pos.length / 3;
          for (const q of quad) { added.pos.push(...q); added.nrm.push(...nrm); added.uv.push(0.5, Math.max(0.02, Math.min(0.98, icpt + slope * q[V]))); }
          for (const o of order) added.idx.push(base + o);
        }
        start = i; prev = cur;
      }
      // window posts and a sash rail in the body's paint, a few millimetres proud of the glass: a school bus has a
      // row of sash windows, and one long dark band read as a tour coach
      if (PANE > 0) {
        const cols = []; for (let i = 0; i < nu; i++) { const r = runsOf(i).sort((a, b) => (b[1]-b[0]) - (a[1]-a[0]))[0]; cols.push(r && (r[1]-r[0]) * CELL > 0.45 ? r : null); }
        let a = cols.findIndex((c) => c), b = cols.length - 1 - [...cols].reverse().findIndex((c) => c);
        if (a >= 0 && b > a) {
          const len = (b - a) * CELL, count = Math.max(1, Math.round(len / PANE)), step = len / count;
          const flat = (ua, ub, va, vb) => {
            const at = (uu, vv) => { const p = [0, 0, 0]; p[U] = uu; p[V] = vv; const o = [uu, vv]; const k0 = others[0] === U ? 0 : 1; p[SIDE] = plane[0] + plane[1]*o[k0] + plane[2]*o[1-k0] - sign * 0.003; return p; };
            const nrm = [0, 0, 0]; nrm[SIDE] = sign; nrm[others[0]] = -plane[1] * sign; nrm[others[1]] = -plane[2] * sign; const nl = Math.hypot(...nrm); nrm.forEach((x, k) => nrm[k] = x / nl);
            const quad = [at(ua, va), at(ub, va), at(ub, vb), at(ua, vb)];
            const e1 = quad[1].map((x, k) => x - quad[0][k]), e2 = quad[2].map((x, k) => x - quad[0][k]);
            const fx = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]];
            const order = fx[0]*nrm[0] + fx[1]*nrm[1] + fx[2]*nrm[2] > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
            const base = posts.pos.length / 3; for (const q of quad) { posts.pos.push(...q); posts.nrm.push(...nrm); } for (const o of order) posts.idx.push(base + o);
          };
          for (let k = 1; k < count; k++) {
            const i = Math.round(a + k * step / CELL), r = cols[i]; if (!r) continue;
            const uc = u0 + i * CELL; flat(uc - POST / 2, uc + POST / 2, v0 + (r[0] + 1) * CELL, v0 + (r[1] - 1) * CELL);
          }
          // the rail: one strip the length of the band, at the height most of its columns are centred on
          const mids = cols.slice(a, b + 1).filter((c) => c).map((c) => (c[0] + c[1]) / 2).sort((x, y) => x - y), vm = v0 + mids[mids.length >> 1] * CELL;
          flat(u0 + (a + 1) * CELL, u0 + (b - 1) * CELL, vm - RAIL / 2, vm + RAIL / 2);
        }
      }
      for (const t of gone) dropped.add(t[3]);
      sheets++;
    }
    const after = 0;
    let moved = 0;
    for (let i = 0; i < n; i++) { moved = Math.max(moved, Math.hypot(W[w[i]*3] - P[i*3], W[w[i]*3+1] - P[i*3+1], W[w[i]*3+2] - P[i*3+2])); posA.setElement(i, [W[w[i]*3], W[w[i]*3+1], W[w[i]*3+2]]); }
    // normals: per corner, the area weighted mean of the faces round its welded point that lie within the crease angle
    const fnA = [], faceOf = Array.from({ length: wn }, () => []);
    tris.forEach(([a, b, c], ti) => { const ux = W[b*3]-W[a*3], uy = W[b*3+1]-W[a*3+1], uz = W[b*3+2]-W[a*3+2], vx = W[c*3]-W[a*3], vy = W[c*3+1]-W[a*3+1], vz = W[c*3+2]-W[a*3+2];
      fnA.push([uy*vz-uz*vy, uz*vx-ux*vz, ux*vy-uy*vx]); faceOf[a].push(ti); faceOf[b].push(ti); faceOf[c].push(ti); });
    const unit = (v) => { const l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0]/l, v[1]/l, v[2]/l]; };
    const nrmA = prim.getAttribute("NORMAL");
    if (nrmA) {
      const acc = new Float64Array(n * 3);
      tris.forEach(([a, b, c, t], ti) => { const f = unit(fnA[ti]);
        [I[t], I[t + 1], I[t + 2]].forEach((vi) => { for (const tj of faceOf[w[vi]]) { const g = unit(fnA[tj]); if (f[0]*g[0] + f[1]*g[1] + f[2]*g[2] >= CREASE) { acc[vi*3] += fnA[tj][0]; acc[vi*3+1] += fnA[tj][1]; acc[vi*3+2] += fnA[tj][2]; } } }); });
      for (let i = 0; i < n; i++) { const u = unit([acc[i*3], acc[i*3+1], acc[i*3+2]]); if (acc[i*3] || acc[i*3+1] || acc[i*3+2]) nrmA.setElement(i, u); }
    }
    // the glass that stays (windscreen, rear, door corners) keeps its corners; the dropped triangles go and the new
    // sheets are added on the end
    if (added.idx.length) {
      const keepIdx = []; for (let t = 0; t < I.length; t += 3) if (!dropped.has(t)) keepIdx.push(I[t], I[t+1], I[t+2]);
      const total = n + added.pos.length / 3;
      const grow = (acc, extra, size, fill) => { if (!acc) return; const a = acc.getArray(), b = new Float32Array(total * size); b.set(a); if (extra) b.set(extra, n * size); else if (fill) for (let q = n * size; q < b.length; q++) b[q] = fill; acc.setArray(b); };
      for (const sem of prim.listSemantics()) {
        const acc = prim.getAttribute(sem);
        if (acc.getArray().constructor !== Float32Array) throw new Error("glass " + sem + " is not float");
        grow(acc, sem === "POSITION" ? added.pos : sem === "NORMAL" ? added.nrm : sem === "TEXCOORD_0" ? added.uv : null, acc.getElementSize(), 0);
      }
      const all = keepIdx.concat(added.idx.map((x) => x + n));
      idxA.setArray(total > 65535 ? Uint32Array.from(all) : Uint16Array.from(all));
    }
    report.push(`${mesh.getName()}: ${n} corners, ${wn} points, ${sheets} sides rebuilt flat (crumple was ${before.toFixed(1)} deg between neighbours), ${dropped.size} old triangles out, ${added.idx.length / 3} new in`);
  }
}
// the posts join the body's paint, coloured from the middle of its largest flat side panel
if (posts.idx.length) {
  let paint = null; for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) if (prim.getMaterial() && prim.getMaterial().getName() === "paint") paint = prim;
  if (!paint) throw new Error("no paint to make the posts from");
  const pa = paint.getAttribute("POSITION"), ua = paint.getAttribute("TEXCOORD_0"), ia = paint.getIndices().getArray();
  let best = 0, uv = [0.5, 0.5];
  for (let t = 0; t < ia.length; t += 3) {
    const A = pa.getElement(ia[t], [0,0,0]), B = pa.getElement(ia[t+1], [0,0,0]), C = pa.getElement(ia[t+2], [0,0,0]);
    const e1 = B.map((x, k) => x - A[k]), e2 = C.map((x, k) => x - A[k]);
    const f = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]], l = Math.hypot(...f);
    if (l > best && Math.abs(f[SIDE]) / l > 0.95) { best = l; const a = ua.getElement(ia[t], [0,0]), b = ua.getElement(ia[t+1], [0,0]), c = ua.getElement(ia[t+2], [0,0]); uv = [(a[0]+b[0]+c[0]) / 3, (a[1]+b[1]+c[1]) / 3]; }
  }
  const n0 = pa.getCount(), extra = posts.pos.length / 3, total = n0 + extra;
  for (const sem of paint.listSemantics()) {
    const acc = paint.getAttribute(sem), size = acc.getElementSize(), b = new Float32Array(total * size); b.set(acc.getArray());
    if (sem === "POSITION") b.set(posts.pos, n0 * size); else if (sem === "NORMAL") b.set(posts.nrm, n0 * size);
    else if (sem === "TEXCOORD_0") for (let k = 0; k < extra; k++) { b[(n0 + k) * 2] = uv[0]; b[(n0 + k) * 2 + 1] = uv[1]; }
    acc.setArray(b);
  }
  const all = Array.from(ia).concat(posts.idx.map((x) => x + n0));
  paint.getIndices().setArray(total > 65535 ? Uint32Array.from(all) : Uint16Array.from(all));
  report.push(`${posts.idx.length / 6} posts and rails in the paint`);
}
await io.write(dst, doc);
console.log(src.split("/").pop() + " | " + (report.join(" | ") || "no glass mesh"));
