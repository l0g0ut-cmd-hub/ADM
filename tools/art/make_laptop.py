#!/usr/bin/env python3
"""Ноутбук на столе: экран с открытым MAI (окно — снимок из «Инструкции по работе с MAI», разд. 1.3),
клавиатура. Запуск из корня репо: python3 tools/art/make_laptop.py"""
import os
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Textures"; REF = "docs/kb/reference"
F = lambda s, b=False: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf" % ("-Bold" if b else ""), s)

def screen():
    W, H = 1600, 900
    im = Image.new("RGB", (W, H)); d = ImageDraw.Draw(im)
    for y in range(H):  # обои: тёмно-синий градиент
        t = y / H; d.line([(0, y), (W, y)], fill=(int(18 + 20 * t), int(52 + 40 * t), int(110 + 50 * t)))
    win = Image.open(os.path.join(REF, "mai_window.png")).convert("RGB")
    k = min((W - 80) / win.width, (H - 90) / win.height)
    win = win.resize((int(win.width * k), int(win.height * k)), Image.LANCZOS)
    x0, y0 = (W - win.width) // 2, 14
    d.rectangle((x0 + 6, y0 + 8, x0 + win.width + 6, y0 + win.height + 8), fill=(10, 20, 40))  # тень окна
    im.paste(win, (x0, y0))
    d.rectangle((0, H - 48, W, H), fill=(32, 34, 40))  # панель задач
    d.rectangle((14, H - 40, 46, H - 8), fill=(60, 140, 220))
    rr = (90, H - 42, 148, H - 6); d.rectangle(rr, fill=(70, 74, 86))
    d.text((96, H - 36), "MAI", font=F(22, True), fill=(235, 235, 240))
    d.line([(92, H - 7), (146, H - 7)], fill=(120, 180, 255), width=3)
    d.text((W - 110, H - 40), "20:51", font=F(20), fill=(230, 230, 235))
    d.text((W - 122, H - 20), "20.12.2026", font=F(14), fill=(200, 200, 210))
    im.save(os.path.join(OUT, "T_LaptopScreen.png"))

def keys():
    W, H = 1160, 440; im = Image.new("RGB", (W, H), (46, 48, 52)); d = ImageDraw.Draw(im)
    rows = [14, 14, 13, 12, 11]; kw = 72; gap = 8; y = 10
    for r, n in enumerate(rows):
        tot = n * kw + (n - 1) * gap; x = (W - tot) // 2
        for i in range(n):
            d.rounded_rectangle((x, y, x + kw, y + 70), 8, fill=(22, 23, 26)); x += kw + gap
        y += 78
    d.rounded_rectangle((300, y - 2, 860, y + 34), 8, fill=(22, 23, 26))  # пробел
    im.save(os.path.join(OUT, "T_LaptopKeys.png"))

screen(); keys(); print("ok")
