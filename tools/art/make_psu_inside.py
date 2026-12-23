"""Блок питания T-120D, вид сверху: перфорация крышки и начинка под ней.
Решётка снята с фото v5 сверху 21.12 (приведено к плоскости крышки): ряды идут поперёк блока, в ряду шаг 6,115 мм, между рядами 5,083 мм,
соседние ряды сдвинуты на полшага, отверстия Ø4,1; справа гладкое поле 6 мм, слева отверстия заходят на сгиб.
Начинка нарисована заново: у каждого отверстия — свой цвет того, что в нём видно (таблица ниже), поверх — крышечки электролитов."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
OUT = "Assets/ADM/Textures"
PX, PZ, DIA, X0, Y0 = 6.115, 5.083, 4.1, 6.19, 9.8     # мм; X0 — от левой кромки, Y0 — от заднего торца, ряд 0 чётный
cx = lambda r, c: X0 + PX * (c + .5 * (r % 2)); cy = lambda r: Y0 + PZ * r
PAL = dict(a=(29, 28, 22), b=(50, 49, 42), c=(61, 58, 47), d=(46, 88, 158), e=(79, 79, 71), f=(87, 81, 62), g=(103, 85, 49), h=(72, 88, 112), i=(124, 114, 84), j=(140, 112, 58), k=(140, 133, 108), l=(132, 131, 66),
    m=(116, 119, 108), n=(160, 150, 120), o=(184, 175, 148), p=(176, 174, 158), q=(200, 189, 158), r=(222, 180, 62), s=(222, 184, 74), t=(214, 212, 100), u=(208, 207, 190), v=(224, 223, 208))
ROWS = """................ .fieknkpp....... aekcnnbem....... .pkffifmm....... cmqdqqfbbcfbffk. .nabkqqnficcbffi fcbbnqmhmniicnn. .cbbbqkhhqlbiiin facbcoeppunbini.
.nbabifqqncknfnn fcceuumqofmqqbq. .mbcbuefbknfkfiq feeebccccccfqiq. .nbeacctttfbmqcv fnaaacttttbekno. .nnbbfctttlbhkev fqmmacttttbfokb. .nnbbcaacaacknmu fqehkeeecccfqou.
.nrrriiabaiinkmv fqgggukeacnnqob. .nqndnubeaqqqkeu fqhfckpbacqquqq. .ntttsqkeaoppunu kqfcbiqeacvvckq. .nqccbobebuubpku kqfikiqcbeuvveq. .noqoqqokppvpbou kqsssqqivmeevmq.
.nqjjgoqmueemmou kqqooqdeekboe... .ooooopmbkuoe... kqoqkqomvovkm... ................""".split()   # от заднего торца, в ряду слева направо; первый столбец — на сгибе

def lid(name, w, h, holes, base=(212, 211, 204), ppm=8):
    """w — вдоль блока (0 — перед), h — поперёк; holes — центры в мм"""
    rng = np.random.default_rng(7); W, H = int(w * ppm), int(h * ppm); a = np.zeros((H, W, 4), np.uint8); a[..., 3] = 255
    a[..., :3] = np.clip(np.array(base) + rng.integers(-7, 8, (H, W, 1)), 0, 255); im = Image.fromarray(a, "RGBA"); d = ImageDraw.Draw(im); r = DIA * ppm / 2
    for x, y in holes:
        X, Y = x * ppm, y * ppm; e = lambda k, dx=0, dy=0: (X - r - k + dx, Y - r - k + dy, X + r + k + dx, Y + r + k + dy)
        d.ellipse(e(2.4, -.6, .8), fill=(238, 238, 234, 255)); d.ellipse(e(.6), fill=(58, 56, 50, 255)); d.ellipse(e(-.6, -1.4, 1.2), fill=(10, 10, 11, 0))   # светлая кромка снизу слева, тень толщины листа справа сверху
    im.paste((0, 0, 0, 0), (0, 0, 20 * ppm, H)); return im   # передние 20 мм — ниша клеммника, крышки там нет

top = [(199 - cy(r), cx(r, c)) for r in range(-1, 33) for c in range(-1, 15 - r % 2)]
lid("T_PsuTop", 199, 98, top).save(os.path.join(OUT, "T_PsuTop.png"))
side = [(199 - cy(r), y) for r in range(-1, 33) for y in np.arange(4.2 + (PX / 2 if r % 2 else 0), 35, PX)]
s = lid("T_PsuSide", 199, 38, side); s.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(OUT, "T_PsuSideB.png"))
s2 = lid("T_PsuSide", 199, 38, side); s2.paste(tuple([200, 200, 196, 255]), (0, 0, 20 * 8, 38 * 8)); s2.save(os.path.join(OUT, "T_PsuSide.png"))   # справа до самого края — стенка основания

# --- начинка: 97×178 мм, лежит на 12,5 мм ниже крышки, середина на 10 мм ближе к заду
K = 8; W, H = 97 * K, 178 * K; rng = np.random.default_rng(12)
im = Image.new("RGB", (W, H), PAL["q"]); d = ImageDraw.Draw(im)
def at(r, c):   # точка платы, видная в отверстие с фото (плата глубже — сдвиг по лучу)
    x, y = cx(r, c) * 8, cy(r) * 8; return (.12828 * x - 50.96 + 48.5) * K, (99 - (106.44 - .12829 * y)) * K
fill = "qkcqnbqfqkcnq"
for r in range(-1, 33):
    for c in range(-1, 15 - r % 2):
        ch = ROWS[r + 1][c + 1]
        if ch == ".": ch = fill[int(rng.integers(len(fill)))]
        X, Y = at(r, c); hw, hh = PX * K / 2, PZ * K / 2; col = np.array(PAL[ch], float)
        hexa = [(X - hw, Y - hh * .62), (X, Y - hh * 1.34), (X + hw, Y - hh * .62), (X + hw, Y + hh * .62), (X, Y + hh * 1.34), (X - hw, Y + hh * .62)]
        d.polygon(hexa, fill=tuple(int(v) for v in np.clip(col + rng.integers(-6, 7), 0, 255)))
        m = col.mean()
        if m < 95:      # тёмные детали: рёбра радиатора, выводы — тонкие светлые штрихи
            x = X + rng.uniform(-9, 9); t = rng.uniform(-6, 6); d.line((x - t, Y - 13, x + t, Y + 13), fill=tuple(int(v * 1.9 + 18) for v in col), width=int(rng.integers(2, 5)))
        elif m < 165 and rng.random() < .45:   # между деталями — тени
            x = X + rng.uniform(-8, 8); d.rectangle((x - 5, Y - 14, x + 5, Y + 14), fill=tuple(int(v * .55) for v in col))
PXf = lambda px: (px - 240) / 6.22 * K; PYf = lambda py: (py - 45) / 6.34 * K
def C(x, y, dia, c): e = dia / 2; d.ellipse((PXf(x - e), PYf(y - e), PXf(x + e), PYf(y + e)), fill=c)
for q in ((720, 798, 62), (662, 846, 80), (722, 886, 70), (662, 924, 80), (724, 972, 70), (566, 976, 66), (545, 1098, 66), (630, 1084, 72)):   # электролиты: зелёная рубашка, серебристый верх с насечкой
    x, y, D = q; C(x, y, D, (30, 52, 44)); C(x, y, D * .82, (204, 208, 204)); C(x - D * .1, y - D * .1, D * .42, (232, 234, 230)); d.line((PXf(x - D * .3), PYf(y), PXf(x + D * .3), PYf(y)), fill=(140, 144, 140), width=4)
im.filter(ImageFilter.GaussianBlur(1.6)).resize((W * 3 // 4, H * 3 // 4), Image.LANCZOS).save(os.path.join(OUT, "T_PsuInside.png"))
