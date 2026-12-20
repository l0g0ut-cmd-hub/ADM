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

ICD = "Assets/ADM/Resources/Desktop"
def ic(name, n):
    return Image.open(os.path.join(ICD, name + ".png")).convert("RGBA").resize((n, n), Image.LANCZOS)

K = SH / 520.0  # те же размеры, что у рабочего стола в приложении (высота экрана = 520 ед.)
def k(v): return int(round(v * K))

def taskbar(im, d, W, H, mai_running):
    th = k(40); d.rectangle((0, H - th, W, H), fill=(28, 31, 38))
    bw = k(36); gx = W // 2 - (bw * 5 + k(120)) // 2; by = H - th + k(2)
    def btn(name, active=False):
        nonlocal gx
        i = ic(name, bw - k(12)); im.paste(i, (gx + k(6), by + k(6)), i)
        if active: d.rounded_rectangle((gx + bw // 2 - k(7), H - k(4), gx + bw // 2 + k(7), H - k(1)), k(2), fill=(115, 190, 255))
        gx += bw
    btn("start")
    d.rounded_rectangle((gx + k(4), by + k(5), gx + k(120), by + k(31)), k(13), fill=(52, 55, 64))
    i = ic("search", k(14)); im.paste(i, (gx + k(12), by + k(11)), i)
    d.text((gx + k(32), by + k(10)), "Поиск", font=F(k(11)), fill=(190, 190, 198)); gx += k(124)
    btn("folder"); btn("browser"); btn("settings"); btn("mai", mai_running)
    tx = W - k(96)
    d.text((W - k(6), H - th + k(19)), "20:51", font=F(k(11)), fill=(240, 240, 244), anchor="rb")
    d.text((W - k(6), H - th + k(21)), "20.12.2026", font=F(k(11)), fill=(240, 240, 244), anchor="rt")
    for name in ("battery", "volume", "net_off"):
        tx -= k(26) if name == "battery" else k(22); i = ic(name, k(16)); im.paste(i, (tx, H - th + k(12)), i)
    tx -= k(34); d.text((tx + k(16), H - th // 2), "РУС", font=F(k(11)), fill=(240, 240, 244), anchor="mm")

def desktop_icons(im, d):
    x, y, cw, ch = k(6), k(8), k(76), k(80)
    for name, label in (("thispc", "Этот компьютер"), ("recycle", "Корзина"), ("documents", "Документы"), ("mai", "MAI")):
        i = ic(name, k(40)); im.paste(i, (x + (cw - k(40)) // 2, y + k(4)), i)
        for line_i, line in enumerate(label.split(" ")):
            pos = (x + cw // 2, y + k(47) + line_i * k(13))
            d.text((pos[0] + 2, pos[1] + 2), line, font=F(k(11)), fill=(0, 0, 0), anchor="mt")
            d.text(pos, line, font=F(k(11)), fill=(255, 255, 255), anchor="mt")
        y += ch + k(4)

def screen():
    os.makedirs(RES, exist_ok=True)
    wp = wallpaper()
    wp.save(os.path.join(RES, "LaptopWallpaper.png"))
    # 1) рабочий стол (так ноутбук выглядит изначально)
    im = wp.copy(); d = ImageDraw.Draw(im); desktop_icons(im, d); taskbar(im, d, SW, SH, False)
    im.save(os.path.join(OUT, "T_LaptopScreen.png")); im.save(os.path.join(RES, "LaptopDesktop.png"))
    # 2) запущен MAI (окно — снимок из инструкции)
    im = wp.copy(); d = ImageDraw.Draw(im); desktop_icons(im, d)
    win = Image.open(os.path.join(REF, "mai_window.png")).convert("RGB")
    th = k(40)
    kk = min((SW - 80) / win.width, (SH - th - 30) / win.height)
    win = win.resize((int(win.width * kk), int(win.height * kk)), Image.LANCZOS)
    x0, y0 = (SW - win.width) // 2, 12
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
