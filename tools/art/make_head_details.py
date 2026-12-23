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
    # жёлтый кружок Ø22 с тонким чёрным ободом чуть внутри края и жирным знаком (фото 1 крупно)
    K = 2; W = 256 * K; im = Image.new("RGBA", (W, W), (0, 0, 0, 0)); d = ImageDraw.Draw(im); c = W / 2; k = (24, 22, 16, 255)
    d.ellipse((4 * K, 4 * K, W - 4 * K, W - 4 * K), fill=(255, 240, 0, 255)); d.ellipse((13 * K, 13 * K, W - 13 * K, W - 13 * K), outline=k, width=7 * K)
    d.line((c, 44 * K, c, 124 * K), fill=k, width=15 * K)
    for i, half in enumerate((72, 48, 24)): yy = (126 + i * 30) * K; d.line((c - half * K, yy, c + half * K, yy), fill=k, width=15 * K)
    im.resize((256, 256), Image.LANCZOS).save(os.path.join(OUT, "T_GroundSign.png"))


def magicbox_face():
    """Лицо MagicBox Ingenico (фото 1 крупно и ЗИП T-06039): канавка со скруглением, поле мелкой перфорации 15×13, справа плашка с мелким тиснёным
    текстом и стрелкой, слева значки гнёзд. 51,5×31 мм, 20 px/мм; верх картинки — к задней стенке."""
    q = 20; W, H = int(51.5 * q), 31 * q; im = Image.new("RGB", (W, H), (30, 31, 34)); d = ImageDraw.Draw(im)
    dk, lt = (8, 8, 9), (74, 76, 82)
    X = lambda mm: int((mm - 0.5) * q); Y = lambda t: int((t - 9.5) * q)          # t — от задней кромки корпуса
    d.rounded_rectangle((X(2), Y(10), W + 40, Y(41.6)), 34, outline=lt, width=3); d.rounded_rectangle((X(2) + 3, Y(10) + 3, W + 40, Y(41.6) + 3), 34, outline=dk, width=4)
    d.rectangle((X(10), Y(16.5), X(41.6), Y(40.7)), outline=dk, width=3); d.rectangle((X(10) + 3, Y(16.5) + 3, X(41.6) - 3, Y(40.7) - 3), outline=lt, width=1)
    for r in range(13):
        for c in range(15):
            x, y = X(11.3 + c * 2.07), Y(17.9 + r * 1.80); d.ellipse((x - 8, y - 8, x + 8, y + 8), fill=dk); d.arc((x - 9, y - 9, x + 9, y + 9), 20, 160, fill=(30, 30, 34), width=2)
    d.rounded_rectangle((X(42.4), Y(17.3), X(50.2), Y(40.2)), 10, outline=dk, width=3); d.rounded_rectangle((X(42.4) + 3, Y(17.3) + 3, X(50.2) + 3, Y(40.2) + 3), 10, outline=lt, width=1)
    import numpy as np
    r = np.random.default_rng(3)     # тиснёный текст на фото не читается — штрихи вместо букв, слов не выдумываем
    def strokes(x0, t0, t1, w):
        t = t0
        while t < t1:
            h = float(r.uniform(.35, .75)); d.rectangle((X(x0), Y(t), X(x0 + w), Y(t + .22)), fill=lt)
            if r.random() < .6: xs = x0 + (0 if r.random() < .5 else w - .25); d.rectangle((X(xs), Y(t), X(xs + .25), Y(t + h)), fill=lt)
            t += h + .35
    strokes(44.0, 18.6, 29.5, 1.3); strokes(46.6, 18.6, 27.0, 1.3)
    x, y = X(44.6), Y(33.5); d.polygon(((x + 20, y), (x + 74, y - 20), (x + 46, y + 6), (x + 70, y + 8), (x, y + 30), (x + 34, y + 10)), fill=lt)          # молния
    strokes(4.4, 15.0, 20.2, 1.7)
    d.arc((X(3.8), Y(27.6), X(8.4), Y(33.6)), 190, 320, fill=lt, width=13); d.ellipse((X(3.7), Y(29.6), X(5.1), Y(31.4)), fill=lt); d.ellipse((X(7.0), Y(27.6), X(8.5), Y(29.3)), fill=lt)   # трубка
    strokes(4.4, 34.6, 37.4, 1.7)
    im.save(os.path.join(OUT, "T_MagicBox.png"))


if __name__ == "__main__":
    chain_tops()
    ground_sign()
    magicbox_face()
    print("ok")


def val_seal():
    """Пломба на пьедестале (v5_carriage_jam_banknote крупно, 58×21 мм): прозрачная оливково-зелёная плёнка с косой сеткой светлых полос, вдоль неё чёрные
    знак и слово MONIRON, штрихкод, номер (замаскирован) и строка мелкого текста. На фото 1 под другим углом она почти не видна — поэтому тон тёмный."""
    import numpy as np
    k = 2; W, H = 1160, 420; rng = np.random.default_rng(5); n = rng.normal(0, 1, (H // 12, W // 12)).astype(np.float32)
    base = np.zeros((H, W, 3), np.float32); base[:] = (42, 54, 38); base += np.asarray(Image.fromarray(n).resize((W, H), Image.BICUBIC))[..., None] * 2.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); g = np.exp(-(((xx - 640) / 90) ** 2 + ((yy - 235) / 70) ** 2)); base += g[..., None] * np.array((12, 52, 12), np.float32)
    im = Image.fromarray(base.clip(0, 255).astype(np.uint8)).convert("RGBA"); d = ImageDraw.Draw(im, "RGBA")
    for c in range(-2, 7):
        for sg in (1, -1):
            x0 = c * 235; d.line((x0, 0 if sg > 0 else H, x0 + 330, H if sg > 0 else 0), fill=(72, 88, 62, 85), width=9)
    a = Image.open("docs/kb/reference/moniron_logo_vector.png").convert("RGBA"); al = a.getchannel("A")
    if al.getextrema()[0] == 255: al = a.convert("L").point(lambda v: 255 - v)
    al = al.point(lambda v: 255 if v > 127 else 0); al = al.crop(al.getbbox()); al = al.resize((620, 58), Image.LANCZOS); im.paste(Image.new("RGBA", al.size, (16, 20, 12, 255)), (330, 62), al)
    r = np.random.default_rng(11); x = 380
    while x < 940: w = int(r.choice((4, 4, 7, 10))); d.rectangle((x, 146, x + w, 226), fill=(16, 20, 12, 255)); x += w + int(r.choice((4, 6, 9)))
    d.text((500, 236), "V05XXXX", font=F(52), fill=(18, 22, 14, 255))
    d.text((236, 338), "При вскрытии появляется надпись", font=ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 32), fill=(20, 26, 16, 235))
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, W - 1, H - 1), radius=34, fill=255); im.putalpha(m)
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
