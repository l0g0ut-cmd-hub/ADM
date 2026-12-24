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


# контуры деталей цепи сверху, мм от оси своего шарнира; сняты с выпрямленных кадров (видео 2; 6,5; 11; 14,5 с). Те же числа — в BuildChainLink / BuildChainEnd
CHAIN_CUT = [(-11.7, 9.9), (-8, 10.9), (-4.8, 11.7), (0, 12.4), (4.5, 11.6), (8.1, 9.2), (10.6, 6.2), (11.7, 4.2)]            # вырез звена вокруг оси соседа: справа по дуге, слева прямее
END_R = [(11.8, 0), (11.8, -35.3), (2.4, -35.3), (0.4, -33.6), (-3.8, -11.8), (-4.4, -8), (-4.4, 0)]
END_F = [(-11.7, -5.4), (-9, -9.2), (-5, -11.9), (0, -12.9), (4, -12.3), (6, -11.4), (2.8, -31.3), (1.6, -33.9), (-0.3, -35.2), (-11.7, -35.2)]


# цвета деталей звена (клетки 4×4 мм справа от рисунка) — порядок тот же, что ChainCell в AdmV5Builder.cs
CHAIN_CELLS = [(40, 41, 44), (46, 47, 50), (8, 8, 9), (10, 10, 11), (146, 149, 154), (226, 226, 224), (196, 34, 30), (142, 184, 62), (112, 66, 146), (222, 136, 44)]
def chain_atlas(im, k):
    """Рисунок звена + справа табличка «18X25» с внутренней перемычки (7,2×16,4 мм, читается снизу вверх; v5_validator_pos_sensor_chains) и клетки цветов."""
    o = Image.new("RGBA", (int(38.8 * k), im.height), (0, 0, 0, 0)); o.paste(im, (0, 0)); W, H = int(7.4 * k), int(16.6 * k)
    t = Image.new("RGBA", (W, H), (46, 47, 50, 255)); d = ImageDraw.Draw(t); b = int(.35 * k)
    d.rectangle((b, b, W - b, H - b), fill=(33, 34, 37, 255)); d.line((b, H - b, W - b, H - b), fill=(104, 105, 108, 255), width=int(.45 * k)); d.line((W - b, b, W - b, H - b), fill=(74, 75, 78, 255), width=int(.25 * k)); d.line((b, b, b, H - b), fill=(20, 20, 22, 255), width=int(.3 * k))
    f = F(int(4.3 * k)); bb = f.getbbox("18X25"); w = Image.new("RGBA", (bb[2] - bb[0] + 12, bb[3] - bb[1] + 12), (0, 0, 0, 0)); e = ImageDraw.Draw(w)
    e.text((8 - bb[0], 8 - bb[1]), "18X25", font=f, fill=(20, 20, 22, 255)); e.text((4 - bb[0], 4 - bb[1]), "18X25", font=f, fill=(98, 99, 102, 255))
    w = w.resize((int(13.2 * k), int(3.5 * k)), Image.LANCZOS).rotate(90, expand=True); t.paste(w, ((W - w.width) // 2, (H - w.height) // 2), w); o.paste(t, (int(25.8 * k), 0))
    e = ImageDraw.Draw(o)
    for n, c in enumerate(CHAIN_CELLS): e.rectangle((int(34.2 * k), int((n * 4.4) * k), int(38.8 * k), int((n * 4.4 + 4.4) * k)), fill=c + (255,))
    return o


def chain_tops():
    """Верх звена кабель-цепи и двух видов концевиков по выпрямленным кадрам видео. Вверх — к скруглённому концу (+z), 24 px/мм."""
    k = 24; w = 24.8; BASE, MID, DARK, HI = (67, 68, 71), (51, 52, 55), (17, 17, 19), (86, 87, 90)   # темнее в 1,28 раза: на фото 1 и 2 звено не светлее поперечины
    rng = np.random.default_rng(5)
    def canvas(h): return Image.new("RGBA", (int(w * k), int(h * k)), (0, 0, 0, 0))
    def save(im, name):
        a = np.array(im).astype(int); a[..., :3] += rng.integers(-3, 4, a.shape[:2] + (1,)); im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
        im.resize((im.width // 2, im.height // 2), Image.LANCZOS).save(os.path.join(OUT, name))
    def smooth(q, n=8):   # плавная линия через точки
        q = [q[0]] + list(q) + [q[-1]]; o = []
        for a, b, c, e in zip(q, q[1:], q[2:], q[3:]):
            for t in np.linspace(0, 1, n, endpoint=False): o.append(tuple(.5 * (2 * b[m] + (c[m] - a[m]) * t + (2 * a[m] - 5 * b[m] + 4 * c[m] - e[m]) * t * t + (3 * b[m] - a[m] - 3 * c[m] + e[m]) * t ** 3) for m in (0, 1)))
        return o + [q[-1]]
    def poly(d, P, q, c): d.polygon([P(*v) for v in q], fill=c + (255,))
    def line(d, P, q, c, t):
        p = [P(*v) for v in q]; d.line(p, fill=c + (255,), width=int(t * k), joint="curve"); r = t * k / 2
        for x, y in (p[0], p[-1]): d.ellipse((x - r, y - r, x + r, y + r), fill=c + (255,))
    def arc(R, a, b): return [(R * np.cos(np.radians(t)), R * np.sin(np.radians(t))) for t in np.linspace(a, b, 40)]
    def pivot(d, P, x0=0., z0=0.):
        for r, c in ((4.35, DARK), (3.45, HI), (2.75, BASE), (2.3, DARK), (1.1, MID)): x, y = P(x0, z0); d.ellipse((x - r * k, y - r * k, x + r * k, y + r * k), fill=c + (255,))
    def vtext(im, s, P, x, z, size, rot):
        f = F(size); b = f.getbbox(s); t = Image.new("RGBA", (b[2] - b[0] + 8, b[3] - b[1] + 8), (0, 0, 0, 0)); e = ImageDraw.Draw(t)
        e.text((5 - b[0], 5 - b[1]), s, font=f, fill=(75, 76, 79, 255)); e.text((3 - b[0], 3 - b[1]), s, font=f, fill=(53, 54, 57, 255)); t = t.rotate(rot, expand=True)
        q = P(x, z); im.paste(t, (int(q[0] - t.width / 2), int(q[1] - t.height / 2)), t)
    def clip(im, P, *q):   # всё, что вышло за контур детали, убираем
        m = Image.new("L", im.size, 0); e = ImageDraw.Draw(m)
        for v in q: e.polygon([P(*t) for t in v], fill=255)
        a = np.array(im); a[..., 3] = np.minimum(a[..., 3], np.array(m)); return Image.fromarray(a, "RGBA")
    # звено: ось скруглённого конца на +18,45, ось соседа на −18,45; снизу к рисунку добавлена тень щели шириной 1 мм
    h2 = 18.45; top, bot = h2 + 12.2, -h2 + 3.0; im = canvas(top - bot); d = ImageDraw.Draw(im); P = lambda x, z: ((x + w / 2) * k, (top - z) * k); N = lambda x, z: P(x, z - h2)
    cut = smooth(CHAIN_CUT)
    line(d, N, [(x, z - .5) for x, z in cut], DARK, 1.0)
    poly(d, P, [(x, z + h2) for x, z in arc(11.6, 0, 180)] + [(x, z - h2) for x, z in cut], BASE)
    line(d, P, [(x, z + h2) for x, z in arc(11.2, 0, 180)], HI, .5)
    for sx in (-1, 1): line(d, P, [(sx * 11.2, h2), (sx * 11.2, -h2 + (11 if sx < 0 else 6))], HI, .8)
    line(d, N, [(x * .985, z + .85) for x, z in cut], HI, 1.5)                                          # светлый бортик вдоль выреза
    poly(d, N, [(-11, 23.2), (-6.2, 23.2), (-6.2, 13.4), (-11, 12.2)], (61, 62, 65)); line(d, N, [(-11, 23.2), (-6.4, 23.2)], (41, 42, 45), .35)   # ровная площадка слева, на ней точка
    x, y = N(-8.8, 18.3); d.ellipse((x - .7 * k, y - .7 * k, x + .7 * k, y + .7 * k), fill=(32, 33, 35, 255))
    pk = [(-2.4, 20.6), (1, 21.1), (4.5, 21.9), (9.5, 24.0), (9.5, 10.4), (6.5, 12.6), (3, 13.9), (-2.4, 14.3)]; poly(d, N, pk, MID)
    line(d, N, [(5.2 + 2.3 * np.cos(t), 17.7 + 2.3 * np.sin(t)) for t in np.linspace(0, 6.3, 40)], (39, 40, 43), .7)   # круглое гнездо в углублении
    line(d, N, [(9.3, 23.4), (9.3, 11)], DARK, .55); line(d, N, [(-2.3, 20.4), (-2.3, 14.6)], (29, 29, 31), .5)
    line(d, N, smooth([(-2.2, 20.1), (1, 20.6), (4.5, 21.3), (9.1, 23.5)]), DARK, 1.25)                    # тень под верхним краем углубления
    a, b = N(-6.1, 22.9), N(-4.5, 13.8); d.rectangle((*a, *b), fill=DARK + (255,)); a, b = N(-4.4, 22.9), N(-2.7, 13.8); d.rectangle((*a, *b), fill=HI + (255,))   # щель и стойка рядом с ней
    pivot(d, P, 0, h2); vtext(im, "YChcn", P, 7.9, h2 - 4.6, int(2.6 * k), 270)
    im = clip(im, P, [(x, z + h2) for x, z in arc(11.6, 0, 180)] + [(-11.6, h2), (-11.6, -h2 + 8.95), *[(x, z - h2 - 1.0) for x, z in cut[1:-1]], (11.6, -h2 + 3.3)]); save(chain_atlas(im, k), "T_ChainLink.png")
    # концевик со скруглённой головой
    top, bot = 12.6, -35.8; im = canvas(top - bot); d = ImageDraw.Draw(im); P = lambda x, z: ((x + w / 2) * k, (top - z) * k)
    poly(d, P, arc(12.2, 0, 360), BASE); poly(d, P, END_R, BASE); line(d, P, arc(11.85, 0, 205), HI, .55); line(d, P, [(11.45, 0), (11.45, -34.9), (2.6, -34.9), (.8, -33.4), (-3.4, -11.8)], HI, .55)
    for q in ([(-10.8, 2.0), (-7.6, 2.0)], [(-10.8, -1.2), (-7.2, -1.0)]): line(d, P, q, DARK, .95)
    line(d, P, [(-7.4, 2.0), (-7.4, -1.0)], (47, 48, 51), .5)
    line(d, P, [(-1.9, 11.6), (-1.5, 7.9), (1.6, 7.9), (2.0, 11.6)], DARK, .95); poly(d, P, [(-1.3, 12.1), (-1.0, 8.5), (1.1, 8.5), (1.4, 12.1)], HI)
    pivot(d, P); vtext(im, "18.5.2PZ", P, 8.0, -20, int(2.5 * k), 270); save(clip(im, P, arc(12.2, 0, 360), END_R), "T_ChainEndR.png")
    # концевик-пластинка с углублением под концом последнего звена
    top, bot = -5.0, -35.6; im = canvas(top - bot); d = ImageDraw.Draw(im); P = lambda x, z: ((x + w / 2) * k, (top - z) * k)
    poly(d, P, END_F, BASE); line(d, P, smooth([(-11.4, -6.2), (-9, -9.7), (-5, -12.4), (0, -13.4), (4, -12.8), (5.6, -12.0)]), HI, .9); line(d, P, [(-11.4, -6.2), (-11.4, -34.8), (-.4, -34.8), (1.3, -33.7), (2.4, -31.2), (5.6, -12)], HI, .7)
    n = [(-9.5, -15.2), (3.9, -15.2), (1.2, -31.6), (.2, -33.1), (-9.5, -33.1)]; poly(d, P, n, (62, 63, 66)); line(d, P, n[2:] + n[:1], (41, 42, 45), .4); line(d, P, [n[4], n[0]], (27, 27, 30), .7); line(d, P, n[:2], DARK, 1.1); line(d, P, n[1:3], (41, 42, 45), .4)
    vtext(im, "18.5.2PZ", P, -7.4, -24, int(2.2 * k), 90); save(clip(im, P, END_F), "T_ChainEndF.png")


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
    base = np.zeros((H, W, 3), np.float32); base[:] = (50, 68, 38); base += np.asarray(Image.fromarray(n).resize((W, H), Image.BICUBIC))[..., None] * 2.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); g = np.exp(-(((xx - 640) / 90) ** 2 + ((yy - 235) / 70) ** 2)); base += g[..., None] * np.array((12, 52, 12), np.float32)
    im = Image.fromarray(base.clip(0, 255).astype(np.uint8)).convert("RGBA"); d = ImageDraw.Draw(im, "RGBA")
    for sg in (1, -1):   # полосы сетки 2,4 мм шириной, ячейка 24×14,5 мм (v5_validator_pos_sensor_chains крупно)
        lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); e = ImageDraw.Draw(lay)
        for c in range(-3, 4): x0 = 190 + c * 480; e.line((x0, -20 if sg > 0 else H + 20, x0 + 767, H + 20 if sg > 0 else -20), fill=(112, 136, 84, 92), width=42)
        im.alpha_composite(lay)
    d = ImageDraw.Draw(im, "RGBA")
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
