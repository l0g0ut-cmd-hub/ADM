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
    # вставка 87×64 мм; клавиши 15,1×12,9 мм, шаг 20,8 мм, ряды 56 / 37,6 / 19,4 мм от низа панели (вставка — с 2,7 мм)
    mm = 12.0
    W, H = int(87 * mm), int(64 * mm)
    im = Image.new("RGB", (W, H), (126, 131, 141))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, W - 1, H - 1), int(1.5 * mm), outline=(150, 155, 164), width=4)
    keys = [("1", "QZ."), ("2", "ABC"), ("3", "DEF"), ("^", "F1"), ("4", "GHI"), ("5", "JKL"), ("6", "MNO"), ("v", "F2"),
            ("7", "PRS"), ("8", "TUV"), ("9", "WXY"), ("0", "F3")]
    kw, kh = 15.1 * mm, 12.9 * mm
    xs = [W / 2 + c * mm for c in (-31.2, -10.4, 10.4, 31.2)]
    ys = [H - (h - 2.7) * mm for h in (56.0, 37.6, 19.4)]
    ink = (44, 46, 52)
    for i, (k, t) in enumerate(keys):
        r, c = divmod(i, 4)
        x0, y0 = xs[c] - kw / 2, ys[r] - kh / 2
        d.rounded_rectangle((x0 + 3, y0 + 6, x0 + kw + 3, y0 + kh + 6), 14, fill=(78, 82, 90))
        d.rounded_rectangle((x0, y0, x0 + kw, y0 + kh), 14, fill=(228, 227, 222), outline=(200, 199, 194), width=2)
        if k in "^v":
            cx, cy = x0 + kw * 0.36, y0 + kh * 0.66
            q = 1 if k == "^" else -1
            d.line([(cx - 27, cy + 13 * q), (cx, cy - 13 * q), (cx + 27, cy + 13 * q)], fill=ink, width=9)
        else:
            f = F(82, False); b = d.textbbox((0, 0), k, font=f)
            d.text((x0 + 22 - b[0], y0 + kh - 14 - b[3]), k, font=f, fill=ink)
        f = F(34, False); b = d.textbbox((0, 0), t, font=f)
        d.text((x0 + kw - 14 - b[2], y0 + 12 - b[1]), t, font=f, fill=ink)
    im.save(os.path.join(OUT, "T_KeypadV5.png"))
    return W, H


# ---------------------------------------------------------------- накладка экрана 83,7×53 мм с окном 70,8×38,8 мм
def screen_panel():
    mm = 12.0
    W, H = int(83.7 * mm), int(53 * mm)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, W - 1, H - 1), int(1.6 * mm), fill=(140, 145, 154, 255))
    d.rounded_rectangle((4, 4, W - 5, H - 5), int(1.4 * mm), fill=(164, 169, 178, 255))
    x0, y0 = 6.85 * mm, 6.8 * mm
    d.rectangle((x0, y0, x0 + 70.8 * mm, y0 + 38.8 * mm), fill=(0, 0, 0, 0))
    im.save(os.path.join(OUT, "T_ScreenPanel.png"))
    return W, H


def printer_face():
    # лицо принтера 82,5×82,4 мм: контур крышки, щель с зубчатой гребёнкой, клапан-защёлка с выемкой под палец. Размеры — receipt_printer_panel (крупно,
    # выпрямлено по углам лица) и v5_front_printer_receipt; единица — 1/990 стороны лица
    from PIL import ImageFilter, ImageChops
    Q = 2; W = H = 990 * Q
    U = lambda u: (u - 10) * 990 / 975 * Q; V = lambda v: (v - 4) * 990 / 976 * Q
    im = Image.new("RGB", (W, H), (22, 22, 24)); d = ImageDraw.Draw(im)
    P = lambda pts: [(U(a), V(b)) for a, b in pts]
    line = lambda pts, c, w: d.line(P(pts), fill=c, width=int(w * Q), joint="curve")
    hi, lo = (120, 122, 126), (6, 6, 7)
    # крышка: паз по контуру; верхняя и нижняя кромки ловят свет
    line([(47, 190), (47, 948), (929, 948), (929, 190)], lo, 6); line([(47, 954), (931, 954)], (150, 152, 156), 5)
    line([(45, 189), (133, 189)], hi, 5); line([(840, 189), (930, 189)], hi, 5)
    # щель: сверху ниша, в ней гребёнка, ниже гребёнки глянцевый скос
    for k in range(int(V(190) - V(147))): t = k / (V(190) - V(147)); g = int(8 + 20 * (1 - abs(2 * t - 1))); d.line([(U(135), V(147) + k), (U(838), V(147) + k)], fill=(g + 3, g, g))
    for k in range(int(V(246) - V(190))): t = k / (V(246) - V(190)); g = int(56 - 24 * t); d.line([(U(135), V(190) + k), (U(838), V(190) + k)], fill=(g, g, g + 2))
    d.polygon(P([(133, 145), (168, 163), (150, 190), (133, 190)]), fill=(5, 5, 6)); line([(135, 147), (135, 246)], (9, 9, 10), 4); line([(838, 147), (838, 246)], (62, 63, 66), 3)
    d.polygon(P([(816, 178), (838, 186), (838, 200), (816, 200)]), fill=(6, 6, 7))
    z = [(152 + 3.3 * k, 184 + (3.2 if k % 2 else -3.2)) for k in range(201)]
    line([(a, b + 6) for a, b in z], (7, 7, 8), 7); line(z, (190, 192, 196), 4)
    # клапан: прямые бока, круглые нижние углы, низ плавно переходит в выемку под палец
    xl, xr, yt, yc, yb = 243., 733., 333., 497., 580.
    cl = [(xl + 88 * (1 - np.cos(a)), yc + (yb - yc) * np.sin(a)) for a in np.linspace(0, np.pi / 2, 20)]; cr = [(xl + xr - a, b) for a, b in cl]
    x0, x1 = cl[-1][0] + 14, cr[-1][0] - 14
    dip = [(x0 + (x1 - x0) * t, yb + 5 + 72 * np.sin(np.pi * t) ** .62) for t in np.linspace(0, 1, 60)]
    m = Image.new("L", im.size, 0); ImageDraw.Draw(m).polygon(P(dip), fill=255); m = m.filter(ImageFilter.GaussianBlur(3 * Q))
    gr = Image.new("RGB", im.size, (22, 22, 24)); e = ImageDraw.Draw(gr); ya, yz = int(V(yb - 4)), int(V(yb + 80))
    for y in range(ya, yz): t = (y - ya) / (yz - ya); v = int(14 + 70 * t ** 1.7); e.line([(0, y), (W, y)], fill=(v, v, v + 2))
    im.paste(gr, (0, 0), m); d = ImageDraw.Draw(im); line = lambda pts, c, w: d.line(P(pts), fill=c, width=int(w * Q), joint="curve")
    line([(xl, yt), (xl, yc)] + cl[1:], (6, 6, 7), 5); line([(xr, yt), (xr, yc)] + cr[1:], (6, 6, 7), 5)
    g = Image.new("L", im.size, 0); e = ImageDraw.Draw(g)
    e.line(P([(a - 3, b + 5) for a, b in cl[7:]] + [(x0, yb + 7)]), fill=150, width=6 * Q, joint="curve"); e.line(P([(a + 1, b + 5) for a, b in cr[9:]] + [(x1, yb + 7)]), fill=80, width=4 * Q, joint="curve")
    e.line(P([(a, b + 1) for a, b in dip[14:46]]), fill=45, width=5 * Q, joint="curve")
    im.paste((150, 152, 156), (0, 0), g.filter(ImageFilter.GaussianBlur(1.6 * Q)))
    d = ImageDraw.Draw(im); d.line(P([(xl + 2, yt), (xr - 2, yt)]), fill=(100, 102, 106), width=5 * Q); d.line(P([(xl + 2, yt - 5), (xr - 2, yt - 5)]), fill=(8, 8, 9), width=3 * Q)
    im = im.resize((990, 990), Image.LANCZOS); im.save(os.path.join(OUT, "T_PrinterFace.png"))
    return im.size


def qr_ver5():
    """Наклейка на дверце v5, 58,6×96 мм (v5_front_printer_receipt, v5_front_printer_pax). QR — условный узор, номер скрыт."""
    k = 14; W, H = int(58.6 * k), 96 * k
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, W - 1, H - 1), int(2 * k), fill=(240, 238, 232, 255))
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, W - 1, H - 1), int(2 * k), fill=255)
    lo = Image.new("RGBA", (W, H), (0, 0, 0, 0)); ImageDraw.Draw(lo).rectangle((0, 68.5 * k, W, H), fill=(206, 188, 190, 255))
    im.paste(lo.crop((0, int(68.5 * k), W, H)), (0, int(68.5 * k))); im.putalpha(m); d = ImageDraw.Draw(im)
    n = 33; q = 40.0 * k; qx, qy = 9.3 * k, 6.5 * k; c = q / n; ink = (22, 22, 24, 255)
    g = np.random.default_rng(55).random((n, n)) < 0.48
    for fx, fy in ((0, 0), (n - 7, 0), (0, n - 7)):
        g[max(0, fy - 1):fy + 8, max(0, fx - 1):fx + 8] = False
        for a in range(7):
            for b in range(7): g[fy + a, fx + b] = a in (0, 6) or b in (0, 6) or (2 <= a <= 4 and 2 <= b <= 4)
    for a in range(n):
        for b in range(n):
            if g[a, b]: d.rectangle((qx + b * c, qy + a * c, qx + (b + 1) * c, qy + (a + 1) * c), fill=ink)
    ctext(d, W / 2, 47.6 * k, "2600000XXXXXX", F(int(2.7 * k), False), ink)
    ctext(d, W / 2, 55.6 * k, "серийный номер", F(int(2.3 * k), False), (130, 128, 124, 255))
    d.text((6.4 * k, 61.5 * k), "Ver. 5", font=F(int(3.2 * k)), fill=ink)
    for i, t in enumerate(("Для создания", "заявки в сервис", "отсканируйте", "QR-код")): d.text((6.4 * k, (72.0 + i * 4.7) * k), t, font=F(int(3.05 * k)), fill=(48, 40, 44, 255))
    e = (58, 48, 54, 255); x0, y0, x1, y1 = 38.6 * k, 64.5 * k, 51.4 * k, 90 * k
    d.rounded_rectangle((x0, y0, x1, y1), int(1.6 * k), fill=(206, 188, 190, 255), outline=e, width=int(.55 * k)); d.line((x0 + 4.4 * k, y0 + 1.5 * k, x1 - 4.4 * k, y0 + 1.5 * k), fill=e, width=int(.5 * k))
    d.rectangle((x0 + 2.6 * k, y0 + 6 * k, x1 - 2.6 * k, y0 + 12 * k), outline=e, width=int(.35 * k)); d.line((x0 + 1.6 * k, y0 + 9.4 * k, x1 - 1.6 * k, y0 + 9.4 * k), fill=e, width=int(.4 * k))
    d.ellipse((x0 + 4.7 * k, y1 - 6 * k, x1 - 4.7 * k, y1 - 2.6 * k), outline=e, width=int(.35 * k))
    d.polygon([(49.0 * k, 79.5 * k), (51.2 * k, 79.6 * k), (53.6 * k, 83 * k), (56.6 * k, 87.5 * k), (56.8 * k, 95.4 * k), (50.4 * k, 95.4 * k), (49.6 * k, 89 * k)], fill=(240, 238, 232, 255), outline=e)
    im.save(os.path.join(OUT, "T_QrVer5.png"))


def lock_face():
    """Замок сейфа PROMET PS 310/E31 — по Рис. 1.1 руководства и фото в сервисной инструкции: поле лица Ø83,6 мм (рамку рисует меш),
    подписи клавиш (цифры — Courier, буквы — гротеск), рельефное «OPEN ▶» на кольце."""
    import sys; sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "panels")); import lock_geom as K
    k = 24; S = int(83.6 * k); im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im); c = S / 2; P = lambda x, y: (c + x * k, c - y * k)
    disc = lambda r, f: d.ellipse((c - r * k, c - r * k, c + r * k, c + r * k), fill=f)
    disc(41.7, (6, 6, 7, 255))
    d.polygon([P(-24, 44), P(24, 44), P(20, 27), P(-20, 27)], fill=(24, 24, 27, 255)); ring = Image.new("L", (S, S), 0); ImageDraw.Draw(ring).ellipse((c - 41 * k, c - 41 * k, c + 41 * k, c + 41 * k), fill=255)
    d.polygon([P(-24, -44), P(24, -44), P(20, -26), P(-20, -26)], fill=(13, 12, 12, 255))
    d.line([P(*K.mm(q)) for q in [(748, 838), (757, 809), (820, 804), (889, 803), (958, 804), (1026, 810), (1035, 838)]], fill=(92, 88, 82, 255), width=int(.45 * k), joint="curve")
    d.rounded_rectangle((*P(-2.6, 41.4), *P(2.6, 39.6)), int(.4 * k), fill=(8, 8, 9, 255))
    d.polygon([P(*K.mm(q)) for q in K.FIELD], fill=(13, 13, 14, 255))
    a = np.array(im); a[np.array(ring) == 0, 3] = 0; Image.fromarray(a).resize((1024, 1024), Image.LANCZOS).save(os.path.join(OUT, "T_LockFace.png"))
    mono = "/usr/share/fonts/truetype/freefont/FreeMonoBold.ttf"; sans = "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf"
    sub = {"1": "ABC", "2": "DEF", "3": "GHI", "4": "JK", "5": "LM", "6": "NO", "7": "PQ", "8": "RST", "9": "UVW", "0": "XYZ"}
    q = 48; W, H = int(17 * q), int(11 * q)                    # 17×11 мм вокруг центра клавиши (K.CENTER)
    def cap(font, h):
        f = ImageFont.truetype(font, 200); b = f.getbbox("E"); return ImageFont.truetype(font, int(200 * h * q / (b[3] - b[1])))
    for n in K.KEYS:
        g = Image.new("RGBA", (W, H), (22, 22, 26, 0)); e = ImageDraw.Draw(g); ink = (22, 22, 26, 255); f = cap(mono, 3.95 if n in sub else 3.54)   # слова на чертеже ниже цифр: 3,7 против 4,3 мм
        b = f.getbbox(n); y = H / 2 - (1.32 if n in sub else -.45 if n == "On" else -.19) * q; ox = {"On": .19, "Enter": .7}.get(n, 0) * q; w0 = b[2] - b[0]; tw = min(w0, int(14.75 * q))      # «Enter» — 14,7 мм
        lt = Image.new("L", (w0 + 8, b[3] - b[1] + 8), 0); ImageDraw.Draw(lt).text((4 - b[0], 4 - b[1]), n, font=f, fill=255); lt = lt.resize((tw + 8, lt.height), Image.LANCZOS)
        g.paste(ink, (int(W / 2 + ox - lt.width / 2), int(y - lt.height / 2)), lt); e = ImageDraw.Draw(g)
        if n in sub:
            f = cap(sans, 1.85); w = [f.getlength(ch) for ch in sub[n]]; sp = .62 * q; x = W / 2 - (sum(w) + sp * (len(w) - 1)) / 2; b = f.getbbox("E")
            for ch, cw in zip(sub[n], w): e.text((x, H / 2 + 2.85 * q - (b[1] + b[3]) / 2), ch, font=f, fill=ink); x += cw + sp
        g.resize((W // 2, H // 2), Image.LANCZOS).save(os.path.join(OUT, f"T_LockKey_{n}.png"))
    # рельеф на кольце: светлая верхняя грань буквы и тёмная нижняя
    f = cap(sans.replace("Regular", "Bold"), 3.0)
    for i, ch in enumerate("OPEN>"):
        g = Image.new("RGBA", (5 * q, 5 * q), (120, 115, 106, 0)); e = ImageDraw.Draw(g)
        for off, col in ((.16, (74, 70, 64, 255)), (-.14, (236, 232, 222, 255)), (0, (168, 162, 150, 255))):
            if ch == ">": e.polygon([(1.3 * q, (1 + off) * q), (4 * q, (2.5 + off) * q), (1.3 * q, (4 + off) * q)], fill=col)
            else: b = f.getbbox(ch); e.text((2.5 * q - (b[0] + b[2]) / 2, (2.5 + off) * q - (b[1] + b[3]) / 2), ch, font=f, fill=col)
        g.resize((120, 120), Image.LANCZOS).save(os.path.join(OUT, f"T_LockOpen{i}.png"))


def side_barcode():
    # 43×20 мм (v5_top_view); номер скрыт
    im = Image.new("RGB", (860, 400), (240, 240, 238)); d = ImageDraw.Draw(im); r = np.random.default_rng(5); x = 160
    while x < 700:
        w = int(r.choice([4, 4, 8, 12])); d.rectangle((x, 96, x + w - 1, 262), fill=(30, 30, 32)); x += w + int(r.choice([4, 8, 8, 12]))
    ctext(d, 430, 278, "XXXXXXXXXXXX", F(38, False), (50, 50, 54))
    im.save(os.path.join(OUT, "T_SideBarcode.png"))


def side_orange():
    # оранжевая наклейка 49×21 мм на левом борту головы (v5_top_view): слева две строки, справа светлый круглый знак; текст на фото не читается
    im = Image.new("RGB", (980, 420), (238, 150, 44)); d = ImageDraw.Draw(im); r = np.random.default_rng(9)
    for y in (150, 236):
        x = 120
        while x < 560: w = int(r.integers(24, 78)); d.rounded_rectangle((x, y, x + w, y + 34), 8, fill=(176, 100, 26)); x += w + 16
    d.ellipse((664, 88, 908, 332), fill=(246, 226, 196), outline=(70, 46, 24), width=20)
    im.save(os.path.join(OUT, "T_SideOrange.png"))


def pocket_shade():
    # верх картинки — задний край (щель): темно; к переднему краю тень сходит на нет
    # пол канала сразу за дном кармана на треть темнее дна, под рукояткой уходит в черноту (яркость по трём фото v5: 0,66–0,74 до середины, 0,05–0,2 у щели)
    y = np.linspace(1, 0, 256)[:, None]; x = np.linspace(-1, 1, 256)[None]; t = np.clip((y - .42) / .52, 0, 1); a = .31 + .65 * t * t * (3 - 2 * t) + 0 * x
    im = np.zeros((256, 256, 4), np.uint8); im[..., 3] = (np.clip(a, 0, 1) * 255).astype(np.uint8); Image.fromarray(im).save(os.path.join(OUT, "T_PocketShade.png"))


def key30():
    # лицо замка сервисной зоны Ø21,2 мм: зеркальный хром (safe_open_bag и v5_printer_key крупно; на v5_front_printer_receipt оно чёрное только потому, что отражает
    # тёмное). На картинке — лишь то, что поверх хрома: чёрная щель по кромке, канавка кольца, прорезь с латунными пластинами, гравировка «30» снизу вверх
    q = 28; S = int(21.2 * q); c = S / 2; im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    def ring(r1, r0, f): d.ellipse((c - r1 * q, c - r1 * q, c + r1 * q, c + r1 * q), outline=f, width=max(1, int((r1 - r0) * q)))
    ring(10.5, 9.9, (12, 12, 13, 255)); ring(9.3, 9.12, (70, 72, 74, 255))
    R = lambda x0, y0, x1, y1: (c + x0 * q, c + y0 * q, c + x1 * q, c + y1 * q)
    d.rounded_rectangle(R(-1.45, -4.1, 1.45, 4.1), int(.45 * q), fill=(8, 7, 6, 255))
    for k in range(6): y = -3.6 + k * 1.22; d.rectangle(R(.15, y, 1.25, y + 1.0), fill=(150 - 9 * (k % 2), 108 - 8 * (k % 2), 52, 255)); d.rectangle(R(-1.2, y + .25, -.1, y + .8), fill=(64, 44, 22, 255))
    f = F(int(3.6 * q), False); b = f.getbbox("30"); t = Image.new("L", (b[2] - b[0] + 4, b[3] - b[1] + 4), 0); ImageDraw.Draw(t).text((2 - b[0], 2 - b[1]), "30", font=f, fill=255); t = t.rotate(90, expand=True)
    im.paste((96, 98, 96, 255), (int(c + 3.0 * q) + 5, int(c - t.height / 2) + 5), t); im.paste((236, 238, 234, 255), (int(c + 3.0 * q), int(c - t.height / 2)), t)
    im = im.resize((512, 512), Image.LANCZOS); im.save(os.path.join(OUT, "T_Key30.png"))
    return im.size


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
    """Наклейка аппарата v5 с принтером (v5_front_printer_receipt): 188,5×69 мм, Г-образная — слева внизу вырез 68×19,5 мм под
    принтер. QR на белом поле, «Замена чековой ленты» (2 рисунка, 3 пункта), «Устранение замятия» (рисунок, 4 пункта).
    Координаты полей сняты с фото; рисунки нарисованы заново, QR — условный узор."""
    mm = 2048 / 188.5
    W, H = 2048, int(round(69 * mm))
    X = lambda v: (v - 44.0) * mm                       # мм от левой кромки панели
    Y = lambda v: (86.8 - v) * mm                       # мм по склону от верха пояса
    bg, ink, gr = (238, 229, 227), (74, 66, 66), (120, 110, 110)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im); r = int(3 * mm)
    d.rounded_rectangle((0, 0, W - 1, Y(37.5)), r, fill=bg); d.rounded_rectangle((X(112.5), 0, W - 1, H - 1), r, fill=bg)
    # шрифт прямой, рубленый гуманистический (v5_printer_key крупно); кегль — по ширине строк: 46,4 мм у «1. Выдвиньте купюроприемник», 31,5 мм у заголовка
    def osans(text, w_mm, wt):
        f = ImageFont.truetype("/usr/share/fonts/truetype/google-fonts/ofl/opensans/OpenSans[wdth,wght].ttf", 200); f.set_variation_by_axes([wt, 100] if f.get_variation_axes()[0]["maximum"] > 400 else [100, wt])
        s = 200 * w_mm * mm / f.getlength(text); g = ImageFont.truetype(f.path, int(round(s))); g.set_variation_by_axes([wt, 100] if f.get_variation_axes()[0]["maximum"] > 400 else [100, wt]); return g
    it = osans("1. Выдвиньте купюроприемник", 46.4, 430); tt = osans("Устранение замятия", 31.5, 700)
    ctext(d, X(68.5), Y(85.2), "Инструкция кассира", tt, ink); ctext(d, X(143), Y(85.6), "Замена чековой ленты", tt, ink); ctext(d, X(207), Y(86.0), "Устранение замятия", tt, ink)
    d.rectangle((X(46.8), Y(81.6), X(90), Y(40.4)), fill=(250, 250, 250))
    n = 33; q = 33.2 * mm; qx, qy = X(51.6), Y(77.6); c = q / n
    g = np.random.default_rng(7).random((n, n)) < 0.48
    for fx, fy in ((0, 0), (n - 7, 0), (0, n - 7)):
        g[max(0, fy - 1):fy + 8, max(0, fx - 1):fx + 8] = False
        for k in range(7):
            for m in range(7):
                g[fy + k, fx + m] = k in (0, 6) or m in (0, 6) or (2 <= k <= 4 and 2 <= m <= 4)
    for k in range(n):
        for m in range(n):
            if g[k, m]: d.rectangle((qx + m * c, qy + k * c, qx + (m + 1) * c, qy + (k + 1) * c), fill=(70, 70, 74))
    L = lambda pts, w=5, col=ink: d.line([(X(a), Y(b)) for a, b in pts], fill=col, width=w, joint="curve")
    P = lambda pts, f, w=4: (d.polygon([(X(a), Y(b)) for a, b in pts], fill=f), L(pts + pts[:1], w))
    for x0, x1, a, b in ((120.9, 143.2, 52, 81), (144.6, 168, 52, 81), (184.2, 227.4, 51.2, 81)): d.rectangle((X(x0), Y(b), X(x1), Y(a)), outline=gr, width=5)
    wh, dk = (248, 246, 244), (92, 86, 86)
    L([(131, 79), (141.5, 72), (141.5, 52.8), (130, 60)]); P([(130.5, 68.5), (135, 71.5), (139, 67.5), (134.5, 64)], wh)       # крышка принтера с защёлкой
    P([(121.6, 62), (127, 62.5), (133, 66.5), (134, 68.5), (131.5, 68.5), (127, 67), (121.6, 67.5)], wh); L([(134, 66), (134, 71)], 9); P([(132.8, 70.5), (135.2, 70.5), (134, 73)], ink)
    P([(156, 66), (166.5, 72), (166.5, 54)], dk); P([(146, 62), (152, 67), (158, 63), (152.5, 57.5)], wh); L([(153, 78.5), (166, 73)])                 # рулон, ниша, крышка
    P([(148.5, 73), (151, 76.5), (161.5, 72.5), (164.5, 68.5), (162.5, 64.5), (150, 69)], wh); d.ellipse((X(159.6), Y(72.6), X(164.6), Y(64.6)), fill=wh, outline=ink, width=4); d.ellipse((X(161.3), Y(70), X(163), Y(67.3)), outline=ink, width=4)
    L([(155, 78), (155, 73.5)], 8); P([(153.8, 74), (156.2, 74), (155, 71.5)], ink)
    # «Устранение замятия»: аппарат в изометрии, зона валидатора выдвинута, крышка поднята, рука слева, стрелки 1 и 2 (перерисовано по фото)
    def M(x, y):
        t = (y - 660) / 715; xl, xr = 140 - 50 * t, 1420 - 30 * t; u = min(max((x - xl) / (xr - xl), .006), .994); yt, yb = 660 - 15 * u, 1385 - 20 * u; return (184.2 + 43.2 * u, 81 - 29.8 * (y - yt) / (yb - yt))
    G = lambda pts, w=4, col=gr: L([M(*q) for q in pts], w, col)
    def S(pts, f=wh, w=4, col=gr): d.polygon([(X(a), Y(b)) for a, b in (M(*q) for q in pts)], fill=f); G(pts + pts[:1], w, col)
    paper = (243, 236, 234)
    S([(600, 682), (850, 800), (760, 900), (700, 985), (560, 935), (480, 860), (470, 800), (560, 700)], paper); G([(590, 745), (715, 800), (700, 870), (640, 850)]); G([(590, 745), (530, 870), (500, 830), (562, 758), (590, 745)]); G([(560, 935), (690, 1000), (760, 1010)])
    G([(850, 800), (1265, 985)], 9, dk); G([(1265, 985), (1400, 905)]); G([(1265, 985), (1250, 1035), (1175, 1112), (1140, 1172), (1075, 1362)]); G([(1175, 1112), (1396, 998)]); G([(1190, 1362), (1392, 1185)])
    G([(1130, 955), (1112, 1010), (1022, 1082), (1142, 1172)]); G([(1062, 1058), (1180, 1112)]); G([(965, 1112), (1090, 1190), (1030, 1362)]); G([(870, 850), (1035, 932), (1015, 962), (855, 880)])
    S([(720, 905), (870, 882), (1010, 950), (770, 1052), (735, 1030)], wh); G([(765, 940), (780, 955), (770, 985), (830, 965)]); G([(1010, 950), (960, 1010), (800, 1075)]); G([(1130, 955), (1080, 940), (850, 1080)])
    S([(540, 980), (625, 1022), (965, 1215), (960, 1255), (800, 1352), (750, 1364), (620, 1290), (550, 1292), (430, 1170), (400, 1165), (395, 1110), (480, 1000)], paper)
    G([(500, 1090), (640, 1200), (620, 1240), (550, 1292)]); G([(540, 980), (500, 1090), (430, 1170)]); G([(480, 1010), (440, 1085), (420, 1150)]); G([(540, 1110), (600, 1065), (690, 1110), (640, 1200)]); G([(960, 1250), (900, 1240), (800, 1352)])
    S([(715, 1180), (850, 1250), (782, 1332), (650, 1242)], wh, 8, dk); G([(620, 1290), (735, 1362)], 16, dk); G([(560, 1300), (640, 1364)])
    S([(97, 1172), (290, 1160), (400, 1188), (505, 1190), (478, 1228), (505, 1262), (440, 1312), (310, 1352), (190, 1300), (92, 1296)], (252, 251, 249)); G([(370, 1222), (478, 1228)]); G([(385, 1262), (490, 1262)])
    def arrow(p0, p1, w, hw, hl):
        a, b = np.array(p0, float), np.array(p1, float); u = (b - a) / np.linalg.norm(b - a); n = np.array([-u[1], u[0]]); m = b - u * hl
        q = [a + n * w, m + n * w, m + n * hw, b, m - n * hw, m - n * w, a - n * w]; d.polygon([(X(i), Y(k)) for i, k in (M(*z) for z in q)], fill=ink)
    arrow((640, 985), (636, 862), 11, 44, 56); arrow((548, 1308), (425, 1368), 13, 42, 62)
    d.text((X(M(268, 0)[0]), Y(M(0, 1082)[1])), "1", font=tt, fill=ink); d.text((X(M(428, 0)[0]), Y(M(0, 918)[1])), "2", font=tt, fill=ink)
    for x, y, t in ((123.2, 79.6, "1"), (147, 79.8, "2")): d.text((X(x), Y(y)), t, font=tt, fill=ink)
    y = 48.8
    for t, dy in (("1. Потяните защелку вверх", 4.0), ("и откройте крышку принтера", 5.0), ("2. Поместите рулон в нишу", 4.0), ("концом рулона вверх", 5.0), ("3. Закройте крышку, прижав", 4.0), ("конец рулона чековой ленты", 0)):
        d.text((X(121.5), Y(y)), t, font=it, fill=ink); y -= dy
    y = 49.0
    for t, dy in (("1. Выдвиньте купюроприемник", 3.8), ("    полностью на себя", 5.2), ("2. Поднимите крышку", 5.2), ("3. Извлеките банкноту", 5.4), ("4. Задвиньте купюроприемник", 3.8), ("    обратно до упора", 0)):
        d.text((X(182), Y(y)), t, font=it, fill=ink); y -= dy
    im.save(os.path.join(OUT, "T_CashierStickerPrn.png"))
    return W, H


if __name__ == "__main__":
    print("keypad", keypad())
    print("screen", screen_panel())
    print("sticker", sticker())
    print("sticker_printer", sticker_printer(), printer_face(), key30(), pocket_shade(), side_barcode(), side_orange(), qr_ver5(), lock_face())
