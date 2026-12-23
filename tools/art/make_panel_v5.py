#!/usr/bin/env python3
"""Лицевые панели АДМ v5 эталонного аппарата (видео 22.12, фото сверху 22.12, фронтальное фото v5):
клавиатура 4×3 на тёмной вставке во всю высоту пояса, грань дисплея (рамка ЖК 72×40 мм и гнёзда 4 клавиш),
наклейка «Инструкция кассира» с четырьмя разделами (Авторизация / Внесение + Устранение замятия / Завершение / QR).
Всё нарисовано заново (векторно), фото коллеги не копируются. Запуск из корня репо: python3 tools/art/make_panel_v5.py"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = "Assets/ADM/Textures"
BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"


def F(sz, b=True):
    return ImageFont.truetype(BOLD if b else REG, sz)


def ctext(d, x, y, s, font, fill):
    b = d.textbbox((0, 0), s, font=font)
    d.text((x - (b[2] - b[0]) / 2 - b[0], y - b[1]), s, font=font, fill=fill)


# ---------------------------------------------------------------- клавиатура: 89×60 мм, 7,19 px/мм
def keypad():
    mm = 640 / 89.0
    W, H = 640, int(round(60 * mm))
    im = Image.new("RGB", (W, H), (112, 117, 127))
    d = ImageDraw.Draw(im)
    keys = [("1", "QZ."), ("2", "ABC"), ("3", "DEF"), ("^", "F1"),
            ("4", "GHI"), ("5", "JKL"), ("6", "MNO"), ("v", "F2"),
            ("7", "PRS"), ("8", "TUV"), ("9", "WXY"), ("0", "F3")]
    kw, kh = 18.5 * mm, 11.9 * mm
    xs = [W / 2 + c * mm for c in (-32.4, -10.8, 10.8, 32.4)]
    ys = [(60 - h) * mm for h in (52.0, 35.0, 19.5)]          # центры рядов: 52, 35 и 19,5 мм от низа пояса
    for i, (k, s) in enumerate(keys):
        r, c = divmod(i, 4)
        x0, y0 = xs[c] - kw / 2, ys[r] - kh / 2
        d.rounded_rectangle((x0 + 3, y0 + 5, x0 + kw + 3, y0 + kh + 5), 11, fill=(76, 80, 88))
        d.rounded_rectangle((x0, y0, x0 + kw, y0 + kh), 11, fill=(214, 216, 220), outline=(182, 185, 191), width=2)
        if k in "^v":
            cx, cy = x0 + kw / 2 - 4, y0 + kh / 2 + 4
            s2 = 1 if k == "^" else -1
            d.line([(cx - 17, cy + 9 * s2), (cx, cy - 9 * s2), (cx + 17, cy + 9 * s2)], fill=(58, 62, 70), width=6)
        else:
            d.text((x0 + 12, y0 + kh - 66), k, font=F(56, False), fill=(52, 55, 63))
        b = d.textbbox((0, 0), s, font=F(20, False))
        d.text((x0 + kw - 8 - (b[2] - b[0]), y0 + 5), s, font=F(20, False), fill=(52, 55, 63))
    im.save(os.path.join(OUT, "T_KeypadV5.png"))
    return W, H


# ---------------------------------------------------------------- грань дисплея: 95×80 мм (по склону), 6,74 px/мм
def screen_panel():
    mm = 640 / 95.0
    W, H = 640, int(round(80 * mm))
    im = Image.new("RGB", (W, H), (152, 157, 166))
    d = ImageDraw.Draw(im)
    top = 84.0                                                    # верхний край текстуры — 84 мм по склону от его низа

    def Y(t):
        return (top - t) * mm
    # рамка ЖК (чуть темнее пластика) 84×52 мм, окно 72×40 мм; центр — 54 мм по склону
    d.rounded_rectangle((W / 2 - 42 * mm, Y(80), W / 2 + 42 * mm, Y(28)), 12, fill=(126, 131, 140))
    d.rounded_rectangle((W / 2 - 37.5 * mm, Y(76.5), W / 2 + 37.5 * mm, Y(31.5)), 6, fill=(104, 110, 120))
    # гнёзда четырёх клавиш (сами клавиши — отдельные 3D-объекты): центры 15 мм по склону, шаг 20,5 мм
    for bx in (-30.75, -10.25, 10.25, 30.75):
        x0, x1 = W / 2 + (bx - 9.6) * mm, W / 2 + (bx + 9.6) * mm
        d.rounded_rectangle((x0, Y(21.6), x1, Y(8.4)), 12, fill=(118, 122, 130))
    im.save(os.path.join(OUT, "T_ScreenPanel.png"))
    return W, H


# ---------------------------------------------------------------- наклейка «Инструкция кассира» 203,5×66,5 мм
def sticker():
    W = 2048
    mm = W / 203.5
    H = int(round(66.5 * mm))
    im = Image.new("RGB", (W, H), (236, 236, 238))
    d = ImageDraw.Draw(im)
    mauve, light, white = (172, 156, 176), (210, 209, 214), (226, 226, 229)
    ink, grey = (28, 28, 32), (96, 96, 104)
    xs = [0, 0.213, 0.627, 0.818, 1.0]
    cols = [mauve, light, mauve, white]
    for i in range(4):
        d.rectangle((xs[i] * W, 0, xs[i + 1] * W, H), fill=cols[i])
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H - 1), int(2.5 * mm), fill=255)
    bg = Image.new("RGB", (W, H), (152, 157, 166))
    im = Image.composite(im, bg, mask)
    d = ImageDraw.Draw(im)

    def num(cx, cy, n):
        r = 2.6 * mm
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=ink)
        ctext(d, cx, cy - 2.1 * mm, str(n), F(int(3.6 * mm)), (240, 240, 240))

    def frame(x0, y0, x1, y1, fill=(236, 234, 238)):
        d.rounded_rectangle((x0 * W, y0 * mm, x1 * W, y1 * mm), int(2 * mm), fill=fill, outline=grey, width=4)

    def panel_sketch(x0, y0, x1, y1, btn):
        # схематичная панель АДМ с карманом и рукой на клавише
        X0, X1 = x0 * W, x1 * W
        d.line([(X0 + 10, y0 * mm + 0.55 * (y1 - y0) * mm), (X1 - 10, y0 * mm + 0.45 * (y1 - y0) * mm)], fill=grey, width=4)
        d.rectangle((X0 + 0.55 * (X1 - X0), y0 * mm + 0.58 * (y1 - y0) * mm, X1 - 14, y1 * mm - 10), outline=grey, width=4)
        d.polygon([(X0 + 12, y1 * mm - 12), (X0 + 0.38 * (X1 - X0), y0 * mm + 0.62 * (y1 - y0) * mm),
                   (X0 + 0.5 * (X1 - X0), y0 * mm + 0.7 * (y1 - y0) * mm), (X0 + 0.3 * (X1 - X0), y1 * mm - 12)],
                  fill=(250, 250, 250), outline=grey)
        if btn:
            bx, by = (X0 + X1) / 2 + 0.6 * mm, y0 * mm + 6.2 * mm
            d.rectangle((bx - 2.6 * mm, by - 1.3 * mm, bx + 2.6 * mm, by + 1.3 * mm), fill=(250, 250, 250), outline=ink, width=3)
            if btn == "play":
                d.polygon([(bx - 0.8 * mm, by - 0.9 * mm), (bx - 0.8 * mm, by + 0.9 * mm), (bx + 0.9 * mm, by)], fill=ink)
            else:
                d.rectangle((bx - 0.8 * mm, by - 0.8 * mm, bx + 0.8 * mm, by + 0.8 * mm), fill=ink)

    # 1 — Авторизация
    cx = (xs[0] + xs[1]) / 2 * W
    num(cx, 6.5 * mm, 1)
    ctext(d, cx, 10 * mm, "Авторизация", F(int(4.0 * mm)), ink)
    frame(xs[0] + 0.012, 21, xs[1] - 0.012, 41)
    ctext(d, cx - 2 * mm, 22.2 * mm, "Нажмите", F(int(3.0 * mm)), ink)
    panel_sketch(xs[0] + 0.012, 23.5, xs[1] - 0.012, 41, "play")
    for k, t in enumerate(["Следуйте командам", "на дисплее АДМ"]):
        ctext(d, cx, (47 + k * 4.6) * mm, t, F(int(3.1 * mm), False), (40, 40, 46))

    # 2 — Внесение по одной банкноте и Устранение замятия
    num(0.42 * W, 7 * mm, 2)
    cl = 0.325 * W
    ctext(d, cl, 10.5 * mm, "Внесение", F(int(3.9 * mm)), ink)
    ctext(d, cl, 15.2 * mm, "по одной банкноте", F(int(3.0 * mm), False), (40, 40, 46))
    frame(0.228, 20, 0.418, 61, fill=(232, 232, 236))
    ctext(d, cl, 22 * mm, "Внесите", F(int(3.0 * mm)), ink)
    ctext(d, cl, 25.6 * mm, "банкноту", F(int(3.0 * mm)), ink)
    panel_sketch(0.236, 28, 0.41, 44, None)
    for k, t in enumerate(["Повторяйте, пока", "не будут внесены", "все банкноты"]):
        ctext(d, cl, (46 + k * 4.4) * mm, t, F(int(2.9 * mm), False), (40, 40, 46))
    cr = 0.525 * W
    ctext(d, cr, 11.8 * mm, "Устранение замятия", F(int(3.0 * mm), False), (40, 40, 46))
    frame(0.437, 20, 0.613, 40)
    panel_sketch(0.445, 22, 0.605, 39, None)
    d.line([(cr - 1 * mm, 31 * mm), (cr - 1 * mm, 24 * mm)], fill=ink, width=6)
    d.polygon([(cr - 2.4 * mm, 25 * mm), (cr + 0.4 * mm, 25 * mm), (cr - 1 * mm, 23 * mm)], fill=ink)
    for k, t in enumerate(["Выдвиньте (1) блок", "приёма банкнот", "Поднимите (2) крышку", "купюроприёмника"]):
        ctext(d, cr, (43 + k * 4.3) * mm, t, F(int(2.9 * mm), False), (40, 40, 46))

    # 3 — Завершение
    c3 = (xs[2] + xs[3]) / 2 * W
    num(c3, 6.5 * mm, 3)
    ctext(d, c3, 10 * mm, "Завершение", F(int(3.9 * mm)), ink)
    frame(xs[2] + 0.01, 16, xs[3] - 0.01, 37)
    ctext(d, c3 - 4 * mm, 17 * mm, "Нажмите", F(int(2.9 * mm)), ink)
    panel_sketch(xs[2] + 0.01, 18.5, xs[3] - 0.01, 37, "stop")
    frame(xs[2] + 0.01, 39.5, xs[3] - 0.01, 63)
    ctext(d, c3 - 5 * mm, 41.5 * mm, "Заберите", F(int(2.9 * mm)), ink)
    ctext(d, c3 - 5 * mm, 45 * mm, "чек", F(int(2.9 * mm)), ink)
    X0, X1 = (xs[2] + 0.016) * W, (xs[3] - 0.016) * W
    d.polygon([(X0, 61 * mm), (X0 + 0.55 * (X1 - X0), 52 * mm), (X1, 55 * mm), (X0 + 0.45 * (X1 - X0), 62 * mm)], fill=(235, 235, 238), outline=grey)
    d.polygon([(X0 + 0.62 * (X1 - X0), 50 * mm), (X1 - 4, 42 * mm), (X1 - 4, 49 * mm), (X0 + 0.7 * (X1 - X0), 55 * mm)], fill=(252, 252, 252), outline=grey)

    # 4 — Инструкция кассира + QR (узор условный)
    c4 = (xs[3] + xs[4]) / 2 * W
    ctext(d, c4, 6 * mm, "Инструкция", F(int(3.6 * mm)), ink)
    ctext(d, c4, 10.5 * mm, "кассира", F(int(3.6 * mm)), ink)
    q, n = 25.0 * mm, 29
    qx, qy, cell = c4 - q / 2, 22 * mm, 25.0 * mm / 29
    d.rectangle((qx - 1.5 * mm, qy - 1.5 * mm, qx + q + 1.5 * mm, qy + q + 1.5 * mm), fill=(255, 255, 255))
    rng = np.random.default_rng(22)
    grid = rng.random((n, n)) < 0.48
    for fx, fy in ((0, 0), (n - 7, 0), (0, n - 7)):
        grid[fy:fy + 7, fx:fx + 7] = False
        for k in range(7):
            for m in range(7):
                if k in (0, 6) or m in (0, 6) or (2 <= k <= 4 and 2 <= m <= 4):
                    grid[fy + k, fx + m] = True
    for k in range(n):
        for m in range(n):
            if grid[k, m]:
                d.rectangle((qx + m * cell, qy + k * cell, qx + (m + 1) * cell, qy + (k + 1) * cell), fill=(18, 18, 20))
    im.save(os.path.join(OUT, "T_CashierStickerV5b.png"))
    return W, H


def sticker_printer():
    """Наклейка «Инструкция кассира» аппарата v5 со встроенным принтером (фронтальное фото v5 с принтером), 192×60 мм:
    слева QR «Инструкция кассира», в середине «Замена чековой ленты» (2 пиктограммы + 3 пункта), справа «Устранение замятия»
    (пиктограмма + 4 пункта). Нарисована заново векторно, пиктограммы схематичные, QR — условный узор."""
    W = 2048
    mm = W / 192.0
    H = int(round(60 * mm))
    ink, grey, txt = (28, 28, 32), (110, 110, 118), (52, 52, 58)
    im = Image.new("RGB", (W, H), (226, 226, 230))
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H - 1), int(2.5 * mm), fill=255)
    im = Image.composite(im, Image.new("RGB", (W, H), (152, 157, 166)), mask)
    d = ImageDraw.Draw(im)
    X = lambda v: v * mm
    # раздел 1 — QR
    d.rounded_rectangle((X(1.5), X(1.5), X(69), H - X(1.5)), int(2 * mm), fill=(240, 240, 242))
    d.text((X(4), X(2.5)), "Инструкция кассира", font=F(int(3.0 * mm), False), fill=txt)
    q, n = 36.0, 29
    qx, qy, cell = X(6), X(9), X(q) / n
    d.rectangle((qx - X(1.2), qy - X(1.2), qx + X(q) + X(1.2), qy + X(q) + X(1.2)), fill=(255, 255, 255))
    rng = np.random.default_rng(7)
    grid = rng.random((n, n)) < 0.48
    for fx, fy in ((0, 0), (n - 7, 0), (0, n - 7)):
        grid[fy:fy + 7, fx:fx + 7] = False
        for k in range(7):
            for m in range(7):
                if k in (0, 6) or m in (0, 6) or (2 <= k <= 4 and 2 <= m <= 4):
                    grid[fy + k, fx + m] = True
    for k in range(n):
        for m in range(n):
            if grid[k, m]:
                d.rectangle((qx + m * cell, qy + k * cell, qx + (m + 1) * cell, qy + (k + 1) * cell), fill=(18, 18, 20))

    def frame(x0, y0, x1, y1, label):
        d.rectangle((X(x0), X(y0), X(x1), X(y1)), fill=(246, 246, 248), outline=grey, width=3)
        d.text((X(x0) + X(1.2), X(y0) + X(0.6)), label, font=F(int(2.8 * mm)), fill=ink)

    def lines(x, y0, items, dy=3.4):
        for k, t in enumerate(items):
            d.text((X(x), X(y0 + k * dy)), t, font=F(int(2.35 * mm), False), fill=txt)

    # раздел 2 — Замена чековой ленты
    ctext(d, X(101), X(2.4), "Замена чековой ленты", F(int(3.0 * mm)), ink)
    frame(75, 8, 96, 30, "1"); frame(100, 8, 121, 30, "2")
    d.rectangle((X(80), X(16), X(92), X(27)), outline=ink, width=4)                    # принтер, крышка откинута
    d.line([(X(80), X(16)), (X(84), X(11))], fill=ink, width=4); d.line([(X(84), X(11)), (X(92), X(11))], fill=ink, width=4)
    d.line([(X(86), X(21)), (X(86), X(14))], fill=ink, width=5)
    d.polygon([(X(84.6), X(15)), (X(87.4), X(15)), (X(86), X(12.6))], fill=ink)
    d.rectangle((X(104), X(16), X(117), X(27)), outline=ink, width=4)                  # рулон в нише
    d.ellipse((X(106.5), X(16.5), X(114.5), X(24.5)), outline=ink, width=4); d.ellipse((X(109.3), X(19.3), X(111.7), X(21.7)), fill=ink)
    d.line([(X(114.5), X(20.5)), (X(116), X(13))], fill=ink, width=3)
    lines(74, 33, ["1. Потяните защёлку вверх", "   и откройте крышку принтера", "2. Поместите рулон в нишу",
                   "   концом рулона вверх", "3. Закройте крышку, прижав", "   конец рулона чековой ленты"])
    # раздел 3 — Устранение замятия
    ctext(d, X(161), X(2.4), "Устранение замятия", F(int(3.0 * mm)), ink)
    frame(135, 8, 168, 31, "1  2")
    d.line([(X(138), X(27)), (X(165), X(22))], fill=ink, width=4)                       # панель с выдвинутым блоком и крышкой
    d.rectangle((X(144), X(19), X(158), X(25)), outline=ink, width=4)
    d.line([(X(146), X(19)), (X(150), X(12))], fill=ink, width=4); d.line([(X(150), X(12)), (X(160), X(13))], fill=ink, width=4)
    d.line([(X(140), X(29)), (X(140), X(24))], fill=ink, width=4)
    lines(134, 33, ["1. Выдвиньте купюроприёмник", "   полностью на себя", "2. Поднимите крышку", "3. Извлеките банкноту",
                    "4. Задвиньте купюроприёмник", "   обратно до упора"], dy=3.3)
    im.save(os.path.join(OUT, "T_CashierStickerPrn.png"))
    return W, H


if __name__ == "__main__":
    print("keypad", keypad())
    print("screen", screen_panel())
    print("sticker", sticker())
    print("sticker_printer", sticker_printer())
