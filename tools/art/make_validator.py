#!/usr/bin/env python3
"""Текстуры валидатора Moniron (по видео заказчика 21.12.2026, валидатор снят и раскрыт):
верх крышки тракта (ступень с прорезями у входа, знак «V», наклейка со штрихкодом), задняя торцевая панель
(логотип, CE, зелёная наклейка ОТК, табличка с S/N — номер скрыт), нижняя монтажная плита с надписью MONIRON.
Запуск из корня репо: python3 tools/art/make_validator.py"""
import os, numpy as np
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Textures"; REF = "docs/kb/reference"
F = lambda s, b=True: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf" % ("-Bold" if b else ""), s)

def mark(colour, alpha_bg=False, part="all", h=120):
    """Знак/надпись MONIRON из векторного растра заказчика: part='v' — только знак, 'all' — знак+надпись."""
    a = np.array(Image.open(os.path.join(REF, "moniron_logo_vector.png")).convert("L")).astype(np.float32)
    if part == "v": a = a[:, :250]
    m = np.clip((0xdd - a) / (0xdd - 0x77), 0, 1)
    ys, xs = np.where(m > 0.05); m = m[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    rgba = np.zeros(m.shape + (4,), np.uint8); rgba[..., :3] = colour; rgba[..., 3] = (m * 255).astype(np.uint8)
    im = Image.fromarray(rgba, "RGBA"); w = int(im.width * h / im.height)
    return im.resize((w, h), Image.LANCZOS)

BLACK = (24, 25, 28)

def top():
    # 0,30 × 0,12 м → 1500 × 600; вход (передний край, у серой губы) — слева
    W, H = 1500, 600; im = Image.new("RGB", (W, H), BLACK); d = ImageDraw.Draw(im)
    step = 470
    d.rectangle((0, 0, step, H), fill=(30, 31, 35))                  # приподнятая ступень у входа
    d.line((step, 0, step, H), fill=(12, 12, 14), width=6)
    # прорези у входа (как на видео: ряд узких окон и Г-образные пары)
    for i, y in enumerate((70, 170, 270, 370, 470)):
        d.rectangle((60, y, 150, y + 26), fill=(8, 8, 9))
    for y in (150, 330):
        d.rectangle((250, y, 280, y + 120), fill=(8, 8, 9)); d.rectangle((300, y + 60, 330, y + 120), fill=(8, 8, 9)); d.rectangle((300, y + 60, 380, y + 80), fill=(8, 8, 9))
    # знак «V» (вдавленный, темнее пластика) ближе к ступени
    v = mark((52, 54, 60), part="v", h=260).rotate(90, expand=True)
    im.paste(v, (step + 120, (H - v.height) // 2), v)
    # наклейка со штрихкодом
    x0, y0 = 1030, 200
    d.rectangle((x0, y0, x0 + 110, y0 + 230), fill=(235, 235, 232))
    rng = np.random.default_rng(5); y = y0 + 20
    while y < y0 + 190:
        w = int(rng.integers(2, 7)); d.rectangle((x0 + 18, y, x0 + 92, y + w), fill=(20, 20, 20)); y += w + int(rng.integers(2, 6))
    im.save(os.path.join(OUT, "T_ValTop.png"))

def rear():
    # задняя торцевая панель 0,12 × 0,085 м → 720 × 510
    W, H = 720, 510; im = Image.new("RGB", (W, H), BLACK); d = ImageDraw.Draw(im)
    d.ellipse((70, 40, 140, 110), fill=(40, 170, 80)); d.ellipse((88, 58, 122, 92), outline=(230, 250, 235), width=3)   # наклейка ОТК
    lg = mark((210, 212, 218), h=30); im.paste(lg, (230, 44), lg)
    d.text((610, 32), "CE", font=F(46), fill=(210, 212, 218))
    for i, y in enumerate((88, 108)): d.rectangle((300, y, 300 + (170 if i == 0 else 120), y + 9), fill=(120, 122, 128))   # мелкий текст (нечитаемо)
    d.rectangle((520, 86, 690, 95), fill=(120, 122, 128)); d.rectangle((560, 106, 690, 115), fill=(120, 122, 128))
    # табличка со штрихкодом и S/N (номер скрыт)
    d.rectangle((250, 140, 690, 245), fill=(236, 236, 233))
    rng = np.random.default_rng(9); x = 270
    while x < 670:
        w = int(rng.integers(2, 7)); d.rectangle((x, 152, x + w, 210), fill=(20, 20, 20)); x += w + int(rng.integers(2, 6))
    d.text((470, 228), "S/N: 17XXXXX", font=F(24, False), fill=(20, 20, 20), anchor="mm")
    d.rectangle((560, 262, 690, 270), fill=(90, 92, 98))
    im.save(os.path.join(OUT, "T_ValRear.png"))

def bottom():
    # нижняя монтажная плита 0,30 × 0,12 м: надпись MONIRON (вдавлена, темнее)
    W, H = 1500, 600; im = Image.new("RGB", (W, H), BLACK)
    lg = mark((48, 50, 56), h=110); im.paste(lg, ((W - lg.width) // 2 + 120, 120), lg)
    im.save(os.path.join(OUT, "T_ValBottom.png"))

top(); rear(); bottom(); print("ok")
