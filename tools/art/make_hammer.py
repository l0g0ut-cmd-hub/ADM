#!/usr/bin/env python3
"""Нормаль «молотковой» порошковой эмали (рама, стенки головы, пластины зоны валидатора).
Сверено с фото v5_validator_pos_sensor_chains (крупный план чёрной пластины): глянцевая поверхность с мелкими
округлыми лунками ≈1,5–2 мм без сетки гребней, местами мягкая волна ≈5 мм. Прежний вариант (ячейки Вороного 3,3 мм
с гребнями) вблизи выглядел как кожа крокодила — заменён.
Бесшовная: 512 px = 0,1 м (UV в метрах × 10). Глубина рельефа в карте умеренная, окончательно — _BumpScale материала.
Запуск из корня репо: python3 tools/art/make_hammer.py"""
import os
import numpy as np
from PIL import Image

OUT = "Assets/ADM/Textures"
S = 512
fy = np.fft.fftfreq(S)[:, None]
fx = np.fft.fftfreq(S)[None, :]
f = np.sqrt(fx ** 2 + fy ** 2)


def band(lam, w, seed):
    """Бесшовный шум с длиной волны lam px (полоса ±w·f0)."""
    r = np.random.default_rng(seed).standard_normal((S, S))
    f0 = 1.0 / lam
    n = np.real(np.fft.ifft2(np.fft.fft2(r) * np.exp(-((f - f0) / (w * f0)) ** 2)))
    return n / n.std()


a = band(9.0, 0.4, 1)     # лунки ≈1,8 мм
b = band(24.0, 0.5, 2)    # мягкая волна ≈4,7 мм
c = band(3.2, 0.5, 3)     # зерно краски
# softplus: ровные плато между лунками и округлые чаши (без острых гребней)
h = -np.log1p(np.exp(2.0 * (a - 0.4))) / 2.0 + 0.35 * b + 0.03 * c
strength = 1.2
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
nz = 1 / np.sqrt(gx ** 2 + gy ** 2 + 1)
rgb = np.stack([(-gx * nz) * 0.5 + 0.5, (gy * nz) * 0.5 + 0.5, nz * 0.5 + 0.5], -1)
Image.fromarray((rgb * 255).clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, "T_Hammer_N.png"))
print("ok")
