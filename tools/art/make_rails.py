"""Хром телескопических рельсов: вид сверху на полки (полосы отражений вдоль рельса) и стенка между полками.
Яркости сняты поперёк рельсов на фото 21.12 (T2, T4): светлая полоса 180–230, между полосами 10–60. Запуск из корня репо: python3 tools/art/make_rails.py"""
import numpy as np
from PIL import Image
rng = np.random.default_rng(12); OUT = "Assets/ADM/Textures/"
def band(stops, n=128):
    x = np.linspace(0, 1, n); return np.interp(x, [s[0] for s in stops], [s[1] for s in stops])
def noise(h, k, a):   # плавная неровность отражения вдоль рельса
    return 1 + a * np.interp(np.arange(h), np.linspace(0, h, k), rng.normal(0, 1, k))
def save(v, name):    # тёмное — с холодным оттенком, светлое почти белое
    t = np.clip(v / 255, 0, 1); rgb = np.stack([v * (.86 + .13 * t), v * (.95 + .05 * t), v * (1.04 - .05 * t)], -1)
    Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).save(OUT + name)
def lip(stops, name, h=512):
    p = band(stops); v = np.repeat(p[None], h, 0); w = np.linspace(0, 1, 128)[None]
    v = v * (1 + (noise(h, 9, .05)[:, None] - 1) * (1 - w) + (noise(h, 14, .10)[:, None] - 1) * w); save(v, name)
# от стенки зоны (u = 0) к борту
lip([(0, 30), (.05, 70), (.10, 205), (.28, 236), (.46, 214), (.53, 120), (.60, 26), (.70, 22), (.76, 104), (.83, 118), (.89, 52), (1, 24)], "T_RailLipA.png")   # наружная и средняя части
lip([(0, 34), (.07, 88), (.13, 218), (.30, 236), (.39, 190), (.44, 52), (.50, 46), (.56, 186), (.70, 226), (.82, 170), (.90, 74), (1, 40)], "T_RailLipB.png")   # выдвижная часть: две светлые линии
p = band([(0, 74), (.05, 30), (.24, 28), (.34, 52), (.42, 128), (.49, 152), (.56, 96), (.66, 44), (.84, 30), (.95, 34), (1, 92)], 64)
v = np.repeat(p[:, None], 512, 1) * noise(512, 11, .16)[None]; save(v, "T_RailWall.png")   # стенка: блик посередине высоты
print("ok")
# стенка средней и выдвижной частей снаружи: ровный светлый цинк с мягким бликом (v5_top_zones_full_out, правый рельс сервисной зоны)
p = band([(0, 104), (.07, 146), (.28, 168), (.50, 192), (.72, 170), (.93, 146), (1, 104)], 64)
v = np.repeat(p[:, None], 512, 1) * noise(512, 9, .05)[None]; save(v, "T_RailWallLight.png")
