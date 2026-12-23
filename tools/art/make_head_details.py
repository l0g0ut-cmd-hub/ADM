#!/usr/bin/env python3
"""Текстуры деталей головы по фото сверху без крышки (коллега заказчика, 22.12):
надпись на звеньях кабель-цепи «YChcn», маркировка концевика «18.5.2PZ», знак заземления (жёлтый круг),
лицевая сторона чёрного блока на задней стенке (мелкая перфорация, круглая головка в центре).
Запуск из корня репо: python3 tools/art/make_head_details.py"""
import os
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
    text_decal("T_ChainText.png", "YChcn", 320, 96, 64, (88, 88, 94))
    text_decal("T_ChainEnd.png", "18.5.2PZ", 420, 96, 56, (96, 96, 102))
    ground_sign()
    net_box_face()
    print("ok")


def val_seal():
    """Голографическая пломба на пьедестале валидатора. Эталон — видео 22.12 (13–14,5 с: «зелёное окошко» на лотке) и фото 1
    сверху (21.12, крупно): прозрачная серебристо-серая плёнка на чёрном лотке, светло-зелёные голографические пятна
    (кольцо логотипа и блик), мелкий белый текст вдоль длинной стороны; номер замаскирован. Прежняя ярко-жёлтая пломба
    (со старой версии с защёлкой) на эталоне не встречается."""
    import numpy as np
    W, H = 560, 200
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    base = np.zeros((H, W, 3), np.float32); base[:] = (60, 72, 75)
    base += (np.sin((xx + yy) / 9.0) * 4)[..., None]                       # тонкая диагональная штриховка плёнки
    def glow(cx, cy, r, amp):
        g = np.exp(-(((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)))
        return g[..., None] * np.array(amp, np.float32)
    base += glow(300, 95, 40, (40, 110, 45)) + glow(150, 120, 55, (30, 90, 35))
    ring = np.abs(np.hypot(xx - 300, yy - 95) - 30) < 7                     # кольцо логотипа голограммы
    base[ring] = (150, 225, 130)
    im = Image.fromarray(base.clip(0, 255).astype(np.uint8)).convert("RGBA")
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, W - 1, H - 1), radius=16, fill=255)
    im.putalpha(m)
    d = ImageDraw.Draw(im); wt = (215, 222, 220, 255)
    small = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 18)
    d.text((380, 40), "MONIRON", font=F(26), fill=wt)
    d.text((380, 120), "V05XXXX", font=F(24), fill=wt)
    d.text((24, 172), "ОПЕЧАТАНО", font=small, fill=(190, 200, 198, 255))
    d.rounded_rectangle((3, 3, W - 4, H - 4), radius=14, outline=(110, 124, 126, 255), width=3)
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
