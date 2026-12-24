"""Правая боковина БП T-120D: сплошная стенка алюминиевого основания (каталог ЗИП T-06175), на ней табличка T-120D, продолговатые прорези у низа и жёлтая
наклейка, перегнутая с крышки (v5_top_zones_full_out крупно). 199×38 мм, слева — перед (клеммник), сверху — крышка. Мелкий текст таблички на фото не читается — штрихи условные."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
OUT = "Assets/ADM/Textures"; K = 10; L, H = 199, 38
rng = np.random.default_rng(4)
n = np.array(Image.fromarray(rng.integers(0, 255, (H * 2, L * 2)).astype(np.uint8)).resize((L * K, H * K), Image.BICUBIC), float) - 127
st = np.repeat(rng.normal(0, 1, (H * K, 1)), L * K, 1)                               # лёгкий прокат вдоль
a = np.clip(96 + n[..., None] * .035 + st[..., None] * 1.6 + np.array([0, 0, 1.5]), 0, 255).astype(np.uint8)
im = Image.fromarray(a, "RGB"); d = ImageDraw.Draw(im)
R = lambda x0, y0, x1, y1, r, **k: d.rounded_rectangle((x0 * K, y0 * K, x1 * K, y1 * K), int(r * K), **k)
zf = lambda t: (1 - t) * L                                                         # t — доля длины от заднего торца
# прорези и точки: (доля от зада, мм от верха, длина, высота)
for t, y, l, h in ((.048, 6, 3.2, 2.0), (.09, 24, 2.6, 2.6), (.253, 26, 6.4, 2.8), (.71, 27, 5.6, 2.8), (.857, 28, 6.4, 2.8)):
    x = zf(t); R(x - l / 2 - .3, y - h / 2 - .3, x + l / 2 + .3, y + h / 2 + .3, h / 2, fill=(54, 54, 55)); R(x - l / 2, y - h / 2, x + l / 2, y + h / 2, h / 2, fill=(226, 227, 226))
for t, y in ((.505, 27), (.63, 26), (.765, 28)): x = zf(t); d.ellipse(((x - 1.4) * K, (y - 1.4) * K, (x + 1.4) * K, (y + 1.4) * K), outline=(150, 151, 152), width=5)
# табличка 58×23 мм со скруглёнными углами
cx, x0, x1, y0, y1 = zf(.476), zf(.476) - 29, zf(.476) + 29, 6.5, 29.5
R(x0, y0, x1, y1, 3, fill=(84, 84, 86), outline=(146, 147, 149), width=5)
F = lambda s: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", int(s * K))
d.text(((x1 - 25) * K, (y0 + 1.6) * K), "T-120D", font=F(3.6), fill=(34, 34, 36))
for i in range(4):
    y = y0 + 8 + i * 3.1; d.rectangle(((x0 + 20) * K, y * K, (x1 - 20 + (i % 2) * 6) * K, (y + 1.5) * K), fill=(126, 128, 130) if i % 2 else (64, 65, 67))
d.rectangle(((x1 - 17) * K, (y0 + 8) * K, (x1 - 5) * K, (y1 - 3) * K), fill=(108, 120, 118)); d.rectangle(((x0 + 13) * K, (y0 + 3) * K, (x0 + 18) * K, (y1 - 3) * K), fill=(70, 71, 73))
d.text(((x0 + 3) * K, (y1 - 8) * K), "CE", font=F(5), fill=(44, 44, 46))
# наклейка с крышки, загнутая на бок на 16 мм
x = zf(.787); d.rectangle(((x - 6.5) * K, 0, (x + 6.5) * K, 16 * K), fill=(196, 172, 30)); d.rectangle(((x - 5.6) * K, 2 * K, (x + 5.6) * K, 14.6 * K), outline=(90, 78, 20), width=4)
for i in range(3): d.rectangle(((x - 4.2 + i * 3) * K, 4 * K, (x - 3 + i * 3) * K, 12.6 * K), fill=(128, 112, 26))
im = im.filter(ImageFilter.GaussianBlur(1.2)); im.save(os.path.join(OUT, "T_PsuPlate.png")); print(im.size)
