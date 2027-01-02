#!/usr/bin/env python3
# Видеоинструкция «ПНР АДМ с терминалом Ingenico (ГПБ)»: планы строго по пунктам документа.
# pnr.py [папка] — пишет по сценарию на каждый план: NN.film и NN.film.path. Координаты мировые, метры; АДМ: лицо z 0,19, верх 0,68, пол 0.
import os, re, sys, subprocess, math
D = os.path.dirname(os.path.abspath(__file__)); OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(D, 'pnr'); os.makedirs(OUT, exist_ok=True)

LIGHT = '''0 ambient 0.98
0 light CeilingLight 0.85
0 spot Key -1.35 2.85 -1.50  0.10 0.40 0.45  9 118 1.30  1.0 0.955 0.88  0.8
0 shadow 9 1
0 vis XmasTree 0
0 vis SpareBag 0'''
# состояние «новая АДМ»: ничего не подключено, всё в сейфе
NEW = '''0 do ups PowerOff
0 col Led0 0.03 0.07 0.04 0
0 col Led1 0.10 0.07 0.03 0
0 col Led2 0.10 0.03 0.03 0
0 ring open 0.01
0 force safe_door open 0.01
0.03 force safe_door close 0.01
0.02 ring open 0.01
0 force bag remove 0.01
0 vis bag 0
0 vis fp_side1 0
0 vis fp_side2 0
0 vis PowerCable 0
0 term off
0 col PrnLed 0.03 0.07 0.04 0
0 vis fp_plug220 0
0 vis fp_c13 0
0 vis LanCable 0
0 vis fp_rj45w 0
0 vis fp_rj45a 0
0 vis TerminalCable 0
0 vis EngineerCard 0
0 by UZO_Lever 0 -0.010 0 0 0 0 0.01
0 by UZO_LeverSlot 0 -0.010 0 0 0 0 0.01'''
BOX1, BOX2, TBOX = '0.0620 0.1574 0.470 0 -2.5 0', '0.0420 0.0394 0.482 0 2 0', '0.0700 0.2756 0.440 0 2.5 0'      # стопка: снизу вторая коробка, на ней первая, сверху терминал
RING26 = '0.04 ring 33 0.01'       # дверь закрыта, болт вкручен
# Поворот ключа на 78° с учётом наклона кольца на 12°: стяжка проходит через один край кольца.
INSAFE = f'''0 put fp_box1 {BOX1}
0 put fp_box2 {BOX2}
0 vis terminal 0
0 put fp_tbox {TBOX}
0 put fp_coil -0.1500 0.1290 0.430 0 0 74
0 put fp_key -0.05235 0.4371 0.3750 78 -90 0'''
AWAY = '''0 vis fp_coil 0
0 vis fp_key 0
0 vis fp_tie 0
0 vis fp_box1 0
0 vis fp_box2 0
0 vis fp_tbox 0'''
FLOOR = ''
S = []
def shot(name, dur, setup, cues, cams, sm=0.30): S.append((name, dur, setup, cues, cams, sm))

# ------------------------------------------------------------------ Осмотр
shot('01_osmotr_seif', 7.0, [NEW, INSAFE, RING26], '', '''
0   -1.02 0.98 -0.80  0.00 0.35 0.42 37
2.4 -0.45 0.86 -1.22  0.00 0.35 0.42 37
4.8  0.45 0.84 -1.20  0.00 0.35 0.42 37
7.0  1.00 0.92 -0.72  0.02 0.35 0.44 37''', 0.5)
shot('02_rozetki', 4.5, [NEW, INSAFE, RING26], '', '''
0   0.98 0.62 0.52  0.535 0.325 1.33 33
4.5 0.70 0.47 0.74  0.535 0.322 1.33 31''', 0.4)
# ------------------------------------------------------------------ Распаковка, подключение, включение
shot('03_dver_seifa', 7.4, [NEW, INSAFE, RING26], '''
0.5 bail open 0.5
1.2 ring open 1.1
2.6 bail close 0.4
2.7 force safe_door open 2.6''', '''
0   0.26 0.50 -0.46  0.050 0.290 0.250 34
2.0 0.28 0.54 -0.54  0.040 0.290 0.250 35
4.4 0.36 0.70 -1.02  0.00 0.29 0.34 37
7.4 0.20 0.56 -0.76  0.01 0.26 0.40 37''', 0.45)
FB2, FB1 = '0.470 0.0 -0.120 0 10 0', '0.470 0.1182 -0.125 0 6 0'     # коробки на полу справа, одна на другой
shot('04_dostaem', 20.2, [NEW, INSAFE, '0.06 force safe_door open 0.01'], f'''
0.4 go fp_tbox 0.070 0.2900 0.100 0 2 0 1.0
1.4 go fp_tbox 0.900 0.0010 -0.260 0 -14 0 1.4
2.2 go fp_box1 0.050 0.1700 0.060 0 -1 0 1.0
2.6 go fp_box2 0.040 0.0520 0.200 0 1 0 0.9
3.3 go fp_box1 0.470 0.3000 -0.100 0 6 0 1.0
3.5 go fp_box2 0.040 0.0520 -0.060 0 2 0 0.8
4.3 go fp_box2 {FB2} 1.0
5.4 go fp_box1 {FB1} 0.8
5.6 go fp_coil -0.080 0.1600 0.080 0 0 40 0.9
6.5 go fp_coil 0.130 0.0040 -0.420 0 -20 0 1.2
8.0 by fp_tflap 0 0 0 108 0 0 0.9
7.8 put terminal 0.900 0.0140 -0.260 0 -14 0
7.85 vis terminal 1
8.40 paper keys 0 0.01
9.0 go terminal 0.900 0.2300 -0.300 0 -10 0 1.0
10.0 go terminal 0.700 0.4200 -0.420 -34 -14 0 0.9
16.6 vis fp_tie 0
16.6 go fp_key -0.010 0.4300 0.180 60 -110 0 0.8
17.5 go fp_key 0.050 0.4550 -0.120 10 -70 0 1.2''', '''
0   0.62 0.88 -1.24  0.16 0.27 0.12 39
4.4 0.86 0.92 -1.30  0.36 0.24 0.02 39
7.2 0.94 0.94 -1.34  0.44 0.20 -0.08 39
8.6 1.18 0.86 -1.10  0.84 0.12 -0.24 34
10.9 1.10 0.88 -1.12  0.74 0.30 -0.32 34
12.4 0.86 0.76 -0.80  0.715 0.475 -0.345 27
14.7 0.85 0.75 -0.78  0.715 0.480 -0.340 24
15.0 0.85 0.75 -0.78  0.715 0.480 -0.340 24
16.1 0.16 0.58 -0.30  0.00 0.430 0.330 33
17.4 0.15 0.57 -0.32  0.00 0.430 0.280 31
20.2 0.16 0.60 -0.46  0.03 0.450 0.00 30''', 0.45)
shot('05_servisnaya_zona', 9.0, [NEW, AWAY, '0 vis fp_key 1\n0.06 force safe_door open 0.01\n0 put fp_key -0.0899 0.5960 0.090 0 0 0\n0 vis terminal 0'], '''
0.3 go fp_key -0.0899 0.5960 0.1985 0 0 0 1.2
2.0 go fp_key -0.0899 0.5960 0.1995 0 0 0 0.45
2.0 by KeyCylinder 0 0 0.0010 0 0 0 0.45
2.0 by KeyFace 0 0 0.0010 0 0 0 0.45
2.0 by KeyNumber 0 0 0.0010 0 0 0 0.45
2.9 screw fp_key z 0 -90 0.9
2.9 by KeyFace 0 0 0 0 -90 0 0.9
2.9 by KeyNumber 0 0 0 0 0 -90 0.9
4.2 parent fp_key service_drawer
4.25 do service_drawer Unlock
4.3 force service_drawer open 2.4''', '''
0   0.045 0.735 -0.13  -0.088 0.597 0.200 29
2.0 -0.010 0.690 0.000  -0.089 0.597 0.200 24
4.1 -0.014 0.686 0.010  -0.089 0.597 0.200 23
6.6 0.46 1.12 -1.22  -0.02 0.52 0.06 37
9.0 0.40 1.18 -1.20  -0.02 0.52 0.08 36''', 0.4)
TERM = '0 vis terminal 1\n0 vis TerminalCable 1'
KP = '0.05 paper keys 0 0.01'          # чек с ключами торчит из терминала с самого начала
MB = '0 vis TerminalCable 0\n0 put terminal 0.065 0.800 0.420 -63 -13 180\n0.05 by mb_l1 0 0 0 -22 0 0 0.01\n0.05 by mb_l2 0 0 0 -22 0 0 0.01\n0.05 by mb_l3 0 0 0 -22 0 0 0.01\n0.05 by mb_l4 0 0 0 -28 0 0 0.01\n0.05 by fp_mb4 0 2.930 0.090 0 0 0 0.01'
shot('06a_provoda_terminala', 13.0, [KP, NEW, AWAY, '0 force service_drawer open 0.01', TERM, MB, '0 spot Fill 0.42 1.22 -0.02  0.07 0.82 0.44  1.7 30 1.4  1.0 0.98 0.95  0'], """
0.8 by ict_topcover 0 -0.0361 0.0102 -25 0 0 0.8
1.65 by ict_topcover 0.02 -0.150 0.020 -10 0 0 0.7
2.4 vis ict_topcover 0
2.3 by fp_mb4 0 0.062 -0.090 0 0 0 1.2
3.6 by fp_mb4 0 0.008 0 0 0 0 0.45
4.7 by mb_l1 0 0 0 22 0 0 0.55
5.8 by mb_l2 0 0 0 22 0 0 0.55
6.9 by mb_l3 0 0 0 22 0 0 0.55
8.0 by mb_l4 0 0 0 28 0 0 0.55
9.6 vis ict_topcover 1
9.7 by ict_topcover -0.02 0.150 -0.020 10 0 0 0.9
10.7 by ict_topcover 0 0.0361 -0.0102 25 0 0 0.7
10.85 by fp_mb4 0 0.0064 0 0 0 0 0.35""", """
0   0.120 0.940 0.130  0.070 0.800 0.430 34
2.2 0.115 0.930 0.150  0.072 0.812 0.440 30
4.2 0.108 0.930 0.205  0.070 0.832 0.446 28
9.0 0.104 0.924 0.212  0.071 0.826 0.445 26
13  0.120 0.940 0.150  0.072 0.808 0.436 30""", 0.3)
shot('06b_terminal_na_adm', 4.6, [KP, NEW, AWAY, '0 force service_drawer open 0.01', TERM], '', '''
0   0.46 0.90 0.60  0.190 0.672 0.660 26
2.4 0.42 0.95 0.48  0.150 0.690 0.660 30
4.6 0.40 0.97 0.44  0.140 0.695 0.655 31''', 0.4)
C1 = '0 vis PowerCable 1\n0 vis fp_plug220 1\n0 vis fp_c13 1'
C2 = '0 vis LanCable 1\n0 vis fp_rj45w 1\n0 vis fp_rj45a 1'
shot('07a_220_rozetka', 3.4, [KP, NEW, AWAY, TERM, C1, '0 by PowerCable 0 0 -0.075 0 0 0 0.01\n0 by fp_plug220 0 0 -0.075 0 0 0 0.01'], '''
0.5 by PowerCable 0 0 0.075 0 0 0 1.4
0.5 by fp_plug220 0 0 0.075 0 0 0 1.4''', '''
0   0.74 0.50 0.98  0.45 0.315 1.28 32
3.4 0.70 0.46 1.02  0.45 0.312 1.30 30''', 0.4)
shot('07b_220_adm', 3.6, [KP, NEW, AWAY, TERM, C1, '0 by PowerCable 0 0 0.060 0 0 0 0.01\n0 by fp_c13 0 0 0.060 0 0 0 0.01', '0 spot Fill 0.95 1.00 0.62  0.215 0.59 0.50  2.2 46 1.5  1.0 0.98 0.95  0'], '''
0.5 by PowerCable 0 0 -0.060 0 0 0 1.4
0.5 by fp_c13 0 0 -0.060 0 0 0 1.4''', '''
0   0.60 0.80 0.74  0.215 0.595 0.50 30
3.6 0.55 0.77 0.72  0.212 0.597 0.48 28''', 0.4)
shot('08a_lan_rozetka', 3.4, [KP, NEW, AWAY, TERM, C1, C2, '0 by LanCable 0 0 -0.055 0 0 0 0.01\n0 by fp_rj45w 0 0 -0.055 0 0 0 0.01'], '''
0.5 by LanCable 0 0 0.055 0 0 0 1.3
0.5 by fp_rj45w 0 0 0.055 0 0 0 1.3''', '''
0   0.80 0.44 1.02  0.61 0.315 1.28 28
3.4 0.77 0.42 1.05  0.612 0.316 1.29 26''', 0.4)
shot('08b_lan_adm', 3.6, [KP, NEW, AWAY, TERM, C1, C2, '0 by LanCable 0 -0.055 0 0 0 0 0.01\n0 by fp_rj45a 0 -0.055 0 0 0 0 0.01', '0 spot Fill 0.80 0.80 0.00  0.275 0.44 0.62  2.2 40 1.3  1.0 0.98 0.95  0'], '''
0.5 by LanCable 0 0.055 0 0 0 0 1.3
0.5 by fp_rj45a 0 0.055 0 0 0 0 1.3''', '''
0   0.50 0.50 0.02  0.290 0.430 0.62 27
3.6 0.47 0.49 0.05  0.290 0.434 0.62 25''', 0.4)
PLUGGED = [NEW, AWAY, TERM, C1, C2]
shot('09_uzo', 3.4, PLUGGED + [KP, '0 force validator_drawer open 0.01'], '''
0.8 by UZO_Lever 0 0.010 0 0 0 0 0.55
0.8 by UZO_LeverSlot 0 0.010 0 0 0 0 0.55''', '''
0   0.36 0.74 -0.08  0.222 0.606 0.27 26
3.4 0.33 0.71 -0.03  0.222 0.606 0.27 25''', 0.4)
UZON = '0.02 by UZO_Lever 0 0.010 0 0 0 0 0.01\n0.02 by UZO_LeverSlot 0 0.010 0 0 0 0 0.01'
shot('10_ibp_vkl', 5.0, PLUGGED + [KP, UZON, '0 force service_drawer open 0.01'], '''
0.9 press PowerButton 0 -0.0022 0 0.35
1.25 do ups PowerOn
1.3 col Led1 1.0 0.62 0.25 1.6
1.9 col Led0 0.20 1.0 0.40 1.6''', '''
0   -0.02 0.86 -0.20  -0.140 0.655 0.055 28
2.8 -0.08 0.81 -0.13  -0.153 0.660 0.062 21
5.0 -0.08 0.80 -0.12  -0.153 0.660 0.062 20''', 0.4)

ON = [NEW.replace('0 term off\n0 col PrnLed 0.03 0.07 0.04 0\n', '').replace('0 do ups PowerOff\n0 col Led0 0.03 0.07 0.04 0\n0 col Led1 0.10 0.07 0.03 0\n', ''), AWAY, TERM, C1, C2, UZON]
def typ(t, field, text, step=0.13): return ''.join(f'{t + i * step:.2f} maiset {field} {text[:i + 1]}\n' for i in range(len(text)))
def mv(t0, t1, x0, y0, x1, y1): return f'{t0:.2f} cursor {x0} {y0}\n{t1:.2f} cursor {x1} {y1}\n'
class Mouse:                      # указатель: go(время прихода, x, y) и нажатие; держит точку между движениями
    def __init__(s, x, y): s.x, s.y, s.o = x, y, [f'0 cursor {x} {y}']
    def go(s, t, x, y, move=0.55, click=True):
        s.o.append(f'{t - move:.2f} cursor {s.x} {s.y}'); s.o.append(f'{t:.2f} cursor {x} {y}'); s.x, s.y = x, y
        if click: s.o.append(f'{t + 0.18:.2f} click')
    def text(s): return '\n'.join(s.o) + '\n'
SC = '0 force service_drawer open 0.01\n0.3 usb 1\n0 mai'
GPB = '0.05 maiset _running true\n0.05 maiset _cmd Scenario\n0.05 maiset _sel 10'
CAMW = "-0.952 0.995 0.748  -0.879 0.876 1.088"      # экран ноутбука во весь кадр
def camz(fov, px, py):                       # камера напротив точки окна MAI (логические 924×520), угол fov
    c, t = (-0.952, 0.995, 0.748), (-0.879, 0.876, 1.088); f = [t[i] - c[i] for i in range(3)]; n = math.sqrt(sum(v * v for v in f)); f = [v / n for v in f]
    r = (f[2], 0, -f[0]); q = math.hypot(r[0], r[2]); r = [v / q for v in r]; u = (f[1] * r[2] - f[2] * r[1], f[2] * r[0] - f[0] * r[2], f[0] * r[1] - f[1] * r[0]); k = 0.000335; a, b = (px - 462) * k, (260 - py) * k
    d = [r[i] * a + u[i] * b for i in range(3)]; return ' '.join(f'{c[i] + d[i]:.4f}' for i in range(3)) + '  ' + ' '.join(f'{t[i] + d[i]:.4f}' for i in range(3)) + f' {fov}'
shot('11a_usb_noutbuk', 4.6, ON + [KP, '0 force service_drawer open 0.01', '0.3 usb 1\n0.4 by USB_Line 0.0587 0 -0.0125 0 0 0 0.01'], '0.9 by USB_Line -0.0587 0 0.0125 0 0 0 1.4\n', """
0   -0.590 0.945 0.640  -0.722 0.757 0.868 28
2.6 -0.600 0.925 0.665  -0.738 0.757 0.872 21
4.6 -0.602 0.922 0.668  -0.740 0.757 0.873 20""", 0.4)
shot('11b_usb', 6.0, ON + [KP, '0.06 force safe_door open 0.01', '0 force service_drawer open 0.01', '0.3 usb 1\n0.4 by USB_Line -0.020 0.100 -0.022 0 0 0 0.01'], """
0.6 by USB_Line 0.020 -0.100 0 0 0 0 1.1
1.9 by USB_Line 0 0 0.022 0 0 0 0.6""", """
0   -0.60 1.04 -0.46  -0.230 0.640 -0.020 34
2.6 -0.46 0.93 -0.31  -0.255 0.674 -0.050 22
6.0 -0.45 0.92 -0.30  -0.255 0.675 -0.045 19""", 0.4)
m = Mouse(420, 330); m.go(1.0, 46, 296); m.go(3.6, 38, 32); m.go(4.7, 60, 52); m.go(6.0, 480, 243); m.go(7.6, 300, 485, 0.9); m.go(9.0, 47, 268); m.go(12.2, 605, 360, 0.9); m.go(14.6, 505, 323, 0.7)
shot('12_mai_scenariy', 16.0, ON + [SC], m.text(), f"""
0    -0.975 1.020 0.690  -0.879 0.876 1.088  36
3    {CAMW} 30.5
9.6  {CAMW} 30
11.2 {camz(23, 480, 300)}
16   {camz(23, 480, 300)}""", 0.4)
m = Mouse(505, 323); m.go(0.9, 420, 362); t = m.text() + typ(1.4, '_sn1', '123456'); m.o = []; m.go(3.4, 420, 418); t += m.text() + typ(3.9, '_sn2', '123456'); m.o = []; m.go(6.2, 603, 470, 0.7); t += m.text()
shot('13_seriynyy_nomer', 7.6, ON + [SC, GPB, '0.1 maiset _ask 1'], t, f"""
0    {camz(25.5, 480, 300)}
7.6  {camz(25, 480, 300)}""", 0.4)
m = Mouse(603, 470); m.go(0.9, 380, 204); t = m.text() + typ(1.5, '_arcus', '5B7E', 0.42).replace('\n1.92', '\n1.51 maiset _arcOpen true\n1.92', 1); m.o = []; m.go(4.4, 300, 225, 0.8); m.go(6.0, 720, 237, 0.8); t += m.text()
shot('14a_chek_09', 6.0, ON + ['0.05 paper keys 0 0.01'], '2.3 scale fp_row 1.25 1 1.6 0.01\n2.5 putat fp_row TermPaper -0.0055 0.0762 0.0839 -65.0 0 0\n2.5 scale fp_row 1 1 1 0.5\n', """
0   0.150 1.030 0.350  0.126 0.752 0.660 30
2.0 0.140 1.000 0.440  0.122 0.785 0.720 17
6.0 0.140 0.998 0.443  0.122 0.784 0.720 15""", 0.4)
shot('14b_arkus', 7.4, ON + [SC, GPB, '0.1 maiset _ask 2'], t, f"""
0    {camz(25.5, 480, 262)}
7.4  {camz(25, 480, 262)}""", 0.4)
m = Mouse(720, 237); t = ''; T0 = 0.8
for y, f, v in ((229, '_tf1', '192.168.1.50'), (277, '_tf2', '255.255.255.0'), (325, '_tf3', '192.168.1.1'), (373, '_tf4', '0.0.0.0'), (421, '_tf5', '0.0.0.0')): m.go(T0, 330, y, 0.4); t += typ(T0 + 0.35, f, v, 0.085); T0 += 0.95 + 0.085 * len(v)
m.go(T0 + 0.5, 640, 470, 0.7); t += m.text()
shot('15_set', round(T0 + 1.6, 1), ON + [SC, GPB, '0.1 maiset _ask 3'], t, f"""
0    {camz(26.5, 480, 290)}
{T0 + 1.6:.1f}  {camz(26, 480, 290)}""", 0.4)
m = Mouse(640, 470); m.go(15.4, 560, 330, 1.0)
shot('16_uspeshno', 17.0, ON + [SC, GPB, '0.1 maicall FilmRun'], m.text(), f"""
0    {CAMW} 30.5
12.8 {CAMW} 30
14.4 {camz(22, 480, 290)}
17   {camz(22, 480, 290)}""", 0.4)


# ------------------------------------------------------------------ руки, отвёртка, указатель
def fdir(pitch, yaw): p, y = math.radians(pitch), math.radians(yaw); return (math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p))
def finger(t, x, y, z, pitch, yaw, back=0.07, hold=0.5, travel=0.002, come=0.6, roll=0):    # палец подходит, нажимает в точке x y z и отходит
    d = fdir(pitch, yaw); P = lambda k: ' '.join(f'{v:.4f}' for v in (x - d[0] * k, y - d[1] * k, z - d[2] * k)); e = f'{pitch} {yaw} {roll}'
    return f'{t - come - .02:.2f} put fp_finger {P(back)} {e}\n{t - come:.2f} go fp_finger {P(0)} {e} {come:.2f}\n{t:.2f} go fp_finger {P(-travel)} {e} 0.12\n{t + hold:.2f} go fp_finger {P(0.004)} {e} 0.15\n{t + hold + .16:.2f} go fp_finger {P(back)} {e} {come:.2f}\n{t + hold + .2 + come:.2f} go fp_finger {P(0.45)} {e} 0.5\n'
def mark(t, on, dy=0.004, s0=1.7, s1=1.0, n=3, per=0.55):                                  # кольцо стягивается к болту и пульсирует
    o = f'{t:.2f} putat fp_mark {on} 0 {dy} 0 0 0 0\n{t:.2f} scale fp_mark {s0 * 2.2:.2f} {s0 * 2.2:.2f} {s0 * 2.2:.2f} 0.01\n{t + .02:.2f} scale fp_mark {s1} {s1} {s1} 0.45\n'
    for i in range(n): a = t + .5 + i * per; o += f'{a:.2f} scale fp_mark {s1 * 1.22:.3f} {s1 * 1.22:.3f} {s1 * 1.22:.3f} {per / 2 - .02:.2f}\n{a + per / 2:.2f} scale fp_mark {s1} {s1} {s1} {per / 2 - .02:.2f}\n'
    return o
def keys(t, k, step=0.42): return ''.join(f'{t + i * step:.2f} tkey {c}\n' for i, c in enumerate(k))
PW = open('/home/claude/film/secret.txt').read().strip() if os.path.exists('/home/claude/film/secret.txt') else '000000'   # пароль меню терминала — не в репозитории
DOOR = '0.06 force safe_door open 0.01'
NOBAG = '0 force bag remove 0.01\n0 vis bag 0'
SVC = '0.2 do terminal AuthService'
OPENSD = '0 force service_drawer open 0.01'
TCAM = '0.148 0.968 0.412  0.127 0.724 0.634'
shot('17_usb_otklyuchit', 4.6, ON + [OPENSD, DOOR, '0.3 usb 1'], """
0.7 by USB_Line 0 0 -0.022 0 0 0 0.6
1.5 by USB_Line -0.080 0.330 0 0 0 0 1.5
3.6 usb 0""", """
0   -0.45 0.92 -0.30  -0.255 0.675 -0.045 19
4.6 -0.47 0.94 -0.32  -0.255 0.672 -0.050 24""", 0.4)
PBTN = (-0.1636, 0.6632, 0.0150)
IBP = """
0   0.03 0.86 -0.24  -0.140 0.655 0.040 28
2.6 0.00 0.83 -0.20  -0.150 0.658 0.020 24
%s  0.00 0.82 -0.19  -0.150 0.658 0.020 23"""
i10 = [k for k, q in enumerate(S) if q[0] == '10_ibp_vkl'][0]; S.pop(i10)
S.insert(i10, ('10_ibp_vkl', 5.6, PLUGGED + [UZON, OPENSD], finger(1.5, *PBTN, 58, 40, hold=0.35, travel=0.0022) + """
1.5 press PowerButton 0 -0.0022 0 0.35
1.9 do ups PowerOn
1.95 col Led1 1.0 0.62 0.25 1.6
2.5 col Led0 0.20 1.0 0.40 1.6""", IBP % 5.6, 0.4))
shot('18_perezagruzka', 8.4, ON + [OPENSD, DOOR], finger(1.4, *PBTN, 58, 40, hold=0.5, travel=0.0022) + finger(4.6, *PBTN, 58, 40, hold=0.35, travel=0.0022) + """
1.4 press PowerButton 0 -0.0022 0 0.5
1.95 col Led0 0.03 0.07 0.04 0
1.95 col Led1 0.10 0.07 0.03 0
1.95 do ups PowerOff
4.6 press PowerButton 0 -0.0022 0 0.35
5.0 do ups PowerOn
5.05 col Led1 1.0 0.62 0.25 1.6
5.6 col Led0 0.20 1.0 0.40 1.6""", IBP % 8.4, 0.4)
# ------------------------------------------------------------------ если чека с ключами нет
TERMON = ON + [OPENSD, DOOR]
def tshot(name, dur, st, cues, cam=TCAM, f=29): shot(name, dur, TERMON + st, cues, f'\n0 {cam} {f + 1}\n{dur} {cam} {f}', 0.4)
tshot('19a_tochka_zheltaya_F', 6.2, [], '0.90 tkey dot\n0.94 tkey Y\n4.0 tkey F\n')
tshot('19b_parol', 5.4, ['0 term cashpass'], keys(0.8, PW) + '4.0 tkey G\n')
tshot('19c_rabota_s_kassoy_net', 4.2, ['0 term cashpass'] + [l for l in keys(0.1, PW, 0.02).splitlines()] + ['0.4 tkey G'], '1.0 tkey f2\n2.2 tkey G\n')
tshot('19d_5_parol', 6.4, ['0 term cash 0'], '0.8 tkey 5\n' + keys(1.7, PW) + '4.9 tkey G\n')
shot('19e_cd_klyuchey', 8.4, TERMON + ['0 term cash 0', '0 term settings'], '0.8 tkey G\n1.5 tkey f2\n1.95 tkey f2\n2.4 tkey f2\n2.85 tkey f2\n3.5 tkey G\n3.9 paper keys 0 2.6\n', f"""
0 {TCAM} 30
3.4 {TCAM} 29
5.0 0.150 1.030 0.350  0.126 0.752 0.660 31
8.4 0.148 0.975 0.420  0.124 0.775 0.695 27""", 0.4)
shot('19f_klyuch_09', 5.0, TERMON + ['0 sheet chek keys 0.02 0.905 0.30 38 0 0'], '1.5 scale fp_row 1.25 1 1.6 0.01\n1.6 putat fp_row chek -0.0055 -0.0124 -0.0022 90 0 0\n1.6 scale fp_row 1 1 1 0.5\n', """
0   0.02 1.060 0.085  0.02 0.905 0.300 26
5.0 0.02 1.045 0.110  0.02 0.903 0.301 22""", 0.4)
tshot('19g_vernut_kassu', 17.6, ['0 term cash 0'], '0.80 tkey dot\n0.84 tkey Y\n3.6 tkey F\n' + keys(4.6, PW, 0.38) + '7.4 tkey G\n9.0 tkey G\n12.0 tkey f2\n13.2 tkey G\n')
# ------------------------------------------------------------------ вход в сервис
LCD = '0.168 0.836 0.072  0.194 0.650 0.243'
def lshot(name, dur, st, cues, cam=LCD, f=32, f2=31): shot(name, dur, st, cues, f'\n0 {cam} {f}\n{dur} {cam} {f2}', 0.4)
lshot('20a_punkt_servis', 6.2, ON + [DOOR, NOBAG], '1.15 sens sens_safe_door 1\n1.15 sens sens_lock 1\n1.15 sens sens_bag 1\n1.15 sens sens_bag_shutter 0\n1.2 key right\n1.9 key right\n2.6 key right\n4.0 key play\n')
CARDIN = '0.1386 0.6872 0.5516 0 82 0'
shot('20b_karta_pin', 9.6, TERMON + ['0 vis EngineerCard 1', '0 put EngineerCard 0.1580 0.7000 0.4100 0 82 0', '0 term insert'], f"""
0.7 go EngineerCard {CARDIN} 1.5
2.6 term pin
{keys(3.6, '1234', 0.55)}6.4 tkey G
6.5 term say Авторизация||Ответ получен
7.6 term say Одобрено||""", f"""
0   0.300 0.900 0.330  0.145 0.700 0.540 34
2.4 0.270 0.915 0.330  0.136 0.705 0.590 33
3.4 0.155 0.985 0.390  0.129 0.718 0.628 30
9.6 {TCAM} 29.5""", 0.4)
lshot('20c_servisnyy_rezhim', 5.0, ON + [DOOR, NOBAG], '-0.2 key right\n-0.1 key play\n1.2 do terminal AuthService\n')
# ------------------------------------------------------------------ датчики сейфа: палец на датчике, рядом битовая маска на экране
IN1 = '0 spot Fill 0.02 0.560 0.240  0.05 0.02 0.50  1.0 125 1.5  1.0 0.98 0.95  0'
IN2 = '0 spot Fill2 0.00 0.12 -0.40  0.05 0.50 0.62  2.0 46 3.0  1.0 0.98 0.95  0'
SENS = ON + [DOOR, NOBAG, SVC, OPENSD, IN1, IN2]
LCDS = '0.186 0.800 0.108  0.194 0.655 0.240'
def twice(xyz, pitch, yaw, sid, plg):         # палец нажимает датчик дважды, между нажатиями отходит
    d = fdir(pitch, yaw); q = lambda b: ' '.join(f'{xyz[k] - d[k] * b:.4f}' for k in range(3)); a = f'{pitch} {yaw} 0'
    o = f'1.00 put fp_finger {q(.07)} {a}\n1.05 go fp_finger {q(0)} {a} 0.6\n'
    for t in (1.70, 3.80):
        o += f'{t:.2f} go fp_finger {q(-.003)} {a} 0.12\n{t:.2f} by {plg} 0 0 0.003 0 0 0 0.12\n{t:.2f} sens {sid} 1\n'
        o += f'{t + 1.0:.2f} go fp_finger {q(.022 if t < 3 else .07)} {a} 0.4\n{t + 1.0:.2f} by {plg} 0 0 -0.003 0 0 0 0.12\n{t + 1.0:.2f} sens {sid} free\n'
    return o + f'3.35 go fp_finger {q(0)} {a} 0.4\n'
def sens(n, tag, sid, plg, xyz, pitch, yaw, cam0, cam1):
    shot(f'21{n}_{tag}', 5.8, SENS, twice(xyz, pitch, yaw, sid, plg), f'\n0 {cam0}\n5.8 {cam1}', 0.4)
    lshot(f'21{n}_{tag}_ekran', 6.6, SENS, f'1.0 sens {sid} 1\n2.4 sens {sid} free\n3.8 sens {sid} 1\n5.2 sens {sid} free\n', LCDS, 26, 25)
sens('a', 'dver', 'sens_safe_door', 'sens_safe_door/Plunger', (-0.1799, 0.4644, 0.3205), 8, -10, '0.150 0.500 0.130  -0.172 0.455 0.300 34', '0.140 0.495 0.140  -0.174 0.457 0.302 31')
sens('b', 'meshok', 'sens_bag', 'BagSwitchTip', (0.0814, 0.5095, 0.6318), -14, 6, '-0.10 0.40 0.24  0.075 0.500 0.625 34', '-0.08 0.41 0.29  0.078 0.503 0.630 31')
sens('c', 'stvorka', 'sens_bag_shutter', 'DoorSwitchPin', (-0.2690, 0.4765, -0.1070), 6, 288, '0.04 0.66 -0.50  -0.260 0.468 -0.110 31', '0.00 0.64 -0.46  -0.262 0.470 -0.110 28')
shot('21d_zamok', 8.2, SENS, '0.6 bail open 0.4\n1.1 ring 33 1.0\n2.8 ring open 1.0\n4.2 ring 33 1.0\n5.9 ring open 1.0\n7.2 bail close 0.4\n', """
0   -1.00 0.42 -0.22  -0.318 0.290 -0.050 19
8.2 -0.98 0.41 -0.21  -0.318 0.288 -0.050 17""", 0.4)
lshot('21d_zamok_ekran', 7.4, SENS, '1.0 sens sens_lock 1\n2.6 sens sens_lock free\n4.2 sens sens_lock 1\n5.8 sens sens_lock free\n', LCDS, 26, 25)
# ------------------------------------------------------------------ анкеры
SAFEIN = ON + [DOOR, NOBAG, OPENSD, '0 spot Fill 0.00 0.560 0.240  0.00 0.02 0.50  1.0 130 3.4  1.0 0.98 0.95  0']
ACAM = '0.02 0.46 -0.14  0.000 0.030 0.480'
CAPS = [(-.152, .364), (.152, .364), (-.152, .619), (.152, .619)]
offc = ''.join(f'{.8 + i * .55:.2f} go anchor_plug_{i + 1} {x * .9:.3f} 0.110 {z - .08:.3f} -20 0 0 0.6\n{1.42 + i * .55:.2f} go anchor_plug_{i + 1} {x * .5:.3f} 0.230 -0.260 -30 0 0 0.7\n{2.1 + i * .55:.2f} vis anchor_plug_{i + 1} 0\n' for i, (x, z) in enumerate(CAPS))
CAPOFF = '\n'.join(f'0 vis anchor_plug_{i} 0' for i in range(1, 5)); NOANC = '\n'.join(f'0 vis fp_anchor{i} 0' for i in range(1, 5))
shot('22a_zaglushki_snyat', 5.4, SAFEIN, offc, f'\n0 0.05 0.62 -0.50  0.000 0.060 0.440 37\n5.4 {ACAM} 38', 0.4)
shot('22b_ankery_smotrim', 4.4, SAFEIN + [CAPOFF], '', """
0   0.02 0.46 -0.14  0.000 0.030 0.480 38
4.4 -0.06 0.30 0.10  -0.140 0.030 0.400 32""", 0.4)
PH = lambda t: f'0.2 phone 0.060 0.330 -0.120  0.000 0.040 0.470 0\n0.3 phone 0.015 0.330 0.020  0.000 0.040 0.470 0.9\n{t} snap\n'
shot('22c_foto_ankery_est', 4.2, SAFEIN + [CAPOFF], PH(2.0), """
0   0.02 0.52 -0.26  0.005 0.180 0.300 36
4.2 0.02 0.51 -0.24  0.005 0.190 0.300 34""", 0.4)
onc = ''.join(f'{.1 + i * .55:.2f} put anchor_plug_{i + 1} {x * .5:.3f} 0.230 -0.260 -30 0 0\n{.12 + i * .55:.2f} vis anchor_plug_{i + 1} 1\n{.15 + i * .55:.2f} go anchor_plug_{i + 1} {x:.3f} 0.090 {z - .02:.3f} -10 0 0 0.8\n{1.0 + i * .55:.2f} go anchor_plug_{i + 1} {x:.3f} 0.0390 {z:.3f} 0 0 0 0.45\n' for i, (x, z) in enumerate(CAPS))
shot('22e_zaglushki_obratno', 5.0, SAFEIN + [CAPOFF], onc, f'\n0 {ACAM} 38\n5.0 0.05 0.60 -0.46  0.000 0.060 0.440 37', 0.4)


# ------------------------------------------------------------------ мешки
B1, B2 = '0.740 0 -0.020', '0.420 0 -0.080'
OPENBOX = '0 by fp_flap1 112 0 0 0 0 0 0.01\n0 by fp_flap2 112 0 0 0 0 0 0.01'.replace(' 112 0 0 0 0 0', ' 0 0 0 112 0 0')
BOXES = f'0 vis fp_box1 1\n0 vis fp_box2 1\n0 put fp_box2 {B2} 0 8 0\n0 put fp_box1 {B1} 0 -5 0\n0.02 vis fp_side1 0\n0.02 vis fp_side2 0'
BASE = ON + [DOOR, NOBAG, OPENSD, BOXES]
UP2 = '0.05 by fp_fold2 -0.020 0 -0.420 0 0 0 0.01'; UP1 = '0.05 by fp_fold1 0.020 0 -0.420 0 0 0 0.01'
shot('23a_dostaem_meshki', 8.6, BASE, """
0.6 by fp_flap2 0 0 0 112 0 0 0.9
1.0 by fp_flap1 0 0 0 112 0 0 0.9
0 scale fp_side2 0.25 0.25 0.25 0.01
0 scale fp_side1 0.25 0.25 0.25 0.01
3.35 vis fp_side2 1
3.35 scale fp_side2 1 1 1 0.8
5.85 vis fp_side1 1
5.85 scale fp_side1 1 1 1 0.8
2.0 by fp_fold2 0 0.250 0 0 0 0 1.0
3.0 by fp_fold2 -0.020 0 -0.420 0 0 0 1.1
4.0 by fp_fold2 0 -0.250 0 0 0 0 0.9
4.5 by fp_fold1 0 0.250 0 0 0 0 1.0
5.5 by fp_fold1 0.020 0 -0.420 0 0 0 1.1
6.5 by fp_fold1 0 -0.250 0 0 0 0 0.9""", """
0   1.16 1.00 -1.40  0.56 0.14 -0.20 38
8.6 1.06 0.98 -1.48  0.56 0.10 -0.28 37""", 0.4)
TWO = BASE + [OPENBOX, UP1, UP2, '0.05 vis fp_side1 1\n0.05 vis fp_side2 1']
for k, x, z in ((1, 0.342, -0.493), (2, 0.797, -0.436)):
    shot(f'23b_foto_plomby_{k}', 6.8, TWO, f"""
0.0 phone {x + .03:.3f} 0.400 {z - .50:.3f}  {x + .03:.3f} 0.085 {z - .12:.3f} 0
0.3 phone {x + .03:.3f} 0.310 {z - .345:.3f}  {x + .03:.3f} 0.075 {z - .125:.3f} 0.9
2.4 snap
3.3 phone {x + .165:.3f} 0.255 {z - .285:.3f}  {x + .138:.3f} 0.035 {z - .115:.3f} 1.0
5.6 snap""", f"""
0   {x + .10:.3f} 0.440 {z - .50:.3f}  {x + .03:.3f} 0.075 {z - .13:.3f} 30
1.0 {x + .10:.3f} 0.440 {z - .50:.3f}  {x + .03:.3f} 0.075 {z - .13:.3f} 30
2.0 {x + .13:.3f} 0.560 {z - .74:.3f}  {x + .03:.3f} 0.190 {z - .22:.3f} 31
3.2 {x + .12:.3f} 0.550 {z - .72:.3f}  {x + .03:.3f} 0.190 {z - .22:.3f} 30
4.5 {x + .30:.3f} 0.500 {z - .66:.3f}  {x + .19:.3f} 0.150 {z - .18:.3f} 29
6.8 {x + .30:.3f} 0.495 {z - .655:.3f}  {x + .19:.3f} 0.150 {z - .18:.3f} 28""", 0.3)
    ph, cams = (f'{x:.3f} 0.470 {z + .02:.3f}  {x:.3f} 0.107 {z + .10:.3f}', f'{x:.3f} 0.300 {z + .06:.3f}  {x:.3f} 0.107 {z + .115:.3f}'), f"""
0   {x + .02:.3f} 0.420 {z - .160:.3f}  {x:.3f} 0.107 {z + .100:.3f} 28
1.4 {x + .01:.3f} 0.390 {z - .100:.3f}  {x:.3f} 0.107 {z + .110:.3f} 24
2.4 {x + .13:.3f} 0.740 {z - .520:.3f}  {x:.3f} 0.215 {z + .060:.3f} 33
5.4 {x + .13:.3f} 0.730 {z - .505:.3f}  {x:.3f} 0.215 {z + .060:.3f} 31"""
    shot(f'23c_foto_sn_{k}', 5.4, TWO, f"0.0 phone {ph[0]} 0\n1.5 phone {ph[1]} 0.9\n3.4 snap", cams, 0.3)
# расправить: рука внутри мешка, похлопывания изнутри
BX, BY, BZ = 0.12, 0.560, -0.52
def bagscale(t, s0, s1, d, wx=1.0):            # ткань раскрывается вниз от рамы; карман едет вместе с ней
    dy = -0.1927 * (s1 - s0); return f'{t:.2f} scale bag/Cloth {wx} {s1} {wx} {d}\n{t:.2f} scale bag/Piping {wx} {s1} {wx} {d}\n{t:.2f} scale bag/PipingUpper {wx} {s1} {wx} {d}\n{t:.2f} scale bag/LabelPocket 1 {s1} 1 {d}\n{t:.2f} by bag/LabelPocket 0 {dy:.4f} 0 0 0 0 {d}\n'
S0 = 0.60; steps = [S0, 0.68, 0.76, 0.84, 0.91, 0.96, 1.0]; pat = ''
for i in range(6):
    t = 2.4 + i * 0.85; sx = 0.012 if i % 2 else -0.012; hy = BY - 0.095 - 0.020 * i
    pat += f'{t:.2f} go fp_handR {BX + sx:.3f} {hy:.3f} {BZ + .010:.3f} 74 {183 if i % 2 else 177} 0 0.34\n' + bagscale(t + .12, steps[i], steps[i + 1], 0.42)
shot('24a_raspravit_meshok', 9.6, BASE[:-1] + ['0.02 vis bag 1', f'0.20 put bag {BX} {BY} {BZ} 0 0 0', '\n'.join('0.30 ' + l.split(' ', 1)[1] for l in bagscale(0, 1, S0, 0.01).strip().splitlines()), '0 spot Fill 0.75 1.25 -1.60  0.12 0.35 -0.50  3.0 40 1.4  1.0 0.98 0.95  0'], f"""
0 put fp_handR {BX} {BY - .085:.3f} {BZ + .010:.3f} 74 180 0
0 put fp_pinchL {BX + .118:.3f} {BY + .012:.3f} {BZ + .020:.3f} 46 205 0
{pat}""", f"""
0   -0.12 0.94 -1.16  {BX} 0.42 {BZ} 38
9.6 -0.08 0.92 -1.17  {BX} 0.40 {BZ} 38""", 0.4)
BAGIN = '0.02 vis bag 1\n'
shot('24b_ustanovit_meshok', 7.0, BASE[:-1] + [BAGIN + '0.20 put bag 0.0783 0.4551 -0.260 0 0 0', IN1], """
0.5 go bag 0.0783 0.4551 0.180 0 0 0 1.8
2.7 go bag 0.0783 0.4551 0.4040 0 0 0 1.7
4.7 go bag 0.0783 0.4551 0.4125 0 0 0 0.16""", """
0   0.60 0.86 -1.02  0.070 0.36 0.00 38
2.6 0.40 0.66 -0.62  0.075 0.42 0.20 36
4.6 0.26 0.58 -0.34  0.080 0.45 0.30 33
7.0 0.24 0.57 -0.32  0.080 0.45 0.31 32""", 0.4)
IN = '0 force bag install 0.01\n0 vis bag 1'
INST = ON + ['0.02 force bag install 0.01\n0.02 vis bag 1', DOOR, OPENSD]
PK = '0 vis fp_box1 1\n0 vis fp_box2 0\n0 put fp_box1 0.440 0 -0.360 0 4 0\n0 by fp_flap1 0 0 0 112 0 0 0.01\n0.05 by fp_fold1 -0.02 0.300 -0.10 0 0 0 0.01'
shot('25a_zapasnoy_v_korobku', 6.0, INST + [PK], """
0 vis fp_side1 1
0.2 scale fp_side1 0.25 0.25 0.25 0.8
1.02 vis fp_side1 0
0.5 by fp_fold1 0.02 -0.020 0.10 0 0 0 1.2
1.8 by fp_fold1 0 -0.280 0 0 0 0 1.5
3.7 by fp_flap1 0 0 0 -112 0 0 1.2""", """
0   1.06 0.92 -1.30  0.42 0.20 -0.30 37
6.0 0.96 0.84 -1.30  0.42 0.12 -0.32 36""", 0.4)
BOXL = '-0.0750 0.1590 0.480 0 0 90'         # коробка на ребре слева от мешка
shot('25b_korobka_sleva', 5.8, INST + ['0 vis fp_box1 1\n0 vis fp_box2 0\n0 put fp_box1 0.440 0 -0.480 0 4 0\n0.02 vis fp_side1 0', IN1], f"""
0.3 go fp_box1 0.220 0.2200 -0.440 0 2 45 1.2
1.5 go fp_box1 -0.0600 0.1800 -0.060 0 0 90 1.4
3.0 go fp_box1 {BOXL} 1.7""", """
0   0.58 0.86 -1.24  0.10 0.22 -0.06 39
5.8 0.34 0.64 -0.92  0.00 0.24 0.26 36""", 0.4)
FULL = INST + ['0 vis fp_box1 1\n0 vis fp_box2 0\n0 put fp_box1 -0.0750 0.1590 0.480 0 0 90\n0.02 vis fp_side1 0', IN1]
def pull(t, k): return bagscale(t, 1.0, k, 0.4, 1.0) + f'{t:.2f} by fp_pinchL 0 {-.330 * (k - 1):.4f} -0.012 0 0 0 0.4\n{t:.2f} by fp_pinchR 0 {-.330 * (k - 1):.4f} -0.012 0 0 0 0.4\n' + bagscale(t + .55, k, 1.0, 0.4, 1.0) + f'{t + .55:.2f} by fp_pinchL 0 {.330 * (k - 1):.4f} 0.012 0 0 0 0.4\n{t + .55:.2f} by fp_pinchR 0 {.330 * (k - 1):.4f} 0.012 0 0 0 0.4\n'
shot('26_esche_raz_raspravit', 7.2, FULL, f"""
0.05 put fp_pinchL -0.040 0.260 0.080 34 10 0
0.05 put fp_pinchR 0.196 0.260 0.080 34 -10 0
0.6 go fp_pinchL -0.022 0.098 0.300 34 10 0 1.0
0.6 go fp_pinchR 0.176 0.098 0.300 34 -10 0 1.0
{pull(1.9, 1.035)}{pull(3.1, 1.045)}{pull(4.3, 1.045)}5.6 go fp_pinchL -0.060 0.240 0.040 34 10 0 1.0
5.6 go fp_pinchR 0.216 0.240 0.040 34 -10 0 1.0""", """
0   0.10 0.62 -0.34  0.070 0.18 0.34 42
1.6 0.09 0.52 -0.12  0.074 0.16 0.36 39
7.2 0.09 0.51 -0.10  0.074 0.16 0.36 38""", 0.4)
# ------------------------------------------------------------------ транспортировочный винт: где он и как выкрутить
WINT = """
0   0.36 0.72 -1.16  -0.22 0.27 -0.05 38
2.6 -0.06 0.42 -0.62  -0.306 0.277 -0.178 26
%s -0.08 0.40 -0.56  -0.310 0.277 -0.182 22"""
shot('27a_transportirovochnyy_vint', 5.4, FULL, mark(1.6, 'fp_stopscrew', 0.0045, 1.7, 0.85, 5) + '1.6 flash fp_stopscrew 0.9 0.35 0.02 0.55 6\n', WINT % 5.4, 0.4)
shot('27b_vykrutit_vint', 7.4, FULL, """
0 putat fp_driver fp_stopscrew 0 0.2600 0 0 0 0
0.2 screw fp_driver y -0.2562 0 1.65
2.0 screw fp_driver y 0.0330 -2520 3.0
2.0 screw fp_stopscrew y 0.0330 -2520 3.0
5.3 screw fp_driver y 0.1200 0 0.9
5.6 screw fp_stopscrew y 0.0900 0 1.0
6.7 vis fp_stopscrew 0""", """
0   -0.06 0.42 -0.62  -0.320 0.277 -0.215 26
7.4 -0.04 0.43 -0.64  -0.325 0.277 -0.225 27""", 0.4)
shot('28a_dver_zakryt', 4.4, FULL + ['0 vis fp_stopscrew 0'], '0.5 force safe_door close 2.6\n', """
0   0.42 0.82 -1.20  -0.02 0.30 0.10 38
4.4 0.30 0.70 -1.06  0.00 0.30 0.20 36""", 0.4)
CLOSED = [x for x in FULL if x != DOOR] + ['0 vis fp_stopscrew 0', '0 ring open 0.01']
shot('28b_rukoyatka', 4.8, CLOSED, '0.6 bail open 0.5\n1.3 ring close 1.5\n3.2 bail close 0.5\n', """
0   0.20 0.42 -0.26  0.058 0.272 0.250 32
4.8 0.17 0.39 -0.20  0.058 0.272 0.250 30""", 0.4)
# ------------------------------------------------------------------ зона валидатора, крышка, пломба, фиксатор
CL = [x for x in CLOSED if not x.startswith('0 spot') and x != '0 ring open 0.01'] + ['0 do terminal AuthService', '0.05 ring close 0.01\n0.15 sens sens_lock 1']
shot('29a_zona_validatora', 4.0, CL, '0.6 force validator_drawer open 1.9\n', """
0   0.62 1.10 -1.06  0.08 0.62 0.10 38
4.0 0.52 1.10 -0.98  0.08 0.62 0.06 37""", 0.4)
VO = '0 force validator_drawer open 0.01'
shot('29b_lapka_upor', 5.6, CL + [VO], '0.40 put fp_pinchR 0.060 0.740 0.215 50 -80 0\n0.45 go fp_pinchR -0.0270 0.6340 0.2230 50 -80 0 1.15\n1.7 parent fp_pinchR zone_pawl\n4.3 parent fp_pinchR none\n4.32 by fp_pinchR 0.10 0.120 0 0 0 0 0.9\n' + '1.8 force zone_pawl open 0.45\n2.5 force validator_drawer open 1.6\n', """
0   -0.30 0.92 -0.02  -0.028 0.650 0.255 27
2.4 -0.28 0.91 -0.02  -0.028 0.650 0.250 27
5.6 0.30 1.16 -0.70  0.04 0.63 0.12 38""", 0.4)
VF = VO + '\n0.05 force zone_pawl open 0.01\n0.1 force validator_drawer open 0.01'
LS = [(.2342, .3031), (-.0430, .3047), (-.2342, .3047)]
marks3 = '1.4 flash fp_lidscrew0 0.9 0.35 0.02 0.6 5\n1.4 flash fp_lidscrew1 0.9 0.35 0.02 0.6 5\n1.4 flash fp_lidscrew2 0.9 0.35 0.02 0.6 5\n'
shot('30a_vinty_kryshki', 6.6, CL + [VF], marks3 + mark(1.2, 'fp_lidscrew0', 0, 1.7, 0.9, 1, 0.5).replace('0 0 0 0\n', '-0.0030 90 0 0\n', 1) + mark(2.9, 'fp_lidscrew1', 0, 1.7, 0.9, 1, 0.5).replace('0 0 0 0\n', '-0.0030 90 0 0\n', 1) + mark(4.6, 'fp_lidscrew2', 0, 1.7, 0.9, 2, 0.5).replace('0 0 0 0\n', '-0.0030 90 0 0\n', 1), """
0   0.36 0.98 -0.36  0.12 0.660 0.300 34
2.2 0.32 0.88 -0.10  0.20 0.660 0.300 28
4.0 0.06 0.88 -0.10  -0.04 0.660 0.300 28
6.6 -0.18 0.88 -0.10  -0.22 0.660 0.300 28""", 0.5)
def unscrew(t, k):
    x, z = LS[k]; return f'{t - .35:.2f} put fp_driver {x} 0.6590 {z - .260:.4f} -90 0 0\n{t - .34:.2f} go fp_driver {x} 0.6590 {z - .0035:.4f} -90 0 0 0.88\n{t + .6:.2f} screw fp_driver y 0.0130 -1440 1.1\n{t + .6:.2f} screw fp_lidscrew{k} z -0.0130 -1440 1.1\n{t + 1.75:.2f} screw fp_driver y 0.0900 0 0.5\n{t + 1.8:.2f} screw fp_lidscrew{k} z -0.0700 0 0.5\n{t + 2.3:.2f} vis fp_lidscrew{k} 0\n'
shot('30b_otkrutit_vinty', 8.2, CL + [VF], unscrew(0.4, 0) + unscrew(3.0, 1) + unscrew(5.6, 2), """
0   0.44 0.88 0.02  0.215 0.655 0.270 30
2.4 0.43 0.88 0.03  0.215 0.655 0.270 30
3.3 0.13 0.90 0.00  -0.043 0.655 0.265 30
5.0 0.12 0.90 0.01  -0.043 0.655 0.265 30
5.9 -0.06 0.90 0.00  -0.225 0.655 0.265 30
8.2 -0.07 0.90 0.01  -0.225 0.655 0.265 30""", 0.4)
NOSCR = '\n'.join(f'0 vis fp_lidscrew{k} 0' for k in range(3)); NOTERM = '0 vis terminal 0\n0 vis TerminalCable 0'
HR, HL = '0.125 0.6805 0.500', '-0.125 0.6805 0.500'
w = ''; tz = 0
for i in range(8):                               # волны: чуть давим то ближним, то дальним краем и тянем на себя
    a = 0.55 if i % 2 else -0.55; first = i == 0
    w += f'{2.6 + i * .42:.2f} by top_cover 0 {0.0016 if i % 2 else -0.0008} -0.0075 {a if first else 2 * a} 0 0 0.40\n'
shot('31a_kryshka_ladoni', 8.6, CL + [VF, NOSCR, NOTERM], f"""
0.1 put fp_handR 0.150 0.820 0.300 -4 -6 0
0.1 put fp_handL -0.150 0.820 0.300 -4 6 0
0.6 go fp_handR {HR} 0 -6 0 1.2
0.6 go fp_handL {HL} 0 6 0 1.2
1.95 parent fp_handR top_cover
1.95 parent fp_handL top_cover
2.1 by top_cover 0 -0.0008 0 0 0 0 0.4
{w}6.1 by top_cover 0 0.0006 -0.020 -0.55 0 0 0.6""", """
0   0.06 1.40 -0.44  0.00 0.655 0.44 42
4.4 0.02 1.35 -0.40  0.00 0.655 0.44 41
8.6 0.00 1.36 -0.42  0.00 0.660 0.44 41""", 0.4)
shot('31b_kryshka_snyat', 4.6, CL + [VF, NOSCR, NOTERM, '0 by top_cover 0 0 -0.080 0 0 0 0.01'], f"""
0.0 put fp_handR 0.231 0.664 0.310 -6 -5 -84
0.0 put fp_handL -0.231 0.664 0.310 -6 5 84
0.05 parent fp_handR top_cover
0.05 parent fp_handL top_cover
0.7 by top_cover 0 0.200 -0.060 -10 0 0 1.4
2.2 by top_cover 0 0.300 -0.700 -20 0 0 1.5""", """
0   0.00 1.36 -0.42  0.00 0.660 0.44 41
2.0 0.01 1.52 -0.78  0.00 0.680 0.38 41
4.6 0.02 1.66 -1.10  0.00 0.660 0.28 41""", 0.4)
OFF = [VF, NOSCR, NOTERM, '0 force top_cover remove 0.01\n0 vis top_cover 0', '0 spot Fill 0.30 1.40 -0.10  0.06 0.55 0.46  2.4 44 1.6  1.0 0.98 0.95  0']
shot('32_foto_plomby_pedestala', 5.4, CL + OFF, """
0.2 phone 0.140 0.980 0.120  0.049 0.565 0.440 0
2.3 phone 0.062 0.740 0.360  0.049 0.565 0.440 0.9
3.7 snap""", """
0   0.090 0.900 0.240  0.049 0.566 0.440 24
1.7 0.075 0.850 0.300  0.049 0.566 0.440 20
2.2 0.085 0.960 0.240  0.052 0.620 0.420 22
2.8 0.130 1.120 0.080  0.056 0.690 0.390 27
5.4 0.125 1.110 0.090  0.056 0.690 0.390 25""", 0.4)
LCAM = """
0   0.075 0.860 0.330  0.034 0.602 0.576 24
%s  0.068 0.840 0.360  0.034 0.602 0.576 20"""
shot('33a_rolikovyy_fiksator', 8.6, CL + OFF, mark(0.8, 'fp_latch', 0.007, 2.8, 2.15, 2) + '0.8 flash fp_latch 0.5 0.2 0.02 0.55 4\n3.0 vis fp_mark 0\n' + """
3.2 put fp_driver 0.0220 0.700 0.5767 0 0 0
3.3 go fp_driver 0.0220 0.6020 0.5767 0 0 0 0.6
4.0 screw fp_driver y 0.0010 -540 0.6
4.0 screw fp_latchscrewL y 0.0010 -540 0.6
4.8 by fp_latch 0 0 -0.0040 0 0 0 1.1
4.8 by fp_driver 0 0 -0.0040 0 0 0 1.1
6.3 screw fp_driver y -0.0010 540 0.6
6.3 screw fp_latchscrewL y -0.0010 540 0.6
7.2 screw fp_driver y 0.1400 0 0.8""", LCAM % 8.6, 0.4)
shot('33b_fiksator_snyat', 7.0, CL + OFF, """
0.3 put fp_driver 0.0220 0.700 0.5767 0 0 0
0.4 go fp_driver 0.0220 0.6020 0.5767 0 0 0 0.5
1.0 screw fp_driver y 0.0090 -1440 1.0
1.0 screw fp_latchscrewL y 0.0090 -1440 1.0
2.1 screw fp_driver y 0.0800 0 0.4
2.1 screw fp_latchscrewL y 0.0800 0 0.4
2.5 vis fp_latchscrewL 0
2.6 put fp_driver 0.0444 0.680 0.5767 0 0 0
2.65 go fp_driver 0.0444 0.6020 0.5767 0 0 0 0.45
3.2 screw fp_driver y 0.0090 -1440 1.0
3.2 screw fp_latchscrewR y 0.0090 -1440 1.0
4.3 screw fp_driver y 0.1200 0 0.5
4.3 screw fp_latchscrewR y 0.0800 0 0.4
4.7 vis fp_latchscrewR 0
4.9 by fp_latch 0 0.060 -0.010 0 0 0 0.7
5.6 by fp_latch 0.04 0.180 -0.120 0 0 0 0.9""", LCAM % 7.0, 0.4)
def screwin(t, k):
    x, z = LS[k]; return f'{t - .35:.2f} vis fp_lidscrew{k} 1\n{t - .35:.2f} put fp_driver {x} 0.6590 {z - .2900:.4f} -90 0 0\n{t - .34:.2f} go fp_driver {x} 0.6590 {z - .0165:.4f} -90 0 0 0.9\n{t - .34:.2f} by fp_lidscrew{k} 0 0 0.2735 0 0 0 0.9\n{t + .6:.2f} screw fp_driver y -0.0130 1440 1.1\n{t + .6:.2f} screw fp_lidscrew{k} z 0.0130 1440 1.1\n{t + 1.8:.2f} screw fp_driver y 0.0900 0 0.5\n'
SCROUT = '\n'.join(f'0 by fp_lidscrew{k} 0 0 -0.2865 0 0 0 0.01' for k in range(3))
shot('34a_kryshka_na_mesto', 6.0, CL + [VF, NOSCR, NOTERM, '0 by top_cover 0 0.360 -0.620 -14 0 0 0.01'], f"""
0.0 put fp_handR 0.231 1.024 -0.310 -20 -5 -84
0.0 put fp_handL -0.231 1.024 -0.310 -20 5 84
0.05 parent fp_handR top_cover
0.05 parent fp_handL top_cover
0.4 by top_cover 0 -0.340 0.540 14 0 0 1.9
2.5 by top_cover 0 -0.0200 0.030 0 0 0 0.7
3.4 by top_cover 0 0 0.050 0 0 0 1.0
4.6 parent fp_handR none
4.6 parent fp_handL none
4.65 by fp_handR 0.10 0.10 -0.20 0 0 0 0.9
4.65 by fp_handL -0.10 0.10 -0.20 0 0 0 0.9""", """
0   0.02 1.66 -1.10  0.00 0.660 0.28 41
2.2 0.01 1.52 -0.78  0.00 0.670 0.38 41
4.4 0.00 1.40 -0.46  0.00 0.660 0.44 41
6.0 0.00 1.38 -0.44  0.00 0.660 0.44 41""", 0.4)
shot('34b_zakrutit_vinty', 8.2, CL + [VF, NOSCR, NOTERM, SCROUT], screwin(0.4, 0) + screwin(3.0, 1) + screwin(5.6, 2), """
0   0.44 0.88 0.02  0.215 0.655 0.270 30
2.4 0.43 0.88 0.03  0.215 0.655 0.270 30
3.3 0.13 0.90 0.00  -0.043 0.655 0.265 30
5.0 0.12 0.90 0.01  -0.043 0.655 0.265 30
5.9 -0.06 0.90 0.00  -0.225 0.655 0.265 30
8.2 -0.07 0.90 0.01  -0.225 0.655 0.265 30""", 0.4)
shot('35_zona_validatora_nazad', 4.0, CL + [VF], '0.6 force validator_drawer close 2.2\n', """
0   0.52 1.12 -1.02  0.08 0.62 0.08 38
4.0 0.56 1.10 -1.06  0.06 0.62 0.12 37""", 0.4)


# ------------------------------------------------------------------ PAN-ключ, инфо терминала, криптограмма
READY = ON + ['0.05 ring close 0.01\n0.15 sens sens_lock 1', '0.02 force bag install 0.01\n0.02 vis bag 1', '0.1 do terminal AuthService', OPENSD]
SW = dict(plus=(-.1552, .5786, .2120), minus=(-.1552, .5786, .2033), set=(-.1552, .5786, .1946)); PSU = '0.05 force psu open 0.01'
SWCAM = """
0   -0.135 0.900 0.150  -0.130 0.580 0.215 30
%s  -0.150 0.860 0.165  -0.148 0.580 0.208 22"""
shot('36a_bp_kak_knizhka', 4.6, READY, '0.8 force psu open 2.2\n', """
0   -0.42 1.08 -0.30  -0.10 0.62 0.18 37
4.6 -0.40 1.04 -0.22  -0.10 0.61 0.19 34""", 0.4)
def ring(t, on, k=.42, n=2): return mark(t, on, 0.0030, 1.2, k, n, 0.5)
shot('36b_knopki_platy', 6.4, READY + [PSU], ring(1.0, 'SW2Cap') + ring(2.8, 'SW3Cap') + ring(4.6, 'SW4Cap'), SWCAM % 6.4, 0.4)
def sw(t, k, hold=0.12): return finger(t, *SW[k], 38, -8, hold=hold, travel=0.0012, come=0.45, back=0.05)
def tap3(t, k, n, st=0.62):                      # несколько нажатий подряд, палец не уходит
    d = fdir(38, -8); x, y, z = SW[k]; P = lambda q: ' '.join(f'{v:.4f}' for v in (x - d[0] * q, y - d[1] * q, z - d[2] * q)); o = f'{t - .6:.2f} put fp_finger {P(.05)} 38 -8 0\n{t - .58:.2f} go fp_finger {P(.004)} 38 -8 0 0.45\n'
    for i in range(n): a = t + i * st; o += f'{a:.2f} go fp_finger {P(-.0012)} 38 -8 0 0.11\n{a + .05:.2f} press {dict(plus="SW2Cap", minus="SW3Cap", set="SW4Cap")[k]} 0 -0.0008 0 0.05\n{a + .24:.2f} go fp_finger {P(.004)} 38 -8 0 0.14\n'
    a = t + n * st; return o + f'{a:.2f} go fp_finger {P(.06)} 38 -8 0 0.4\n{a + .42:.2f} go fp_finger {P(.45)} 38 -8 0 0.4\n'
def hold3(t): return sw(t, 'set', 3.0) + f'{t:.2f} press SW4Cap 0 -0.0008 0 3.0\n'
shot('37a_plus', 4.4, READY + [PSU], tap3(1.1, 'plus', 4), SWCAM % 4.4, 0.4)
lshot('37b_menyu_admina_v_ter', 5.6, READY + ['0.2 screen 4'], ''.join(f'{1.0 + i * .75:.2f} do mainboard BoardPlus\n' for i in range(4)))
shot('37c_set_3s', 5.4, READY + [PSU], hold3(1.1), SWCAM % 5.4, 0.4)
RT = READY
def t2(name, dur, st, cues, cam=TCAM, f=29): shot(name, dur, RT + st, cues, f'\n0 {cam} {f + 1}\n{dur} {cam} {f}', 0.4)
t2('38_parol', 5.6, ['0 term admin'], keys(0.9, PW) + '4.1 tkey G\n')
t2('39_pan_klyuch', 9.4, ['0 term settings'], '0.8 tkey G\n2.4 tkey f3\n4.3 tkey G\n8.2 tkey R\n')
shot('40_info_terminala', 9.4, RT + ['0 term settings'], '0.9 tkey f3\n1.7 tkey f3\n2.7 tkey G\n3.0 paper info 118 4.4\n', f"""
0 {TCAM} 30
2.6 {TCAM} 29
4.6 0.150 1.030 0.350  0.126 0.752 0.660 31
9.4 0.150 1.015 0.375  0.124 0.785 0.695 30""", 0.4)
def sheet(name, dur, what, mm):                  # чек крупно: верх, затем проезд вниз
    h = mm / 1000; y0 = .905 + (h / 2 - .055) * .788; z0 = .30 + (h / 2 - .055) * .616; ex = max(0, h - .11)
    shot(name, dur, RT + [f'0 sheet chek {what} 0.02 0.905 0.30 38 0 0'], '', f"""
0   0.02 {y0 + .150:.4f} {z0 - .205:.4f}  0.02 {y0:.4f} {z0:.4f} 25
{dur * .3:.1f} 0.02 {y0 + .150:.4f} {z0 - .205:.4f}  0.02 {y0:.4f} {z0:.4f} 25
{dur * .9:.1f} 0.02 {y0 + .150 - ex * .788:.4f} {z0 - .205 - ex * .616:.4f}  0.02 {y0 - ex * .788:.4f} {z0 - ex * .616:.4f} 25
{dur} 0.02 {y0 + .150 - ex * .788:.4f} {z0 - .205 - ex * .616:.4f}  0.02 {y0 - ex * .788:.4f} {z0 - ex * .616:.4f} 25""", 0.4)
sheet('40b_chek_info', 7.0, 'info', 264)
t2('41_krasnaya_gotov', 4.4, ['0 term settings', '0.1 tkey G'], '1.0 tkey R\n2.1 tkey R\n')
shot('42a_karty_net', 4.6, RT + ['0 vis EngineerCard 1'], '', """
0   0.300 0.860 0.300  0.142 0.692 0.540 27
4.6 0.215 0.790 0.350  0.140 0.690 0.545 23""", 0.4)
lshot('42b_kriptogramma', 4.4, READY + ['0.2 screen 8'], '1.2 do mainboard BoardPlus\n2.9 do mainboard BoardSet\n')
shot('42c_set_3s', 5.2, READY + [PSU], hold3(1.0), SWCAM % 5.2, 0.4)
t2('42d_zheltaya_nomer_karty', 9.8, ['0 term crypto'], '1.6 tkey Y\n' + keys(2.7, '2200123456789010', 0.34) + '8.6 tkey G\n')
t2('42e_srok_mmgg', 8.0, ['0 term crypto', '0.1 tkey Y', *[l for l in keys(0.12, '2200123456789010', 0.01).splitlines()], '0.4 tkey G'], keys(1.0, '1228', 0.6) + '3.9 tkey G\n')
# ------------------------------------------------------------------ печать настроек, готовность, тест связи, внесение
lshot('43a_pechat_nastroek', 5.2, READY + ['0.2 screen 6'], '1.0 do mainboard BoardMinus\n1.8 do mainboard BoardMinus\n2.6 do mainboard BoardMinus\n3.8 do mainboard BoardSet\n')
PRN = f"""
0 0.150 1.030 0.350  0.126 0.752 0.660 32
%s 0.150 1.015 0.375  0.124 0.785 0.695 30"""
shot('43b_chek_nastroek_pechat', 6.0, RT, '0.8 paper settings 118 4.4\n', PRN % 6.0, 0.4)
sheet('43c_chek_nastroek', 7.0, 'settings', 221)
shot('44a_zona_servisa_zakryt', 5.0, READY + [PSU], '0.5 force psu close 1.3\n1.9 force service_drawer close 2.2\n', """
0   0.44 1.16 -1.10  -0.02 0.58 0.10 38
5.0 0.50 1.12 -1.14  0.00 0.58 0.18 37""", 0.4)
FIN = ON + ['0.05 ring close 0.01\n0.15 sens sens_lock 1', '0.02 force bag install 0.01\n0.02 vis bag 1']
lshot('44b_gotov_k_rabote', 8.4, READY, '0.2 force service_drawer close 0.01\n')
lshot('45a_test_svyazi', 8.6, FIN, '0.8 key right\n1.4 key right\n2.0 key right\n2.6 key right\n3.2 key right\n4.5 key play\n')
shot('45b_chek_testa_svyazi', 6.0, FIN, '0.8 paper comm 118 3.6\n', PRN % 6.0, 0.4)
sheet('45c_chek_svyazi', 5.6, 'comm', 130)
BILL = os.environ.get('BILL', 'fp_bill')
shot('46a_kassir', 6.0, FIN, """
-0.8 pace cashier 0.86 0.92 160
-0.8 warp cashier 3.35 -1.36 262
-0.8 route cashier safe 3.4 -1.36 3.0 -1.42 2.5 -1.48 2.0 -1.22 1.62 -0.60 1.36 0.02
-0.8 walk cashier come""", """
0   -1.95 1.42 -2.45   1.00 0.94 -0.42  40
3.0 -1.52 1.32 -2.06   0.84 0.86 -0.16  40
6.0 -1.20 1.24 -1.70   0.60 0.80  0.05  40""", 0.5)
lshot('46b_vnesenie', 5.0, FIN, '1.0 key play\n2.4 key play\n')
shot('46c_kupyura', 7.0, FIN + ['0.30 key play\n0.42 key play', f'0 put {BILL} 0.0745 0.700 0.060 -8 0 0'], f"""
0 where InsertArrow
0 where BanknoteSlot
0.6 go {BILL} 0.0745 0.650 0.170 6 0 0 1.3
2.2 go {BILL} 0.0745 0.6365 0.405 0 0 0 1.8
3.3 do validator_drawer InsertBanknote
""", """
0   0.27 0.92 -0.12  0.090 0.650 0.220 32
7.0 0.24 0.89 -0.06  0.090 0.645 0.250 28""", 0.4)
lshot('46d_zavershit', 6.4, FIN + ['0.30 key play\n0.42 key play\n0.62 do validator_drawer InsertBanknote'], '1.4 key stop\n')
shot('46e_chek_vneseniya', 6.0, FIN, '0.8 paper deposit 118 3.8\n', PRN % 6.0, 0.4)
sheet('46f_chek', 6.0, 'deposit', 142)
shot('46g_kassir_obuchenie', 8.0, FIN, """
-0.8 pace cashier 0.86 0.92 160
-0.8 warp cashier 0.92 -0.16 285""", """
0   -1.05 1.30 -1.55   0.52 0.90  0.00  38
8.0 -0.80 1.32 -1.62   0.54 0.92  0.00  36""", 0.5)
VOP = '0 force validator_drawer open 0.01'
shot('46h_uzo_vybilo', 6.0, FIN + [VOP, '0.4 by UZO_Lever 0 -0.010 0 0 0 0 0.01\n0.4 by UZO_LeverSlot 0 -0.010 0 0 0 0 0.01'], finger(3.0, 0.2305, 0.5965, 0.285, -30, 10, hold=0.6, travel=-0.004, come=0.8) + """
3.15 by UZO_Lever 0 0.010 0 0 0 0 0.35
3.15 by UZO_LeverSlot 0 0.010 0 0 0 0 0.35""", """
0   0.40 0.86 -0.26  0.18 0.63 0.27 34
2.0 0.35 0.73 -0.05  0.222 0.606 0.27 26
6.0 0.34 0.72 -0.04  0.222 0.606 0.27 25""", 0.4)
NOTE = (0.0824, 0.668, 0.060)
shot('46i_zamyatie_kryshka', 9.6, FIN + [VOP, f'0 put fp_note {NOTE[0]} {NOTE[1]} {NOTE[2]} 0 0 0\n0 scale fp_note -1 1 1 0.01\n0 vis fp_note 0'], f"""
1.3 vis fp_note 1
0.8 force validator_lid open 1.6
4.6 go fp_note {NOTE[0]} {NOTE[1] + .10} {NOTE[2] - .04} -14 6 0 1.0
5.7 go fp_note 0.30 0.95 -0.50 -20 30 0 1.1
7.6 force validator_lid close 1.4""", """
0   0.48 1.05 -0.62  0.08 0.68 0.08 38
3.0 0.32 0.98 -0.30  0.08 0.69 0.08 34
9.6 0.34 1.00 -0.34  0.08 0.69 0.08 36""", 0.4)
lshot('46j_zamyatie_ekran', 5.6, FIN, '1.0 over validator_state -2\n')
shot('46k_qr_dver', 5.4, FIN, """
0.0 phone -0.120 0.470 -0.300  -0.140 0.430 0.188 0
0.5 phone -0.138 0.436 -0.030  -0.140 0.430 0.188 1.2""", """
0   0.10 0.62 -0.66  -0.10 0.44 0.18 36
5.4 0.06 0.58 -0.56  -0.12 0.44 0.10 33""", 0.4)
shot('46l_qr_menyu', 7.0, FIN, """
0.8 key left
1.8 key left
2.6 phone 0.200 0.900 -0.140  0.194 0.650 0.243 0
2.65 phone 0.193 0.760 0.120  0.194 0.650 0.243 1.2""", f"""
0 {LCD} 32
2.6 {LCD} 31
4.0 0.300 0.930 -0.080  0.194 0.690 0.200 36
7.0 0.296 0.925 -0.070  0.194 0.690 0.200 35""", 0.4)
# ------------------------------------------------------------------ фото и акт
def photo(name, dur, st, tgt, frm, cam0, cam1, f0=30, f1=28):
    x, y, z = tgt; d = [frm[i] - tgt[i] for i in range(3)]; P = lambda k: ' '.join(f'{tgt[i] + d[i] * k:.4f}' for i in range(3)); T = f'{x} {y} {z}'
    shot(name, dur, FIN + st, f'0.0 phone {P(1.6)} {T} 0\n0.3 phone {P(1)} {T} 0.9\n{dur * .5:.1f} snap\n', f'\n0 {cam0} {f0}\n{dur} {cam1} {f1}', 0.4)
photo('47a_foto_sn_adm', 4.0, [], (0.186, 0.677, 0.366), (0.188, 0.862, 0.290), '0.260 1.080 0.020  0.170 0.720 0.300', '0.255 1.060 0.040  0.170 0.720 0.300')
shot('47b_foto_sn_terminala', 6.4, FIN + ['0 vis TerminalCable 0\n0 put terminal 0.065 0.790 0.420 -63 -13 180'], """
0.7 by ict_backcover 0 -0.010 -0.016 -6 0 0 0.6
1.35 by ict_backcover 0.020 -0.060 -0.140 -20 0 0 0.8
2.2 vis ict_backcover 0
0.0 phone 0.140 0.920 0.020  0.072 0.735 0.390 0
0.05 phone off
3.3 phone 0.140 0.920 0.020  0.072 0.735 0.390 0
3.35 phone 0.106 0.814 0.244  0.072 0.735 0.390 0.8
4.8 snap""", """
0   0.150 0.980 0.060  0.066 0.770 0.410 27
1.2 0.148 0.975 0.070  0.066 0.768 0.408 27
2.6 0.124 0.895 0.130  0.072 0.738 0.392 21
3.3 0.124 0.895 0.130  0.072 0.738 0.392 21
4.3 0.205 0.965 0.030  0.086 0.772 0.340 31
6.4 0.200 0.955 0.040  0.086 0.772 0.340 29""", 0.3)
LAY = [('keys', -1.560, 0.98), ('info', -1.480, 1.02), ('settings', -1.400, 1.00), ('comm', -1.320, 0.96), ('deposit', -1.240, 0.97)]
# На столе (Y=750 мм) ключ опирается на угол головки и нижний край кольца.
shot('48a_cheki_i_klyuch', 6.0, FIN + ['0 vis Papers 0\n0 vis ActPrint 0', '\n'.join(f'0 sheet ch_{n} {n} {x} {0.7560:.4f} {z} 90 {(-4, 3, -2, 5, -3)[i]} 0' for i, (n, x, z) in enumerate(LAY)), '0 vis fp_key 1\n0 put fp_key -1.160 0.7559 0.930 0 40 107.96'], '', """
0   -1.36 1.34 0.60  -1.36 0.756 0.98 40
6.0 -1.30 1.24 0.62  -1.33 0.756 0.97 40""", 0.4)
shot('48b_akt', 9.0, FIN, """
0 act
0.6 type req 0.4 6-018452
0.9 type reqDate 0.4 26.12.26
1.2 type customer 0.5 ООО «Ромашка»
1.6 type object 0.4 Магазин 1
1.9 type city 0.3 Москва
2.1 type address 0.4 ул. Учебная, д. 1
2.4 type arrTime 0.3 10:15
2.6 type arrDate 0.3 26.12.2026
2.8 type doneTime 0.3 12:45
3.0 type doneDate 0.3 26.12.2026
3.3 type sn 0.5 2600000123456
3.6 kind 0
3.9 pick anchor 0
4.05 pick door 0
4.2 pick bag 0
4.35 pick twisted 0
4.5 pick link 0
4.65 pick cards 0
4.8 pick auth 0
4.95 pick deposit 0
5.1 pick ready 0
5.3 type works 2.4 Пусконаладочные работы АДМ.\\nСценарий загружен, датчики проверены.\\nТест связи и внесение — успешно.""", """
0   -1.388 0.985 0.885  -1.386 0.752 0.992  34
4.4 -1.384 1.000 0.830  -1.384 0.752 0.945  34
9.0 -1.378 1.030 0.770  -1.382 0.752 0.905  36""", 0.5)
shot('49_gotovo', 5.0, FIN, '', """
0   1.10 1.00 -0.86  0.02 0.40 0.40 38
5.0 0.20 1.05 -1.34  0.00 0.40 0.40 38""", 0.5)

def chain_cams():                                  # соседние планы с почти той же точки: следующий начинается ровно там, где кончился прошлый, без рывка на склейке
    rows = lambda c: [l.split() for l in c.strip().splitlines()]; last = None; ch = []
    for i, (n, dur, st, cu, cams, sm) in enumerate(S):
        r = rows(cams); a = [float(v) for v in r[0][1:8]]
        if last:
            d = math.dist(a[:3], last[:3]); w = math.dist(a[3:6], last[3:6])
            if d < .12 and w < .25 and (d > .001 or w > .001 or abs(a[6] - last[6]) > .05):
                if len(r) == 2 and dur > 4 and (d > .01 or w > .01): r.insert(1, ['2.0'] + r[0][1:])
                r[0][1:] = [f'{v:g}' for v in last]; r.insert(1, ['0.45'] + r[0][1:]); S[i] = (n, dur, st, cu, '\n'.join(' '.join(q) for q in r), sm); ch.append(n)
        last = [float(v) for v in rows(S[i][4])[-1][1:8]]
    return ch
def build():
    print('состыковано:', ' '.join(chain_cams()))
    names = []
    for name, dur, setup, cues, cams, sm in S:
        L = ['# ' + name, f'0 smooth {sm}']
        for l in LIGHT.splitlines(): L.append('-0.9 ' + l[2:])
        for block in setup:
            for l in block.splitlines():
                t, r = l.split(' ', 1); L.append(f'{-0.8 + float(t):.2f} {r}')
        for l in cues.strip().splitlines():
            if not re.search(r' (fp_mark|fp_row)\b| flash ', l): L.append(l)        # обводки и подсветку рисует монтажёр, в чистом видео их нет
        for l in cams.strip().splitlines(): t, r = l.split(None, 1); L.append(f'{t} cam {r}')
        L.append(f'{dur} end'); p = os.path.join(OUT, name + '.film'); open(p, 'w', encoding='utf-8').write('\n'.join(L) + '\n')
        subprocess.check_call([sys.executable, os.path.join(D, 'path.py'), p], env=dict(os.environ, FPS='30')); names.append((name, dur))
    return names
if __name__ == '__main__':
    n = build(); print(len(n), 'планов,', round(sum(d for _, d in n), 1), 'с')
