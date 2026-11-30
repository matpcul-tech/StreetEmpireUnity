// Flattens the long side glass of a bus or van. Meshy leaves a side window band crushed: creased panes, bent posts,
// torn edges, so up close it reads as dented sheet metal (phone, build 4d5af48, the school bus). Each long side
// of the glass mesh is one sheet in the real thing, so a plane is fitted through its side-facing triangles and every
// point they touch is laid onto it. The outline of the band stays where it is. Normals are then rebuilt, soft across
// a sheet and hard at a real corner. (Relaxing the mesh instead, rim held, did not work: the glass is in too many
// loose pieces, and points wandered a metre.)
// Only the glass positions and normals change: every other byte of the model stays as it was.
// usage: node flat_glass.mjs in.glb out.glb [axis across the vehicle: 0 x, 1 y, 2 z] [pane width, m: posts, rail, sill, header] [body colour map: clean stripes]
// The ends (windscreen and rear glass) take a second run with the axis set to the vehicle's length and ENDS=+ or
// ENDS=- naming the side of that axis the rear is on: the rear gets jambs, a deep sill and posts (a wall with windows
// and a door light, not one torn sheet), the windscreen thin boards round it and one centre post, neither a rail.
// PAINT_AXIS names the across axis again so the boards take the side panels' yellow.
// PAINT_UV=u,v names the texel the boards take when the largest side panel is not the colour wanted.
// REAR_PANES, REAR_JAMB and REAR_SILL shape the rear wall: a school bus has three wide lights there (one in the
// emergency door), a city bus one. Small square ones read as an armored car's plate windows (phone, build d35420e).
// RAISE (metres) lifts the side windows' sill up the glass, for short windows over deep paint.
// A city bus: wide panes with NORAIL=1 (no sash rail) and HEADER / SILL in metres for a deeper board over a torn edge.
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { MeshoptDecoder, MeshoptEncoder } from "meshoptimizer";
const [src, dst, stepsArg, paneArg, mapArg] = process.argv.slice(2);
const DARK = 70;   // a point of the colour map this dark or darker (0 to 255) is stripe, not paint
const PANE = parseFloat(paneArg || "0"), POST = 0.075, RAIL = 0.035;   // pane width in metres: 0 for no posts
const ENDS = process.env.ENDS === "+" ? 1 : process.env.ENDS === "-" ? -1 : 0, PAINT_AXIS = process.env.PAINT_AXIS !== undefined ? parseInt(process.env.PAINT_AXIS, 10) : null;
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
      if (areaS < (ENDS ? 0.6 : MIN_AREA)) { report.push(`side ${sign}: only ${areaS.toFixed(2)} m2 faces that way`); continue; }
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
      // the rear wall: the shards and wedges round the window go too (anything near that end that does not face
      // out of a long side), so the new sheet and its boards stand in for the whole torn opening
      if (ENDS !== 0 && sign === ENDS) { const AC = others.find((k) => k !== UP);
        for (const t of tris) { if (gone.has(t)) continue; const f = fn(t);
          if (Math.abs(f[AC]) < 0.9 && t.slice(0, 3).every((p) => dist(p) * sign > -0.5 && dist(p) * sign < 0.4 && (W[p*3+SIDE] - mid) * sign > 0)) gone.add(t); } }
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
      // CAP: the sheet stops a hand above the usual head of the band and below its usual foot. What ran on past
      // that were the model's shards up the roof and down the panel (phone, build d88c8be: "window triangles run over").
      if (process.env.CAP) { const hs = [], fs2 = [];
        for (let i = 0; i < nu; i++) { let best = null, s0 = -1; for (let j = 0; j <= nv; j++) { const on = j < nv && grid[i*nv+j]; if (on && s0 < 0) s0 = j; if (!on && s0 >= 0) { if (!best || j - s0 > best[1] - best[0]) best = [s0, j]; s0 = -1; } } if (best && (best[1] - best[0]) * CELL > 0.45) { fs2.push(best[0]); hs.push(best[1]); } }
        if (hs.length) { hs.sort((x, y) => x - y); fs2.sort((x, y) => x - y); const top = hs[hs.length >> 1] + 3, bot = fs2[fs2.length >> 1] - 3;
          for (let i = 0; i < nu; i++) for (let j = 0; j < nv; j++) if (j >= top || j < bot) grid[i*nv+j] = 0; } }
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
          const rear = ENDS !== 0 && sign === ENDS, front = ENDS !== 0 && !rear;
          const RAISE = ENDS ? 0 : parseFloat(process.env.RAISE || "0");   // the sill board climbs this far up the glass: a real bus's windows are short, with deep paint under them
          const SILL = rear ? parseFloat(process.env.REAR_SILL || "0.45") : front ? 0.08 : parseFloat(process.env.SILL || "0.2"), HEADER = front ? 0.08 : parseFloat(process.env.HEADER || "0.12"), JAMB = rear ? parseFloat(process.env.REAR_JAMB || "0.3") : front ? 0.1 : 0;
          const len = (b - a) * CELL, count = front ? 2 : rear && process.env.REAR_PANES ? parseInt(process.env.REAR_PANES, 10) : Math.max(1, Math.round(len / PANE)), step = len / count;
          // boards that cross are set a millimetre apart, so none flickers through another
          // an end's boards stop inside the side panels (their own width near that end: a mirror or a bumper end
          // stands wider and is left out)
          let uLim = Infinity;
          if (ENDS !== 0) { const wide = [];
            for (const m2 of doc.getRoot().listMeshes()) for (const p2 of m2.listPrimitives()) { if (!p2.getMaterial() || p2.getMaterial().getName() !== "paint") continue; const pp = p2.getAttribute("POSITION");
              for (let q = 0; q < pp.getCount(); q++) { const e = pp.getElement(q, [0, 0, 0]); if (Math.abs(e[SIDE] - plane[0]) < 0.7) wide.push(Math.abs(e[U])); } }
            wide.sort((x, y) => x - y); if (wide.length) uLim = wide[Math.floor(wide.length * 0.9)] - 0.015; }
          const flat = (ua, ub, va, vb, inset = 0.003) => {
            ua = Math.max(ua, -uLim); ub = Math.min(ub, uLim); if (ub - ua < 0.01) return;
            const at = (uu, vv) => { const p = [0, 0, 0]; p[U] = uu; p[V] = vv; const o = [uu, vv]; const k0 = others[0] === U ? 0 : 1; p[SIDE] = plane[0] + plane[1]*o[k0] + plane[2]*o[1-k0] - sign * inset; return p; };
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
          const mids = cols.slice(a, b + 1).filter((c) => c).map((c) => (c[0] + c[1]) / 2).sort((x, y) => x - y), vm = v0 + mids[mids.length >> 1] * CELL + RAISE / 2;
          if (!ENDS && !process.env.NORAIL) flat(u0 + (a + 1) * CELL, u0 + (b - 1) * CELL, vm - RAIL / 2, vm + RAIL / 2);
          if (JAMB > 0)
          {
            // a board up each side of an end window: the opening there is the body's torn skin, in wedges
            // up to the usual head of the opening, not its highest shard: the roof rounds off at the corners
            const all = cols.slice(a, b + 1).filter((c) => c), heads = all.map((c) => c[1]).sort((x, y) => x - y), top = v0 + Math.max(...heads) * CELL + 0.02;
            const lo = v0 + Math.min(...all.map((c) => c[0])) * CELL - 0.02, hi = Math.min(top, v0 + heads[heads.length >> 1] * CELL + 0.08);
            // the rear's run out a hand's width more, over the gap the torn corner leaves, and stop inside the side panels
            const out = rear ? 0.17 : 0.04;
            {
              // and a return from each board's outer edge forward to the side panel, so the open corner shows paint
              const half = uLim + 0.015;
              for (const sd of [-1, 1])
              {
                const ue = sd < 0 ? Math.max(u0 + a * CELL - out, -uLim) : Math.min(u0 + b * CELL + out, uLim), uo = sd * (half - 0.015); if (Math.abs(uo) <= Math.abs(ue)) continue;
                const pt = (uu, vv, back) => { const p = [0, 0, 0]; p[U] = uu; p[V] = vv; const o = [uu, vv]; const k0 = others[0] === U ? 0 : 1; p[SIDE] = plane[0] + plane[1]*o[k0] + plane[2]*o[1-k0] - sign * (0.001 + back); return p; };
                const quad = [pt(ue, lo, 0), pt(uo, lo, 0.45), pt(uo, hi, 0.45), pt(ue, hi, 0)];
                const nrm = [0, 0, 0]; nrm[SIDE] = sign * 0.6; nrm[U] = sd * 0.8;
                const e1 = quad[1].map((x, k) => x - quad[0][k]), e2 = quad[2].map((x, k) => x - quad[0][k]);
                const fx = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]];
                const order = fx[0]*nrm[0] + fx[1]*nrm[1] + fx[2]*nrm[2] > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
                const base = posts.pos.length / 3; for (const q of quad) { posts.pos.push(...q); posts.nrm.push(...nrm); } for (const o of order) posts.idx.push(base + o);
              }
            }
            flat(u0 + a * CELL - out, u0 + a * CELL + JAMB, lo, hi, 0.001); flat(u0 + b * CELL - JAMB, u0 + b * CELL + out, lo, hi, 0.001);
          }
          // a sill and a header in the same paint. The opening the glass shows through is the torn edge of the body's
          // own skin, so the foot of the windows ran up and down by a hand's width (phone, build 9d42858). A board
          // along the foot with a straight top, and one along the head with a straight bottom, give the row a true
          // line. Where the band steps (the door end) each stretch gets its own.
          const pct = (list, q) => { const o = [...list].sort((x, y) => x - y); return o[Math.min(o.length - 1, Math.max(0, Math.floor(o.length * q)))]; };
          const win = Math.round(0.6 / CELL), level = (k, i) => { const l = []; for (let j = Math.max(a, i - win); j <= Math.min(b, i + win); j++) if (cols[j]) l.push(cols[j][k]); return l.length ? pct(l, 0.5) : null; };
          let seg = a;
          for (let i = a + 1; i <= b + 1; i++) {
            const la = i <= b ? level(0, i) : null, lb = level(0, i - 1), ta = i <= b ? level(1, i) : null, tb = level(1, i - 1);
            const brk = i > b || la === null || lb === null || Math.abs(la - lb) * CELL > 0.05 || Math.abs(ta - tb) * CELL > 0.05;
            if (!brk) continue;
            const part = cols.slice(seg, i).filter((c) => c);
            if (part.length * CELL > 0.4) {
              const foot = v0 + (pct(part.map((c) => c[0]), 0.93) + 1) * CELL, head = v0 + (pct(part.map((c) => c[1]), 0.07) - 1) * CELL;
              if (head - foot > 0.3) { flat(u0 + seg * CELL, u0 + i * CELL, foot - (rear ? 0.1 : SILL), foot + (rear ? SILL - 0.1 : RAISE), ENDS ? 0.002 : 0.003); flat(u0 + seg * CELL, u0 + i * CELL, head - (rear ? 0.12 : 0), rear ? Math.max(head + HEADER, Math.min(head + 0.15, v0 + Math.max(...part.map((c) => c[1])) * CELL)) : head + HEADER, ENDS ? 0.002 : 0.003); }
            }
            seg = i;
          }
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
// the rear wall again: the body mesh carries glass shards of its own round the window (slivers across the wall, a
// wedge down each corner). Within reach of that end they go; the lamp lenses are another material and stay.
if (ENDS !== 0) for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) {
  if (isGlass(mesh.getName()) || !isGlass(prim.getMaterial() && prim.getMaterial().getName())) continue;
  const pa = prim.getAttribute("POSITION"), ia = Array.from(prim.getIndices().getArray()); let end = -1e9;
  for (let i = 0; i < pa.getCount(); i++) end = Math.max(end, pa.getElement(i, [0, 0, 0])[SIDE] * ENDS);
  const keep = []; let out = 0;
  for (let t = 0; t < ia.length; t += 3) { if ([0, 1, 2].every((k) => pa.getElement(ia[t + k], [0, 0, 0])[SIDE] * ENDS > end - 0.6)) out++; else keep.push(ia[t], ia[t + 1], ia[t + 2]); }
  if (out && keep.length === 0) { mesh.removePrimitive(prim); report.push(`${out} glass shards off the rear of the body`); continue; }
  if (out) { prim.getIndices().setArray(pa.getCount() > 65535 ? Uint32Array.from(keep) : Uint16Array.from(keep)); report.push(`${out} glass shards off the rear of the body`); }
}
// The black stripes down each side are painted in the body's colour map, on skin that is creased, so they come out
// with ragged edges, breaks and a wander (phone, build 9d42858). The map is read back through the side triangles
// onto a 2 cm grid; a stripe is a band of rows that is dark along a good part of the bus. A clean strip is laid
// over each, a few millimetres proud: straight edges, the band's own height, and only along the stretches where
// the old stripe ran (so none crosses a wheel arch). It takes its black from the darkest point found in the band.
const stripes = { pos: [], nrm: [], idx: [] };
let darkUv = null, darkest = 255;
let map = null;
if (mapArg) { const sharp = (await import("sharp")).default; const { data, info } = await sharp(mapArg).removeAlpha().raw().toBuffer({ resolveWithObject: true }); map = { data, w: info.width, h: info.height }; }
const lum = (u, v) => { const x = Math.min(map.w - 1, Math.max(0, Math.floor((u - Math.floor(u)) * map.w))), y = Math.min(map.h - 1, Math.max(0, Math.floor((v - Math.floor(v)) * map.h))), o = (y * map.w + x) * 3; return 0.3 * map.data[o] + 0.59 * map.data[o + 1] + 0.11 * map.data[o + 2]; };
if (map) for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) {
  if (!prim.getMaterial() || prim.getMaterial().getName() !== "paint") continue;
  const pa = prim.getAttribute("POSITION"), ta = prim.getAttribute("TEXCOORD_0"), ia = prim.getIndices().getArray(), UP = 1, LONG = SIDE === 0 ? 2 : 0, CELL = 0.02;
  const P = (i) => pa.getElement(i, [0, 0, 0]).concat(ta.getElement(i, [0, 0]));
  let lo = 1e9, hi = -1e9; for (let i = 0; i < pa.getCount(); i++) { const x = P(i)[SIDE]; lo = Math.min(lo, x); hi = Math.max(hi, x); }
  const mid = (lo + hi) / 2;
  for (const sign of [1, -1]) {
    const T = [];
    for (let t = 0; t < ia.length; t += 3) {
      const A = P(ia[t]), B = P(ia[t+1]), C = P(ia[t+2]);
      const e1 = B.map((x, k) => x - A[k]), e2 = C.map((x, k) => x - A[k]);
      const f = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]], l = Math.hypot(...f) || 1;
      if (f[SIDE] / l * sign > 0.8 && (A[SIDE] - mid) * sign > 0) T.push([A, B, C, l / 2]);
    }
    if (T.reduce((x, t) => x + t[3], 0) < 2) continue;
    // the side panel there: across = a + b * height, least squares over the triangles' corners
    let sw = 0, sv = 0, svv = 0, sx = 0, svx = 0;
    for (const t of T) for (const q of t.slice(0, 3)) { sw += t[3]; sv += t[3]*q[UP]; svv += t[3]*q[UP]*q[UP]; sx += t[3]*q[SIDE]; svx += t[3]*q[UP]*q[SIDE]; }
    const den = sw*svv - sv*sv, pb = Math.abs(den) > 1e-9 ? (sw*svx - sv*sx) / den : 0, pa0 = (sx - pb*sv) / sw;
    let u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9;
    for (const t of T) for (const q of t.slice(0, 3)) { u0 = Math.min(u0, q[LONG]); u1 = Math.max(u1, q[LONG]); v0 = Math.min(v0, q[UP]); v1 = Math.max(v1, q[UP]); }
    const nu = Math.ceil((u1 - u0) / CELL) + 1, nv = Math.ceil((v1 - v0) / CELL) + 1, grid = new Uint8Array(nu * nv);
    for (const [A, B, C] of T) {
      const ax = A[LONG], ay = A[UP], bx = B[LONG], by = B[UP], cx = C[LONG], cy = C[UP], d = (bx-ax)*(cy-ay) - (cx-ax)*(by-ay); if (Math.abs(d) < 1e-10) continue;
      const i0 = Math.max(0, Math.floor((Math.min(ax, bx, cx) - u0) / CELL)), i1 = Math.min(nu - 1, Math.floor((Math.max(ax, bx, cx) - u0) / CELL)), j0 = Math.max(0, Math.floor((Math.min(ay, by, cy) - v0) / CELL)), j1 = Math.min(nv - 1, Math.floor((Math.max(ay, by, cy) - v0) / CELL));
      for (let i = i0; i <= i1; i++) for (let j = j0; j <= j1; j++) {
        const px = u0 + (i + 0.5) * CELL, py = v0 + (j + 0.5) * CELL, w1 = ((bx-px)*(cy-py) - (cx-px)*(by-py)) / d, w2 = ((cx-px)*(ay-py) - (ax-px)*(cy-py)) / d;
        const w3 = 1 - w1 - w2; if (w1 < -0.05 || w2 < -0.05 || w3 < -0.05) continue;
        const tu = w1 * A[3] + w2 * B[3] + w3 * C[3], tv = w1 * A[4] + w2 * B[4] + w3 * C[4], L = lum(tu, tv);
        if (L < DARK) { grid[i * nv + j] = 1; if (L < darkest) { darkest = L; darkUv = [tu, tv]; } }
      }
    }
    // rows the marking fills along a good part of the bus are a stripe; neighbouring rows make one band
    const rows = Array.from({ length: nv }, (_, j) => { let c = 0; for (let i = 0; i < nu; i++) c += grid[i * nv + j]; return c; });
    const need = Math.max(...rows) * 0.35, bands = []; let s0 = -1;
    for (let j = 0; j <= nv; j++) { const on = j < nv && rows[j] >= need; if (on && s0 < 0) s0 = j; if (!on && s0 >= 0) { bands.push([s0, j]); s0 = -1; } }
    for (const [ja, jb] of bands) {
      if ((jb - ja) * CELL > 0.3 || (jb - ja) < 2) continue;      // a dark panel, not a stripe; or a hair
      const on = Array.from({ length: nu }, (_, i) => { let c = 0; for (let j = Math.max(0, ja - 2); j < Math.min(nv, jb + 2); j++) c += grid[i * nv + j]; return c >= (jb - ja) * 0.4; });
      for (let pass = 0; pass < 8; pass++) for (let i = 1; i < nu - 1; i++) if (!on[i] && on[i - 1] && on.slice(i + 1, i + 9).some((x) => x)) on[i] = true;   // close breaks up to 16 cm
      let r0 = -1;
      for (let i = 0; i <= nu; i++) {
        const o = i < nu && on[i]; if (o && r0 < 0) r0 = i;
        if (!o && r0 >= 0) {
          if ((i - r0) * CELL > 0.6) {
            const ua = u0 + r0 * CELL, ub = u0 + i * CELL, va = v0 + ja * CELL - 0.008, vb = v0 + jb * CELL + 0.008;
            const at = (uu, vv) => { const q = [0, 0, 0]; q[LONG] = uu; q[UP] = vv; q[SIDE] = pa0 + pb * vv + sign * 0.007; return q; };
            const nrm = [0, 0, 0]; nrm[SIDE] = sign; nrm[UP] = -pb * sign; const nl = Math.hypot(...nrm); nrm.forEach((x, k) => nrm[k] = x / nl);
            const quad = [at(ua, va), at(ub, va), at(ub, vb), at(ua, vb)];
            const e1 = quad[1].map((x, k) => x - quad[0][k]), e2 = quad[2].map((x, k) => x - quad[0][k]);
            const fx = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]];
            const order = fx[0]*nrm[0] + fx[1]*nrm[1] + fx[2]*nrm[2] > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
            const base = stripes.pos.length / 3; for (const q of quad) { stripes.pos.push(...q); stripes.nrm.push(...nrm); } for (const k of order) stripes.idx.push(base + k);
          }
          r0 = -1;
        }
      }
    }
  }
}
// new flat pieces join a material already on the body, coloured from the middle of that material's largest side-facing triangle
const join = (name, extraSet, what, fixedUv) => {
  if (!extraSet.idx.length) return;
  let target = null; for (const mesh of doc.getRoot().listMeshes()) for (const prim of mesh.listPrimitives()) if (prim.getMaterial() && prim.getMaterial().getName() === name) target = prim;
  if (!target) throw new Error("no " + name + " on the body");
  const pa = target.getAttribute("POSITION"), ua = target.getAttribute("TEXCOORD_0"), ia = target.getIndices().getArray();
  let best = 0, uv = fixedUv || [0.5, 0.5];
  if (!fixedUv) for (let t = 0; t < ia.length; t += 3) {
    const A = pa.getElement(ia[t], [0,0,0]), B = pa.getElement(ia[t+1], [0,0,0]), C = pa.getElement(ia[t+2], [0,0,0]);
    const e1 = B.map((x, k) => x - A[k]), e2 = C.map((x, k) => x - A[k]);
    const f = [e1[1]*e2[2]-e1[2]*e2[1], e1[2]*e2[0]-e1[0]*e2[2], e1[0]*e2[1]-e1[1]*e2[0]], l = Math.hypot(...f);
    if (l > best && Math.abs(f[PAINT_AXIS ?? SIDE]) / l > 0.9) { best = l; const a = ua.getElement(ia[t], [0,0]), b = ua.getElement(ia[t+1], [0,0]), c = ua.getElement(ia[t+2], [0,0]); uv = [(a[0]+b[0]+c[0]) / 3, (a[1]+b[1]+c[1]) / 3]; }
  }
  const n0 = pa.getCount(), extra = extraSet.pos.length / 3, total = n0 + extra;
  for (const sem of target.listSemantics()) {
    const acc = target.getAttribute(sem), size = acc.getElementSize(), b = new Float32Array(total * size); b.set(acc.getArray());
    if (sem === "POSITION") b.set(extraSet.pos, n0 * size); else if (sem === "NORMAL") b.set(extraSet.nrm, n0 * size);
    else if (sem === "TEXCOORD_0") for (let k = 0; k < extra; k++) { b[(n0 + k) * 2] = uv[0]; b[(n0 + k) * 2 + 1] = uv[1]; }
    acc.setArray(b);
  }
  const all = Array.from(ia).concat(extraSet.idx.map((x) => x + n0));
  target.getIndices().setArray(total > 65535 ? Uint32Array.from(all) : Uint16Array.from(all));
  report.push(`${extraSet.idx.length / 6} ${what}`);
};
join("paint", posts, "posts, rails, sills and headers in the paint", process.env.PAINT_UV ? process.env.PAINT_UV.split(",").map(parseFloat) : undefined);
join("paint", stripes, "clean stripes over the painted ones", darkUv);
await io.write(dst, doc);
console.log(src.split("/").pop() + " | " + (report.join(" | ") || "no glass mesh"));
