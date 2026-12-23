"""Рама мешка: наклейка «Установка мешка в АДМ» (bag_top_open.jpg) и рельефный логотип на боковине (bag_installed_spare_left.jpg)."""
import os
from PIL import Image, ImageDraw, ImageFont, ImageOps
OUT = "Assets/ADM/Textures"
B = lambda s: ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf", int(s))


def install():   # 124×33 мм
    q = 14; W, H = 124 * q, 33 * q; im = Image.new("RGB", (W, H), (236, 238, 236)); d = ImageDraw.Draw(im); k = (44, 46, 48)
    d.text((4 * q, 3.2 * q), "УСТАНОВКА МЕШКА В АДМ:", font=B(4.4 * q), fill=k)
    for i, t in enumerate(("УСТАНАВЛИВАТЬ МЕШОК ТОЛЬКО", "В ОТКРЫТОМ ВИДЕ", "ПЕРЕД УСТАНОВКОЙ РАСПРАВИТЬ", "ТКАНЬ МЕШКА")): d.text((4 * q, (10.2 + i * 4.6) * q), t, font=B(3.1 * q), fill=(70, 72, 76))
    P = lambda *p: [(x * q, y * q) for x, y in p]
    d.polygon(P((84, 8), (104, 4), (120, 14), (99, 19)), fill=(40, 42, 44)); d.polygon(P((88, 8.6), (97, 6.8), (107, 13), (97.6, 15.4)), fill=(70, 160, 104)); d.polygon(P((98.5, 6.5), (104, 5.4), (114, 11.6), (108.4, 12.8)), fill=(232, 232, 230))
    d.polygon(P((84, 8), (99, 19), (99, 24), (84, 12.6)), fill=(26, 27, 29)); d.polygon(P((99, 19), (120, 14), (120, 18.6), (99, 24)), fill=(58, 60, 62))
    d.line(P((72, 23), (75, 27), (82, 18)), fill=(70, 170, 84), width=int(1.8 * q), joint="curve"); d.text((86 * q, 26.4 * q), "МЕШОК ОТКРЫТ", font=B(3.0 * q), fill=k)
    im.resize((W * 5 // 7, H * 5 // 7), Image.LANCZOS).save(os.path.join(OUT, "T_BagInstall.png"))


def logo():      # знак и слово чёрным глянцем по прозрачному
    a = Image.open("docs/kb/reference/moniron_logo_vector.png").convert("RGBA"); print(a.size)
    al = a.getchannel("A")
    if al.getextrema()[0] == 255: al = a.convert("L").point(lambda v: 255 - v)
    al = ImageOps.autocontrast(al).point(lambda v: 255 if v > 127 else 0); al = al.crop(al.getbbox()); w = 1000; al = al.resize((w, round(al.height * w / al.width)), Image.LANCZOS)
    im = Image.new("RGBA", al.size, (9, 9, 10, 0)); im.putalpha(al); im.save(os.path.join(OUT, "T_BagLogo.png")); print(im.size)



def label():     # табличка 52×15 мм в углублении боковины: выпуклые буквы того же чёрного пластика (safe_open_bag, bag_installed_spare_left)
    q = 12; W, H = 52 * q, 15 * q; im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, W - 1, H - 1), 2.2 * q, fill=(12, 12, 15, 255))
    f = ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSans-BoldItalic.ttf", 10 * q); w = d.textlength("CashBag", font=f)
    d.text(((W - w) / 2, 1.4 * q), "CashBag", font=f, fill=(58, 58, 64, 255)); im.save(os.path.join(OUT, "T_BagLabel.png")); print(im.size)


install(); logo(); label()
