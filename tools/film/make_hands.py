#!/usr/bin/env python3
# Руки инженера в рабочих перчатках для видеоинструкции: ладонь плашмя (на крышке АДМ) и указательный палец (кнопки, датчики). Правая рука, мм; левая — зеркалом.
# Объём задан сглаженным объединением скруглённых отрезков, поверхность — marching cubes. Файл: int nv, int nt, float32 v[3nv], n[3nv], int32 t[3nt].
import numpy as np, os
from skimage.measure import marching_cubes
O = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'props')
def cap(P, a, b, r0, r1):
    a, b = np.float32(a), np.float32(b); d = b - a; h = np.clip(((P - a) @ d) / (d @ d), 0, 1); return np.linalg.norm(P - a - h[..., None] * d, axis=-1) - (r0 + (r1 - r0) * h)
def rbox(P, c, h, r, pitch=0):
    q = P - np.float32(c); s, k = np.sin(np.radians(pitch)), np.cos(np.radians(pitch)); y = q[..., 1] * k + q[..., 2] * s; z = -q[..., 1] * s + q[..., 2] * k
    e = np.abs(np.stack((q[..., 0], y, z), -1)) - (np.float32(h) - r); return np.linalg.norm(np.maximum(e, 0), axis=-1) + np.minimum(e.max(-1), 0) - r
def ell(P, c, r): q = (P - np.float32(c)) / np.float32(r); l = np.linalg.norm(q, axis=-1); return (l - 1) * min(r)
def su(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)
def chain(P, pts, k=0, per=5):     # гладкая трубка по точкам (Катмулл — Ром) без утолщений в суставах
    A = np.float32([a for a, _ in pts]); r = np.float32([q for _, q in pts]); n = len(A); C, D = [], []
    for i in range(n - 1):
        p0, p1, p2, p3 = A[max(i - 1, 0)], A[i], A[i + 1], A[min(i + 2, n - 1)]; m1, m2 = (p2 - p0) * (.5 if i else 1), (p3 - p1) * (.5 if i < n - 2 else 1)
        for q in range(per + (i == n - 2)): t = q / per; C.append((2*t**3 - 3*t*t + 1) * p1 + (t**3 - 2*t*t + t) * m1 + (3*t*t - 2*t**3) * p2 + (t**3 - t*t) * m2); D.append(r[i] + (r[i + 1] - r[i]) * t)
    d = None
    for a, b, ra, rb in zip(C, C[1:], D, D[1:]): c = cap(P, a, b, ra, rb); d = c if d is None else np.minimum(d, c)
    return d
def mesh(name, f, lo, hi, st=1.7):
    ax = [np.arange(l, h + st, st, np.float32) for l, h in zip(lo, hi)]; P = np.stack(np.meshgrid(*ax, indexing='ij'), -1); D = f(P)
    v, t, n, _ = marching_cubes(D, 0.0, spacing=(st,) * 3); v += np.float32(lo); e = .8
    g = np.stack([f(v + np.float32(q)) - f(v - np.float32(q)) for q in ((e, 0, 0), (0, e, 0), (0, 0, e))], -1); g /= np.linalg.norm(g, axis=1, keepdims=True) + 1e-9
    w = np.einsum('ij,ij->i', np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), g[t].sum(1)); t = np.where(w[:, None] < 0, t[:, [0, 2, 1]], t)   # лицевая сторона наружу (Unity: по часовой = cross вдоль нормали)
    with open(f'{O}/{name}.bin', 'wb') as F: np.int32([len(v), len(t)]).tofile(F); np.float32(v).tofile(F); np.float32(g).tofile(F); np.int32(t).tofile(F)
    print(name, len(v), 'вершин', len(t), 'треугольников', v.min(0).round(), v.max(0).round()); return v, t, g
# --- ладонь плашмя: опорная плоскость y = 0, пальцы к +z, большой палец к −x (правая рука ладонью вниз)
def flat(P):
    fg = None
    for x, a, L, r in ((-30, -7, 74, 9.4), (-9.5, -1.5, 82, 9.7), (11, 3.5, 76, 9.3), (30, 10, 59, 8.2)):
        s, c = np.sin(np.radians(a)), np.cos(np.radians(a)); b = np.array((x, 15, 40.0)); q = lambda l, y: (b[0] + s * l, y, b[2] + c * l)
        d = chain(P, [(q(-14, 15), r + 1.6), (q(L * .22, 15.2), r + .9), (q(L * .48, 14.2), r + .7), (q(L * .74, 11.4), r + .1), (q(L, 8.8), r - .9)], 4); fg = d if fg is None else su(fg, d, 1.6)
    p = su(rbox(P, (0, 14.5, -2), (41, 13, 48), 12.5), ell(P, (2, 19, 4), (39, 13, 50)), 10); p = su(p, ell(P, (-24, 12.5, -22), (22, 12.5, 30)), 9)
    th = chain(P, [((-30, 14, -26), 13), ((-57, 13.5, 4), 11), ((-70, 11.5, 26), 10), ((-76, 9.8, 44), 9)], 5); d = su(su(p, fg, 9), th, 11)
    return np.maximum(su(d, chain(P, [((0, 17, -44), 24), ((0, 20, -104), 25)], 4) * 1.0, 14), -98 - P[..., 2])
# --- указательный палец: подушечка пальца в начале координат, нажим вдоль +z, тыл кисти вверх (+y)
def point(P):
    ix = chain(P, [((2, 2, -96), 11), ((0, 8, -54), 10), ((0, 5.5, -26), 9.4), ((0, 0.6, -8.2), 8.2)], 4); d = None
    for x, y0, z0, r in ((21, 3, -90, 9.8), (41, 1, -94, 9.4), (59, -3, -101, 8.4)):
        c = chain(P, [((x, y0, z0), r + 1.4), ((x + .5, y0 - 13, z0 + 27), r + .4), ((x, y0 - 34, z0 + 17), r), ((x - .5, y0 - 33, z0 - 6), r - .6)], 4); d = c if d is None else su(d, c, 1.8)
    d = su(d, ix, 1.8); p = su(rbox(P, (29, -8, -132), (39, 14, 43), 13, -4), ell(P, (30, -1, -128), (37, 13, 48)), 10); d = su(d, p, 9)
    d = su(d, chain(P, [((4, -17, -146), 14), ((-9, -25, -112), 11.5), ((2, -31, -86), 10.2), ((17, -35, -72), 9)], 5), 6)
    return np.maximum(su(d, chain(P, [((30, -9, -166), 25), ((31, -8, -232), 25)], 4), 14), -226 - P[..., 2])
# --- хват: край ткани зажат между пальцами и большим пальцем в начале координат, кисть сзади (−z), тыл вверх
def pinch(P):
    d = None
    for x, y0, z0, r, e in ((-15, 17, -66, 9.6, -7), (4, 20, -68, 9.8, 1), (23, 18, -70, 9.4, 10), (40, 12, -74, 8.3, 20)):
        c = chain(P, [((x, y0, z0 - 14), r + 1.6), ((x, y0 + 4, z0 + 6), r + 1.2), ((x - 1, y0 + 5, z0 + 34), r + .4), ((x * .9 + e * .1, y0 * .55 + 2, -13), r), ((e + x * .35, 8.6, 3), r - .8)]); d = c if d is None else su(d, c, 1.8)
    p = su(rbox(P, (12, 5, -104), (39, 14, 42), 13, -4), ell(P, (13, 11, -100), (37, 13, 47)), 10); d = su(d, p, 9)
    d = su(d, chain(P, [((-14, -4, -122), 14), ((-27, -13, -82), 12), ((-20, -15, -44), 10.6), ((-6, -10.5, -12), 9.8), ((1, -8.6, 4), 8.8)]), 8)
    return np.maximum(su(d, chain(P, [((13, 3, -138), 25), ((14, 4, -204), 25)]), 14), -198 - P[..., 2])
def sleeve(P, x, y, z0, z1, r0, r1, bend=0.0):       # рукав куртки: труба с подвёрнутым краем
    q = P - np.float32((x, y, 0)); g = np.maximum(z0 - q[..., 2], 0); q[..., 1] -= bend * np.where(g < 180, g * g, 360 * g - 32400); t = np.clip((q[..., 2] - z0) / (z1 - z0), 0, 1); u = np.arctan2(q[..., 1], q[..., 0]); r = r0 + (r1 - r0) * t + .9 * np.sin(q[..., 2] * .13 + 2.1 * np.sin(u * 2 + .7)) + .6 * np.sin(q[..., 2] * .071 - 1.6 * np.sin(u + 1.1)); R = np.hypot(q[..., 0], q[..., 1] * 1.12)
    d = np.abs(R - r) - 2.2; return np.maximum(d, np.maximum(q[..., 2] - max(z0, z1), min(z0, z1) - q[..., 2]))
# --- кожа: у каждой вершины тон (0 — тень в складке, 1 — свет) и краснота (кончики пальцев, костяшки, ладонь); цвет — по карте T_Skin
NAILS = dict(
    flat=[((x + np.sin(np.radians(a)) * (L - 1), 9.2, 40 + np.cos(np.radians(a)) * (L - 1)), (np.sin(np.radians(a)), -.16, np.cos(np.radians(a))), (0, 1, 0), r) for x, a, L, r in ((-30, -7, 74, 9.4), (-9.5, -1.5, 82, 9.7), (11, 3.5, 76, 9.3), (30, 10, 59, 8.2))] + [((-75.5, 10, 42), (-.32, -.1, .95), (-.35, 1, 0), 10.5)],
    point=[((0, .8, -8.8), (0, -.24, .97), (0, 1, 0), 9.0), ((16, -34.6, -73), (.72, -.18, .67), (.1, -1, 0), 10.2)],
    pinch=[((e + x * .35, 8.8, 1.5), (0, -.3, 1), (0, 1, 0), r) for x, r, e in ((-15, 9.6, -7), (4, 9.8, 1), (23, 9.4, 10), (40, 8.3, 20))] + [((.6, -8.8, 2.5), (.25, .12, 1), (0, -1, 0), 10.2)])
JOINTS = dict(
    flat=[(x + np.sin(np.radians(a)) * L * k, 24, 40 + np.cos(np.radians(a)) * L * k, 9 if k else 12) for x, a, L, _ in ((-30, -7, 74, 0), (-9.5, -1.5, 82, 0), (11, 3.5, 76, 0), (30, 10, 59, 0)) for k in (0, .40, .70)] + [(-57, 25, 4, 10)],
    point=[(2, 14, -96, 13), (0, 18, -54, 9), (0, 14, -26, 8), (21, 12, -90, 11), (41, 10, -94, 11), (59, 6, -101, 10), (21, -8, -62, 10), (41, -10, -66, 10), (59, -14, -73, 9)],
    pinch=[(x, y + 9, z, 11) for x, y, z in ((-15, 21, -60), (4, 24, -62), (23, 22, -64), (40, 16, -68))] + [(x * .95, y + 8, -32, 9) for x, y in ((-15, 21), (4, 24), (23, 22), (40, 16))])
def skin(kind, f, v, g):
    f1 = lambda P: f(P.astype(np.float32)); ao = np.clip(f1(v + g * 7) / 7, 0, 1) * .6 + np.clip(f1(v + g * 16) / 16, 0, 1) * .4
    red = np.zeros(len(v))
    for c, d, u, r in NAILS[kind]: red = np.maximum(red, .75 * np.exp(-(np.linalg.norm(v - np.array(c), axis=1) / 17) ** 2))
    for x, y, z, r in JOINTS[kind]: red = np.maximum(red, .62 * np.exp(-(np.linalg.norm(v - np.array((x, y, z)), axis=1) / r) ** 2))
    red = np.maximum(red, .42 * np.clip(-g[:, 1], 0, 1)); n = sum(np.sin(v @ np.array(k) + q) for k, q in (((.21, .13, .17), 0), ((-.11, .24, .19), 1.7), ((.31, -.18, .09), 4), ((.07, .15, -.29), 2.2))) / 4
    np.float32(np.stack((np.clip(.12 + .74 * ao + .05 * n, .02, .98), np.clip(red + .07 * n + .06 + .30 * (1 - ao), .02, .98)), 1)).tofile(f'{O}/hand_{kind}.uv')
def nails(kind, f):                               # ногтевые пластины: сплюснутые эллипсоиды, утопленные в кончик пальца
    V, N, T = [], [], []; b = 0; a, h = np.meshgrid(np.linspace(0, 2 * np.pi, 33), np.linspace(0, np.pi, 17))
    S = np.stack((np.cos(a) * np.sin(h), np.cos(h), np.sin(a) * np.sin(h)), -1).reshape(-1, 3); S2 = np.sign(S) * np.abs(S) ** np.array((.86, 1, .80)); idx = np.arange(33 * 17).reshape(17, 33)
    for c, d, u, r in NAILS[kind]:
        d = np.array(d, float); d /= np.linalg.norm(d); u = np.array(u, float); u -= d * (u @ d); u /= np.linalg.norm(u); x = np.cross(u, d); p = np.array(c, float)
        for _ in range(60): p = p - u * f(np.float32(p[None]))[0]                # выйти на поверхность по нормали ногтя
        R = np.array((x, u, d)); A = np.array((r * .60, 1.7, r * .72)); P = S2 * A; P[:, 1] -= .055 * P[:, 0] ** 2; nn = S / A; nn[:, 0] += .11 * P[:, 0] * np.abs(nn[:, 1]); nn /= np.linalg.norm(nn, axis=1, keepdims=True)
        V.append(P @ R + p - u * .75); N.append(nn @ R); q = np.stack((idx[:-1, :-1], idx[1:, :-1], idx[:-1, 1:], idx[:-1, 1:], idx[1:, :-1], idx[1:, 1:]), -1).reshape(-1, 3) + b; T.append(q); b += len(S)
    v, n, t = np.concatenate(V), np.concatenate(N), np.concatenate(T); w = np.einsum('ij,ij->i', np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), n[t].sum(1)); t = np.where(w[:, None] < 0, t[:, [0, 2, 1]], t)
    with open(f'{O}/nail_{kind}.bin', 'wb') as F: np.int32([len(v), len(t)]).tofile(F); np.float32(v).tofile(F); np.float32(n).tofile(F); np.int32(t).tofile(F)
def tex():                                        # карта кожи: слева тень, справа свет; снизу обычная кожа, сверху розовая
    from PIL import Image
    x = np.linspace(0, 1, 256)[None, :, None]; y = np.linspace(1, 0, 256)[:, None, None]; c = lambda *a: np.array(a, float)
    a = c(128, 74, 58) * (1 - x) ** 1.4 + c(226, 176, 148) * (1 - (1 - x) ** 1.4); b = c(132, 58, 50) * (1 - x) ** 1.4 + c(222, 146, 126) * (1 - (1 - x) ** 1.4)
    Image.fromarray(np.uint8(a * (1 - y) + b * y)).save(os.path.join(O, '../../../Assets/ADM/Textures/T_Skin.png'))
if __name__ == '__main__':
    os.makedirs(O, exist_ok=True)
    import sys
    if len(sys.argv) > 1: mesh('sleeve_flat', lambda P: sleeve(P, 0, 20, -84, -800, 32, 62, .0011), (-70, -32, -804), (70, 350, -80), 3.0); sys.exit()
    tex()
    for k, f, lo, hi in (('flat', flat, (-92, -4, -102), (62, 52, 134)), ('point', point, (-28, -54, -230), (76, 24, 4)), ('pinch', pinch, (-46, -34, -202), (60, 40, 18))): v, t, g = mesh('hand_' + k, f, lo, hi, 1.4); skin(k, f, v, g); nails(k, f)
    mesh('sleeve_flat', lambda P: sleeve(P, 0, 20, -84, -800, 32, 62, .0011), (-70, -32, -804), (70, 350, -80), 3.0); mesh('sleeve_point', lambda P: sleeve(P, 31, -8, -212, -560, 32, 50, .0004), (-30, -66, -564), (92, 100, -208), 2.6)
    mesh('sleeve_pinch', lambda P: sleeve(P, 14, 4, -184, -530, 32, 50, .0004), (-46, -54, -534), (76, 110, -180), 2.6)
