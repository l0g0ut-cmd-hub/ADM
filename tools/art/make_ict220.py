#!/usr/bin/env python3
# Ingenico iCT220 по видео заказчика 26.12 (прогулка по меню) и фото ЗИП T-06037: чёрное стекло с надписями, клавиши, шрифт ЖК 8×16.
# Единицы — мм корпуса: x от середины вправо, s от переднего края к задней стенке.
from PIL import Image, ImageDraw, ImageFont
import os, struct, gzip, math, uuid, re
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../..'); TX = os.path.join(R, 'Assets/ADM/Textures'); G = '/usr/share/fonts/truetype/google-fonts/ofl/opensans/OpenSans[wdth,wght].ttf'; L = '/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf'; LI = '/usr/share/fonts/truetype/liberation/LiberationSans-Italic.ttf'
def var(p, z, w, wd=100):
    f = ImageFont.truetype(p, int(z)); f.set_variation_by_axes([wd if a['name'] in (b'Width', 'Width') else w for a in f.get_variation_axes()]); return f
def save(im, n):
    im.save(f'{TX}/{n}.png')
    if not os.path.exists(f'{TX}/{n}.png.meta'): open(f'{TX}/{n}.png.meta', 'w').write(re.sub(r'guid: \w+', 'guid: ' + uuid.uuid4().hex, open(f'{TX}/T_TerminalTop.png.meta').read()))
def word(t, f, col, w, h, st=0):           # слово, растянутое точно в w×h
    q = Image.new('RGBA', (int(f.size * len(t) * 1.2), f.size * 2), col[:3] + (0,)); ImageDraw.Draw(q).text((f.size // 4, f.size // 4), t, font=f, fill=col, stroke_width=st, stroke_fill=col); return q.crop(q.getbbox()).resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS)
# ---- стекло: x ±36, s 82…168,5
K = 22; X0, X1, S0, S1 = -36.0, 36.0, 82.0, 168.5; W, H = int((X1 - X0) * K), int((S1 - S0) * K)
im = Image.new('RGBA', (W, H), (9, 10, 12, 255)); d = ImageDraw.Draw(im); P = lambda x, s: ((x - X0) * K, (S1 - s) * K)
def put(t, f, col, x, s, w, h): a = word(t, f, col, w * K, h * K); p = P(x, s); im.alpha_composite(a, (int(p[0] - a.width / 2), int(p[1] - a.height / 2)))
put('ingenico', var(G, 200, 600, 88), (238, 240, 244, 255), 0.2, 158.6, 20.3, 4.35); a, b = P(-6.4, 161.6), P(6.9, 161.15); d.rectangle((*a, *b), fill=(238, 240, 244, 255))
c = (225, 228, 232, 255); a, b = P(28.9, 164.6), P(31.7, 157.2); d.rounded_rectangle((*a, *b), int(.5 * K), outline=c, width=int(.32 * K)); a, b = P(27.9, 164.0), P(28.9, 157.8); d.line([P(29, 164.2), P(28.1, 163.6), P(28.1, 158.2), P(29, 157.6)], fill=c, width=int(.28 * K)); d.polygon([P(25.2, 161.4), P(27.2, 161.4), P(26.2, 159.5)], fill=c)
put('iCT220', var(G, 200, 330, 92), (118, 124, 134, 255), 0, 105.4, 12.7, 3.1); g = (120, 126, 136, 255)
for t, x in (('f1', -26.0), ('f2', -8.5), ('f3', 8.7), ('f4', 25.7)):
    a = P(x - 2.7, 100.6); b = P(x + 2.7, 96.8); q = Image.new('L', (int(5.4 * K), int(5 * K)), 0); ImageDraw.Draw(q).rounded_rectangle((0, 0, q.width - 1, q.height + 20), int(.8 * K), outline=255, width=int(.28 * K)); q = q.crop((0, 0, q.width, int(b[1] - a[1]))); im.paste(g, (int(a[0]), int(a[1])), q); put(t, ImageFont.truetype(LI, 200), g, x, 98.5, 2.2, 2.35)
save(im, 'T_IctGlass')
# ---- клавиши: ячейка 18×10,4 мм, 4 в ряд; верх клавиши чёрный с белыми знаками, светлая кайма — сама светящаяся клавиша
k = 24; CW, CH = int(18 * k), int(10.4 * k); at = Image.new('RGBA', (CW * 4, CH * 6), (0, 0, 0, 255)); ink = (226, 230, 240, 255)
def cell(i, base, big='', a='', b='', c_='', row=''):
    q = Image.new('RGBA', (CW, CH), base); D = ImageDraw.Draw(q)
    def w(t, x, y, ww, hh, f=L): z = word(t, ImageFont.truetype(f, 200), ink, ww * k, hh * k, 5); q.alpha_composite(z, (int(x * k - z.width / 2), int(y * k - z.height / 2)))
    if big == '.': D.rounded_rectangle((8.4 * k, 5.6 * k, 9.5 * k, 6.7 * k), 5, fill=ink)
    elif big == '1': D.polygon([(6.1 * k, 2.7 * k), (7.0 * k, 2.7 * k), (7.0 * k, 7.7 * k), (6.1 * k, 7.7 * k), (6.1 * k, 4.0 * k), (4.6 * k, 4.6 * k), (4.6 * k, 3.75 * k)], fill=ink)
    elif big: w(big, 6.0 if big != 'F' else 6.1, 5.2, {'1': 2.6, 'F': 3.0}.get(big, 3.9), 5.0)
    WW = lambda t: 2.7 if t in 'MW' else .55 if t == 'I' else 1.6 if t == 'J' else 2.1
    if row: w(row, 11.2, 5.0, 4.7, 2.35)
    if a: w(a, 10.6, 3.7, WW(a), 2.35); w(b, 10.6, 6.7, WW(b), 2.35); w(c_, 13.4, 5.2, WW(c_), 2.35)
    if big == '0': D.rectangle((9.2 * k, 5.1 * k, 11.2 * k, 5.5 * k), fill=ink); D.line([(12.2 * k, 4.7 * k), (12.2 * k, 5.45 * k), (14.6 * k, 5.45 * k), (14.6 * k, 4.7 * k)], fill=ink, width=int(.4 * k))
    at.paste(q, ((i % 4) * CW, (i // 4) * CH))
B = (15, 16, 20, 255)
for i, v in enumerate((('1', '', '', '', 'QZ'), ('2', 'A', 'C', 'B'), ('3', 'D', 'F', 'E'), ('4', 'G', 'I', 'H'), ('5', 'J', 'L', 'K'), ('6', 'M', 'O', 'N'), ('7', 'P', 'S', 'R'), ('8', 'T', 'V', 'U'), ('9', 'W', 'Y', 'X'), ('F',), ('0',), ('.',))): cell(i, B, *v)
for i, col in ((12, (196, 14, 34)), (13, (222, 170, 22)), (14, (14, 146, 44))):
    cell(i, col + (255,)); D = ImageDraw.Draw(at); x, y = (i % 4) * CW + CW // 2, (i // 4) * CH + CH // 2; e = tuple(int(v * .86) for v in col); r = int(1.5 * k)
    if i == 12: D.line((x - r, y - r, x + r, y + r), fill=e, width=8); D.line((x - r, y + r, x + r, y - r), fill=e, width=8)
    elif i == 13: D.line([(x + r * .6, y - r), (x - r * .6, y), (x + r * .6, y + r)], fill=e, width=8)
    else: D.ellipse((x - r, y - r, x + r, y + r), outline=e, width=8)
save(at, 'T_IctKeys')
# ---- шрифт ЖК 8×16 (X11 koi8x16b: два столбца на штрих, без засечек, как на экране терминала)
def pcf(path):
    D = gzip.open(path).read(); T = {}
    for i in range(struct.unpack('<I', D[4:8])[0]): t, f, s, o = struct.unpack('<4I', D[8 + 16 * i:24 + 16 * i]); T[t] = o
    def en(o): F = struct.unpack('<I', D[o:o + 4])[0]; return F, '>' if F & 4 else '<'
    o = T[8]; F, e = en(o); n = struct.unpack(e + 'I', D[o + 4:o + 8])[0]; off = struct.unpack(f'{e}{n}I', D[o + 8:o + 8 + 4 * n]); base = o + 24 + 4 * n; pad = 1 << (F & 3); be = F & 8
    o = T[32]; _, e = en(o); a, b, c, g, _ = struct.unpack(e + '5h', D[o + 4:o + 14]); ix = struct.unpack(f'{e}{(b - a + 1) * (g - c + 1)}H', D[o + 14:o + 14 + 2 * (b - a + 1) * (g - c + 1)])
    o = T[4]; F, e = en(o); m = []
    if F & 0x100: n = struct.unpack(e + 'H', D[o + 4:o + 6])[0]; m = [[v - 128 for v in D[o + 6 + 5 * i:o + 11 + 5 * i]] for i in range(n)]
    else: n = struct.unpack(e + 'I', D[o + 4:o + 8])[0]; m = [struct.unpack(e + '6h', D[o + 8 + 12 * i:o + 20 + 12 * i])[:5] for i in range(n)]
    def gl(ch):
        code = ch.encode('koi8-r')[0]; i = ix[code - a]; out = [0] * 16
        if i == 0xffff: return out
        l, r, w, asc, de = m[i]; st = ((r - l + 7) // 8 + pad - 1) // pad * pad
        for y in range(asc + de):
            for x in range(r - l):
                v = D[base + off[i] + y * st + x // 8]; v = (v >> (7 - x % 8)) & 1 if be else (v >> (x % 8)) & 1; Y = 13 - asc + y
                if v and 0 <= Y < 16 and 0 <= x + l < 8: out[Y] |= 0x80 >> (x + l)
        return out
    return gl
g = pcf('/usr/share/fonts/X11/cyrillic/koi8x16b.pcf.gz'); chars = ''.join(chr(i) for i in range(32, 127)) + ''.join(chr(i) for i in range(0x410, 0x450)) + 'Ёё'; dat = {c: g(c) for c in chars}
dat['-'] = [0] * 16; dat['-'][8] = 0xFF
open(f'{R}/Assets/ADM/Scripts/UI/TermFont.cs', 'w').write('namespace Adm\n{\n    /// <summary>Шрифт ЖК терминала iCT220: знакоместо 8×16, 16 знаков × 4 строки (tools/art/make_ict220.py, из X11 koi8x16b).</summary>\n    public static class TermFont\n    {\n        public const string Chars = "' + chars.replace('\\', '\\\\').replace('"', '\\"') + '";\n        public static readonly byte[] Data =\n        {\n' + ''.join('            ' + ', '.join(str(v) for v in dat[c]) + ',\n' for c in chars) + '        };\n    }\n}\n')
