#!/usr/bin/env python3
"""Текстуры валидатора Moniron (по видео заказчика 21.12.2026, валидатор снят и раскрыт):
верх крышки тракта (знак «V» у переднего края, ступень и прорези у заднего конца), задняя торцевая панель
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
    # декаль верха крышки (без языка) 0,156 × 0,109 м → 1055 × 735 (≈6,8 px/мм); перед — слева.
    # Видео 22.12 (вид сверху на установленный валидатор, 2 с, кадр с повышенной яркостью) и фото 1: знак «V» ≈22×39 мм сразу
    # за передним краем; дальше до языка — ровный гладкий пластик без ступеней и прорезей (ячейки с рёбрами — в углублении
    # языка у шарнира, это геометрия, а не текстура). Наклейки со штрихкодом сверху нет (на этом аппарате).
    W, H = 1055, 735; im = Image.new("RGB", (W, H), (60, 62, 67)); d = ImageDraw.Draw(im)
    v = mark((21, 22, 25), part="v", h=200).rotate(-90, expand=True).resize((145, 284), Image.LANCZOS)   # остриё «>» — вперёд, к панели (видео)
    im.paste(v, (245, (H - v.height) // 2), v)   # знак 42×21,5 мм, 36 мм от передней кромки крышки (видео 2 с)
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

def side_mark():
    # надпись MONIRON, вдавленная в левый бок корпуса, 131,5 × 12,6 мм (каталог T-06767): буквы темнее бока, под верхней кромкой тень, нижняя кромка светлая
    m = mark((255, 255, 255), h=126); m = m.resize((1315, 126), Image.LANCZOS); a = np.array(m)[..., 3] > 127
    rgb = np.zeros(a.shape + (4,), np.uint8); rgb[a] = (47, 48, 52, 255)
    up = np.zeros_like(a); up[4:] = a[:-4]; rgb[a & ~up] = (22, 22, 24, 255)      # верхняя кромка в тени
    dn = np.zeros_like(a); dn[:-3] = a[3:]; rgb[a & ~dn] = (104, 106, 112, 255)   # нижняя ловит свет
    Image.fromarray(rgb, "RGBA").save(os.path.join(OUT, "T_ValSideMark.png"))

top(); rear(); side_mark(); print("ok")
