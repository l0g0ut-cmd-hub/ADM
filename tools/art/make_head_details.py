#!/usr/bin/env python3
"""Текстуры деталей головы по фото сверху без крышки (коллега заказчика, 22.12):
надпись на звеньях кабель-цепи «YChcn», маркировка концевика «18.5.2PZ», знак заземления (жёлтый круг),
лицевая сторона чёрного блока на задней стенке (мелкая перфорация, круглая головка в центре).
Запуск из корня репо: python3 tools/art/make_head_details.py"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = "Assets/ADM/Textures"
BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
F = lambda s: ImageFont.truetype(BOLD, s)


def text_decal(name, text, W, H, size, rgb):
    """Выпуклая надпись на тёмном пластике: светлая буква с тёмной тенью снизу, фон прозрачный."""
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    b = d.textbbox((0, 0), text, font=F(size))
    x = (W - (b[2] - b[0])) / 2 - b[0]
    y = (H - (b[3] - b[1])) / 2 - b[1]
    d.text((x + 2, y + 2), text, font=F(size), fill=(8, 8, 9, 200))
    d.text((x, y), text, font=F(size), fill=rgb + (255,))
    im.save(os.path.join(OUT, name))


def chain_tops():
    """Верх звена кабель-цепи и двух видов концевиков — по фото сверху 21.12 крупно. Вверх — к скруглённому концу (+z), 24 px/мм."""
    k = 24; w = 23.0; BASE, DARK, EDGE, HI = (84, 86, 92), (30, 30, 33), (52, 53, 57), (104, 106, 112)
    rng = np.random.default_rng(5)
    def canvas(h): return Image.new("RGBA", (int(w * k), int(h * k)), (0, 0, 0, 0))
    def grain(im):
        a = np.array(im).astype(int); a[..., :3] += rng.integers(-3, 4, a.shape[:2] + (1,)); return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
    def pivot(d, P):
        for r, c in ((4.1, DARK), (3.5, HI), (3.1, BASE), (1.75, EDGE), (1.35, (16, 16, 18))): x, y = P(0, 0); d.ellipse((x - r * k, y - r * k, x + r * k, y + r * k), fill=c)
    def vtext(im, s, P, x, z, size, rot):
        f = F(size); b = f.getbbox(s); t = Image.new("RGBA", (b[2] - b[0] + 8, b[3] - b[1] + 8), (0, 0, 0, 0)); e = ImageDraw.Draw(t)
        e.text((5 - b[0], 5 - b[1]), s, font=f, fill=HI + (255,)); e.text((3 - b[0], 3 - b[1]), s, font=f, fill=(38, 38, 42, 255)); t = t.rotate(rot, expand=True)
        q = P(x, z); im.paste(t, (int(q[0] - t.width / 2), int(q[1] - t.height / 2)), t)
    # звено: от −4,5 мм до скруглённого конца; ось на 28,45−11,5 мм
    z0, h2 = -4.5, 18.45; H = h2 + 11.5 - z0; im = canvas(H); d = ImageDraw.Draw(im); P = lambda x, z: ((x + w / 2) * k, (h2 + 11.5 - (z + h2)) * k)
    def body(R, c): x, y = P(0, 0); d.ellipse((x - R * k, y - R * k, x + R * k, y + R * k), fill=c); d.rectangle((x - R * k, y, x + R * k, im.height), fill=c)
    body(11.5, DARK + (255,)); body(10.95, HI + (255,)); body(10.6, BASE + (255,))
    zc = 0.4 - h2                                                    # середина ряда углублений
    cs = [(-2.6, 3.9), (8.8, 3.9)]
    tr = [P(-2.6 + 1.5 * (1 - (t / 3.9) ** 2), zc + t) for t in np.linspace(3.9, -3.9, 15)] + [P(8.8 - 1.5 * (1 - (t / 3.9) ** 2), zc + t) for t in np.linspace(-3.9, 3.9, 15)]
    d.polygon(tr, fill=(44, 45, 49, 255)); d.line(tr + tr[:1], fill=DARK + (255,), width=int(.45 * k))
    a, b = P(-11.2, zc + 3.9), P(-4.6, zc - 3.9); d.rectangle((*a, *b), fill=(62, 63, 68, 255), outline=DARK + (255,), width=int(.45 * k)); q = P(-7.7, zc); d.ellipse((q[0] - 9, q[1] - 9, q[0] + 9, q[1] + 9), fill=(18, 18, 20, 255))
    a, b = P(-4.6, zc + 4.2), P(-3.5, zc - 4.2); d.rectangle((*a, *b), fill=(16, 16, 18, 255))
    pivot(d, P); vtext(im, "YChcn", P, 7.6, -3.4, int(3.0 * k), 270); grain(im).resize((im.width // 2, im.height // 2), Image.LANCZOS).save(os.path.join(OUT, "T_ChainLink.png"))
    # концевик со скруглённой головой: 11,5 мм над осью, 31 мм под ней
    im = canvas(42.5); d = ImageDraw.Draw(im); P = lambda x, z: ((x + w / 2) * k, (11.5 - z) * k); x, y = P(0, 0)
    for R, c in ((11.5, DARK), (10.95, HI), (10.6, BASE)): d.ellipse((x - R * k, y - R * k, x + R * k, y + R * k), fill=c + (255,))
    tail = [P(*q) for q in [(11.3, 0), (11.3, -30.8), (2.6, -30.8), (1.1, -29), (-2.2, -10), (-3.4, 0)]]; d.polygon(tail, fill=BASE + (255,)); d.line(tail[:5], fill=DARK + (255,), width=int(.35 * k))
    for a, b in (((-11, .6), (-7, -.6)), ((-1.9, 10.6), (-1.1, 6.8)), ((1.1, 10.6), (1.9, 6.8))): d.rectangle((*P(a[0], a[1]), *P(b[0], b[1])), fill=(24, 24, 27, 255))
    pivot(d, P); vtext(im, "18.5.2PZ", P, 8.2, -17, int(2.5 * k), 270); grain(im).resize((im.width // 2, im.height // 2), Image.LANCZOS).save(os.path.join(OUT, "T_ChainEndR.png"))
    # концевик-пластинка с рамкой: 12,2…33,5 мм от оси
    im = canvas(21.3); d = ImageDraw.Draw(im); P = lambda x, z: ((x + w / 2) * k, (-12.2 - z) * k)
    o = [(-11.4, -12.2), (6.4, -12.2), (1.9, -30), (-0.5, -33.4), (-11.4, -33.4)]; d.polygon([P(*q) for q in o], fill=BASE + (255,)); d.line([P(*q) for q in o + o[:1]], fill=EDGE + (255,), width=int(.4 * k))
    n = [(-9.9, -14.0), (4.3, -14.0), (0.4, -29.4), (-1.4, -31.9), (-9.9, -31.9)]; d.polygon([P(*q) for q in n], fill=(74, 76, 81, 255)); d.line([P(*q) for q in n + n[:1]], fill=(20, 20, 22, 255), width=int(.75 * k), joint="curve")
    vtext(im, "18.5.2PZ", P, -7.4, -22.5, int(2.2 * k), 90); grain(im).resize((im.width // 2, im.height // 2), Image.LANCZOS).save(os.path.join(OUT, "T_ChainEndF.png"))


def ground_sign():
    W = 256
    im = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse((4, 4, W - 4, W - 4), fill=(236, 206, 30, 255), outline=(40, 34, 10, 255), width=6)
    c = W / 2
    k = (20, 20, 18, 255)
    d.line((c, 52, c, 128), fill=k, width=12)                 # стойка
    for i, half in enumerate((70, 48, 26)):                   # три черты
        yy = 132 + i * 26
        d.line((c - half, yy, c + half, yy), fill=k, width=11)
    im.save(os.path.join(OUT, "T_GroundSign.png"))


def net_box_face():
    """Лицевая сторона блока: рамка, поле мелкой перфорации, круглая головка (логотип) по центру, подписи по бокам."""
    W, H = 500, 420
    im = Image.new("RGBA", (W, H), (22, 22, 24, 255))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((60, 30, W - 60, H - 30), radius=18, fill=(30, 30, 33, 255), outline=(14, 14, 15, 255), width=5)
    for y in range(52, H - 50, 13):
        for x in range(82, W - 80, 13):
            d.ellipse((x - 3, y - 3, x + 3, y + 3), fill=(10, 10, 11, 255))
    c = (W // 2, H // 2 + 20)
    d.ellipse((c[0] - 42, c[1] - 42, c[0] + 42, c[1] + 42), fill=(150, 152, 156, 255), outline=(60, 60, 62, 255), width=5)
    d.line((c[0] - 22, c[1] - 22, c[0] + 22, c[1] + 22), fill=(70, 70, 74, 255), width=9)
    d.line((c[0] - 22, c[1] + 22, c[0] + 22, c[1] - 22), fill=(70, 70, 74, 255), width=9)
    # мелкая маркировка на боковых полях — на фото не читается, поэтому только светлые штрихи «как издали»
    for x0 in (26, W - 40):
        for y0, h in ((150, 60), (226, 26), (262, 18)):
            d.rectangle((x0, y0, x0 + 10, y0 + h), fill=(120, 120, 124, 255))
    im.save(os.path.join(OUT, "T_NetBox.png"))


if __name__ == "__main__":
    chain_tops()
    ground_sign()
    net_box_face()
    print("ok")


def val_seal():
    """Голографическая пломба на пьедестале валидатора. Эталон — видео 22.12 (13–14,5 с: «зелёное окошко» на лотке) и фото 1
    сверху (21.12, крупно): прозрачная плёнка на чёрном лотке, почти невидимая; два зелёных голографических пятна, у одного яркая
    четверть кольца; серый текст вдоль длинной стороны; номер замаскирован. Прежняя ярко-жёлтая пломба
    (со старой версии с защёлкой) на эталоне не встречается."""
    import numpy as np
    W, H = 560, 200
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    base = np.zeros((H, W, 3), np.float32); base[:] = (37, 45, 43)                      # фото 1 крупно: плёнка почти не отличается от лотка
    rng = np.random.default_rng(5); n = rng.normal(0, 1, (H // 8, W // 8)).astype(np.float32)
    base += np.asarray(Image.fromarray(n).resize((W, H), Image.BICUBIC))[..., None] * 2.2
    def glow(cx, cy, rx, ry, amp):
        g = np.exp(-(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2) ** 2)
        return g[..., None] * np.array(amp, np.float32)
    base += glow(236, 88, 34, 34, (18, 60, 10)) + glow(376, 158, 42, 40, (44, 92, 48))   # два голографических пятна
    r = np.hypot(xx - 226, yy - 104); a = np.degrees(np.arctan2(-(yy - 104), xx - 226))
    arc = (np.abs(r - 34) < 4) & (a > -8) & (a < 118); base[arc] = (188, 228, 150)      # яркая четверть кольца
    rim = (np.abs(r - 34) < 2.5) & ~arc; base[rim] = base[rim] * .6 + np.array((40, 66, 44))
    im = Image.fromarray(base.clip(0, 255).astype(np.uint8)).convert("RGBA")
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, W - 1, H - 1), radius=16, fill=255)
    im.putalpha(m)
    d = ImageDraw.Draw(im)
    d.text((304, 30), "MONIRON", font=F(30), fill=(128, 138, 134, 255))
    d.text((304, 76), "V05XXXX", font=F(38), fill=(120, 134, 128, 255))
    d.text((424, 172), "XXXXXX", font=F(15), fill=(120, 130, 126, 255))
    d.rounded_rectangle((2, 2, W - 3, H - 3), radius=15, outline=(74, 86, 82, 255), width=3)
    im.save(os.path.join(OUT, "T_ValSeal.png"))


val_seal()


def bag_note():
    """Опись в прозрачном кармане мешка (фото safe_open_bag): белый лист с рукописными строками синей ручкой —
    текст на фото не читается, поэтому только «почерк» без слов."""
    import math, random
    W, H = 300, 475
    im = Image.new("RGB", (W, H), (240, 240, 234)); d = ImageDraw.Draw(im)
    rnd = random.Random(5)
    y = 40
    for line in range(9):
        x = 24 + rnd.randint(0, 20); end = W - 30 - rnd.randint(0, 120)
        pts = []
        while x < end:
            pts.append((x, y + 6 * math.sin(x * 0.35 + line) + rnd.uniform(-3, 3))); x += rnd.uniform(4, 8)
            if rnd.random() < 0.08: x += 14
        for i in range(len(pts) - 1):
            if abs(pts[i + 1][0] - pts[i][0]) < 10: d.line((pts[i], pts[i + 1]), fill=(40, 50, 120), width=3)
        y += 46
    im.save(os.path.join(OUT, "T_BagNote.png"))


bag_note()


def nameplate_top():
    """Шильдик на крышке головы, 101×52 мм, горизонтальный (v5_drawers_open_ups_psu, v5_left_panel_sticker_front).
    Серийный номер скрыт; строки, которые на фото не читаются, даны условными штрихами."""
    k = 14
    W, H = 101 * k, 52 * k
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    fb = lambda z: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", int(z * k))
    fr = lambda z: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", int(z * k))
    d.rounded_rectangle((0, 0, W - 1, H - 1), int(2.5 * k), fill=(240, 241, 237, 255))
    ink, gr = (38, 40, 46, 255), (120, 122, 126, 255)
    T = lambda x, y, t, f, c=ink: d.text((x * k, y * k), t, font=f, fill=c)
    T(4, 3.6, "MONIRON ADM 6  Ver.5", fb(2.9))
    d.rectangle((4 * k, 8.6 * k, 41 * k, 9.1 * k), fill=gr)
    T(4, 12.2, "СЕРИЙНЫЙ НОМЕР", fr(2.3), gr)
    x = 6.5 * k; r = np.random.default_rng(11) if "np" in globals() else None
    import random
    rnd = random.Random(11)
    while x < 34 * k:
        w = rnd.choice((3, 3, 5, 8)); d.rectangle((x, 18 * k, x + w - 1, 30.5 * k), fill=(52, 54, 58, 255)); x += w + rnd.choice((3, 5, 5, 8))
    T(6.5, 31.2, "2 600000 XXXXXX", fr(2.6), gr)
    d.ellipse((40.5 * k, 9.5 * k, 51 * k, 20 * k), fill=(140, 208, 78, 255))
    d.line([(43.3 * k, 14.6 * k), (45.3 * k, 17 * k), (48.6 * k, 12.4 * k)], fill=(40, 60, 30, 255), width=int(.8 * k))
    d.polygon([(54 * k, 3.4 * k), (57.2 * k, 6.4 * k), (57.2 * k, 9.6 * k), (54 * k, 6.6 * k)], fill=ink); d.polygon([(61.4 * k, 3.4 * k), (58.2 * k, 6.4 * k), (58.2 * k, 9.6 * k), (61.4 * k, 6.6 * k)], fill=ink)
    T(63, 3.0, "MONIRON", fb(6.0))
    y = 14.5
    for t in (None, "Питание: ~220-240В / 50-60Гц", "Потребляемая мощность: 80Вт", None, "Сейф: I класс устойчивости к взлому"):
        if t:
            f = fr(1.95); w = d.textbbox((0, 0), t, font=f)[2]; d.text((97 * k - w, y * k), t, font=f, fill=gr)
        else: d.rectangle((62 * k, (y + .7) * k, 97 * k, (y + 1.5) * k), fill=(168, 170, 172, 255))
        y += 4.2
    d.rectangle((4 * k, 37.6 * k, 97 * k, 37.9 * k), fill=(170, 172, 174, 255))
    d.rectangle((4 * k, 43 * k, 86 * k, 43.9 * k), fill=(168, 170, 172, 255))
    im.save(os.path.join(OUT, "T_Nameplate.png"))


nameplate_top()
