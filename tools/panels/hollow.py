"""Делает лицевые панели и рукоятку валидатора полыми: сзади они открыты, это оболочка со стенкой 3 мм (фото 21.12 12:22 — видно, как ИБП и крышка валидатора
уходят под верхнюю кромку, а боковины торчат тонкими пластинами). Запускать один раз после make_panels.py: правит массивы в AdmPanelData.cs на месте."""
import re, sys, os
import numpy as np
from collections import defaultdict

P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/ADM/Scripts/Editor/AdmPanelData.cs")
TH = {"Service": 3.0, "Validator": 3.0, "Handle": 2.6}
s = open(P, encoding="utf-8").read()
if "// HOLLOW" in s: sys.exit("панели уже полые")


def arr(n, f):
    m = re.search(r"\b" + n + r"\s*=\s*\{([^}]*)\}", s)
    return np.array([f(x.strip().rstrip("f")) for x in m.group(1).split(",") if x.strip()]), m.span(1)


def put(n, a, fmt):
    global s
    _, (i, j) = arr(n, float)
    s = s[:i] + " " + ",".join(fmt(x) for x in a) + " " + s[j:]


for part, th in TH.items():
    V = arr(part + "V", float)[0].reshape(-1, 3); N = arr(part + "N", float)[0].reshape(-1, 3); T = arr(part + "T", int)[0].reshape(-1, 3)
    fn = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); ar = np.linalg.norm(fn, axis=1); fn /= np.maximum(ar, 1e-9)[:, None]
    zm = V[T][:, :, 2].mean(1); wide = np.ptp(V[T][:, :, 0], axis=1)
    if part == "Handle": drop = (fn[:, 2] > .8) & (zm > 100)
    else: drop = (fn[:, 2] > .35) & (fn[:, 1] < .3) & (zm > 56) & (wide > 30)
    import panel_geom as PG  # noqa
    gn = {"Service": PG.WS - PG.NXS, "Validator": PG.X0V + PG.NX}.get(part)       # под верхним листом у зазора стенки нет — виден чёрный лист зоны (фото 2)
    if gn is not None:           # у зазора: от граней тыла и стенки выреза остаются только верхний лист и сама боковина
        gx, r = (PG.X0V, 1.35) if part == "Validator" else (PG.WS, 1.65)
        far = np.abs(V[T][:, :, 0] - gx).max(1); ym = V[T][:, :, 1].min(1)
        drop |= (far < 25) & (far > r) & (zm > 57) & (ym < 115) & (ym > 40) & ~((fn[:, 1] > .5) & (fn[:, 2] < -.2))
        drop |= (wide > 150) & (V[T][:, :, 1].max(1) < 75) & (zm > 80)
    print(part, "убрано граней", drop.sum(), [(round(float(z)), [round(float(q), 2) for q in n]) for z, n in zip(zm[drop], fn[drop])][:14])
    T = T[~drop]; fn = fn[~drop]
    key = {}; wid = np.zeros(len(V), int)
    for i, p in enumerate(np.round(V, 2)): wid[i] = key.setdefault(tuple(p), len(key))
    nw = len(key); vn = [[] for _ in range(nw)]; pos = np.zeros((nw, 3))
    for i, w in enumerate(wid): pos[w] = V[i]
    for t, n in zip(T, fn):
        for v in t:
            if not any(np.dot(n, m) > .995 for m in vn[wid[v]]): vn[wid[v]].append(n)
    edges = defaultdict(list)
    for t in T:
        for a, b in ((0, 1), (1, 2), (2, 0)): edges[(wid[t[a]], wid[t[b]])].append((t[a], t[b]))
    border = [e for e in edges if (e[1], e[0]) not in edges]; bw = {w for e in border for w in e}
    off = np.zeros((nw, 3))
    for w in range(nw):
        ns = np.array(vn[w]) if vn[w] else np.zeros((0, 3))
        if w in bw and len(ns): ns = ns * [1, 1, 0]; ns = ns[np.linalg.norm(ns, axis=1) > .3]; ns = ns / np.maximum(np.linalg.norm(ns, axis=1), 1e-9)[:, None] if len(ns) else ns
        if not len(ns): continue
        d = np.linalg.lstsq(ns, -np.full(len(ns), th), rcond=.2)[0]; L = np.linalg.norm(d)      # точка, лежащая на th внутрь от всех граней
        off[w] = d * min(1, 1.7 * th / max(L, 1e-9))
    if part == "Validator":                                                         # окно экрана: изнутри стенка ровная, по плоскости скоса
        ns = np.array([0, np.sin(np.radians(57.32)), -np.cos(np.radians(57.32))]); p0 = np.array([0, 69.4, 0.])
        for w in range(nw):
            d = (pos[w] - p0) @ ns
            if 158 < pos[w][0] < 246 and 74 < pos[w][1] < 117 and -6 < d < 1.5 and pos[w][2] < 76: off[w] = -ns * (d + th + 2.0)
    V2, N2, T2 = list(V), list(N), [list(t) for t in T]
    base = len(V2)
    for i in range(len(V)): V2.append(V[i] + off[wid[i]]); N2.append(-N[i])
    T2 += [[base + t[0], base + t[2], base + t[1]] for t in T]
    for a, b in border:                                                             # торец стенки
        p = [pos[a], pos[a] + off[a], pos[b] + off[b], pos[b]]; n = np.cross(p[1] - p[0], p[3] - p[0])
        if np.linalg.norm(n) < 1e-6: n = np.cross(p[2] - p[0], p[3] - p[0])
        if np.linalg.norm(n) < 1e-6: continue
        n /= np.linalg.norm(n); k = len(V2); V2 += p; N2 += [n] * 4; T2 += [[k, k + 1, k + 2], [k, k + 2, k + 3]]
    V2 = np.array(V2); N2 = np.array(N2); T2 = np.array(T2); f = np.cross(V2[T2[:, 1]] - V2[T2[:, 0]], V2[T2[:, 2]] - V2[T2[:, 0]])
    bad = (f * N2[T2].mean(1)).sum(1) < 0; T2[bad] = T2[bad][:, [0, 2, 1]]
    print("  вершин", len(V2), "треугольников", len(T2), "кромка", len(border))
    g = lambda x: ("%.2f" % x).rstrip("0").rstrip(".").replace("-0f", "0f") + "f"
    put(part + "V", V2.ravel(), g); put(part + "N", N2.ravel(), lambda x: "%.3ff" % x); put(part + "T", T2.ravel(), lambda x: str(int(x)))
s = s.replace("public static readonly float[] ValidatorV", "// HOLLOW: сзади панели открыты (tools/panels/hollow.py)\n        public static readonly float[] ValidatorV", 1)
open(P, "w", encoding="utf-8").write(s)
