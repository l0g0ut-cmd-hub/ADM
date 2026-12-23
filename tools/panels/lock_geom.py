"""Лицо замка сейфа PROMET PS 310/E31. Контуры сняты с Рис. 1.1 руководства на замок (чистая фронтальная проекция), размер и глубины —
по двум фото v5 (receipt и pax): чертёж ложится на них с ошибкой 0,8 px. Кольцо Ø100 мм, лицо кольца — конус: наружная кромка 11,9 мм
от дверцы, внутренняя 16,4 мм; клавиши на 13,6 мм. Координаты: мм, x вправо, y вверх, z от зрителя (перед — минус)."""
import math
import numpy as np
M = 50 / 393.0; CX, CY = 889.0, 565.0
mm = lambda q: ((q[0] - CX) * M, (CY - q[1]) * M)
def mir(L):                                   # зеркалим, точки на оси не повторяем, ломаную сглаживаем (Чайкин)
    P = L + [(2 * CX - x, y) for x, y in L[::-1] if x != CX]
    for _ in range(2): P = [q for a, b in zip(P, P[1:] + P[:1]) for q in ((.75 * a[0] + .25 * b[0], .75 * a[1] + .25 * b[1]), (.25 * a[0] + .75 * b[0], .25 * a[1] + .75 * b[1]))]
    return P

# чёрное поле под клавиши: левая половина контура сверху вниз, правая — зеркально
FIELD = mir([(889, 356), (815, 353), (752, 344), (738, 342), (724, 352), (685, 392), (648, 440), (616, 497), (601, 540), (596, 575), (601, 625), (617, 675), (650, 735), (690, 776), (712, 788), (726, 785), (745, 776), (815, 762), (889, 757)])
COVER_X, PLQ = 20.3, 21.2                    # полуширина крышки резервного питания и шильдика у окружности
RI = 40.7                                    # наружный радиус рамки
# рамка: сбоку — окружность, сверху и снизу — дуги вокруг крышки (5) и шильдика
def frame_outer():
    a0 = math.acos(COVER_X / RI); a1 = -math.acos(PLQ / RI)
    side = [(RI * math.cos(a), RI * math.sin(a)) for a in np.linspace(a0, a1, 90)]
    bot = [mm(q) for q in [(1056, 838), (1046, 802), (1038, 795), (960, 787), (889, 785), (818, 787), (740, 795), (732, 802), (722, 838)]]
    top = [mm(q) for q in [(731, 290), (739, 313), (750, 319), (815, 327), (889, 330), (963, 327), (1028, 319), (1039, 313), (1047, 290)]]
    left = [(-x, y) for x, y in side[::-1]]
    return side + bot + left + top
KEYS = {"1": [(729, 364), (806, 374), (806, 454), (664, 453), (661, 427)], "2": [(822, 376), (956, 376), (956, 454), (822, 454)], "3": [(971, 374), (1049, 363), (1116, 425), (1113, 452), (971, 453)],
 "4": [(669, 470), (807, 471), (807, 549), (672, 549)], "5": [(822, 469), (956, 469), (956, 549), (822, 549)], "6": [(971, 469), (1108, 470), (1105, 547), (971, 547)],
 "7": [(673, 564), (807, 565), (807, 643), (669, 643)], "8": [(822, 563), (956, 563), (956, 642), (822, 642)], "9": [(971, 563), (1104, 563), (1108, 641), (971, 641)],
 "On": [(664, 658), (807, 658), (807, 740), (697, 757), (656, 714)], "0": [(822, 658), (956, 658), (956, 737), (822, 737)], "Enter": [(971, 657), (1114, 656), (1121, 713), (1085, 755), (971, 739)]}
CENTER = {k: (738.5 if i % 3 == 0 else 889 if i % 3 == 1 else 1038.5, (415, 509.5, 603.5, 698)[i // 3]) for i, k in enumerate(KEYS)}

def rounded(P, r, n=5):
    out = []
    for i in range(len(P)):
        a, b, c = (np.array(P[j], float) for j in (i - 1, i, (i + 1) % len(P)))
        u, v = (a - b) / np.linalg.norm(a - b), (c - b) / np.linalg.norm(c - b); h = math.acos(np.clip(u @ v, -1, 1)) / 2
        t = r / math.tan(h); o = b + (u + v) / np.linalg.norm(u + v) * r / math.sin(h); p, q = b + u * t - o, b + v * t - o
        a0 = math.atan2(p[1], p[0]); d = (math.atan2(q[1], q[0]) - a0 + math.pi) % (2 * math.pi) - math.pi
        out += [(o[0] + r * math.cos(a0 + d * k / n), o[1] + r * math.sin(a0 + d * k / n)) for k in range(n + 1)]
    return out

class Mesh:
    def __init__(s): s.v, s.n, s.t = [], [], []
    def ring(s, P, z, N): i = len(s.v); s.v += [(x, y, z) for x, y in P]; s.n += [tuple(np.array(q) / np.linalg.norm(q)) for q in N]; return i, len(P)
    def tri(s, a, b, c):
        p, q, r = (np.array(s.v[k]) for k in (a, b, c)); cr = np.cross(q - p, r - p)
        if np.linalg.norm(cr) < 1e-9: return
        s.t.append((a, b, c) if cr @ (np.array(s.n[a]) + s.n[b] + s.n[c]) > 0 else (a, c, b))
    def strip(s, A, B):
        (i, m), (j, _) = A, B
        for k in range(m): l = (k + 1) % m; s.tri(i + k, i + l, j + k); s.tri(i + l, j + l, j + k)
    def out(s): return np.array(s.v), np.array(s.n), np.array(s.t)

def normals(P):
    P = np.array(P); e = np.roll(P, -1, 0) - np.roll(P, 1, 0); n = np.c_[e[:, 1], -e[:, 0]]; n /= np.linalg.norm(n, axis=1)[:, None]
    A = 0.5 * np.sum(P[:, 0] * np.roll(P[:, 1], -1) - np.roll(P[:, 0], -1) * P[:, 1]); return n if A > 0 else -n
def wall(m, P, N, s, z0, z1, b):                 # стенка z0→z1 и скруглённая кромка b; возвращает кольцо на лицевой плоскости
    w = [(s * x, s * y, 0) for x, y in N]; Q = [(p[0] - s * b * n[0], p[1] - s * b * n[1]) for p, n in zip(P, N)]
    a = m.ring(P, z0, w); c = m.ring(P, z1 + b, w); m.strip(a, c); f = m.ring(Q, z1, [(0, 0, -1)] * len(P)); m.strip(c, f); return f
def key(k):
    m = Mesh(); cx, cy = mm(CENTER[k]); P = [(x - cx, y - cy) for x, y in rounded([mm(q) for q in KEYS[k]], 1.2)]; N = normals(P)
    f = wall(m, P, N, 1, 1.1, 0.0, .35); c = m.ring([tuple(np.mean(P, 0))], 0.0, [(0, 0, -1)])[0]
    for i in range(f[1]): m.tri(c, f[0] + i, f[0] + (i + 1) % f[1])
    return m.out()
def ray(P, th):
    d = np.array([math.cos(th), math.sin(th)]); best = 0
    for i in range(len(P)):
        a, b = np.array(P[i]), np.array(P[(i + 1) % len(P)]); e = b - a; D = d[0] * e[1] - d[1] * e[0]
        if abs(D) < 1e-12: continue
        r = (a[0] * e[1] - a[1] * e[0]) / D; u = (a[0] * d[1] - a[1] * d[0]) / D
        if r > 0 and -1e-9 <= u <= 1 + 1e-9: best = max(best, r)
    return tuple(best * d)
def frame():
    O, I = frame_outer(), [mm(q) for q in FIELD]; m = Mesh()
    th = sorted(set(np.round(np.linspace(-math.pi, math.pi, 360, endpoint=False), 6)) | {round(math.atan2(y, x), 6) for x, y in O if abs(math.hypot(x, y) - RI) > .05 or abs(abs(x) - COVER_X) < .05 or abs(abs(x) - PLQ) < .05})
    o, i = [ray(O, t) for t in th], [ray(I, t) for t in th]; no, ni = normals(o), normals(i)
    a = wall(m, o, no, 1, -9.0, -14.7, .7); b = wall(m, i, ni, -1, -11.5, -14.7, .7); m.strip(a, b); return m.out()
def meshes():
    P = {"LockFrame": frame()}
    for k in KEYS: P["LockKey" + k] = key(k)
    return P
