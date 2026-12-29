#!/usr/bin/env python3
"""Matthew's V8 (Meshy, branch asset-handoff/v8-engine) made ready for the phone: the mesh as one small block and its pictures taken
down from 4096. MotorModel.cs reads them.
  python3 tools/cars/pack_motor.py v8-engine.glb Assets/Resources
motor-v8.bytes: corners, indices (int32 each), then per corner 8 floats: place, normal, uv. The pulleys point at +z, up is +y, the
crank runs through x = 0, its top is at y = 0 and it is one metre long."""
import sys, json, struct, numpy as np, cv2
b = open(sys.argv[1], 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); b = b[20 + n + 8:]; out = sys.argv[2]
T = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}; N = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}
def read(i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; c, t = N[a['type']], np.dtype(T[a['componentType']]); s = v.get('byteStride', c * t.itemsize); o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    return np.stack([np.frombuffer(b, t, c, o + k * s) for k in range(a['count'])])
p = j['meshes'][0]['primitives'][0]; P, Q, U, I = [read(p['attributes'][k]).astype(np.float32) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')] + [read(p['indices']).reshape(-1)]
assert not any(k in j['nodes'][0] for k in ('rotation', 'scale', 'matrix')), 'the node turns the mesh: bake that in first'
turn = lambda v: v[:, [2, 1, 0]]          # glTF is right handed with the pulleys at +x; this is left handed with them at +z, and not mirrored
P, Q = turn(P), turn(Q); lo, hi = P.min(0), P.max(0); s = 1 / (hi[2] - lo[2]); P = (P - [(lo[0] + hi[0]) / 2, hi[1], (lo[2] + hi[2]) / 2]) * s
# swapping two axes turns every face over: turn them back, so the outside is the side that shows
I = I.reshape(-1, 3)[:, ::-1].copy(); f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); good = (np.einsum('ij,ij->i', f, Q[I].mean(1)) > 0).mean(); print('faces out', round(good, 3)); assert good > 0.95; I = I.reshape(-1)
V = np.concatenate([P, Q, U[:, :1], 1 - U[:, 1:]], 1).astype('<f4'); print(len(V), 'corners', len(I) // 3, 'triangles', 'size', np.ptp(P, 0).round(3))
open(out + '/motor-v8.bytes', 'wb').write(struct.pack('<ii', len(V), len(I)) + V.tobytes() + I.astype('<i4').tobytes())
def picture(slot): v = j['bufferViews'][j['images'][j['textures'][slot['index']]['source']]['bufferView']]; return cv2.imdecode(np.frombuffer(b, np.uint8, v['byteLength'], v.get('byteOffset', 0)), 1)
m = j['materials'][0]; pbr = m['pbrMetallicRoughness']; base, bump, mr = picture(pbr['baseColorTexture']), picture(m['normalTexture']), picture(pbr['metallicRoughnessTexture'])
print('metal', mr[..., 0].mean() / 255, 'rough', mr[..., 1].mean() / 255)
for name, im, size, q in (('motor-v8-color', base, 2048, 88), ('motor-v8-normal', bump, 1024, 90)):
    ok, e = cv2.imencode('.jpg', cv2.resize(im, (size, size), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, q]); open(f'{out}/{name}.bytes', 'wb').write(e.tobytes())
