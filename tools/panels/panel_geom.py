#!/usr/bin/env python3
"""Лицевые панели АДМ v5 — цельные детали. Все размеры сняты с фото v5 с клавиатурой (совместное решение по 4 снимкам:
v5_front_printer_pax, v5_front_printer_receipt, v5_door_bolts_display и вид сверху 21.12; масштаб — ширина головы 500 мм).
Координаты, мм: x — вправо от левой кромки панели, y — вверх от низа панели, z — назад от лица пояса."""
import numpy as np
H, B, SZ, D = 119.3, 69.4, 77.8, 108.1          # высота, пояс, глубина скоса, глубина панели (скос на 3,8 мм длиннее: низ скоса на видео 2 и 4,5 с и на фото 2, 23.12)
WV, WS = 257.0, 243.5                             # ширина панели валидатора и сервисной
SL = float(np.hypot(SZ, H - B))
def S(x, v):                                      # точка на скосе: v — мм по склону от верха пояса
    return (x, B + v * (H - B) / SL, v * SZ / SL)
CU, OP, FL = 82.4, 69.3, 60.9                     # ось кармана; полуширина проёма и дна (24.12: три фото v5 вместе + пять кадров сверху; левый шов рукоятки был на 3 мм левее настоящего)
LIP, FZ, FY = 43.7, 45.6, 72.6                    # губа; задняя кромка дна
SY = B + FZ * (H - B) / SZ                        # верх плеча — на скосе, прямо над задней кромкой дна
HH, HV = 48.7, 77.1                               # полуширина рукоятки; нижняя кромка её скоса (мм по склону)
KY, KZ = S(0, HV)[1:]
CB = 37.3                                         # полуширина канала внизу
def cw(y): return HH - (KY - y) * (HH - CB) / (KY - FY) if y < KY else HH
LCD = (167.3, 238.1, 34.6, 73.4)                  # окно экрана x0,x1,v0,v1
NX, NZ, NXS, NZS = 3.4, 10.3, 3.3, 9.5                                # вырез заднего угла у зазора между панелями

# наружная боковина (правая у валидатора, левая у сервисной): сзади уступ (низ короче верха), низ опущен ниже лица на 18 мм —
# v5_door_bolts_display (правый бок) и v5_top_view (левый бок), расхождение между фото 3–5 мм. Толщина стенки 3 мм.
# Низ на всю ширину — скос от нижнего ребра лица назад вниз (safe_open_bag крупно, v5_safe_open_door_bolts); до 24.12 скошены были только боковины.
T3 = 3.0
SB, ZB, ZE = -17.0, 41.8, 55.8                                     # низ скоса; задний край низа — перед самой рамкой сейфа
SKIRT = [(SB, ZB), (SB, 59.8), (-12, 69.8), (-4, 72.8)]        # (y, z) низ боковины от лица назад
N1, N2 = (44, 72.8), (68, D)                                  # уступ
ZC = D - NZ                                                 # вырез у зазора: задняя кромка ближе на NZ
YC = N1[0] + (ZC - N1[1]) * (N2[0] - N1[0]) / (N2[1] - N1[1])
X0V = 2.5                                                   # левая кромка панели валидатора: зазор между панелями шире на 2 мм (видео 2 и 4,5 с)
GAPV = dict(gx=X0V, g1=(60, 60), gq=(0, 58.8), yc=90)       # боковина валидатора у зазора срезана выше и глубже наружной (фото 2 крупно)
NOTCH = (31.5, 134.5, -1.6, 38.0)                            # x0, x1, потолок, задняя стенка — safe_open_bag крупно: 32–135 мм, стенка отвесно на 38–39 мм от лица
def shell(W, outer, top, gx=None, g1=None, gq=None, yc=None, NX=NX, ZC=ZC, notch=None):
    """Бока, низ и тыл панели. outer — x наружного бока (0 или W), top — верхний край тыла между боками (от внутреннего к наружному).
    Сзади снизу — сквозной вырез на всю ширину: ниже 44 мм панель кончается на 69 мм от лица, выше 68 мм — на всей глубине."""
    gx = W - outer if gx is None else gx; g1 = g1 or N1; gq = gq or (0, 72.8); YC = yc or globals()["YC"]; d = 1 if outer == 0 else -1            # gx — бок у зазора; d — направление внутрь от наружного бока
    xi = outer + d * T3; gn = gx - d * NX
    o = lambda p: (outer, p[0], p[1]); i = lambda p: (xi, p[0], p[1]); a0 = (0, 0); q = (0, 72.8)
    mid = [] if notch is None else [(notch[2], ZB * notch[2] / SB), (SB * notch[3] / ZB, notch[3])]   # швы разбиения скоса у выемки: на боковинах — точки на том же ребре
    f = [[o(a0)] + [o(p) for p in mid + SKIRT] + [o(N1), o(N2), (outer, H, D), (outer, H, SZ), (outer, B, 0)],
         [i((SB, ZE))] + [i(p) for p in SKIRT[1:]] + [i(q)]]
    for u, v in zip(SKIRT[1:], SKIRT[2:]): f.append([o(u), o(v), i(v), i(u)])
    g = lambda p: (gx, p[0], p[1])
    if notch is None: f.append([o(a0), o(SKIRT[0]), g(SKIRT[0]), g(a0)])                         # скос низа
    else:                                                                                       # в скосе — выемка под пальцы: ровный потолок, отвесная задняя стенка
        x0, x1, yn, zn = notch; bz = lambda y: ZB * y / SB; by = lambda z: SB * z / ZB
        h = [(x0, yn, bz(yn)), (x1, yn, bz(yn)), (x1, by(zn), zn), (x0, by(zn), zn)]
        l, r = (g, o) if gx < outer else (o, g); m0, m1 = mid
        f += [[l(m0), l(a0), r(a0), r(m0), h[1], h[0]], [l(m0), h[0], h[3], l(m1)], [h[1], r(m0), r(m1), h[2]], [l(m1), h[3], h[2], r(m1), r(SKIRT[0]), l(SKIRT[0])]]
        r0, r1 = (x0, yn, zn), (x1, yn, zn); p0, p1, p2, p3 = (x0, yn, bz(yn)), (x1, yn, bz(yn)), (x1, by(zn), zn), (x0, by(zn), zn)
        f += [[p0, p1, r1, r0], [r0, r1, p2, p3], [p0, r0, p3], [p1, p2, r1]]
    f.append([o(SKIRT[0]), o(SKIRT[1]), i(SKIRT[1]), i((SB, ZE)), g((SB, ZE)), g(SKIRT[0])])     # низ
    f.append([i((SB, ZE)), i(q), (gx,)+gq, g((SB, ZE))])                                        # сзади (hollow.py снимает)
    f.append([o(SKIRT[-1]), o(N1), (gx,)+g1, (gx,)+gq, i(q), i(SKIRT[-1])])                     # тыл нижней части
    f.append([o(N1), o(N2), (gn,)+N2, (gn, YC, ZC), (gx, YC, ZC), (gx,)+g1])                   # наклон уступа
    f.append([(gn,)+N2, o(N2), (outer, H, D)] + top[::-1] + [(gn, H, D)])                      # тыл верхней части
    f.append([(gx, 0, 0)] + [g(p) for p in mid] + [g(SKIRT[0]), g((SB, ZE)), (gx,)+gq, (gx,)+g1, (gx, YC, ZC), (gx, H, ZC), (gx, H, SZ), (gx, B, 0)])
    f.append([(gx, YC, ZC), (gn, YC, ZC), (gn, H, ZC), (gx, H, ZC)]); f.append([(gn, YC, ZC), (gn,)+N2, (gn, H, D), (gn, H, ZC)])
    return f

def validator():
    f = []
    a = f.append
    P = lambda s, h, y, z: (CU + s * h, y, z)
    # пояс с вырезом кармана
    a([(X0V,0,0),(X0V,B,0),P(-1,OP,B,0),P(-1,FL,LIP,0),P(1,FL,LIP,0),P(1,OP,B,0),(WV,B,0),(WV,0,0)])
    # скос слева от кармана и справа (с окном экрана)
    a([(X0V,B,0),(X0V,H,SZ),P(-1,HH,H,SZ),P(-1,HH,KY,KZ),P(-1,cw(SY),SY,FZ),P(-1,OP,SY,FZ),P(-1,OP,B,0)])
    x0,x1,v0,v1 = LCD; h = [S(x0,v0),S(x1,v0),S(x1,v1),S(x0,v1)]
    o0,o1 = P(1,OP,B,0),(WV,B,0); o2,o3 = (WV,H,SZ),P(1,HH,H,SZ)
    a([o0,h[0],h[1],o1]); a([o1,h[1],h[2],o2]); a([o2,h[2],h[3],o3])
    a([o3,h[3],h[0],o0,P(1,OP,SY,FZ),P(1,cw(SY),SY,FZ),P(1,HH,KY,KZ)])
    n = np.array([0, SZ, -(H-B)]) / SL * -2.5     # экран утоплен на 2,5 мм
    g = [tuple(np.array(p)+n) for p in h]
    for i in range(4): a([h[i],g[i],g[(i+1)%4],h[(i+1)%4]])
    a([g[0],g[3],g[2],g[1]])
    # карман
    a([P(-1,FL,LIP,0),P(-1,FL,FY,FZ),P(-1,CB,FY,FZ),P(1,CB,FY,FZ),P(1,FL,FY,FZ),P(1,FL,LIP,0)])
    for s in (-1,1):
        a([P(s,FL,LIP,0),P(s,OP,B,0),P(s,OP,SY,FZ),P(s,FL,FY,FZ)])
        a([P(s,FL,FY,FZ),P(s,OP,SY,FZ),P(s,cw(SY),SY,FZ),P(s,CB,FY,FZ)])
        a([P(s,CB,FY,FZ),P(s,cw(SY),SY,FZ),P(s,HH,KY,KZ),P(s,HH,KY,D),P(s,CB,FY,D)])
        a([P(s,HH,KY,KZ),P(s,HH,H,SZ),P(s,HH,H,D),P(s,HH,KY,D)])
    a([P(-1,CB,FY,FZ),P(-1,CB,FY,D),P(1,CB,FY,D),P(1,CB,FY,FZ)])
    # верх, бока, низ, тыл
    a([(X0V,H,SZ),(X0V,H,D-NZ),(X0V+NX,H,D-NZ),(X0V+NX,H,D),P(-1,HH,H,D),P(-1,HH,H,SZ)])
    a([P(1,HH,H,SZ),P(1,HH,H,D),(WV,H,D),(WV,H,SZ)])
    f.extend(shell(WV, WV, [P(-1,HH,H,D),P(-1,HH,KY,D),P(-1,CB,FY,D),P(1,CB,FY,D),P(1,HH,KY,D),P(1,HH,H,D)], notch=NOTCH, **GAPV))
    return f

def handle():
    """Рукоятка крышки валидатора: верх и скос вровень с панелью, под нижней кромкой грань уходит назад вниз к щели."""
    f = []; a = f.append; G = 0.5; zb, yb = D - 0.8, 77.0
    P = lambda s, y, z: (CU + s * (cw(y) - G), y, z)
    a([P(-1,H,SZ),P(1,H,SZ),P(1,KY,KZ),P(-1,KY,KZ)]); a([P(-1,KY,KZ),P(1,KY,KZ),P(1,yb,zb),P(-1,yb,zb)])
    a([P(-1,H,SZ),P(-1,H,zb),P(1,H,zb),P(1,H,SZ)])
    for s in (-1,1):
        a([P(s,H,SZ),P(s,KY,KZ),P(s,KY,zb),P(s,H,zb)]); a([P(s,KY,KZ),P(s,yb,zb),P(s,KY,zb)])
    a([P(-1,H,zb),P(-1,KY,zb),P(-1,yb,zb),P(1,yb,zb),P(1,KY,zb),P(1,H,zb)])
    return f

def service():
    W = WS; t = T3; NX, NZ = NXS, NZS
    return [[(0,0,0),(0,B,0),(W,B,0),(W,0,0)], [(0,B,0),(0,H,SZ),(W,H,SZ),(W,B,0)],
        [(0,H,SZ),(0,H,D),(W-NX,H,D),(W-NX,H,D-NZ),(W,H,D-NZ),(W,H,SZ)]] + shell(W, 0, [], NX=NX, ZC=D - NZ, yc=N1[0] + (D - NZ - N1[1]) * (N2[0] - N1[0]) / (N2[1] - N1[1]))

PX0, PX1, PY0, PY1, PZ, PZT = 25.7, 111.4, 2.9, 87.1, -18.2, -4.6   # корпус принтера: лицо наклонено (низ впереди на 18 мм, верх на 4,6);
PDR, PYR, PZR = 0.081, 90.2, 36.0                 # корпус литой: к панели расширяется на 3 мм с каждой стороны, верх к ней поднимается (receipt и pax, 24.12)
def printer():
    a, b = PX0, PX1; L = np.hypot(PY1 - PY0, PZT - PZ); ny, nz = -(PZT - PZ) / L, (PY1 - PY0) / L
    def c(s, y, z): d = PDR * (ny * (y - PY0) + nz * (z - PZ)); return (a - d if s < 0 else b + d, y, z)
    p, q, r, t = (PY0, PZ), (PY1, PZT), (PYR, PZR), (PY0, PZR)
    return [[c(-1,*p),c(-1,*q),c(1,*q),c(1,*p)], [c(-1,*q),c(-1,*r),c(1,*r),c(1,*q)], [c(-1,*p),c(1,*p),c(1,*t),c(-1,*t)],
        [c(-1,*p),c(-1,*t),c(-1,*r),c(-1,*q)], [c(1,*p),c(1,*q),c(1,*r),c(1,*t)], [c(-1,*t),c(1,*t),c(1,*r),c(-1,*r)]]
