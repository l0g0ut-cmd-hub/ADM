"""Обёрточная бумага подарков под ёлкой — по логотипу hendz holding с картины на стене (T_HendzPoster).
A: белая бумага, цветные логотипы (знак + «hendz») в шахматном порядке.
B: зелёная бумага (цвет логотипа), белые надписи «hendz» и логотипы в белых плашках.
Текстуры бесшовные (вставка с переносом через край)."""
import sys
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

src = sys.argv[1] if len(sys.argv) > 1 else 'Assets/ADM/Textures/T_HendzPoster.png'
out = sys.argv[2] if len(sys.argv) > 2 else 'Assets/ADM/Textures'
P = Image.open(src).convert('RGB')
GREEN = (3, 129, 97)
N = 1024

logo = P.crop((222, 215, 572, 628))            # знак + «hendz»
word = P.crop((222, 530, 572, 628))            # только «hendz»

def alpha_from_white(img, thr=235):
    a = np.array(img).astype(int)
    alpha = np.clip((255 * 3 - a.sum(2)) * 255 // (255 * 3 - thr * 3), 0, 255).astype(np.uint8)
    rgba = Image.fromarray(np.dstack([a.astype(np.uint8), alpha]), 'RGBA')
    return rgba

def paste_wrap(canvas, im, x, y):
    for dx in (0, -N, N):
        for dy in (0, -N, N):
            canvas.alpha_composite(im, (x + dx, y + dy))

def grid(canvas, items, cols=3, rows=3):
    sx, sy = N // cols, N // rows
    for r in range(rows):
        for c in range(cols):
            im = items[(r + c) % len(items)]
            x = c * sx + (sx // 2 if r % 2 else 0) + (sx - im.width) // 2
            y = r * sy + (sy - im.height) // 2
            paste_wrap(canvas, im, x % N, y)

# A — белая
la = alpha_from_white(logo); la = la.resize((int(la.width * 0.62), int(la.height * 0.62)), Image.LANCZOS)
A = Image.new('RGBA', (N, N), (246, 246, 243, 255))
grid(A, [la])
A.convert('RGB').save(f'{out}/T_GiftHendzA.png')

# B — зелёная: белое «hendz» и логотип в белой скруглённой плашке
B = Image.new('RGBA', (N, N), GREEN + (255,))
w = np.array(word).astype(int); wa = np.clip((700 - w.sum(2)) * 255 // 300, 0, 255).astype(np.uint8)
ww = Image.fromarray(np.dstack([np.full(w.shape[:2] + (3,), 250, np.uint8), wa]), 'RGBA')
ww = ww.resize((int(ww.width * 0.8), int(ww.height * 0.8)), Image.LANCZOS)
badge = Image.new('RGBA', (int(logo.width * 0.5) + 28, int(logo.height * 0.5) + 28), (0, 0, 0, 0))
ImageDraw.Draw(badge).rounded_rectangle((0, 0, badge.width - 1, badge.height - 1), 26, fill=(250, 250, 248, 255))
lb = alpha_from_white(logo).resize((int(logo.width * 0.5), int(logo.height * 0.5)), Image.LANCZOS)
badge.alpha_composite(lb, (14, 14))
grid(B, [badge, ww], cols=3, rows=4)
B.convert('RGB').save(f'{out}/T_GiftHendzB.png')
print('ok')
