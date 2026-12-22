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
