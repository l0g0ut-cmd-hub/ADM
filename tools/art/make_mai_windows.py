#!/usr/bin/env python3
# Картинки окон MAI по видео заказчика 26.12: образец таблички с серийным номером и значки сообщений Windows. Рисуются заново.
from PIL import Image, ImageDraw, ImageFont
import os, random
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/ADM/Resources/Desktop')
G = '/usr/share/fonts/truetype/google-fonts/ofl/opensans/OpenSans[wdth,wght].ttf'
def F(z, w=400):
    f = ImageFont.truetype(G, int(z)); f.set_variation_by_axes([100, w] if f.get_variation_axes()[0]['name'] in (b'Width', 'Width') else [w, 100]); return f
k = 3; W, H = 390 * k, 200 * k
im = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im); T = lambda x, y, t, f, c: d.text((x * k, y * k), t, font=f, fill=c)
d.rounded_rectangle((0, 0, W - 1, H - 1), 8 * k, fill=(196, 203, 215, 255)); ink, gr = (44, 48, 56, 255), (92, 98, 110, 255)
T(15, 13, 'АДМ Moniron 6', F(15 * k, 700), ink)
for i, t in enumerate(('ТУ 4017-001-78544741-2016', 'Питание: 220 В / 50 Гц', 'Сертификат: РОСС RU C316.H06203')): T(15, 39 + i * 14, t, F(10.6 * k), gr)
T(15, 102, 'СЕРИЙНЫЙ НОМЕР', F(9.6 * k, 600), gr); T(22, 122, 'Вводить можно', F(11 * k, 600), (214, 58, 68, 255)); T(22, 139, 'только значащие цифры', F(11 * k, 600), (214, 58, 68, 255))
x0 = 203
d.polygon([(x0 * k, 14 * k), ((x0 + 13) * k, 25 * k), ((x0 + 13) * k, 31 * k), ((x0 + 4) * k, 26 * k)], fill=ink); d.polygon([((x0 + 28) * k, 14 * k), ((x0 + 15) * k, 25 * k), ((x0 + 15) * k, 31 * k), ((x0 + 24) * k, 26 * k)], fill=ink)
L = Image.new('RGBA', (600, 120), (0, 0, 0, 0)); q = ImageDraw.Draw(L); f = F(90, 800); q.text((0, -10), 'MONIRON', font=f, fill=ink); b = L.getbbox(); im.alpha_composite(L.crop(b).resize((139 * k, 17 * k), Image.LANCZOS), (235 * k, 14 * k))
f = F(10.4 * k); t = 'www.moniron.com'; d.text((374 * k - d.textlength(t, font=f), 43 * k), t, font=f, fill=gr)
d.rectangle((227 * k, 72 * k, 370 * k, 158 * k), fill=(208, 214, 224, 255)); r = random.Random(6); x = 244 * k
while x < 350 * k:
    w = r.choice((3, 3, 6, 9)); guard = x < 250 * k or 294 * k < x < 300 * k or x > 344 * k; d.rectangle((x, 78 * k, x + w - 1, (139 if guard else 134) * k), fill=(48, 52, 62, 255)); x += w + r.choice((3, 3, 6))
f = F(10.4 * k); T(235, 135, '2', f, gr); T(253, 135, '600000', f, gr); T(303, 135, '000000', f, gr); d.rectangle((299 * k, 134 * k, 346 * k, 152 * k), outline=(226, 40, 52, 255), width=2 * k)
T(15, 164, 'ООО «ПРОФИНДУСТРИЯ-ЦЕНТР», г. Москва, Волгоградский пр-т, д. 43, к. 3', F(9.4 * k), gr); im.save(OUT + '/mai_plate.png')
def ball(c0, c1, draw):
    n = 256; im = Image.new('RGBA', (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(im); d.ellipse((4, 8, n - 4, n), fill=(0, 0, 0, 60)); d.ellipse((4, 2, n - 6, n - 8), fill=(232, 236, 242, 255)); d.ellipse((14, 12, n - 16, n - 18), fill=c0)
    g = Image.new('L', (1, n)); [g.putpixel((0, y), max(0, 200 - int(y * 1.5))) for y in range(n)]; m = Image.new('L', (n, n), 0); ImageDraw.Draw(m).ellipse((24, 16, n - 26, n * .56), fill=255)
    from PIL import ImageChops; im.paste(Image.new('RGBA', (n, n), c1), (0, 0), ImageChops.multiply(m, g.resize((n, n)))); draw(ImageDraw.Draw(im), n); return im.resize((64, 64), Image.LANCZOS)
def i_(d, n): d.ellipse((108, 44, 144, 78), fill='white'); d.rectangle((110, 96, 146, 196), fill='white'); d.rectangle((94, 96, 120, 112), fill='white'); d.rectangle((92, 182, 162, 198), fill='white')
def x_(d, n): d.line((78, 74, 174, 170), fill='white', width=34); d.line((174, 74, 78, 170), fill='white', width=34)
ball((28, 84, 190, 255), (120, 170, 240, 255), i_).save(OUT + '/dlg_info.png'); ball((196, 30, 38, 255), (240, 130, 130, 255), x_).save(OUT + '/dlg_err.png')
