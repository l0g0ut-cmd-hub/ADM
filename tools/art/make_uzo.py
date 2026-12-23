"""Верх УЗО (фото сверху 21.12): белый корпус, квадратные окна клемм, малые окошки у переднего края, швы модулей."""
from PIL import Image, ImageDraw
K = 16; W, H = 35 * K, 43 * K
im = Image.new("RGB", (W, H), (228, 228, 225)); d = ImageDraw.Draw(im); g = (176, 176, 174); b = (40, 40, 44)
d.rectangle((0, 0, W - 1, H - 1), outline=(196, 196, 194), width=6)
for cx in (13.6, 28.6):
    d.rectangle(((cx - 3) * K, 19 * K, (cx + 3) * K, 25.4 * K), fill=(206, 206, 204), outline=g, width=4); d.rectangle(((cx - 2) * K, 20.2 * K, (cx + 2) * K, 24.4 * K), fill=b)
    d.ellipse(((cx - 3.2) * K, 4.6 * K, (cx - 1.4) * K, 6.4 * K), fill=b)
    for sx in (-5.6, 5.6): d.rectangle(((cx + sx - 1) * K, 37 * K, (cx + sx + 1) * K, 39.4 * K), fill=b, outline=g, width=3)
for y in (29, 33): d.line((0, y * K, W, y * K), fill=g, width=4)
d.line((21.1 * K, 0, 21.1 * K, H), fill=(150, 150, 148), width=5)
im.resize((W // 2, H // 2), Image.LANCZOS).save("Assets/ADM/Textures/T_UzoTop.png")
