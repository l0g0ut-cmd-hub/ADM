"""Верх УЗО (фото сверху 21.12 и видео 2 с, приведено к плоскости корпуса): белый корпус 34,6×46 мм, окна клемм 8×9 мм со срезанными углами и
металлическим зажимом внутри, круглые гнёзда у заднего края, квадратные у переднего, один поперечный шов."""
from PIL import Image, ImageDraw, ImageFilter
K = 16; W, H = int(34.6 * K), 46 * K
im = Image.new("RGB", (W, H), (229, 229, 226)); d = ImageDraw.Draw(im); g = (182, 182, 180); b = (38, 38, 42)
d.rectangle((0, 0, W - 1, H - 1), outline=(200, 200, 198), width=6)
def octa(cx, cy, w, h, c, fill, outline=None):
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - h / 2, cy + h / 2
    p = [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]; d.polygon([(x * K, y * K) for x, y in p], fill=fill, outline=outline)
for cx in (9.2, 27.0):   # два модуля
    octa(cx, 24.2, 8.6, 9.6, 1.6, (196, 197, 196)); octa(cx, 24.4, 8.0, 9.0, 1.6, (52, 54, 62))
    d.rectangle(((cx - 3.4) * K, 21.6 * K, (cx - 1.2) * K, 27.6 * K), fill=(138, 142, 148)); d.rectangle(((cx - 3.4) * K, 21.6 * K, (cx - 2.7) * K, 27.6 * K), fill=(196, 199, 204)); d.rectangle(((cx + 1.8) * K, 22.0 * K, (cx + 3.2) * K, 27.0 * K), fill=(104, 108, 116))
    d.ellipse(((cx - 2.2) * K, 4.9 * K, (cx + .5) * K, 7.6 * K), fill=b)
    for sx in (-5.9, 6.6): d.rectangle(((cx + sx - 1.5) * K, 40.2 * K, (cx + sx + 1.5) * K, 43.2 * K), fill=(92, 92, 94)); d.rectangle(((cx + sx - .9) * K, 40.8 * K, (cx + sx + 1.1) * K, 43.0 * K), fill=b)
d.line((0, 32.1 * K, W, 32.1 * K), fill=g, width=4); d.line((18.2 * K, 0, 18.2 * K, H), fill=(156, 156, 154), width=5)
im.filter(ImageFilter.GaussianBlur(1)).resize((W // 2, H // 2), Image.LANCZOS).save("Assets/ADM/Textures/T_UzoTop.png")

# Лицо выступа 34×43 мм (фото v5_top_zones_full_out крупно): два модуля со швом, белая кромка сверху, синяя полоса, серая табличка до рычага. Марку на фото не разобрать, не пишем
K = 14; W, H = 34 * K, 43 * K
im = Image.new("RGB", (W, H), (229, 229, 226)); d = ImageDraw.Draw(im); R = lambda x0, y0, x1, y1, c: d.rectangle((x0 * K, y0 * K, x1 * K, y1 * K), fill=c)
R(1.6, 4.0, 16.4, 27.0, (176, 180, 190)); R(17.6, 4.0, 33.0, 27.0, (176, 180, 190))
R(1.6, 4.0, 16.4, 8.0, (40, 58, 120)); R(17.6, 4.0, 33.0, 5.6, (40, 58, 120))
R(8.0, 13.6, 10.4, 14.6, (240, 240, 238)); R(24.2, 12.6, 26.6, 13.6, (240, 240, 238))
R(17.0 - .15, 0, 17.0 + .15, 43, (150, 150, 150))
im.filter(ImageFilter.GaussianBlur(1)).resize((W // 2, H // 2), Image.LANCZOS).save("Assets/ADM/Textures/T_UzoFace.png")
