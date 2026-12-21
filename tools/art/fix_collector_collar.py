"""Инкассатор (Meshy): сзади на воротнике и плечах «дырки» телесного цвета. Это не текстура рубашки: развёртка Meshy
у части треугольников воротника залезает на соседний остров кожи (лица/шеи), поэтому перекраска текстуры испортила бы
лицо. Вместо этого такие треугольники получают свои копии вершин с UV на ровном участке зелёной ткани рубашки.
python3 -I fix_collector_collar.py in.glb base.png out.glb"""
import json, struct, sys
import numpy as np
from PIL import Image
src, tex, dst = sys.argv[1:4]
b = open(src, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n])
o = 20 + n; bl = struct.unpack('<I', b[o:o + 4])[0]; B = b[o + 8:o + 8 + bl]
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
DT = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}
def acc(i):
    a = j['accessors'][i]; bv = j['bufferViews'][a['bufferView']]; off = bv.get('byteOffset', 0) + a.get('byteOffset', 0)
    nc = NC[a['type']]; dt = DT[a['componentType']]
    st = bv.get('byteStride')
    if st and st != nc * np.dtype(dt).itemsize: raise SystemExit('чередующиеся буферы не поддержаны')
    arr = np.frombuffer(B, dtype=dt, count=a['count'] * nc, offset=off).copy()
    return arr.reshape(a['count'], nc) if nc > 1 else arr
prim = j['meshes'][0]['primitives'][0]
attrs = {k: acc(v) for k, v in prim['attributes'].items()}
I = acc(prim['indices']).astype(np.int64).reshape(-1, 3)
P, UV = attrs['POSITION'], attrs['TEXCOORD_0']
img = np.array(Image.open(tex).convert('RGB')).astype(int); h, w = img.shape[:2]
def samp(uv):
    return img[np.clip((uv[..., 1] * h).astype(int), 0, h - 1), np.clip((uv[..., 0] * w).astype(int), 0, w - 1)]
def isskin(px):
    r, g, bb = px[..., 0], px[..., 1], px[..., 2]
    return (r > 110) & (r - bb > 35) & (r > g + 12) & (bb > 0.45 * r)
c = P[I].mean(1)
zone = (c[:, 1] > 1.30) & (c[:, 1] < 1.455) & (c[:, 2] < -0.03)
uvt = UV[I]                                                   # (T,3,2)
pts = np.concatenate([uvt, uvt.mean(1, keepdims=True), (uvt + uvt.mean(1, keepdims=True)) / 2], 1)
bad = zone & isskin(samp(pts)).any(1)
# ровная зелень рубашки: тексель из треугольников спины (y 1.0–1.25, z<−0.1), не кожа, с типичным зелёным цветом
back = (c[:, 1] > 1.0) & (c[:, 1] < 1.25) & (c[:, 2] < -0.1)
cand = uvt[back].mean(1); col = samp(cand)
green = (col[:, 1] > col[:, 0] + 8) & (col[:, 1] > col[:, 2]) & (col.sum(1) > 90)
target = cand[green][len(cand[green]) // 2]
print('треугольников в зоне', int(zone.sum()), 'с кожей', int(bad.sum()), 'цель UV', target, samp(target[None])[0])
# копии вершин для «плохих» треугольников
idx = np.where(bad)[0]
newv = I[idx].reshape(-1)
base = len(P)
for k in attrs:
    add = attrs[k][newv].copy()
    if k == 'TEXCOORD_0':
        add[:] = target + np.tile(np.array([[0, 0], [0.0008, 0], [0, 0.0008]], np.float32), (len(idx), 1))
    attrs[k] = np.concatenate([attrs[k], add])
I[idx] = (base + np.arange(len(newv))).reshape(-1, 3)
# сборка нового GLB: все буферы заново
out = bytearray(); views = []; accs = []
def put(arr, comp, typ, target=None, minmax=False):
    while len(out) % 4: out.append(0)
    raw = np.ascontiguousarray(arr).tobytes()
    v = {'buffer': 0, 'byteOffset': len(out), 'byteLength': len(raw)}
    if target: v['target'] = target
    views.append(v); out.extend(raw)
    a = {'bufferView': len(views) - 1, 'componentType': comp, 'count': int(arr.shape[0]), 'type': typ}
    if minmax: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
    accs.append(a); return len(accs) - 1
CT = {np.dtype(np.float32): 5126, np.dtype(np.uint16): 5123, np.dtype(np.uint8): 5121, np.dtype(np.uint32): 5125}
newattr = {}
for k, arr in attrs.items():
    typ = {1: 'SCALAR', 2: 'VEC2', 3: 'VEC3', 4: 'VEC4'}[arr.shape[1] if arr.ndim > 1 else 1]
    oa = j['accessors'][prim['attributes'][k]]
    newattr[k] = put(arr, CT[arr.dtype], typ, 34962, minmax=(k == 'POSITION'))
    if oa.get('normalized'): accs[newattr[k]]['normalized'] = True
ind = put(I.reshape(-1).astype(np.uint32), 5125, 'SCALAR', 34963)
# прочие аксессоры (скин, анимации) — копируем как есть
remap = {}
used = set(prim['attributes'].values()) | {prim['indices']}
for i, a in enumerate(j['accessors']):
    if i in used: continue
    arr = acc(i)
    if arr.ndim == 1: arr = arr.reshape(-1, 1) if False else arr
    raw_typ = a['type']
    na = put(arr if arr.ndim > 1 else arr, a['componentType'], raw_typ)
    for key in ('min', 'max', 'normalized'):
        if key in a: accs[na][key] = a[key]
    remap[i] = na
prim['attributes'] = newattr; prim['indices'] = ind
for s in j.get('skins', []):
    if 'inverseBindMatrices' in s: s['inverseBindMatrices'] = remap[s['inverseBindMatrices']]
for an in j.get('animations', []):
    for sm in an['samplers']: sm['input'] = remap[sm['input']]; sm['output'] = remap[sm['output']]
j['accessors'] = accs; j['bufferViews'] = views
while len(out) % 4: out.append(0)
j['buffers'] = [{'byteLength': len(out)}]
js = json.dumps(j, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
with open(dst, 'wb') as f:
    f.write(struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(out)))
    f.write(struct.pack('<II', len(js), 0x4E4F534A)); f.write(js)
    f.write(struct.pack('<II', len(out), 0x004E4942)); f.write(out)
print('ok', len(out))
