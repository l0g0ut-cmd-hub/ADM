#!/usr/bin/env python3
"""Ноутбук на столе: экран с открытым MAI (окно — снимок из «Инструкции по работе с MAI», разд. 1.3),
клавиатура. Запуск из корня репо: python3 tools/art/make_laptop.py"""
import os
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Textures"; REF = "docs/kb/reference"
F = lambda s, b=False: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf" % ("-Bold" if b else ""), s)

RES = "Assets/ADM/Resources"
SW, SH = 1600, 900

def wallpaper(W=SW, H=SH):
    """Собственные абстрактные обои в духе Windows 11 (не оригинальная картинка): тёмно-синий фон и мягкие «лепестки»."""
    import math
    im = Image.new("RGB", (W, H)); d = ImageDraw.Draw(im)
    for y in range(H):
        t = y / H; d.line([(0, y), (W, y)], fill=(int(8 + 14 * t), int(24 + 30 * t), int(64 + 50 * t)))
    from PIL import ImageFilter
    # «цветок» из полупрозрачных лепестков, каждый — повёрнутый эллипс с градиентом
    cx, cy = W * 0.5, H * 0.56
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for i in range(9):
        ang = -78 + i * 19.5
        pw, ph = 420, 150
        pet = Image.new("RGBA", (pw * 2, ph * 2), (0, 0, 0, 0)); p = ImageDraw.Draw(pet)
        for k in range(30):
            t = k / 30
            c = (int(40 + 120 * t), int(110 + 120 * t), int(220 + 35 * t), int(60 + 120 * t))
            p.ellipse((pw * (0.15 + 0.85 * t) , ph * (0.5 + 0.45 * t), pw * 2 - pw * 0.05 * t, ph * 2 - ph * (0.5 + 0.45 * t)), fill=c)
        pet = pet.rotate(-ang, resample=Image.BICUBIC, expand=True)
        layer.alpha_composite(pet, (int(cx - pet.width / 2), int(cy - pet.height / 2)))
    layer = layer.filter(ImageFilter.GaussianBlur(3))
    halo = layer.filter(ImageFilter.GaussianBlur(40))
    im = im.convert("RGBA"); im.alpha_composite(halo); im.alpha_composite(layer)
    im = im.convert("RGB")
    return im

def mai_icon(n=96):
    ic = Image.new("RGBA", (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(ic)
    d.rounded_rectangle((4, 4, n - 4, n - 4), n // 6, fill=(36, 40, 48, 255), outline=(200, 40, 50, 255), width=max(2, n // 24))
    d.rectangle((n * 0.22, n * 0.2, n * 0.78, n * 0.46), fill=(120, 200, 255, 255))  # экран АДМ
    d.rectangle((n * 0.3, n * 0.54, n * 0.7, n * 0.6), fill=(150, 150, 160, 255))    # купюроприёмник
    d.text((n * 0.5, n * 0.79), "MAI", font=F(int(n * 0.2), True), fill=(255, 255, 255, 255), anchor="mm")
    return ic

def taskbar(im, d, W, H, mai_running):
    d.rectangle((0, H - 48, W, H), fill=(26, 30, 40))
    cx = W // 2
    d.rounded_rectangle((cx - 66, H - 42, cx - 30, H - 6), 6, fill=(46, 52, 66))   # «Пуск» (условный значок)
    d.ellipse((cx - 56, H - 32, cx - 40, H - 16), outline=(120, 190, 255), width=3)
    d.rounded_rectangle((cx - 22, H - 42, cx + 14, H - 6), 6, fill=(46, 52, 66))   # поиск
    d.ellipse((cx - 12, H - 32, cx, H - 20), outline=(220, 220, 230), width=2); d.line([(cx - 1, H - 21), (cx + 5, H - 15)], fill=(220, 220, 230), width=2)
    ic = mai_icon(34); im.paste(ic, (cx + 24, H - 42), ic)
    if mai_running: d.line([(cx + 33, H - 5), (cx + 49, H - 5)], fill=(120, 190, 255), width=3)
    d.text((W - 100, H - 42), "20:51", font=F(18), fill=(235, 235, 240))
    d.text((W - 112, H - 22), "20.12.2026", font=F(13), fill=(200, 200, 210))

def desktop_icons(im, d, with_mai=True):
    # «Корзина» и MAI на рабочем столе
    bin_ = Image.new("RGBA", (72, 72), (0, 0, 0, 0)); b = ImageDraw.Draw(bin_)
    b.polygon([(16, 18), (56, 18), (52, 66), (20, 66)], fill=(200, 210, 225, 230)); b.rectangle((12, 10, 60, 16), fill=(220, 228, 240, 240))
    im.paste(bin_, (28, 20), bin_); d.text((64, 100), "Корзина", font=F(16), fill=(255, 255, 255), anchor="mm")
    if with_mai:
        ic = mai_icon(72); im.paste(ic, (28, 130), ic); d.text((64, 212), "MAI", font=F(16), fill=(255, 255, 255), anchor="mm")

def screen():
    os.makedirs(RES, exist_ok=True)
    wp = wallpaper()
    wp.save(os.path.join(RES, "LaptopWallpaper.png"))
    mai_icon(128).save(os.path.join(RES, "MaiIcon.png"))
    # 1) рабочий стол (так ноутбук выглядит изначально)
    im = wp.copy(); d = ImageDraw.Draw(im); desktop_icons(im, d); taskbar(im, d, SW, SH, False)
    im.save(os.path.join(OUT, "T_LaptopScreen.png")); im.save(os.path.join(RES, "LaptopDesktop.png"))
    # 2) запущен MAI (окно — снимок из инструкции)
    im = wp.copy(); d = ImageDraw.Draw(im); desktop_icons(im, d)
    win = Image.open(os.path.join(REF, "mai_window.png")).convert("RGB")
    k = min((SW - 80) / win.width, (SH - 90) / win.height)
    win = win.resize((int(win.width * k), int(win.height * k)), Image.LANCZOS)
    x0, y0 = (SW - win.width) // 2, 14
    d.rectangle((x0 + 6, y0 + 8, x0 + win.width + 6, y0 + win.height + 8), fill=(6, 14, 30))
    im.paste(win, (x0, y0)); taskbar(im, d, SW, SH, True)
    im.save(os.path.join(RES, "LaptopMai.png"))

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
