#!/usr/bin/env python3
"""Текстуры ИБП и блока питания T-120D (по фото ups_photo.jpg, v5_drawers_open_ups_psu.jpg):
перфорация — сквозные отверстия (альфа 0, материал cutout), под ними внутренности; наклейки.
Запуск из корня репо: python3 tools/art/make_ups_psu.py"""
import os, numpy as np
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Textures"
BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
F = lambda s, b=False: ImageFont.truetype(BOLD if b else REG, s)
rng = np.random.default_rng(7)

def perf(name, w_mm, h_mm, ppm, base, hole_d, pitch, field, stagger=False, cut=True, hole_rgb=(10, 10, 11), grain=6):
    """field = (x0, y0, x1, y1) в мм — где сверлить; снаружи поля — сплошной металл."""
    W, H = int(w_mm * ppm), int(h_mm * ppm)
    a = np.zeros((H, W, 4), np.uint8)
    a[..., :3] = base; a[..., 3] = 255
    a[..., :3] = np.clip(a[..., :3].astype(int) + rng.integers(-grain, grain + 1, (H, W, 1)), 0, 255)
    im = Image.fromarray(a, "RGBA"); d = ImageDraw.Draw(im)
    r = hole_d * ppm / 2; x0, y0, x1, y1 = field
    row = 0; y = y0 + hole_d / 2
    while y <= y1 - hole_d / 2 + 1e-6:
        x = x0 + hole_d / 2 + (pitch / 2 if stagger and row % 2 else 0)
        while x <= x1 - hole_d / 2 + 1e-6:
            cx, cy = x * ppm, y * ppm
            # фаска: светлое кольцо сверху-слева, тёмное снизу-справа — край отверстия читается
            d.ellipse((cx - r - 1.5, cy - r - 1.5, cx + r + 1.5, cy + r + 1.5), fill=tuple(int(min(255, c * 1.35 + 8)) for c in base) + (255,))
            d.ellipse((cx - r + 0.8, cy - r + 0.8, cx + r + 1.6, cy + r + 1.6), fill=tuple(int(c * 0.55) for c in base) + (255,))
            d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=hole_rgb + ((0,) if cut else (255,)))
            x += pitch
        y += pitch * (0.866 if stagger else 1.0); row += 1
    im.save(os.path.join(OUT, name))
    return im

# --- ИБП: чёрная порошковая краска, крупная прямая сетка Ø4/6 мм в квадратном поле сверху
UW, UL = 135, 156   # 135×156 мм — по фото сверху 22.12 (ширина — против серой панели на том же уровне; глубина — по заднему торцу БП)
perf("T_UpsTop.png", UW, UL, 5, (24, 24, 26), 4.0, 6.0, (8, 14, 127, UL - 46), cut=True, grain=5)
perf("T_UpsSide.png", UL, 62, 5, (24, 24, 26), 3.0, 5.0, (UL - 72, 10, UL - 14, 54), cut=False, hole_rgb=(6, 6, 7), grain=5)  # часть боковины ниже бортов крышки

# шильдик ИБП (белый, мелкий текст, штрихкод, знаки)
def ups_label():
    W, H = 560, 340; im = Image.new("RGB", (W, H), (244, 244, 240)); d = ImageDraw.Draw(im)
    # мелкий текст на фото нечитаем — характеристики не выдумываем, только строки «как издали»
    for i in range(7):
        w = int(rng.integers(180, 330)); d.rectangle((18, 22 + i * 32, 18 + w, 34 + i * 32), fill=(120, 120, 124))
    d.rectangle((370, 20, 540, 120), outline=(60, 60, 64), width=3)
    for i in range(0, 160, 7): d.rectangle((378 + i, 30, 378 + i + (2 if i % 3 else 4), 96), fill=(30, 30, 30))

    d.text((370, 250), "CE  EAC", font=F(40, True), fill=(30, 30, 34))
    im.save(os.path.join(OUT, "T_UpsLabel.png"))
ups_label()

def ups_warn():
    W, H = 200, 424; im = Image.new("RGB", (W, H), (236, 176, 96)); d = ImageDraw.Draw(im)
    for i, t in enumerate(["При", "демон-", "таже", "выклю-", "чить", "ИБП"]):
        b = d.textbbox((0, 0), t, font=F(34, True)); d.text(((W - (b[2] - b[0])) / 2, 28 + i * 64), t, font=F(34, True), fill=(40, 30, 20))
    im.save(os.path.join(OUT, "T_UpsWarn.png"))
ups_warn()

def qr_sticker():
    W, H = 300, 360; im = Image.new("RGB", (W, H), (250, 250, 250)); d = ImageDraw.Draw(im)
    n = 25; cell = 10; ox, oy = 25, 20
    m = rng.integers(0, 2, (n, n))
    for (fx, fy) in ((0, 0), (n - 7, 0), (0, n - 7)):
        m[fy:fy + 7, fx:fx + 7] = 0; m[fy, fx:fx + 7] = m[fy + 6, fx:fx + 7] = 1; m[fy:fy + 7, fx] = m[fy:fy + 7, fx + 6] = 1; m[fy + 2:fy + 5, fx + 2:fx + 5] = 1
    for yy in range(n):
        for xx in range(n):
            if m[yy, xx]: d.rectangle((ox + xx * cell, oy + yy * cell, ox + xx * cell + cell - 1, oy + yy * cell + cell - 1), fill=(10, 10, 10))
    d.text((60, 295), "U 000001", font=F(34), fill=(20, 20, 20))
    im.save(os.path.join(OUT, "T_QrSticker.png"))
qr_sticker()

# --- блок питания T-120D: оцинкованная сетка Ø3.2 мм, шаг 4.6 мм, в шахматку (как у Mean Well)
PL, PW, PH = 199, 98, 38
perf("T_PsuTop.png", PL, PW, 8, (196, 198, 200), 3.2, 4.6, (30, 4, 195, 94), stagger=True, cut=True, grain=8)
side = perf("T_PsuSide.png", PL, PH, 8, (196, 198, 200), 3.2, 4.6, (30, 4, 195, 34), stagger=True, cut=True, grain=8)
side.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(OUT, "T_PsuSideB.png"))  # для противоположной боковины

def psu_term_label():
    W, H = 900, 70; im = Image.new("RGB", (W, H), (232, 232, 228)); d = ImageDraw.Draw(im)
    names = ["L", "N", "FG", "COM", "COM", "+V", "+V", "+12V", "COM"]
    cw = W / len(names)
    for i, t in enumerate(names):
        col = (200, 30, 30) if "+" in t else (30, 30, 30)
        d.rectangle((i * cw + 3, 6, (i + 1) * cw - 3, H - 6), outline=(150, 150, 150), width=2)
        b = d.textbbox((0, 0), t, font=F(30, True)); d.text((i * cw + cw / 2 - (b[2] - b[0]) / 2, 14), t, font=F(30, True), fill=col)
    im.save(os.path.join(OUT, "T_PsuTerm.png"))
psu_term_label()

def psu_label():
    W, H = 760, 300; im = Image.new("RGB", (W, H), (236, 236, 232)); d = ImageDraw.Draw(im)
    d.text((20, 14), "T-120D", font=F(52, True), fill=(20, 20, 24))
    for i in range(4):
        w = int(rng.integers(300, 520)); d.rectangle((20, 100 + i * 46, 20 + w, 118 + i * 46), fill=(120, 120, 124))
    d.text((600, 22), "CE", font=F(56, True), fill=(30, 30, 34))
    im.save(os.path.join(OUT, "T_PsuLabel.png"))
psu_label()

def psu_warn():
    W, H = 520, 120; im = Image.new("RGB", (W, H), (240, 205, 40)); d = ImageDraw.Draw(im)
    d.polygon([(20, 100), (60, 20), (100, 100)], outline=(20, 20, 20), width=6); d.text((52, 48), "!", font=F(44, True), fill=(20, 20, 20))
    for i in range(3):
        w = int(rng.integers(240, 380)); d.rectangle((124, 22 + i * 30, 124 + w, 36 + i * 30), fill=(40, 34, 10))
    im.save(os.path.join(OUT, "T_PsuWarn.png"))
psu_warn()
print("ok")
