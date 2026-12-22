#!/usr/bin/env python3
"""Нормаль «молотковой» порошковой эмали (рама, стенки головы — фото сверху 22.12): ячейки-лунки 2–5 мм с гребнями
между ними, бесшовная. 512 px = 0,1 м (UV в метрах × 10). Запуск из корня репо: python3 tools/art/make_hammer.py"""
import os
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

OUT = "Assets/ADM/Textures"
S = 512
rng = np.random.default_rng(11)
pts = rng.random((900, 2)) * S                      # ≈3,3 мм между центрами лунок
tree = cKDTree(pts, boxsize=S)
yy, xx = np.mgrid[0:S, 0:S]
q = np.stack([xx.ravel() + 0.5, yy.ravel() + 0.5], -1) % S
d, idx = tree.query(q, k=2)
d1 = d[:, 0].reshape(S, S); d2 = d[:, 1].reshape(S, S)
# лунка: глубже в центре ячейки, гребень по границе (d2 − d1 → 0)
edge = np.clip(2.0 * (d2 - d1) / (d2 + d1 + 1e-6), 0, 1)
depth = 0.6 + 0.4 * rng.random(len(pts))            # лунки разной глубины
h = -(edge * (2 - edge)) * depth[idx[:, 0]].reshape(S, S)   # плавная чаша, мягкий гребень
# мелкое «зерно» краски
fine = rng.standard_normal((S, S))
fy = np.fft.fftfreq(S)[:, None]; fx = np.fft.fftfreq(S)[None, :]
f = np.sqrt(fx ** 2 + fy ** 2)
fine = np.real(np.fft.ifft2(np.fft.fft2(fine) * np.exp(-((f - 0.22) / 0.1) ** 2))); fine /= fine.std()
h = h + 0.05 * fine
strength = 9.0
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
nz = 1 / np.sqrt(gx ** 2 + gy ** 2 + 1)
rgb = np.stack([(-gx * nz) * 0.5 + 0.5, (gy * nz) * 0.5 + 0.5, nz * 0.5 + 0.5], -1)
Image.fromarray((rgb * 255).clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_Hammer_N.png"))
print("ok")
