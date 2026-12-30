#!/usr/bin/env python3
"""The tow truck's back end cleared (Matthew, Dec 29: "we should do away with the chains ... wheel arm instead"): off come the cables that
hung in the air, the jib that stood on the lift and the fixed lift arms. The boom, its ram and the bed stay. The wheel arm that takes a
car by its front tires is made in the game (WheelLift.cs), so it can reach, close and lift.
  python3 tools/cars/tow_truck_back.py      (from the project's root; run once)"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from finish_car import load, save, M
for f in (M + 'tow-truck.glb', M + 'LOD1/tow-truck.glb'):
    j, parts = load(f); lo, hi = 9, -9
    for q in parts:
        P, I = q['P'], q['I']
        if j['meshes'][q['mesh']]['name'] == 'body':
            x, y, z = np.abs(P[:, 0]), P[:, 1], P[:, 2]
            low = (z < -2.6) & (y < .8); jib = (z < -2.86) & (y < 2.37)
            over = (z > -2.68) & (z < -.38) & (y > 2.6 - (z + 2.6) * .2136 - .06) & (x > .2); to_rack = (z > .17) & (z < 1.12) & (y > 2.12) & (y < 2.47) & (x < .62)
            bad = low | jib; wire = over | to_rack; go = bad[I].any(1) | wire[I].any(1); I = I[~go]
            print(f, q['mat'], 'faces', len(q['I']), 'off', int(go.sum()))
            use, at = np.unique(I, return_inverse=True); q.update(P=P[use], N=q['N'][use], U=q['U'][use], I=at.reshape(-1, 3))
            if len(use): lo, hi = min(lo, P[use, 2].min()), max(hi, P[use, 2].max())
    print('  now', lo, hi, 'long', hi - lo, 'middle', (lo + hi) / 2); parts = [q for q in parts]; save(f, j, parts)
