"""Риг из Meshy → Unity (как у кассира): текстуры вынимаются из GLB в PNG (основной цвет, нормали и металл+гладкость
в формате Standard: R — металл, A — 1−шероховатость), из GLB они удаляются (материал заменяет построитель сцены).
python3 -I prep_rigged_glb.py in.glb out.glb texdir Prefix"""
import json, struct, sys, io, os
from PIL import Image
src, dst, texdir, pre = sys.argv[1:5]
b = open(src, 'rb').read()
n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n])
o = 20 + n; bl = struct.unpack('<I', b[o:o + 4])[0]; binc = b[o + 8:o + 8 + bl]
def img_bytes(ti):
    im = j['images'][j['textures'][ti]['source']]; bv = j['bufferViews'][im['bufferView']]
    return Image.open(io.BytesIO(binc[bv.get('byteOffset', 0):bv.get('byteOffset', 0) + bv['byteLength']]))
m = j['materials'][0]; pbr = m.get('pbrMetallicRoughness', {})
os.makedirs(texdir, exist_ok=True)
img_bytes(pbr['baseColorTexture']['index']).convert('RGB').save(f'{texdir}/T_{pre}_Base.png')
if 'normalTexture' in m: img_bytes(m['normalTexture']['index']).convert('RGB').save(f'{texdir}/T_{pre}_N.png')
if 'metallicRoughnessTexture' in pbr:
    mr = img_bytes(pbr['metallicRoughnessTexture']['index']).convert('RGB'); r, g, bb = mr.split()
    Image.merge('RGBA', (bb, bb, bb, g.point(lambda v: 255 - v))).save(f'{texdir}/T_{pre}_MS.png')
img_views = {im['bufferView'] for im in j.get('images', []) if 'bufferView' in im}
for k in ('images', 'textures', 'samplers'): j.pop(k, None)
for mat in j['materials']:
    mat.pop('normalTexture', None); mat.pop('occlusionTexture', None); mat.pop('emissiveTexture', None)
    mat['pbrMetallicRoughness'] = {'baseColorFactor': [1, 1, 1, 1], 'metallicFactor': 0.0, 'roughnessFactor': 0.8}
remap, views, out = {}, [], bytearray()
for i, bv in enumerate(j['bufferViews']):
    if i in img_views: continue
    while len(out) % 4: out.append(0)
    data = binc[bv.get('byteOffset', 0):bv.get('byteOffset', 0) + bv['byteLength']]
    nb = dict(bv); nb['byteOffset'] = len(out); out += data
    remap[i] = len(views); views.append(nb)
while len(out) % 4: out.append(0)
j['bufferViews'] = views; j['buffers'] = [{'byteLength': len(out)}]
for a in j['accessors']:
    if 'bufferView' in a: a['bufferView'] = remap[a['bufferView']]
js = json.dumps(j, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
total = 12 + 8 + len(js) + 8 + len(out)
with open(dst, 'wb') as f:
    f.write(struct.pack('<III', 0x46546C67, 2, total))
    f.write(struct.pack('<II', len(js), 0x4E4F534A)); f.write(js)
    f.write(struct.pack('<II', len(out), 0x004E4942)); f.write(out)
print('ok', os.path.getsize(dst))
