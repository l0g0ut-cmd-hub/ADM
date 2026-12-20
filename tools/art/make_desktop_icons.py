#!/usr/bin/env python3
"""Значки рабочего стола ноутбука (свои, в духе Windows 11, без чужих логотипов). Значок MAI — настоящий,
из дистрибутива MAI (Resources/Desktop/mai.png). Запуск из корня репо."""
import os
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Resources/Desktop"; N = 256; S = 4
F = lambda s, b=False: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf" % ("-Bold" if b else ""), s)

def canvas(): im = Image.new("RGBA", (N * S, N * S), (0, 0, 0, 0)); return im, ImageDraw.Draw(im)
def save(im, name): im.resize((N, N), Image.LANCZOS).save(os.path.join(OUT, name + ".png"))
u = lambda *v: tuple(int(x * N * S) for x in v)

def thispc():
    im, d = canvas()
    d.rounded_rectangle(u(0.1, 0.16, 0.9, 0.7), 30, fill=(40, 120, 210)); d.rounded_rectangle(u(0.15, 0.21, 0.85, 0.65), 18, fill=(110, 190, 250))
    d.rectangle(u(0.44, 0.7, 0.56, 0.8), fill=(150, 160, 175)); d.rounded_rectangle(u(0.28, 0.79, 0.72, 0.85), 14, fill=(170, 180, 195))
    save(im, "thispc")

def recycle():
    im, d = canvas()
    d.polygon([u(0.24, 0.3), u(0.76, 0.3), u(0.7, 0.88), u(0.3, 0.88)], fill=(205, 220, 238)); d.rounded_rectangle(u(0.18, 0.2, 0.82, 0.3), 16, fill=(230, 238, 248))
    for x in (0.38, 0.5, 0.62): d.line([u(x, 0.38), u(x, 0.8)], fill=(150, 170, 200), width=20)
    save(im, "recycle")

def folder(name="folder", doc=False):
    im, d = canvas()
    d.rounded_rectangle(u(0.08, 0.2, 0.5, 0.4), 24, fill=(222, 165, 40)); d.rounded_rectangle(u(0.08, 0.28, 0.92, 0.82), 28, fill=(250, 200, 70))
    if doc: d.rounded_rectangle(u(0.36, 0.42, 0.64, 0.74), 10, fill=(70, 130, 220))
    save(im, name)

def gear():
    import math
    im, d = canvas(); c = N * S / 2; R = N * S * 0.36; r = N * S * 0.27
    pts = []
    for i in range(48):
        a = i / 48 * 2 * math.pi; rr = R if (i // 3) % 2 == 0 else r
        pts.append((c + rr * math.cos(a), c + rr * math.sin(a)))
    d.polygon(pts, fill=(110, 120, 135)); d.ellipse((c - N * S * 0.11,) * 2 + (c + N * S * 0.11,) * 2, fill=(0, 0, 0, 0))
    save(im, "settings")

def notepad():
    im, d = canvas()
    d.rounded_rectangle(u(0.2, 0.1, 0.8, 0.9), 20, fill=(240, 244, 250)); d.rectangle(u(0.2, 0.1, 0.8, 0.22), fill=(80, 150, 230))
    for y in (0.34, 0.46, 0.58, 0.7): d.line([u(0.3, y), u(0.7, y)], fill=(150, 160, 175), width=14)
    save(im, "notepad")

def calc():
    im, d = canvas()
    d.rounded_rectangle(u(0.18, 0.08, 0.82, 0.92), 28, fill=(60, 66, 78)); d.rounded_rectangle(u(0.26, 0.16, 0.74, 0.32), 10, fill=(190, 215, 240))
    for i in range(3):
        for j in range(3): d.rounded_rectangle(u(0.27 + j * 0.16, 0.4 + i * 0.16, 0.39 + j * 0.16, 0.52 + i * 0.16), 8, fill=(200, 205, 215) if (i, j) != (2, 2) else (70, 140, 230))
    save(im, "calc")

def cmd():
    im, d = canvas()
    d.rounded_rectangle(u(0.08, 0.16, 0.92, 0.84), 24, fill=(28, 30, 36)); d.rectangle(u(0.08, 0.16, 0.92, 0.26), fill=(70, 76, 90))
    d.line([u(0.2, 0.4), u(0.34, 0.52), u(0.2, 0.64)], fill=(230, 230, 235), width=22); d.line([u(0.4, 0.66), u(0.6, 0.66)], fill=(230, 230, 235), width=22)
    save(im, "cmd")

def browser():
    im, d = canvas()
    d.ellipse(u(0.1, 0.1, 0.9, 0.9), fill=(40, 150, 200)); d.ellipse(u(0.1, 0.1, 0.9, 0.9), outline=(20, 90, 150), width=20)
    d.arc(u(0.3, 0.1, 0.7, 0.9), 0, 360, fill=(220, 240, 250), width=16); d.line([u(0.1, 0.5), u(0.9, 0.5)], fill=(220, 240, 250), width=16)
    d.line([u(0.18, 0.3), u(0.82, 0.3)], fill=(220, 240, 250), width=12); d.line([u(0.18, 0.7), u(0.82, 0.7)], fill=(220, 240, 250), width=12)
    save(im, "browser")

def start():
    im, d = canvas()  # условная кнопка «Пуск»: четыре скруглённых синих квадрата с зазором
    for (x, y) in ((0.16, 0.16), (0.52, 0.16), (0.16, 0.52), (0.52, 0.52)): d.rounded_rectangle(u(x, y, x + 0.32, y + 0.32), 24, fill=(60, 160, 245))
    save(im, "start")

def search():
    im, d = canvas(); d.ellipse(u(0.18, 0.18, 0.66, 0.66), outline=(235, 235, 240), width=44); d.line([u(0.6, 0.6), u(0.84, 0.84)], fill=(235, 235, 240), width=52); save(im, "search")

def tray():
    im, d = canvas()  # сеть подключена (Ethernet)
    d.rounded_rectangle(u(0.12, 0.2, 0.88, 0.64), 18, outline=(235, 235, 240), width=34); d.line([u(0.5, 0.64), u(0.5, 0.84)], fill=(235, 235, 240), width=34); d.line([u(0.26, 0.86), u(0.74, 0.86)], fill=(235, 235, 240), width=34)
    save(im, "net_on")
    im, d = canvas()  # нет сети: глобус с крестиком
    d.ellipse(u(0.1, 0.1, 0.78, 0.78), outline=(235, 235, 240), width=30); d.line([u(0.1, 0.44), u(0.78, 0.44)], fill=(235, 235, 240), width=24); d.arc(u(0.28, 0.1, 0.6, 0.78), 0, 360, fill=(235, 235, 240), width=24)
    d.ellipse(u(0.56, 0.56, 0.96, 0.96), fill=(30, 34, 44)); d.line([u(0.64, 0.64), u(0.88, 0.88)], fill=(240, 90, 90), width=30); d.line([u(0.88, 0.64), u(0.64, 0.88)], fill=(240, 90, 90), width=30)
    save(im, "net_off")
    im, d = canvas()  # громкость
    d.polygon([u(0.1, 0.38), u(0.3, 0.38), u(0.52, 0.18), u(0.52, 0.82), u(0.3, 0.62), u(0.1, 0.62)], fill=(235, 235, 240))
    d.arc(u(0.42, 0.28, 0.72, 0.72), -50, 50, fill=(235, 235, 240), width=26); d.arc(u(0.42, 0.14, 0.9, 0.86), -50, 50, fill=(235, 235, 240), width=26)
    save(im, "volume")
    im, d = canvas()  # батарея
    d.rounded_rectangle(u(0.08, 0.3, 0.82, 0.7), 18, outline=(235, 235, 240), width=26); d.rectangle(u(0.84, 0.42, 0.92, 0.58), fill=(235, 235, 240)); d.rectangle(u(0.16, 0.38, 0.6, 0.62), fill=(235, 235, 240))
    save(im, "battery")
    im, d = canvas()  # USB
    d.line([u(0.5, 0.12), u(0.5, 0.88)], fill=(235, 235, 240), width=34); d.polygon([u(0.5, 0.04), u(0.38, 0.2), u(0.62, 0.2)], fill=(235, 235, 240))
    d.line([u(0.5, 0.62), u(0.26, 0.44), u(0.26, 0.34)], fill=(235, 235, 240), width=28); d.line([u(0.5, 0.52), u(0.74, 0.38), u(0.74, 0.3)], fill=(235, 235, 240), width=28)
    d.ellipse(u(0.18, 0.24, 0.34, 0.4), fill=(235, 235, 240)); d.rectangle(u(0.66, 0.22, 0.82, 0.36), fill=(235, 235, 240)); d.ellipse(u(0.4, 0.78, 0.6, 0.98), fill=(235, 235, 240))
    save(im, "usb")
    im, d = canvas()  # питание
    d.arc(u(0.16, 0.18, 0.84, 0.86), -60, 240, fill=(235, 235, 240), width=40); d.line([u(0.5, 0.1), u(0.5, 0.48)], fill=(235, 235, 240), width=40)
    save(im, "power")

os.makedirs(OUT, exist_ok=True)
thispc(); recycle(); folder(); folder("documents", True); gear(); notepad(); calc(); cmd(); browser(); start(); search(); tray(); print("ok")
