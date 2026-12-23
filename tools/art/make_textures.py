#!/usr/bin/env python3
"""Текстуры АДМ v5: наклейки (вырезаны из фото заказчика docs/kb/reference), клавиатуры, логотип,
нормаль порошковой краски, плитка пола. Запуск: python3 tools/art/make_textures.py (из корня репо)."""
import numpy as np, os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = "Assets/ADM/Textures"
REF = "docs/kb/reference"
os.makedirs(OUT, exist_ok=True)
BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
def F(sz, b=True): return ImageFont.truetype(BOLD if b else REG, sz)
def rr(d, box, r, **kw): d.rounded_rectangle(box, r, **kw)
def ctext(d, xy, s, font, fill):
    x, y = xy; b = d.textbbox((0, 0), s, font=font); d.text((x - (b[2]-b[0])/2 - b[0], y - (b[3]-b[1])/2 - b[1]), s, font=font, fill=fill)

def crop_rel(name, box, out, size=None):
    im = Image.open(os.path.join(REF, name)).convert("RGB"); W, H = im.size
    c = im.crop((int(box[0]*W), int(box[1]*H), int(box[2]*W), int(box[3]*H)))
    if size: c = c.resize(size, Image.LANCZOS)
    c.save(os.path.join(OUT, out))

# --- наклейки с фото (v5 с принтером, фронтальный снимок 1440×1920)
def cashier_sticker():
    """«Инструкция кассира» с фронтального фото v5 (перспектива выправлена); угол под принтером закрашен фоном наклейки."""
    import cv2
    im = cv2.imread(os.path.join(REF, "v5_left_panel_sticker_front.jpg")); H0, W0 = im.shape[:2]
    q = [(357.5, 770), (685, 764), (685, 882.5), (357.5, 887)]
    src = np.float32([[x * W0 / 1440, y * H0 / 1920] for x, y in q]); w, h = 1024, 324
    M = cv2.getPerspectiveTransform(src, np.float32([[0, 0], [w, 0], [w, h], [0, h]]))
    out = cv2.warpPerspective(im, M, (w, h), flags=cv2.INTER_CUBIC)
    bg = np.median(out[10:40, 400:900].reshape(-1, 3), axis=0)
    out[int(h * 0.67):, :int(w * 0.36)] = bg            # область, закрытая принтером на фото
    cv2.imwrite(os.path.join(OUT, "T_CashierSticker.png"), out)
cashier_sticker()
def warp(name, quad, out, size):
    import cv2
    im = cv2.imread(os.path.join(REF, name)); H, W = im.shape[:2]
    src = np.float32([[x*W, y*H] for x, y in quad]); w, h = size
    M = cv2.getPerspectiveTransform(src, np.float32([[0, 0], [w, 0], [w, h], [0, h]]))
    cv2.imwrite(os.path.join(OUT, out), cv2.warpPerspective(im, M, (w, h), flags=cv2.INTER_CUBIC))
warp("v5_front_printer_receipt.jpg", [(357/1440, 983/1920), (503/1440, 983/1920), (520/1440, 1160/1920), (394/1440, 1160/1920)], "T_QrVer5.png", (360, 440))

# --- логотип MONIRON (тиснение на сером пластике): прозрачный фон
def logo():
    # Логотип MONIRON (знак заказчика) — векторный, из шапки «Краткой инструкции для кассира» (растр 1200 dpi:
    # docs/kb/reference/moniron_logo_vector.png). На панели он вдавлен в пластик (фото v5_logo_photo.png):
    # буквы темнее пластика, у верхней кромки внутри тень, под нижней кромкой — светлый блик. Вне логотипа прозрачно.
    import cv2
    a = cv2.imread(os.path.join(REF, "moniron_logo_vector.png"), cv2.IMREAD_GRAYSCALE).astype(np.float32)
    k = 2048 / a.shape[1]
    a = cv2.resize(a, (2048, int(round(a.shape[0] * k))), interpolation=cv2.INTER_CUBIC)
    pad = 12; a = cv2.copyMakeBorder(a, pad, pad, pad, pad, cv2.BORDER_CONSTANT, value=0xdd)
    m = np.clip((0xdd - a) / (0xdd - 0x77), 0, 1)                       # 1 — буква (с антиалиасингом)
    sh = 5
    down = np.roll(m, sh, axis=0)
    shadow = m * (1 - down)                                              # внутри буквы у верхней кромки
    glow = np.clip(down - m, 0, 1)                                       # под нижней кромкой снаружи
    panel = np.array([153, 161, 173], np.float32)                        # RGB ≈ пластик панели
    col = np.zeros(m.shape + (3,), np.float32)
    inner = panel * 0.72
    col[:] = panel
    col = col * (1 - m[..., None]) + inner * m[..., None]
    col = col * (1 - 0.45 * shadow[..., None])
    col = col + (np.array([235, 238, 242], np.float32) - col) * (0.85 * glow[..., None])
    alpha = np.clip(np.maximum(m, glow) * 255, 0, 255)
    rgba = np.dstack([np.clip(col, 0, 255), alpha]).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(OUT, "T_Logo.png"))
    print("logo", rgba.shape[1], rgba.shape[0], round(rgba.shape[1] / rgba.shape[0], 2))
logo()

# --- лицевая панель дисплейной башни: рамка экрана, 4 белые кнопки, клавиатура 4×3
def screen_panel():
    """Наклонная грань дисплейной части: окно экрана в корпусе (серый пластик чуть темнее панели) и 4 кнопки
    у нижнего края грани, над клавиатурой. Сам экран — отдельный объект поверх."""
    W, H = 640, 472; im = Image.new("RGB", (W, H), (152, 157, 166)); d = ImageDraw.Draw(im)
    rr(d, (52, 30, W-52, 280), 10, fill=(124, 129, 138))
    rr(d, (64, 41, W-64, 269), 4, fill=(110, 116, 126))
    # кнопки — отдельные 3D-клавиши (PanelButton); здесь только углубления под ними
    bw = (W - 140 - 3*22) / 4
    for i in range(4):
        x0 = 70 + i*(bw+22); y0 = 344
        rr(d, (x0-3, y0-3, x0+bw+3, y0+70+3), 14, fill=(118, 122, 130))
    im.save(os.path.join(OUT, "T_ScreenPanel.png"))
screen_panel()

def keypad_v5():
    """Клавиатура 4×3 на тёмной вставке нижнего пояса правой панели."""
    W, H = 640, 344; im = Image.new("RGB", (W, H), (118, 123, 133)); d = ImageDraw.Draw(im)
    keys = [("1", "QZ."), ("2", "ABC"), ("3", "DEF"), ("^", "F1"),
            ("4", "GHI"), ("5", "JKL"), ("6", "MNO"), ("v", "F2"),
            ("7", "PRS"), ("8", "TUV"), ("9", "WXY"), ("0", "F3")]
    kw, kh, gx, gy = (W-40-3*22)/4, 90, 22, 18
    for i, (k, s) in enumerate(keys):
        r, c = divmod(i, 4); x0 = 20 + c*(kw+gx); y0 = 26 + r*(kh+gy)
        rr(d, (x0+3, y0+6, x0+kw+3, y0+kh+6), 12, fill=(80, 84, 92))
        rr(d, (x0, y0, x0+kw, y0+kh), 12, fill=(216, 218, 222), outline=(185, 188, 194), width=2)
        if k in "^v":
            cx, cy = x0+kw/2-6, y0+kh/2+6; s2 = 1 if k == "^" else -1
            d.line([(cx-18, cy+9*s2), (cx, cy-9*s2), (cx+18, cy+9*s2)], fill=(60, 64, 72), width=6)
        else:
            d.text((x0+14, y0+22), k, font=F(58, False), fill=(55, 58, 66))
        d.text((x0+kw-52, y0+6), s, font=F(22, False), fill=(55, 58, 66))
    im.save(os.path.join(OUT, "T_KeypadV5.png"))
keypad_v5()

# --- стрелка «вставьте купюру» на лотке
def arrow():
    # рельефный знак на дне кармана: 26,5×18,6 мм, контур шириной ≈0,8 мм — чуть светлее пластика (фото v5 спереди)
    W, H = 530, 372; im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    hi, lo = (206, 210, 218, 255), (118, 123, 132, 255)
    for o, col in ((5, lo), (0, hi)):
        d.line([(265, 12 + o), (12, 208 + o), (518, 208 + o), (265, 12 + o)], fill=col, width=13, joint="curve")
        d.rectangle((10, 282 + o, 519, 360 + o), outline=col, width=12)
    im.save(os.path.join(OUT, "T_Arrow.png"))
arrow()

# --- круглая клавиатура электронного замка сейфа (вид по фото: 1–9, On, 0, Enter)
def lock_keypad():
    S = 640; im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.ellipse((0, 0, S-1, S-1), fill=(18, 18, 20, 255))
    d.ellipse((30, 30, S-31, S-31), fill=(28, 28, 31, 255))
    rr(d, (170, 70, 470, 118), 20, fill=(8, 8, 9, 255))                        # окно с индикатором
    d.ellipse((300, 86, 316, 102), fill=(60, 40, 40, 255))
    keys = [("1", "ABC"), ("2", "DEF"), ("3", "GHI"), ("4", "JK"), ("5", "LM"), ("6", "NO"),
            ("7", "PQ"), ("8", "RST"), ("9", "UVW"), ("On", ""), ("0", "XYZ"), ("Enter", "")]
    kw, kh = 128, 78
    for i, (k, s) in enumerate(keys):
        r, c = divmod(i, 3); x0 = 106 + c*(kw+12); y0 = 150 + r*(kh+16)
        rr(d, (x0, y0+4, x0+kw, y0+kh+4), 14, fill=(120, 120, 125, 255))
        rr(d, (x0, y0, x0+kw, y0+kh), 14, fill=(232, 232, 236, 255))
        ctext(d, (x0+kw/2, y0+(30 if s else kh/2)), k, F(40 if len(k) < 3 else 30, False), (30, 30, 34, 255))
        if s: ctext(d, (x0+kw/2, y0+62), s, F(17, False), (60, 60, 66, 255))
    im.save(os.path.join(OUT, "T_LockKeypad.png"))
lock_keypad()

# --- клавиатура замка сейфа как на фото (docs/kb/reference/safe_keypad_closeup.jpg) и рис. руководства инкассатора:
#     чёрное лицо, вверху — овальная крышка разъёма резервного питания между индикаторами G и R, внизу — арка под пальцы;
#     клавиши — отдельные объёмные колпачки, на каждом своя надпись (T_LockKey_*)
def lock_face():
    # по рис. 1.1 руководства PROMET PS 310/E31: вверху — дуговая крышка разъёма резервного питания (5),
    # внизу — шильдик в арке; индикаторы G/R — объёмные, по бокам второго ряда клавиш
    S = 512; im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.ellipse((0, 0, S-1, S-1), fill=(16, 16, 18, 255))
    d.ellipse((6, 6, S-7, S-7), outline=(46, 46, 50, 255), width=3)
    cx = S / 2
    def arc_seg(y_top, y_bot, half_w, top_is_arc, fill, outline):
        # сегмент: одна сторона — дуга окружности лица, другая — пологая дуга
        pts = []
        import math
        R = S / 2 - 8
        for i in range(41):
            x = cx - half_w + 2 * half_w * i / 40
            yc = math.sqrt(max(R * R - (x - cx) ** 2, 0))
            pts.append((x, cx - yc + 10 if top_is_arc else cx + yc - 10))
        for i in range(41):
            x = cx + half_w - 2 * half_w * i / 40
            t = (x - cx) / half_w
            pts.append((x, (y_bot if top_is_arc else y_top) - (14 * (1 - t * t) if top_is_arc else -14 * (1 - t * t))))
        d.polygon(pts, fill=fill, outline=outline)
    arc_seg(0, 66, 128, True, (8, 8, 9, 255), (70, 70, 76, 255))          # крышка резервного питания
    arc_seg(454, 0, 128, False, (10, 10, 11, 255), (150, 150, 156, 255))   # шильдик внизу
    d.rounded_rectangle((cx - 34, 470, cx + 34, 492), 10, outline=(95, 95, 100, 255), width=3)
    im.save(os.path.join(OUT, "T_LockFace.png"))
lock_face()

def lock_keys():
    keys = [("1", "ABC"), ("2", "DEF"), ("3", "GHI"), ("4", "JK"), ("5", "LM"), ("6", "NO"),
            ("7", "PQ"), ("8", "RST"), ("9", "UVW"), ("On", ""), ("0", "XYZ"), ("Enter", "")]
    for k, sub in keys:
        W, H = 192, 128; im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
        if sub:
            ctext(d, (W/2, 50), k, F(64, True), (22, 22, 26, 255))
            ctext(d, (W/2, 102), sub, F(24, False), (40, 40, 46, 255))
        else:
            ctext(d, (W/2, H/2), k, F(56 if k == "On" else 44, True), (22, 22, 26, 255))
        im.save(os.path.join(OUT, f"T_LockKey_{k}.png"))
lock_keys()

# --- предупреждающая жёлтая наклейка (кромка двери)
def warning():
    W, H = 512, 160; im = Image.new("RGB", (W, H), (236, 186, 40)); d = ImageDraw.Draw(im)
    d.rectangle((4, 4, W-5, H-5), outline=(40, 30, 10), width=4)
    d.polygon([(30, 125), (80, 30), (130, 125)], outline=(20, 20, 20), width=8)
    ctext(d, (80, 98), "!", F(52), (20, 20, 20))
    for i in range(5): d.line([(160, 34+i*22), (W-30 - (i % 2)*60, 34+i*22)], fill=(40, 30, 10), width=7)
    im.save(os.path.join(OUT, "T_Warning.png"))
warning()

# --- паспортная табличка на внутренней стороне двери
def plate_label():
    W, H = 480, 640; im = Image.new("RGB", (W, H), (205, 222, 240)); d = ImageDraw.Draw(im)
    d.rectangle((6, 6, W-7, H-7), outline=(60, 70, 90), width=4)
    for i in range(11):
        y = 40 + i*52; d.line([(20, y+40), (W-20, y+40)], fill=(90, 100, 120), width=2)
        d.line([(30, y+18), (30 + 120 + (i*37) % 90, y+18)], fill=(40, 50, 70), width=8)
        d.line([(250, y+18), (300 + (i*53) % 140, y+18)], fill=(40, 50, 70), width=6)
    im.save(os.path.join(OUT, "T_InfoLabel.png"))
plate_label()

# --- верх терминала Ingenico: экран и клавиатура
def terminal_top():
    W, H = 512, 1024; im = Image.new("RGB", (W, H), (44, 46, 50)); d = ImageDraw.Draw(im)
    rr(d, (40, 60, W-40, 330), 18, fill=(22, 24, 26))
    rr(d, (70, 90, W-70, 300), 8, fill=(150, 170, 150))
    for i, t in enumerate(["ОПЛАТА", "ВСТАВЬТЕ КАРТУ"]): d.text((95, 120 + i*50), t, font=F(30, False), fill=(40, 50, 40))
    keys = list("123456789") + ["*", "0", "#"]
    kw, kh = 110, 78
    for i, k in enumerate(keys):
        r, c = divmod(i, 3); x0 = 66 + c*(kw+25); y0 = 400 + r*(kh+22)
        rr(d, (x0, y0+4, x0+kw, y0+kh+4), 16, fill=(20, 20, 22)); rr(d, (x0, y0, x0+kw, y0+kh), 16, fill=(78, 80, 86))
        ctext(d, (x0+kw/2, y0+kh/2), k, F(40, False), (235, 235, 235))
    for c, col in enumerate([(200, 40, 40), (230, 200, 40), (40, 170, 70)]):
        x0 = 66 + c*(kw+25); y0 = 400 + 4*(kh+22)
        rr(d, (x0, y0+4, x0+kw, y0+kh+4), 16, fill=(20, 20, 22)); rr(d, (x0, y0, x0+kw, y0+kh), 16, fill=col)
    im.save(os.path.join(OUT, "T_TerminalTop.png"))
terminal_top()

# --- нормаль «молотковой» порошковой краски, бесшовная
def powder_normal(seed=3, S=512, strength=2.2, name="T_PowderCoat_N.png"):
    rng = np.random.default_rng(seed)
    n = rng.standard_normal((S, S))
    fy = np.fft.fftfreq(S)[:, None]; fx = np.fft.fftfreq(S)[None, :]
    f = np.sqrt(fx**2 + fy**2)
    band = np.exp(-((f - 0.045) / 0.03) ** 2) + 0.35 * np.exp(-((f - 0.18) / 0.08) ** 2)
    h = np.real(np.fft.ifft2(np.fft.fft2(n) * band)); h = (h - h.mean()) / h.std()
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength / 4
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength / 4
    nz = 1 / np.sqrt(gx**2 + gy**2 + 1)
    rgb = np.stack([(-gx*nz)*0.5+0.5, (gy*nz)*0.5+0.5, nz*0.5+0.5], -1)
    Image.fromarray((rgb*255).clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, name))
powder_normal()

# --- керамическая плитка пола 2×2 (30 см), со швами
def floor():
    S = 1024; rng = np.random.default_rng(7)
    base = np.zeros((S, S, 3), np.float32)
    for ty in range(2):
        for tx in range(2):
            col = np.array([214, 205, 186]) * (0.96 + 0.06 * rng.random())
            base[ty*512:(ty+1)*512, tx*512:(tx+1)*512] = col
    noise = rng.standard_normal((S, S)).astype(np.float32)
    noise = np.array(Image.fromarray(((noise*20)+128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)), np.float32) - 128
    base += noise[..., None] * 0.6
    g = 6
    for k in (0, 512):
        base[:, max(0, k-g):k+g] = base[max(0, k-g):k+g, :].mean() * 0 + np.array([150, 145, 136])
        base[max(0, k-g):k+g, :] = np.array([150, 145, 136])
        if k == 0: base[:, S-g:] = np.array([150, 145, 136]); base[S-g:, :] = np.array([150, 145, 136])
    Image.fromarray(base.clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_FloorTile.png"))
floor()
print("ok", sorted(os.listdir(OUT)))

# --- древесина (стол, дверь): светлый дуб, бесшовно по длине волокон
def wood():
    S = 512; rng = np.random.default_rng(11)
    y = np.arange(S)[:, None]; x = np.arange(S)[None, :]
    n = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((S, S))) * np.exp(-(np.fft.fftfreq(S)[None, :]**2) / 0.00002 - (np.fft.fftfreq(S)[:, None]**2) / 0.002)))
    n = (n - n.min()) / (n.max() - n.min())
    rings = 0.5 + 0.5 * np.sin((y + n * 120) * 2 * np.pi / 37)
    base = np.array([186, 150, 108], np.float32); dark = np.array([150, 112, 74], np.float32)
    img = base * (1 - rings[..., None] * 0.35) + dark * (rings[..., None] * 0.35)
    img += (rng.standard_normal((S, S, 1)) * 3)
    Image.fromarray(img.clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_Wood.png"))
wood()

# --- вид из окна: небо и силуэты домов
def window_view():
    W, H = 1024, 728; rng = np.random.default_rng(5)
    t = np.linspace(0, 1, H)[:, None, None]
    sky = (np.array([150, 190, 235]) * (1 - t) + np.array([225, 235, 245]) * t) * np.ones((1, W, 1))
    im = Image.fromarray(sky.astype(np.uint8)); d = ImageDraw.Draw(im)
    x = 0
    while x < W:
        bw = int(rng.integers(60, 160)); bh = int(rng.integers(140, 380)); g = int(rng.integers(150, 185))
        d.rectangle((x, H - bh, x + bw, H), fill=(g, g + 4, g + 10))
        for wy in range(H - bh + 16, H - 10, 26):
            for wx in range(x + 10, x + bw - 14, 22):
                d.rectangle((wx, wy, wx + 10, wy + 12), fill=(g - 25, g - 20, g - 12))
        x += bw + int(rng.integers(4, 30))
    im.save(os.path.join(OUT, "T_WindowView.png"))
window_view()

# --- сервисная карта инженера (ISO ID-1 85.6×54 мм): лицевая с чипом EMV, оборотная с магнитной полосой
def engineer_card():
    W, H = 856, 540
    im = Image.new("RGB", (W, H), (250, 250, 250)); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, W, 120), fill=(236, 238, 242))
    lg = Image.open(os.path.join(OUT, "T_Logo.png")).convert("RGBA").resize((360, 45), Image.LANCZOS)
    im.paste(lg, (40, 38), lg)
    # чип EMV
    cx, cy = 70, 215
    rr(d, (cx, cy, cx + 120, cy + 92), 16, fill=(214, 178, 92), outline=(160, 125, 50), width=3)
    for yy in (cy + 30, cy + 62): d.line([(cx, yy), (cx + 120, yy)], fill=(160, 125, 50), width=3)
    d.line([(cx + 60, cy), (cx + 60, cy + 30)], fill=(160, 125, 50), width=3)
    d.line([(cx + 60, cy + 62), (cx + 60, cy + 92)], fill=(160, 125, 50), width=3)
    rr(d, (cx + 40, cy + 30, cx + 80, cy + 62), 6, outline=(160, 125, 50), width=3)
    d.text((40, 360), "СЕРВИСНАЯ КАРТА", font=F(52), fill=(30, 34, 44))
    d.text((40, 420), "ИНЖЕНЕРА", font=F(52), fill=(30, 34, 44))
    d.text((W - 190, 450), "0317", font=F(48, False), fill=(60, 64, 76))
    d.rounded_rectangle((0, 0, W - 1, H - 1), 32, outline=(200, 202, 208), width=3)
    b = Image.new("RGB", (W, H), (246, 246, 246)); d = ImageDraw.Draw(b)
    d.rectangle((0, 60, W, 160), fill=(18, 18, 20))                          # магнитная полоса
    d.rectangle((40, 210, 560, 280), fill=(255, 255, 255), outline=(180, 180, 186), width=2)
    for i in range(0, 520, 14): d.line([(40 + i, 210), (40 + i + 30, 280)], fill=(225, 228, 235), width=2)
    for i, t in enumerate(["Карта является собственностью сервисной службы.", "Нашедшего просим вернуть. Не сгибать."]):
        d.text((40, 330 + i * 40), t, font=F(26, False), fill=(90, 94, 104))
    # скруглённые углы ID-1: R 3.18 мм → 32 px; вне скругления — прозрачно (наклейка с вырезом)
    mask = Image.new("L", (W, H), 0); ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H - 1), 32, fill=255)
    for img, name in ((im, "T_EngineerCardFront.png"), (b, "T_EngineerCardBack.png")):
        rgba = img.convert("RGBA"); rgba.putalpha(mask); rgba.save(os.path.join(OUT, name))
engineer_card()

# --- значки на белых клавишах панели (▶ ■ < >), прозрачный фон
def button_icons():
    for ic in ("play", "stop", "lt", "gt"):
        S = 128; im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im); c = (90, 95, 105, 255); cx = cy = S / 2
        if ic == "play": d.polygon([(cx-18, cy-26), (cx-18, cy+26), (cx+26, cy)], fill=c)
        elif ic == "stop": d.rectangle((cx-22, cy-22, cx+22, cy+22), fill=c)
        elif ic == "lt": d.line([(cx+14, cy-28), (cx-14, cy), (cx+14, cy+28)], fill=c, width=10)
        else: d.line([(cx-14, cy-28), (cx+14, cy), (cx-14, cy+28)], fill=c, width=10)
        im.save(os.path.join(OUT, f"T_Btn_{ic}.png"))
button_icons()
