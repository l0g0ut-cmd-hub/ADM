"""Наклейки внутренней стороны двери сейфа v5 — по safe_door_bolts.jpg, v5_safe_open_door_bolts.jpg, v5_safe_bag_seal.jpg.
Рисуются заново; заводской номер и дата закрыты."""
import os
from PIL import Image, ImageDraw, ImageFont
OUT = "Assets/ADM/Textures"
D = "/usr/share/fonts/truetype/liberation/LiberationSans"
R = lambda s: ImageFont.truetype(D + "-Regular.ttf", int(s)); B = lambda s: ImageFont.truetype(D + "-Bold.ttf", int(s))


def info():   # 103×50 мм
    q = 16; W, H = 103 * q, 50 * q; im = Image.new("RGB", (W, H), (178, 190, 206)); d = ImageDraw.Draw(im); k = (28, 32, 42)
    X = 44 * q; f = R(3.5 * q)
    d.text((21 * q, 2.2 * q), "СЕЙФ", font=f, fill=k, anchor="ma"); d.text((69 * q, 2.2 * q), "VALBERG", font=f, fill=k, anchor="ma")
    d.line((4 * q, 6.9 * q, 99 * q, 6.9 * q), fill=k, width=3); d.line((X, 6.9 * q, X, 42.4 * q), fill=k, width=3); d.line((4 * q, 42.4 * q, 99 * q, 42.4 * q), fill=k, width=3)
    rows = [("Модель", "АДМ Moniron 6"), ("Заводской номер", "XXXXXXXXXX"), ("Дата", "XX.XX.XXXX"), ("Устойчивость к взлому", "1 класс"),
            ("", "ГОСТ Р 50862"), ("Сертификат", "РОСС RU.АД73.Н00188"), ("", "АНО \"РСБ-С\""), ("ОС", "RA.RU.12АД73")]
    for i, (a, b) in enumerate(rows):
        y = (7.7 + i * 4.3) * q; d.text((5 * q, y), a, font=f, fill=k); d.text((X + 1.2 * q, y), b, font=f, fill=k)
    d.text((W / 2, 43.4 * q), "Сделано в России Промет", font=f, fill=k, anchor="ma")
    im.resize((W * 5 // 8, H * 5 // 8), Image.LANCZOS).save(os.path.join(OUT, "T_InfoLabel.png"))


def edge():   # 67×17,5 мм, на торце кожуха
    q = 20; W, H = 67 * q, int(17.5 * q); im = Image.new("RGB", (W, H), (240, 186, 82)); d = ImageDraw.Draw(im); k = (96, 60, 16)
    t = [(4 * q, 13.4 * q), (8.4 * q, 4.6 * q), (12.8 * q, 13.4 * q)]; d.line(t + t[:2], fill=k, width=int(.5 * q), joint="curve"); d.line((8.4 * q, 7.2 * q, 8.4 * q, 12.2 * q), fill=k, width=int(.6 * q))
    f = R(3.75 * q); d.text((39.5 * q, 2.4 * q), "После установки АДМ", font=f, fill=k, anchor="ma"); d.text((39.5 * q, 6.9 * q), "выкрутить стопорный винт", font=f, fill=k, anchor="ma")
    c = 36 * q; d.rectangle((c - .35 * q, 12.4 * q, c + .35 * q, 14.6 * q), fill=(30, 22, 14)); d.polygon([(c - 1.3 * q, 14.4 * q), (c + 1.3 * q, 14.4 * q), (c, 16.4 * q)], fill=(30, 22, 14))
    im.resize((W // 2, H // 2), Image.LANCZOS).save(os.path.join(OUT, "T_StopEdge.png"))


def store():  # 75×13 мм, внизу кожуха; стрелка — на винт
    q = 20; W, H = 75 * q, 13 * q; im = Image.new("RGB", (W, H), (240, 186, 82)); d = ImageDraw.Draw(im); k = (96, 60, 16)
    f = R(4.2 * q); d.text((40 * q, 1.7 * q), "Место хранения", font=f, fill=k, anchor="ma"); d.text((40 * q, 6.5 * q), "стопорного винта", font=f, fill=k, anchor="ma")
    a, b = (13 * q, 4.6 * q), (7.4 * q, 8.6 * q); d.line((a, b), fill=(30, 22, 14), width=int(.8 * q)); d.polygon([(5.6 * q, 9.9 * q), (9.2 * q, 9.2 * q), (7.2 * q, 6.4 * q)], fill=(30, 22, 14))
    im.resize((W // 2, H // 2), Image.LANCZOS).save(os.path.join(OUT, "T_StopStore.png"))


def hatch():  # 38×69 мм, лючок батарейки; строки на фото не читаются — условные
    q = 14; W, H = 38 * q, 69 * q; im = Image.new("RGB", (W, H), (212, 208, 218)); d = ImageDraw.Draw(im); g = (120, 116, 128)
    for i, (a, b) in enumerate(((5, 33), (5, 30), (5, 32), (5, 26))): d.rounded_rectangle((a * q, (6 + i * 3.2) * q, b * q, (7.1 + i * 3.2) * q), 5, fill=g)
    d.rounded_rectangle((13.5 * q, 24 * q, 24.5 * q, 39 * q), 12, fill=(70, 72, 82)); d.rectangle((15.5 * q, 22.4 * q, 18 * q, 24 * q), fill=(150, 150, 156)); d.rectangle((20 * q, 22.4 * q, 22.5 * q, 24 * q), fill=(150, 150, 156))
    d.rectangle((15 * q, 29 * q, 23 * q, 34 * q), fill=(226, 226, 230))
    d.rounded_rectangle((8 * q, 44 * q, 30 * q, 63 * q), 8, fill=(238, 176, 48))
    for i in range(3): d.rectangle((10.5 * q, (47 + i * 3.2) * q, 27.5 * q, (48.6 + i * 3.2) * q), fill=(120, 80, 20))
    d.polygon([(19 * q, 56.4 * q), (15.8 * q, 61.4 * q), (22.2 * q, 61.4 * q)], outline=(90, 58, 14), width=5)
    im.resize((W * 2 // 3, H * 2 // 3), Image.LANCZOS).save(os.path.join(OUT, "T_HatchLabel.png"))


if __name__ == "__main__":
    info(); edge(); store(); hatch(); print("ok")
