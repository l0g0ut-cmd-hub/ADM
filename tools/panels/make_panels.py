#!/usr/bin/env python3
"""Цельные меши панелей: плоские грани из panel_geom → мягкое скругление рёбер (как у литой детали) → AdmPanelData.cs.
Стыков внутри детали нет: панель — один замкнутый меш. Запуск из корня репо: python3 tools/panels/make_panels.py"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import panel_geom as G
import lock_geom as K

def orient(F):
    n = len(F); key = lambda p: tuple(np.round(p, 2)); E = {}
    for i, f in enumerate(F):
        for k in range(len(f)): E.setdefault(frozenset((key(f[k]), key(f[(k+1) % len(f)]))), []).append(i)
    done = {0}; st = [0]
    ed = lambda f: {(key(f[k]), key(f[(k+1) % len(f)])) for k in range(len(f))}
    while st:
        i = st.pop()
        for a, b in ed(F[i]):
            for j in E[frozenset((a, b))]:
                if j != i and j not in done:
                    if (a, b) in ed(F[j]): F[j] = F[j][::-1]
                    done.add(j); st.append(j)
    vol = 0
    for f in F:
        for k in range(1, len(f)-1): vol += np.dot(f[0], np.cross(f[k], f[k+1]))
    return [f[::-1] for f in F] if vol < 0 else F

def ears(P2):
    idx = list(range(len(P2))); T = []
    cr = lambda a, b, c: (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    g = 0
    while len(idx) > 3 and g < 9999:
        g += 1; best = None
        for k in range(len(idx)):
            a, b, c = idx[k-1], idx[k], idx[(k+1) % len(idx)]
            if cr(P2[a], P2[b], P2[c]) <= 1e-9: continue
            if any(min(cr(P2[a],P2[b],P2[q]), cr(P2[b],P2[c],P2[q]), cr(P2[c],P2[a],P2[q])) > -1e-9 for q in idx if q not in (a,b,c)): continue
            best = k; break
        if best is None: raise RuntimeError("ear")
        T.append((idx[best-1], idx[best], idx[(best+1) % len(idx)])); idx.pop(best)
    return T + [tuple(idx)]

def build(F, r, rmap=None):
    F = orient([[np.array(p, float) for p in f] for f in F]); key = lambda p: tuple(np.round(p, 2))
    N = []
    for f in F:
        nn = sum(np.cross(f[k], f[(k+1) % len(f)]) for k in range(len(f))); N.append(nn/np.linalg.norm(nn))
    E = {}
    for i, f in enumerate(F):
        for k in range(len(f)): E[(key(f[k]), key(f[(k+1) % len(f)]))] = (i, k)
    V, NN, T = [], [], []
    def add(p, n): V.append(p); NN.append(n); return len(V)-1
    ins = []
    for i, f in enumerate(F):
        m = len(f); d = []
        for k in range(m):
            j = E[(key(f[(k+1) % m]), key(f[k]))][0]; flat = np.dot(N[i], N[j]) > .9995
            rr = 0. if flat else r
            if rmap and not flat: rr = rmap(f[k], f[(k+1) % m], r)
            d.append(rr)
        pts = []
        for k in range(m):
            a, b, c = f[k-1], f[k], f[(k+1) % m]; e0 = (b-a)/np.linalg.norm(b-a); e1 = (c-b)/np.linalg.norm(c-b)
            i0, i1 = np.cross(N[i], e0), np.cross(N[i], e1)   # внутрь грани
            M = np.array([i0, i1, N[i]])
            if abs(np.linalg.det(M)) < 1e-4: pts.append(b + i1*d[k]); continue
            pts.append(b + np.linalg.solve(M, [d[k-1], d[k], 0]))
        ids = [add(p, N[i]) for p in pts]; ins.append(ids)
        u = (f[1]-f[0])/np.linalg.norm(f[1]-f[0]); w = np.cross(N[i], u)
        for t in ears([(np.dot(p, u), np.dot(p, w)) for p in pts]): T.append(tuple(ids[q] for q in t))
    for (a, b), (i, k) in E.items():
        j, q = E[(b, a)]
        if i < j:
            A, B_ = ins[i][k], ins[i][(k+1) % len(F[i])]; C, D_ = ins[j][q], ins[j][(q+1) % len(F[j])]
            T.append((B_, A, D_)); T.append((B_, D_, C))
    vs = {}
    for i, f in enumerate(F):
        for k, p in enumerate(f): vs.setdefault(key(p), []).append((i, k))
    for kp, L in vs.items():
        if len(L) < 3: continue
        o = [L[0]]
        while True:                                   # обход граней вокруг вершины
            i, k = o[-1]; f = F[i]; a, b = key(f[k-1]), key(f[k]); j, q = E[(b, a)]
            if (j, q) == o[0]: break
            o.append((j, q))
        ids = [ins[i][k] for i, k in o]; n = sum(N[i] for i, _ in o); n = n/np.linalg.norm(n)
        c = add(np.mean([V[q] for q in ids], 0), n)
        for a, b in zip(ids, ids[1:]+ids[:1]): T.append((c, a, b))
    V, NN = np.array(V), np.array(NN); out = []
    for a, b, c in T:
        cr = np.cross(V[b]-V[a], V[c]-V[a])
        if np.linalg.norm(cr) < 1e-7: continue
        out.append((a, b, c) if np.dot(cr, NN[a]+NN[b]+NN[c]) > 0 else (a, c, b))
    return V, NN, np.array(out)

def parts():
    inlcd = lambda p: G.LCD[0]-3 < p[0] < G.LCD[1]+3 and p[1] > G.B+10
    rv = lambda a, b, r: .4 if inlcd(a) and inlcd(b) else r
    def thin(xo):                                           # опущенный низ боковины толщиной 3 мм — малый радиус
        return lambda a, b: all(abs(q[0]-xo) <= G.T3+.01 and q[1] < .01 and q[2] > 55 for q in (a, b))
    tv, ts = thin(G.WV), thin(0)
    rv0 = rv; rv = lambda a, b, r: .5 if tv(a, b) else rv0(a, b, r)
    rs = lambda a, b, r: .5 if ts(a, b) else r
    # шов между рукояткой и плечами узкий, около 1 мм: кромки у него острее остальных
    def seam(c): return lambda a, b: abs(abs(a[0]-c) - G.HH) < .6 and abs(abs(b[0]-c) - G.HH) < .6 and (a[0]-c)*(b[0]-c) > 0 and min(a[2], b[2]) > 60
    sv, sh = seam(G.CU), seam(0); rv1 = rv; rv = lambda a, b, r: .5 if sv(a, b) else rv1(a, b, r); rh = lambda a, b, r: .5 if sh(a, b) else r
    h = G.handle(); h = [[(x-G.CU, y, z) for x, y, z in f] for f in h]
    nx0, nx1, ny, nz = G.NOTCH; nt = lambda q: nx0-.1 < q[0] < nx1+.1 and q[1] < ny+.1 and q[2] < nz+.1 and (abs(q[2]-nz) < .1 or abs(q[1]-ny) < .1)   # выемка в скосе низа
    rv2 = rv; rv = lambda a, b, r: .5 if nt(a) and nt(b) else rv2(a, b, r)
    return dict(Validator=build(G.validator(), 1.3, rv), Handle=build(h, 1.2, rh), Service=build(G.service(), 1.6, rs), Printer=build(G.printer(), 1.8))

if __name__ == "__main__":
    P = {**parts(), **K.meshes()}; fm = lambda a: ",".join(("%.2f" % v).rstrip("0").rstrip(".") for v in np.asarray(a).ravel())
    s = "// Сгенерировано tools/panels/make_panels.py — руками не править. Размеры — с фото v5 (см. panel_geom.py), мм.\nnamespace Adm.EditorTools\n{\n    static class AdmPanelData\n    {\n"
    for k, (V, N, T) in P.items():
        s += f"        public static readonly float[] {k}V = {{ {','.join(v+'f' for v in fm(V).split(','))} }};\n"
        s += f"        public static readonly float[] {k}N = {{ {','.join(('%.3f' % v)+'f' for v in N.ravel())} }};\n"
        s += f"        public static readonly int[] {k}T = {{ {','.join(map(str, T.ravel()))} }};\n"
        print(k, len(V), len(T))
    open("Assets/ADM/Scripts/Editor/AdmPanelData.cs", "w").write(s + "    }\n}\n")
