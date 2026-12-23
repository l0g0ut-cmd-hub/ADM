#!/usr/bin/env python3
"""Лицевые панели АДМ v5 — цельные детали. Все размеры сняты с фото v5 с клавиатурой (совместное решение по 4 снимкам:
v5_front_printer_pax, v5_front_printer_receipt, v5_door_bolts_display и вид сверху 21.12; масштаб — ширина головы 500 мм).
Координаты, мм: x — вправо от левой кромки панели, y — вверх от низа панели, z — назад от лица пояса."""
import numpy as np
H, B, SZ, D = 119.3, 69.4, 74.0, 104.3          # высота, пояс, глубина скоса, глубина панели
WV, WS = 257.0, 240.0                             # ширина панели валидатора и сервисной
SL = float(np.hypot(SZ, H - B))
def S(x, v):                                      # точка на скосе: v — мм по склону от верха пояса
    return (x, B + v * (H - B) / SL, v * SZ / SL)
CU, OP, FL = 80.0, 70.0, 61.6                     # ось кармана; полуширина проёма и дна
LIP, FZ, FY = 43.7, 42.6, 72.6                    # губа; задняя кромка дна
SY = B + FZ * (H - B) / SZ                        # верх плеча — на скосе, прямо над задней кромкой дна
HH, HV = 50.0, 73.9                               # полуширина рукоятки; нижняя кромка её скоса (мм по склону)
KY, KZ = S(0, HV)[1:]
CB = 37.5                                         # полуширина канала внизу
def cw(y): return HH - (KY - y) * (HH - CB) / (KY - FY) if y < KY else HH
LCD = (166.3, 238.3, 32.3, 69.7)                  # окно экрана x0,x1,v0,v1
NX, NZ = 3.4, 11.0                                # вырез заднего угла у зазора между панелями

def validator():
    f = []
    a = f.append
    P = lambda s, h, y, z: (CU + s * h, y, z)
    # пояс с вырезом кармана
    a([(0,0,0),(0,B,0),P(-1,OP,B,0),P(-1,FL,LIP,0),P(1,FL,LIP,0),P(1,OP,B,0),(WV,B,0),(WV,0,0)])
    # скос слева от кармана и справа (с окном экрана)
    a([(0,B,0),(0,H,SZ),P(-1,HH,H,SZ),P(-1,HH,KY,KZ),P(-1,cw(SY),SY,FZ),P(-1,OP,SY,FZ),P(-1,OP,B,0)])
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
    a([(0,H,SZ),(0,H,D-NZ),(NX,H,D-NZ),(NX,H,D),P(-1,HH,H,D),P(-1,HH,H,SZ)])
    a([P(1,HH,H,SZ),P(1,HH,H,D),(WV,H,D),(WV,H,SZ)])
    a([(0,0,0),(0,0,D-NZ),(0,H,D-NZ),(0,H,SZ),(0,B,0)])
    a([(0,0,D-NZ),(NX,0,D-NZ),(NX,H,D-NZ),(0,H,D-NZ)]); a([(NX,0,D-NZ),(NX,0,D),(NX,H,D),(NX,H,D-NZ)])
    a([(WV,0,0),(WV,B,0),(WV,H,SZ),(WV,H,D),(WV,0,D)])
    a([(0,0,0),(WV,0,0),(WV,0,D),(NX,0,D),(NX,0,D-NZ),(0,0,D-NZ)])
    a([(NX,0,D),(WV,0,D),(WV,H,D),P(1,HH,H,D),P(1,HH,KY,D),P(1,CB,FY,D),P(-1,CB,FY,D),P(-1,HH,KY,D),P(-1,HH,H,D),(NX,H,D)])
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
    W = WS
    return [[(0,0,0),(0,B,0),(W,B,0),(W,0,0)], [(0,B,0),(0,H,SZ),(W,H,SZ),(W,B,0)],
        [(0,H,SZ),(0,H,D),(W-NX,H,D),(W-NX,H,D-NZ),(W,H,D-NZ),(W,H,SZ)],
        [(0,0,0),(0,0,D),(0,H,D),(0,H,SZ),(0,B,0)], [(W,0,0),(W,B,0),(W,H,SZ),(W,H,D-NZ),(W,0,D-NZ)],
        [(W,0,D-NZ),(W,H,D-NZ),(W-NX,H,D-NZ),(W-NX,0,D-NZ)], [(W-NX,0,D-NZ),(W-NX,H,D-NZ),(W-NX,H,D),(W-NX,0,D)],
        [(0,0,0),(W,0,0),(W,0,D-NZ),(W-NX,0,D-NZ),(W-NX,0,D),(0,0,D)], [(0,0,D),(W-NX,0,D),(W-NX,H,D),(0,H,D)]]

PX0, PX1, PY0, PY1, PZ = 22.2, 109.0, -2.0, 89.4, -10.6   # корпус принтера
def printer():
    zt = (PY1 - B) * SZ / (H - B) + 3
    c = lambda x,y,z: (x,y,z); a,b,p,q = PX0,PX1,PY0,PY1
    return [[c(a,p,PZ),c(a,q,PZ),c(b,q,PZ),c(b,p,PZ)],[c(a,q,PZ),c(a,q,zt),c(b,q,zt),c(b,q,PZ)],[c(a,p,PZ),c(b,p,PZ),c(b,p,zt),c(a,p,zt)],
        [c(a,p,PZ),c(a,p,zt),c(a,q,zt),c(a,q,PZ)],[c(b,p,PZ),c(b,q,PZ),c(b,q,zt),c(b,p,zt)],[c(a,p,zt),c(b,p,zt),c(b,q,zt),c(a,q,zt)]]
