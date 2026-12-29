#!/usr/bin/env python3
"""Matthew's scene props (Meshy, branch asset-handoff/2026-12-29) made ready for the phone: one small mesh block each, in metres and
standing on the floor where the scene wants it, and its pictures taken down from the originals. PropModel.cs reads them.
  python3 -I tools/props/pack_prop.py <folder with the .glb files> Assets/Resources
prop-<name>.bytes: corners, indices (int32 each), per corner 8 floats (place, normal, uv), then the indices."""
import sys, json, struct, numpy as np, cv2
T = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}; N = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}
# file, name, which way it turns (to x, y, z of the game), size in x and z, heights (from: to, straight between them), color picture
JOBS = [
    # the pillow to +z; its folding legs let down so the sheet is at 0.78 m, the wheels and the bed as they were
    ('ambulance-stretcher', 'stretcher', lambda v: np.stack([-v[:, 2], v[:, 1], -v[:, 0]], 1), (1.05, 1.05), [(-.5323, 0), (-.33, .212), (.2, .5227), (.445, .78), (.526, .865)], 2048),
    # the bar on the side he sits (+z); a table's height, and the bar lower over it
    ('interview-table', 'table', lambda v: np.stack([v[:, 0], v[:, 1], -v[:, 2]], 1), (.788, .72), [(-.5209, 0), (.3525, .765), (.5206, .865)], 2048),
    # its back to +z, its seat at 0.46 m
    ('interview-chair', 'chair', lambda v: np.stack([v[:, 0], v[:, 1], -v[:, 2]], 1), (.41, .41), [(-.952, 0), (.952, .781)], 1024)]
for file, name, turn, (sx, sz), steps, size in JOBS:
    b = open(f'{sys.argv[1]}/{file}.glb', 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); b = b[20 + n + 8:]; out = sys.argv[2]
    def read(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; c, t = N[a['type']], np.dtype(T[a['componentType']]); s = v.get('byteStride', c * t.itemsize); o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        return np.stack([np.frombuffer(b, t, c, o + k * s) for k in range(a['count'])])
    p = j['meshes'][0]['primitives'][0]; P, Q, U, I = [read(p['attributes'][k]).astype(np.float64) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')] + [read(p['indices']).reshape(-1)]
    assert not any(k in j['nodes'][0] for k in ('rotation', 'scale', 'matrix')); P, Q = turn(P), turn(Q); a, c = np.array(steps, float).T
    slope = (np.diff(c) / np.diff(a))[np.clip(np.searchsorted(a, P[:, 1]) - 1, 0, len(a) - 2)]; P = np.stack([P[:, 0] * sx, np.interp(P[:, 1], a, c), P[:, 2] * sz], 1); Q = Q / np.stack([np.full(len(P), sx), slope, np.full(len(P), sz)], 1); Q /= np.linalg.norm(Q, axis=1, keepdims=True)
    I = I.reshape(-1, 3)[:, ::-1].copy(); f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); good = (np.einsum('ij,ij->i', f, Q[I].mean(1)) > 0).mean(); print(name, 'faces out', round(good, 3)); assert good > .95; I = I.reshape(-1)
    V = np.concatenate([P, Q, U[:, :1], 1 - U[:, 1:]], 1).astype('<f4'); print('  ', len(V), 'corners', len(I) // 3, 'triangles, from', P.min(0).round(3), 'to', P.max(0).round(3))
    open(f'{out}/prop-{name}.bytes', 'wb').write(struct.pack('<ii', len(V), len(I)) + V.tobytes() + I.astype('<i4').tobytes())
    def picture(slot): v = j['bufferViews'][j['images'][j['textures'][slot['index']]['source']]['bufferView']]; return cv2.imdecode(np.frombuffer(b, np.uint8, v['byteLength'], v.get('byteOffset', 0)), 1)
    m = j['materials'][0]; pbr = m['pbrMetallicRoughness']; small = lambda im, k: cv2.resize(im, (k, k), interpolation=cv2.INTER_AREA); mr = small(picture(pbr['metallicRoughnessTexture']), 512); print('   metal', (mr[..., 0].mean() / 255).round(2), 'rough', (mr[..., 1].mean() / 255).round(2))
    # metal in red, smooth in alpha, the way the shader reads it
    gloss = np.zeros((512, 512, 4), np.uint8); gloss[..., 2] = mr[..., 0]; gloss[..., 3] = 255 - mr[..., 1]; base = small(picture(pbr['baseColorTexture']), size); bump = small(picture(m['normalTexture']), 1024)
    for part, im, how in (('color', base, ('.jpg', [cv2.IMWRITE_JPEG_QUALITY, 88])), ('normal', bump, ('.jpg', [cv2.IMWRITE_JPEG_QUALITY, 90])), ('gloss', gloss, ('.png', []))): open(f'{out}/prop-{name}-{part}.bytes', 'wb').write(cv2.imencode(how[0], im, how[1])[1].tobytes())
