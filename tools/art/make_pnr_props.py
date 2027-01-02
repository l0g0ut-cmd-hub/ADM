#!/usr/bin/env python3
# Реквизит ПНР по фото заказчика 26.12: коробка CASH BAG, наклейка на коробке терминала, красная пломба MONIRON, наклейка под нижней крышкой iCT220.
# Все номера условные.
import os, math, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter
TX = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/ADM/Textures')
FN = lambda s, b='Bold': ImageFont.truetype(f'/usr/share/fonts/truetype/liberation/LiberationSans-{b}.ttf', int(s))
NR = lambda s, b='': ImageFont.truetype(f'/usr/share/fonts/truetype/liberation/LiberationSansNarrow-{b or "Regular"}.ttf', int(s))
random.seed(5)
C39 = {c: p for c, p in zip('0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ*', '000110100 100100001 001100001 101100000 000110001 100110000 001110000 000100101 100100100 001100100 100001001 001001001 101001000 000011001 100011000 001011000 000001101 100001100 001001100 000011100 100000011 001000011 101000010 000010011 100010010 001010010 000000111 100000110 001000110 000010110 110000001 011000001 111000000 010010001 110010000 011010000 010010100'.split())}
def bars(s):
    seq = [(int(b), i % 2 == 0) for c in '*' + s + '*' for i, b in list(enumerate(C39[c])) + [(9, '0')]][:-1]; n = sum(2.4 if a else 1 for a, _ in seq); p = 0; o = []
    for a, ink in seq:
        w = (2.4 if a else 1) / n
        if ink: o.append((p, p + w))
        p += w
    return o
def barh(d, x, y, w, h, s, f):                       # полосы вертикальные
    for a, b in bars(s): d.rectangle((x + a * w, y, x + b * w - 1, y + h), fill=f)
def barv(d, x, y, w, h, s, f):                       # полосы горизонтальные (код повёрнут)
    for a, b in bars(s): d.rectangle((x, y + a * h, x + w, y + b * h - 1), fill=f)
def logo(w, col):
    a = Image.open(f'{TX}/T_BagLogo.png').getchannel('A'); a = a.resize((int(w), round(a.height * w / a.width)), Image.LANCZOS); im = Image.new('RGBA', a.size, col + (0,)); im.putalpha(a); return im
def kraft(W, H, c, amp=5):                           # гофрокартон: ровный цвет, мелкие волокна и едва видная волна
    im = Image.new('RGB', (W, H), c); n = Image.effect_noise((W // 2, H // 2), amp * 5).resize((W, H)).filter(ImageFilter.GaussianBlur(1.2)); g = Image.effect_noise((W // 24, H // 24), amp * 6).resize((W, H), Image.BICUBIC)
    r = [ImageMath(ch, n, g, amp) for ch in im.split()]; return Image.merge('RGB', r)
def ImageMath(ch, n, g, amp):
    import numpy as np
    a = np.asarray(ch, np.float32) + (np.asarray(n, np.float32) - 128) * amp / 26 + (np.asarray(g, np.float32) - 128) * amp / 60; return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))

# ---- перед крышки коробки мешка 238×118 мм; размеры сняты с фото (выпрямлено: 2540×1180)
KRAFT = (190, 156, 116); INK = (104, 80, 58)
def cashbag():
    S = 2; W, H = 2540 * S, 1259 * S; k = lambda v: int(v * S); im = kraft(2540, 1259, KRAFT).resize((W, H)); d = ImageDraw.Draw(im); lw = k(6.5)
    # CASH BAG — широкий жирный гротеск
    t = Image.new('L', (2000, 400), 0); ImageDraw.Draw(t).text((20, 20), 'CASH BAG', font=FN(260), fill=255); t = t.crop(t.getbbox()).resize((k(680), k(100)), Image.LANCZOS); im.paste(INK, (k(195), k(97)), t)
    L = lambda *p, w=lw, c=INK: d.line([(k(x), k(y * 1.02)) for x, y in p], fill=c, width=w, joint='curve')
    L((815, 512), (1402, 218), (1765, 395), (1788, 408), (1786, 470), (1768, 492), (1480, 625), (1290, 715), (1200, 762)); L((1772, 416), (1195, 690)); L((815, 512), (880, 538), (880, 600), (815, 582), (815, 512)); L((815, 582), (812, 695), (872, 712)); L((880, 600), (875, 692))
    L((880, 538), (1355, 315), (1598, 432), (1290, 580)); L((1360, 325), (1590, 437)); L((1115, 432), (1350, 555)); L((1115, 432), (1080, 448), (1100, 470), (1290, 572)); L((1255, 374), (1484, 487)); L((1255, 374), (1310, 372), (1490, 455), (1484, 487)); L((1312, 380), (1486, 464), w=k(4))
    L((1385, 300), (1440, 272), (1690, 390), (1620, 420), (1385, 300), w=k(4)); L((885, 590), (1108, 478)); L((925, 610), (1148, 500)); L((1010, 598), (1140, 660)); L((1240, 500), (1272, 480), w=k(8)); L((985, 458), (1008, 468)); L((1278, 598), (1300, 612))
    for a, b in (((1060, 566), (1172, 507)), ((1090, 606), (1210, 540)), ((1132, 628), (1250, 556)), ((1165, 646), (1288, 578))): L(a, b, w=k(4.5))
    L((1050, 572), (1074, 568), (1086, 606), (1106, 586), (1120, 626), (1142, 606), (1158, 644), (1180, 628), (1296, 582), w=k(5))
    L((880, 650), (1130, 768), w=k(5)); L((878, 700), (1130, 818), w=k(5))
    for i in range(11): x = 892 + i * 21.5; y = 662 + i * 10.2; L((x, y + 28), (x + 10, y + 6), (x + 21, y + 38), w=k(4.5))
    L((812, 697), (1200, 880), (1195, 692)); L((1132, 665), (1195, 692), (1195, 765), (1130, 740), (1132, 665)); L((1130, 740), (1128, 848)); L((1112, 676), (1092, 690), (1120, 712), (1118, 760), w=k(5))
    L((1200, 765), (1288, 722), (1286, 780), (1264, 822), (1262, 850), (1200, 880), w=k(5)); L((1206, 800), (1276, 772), w=k(5)); L((1206, 832), (1262, 812), w=k(5)); L((1218, 782), (1240, 800), (1262, 762), w=k(4))
    for i in range(9): x = 1296 + i * 43; y = 678 - i * 21.4; L((x, y), (x + 27, y - 13.5), w=k(12))
    d.ellipse((k(1716), k(470), k(1760), k(512)), outline=INK, width=k(5)); d.ellipse((k(1729), k(482), k(1749), k(502)), fill=INK)
    for x, y in ((845, 507), (920, 470), (1272, 642), (1203, 680)): d.ellipse((k(x - 15), k(y * 1.02 - 8), k(x + 15), k(y * 1.02 + 8)), outline=INK, width=k(4))
    # штрихкод, EAC, угол
    barv(d, k(2076), k(138), k(294), k(360), '4607000000000', INK)
    t = Image.new('L', (k(360), k(34)), 0); ImageDraw.Draw(t).text((0, 0), '4 607000 000000', font=FN(k(33), 'Regular'), fill=255); im.paste(INK, (k(2036), k(130)), t.rotate(-90, expand=True))
    x, y = 2134, 566                                 # знак EAC
    for p in (((44, 4), (4, 4), (4, 98), (44, 98)), ((4, 51), (38, 51)), ((60, 98), (60, 4), (92, 4), (92, 98)), ((60, 56), (92, 56)), ((144, 4), (108, 4), (108, 98), (144, 98))): L(*[(x + a, (y + b) / 1.02) for a, b in p], w=k(10))
    L((2056, 716), (2348, 716), (2336, 965), w=k(8))
    # белая наклейка и адрес сайта
    d.rounded_rectangle((k(135), k(730), k(625), k(988)), k(16), fill=(236, 238, 240)); barh(d, k(205), k(800), k(360), k(118), '000123456', (70, 76, 84)); d.text((k(300), k(930)), '000123456', font=FN(k(30), 'Regular'), fill=(70, 76, 84))
    t = Image.new('L', (3000, 300), 0); ImageDraw.Draw(t).text((20, 20), 'www.moniron.com', font=FN(200), fill=255); t = t.crop(t.getbbox()).resize((k(488), k(38)), Image.LANCZOS); im.paste(INK, (k(178), k(1040)), t)
    # нижний край клапана: язычки в прорезях и вырез под палец — сквозь них виден внутренний борт
    lo = Image.new('RGB', (W, H), (168, 134, 96)); m = Image.new('L', (W, H), 0); q = ImageDraw.Draw(m); q.rectangle((k(610), k(1130 * 1.02), k(1835), H), fill=255); q.pieslice((k(1128), k(1062 * 1.02), k(1312), k(1206 * 1.02)), 180, 360, fill=255); im.paste(lo, (0, 0), m)
    L((0, 1172), (610, 1172), (610, 1130), (1128, 1130), w=k(5), c=(120, 92, 64)); L((1312, 1130), (1835, 1130), (1835, 1172), (2540, 1172), w=k(5), c=(120, 92, 64)); d.arc((k(1128), k(1062 * 1.02), k(1312), k(1206 * 1.02)), 180, 360, fill=(120, 92, 64), width=k(5))
    im.resize((2048, 1015), Image.LANCZOS).save(f'{TX}/T_CashBag.png')

def termlabel():                                     # полоска 180×20 мм на коробке терминала: контрагент и адрес (условные)
    q = 12; W, H = 180 * q, 20 * q; im = Image.new('RGB', (W, H), (226, 229, 233)); d = ImageDraw.Draw(im); k = (38, 40, 46); d.rectangle((2, 2, W - 3, H - 3), outline=(120, 124, 130), width=4); d.line((72 * q, 0, 72 * q, H), fill=(120, 124, 130), width=4)
    for i, t in enumerate(('ОБЩЕСТВО С ОГРАНИЧЕННОЙ', 'ОТВЕТСТВЕННОСТЬЮ «РОМАШКА»')): d.text((36 * q, (6 + i * 7) * q), t, font=FN(3.9 * q), fill=k, anchor='mm')
    d.text((75 * q, 6 * q), 'ул. Учебная, дом № 1, г. Москва', font=FN(4.6 * q, 'Regular'), fill=k, anchor='lm'); d.text((75 * q, 14 * q), 'Терминал ГПБ', font=FN(4.6 * q, 'Regular'), fill=k, anchor='lm'); im.save(f'{TX}/T_TermBoxLabel.png')

def seal(n, name):                                   # флажок пломбы 54×21 мм: знак MONIRON, белая наклейка со штрихкодом и номером, тиснение сбоку
    q = 24; W, H = 54 * q, 21 * q; im = Image.new('RGB', (W, H), (214, 24, 26)); d = ImageDraw.Draw(im)
    im.paste((246, 236, 232), (int(12 * q), int(1.7 * q)), logo(33 * q, (255, 255, 255)).getchannel('A'))
    d.rounded_rectangle((12 * q, 6.6 * q, 45.5 * q, 20 * q), 6, fill=(240, 239, 236)); barh(d, 16.4 * q, 7.8 * q, 24.6 * q, 5.6 * q, n, (120, 108, 112)); d.text((28.7 * q, 16.8 * q), n, font=FN(5.2 * q, 'Regular'), fill=(92, 78, 82), anchor='mm')
    d.rectangle((4.2 * q, 2 * q, 5.6 * q, 19 * q), fill=(196, 18, 20)); d.line((5.8 * q, 2 * q, 5.8 * q, 19 * q), fill=(236, 60, 58), width=5)
    t = Image.new('L', (12 * q, 3 * q), 0); ImageDraw.Draw(t).text((6 * q, 1.5 * q), 'siltech', font=FN(2.7 * q, 'Regular'), fill=255, anchor='mm'); im.paste((178, 14, 16), (int(48.4 * q), int(4.6 * q)), t.rotate(90, expand=True)); im.save(f'{TX}/{name}.png')

def ict():                                           # наклейка 43×35 мм под нижней крышкой (расположение — по фото, номера условные)
    q = 24; W, H = 43 * q, 35 * q; im = Image.new('RGB', (W, H), (228, 228, 228)); d = ImageDraw.Draw(im); k = (24, 24, 27); mm = lambda *p: [v * q for v in p]
    t = Image.new('L', (1200, 300), 0); ImageDraw.Draw(t).text((10, 10), 'ingenico', font=FN(200, 'Regular'), fill=255); t = t.crop(t.getbbox()).resize((int(11.2 * q), int(3.3 * q)), Image.LANCZOS); im.paste(k, mm(2, 1.6)[0:2] and (int(2 * q), int(1.7 * q)), t); d.line(mm(4.4, 1.8, 13.2, 1.8), fill=k, width=5)
    d.ellipse(mm(16.4, 1.5, 22, 5.1), fill=k); d.text(mm(19.2, 3.3), 'GEM', font=FN(2.3 * q, 'Regular'), fill=(228, 228, 228), anchor='mm')
    for i in range(4): d.arc(mm(24.4 + i * .7, 1.9 + .3 * (3 - i) / 3, 26.2 + i * 1.0, 4.9 - .3 * (3 - i) / 3), -60, 60, fill=k, width=6)
    d.ellipse(mm(23.4, 1.6, 29.0, 5.2), outline=k, width=5)
    d.rectangle(mm(31.6, 1.4, 35.8, 5.6), outline=k, width=6); d.text(mm(33.7, 3.5), 'EAC', font=NR(2.2 * q, 'Bold'), fill=k, anchor='mm'); d.ellipse(mm(36.8, 1.9, 42.2, 5.3), fill=k); d.text(mm(39.5, 3.6), 'РСТ', font=FN(2.3 * q), fill=(228, 228, 228), anchor='mm'); d.text(mm(39.4, 7.1), 'АЯ46', font=FN(1.5 * q, 'Regular'), fill=k, anchor='mm')
    f = NR(2.75 * q)
    for y, h, w, code, t in ((6.1, 2.9, 36.2, 'ICT22011T', 'ICT220 – 11T3324A'), (12.1, 2.9, 36.2, '12345CT12345678', 'Serial N°: 12345CT12345678'), (18.1, 2.9, 36.2, '123456789012345', 'IMEI: 123456789012345'), (24.1, 2.9, 30.0, '54E140123456', 'MAC Adr: 54E140123456')):
        barh(d, 1.0 * q, y * q, (w - 1.0) * q, h * q, code, k); d.text((1.2 * q, (y + h + 1.5) * q), t, font=f, fill=k, anchor='lm')
    d.text(mm(36, 10.5), '05', font=f, fill=k, anchor='rm'); d.text(mm(1.4, 31.8), '8V', font=f, fill=k, anchor='lm'); d.text(mm(7.2, 31.8), '3A', font=f, fill=k, anchor='lm'); d.line(mm(4.4, 31.3, 6.6, 31.3), fill=k, width=5)
    for i in range(3): d.line(mm(4.4 + i * .8, 32.3, 4.9 + i * .8, 32.3), fill=k, width=5)
    for x in (34.4, 37.2): d.arc(mm(x - 1.5, 25.2, x + 1.5, 28.2), 90, 270, fill=k, width=8)
    d.line(mm(35.8, 26.7, 37.0, 26.7), fill=k, width=8)
    d.polygon(mm(38.6, 11.0, 41.2, 11.0, 40.8, 14.2, 39.0, 14.2), outline=k); d.line(mm(38.2, 10.6, 41.8, 14.8), fill=k, width=5); d.line(mm(41.8, 10.6, 38.2, 14.8), fill=k, width=5); d.rectangle(mm(38.4, 15.4, 41.4, 16.2), fill=k)
    t = Image.new('L', (int(18.4 * q), int(3 * q)), 0); ImageDraw.Draw(t).text((0, 1.5 * q), 'Made in: MALAYSIA', font=NR(2.35 * q), fill=255, anchor='lm'); im.paste(k, (int(38.6 * q), int(16.0 * q)), t.rotate(90, expand=True))
    im.save(f'{TX}/T_IctLabel.png')

def sealgpb(n, name):                                # синяя пломба ГПБ (фото заказчика 26.12): белым «Банк ГПБ(АО) / ОПЕЧАТАНО / номер»
    q = 24; W, H = 54 * q, 21 * q; im = Image.new('RGB', (W, H), (17, 92, 178)); d = ImageDraw.Draw(im); w = (232, 238, 244); M = lambda s, b='Bold': ImageFont.truetype(f'/usr/share/fonts/truetype/liberation/LiberationSans-{b}.ttf', int(s))
    def fit(t, x, y, ww, hh, b='Bold'): a = Image.new('L', (3000, 500), 0); ImageDraw.Draw(a).text((20, 20), t, font=M(300, b), fill=255); a = a.crop(a.getbbox()).resize((int(ww * q), int(hh * q)), Image.LANCZOS); im.paste(w, (int(x * q), int(y * q)), a)
    fit('Банк ГПБ(АО)', 12.6, 3.0, 26.0, 3.4); fit('ОПЕЧАТАНО', 13.0, 7.7, 25.4, 3.1); fit(n, 14.0, 13.0, 23.6, 4.8, 'Regular')
    d.rectangle((3.2 * q, 2 * q, 5.0 * q, 19 * q), fill=(28, 108, 196)); d.line((5.2 * q, 2 * q, 5.2 * q, 19 * q), fill=(10, 66, 138), width=6); d.line((8.6 * q, 0, 8.6 * q, H), fill=(10, 70, 146), width=5)
    t = Image.new('L', (16 * q, 3 * q), 0); ImageDraw.Draw(t).text((8 * q, 1.5 * q), 'siltech.ru', font=M(2.6 * q, 'Regular'), fill=255, anchor='mm'); im.paste((9, 72, 152), (int(48.6 * q), int(2.6 * q)), t.rotate(90, expand=True)); im.save(f'{TX}/{name}.png')

def bagsn(n, name):                                  # табличка сверху рамы на новых мешках (фото заказчика 26.12): белая, справа штрихкод и крупный номер, 124×34 мм
    q = 14; W, H = 124 * q, 34 * q; im = Image.new('RGB', (W, H), (234, 236, 238)); d = ImageDraw.Draw(im); barh(d, 78 * q, 3.4 * q, 39 * q, 4.4 * q, n, (30, 31, 34))
    f = ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/opensans/OpenSans[wdth,wght].ttf', 300); f.set_variation_by_axes([700, 100]) if hasattr(f, 'set_variation_by_axes') else None
    a = Image.new('L', (2400, 500), 0); ImageDraw.Draw(a).text((20, 20), n, font=f, fill=255); a = a.crop(a.getbbox()).resize((84 * q, int(15.4 * q)), Image.LANCZOS); im.paste((44, 45, 48), (35 * q, int(12.4 * q)), a); im.save(f'{TX}/{name}.png')
bagsn('2600121', 'T_BagSn1'); bagsn('2600122', 'T_BagSn2'); cashbag(); termlabel(); seal('0100201', 'T_SealA'); seal('0100202', 'T_SealB'); ict()
for i, n in enumerate(('0540101', '0540102', '0540103', '0540104')): sealgpb(n, f'T_SealG{i + 1}')

def note():                                          # условная учебная купюра 150×65 мм
    W, H = 1200, 520; im = Image.new('RGB', (W, H), (236, 208, 188)); d = ImageDraw.Draw(im)
    for i in range(90): a = i / 90 * 6.28; d.ellipse((430 + 90 * math.cos(a * 3), 60 + 40 * math.sin(a * 2), 770 + 90 * math.cos(a * 3), 460 + 40 * math.sin(a * 2)), outline=(214, 128, 90))
    d.rectangle((24, 24, W - 24, H - 24), outline=(184, 74, 40), width=8); d.text((60, 40), '500', font=FN(130), fill=(156, 46, 24)); d.text((W - 60, H - 40), '500', font=FN(130), fill=(156, 46, 24), anchor='rs'); d.text((600, 262), 'УЧЕБНАЯ', font=FN(92), fill=(156, 46, 24), anchor='mm'); im.save(f'{TX}/T_TrainNote.png')
note()

def phoneui():                                       # экран камеры 70×151 мм: чёрный фон, окно снимка пустое (его закрывает живая картинка), сверху значки, снизу режимы и кнопка съёмки
    q = 12; W, H = 70 * q, 151 * q; im = Image.new('RGB', (W, H), (6, 6, 8)); d = ImageDraw.Draw(im); w = (240, 240, 242); D = lambda x, y, r, **k: d.ellipse(((x - r) * q, (y - r) * q, (x + r) * q, (y + r) * q), **k)
    d.text((6 * q, 4.4 * q), '12:30', font=FN(3.2 * q), fill=w, anchor='lm'); d.rounded_rectangle((57 * q, 3 * q, 63 * q, 5.8 * q), 8, outline=w, width=4); d.rectangle((57.8 * q, 3.7 * q, 61.4 * q, 5.1 * q), fill=w); D(35, 4.4, 2.0, fill=(0, 0, 0), outline=(26, 28, 34), width=5)
    d.polygon([(x * q, y * q) for x, y in ((9, 9), (6.6, 13), (8.6, 13), (7.6, 16), (10.6, 11.8), (8.6, 11.8))], fill=(255, 205, 60)); D(61, 12.4, 2.3, outline=w, width=5); D(61, 12.4, .8, fill=w)
    for x, t, c in ((14, 'ВИДЕО', (170, 170, 176)), (35, 'ФОТО', (255, 205, 60)), (57, 'ПОРТРЕТ', (170, 170, 176))): d.text((x * q, 118.5 * q), t, font=FN(3.0 * q), fill=c, anchor='mm')
    D(35, 133, 8.6, outline=w, width=14); D(35, 133, 7.2, fill=w); D(12, 133, 5, fill=(96, 104, 112)); d.rectangle((9 * q, 131 * q, 15 * q, 135 * q), fill=(150, 156, 160)); D(58, 133, 5, fill=(44, 44, 50)); d.arc((55.6 * q, 130.6 * q, 60.4 * q, 135.4 * q), 40, 330, fill=w, width=7); d.rounded_rectangle((24 * q, 147 * q, 46 * q, 148 * q), 6, fill=(200, 200, 204)); im.save(f'{TX}/T_PhoneUi.png')
phoneui()

def ports():                                         # выдавленные подписи портов iCT220 (фото заказчика 26.12), 64×34 мм; слева — телефонный порт
    q = 24; W, H = 64 * q, 34 * q; im = Image.new('RGBA', (W, H), (70, 74, 82, 0)); d = ImageDraw.Draw(im); c = (92, 97, 106, 255); X = lambda x: (32 - x) * q; Y = lambda s: (129 - s) * q
    f = lambda k: ImageFont.truetype('/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf', int(k * q))
    for t, x, s, k in (('8V', 13.6, 119.4, 2.6), ('USB SLAVE', -4.4, 117.2, 1.9), ('USB', -15.6, 118.6, 1.9), ('HOST', -15.6, 116.6, 1.9), ('COM', -25.4, 117.0, 1.9), ('ETHERNET', -25.4, 99.4, 1.9), ('COM 2', 4.6, 103.8, 1.9)): d.text((X(x), Y(s)), t, font=f(k), fill=c, anchor='mm')
    d.line((X(11.0), Y(119.9), X(9.0), Y(119.9)), fill=c, width=5); d.line((X(11.0), Y(119.0), X(9.0), Y(119.0)), fill=c, width=5)
    for x, m in ((16.8, '-'), (8.0, '+')): d.polygon([(X(x), Y(118.0)), (X(x - 1.6), Y(116.4)), (X(x), Y(114.8)), (X(x + 1.6), Y(116.4))], outline=c, width=5); d.text((X(x), Y(116.4)), m, font=f(1.8), fill=c, anchor='mm')
    d.ellipse((X(12.4) - 1.2 * q, Y(116.4) - 1.2 * q, X(12.4) + 1.2 * q, Y(116.4) + 1.2 * q), outline=c, width=5); d.line((X(15.2), Y(116.4), X(9.6), Y(116.4)), fill=c, width=4)
    d.arc((X(28.5), Y(121.5), X(20.5), Y(114.5)), 110, 200, fill=c, width=14)
    im.save(f'{TX}/T_IctPorts.png')
ports()
