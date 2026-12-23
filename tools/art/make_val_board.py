"""Плата за крышкой тракта валидатора (фото сверху 21.12): чёрная, серебристый шильдик со штрихкодом (номер скрыт), строка мелкого текста. И чёрная точка для затенения."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Textures"; K = 12
W, H = 120 * K, 16 * K
im = Image.new("RGB", (W, H), (17, 17, 19)); d = ImageDraw.Draw(im); r = np.random.default_rng(3)
X = lambda mm: (mm + 60) * K          # от оси валидатора
Y = lambda mm: mm * K                 # от передней кромки рамки вперёд
d.rectangle((X(-37.4), Y(9.9), X(7.5), Y(14.0)), fill=(150, 152, 154))
x = X(-33.4)
while x < X(2.6): w = int(r.choice([2, 3, 5, 7])); d.rectangle((x, Y(10.7), x + w, Y(12.9)), fill=(26, 26, 28)); x += w + int(r.choice([2, 3, 4, 7]))
f = ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf", int(1.5 * K))
d.text((X(-21), Y(14.2)), "XX XXXX XXXXXXXX XX XX X", font=f, fill=(150, 152, 154))
for hx, hy, q in ((-42.4, 4.6, 1.0), (-50, 9, .7), (31, 6, .7), (46, 9, .8)): d.ellipse((X(hx - q), Y(hy - q), X(hx + q), Y(hy + q)), fill=(74, 72, 66))
im.save(os.path.join(OUT, "T_ValBoard.png")); Image.new("RGB", (4, 4), (0, 0, 0)).save(os.path.join(OUT, "T_Black.png"))
