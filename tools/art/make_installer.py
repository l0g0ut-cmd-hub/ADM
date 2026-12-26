#!/usr/bin/env python3
# Картинки мастера установки MAI (видео обновления, заказчик 26.12): тёмно-красная полоса с кругом и лучами, значок диска. Рисуются заново.
from PIL import Image, ImageDraw
import os, math
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/ADM/Resources/Desktop'); Q = 4
def disc(d, x, y, s, frame, bg=(24, 16, 18)):
    d.rectangle((x, y, x + s, y + s), fill=frame); b = s * .07; d.rectangle((x + b, y + b, x + s - b, y + s - b), fill=bg)
    cx, cy, rx, ry = x + s / 2, y + s / 2, s * .37, s * .30; w = int(s * .055)
    d.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), outline=(244, 244, 244), width=w)
    for a in (28, 208): d.pieslice((cx - rx, cy - ry, cx + rx, cy + ry), a - 13, a + 13, fill=(244, 244, 244))
    r = s * .085; d.ellipse((cx - r, cy - r * .85, cx + r, cy + r * .85), fill=(244, 244, 244)); r *= .45; d.ellipse((cx - r, cy - r * .85, cx + r, cy + r * .85), fill=bg)
W, H = 164 * 2, 312 * 2
im = Image.new('RGB', (W * Q, H * Q), (62, 27, 35)); d = ImageDraw.Draw(im); k = 2 * Q; red = (122, 34, 46); dk = (62, 27, 35)
c = (8 * k, 108 * k)
def ray(a, w0, w1, L):
    a = math.radians(a); ux, uy = math.cos(a), math.sin(a); nx, ny = -uy, ux
    d.polygon([(c[0] + nx * w0 * k, c[1] + ny * w0 * k), (c[0] + ux * L * k + nx * w1 * k, c[1] + uy * L * k + ny * w1 * k), (c[0] + ux * L * k - nx * w1 * k, c[1] + uy * L * k - ny * w1 * k), (c[0] - nx * w0 * k, c[1] - ny * w0 * k)], fill=red)
ray(10, 26, 30, 200); ray(58, 20, 32, 230)
R = 340 * k; e = (-120 * k, 296 * k - 2 * R + 14 * k); d.arc((e[0] - R, 308 * k - 2 * R, e[0] + R, 308 * k), 20, 92, fill=red, width=24 * k)
r = 58 * k; d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=red); r = 13 * k; d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=dk)
disc(d, 86 * k, 17 * k, 60 * k, (246, 246, 246))
im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, 'inst_banner.png'))
im = Image.new('RGB', (98 * Q, 98 * Q)); disc(ImageDraw.Draw(im), 0, 0, 98 * Q, (196, 26, 34), (30, 16, 20)); im.resize((98, 98), Image.LANCZOS).save(os.path.join(OUT, 'inst_disc.png'))
