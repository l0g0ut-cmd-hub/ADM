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
UW, UL = 148.0, 166.5
# верх ИБП (фото 21.12, 12:22, крупно; мм в осях узла): отверстия Ø3,1 «косой сеткой» — в ряду шаг 8,15, рядов 25 через 4,22 со сдвигом
# на полшага; первый ряд в 65,2 мм от заднего торца, крайнее отверстие в 17,3 мм от левой кромки, в ряду 15 и 14 штук
def ups_top(ppm=8):
    W, H = int(UW * ppm), int(UL * ppm); base = (102, 103, 108); a = np.zeros((H, W, 4), np.uint8); a[..., :3] = base; a[..., 3] = 255
    a[..., :3] = np.clip(a[..., :3].astype(int) + rng.integers(-5, 6, (H, W, 1)), 0, 255); im = Image.fromarray(a, "RGBA"); d = ImageDraw.Draw(im); r = 1.55 * ppm
    for k in range(25):
        y = (UL - 65.2 - k * 4.22) * ppm
        for q in range(15 - k % 2):
            x = (UW - (17.3 + (q + .5 * (k % 2)) * 8.153)) * ppm    # x отсчитан справа: текстура на крышке развёрнута
            d.ellipse((x - r - 1.6, y - r - 1.6, x + r + 1.6, y + r + 1.6), fill=(132, 133, 138, 255)); d.ellipse((x - r + .8, y - r + .8, x + r + 1.6, y + r + 1.6), fill=(34, 34, 37, 255)); d.ellipse((x - r, y - r, x + r, y + r), fill=(8, 8, 9, 0))
    im.paste((0, 0, 0, 0), (int(W * (1 - 64.8 / UW)), int(H * (1 - 13.3 / UL)), W, H))     # вырез заднего левого угла под клеммник 220 В
    im.save(os.path.join(OUT, "T_UpsTop.png"))


ups_top()

# что видно внутри сквозь отверстия (фото 2 крупно) — своя картинка по замеренным местам: координаты в пикселях увеличенного снимка → мм
def ups_inside(ppm=6):
    from PIL import ImageFilter
    w, h = 134.0, 109.0; W, H = int(w * ppm), int(h * ppm)
    P = lambda x, y: (((x - 36) / 9.69 - (UW - w) / 2) * ppm, ((y - 6) / 9.5 - (UL - h) - .75) * ppm)
    im = Image.new("RGB", (W, H), (15, 17, 21)); d = ImageDraw.Draw(im)
    for _ in range(90):
        x, y = rng.uniform(0, W), rng.uniform(0, H); a, b = rng.uniform(8, 40), rng.uniform(6, 26); c = int(rng.integers(12, 32)); d.rectangle((x, y, x + a, y + b), fill=(c, c + 1, c + 5))
    im = im.filter(ImageFilter.GaussianBlur(3)); d = ImageDraw.Draw(im)
    for (x0, y0), (x1, y1), c in [((952, 560), (1112, 1700), (47, 50, 56)), ((1156, 560), (1192, 1700), (40, 43, 49)), ((150, 640), (366, 885), (50, 53, 58)), ((150, 1040), (300, 1100), (38, 40, 44))]:
        d.rectangle(P(x0, y0) + P(x1, y1), fill=c)
    d.rounded_rectangle(P(160, 900) + P(282, 1052), 12, fill=(122, 114, 52)); d.rounded_rectangle(P(240, 1130) + P(276, 1262), 6, fill=(92, 88, 46))
    im = im.filter(ImageFilter.GaussianBlur(1.6)); d = ImageDraw.Draw(im)
    def wire(pts, wd, c, hl):
        q = [P(*p) for p in pts]; d.line(q, fill=tuple(v // 2 for v in c), width=int(wd * ppm + 3), joint="curve"); d.line(q, fill=c, width=int(wd * ppm), joint="curve"); d.line([(x - 2, y - 2) for x, y in q], fill=hl, width=max(1, int(wd * ppm * .35)), joint="curve")
    wh = ((150, 152, 158), (205, 207, 212)); rd = ((118, 34, 38), (170, 62, 62))
    wire([(905, 560), (858, 638), (820, 720), (779, 797), (740, 870), (700, 957), (640, 1057), (590, 1157), (540, 1198), (498, 1270), (456, 1362), (412, 1430), (412, 1500)], 2.6, *wh)
    wire([(582, 560), (545, 638), (582, 690), (540, 797), (500, 916), (460, 957), (500, 1010), (460, 1057), (458, 1117), (418, 1157), (370, 1240), (336, 1320), (295, 1443), (250, 1590)], 2.4, *wh)
    wire([(945, 700), (896, 757), (896, 837), (858, 877), (818, 997), (818, 1077), (780, 1117), (740, 1157), (690, 1260), (658, 1320), (616, 1362)], 1.9, *rd)
    wire([(700, 1450), (658, 1403), (575, 1403), (495, 1403)], 1.8, *rd); wire([(480, 797), (381, 797)], 2.2, (86, 48, 34), (112, 66, 48)); wire([(421, 837), (381, 885), (340, 997)], 1.8, (80, 38, 34), (104, 54, 48))
    im.filter(ImageFilter.GaussianBlur(.9)).rotate(180).point(lambda v: int(v * (.28 if v < 110 else .62))).save(os.path.join(OUT, "T_UpsInside.png"))   # внутри темно: на видео сквозь отверстия провода едва видны
ups_inside()

# рамка на задней стенке вокруг разъёма: тонкая белая линия, надписи на фото не читаются — не рисую
def ups_rear():
    W, H = 840, 260; im = Image.new("RGBA", (W, H), (40, 42, 47, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((8, 8, W - 9, H - 9), radius=26, outline=(178, 180, 186, 255), width=9); im.save(os.path.join(OUT, "T_UpsRear.png"))
ups_rear()
perf("T_UpsSide.png", UL, 62, 5, (100, 101, 106), 3.0, 5.0, (UL - 72, 10, UL - 14, 54), cut=False, hole_rgb=(6, 6, 7), grain=5)  # часть боковины ниже бортов крышки

REGF = lambda s: ImageFont.truetype(REG, s)

# шильдик ИБП — по фото 22.12 (текст читается): белая наклейка со скруглёнными углами, серый текст, знаки EAC и CE
# внизу справа, слева внизу поверх края — серебристая наклейка со штрихкодом (номер скрыт)
def ups_label():
    # шильдик 64,5×33 мм; сверху справа (если смотреть спереди) поверх края и с наклоном 3° — серая наклейка 24×13 мм со штрихкодом
    W, H, B = 580, 300, 21; im = Image.new("RGBA", (W, H + B), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, W - 1, H - 1), radius=16, fill=(244, 244, 242, 255))
    g = (112, 112, 118, 255)
    for i, t in enumerate(["Model: 450VA_Ver.2", "Input: 220Vac 50/60Hz, 1\u0424", "Output: 220Vac 50/60Hz, 1\u0424", "Capacity: 450VA/270W"]):
        d.text((28, 16 + i * 40), t, font=REGF(28), fill=g)
    d.text((322, 222), "EAC", font=REGF(38), fill=g)
    d.text((408, 222), "CE", font=REGF(38), fill=g)
    d.rectangle((524, 226, 548, 256), outline=g, width=3); d.line((520, 266, 554, 266), fill=g, width=4)
    st = Image.new("RGBA", (222, 118), (188, 190, 195, 255)); q = ImageDraw.Draw(st)
    x = 18
    while x < 196: b = int(rng.integers(2, 6)); q.rectangle((x, 14, x + b - 1, 74), fill=(62, 62, 68, 255)); x += b + int(rng.integers(2, 5))
    q.text((26, 80), "E2512XXXX", font=F(25, True), fill=(66, 66, 72, 255))
    st = st.rotate(-3, expand=True, resample=Image.BICUBIC); im.alpha_composite(st, (0, H + B - st.size[1]))
    im.save(os.path.join(OUT, "T_UpsLabel.png"))
ups_label()

# оранжевая наклейка «При демонтаже отключить ИБП» — две строки, на ИБП наклеена поперёк (читается снизу вверх)
def ups_warn():
    W, H = 440, 200; im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, W - 1, H - 1), radius=22, fill=(232, 182, 98, 255))
    for i, t in enumerate(["При демонтаже", "отключить ИБП"]):
        b = d.textbbox((0, 0), t, font=F(44, True)); d.text(((W - (b[2] - b[0])) / 2, 48 + i * 58), t, font=F(44, True), fill=(56, 44, 30, 255))
    im.rotate(90, expand=True).save(os.path.join(OUT, "T_UpsWarn.png"))
ups_warn()

# значки над кнопкой и светодиодами: питание, сеть «~», батарея, неисправность
def ups_icons():
    # значки повёрнуты набок (так на корпусе): два кольца с точкой, «~», батарея клеммами влево, батарея с косой чертой
    W, H = 480, 85; im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im); c = (206, 207, 212, 255); cy = 42; X = lambda mm: (mm - 33.6) * 12
    x = X(38.6)
    for r, w in ((37, 5), (23, 5)): d.ellipse((x - r, cy - r, x + r, cy + r), outline=c, width=w)
    d.ellipse((x - 11, cy - 11, x + 11, cy + 11), fill=c)
    x = X(49.9); t = np.linspace(-1, 1, 40); d.line([(x + 11 * np.sin(v * np.pi) - 3 * v, cy + 27 * v) for v in t], fill=c, width=6, joint="curve")
    for k, mm in enumerate((58.0, 65.9)):
        x = X(mm); d.rectangle((x - 17, cy - 29, x + 27, cy + 29), outline=c, width=5)
        for dy in (-16, 16): d.ellipse((x - 31, cy + dy - 5, x - 21, cy + dy + 5), fill=c)
        if k: d.line((x - 15, cy + 27, x + 24, cy - 27), fill=c, width=6)
        else: d.line((x + 2, cy + 27, x + 24, cy - 5), fill=c, width=5)
    im.save(os.path.join(OUT, "T_UpsIcons.png"))
ups_icons()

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
# передние 20 мм: крышки там нет — открытая ниша с клеммником (каталог T-06175, v5 21.12 и видео 22.12); справа идёт стенка основания
_t = Image.open(os.path.join(OUT, "T_PsuTop.png")); _t.paste((0, 0, 0, 0), (0, 0, 20 * 8, _t.height)); _t.save(os.path.join(OUT, "T_PsuTop.png"))
_b = side.copy(); _b.paste((0, 0, 0, 0), (0, 0, 20 * 8, _b.height)); _b.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(OUT, "T_PsuSideB.png"))  # левая боковина — это крышка

def psu_term_label():
    # маркировка клемм по фото 21.12 (12:22) крупно: полоса 77×9,3 мм, девять квадратов 7,4 мм с шагом 8,4 мм
    q = 24; W, H = int(77 * q), int(9.3 * q); im = Image.new("RGB", (W, H), (222, 223, 224)); d = ImageDraw.Draw(im)
    cells = [("L", (106, 99, 62), (44, 40, 24)), ("N", (28, 136, 226), (14, 38, 92)), ("PE", None, None), ("+12V", (206, 207, 208), (70, 71, 76)),
             ("COM", (74, 76, 80), (238, 238, 238)), ("COM", (74, 76, 80), (238, 238, 238)), ("+24V", (128, 130, 140), (52, 54, 64)),
             ("COM", (74, 76, 80), (238, 238, 238)), ("+5V", (226, 72, 64), (96, 22, 22))]
    N = lambda sz: ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSansNarrow-Bold.ttf", sz)
    for i, (t, bg, fg) in enumerate(cells):
        x0 = (1.2 + i * 8.4) * q; y0 = .95 * q; a = 7.4 * q; box = (int(x0), int(y0), int(x0 + a), int(y0 + a))
        if t == "PE":   # жёлто-зелёная косая штриховка, жёлтый круг со знаком земли
            c = Image.new("RGB", (int(a), int(a)), (226, 214, 40)); e = ImageDraw.Draw(c)
            for u in range(-int(a), int(a), int(1.9 * q)): e.line((u, a, u + a, 0), fill=(52, 118, 48), width=int(.75 * q))
            m = a / 2; e.ellipse((m - 2.6 * q, m - 2.6 * q, m + 2.6 * q, m + 2.6 * q), fill=(230, 218, 44), outline=(96, 90, 20), width=int(.22 * q)); k = (84, 78, 16); w = int(.32 * q)
            e.line((m, m - 1.8 * q, m, m + .1 * q), fill=k, width=w)
            for z, h_ in enumerate((1.7, 1.1, .5)): e.line((m - h_ * q, m + (.1 + z * .65) * q, m + h_ * q, m + (.1 + z * .65) * q), fill=k, width=w)
            im.paste(c, box[:2]); continue
        d.rectangle(box, fill=bg, outline=tuple(int(v * .82) for v in bg), width=2)
        f = N(int((4.6 if len(t) == 1 else 4.3) * q))
        while d.textlength(t, font=f) > a * .94: f = N(f.size - 2)
        b = d.textbbox((0, 0), t, font=f); d.text((x0 + a / 2 - (b[0] + b[2]) / 2, y0 + a / 2 - (b[1] + b[3]) / 2), t, font=f, fill=fg)
    im.resize((W * 2 // 3, H * 2 // 3), Image.LANCZOS).save(os.path.join(OUT, "T_PsuTerm.png"))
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
    # фото 22.12 (вид сверху): жёлтая наклейка у заднего торца, верхнюю строку закрывает прижимная планка; три строки текста
    W, H = 760, 340; im = Image.new("RGB", (W, H), (255, 236, 8)); d = ImageDraw.Draw(im); k = (40, 34, 10)
    N = lambda sz: ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSansNarrow-Bold.ttf", sz)
    d.text((24, 10), "CAUTION !", font=N(58), fill=(200, 40, 20))
    for i, t in enumerate(["HIGH VOLTAGE PLS DO NOT REMOVE THE", "COVER! CHECK IT WHETHER THE VOLTAGES", "MATCHING BEFORE TURN ON THE POWER!"]):
        sz = 48
        while d.textlength(t, font=N(sz)) > W - 44: sz -= 1
        d.text((24, 104 + i * 74), t, font=N(sz), fill=k)
    im.save(os.path.join(OUT, "T_PsuWarn.png"))
psu_warn()

def psu_input():
    # маленькая жёлтая наклейка у клеммного торца справа (фото 22.12): строка текста и ряд из шести клеток
    W, H = 320, 180; im = Image.new("RGB", (W, H), (250, 238, 30)); d = ImageDraw.Draw(im); k = (70, 62, 20)
    d.rectangle((3, 3, W - 4, H - 4), outline=(150, 136, 30), width=4)
    d.rectangle((60, 28, 270, 52), fill=(120, 108, 30))
    for i in range(6):
        x0 = 22 + i * 47; d.rectangle((x0, 88, x0 + 38, 150), outline=k, width=4)
    im.save(os.path.join(OUT, "T_PsuInput.png"))
psu_input()
print("ok")


def mainboard():
    """Верх платы ADM MAIN 1.4, 200×100 мм (mainboard_1_4_installed, фото сверху 21.12): вправо — задний торец, вверх — левая кромка с разъёмами.
    Дорожки и мелочь условные; разъёмы, кнопки, процессор, RJ45 и DB9 — отдельной геометрией. Номер на шильдике скрыт."""
    k = 10; W, H = 200 * k, 100 * k; r = np.random.default_rng(14)
    im = Image.new("RGB", (W, H), (84, 38, 132)); d = ImageDraw.Draw(im)
    P = lambda u, v: ((200 - v) * k, u * k)                       # u от левой кромки, v от заднего торца, мм
    def rect(u, v, du, dv, f, **kw): x, y = P(u, v); d.rectangle((x - dv * k / 2, y - du * k / 2, x + dv * k / 2, y + du * k / 2), fill=f, **kw)
    for _ in range(170):                                             # дорожки
        x, y = r.integers(0, W), r.integers(0, H); L = int(r.integers(40, 260)); s = r.choice([-1, 1]); c = (98, 50, 148) if r.random() < .6 else (70, 30, 116)
        if r.random() < .5: d.line((x, y, x + L, y, x + L + 30, y + s * 30), fill=c, width=4)
        else: d.line((x, y, x, y + L, x + s * 30, y + L + 30), fill=c, width=4)
    silk = (226, 222, 236)
    for u, v, du, dv in [(30, 28, 6, 9), (47, 28, 6, 9), (46, 84, 5, 9), (36, 88, 9, 5), (25, 85, 5, 7), (25, 112, 5, 7), (37, 152, 6, 10), (25, 60, 5, 7), (62, 118, 5, 6), (80, 40, 6, 9), (86, 68, 8, 6), (78, 150, 6, 10), (60, 28, 5, 6)]:
        for s in np.arange(-dv / 2 + .8, dv / 2, 1.27): rect(u - du / 2 - .7, v + s, 1.4, .5, (196, 196, 200)); rect(u + du / 2 + .7, v + s, 1.4, .5, (196, 196, 200))
        rect(u, v, du, dv, (24, 24, 27))
    for _ in range(330):                                             # резисторы и конденсаторы
        u, v = r.uniform(20, 97), r.uniform(5, 176); du, dv = (1.0, 2.0) if r.random() < .5 else (2.0, 1.0)
        rect(u, v, du, dv, (206, 206, 210)); rect(u, v, du * .62, dv * .62, (32, 30, 32) if r.random() < .55 else (150, 118, 86))
    rect(54, 102, 21, 21, (92, 44, 142))
    for s in np.arange(-8, 8.1, 1.0):
        for q in (-9.4, 9.4): rect(54 + q, 102 + s, 1.8, .45, (200, 200, 204)); rect(54 + s, 102 + q, .45, 1.8, (200, 200, 204))
    x, y = P(37, 105); d.rounded_rectangle((x - 45, y - 18, x + 45, y + 18), 18, fill=(214, 214, 218), outline=(150, 150, 154), width=3)      # кварц
    rect(61, 46, 11, 32, (240, 240, 238)); f = F(26)                                                    # шильдик со штрихкодом
    x, y = P(61, 46)
    for i in range(46):
        if r.random() < .55: d.rectangle((x - 140 + i * 6, y - 34, x - 140 + i * 6 + 3, y + 10), fill=(22, 22, 24))
    d.text((x - 118, y + 16), "S/N: ADM XXXXXXX", font=f, fill=(22, 22, 24))
    x, y = P(21, 143); d.ellipse((x - 42, y - 42, x + 42, y + 42), fill=(222, 230, 240), outline=(120, 150, 190), width=6)
    rect(11, 135, 9, 9, (52, 120, 206)); rect(30, 134, 5, 5, (206, 176, 96))
    for t, u, v in [("XP21", 20, 30), ("XP20", 20, 53), ("XP4", 20, 74), ("XP5", 20, 92), ("XP1", 20, 107), ("SW2", 19, 127), ("SW3", 18, 150), ("XP12", 58, 140), ("XP6 ETHERNET", 26, 176), ("J2 RS232", 44, 172), ("J1 UPS", 76, 172), ("ADM MAIN 1.4", 72, 128)]:
        x, y = P(u, v); d.text((x, y - 14), t, font=F(24, True), fill=silk)
    for u, v in [(4, 4), (96, 4), (4, 196), (96, 196)]:
        x, y = P(u, v); d.ellipse((x - 32, y - 32, x + 32, y + 32), fill=(204, 180, 110)); d.ellipse((x - 17, y - 17, x + 17, y + 17), fill=(12, 12, 13))
    a = np.asarray(im).astype(np.float32); m = (a[..., 2] > a[..., 1] * 1.6) & (a[..., 2] > 60); a[m] *= np.array([.86, .80, .70])     # маска темнее: сверено с фото 1 и видео 6,5 с
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    im.save(os.path.join(OUT, "T_Mainboard.png"))
mainboard()
