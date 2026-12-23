"""Ткань мешка (нормали: полотняное переплетение) и мятая прозрачная плёнка кармана (по виду bag_installed_spare_left.jpg, рисунок бликов свой)."""
import os
import numpy as np
from PIL import Image, ImageFilter
OUT = "Assets/ADM/Textures"


def weave(n=512, cells=32):   # полотняное переплетение: нити вверх-вниз в шахматном порядке, чуть неровные
    y, x = np.mgrid[0:n, 0:n] / n * cells
    rng = np.random.default_rng(5); jx = rng.normal(0, .06, cells); jy = rng.normal(0, .06, cells); a = rng.uniform(.75, 1.1, (cells, cells))
    ix, iy = x.astype(int), y.astype(int); fx, fy = x - ix - .5, y - iy - .5
    over = (ix + iy) % 2 == 0
    warp = np.cos(np.pi * np.clip((fx + jx[ix]) / 1.0, -.5, .5)) * (.55 + .45 * np.cos(np.pi * fy)); weft = np.cos(np.pi * np.clip((fy + jy[iy]) / 1.0, -.5, .5)) * (.55 + .45 * np.cos(np.pi * fx))
    h = np.where(over, warp, weft) * a[iy, ix]
    k = 1.6; dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k
    nz = 1 / np.sqrt(dx * dx + dy * dy + 1); v = np.dstack([-dx * nz, dy * nz, nz])
    Image.fromarray(((v * .5 + .5) * 255).astype(np.uint8)).save(os.path.join(OUT, "T_Cloth_N.png"))


def noise(rng, h, w, gy, gx):
    g = Image.fromarray(rng.normal(0, 1, (gy, gx)).astype(np.float32)); return np.asarray(g.resize((w, h), Image.BICUBIC))


def film(w=490, h=790):       # отражение комнаты в мятой плёнке: наклон волн → полоса светлого потолка, тёмные стены, тёплый пол
    rng = np.random.default_rng(21); y, x = np.mgrid[0:h, 0:w]
    H = 1.0 * noise(rng, h, w, 6, 4) + .45 * noise(rng, h, w, 11, 7) + .10 * noise(rng, h, w, 22, 14)
    H *= 1 + 1.1 * np.exp(-((y / h) / .22) ** 2)      # у верхнего края плёнка мятая сильнее
    gy, gx = np.gradient(H); s = 95; ny = np.tanh(gy * s * .55); nx = np.tanh(gx * s * .55)
    e = lambda c, r, t: 1 / (1 + np.exp(-(r - np.hypot(ny - c[0], nx - c[1])) / t))
    base = np.array([74, 73, 76.]); im = np.ones((h, w, 3)) * base
    im += ((ny * 16 + nx * 9)[..., None])
    for c, r, t, col, k in (((.78, .1), .28, .035, (222, 224, 226), .9), ((-.72, -.35), .24, .03, (196, 184, 166), .85), ((.1, .85), .2, .03, (168, 176, 186), .75), ((-.2, -.85), .18, .03, (24, 24, 27), .85), ((.55, -.7), .16, .03, (30, 31, 34), .8)):
        m = (e(c, r, t) * k)[..., None]; im = im * (1 - m) + np.array(col) * m
    Image.fromarray(np.clip(im, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.7)).save(os.path.join(OUT, "T_BagFilm.png"))


weave(); film()
