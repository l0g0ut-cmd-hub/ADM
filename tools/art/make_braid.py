"""Плетёная оплётка жгута (фото 1 крупно, гофра у блока питания): косая сетка с шагом нитей ≈1,1 мм. Плитка 8×8 ячеек: цвет T_Braid и нормали T_Braid_N."""
import numpy as np, os
from PIL import Image
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "ADM", "Textures"); S, N = 256, 8
y, x = np.mgrid[0:S, 0:S] / S * N * np.pi; a, b = x + y, x - y
over = (np.floor(a / np.pi) + np.floor(b / np.pi)) % 2                      # какая нить сверху
h = np.where(over == 0, .55 + .45 * np.abs(np.sin(a)) ** .6, .55 + .45 * np.abs(np.sin(b)) ** .6) * np.minimum(1, .35 + 1.3 * np.abs(np.sin(a) * np.sin(b)) ** .5)
c = np.clip(70 + 170 * (h - h.min()) / np.ptp(h), 0, 255).astype(np.uint8); Image.fromarray(np.dstack([c, c, c])).save(os.path.join(OUT, "T_Braid.png"))
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 5; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 5
v = np.dstack([-gx, gy, np.ones_like(h)]); v /= np.linalg.norm(v, axis=2, keepdims=True); Image.fromarray(((v * .5 + .5) * 255).astype(np.uint8)).save(os.path.join(OUT, "T_Braid_N.png"))
