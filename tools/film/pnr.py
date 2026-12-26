#!/usr/bin/env python3
# Видеоинструкция «ПНР АДМ с терминалом Ingenico (ГПБ)»: планы строго по пунктам документа.
# pnr.py [папка] — пишет по сценарию на каждый план: NN.film и NN.film.path. Координаты мировые, метры; АДМ: лицо z 0,19, верх 0,68, пол 0.
import os, sys, subprocess, math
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
0 force bag remove 0.01
0 vis bag 0
0 vis PowerCable 0
0 vis fp_plug220 0
0 vis fp_c13 0
0 vis LanCable 0
0 vis fp_rj45w 0
0 vis fp_rj45a 0
0 vis TerminalCable 0
0 vis EngineerCard 0
0 by UZO_Lever 0 -0.010 0 0 0 0 0.01
0 by UZO_LeverSlot 0 -0.010 0 0 0 0 0.01'''
INSAFE = '''0 put fp_box1 -0.1385 0.0392 0.505 0 0 0
0 put fp_box2 0.0010 0.0392 0.505 0 0 0
0 vis terminal 0
0 put fp_tbox 0.1420 0.0392 0.480 0 0 0
0 put fp_coil -0.0700 0.2985 0.480 0 0 0
0 put fp_key -0.0177 0.4190 0.375 90 -25 0'''
AWAY = '''0 vis fp_coil 0
0 vis fp_key 0
0 vis fp_tie 0
0 vis fp_box1 0
0 vis fp_box2 0
0 vis fp_tbox 0'''
FLOOR = '''0 put fp_box2 0.440 0 -0.080 0 8 0
0 put fp_box1 0.630 0 -0.030 0 -5 0'''
S = []
def shot(name, dur, setup, cues, cams, sm=0.30): S.append((name, dur, setup, cues, cams, sm))

# ------------------------------------------------------------------ Осмотр
shot('01_osmotr_seif', 7.0, [NEW, INSAFE], '', '''
0   -1.02 0.98 -0.80  0.00 0.35 0.42 37
2.4 -0.45 0.86 -1.22  0.00 0.35 0.42 37
4.8  0.45 0.84 -1.20  0.00 0.35 0.42 37
7.0  1.00 0.92 -0.72  0.02 0.35 0.44 37''', 0.5)
shot('02_rozetki', 4.5, [NEW, INSAFE], '', '''
0   0.98 0.62 0.52  0.535 0.325 1.33 33
4.5 0.70 0.47 0.74  0.535 0.322 1.33 31''', 0.4)
# ------------------------------------------------------------------ Распаковка, подключение, включение
shot('03_dver_seifa', 4.5, [NEW, INSAFE], '''
0.5 force safe_door open 2.6''', '''
0   0.46 0.84 -1.12  0.00 0.33 0.32 37
2.5 0.34 0.72 -1.02  0.00 0.30 0.34 37
4.5 0.22 0.56 -0.78  0.00 0.27 0.40 37''', 0.4)
shot('04_dostaem', 14.2, [NEW, INSAFE, '0.06 force safe_door open 0.01'], '''
0.2 parent fp_coil fp_box1
0.5 go fp_box2 0.0010 0.055 0.000 0 0 0 1.1
1.6 go fp_box2 0.440 0.0 -0.080 0 8 0 1.3
2.3 go fp_box1 -0.1385 0.055 0.000 0 0 0 1.1
3.4 go fp_box1 0.630 0.0 -0.030 0 -5 0 1.4
5.0 go fp_tbox 0.142 0.090 0.060 0 0 0 1.0
6.0 go fp_tbox 0.440 0.2570 -0.080 0 8 0 1.2
7.5 vis fp_ttape 0
7.55 by fp_tflapL 0 0 0 0 0 128 0.7
7.55 by fp_tflapR 0 0 0 0 0 -128 0.7
7.5 put terminal 0.440 0.2700 -0.080 0 8 0
7.55 vis terminal 1
8.3 go terminal 0.440 0.4200 -0.100 0 4 0 1.0
9.3 go terminal 0.360 0.5200 -0.300 -38 -8 0 0.9
11.4 go fp_key -0.0177 0.4150 0.250 60 -25 0 0.8
11.4 vis fp_tie 0
12.2 go fp_key 0.030 0.4700 -0.120 10 -20 0 1.1''', '''
0   0.62 0.86 -1.12  0.14 0.27 0.12 38
4.2 0.68 0.84 -1.10  0.22 0.27 0.12 38
6.6 0.66 0.86 -1.02  0.36 0.29 0.00 37
9.6 0.62 0.88 -1.00  0.38 0.38 -0.12 37
10.6 0.40 0.70 -0.70  0.10 0.42 0.20 35
12.0 0.17 0.60 -0.46  -0.01 0.43 0.28 32
14.2 0.14 0.59 -0.46  0.01 0.45 0.02 31''', 0.45)
shot('05_servisnaya_zona', 7.0, [NEW, AWAY, FLOOR, '0 vis fp_key 1\n0.06 force safe_door open 0.01\n0 put fp_key -0.0899 0.5960 0.090 0 0 0\n0 vis terminal 0'], '''
0.3 go fp_key -0.0899 0.5960 0.1985 0 0 0 1.1
1.5 screw fp_key z 0 -90 0.7
2.3 parent fp_key service_drawer
2.4 do service_drawer Unlock
2.45 force service_drawer open 2.4''', '''
0   0.045 0.735 -0.13  -0.088 0.597 0.200 31
2.2 0.030 0.735 -0.11  -0.088 0.597 0.200 31
4.8 0.46 1.12 -1.22  -0.02 0.52 0.06 37
7.0 0.40 1.18 -1.20  -0.02 0.52 0.08 36''', 0.4)
TERM = '0 vis terminal 1\n0 vis TerminalCable 1'
shot('06_terminal_k_medzhikboksu', 5.5, [NEW, AWAY, '0 force service_drawer open 0.01', TERM, '0 put terminal 0.150 0.830 0.420 0 -8 0'], '''
0.4 go terminal 0.1343 0.6745 0.5817 0 -8 0 1.6
2.3 go terminal 0.1260 0.6740 0.6410 0 -8 0 1.0''', '''
0   0.60 1.04 0.30  0.13 0.70 0.62 35
2.6 0.50 0.95 0.50  0.14 0.69 0.68 32
5.5 0.52 0.90 0.72  0.16 0.67 0.68 30''', 0.4)
C1 = '0 vis PowerCable 1\n0 vis fp_plug220 1\n0 vis fp_c13 1'
C2 = '0 vis LanCable 1\n0 vis fp_rj45w 1\n0 vis fp_rj45a 1'
shot('07a_220_rozetka', 3.4, [NEW, AWAY, TERM, C1, '0 by PowerCable 0 0 -0.075 0 0 0 0.01\n0 by fp_plug220 0 0 -0.075 0 0 0 0.01'], '''
0.5 by PowerCable 0 0 0.075 0 0 0 1.4
0.5 by fp_plug220 0 0 0.075 0 0 0 1.4''', '''
0   0.74 0.50 0.98  0.45 0.315 1.28 32
3.4 0.70 0.46 1.02  0.45 0.312 1.30 30''', 0.4)
shot('07b_220_adm', 3.6, [NEW, AWAY, TERM, C1, '0 by PowerCable 0 0 0.060 0 0 0 0.01\n0 by fp_c13 0 0 0.060 0 0 0 0.01', '0 spot Fill 0.95 1.00 0.62  0.215 0.59 0.50  2.2 46 1.5  1.0 0.98 0.95  0'], '''
0.5 by PowerCable 0 0 -0.060 0 0 0 1.4
0.5 by fp_c13 0 0 -0.060 0 0 0 1.4''', '''
0   0.60 0.80 0.74  0.215 0.595 0.50 30
3.6 0.55 0.77 0.72  0.212 0.597 0.48 28''', 0.4)
shot('08a_lan_rozetka', 3.4, [NEW, AWAY, TERM, C1, C2, '0 by LanCable 0 0 -0.055 0 0 0 0.01\n0 by fp_rj45w 0 0 -0.055 0 0 0 0.01'], '''
0.5 by LanCable 0 0 0.055 0 0 0 1.3
0.5 by fp_rj45w 0 0 0.055 0 0 0 1.3''', '''
0   0.80 0.44 1.02  0.61 0.315 1.28 28
3.4 0.77 0.42 1.05  0.612 0.316 1.29 26''', 0.4)
shot('08b_lan_adm', 3.6, [NEW, AWAY, TERM, C1, C2, '0 by LanCable 0 -0.055 0 0 0 0 0.01\n0 by fp_rj45a 0 -0.055 0 0 0 0 0.01', '0 spot Fill 0.80 0.80 0.00  0.275 0.44 0.62  2.2 40 1.3  1.0 0.98 0.95  0'], '''
0.5 by LanCable 0 0.055 0 0 0 0 1.3
0.5 by fp_rj45a 0 0.055 0 0 0 0 1.3''', '''
0   0.50 0.50 0.02  0.290 0.430 0.62 27
3.6 0.47 0.49 0.05  0.290 0.434 0.62 25''', 0.4)
PLUGGED = [NEW, AWAY, TERM, C1, C2]
shot('09_uzo', 3.4, PLUGGED + ['0 force validator_drawer open 0.01'], '''
0.8 by UZO_Lever 0 0.010 0 0 0 0 0.55
0.8 by UZO_LeverSlot 0 0.010 0 0 0 0 0.55''', '''
0   0.36 0.74 -0.08  0.222 0.606 0.27 26
3.4 0.33 0.71 -0.03  0.222 0.606 0.27 25''', 0.4)
UZON = '0.02 by UZO_Lever 0 0.010 0 0 0 0 0.01\n0.02 by UZO_LeverSlot 0 0.010 0 0 0 0 0.01'
shot('10_ibp_vkl', 5.0, PLUGGED + [UZON, '0 force service_drawer open 0.01'], '''
0.9 press PowerButton 0 -0.0022 0 0.35
1.25 do ups PowerOn
1.3 col Led1 1.0 0.62 0.25 1.6
1.9 col Led0 0.20 1.0 0.40 1.6''', '''
0   -0.02 0.86 -0.20  -0.140 0.655 0.055 28
2.8 -0.08 0.81 -0.13  -0.153 0.660 0.062 21
5.0 -0.08 0.80 -0.12  -0.153 0.660 0.062 20''', 0.4)

ON = [NEW.replace('0 do ups PowerOff\n0 col Led0 0.03 0.07 0.04 0\n0 col Led1 0.10 0.07 0.03 0\n', ''), AWAY, TERM, C1, C2, UZON]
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
shot('11_usb', 6.0, ON + ['0 force service_drawer open 0.01', '0.3 usb 1\n0.4 by USB_Line 0 0 -0.060 0 0 0 0.01'], """
0.7 by USB_Line 0 0 0.060 0 0 0 1.6""", """
0   -0.60 0.98 -0.42  -0.250 0.600 0.020 32
3.0 -0.44 0.82 -0.26  -0.222 0.565 0.075 26
6.0 -0.42 0.80 -0.22  -0.222 0.562 0.085 24""", 0.4)
m = Mouse(420, 330); m.go(1.0, 46, 296); m.go(3.6, 38, 32); m.go(4.7, 60, 52); m.go(6.0, 480, 243); m.go(7.6, 300, 485, 0.9); m.go(9.0, 47, 268); m.go(12.2, 605, 360, 0.9); m.go(14.6, 505, 323, 0.7)
shot('12_mai_scenariy', 16.0, ON + [SC], m.text(), f"""
0    -0.975 1.020 0.690  -0.879 0.876 1.088  36
3    {CAMW} 30.5
16   {CAMW} 29.8""", 0.4)
m = Mouse(505, 323); m.go(0.9, 420, 362); t = m.text() + typ(1.4, '_sn1', '123456'); m.o = []; m.go(3.4, 420, 418); t += m.text() + typ(3.9, '_sn2', '123456'); m.o = []; m.go(6.2, 603, 470, 0.7); t += m.text()
shot('13_seriynyy_nomer', 7.6, ON + [SC, GPB, '0.1 maiset _ask 1'], t, f"""
0    {CAMW} 30.5
7.6  {CAMW} 29.8""", 0.4)
m = Mouse(603, 470); m.go(0.9, 380, 204); t = m.text() + typ(1.5, '_arcus', '5B7E', 0.42).replace('\n1.92', '\n1.51 maiset _arcOpen true\n1.92', 1); m.o = []; m.go(4.4, 300, 225, 0.8); m.go(6.0, 720, 237, 0.8); t += m.text()
shot('14_arkus', 7.4, ON + [SC, GPB, '0.1 maiset _ask 2'], t, f"""
0    {CAMW} 30.5
7.4  {CAMW} 29.8""", 0.4)
m = Mouse(720, 237); t = ''; T0 = 0.8
for y, f, v in ((229, '_tf1', '192.168.1.50'), (277, '_tf2', '255.255.255.0'), (325, '_tf3', '192.168.1.1'), (373, '_tf4', '0.0.0.0'), (421, '_tf5', '0.0.0.0')): m.go(T0, 330, y, 0.4); t += typ(T0 + 0.35, f, v, 0.085); T0 += 0.95 + 0.085 * len(v)
m.go(T0 + 0.5, 640, 470, 0.7); t += m.text()
shot('15_set', round(T0 + 1.6, 1), ON + [SC, GPB, '0.1 maiset _ask 3'], t, f"""
0    {CAMW} 30.5
{T0 + 1.6:.1f}  {CAMW} 29.8""", 0.4)
m = Mouse(640, 470); m.go(18.2, 560, 330, 1.0)
shot('16_uspeshno', 20.0, ON + [SC, GPB, '0.1 maicall FilmRun'], m.text(), f"""
0    {CAMW} 30.5
20   {CAMW} 29.8""", 0.4)


# ------------------------------------------------------------------ руки, отвёртка, указатель
def fdir(pitch, yaw): p, y = math.radians(pitch), math.radians(yaw); return (math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p))
def finger(t, x, y, z, pitch, yaw, back=0.07, hold=0.5, travel=0.002, come=0.6, roll=0):    # палец подходит, нажимает в точке x y z и отходит
    d = fdir(pitch, yaw); P = lambda k: ' '.join(f'{v:.4f}' for v in (x - d[0] * k, y - d[1] * k, z - d[2] * k)); e = f'{pitch} {yaw} {roll}'
    return f'{t - come - .02:.2f} put fp_finger {P(back)} {e}\n{t - come:.2f} go fp_finger {P(0)} {e} {come:.2f}\n{t:.2f} go fp_finger {P(-travel)} {e} 0.12\n{t + hold:.2f} go fp_finger {P(0.004)} {e} 0.15\n{t + hold + .16:.2f} go fp_finger {P(back)} {e} {come:.2f}\n'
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
TCAM = '0.150 0.985 0.395  0.127 0.722 0.640'
shot('17_usb_otklyuchit', 4.6, ON + [OPENSD, DOOR, '0.3 usb 1'], """
0.7 by USB_Line 0 0 -0.060 0 0 0 1.3
2.4 usb 0""", """
0   -0.42 0.80 -0.22  -0.222 0.562 0.085 24
4.6 -0.45 0.83 -0.26  -0.222 0.562 0.080 27""", 0.4)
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
shot('19e_cd_klyuchey', 8.4, TERMON + ['0 term cash 0', '0 term settings'], '0.8 tkey G\n1.8 tkey f2\n2.6 tkey f2\n3.5 tkey G\n3.9 paper keys 0 2.6\n', f"""
0 {TCAM} 30
3.4 {TCAM} 29
5.0 0.150 1.030 0.350  0.126 0.752 0.660 31
8.4 0.148 0.975 0.420  0.124 0.775 0.695 27""", 0.4)
shot('19f_klyuch_09', 5.0, TERMON + ['0 sheet chek keys 0.02 0.905 0.30 38 0 0'], '1.6 putat fp_mark chek -0.006 -0.0068 -0.0022 90 0 0\n1.6 scale fp_mark 2.6 1 0.32 0.01\n', """
0   0.02 1.060 0.085  0.02 0.905 0.300 26
5.0 0.02 1.045 0.110  0.02 0.903 0.301 22""", 0.4)
tshot('19g_vernut_kassu', 17.6, ['0 term cash 0'], '0.80 tkey dot\n0.84 tkey Y\n3.6 tkey F\n' + keys(4.6, PW, 0.38) + '7.4 tkey G\n9.0 tkey G\n12.0 tkey f2\n13.2 tkey G\n')
# ------------------------------------------------------------------ вход в сервис
LCD = '0.168 0.836 0.072  0.194 0.650 0.243'
def lshot(name, dur, st, cues, cam=LCD, f=32, f2=31): shot(name, dur, st, cues, f'\n0 {cam} {f}\n{dur} {cam} {f2}', 0.4)
lshot('20a_punkt_servis', 5.6, ON + [DOOR, NOBAG], '1.2 key right\n3.2 key play\n')
CARDIN = '0.1386 0.6872 0.5516 0 82 0'
shot('20b_karta_pin', 9.6, TERMON + ['0 vis EngineerCard 1', '0 put EngineerCard 0.1580 0.7000 0.4100 0 82 0', '0 term insert'], f"""
0.7 go EngineerCard {CARDIN} 1.5
2.6 term pin
{keys(3.6, '1234', 0.55)}6.4 tkey G
6.5 term say Инженер|подтвержден""", f"""
0   0.300 0.900 0.330  0.145 0.700 0.540 34
2.4 0.270 0.915 0.330  0.136 0.705 0.590 33
3.4 0.155 0.985 0.390  0.129 0.718 0.628 30
9.6 {TCAM} 29.5""", 0.4)
lshot('20c_servisnyy_rezhim', 5.0, ON + [DOOR, NOBAG], '-0.2 key right\n-0.1 key play\n1.2 do terminal AuthService\n')
# ------------------------------------------------------------------ датчики сейфа: палец на датчике, рядом битовая маска на экране
SENS = ON + [DOOR, NOBAG, SVC, OPENSD]
LCDS = '0.186 0.800 0.108  0.194 0.655 0.240'
def sens(n, tag, sid, plg, press, cam):
    shot(f'21{n}_{tag}', 4.6, SENS, press + (f'1.70 by {plg}\n1.70 sens {sid} 1\n' if plg else ''), cam, 0.4)
    lshot(f'21{n}_{tag}_ekran', 4.2, SENS, f'1.1 sens {sid} {0 if sid == "sens_lock" and n == "x" else 1}\n2.9 sens {sid} free\n', LCDS, 26, 25)
sens('a', 'dver', 'sens_safe_door', 'sens_safe_door/Plunger 0 0 0.003 0 0 0 0.12', finger(1.7, -0.1799, 0.4644, 0.3205, 8, 14, hold=1.4, travel=0.003), """
0   0.10 0.60 -0.12  -0.170 0.462 0.330 31
4.6 0.07 0.57 -0.06  -0.172 0.463 0.330 28""")
sens('b', 'meshok', 'sens_bag', 'BagSwitchTip 0 0 0.003 0 0 0 0.12', finger(1.7, 0.0814, 0.5095, 0.6318, -14, 6, hold=1.4, travel=0.003), """
0   -0.10 0.40 0.24  0.075 0.500 0.625 34
4.6 -0.08 0.41 0.29  0.078 0.503 0.630 31""")
sens('c', 'stvorka', 'sens_bag_shutter', '', finger(1.7, -0.2690, 0.4765, -0.1070, 6, 288, hold=1.4, travel=0.003) + '1.70 sens sens_bag_shutter 1\n1.70 by DoorSwitchPin 0 0 0.003 0 0 0 0.12\n', """
0   0.04 0.66 -0.50  -0.260 0.468 -0.110 31
4.6 0.00 0.64 -0.46  -0.262 0.470 -0.110 28""")
shot('21d_zamok', 5.2, SENS, '0.9 ring close 1.2\n2.9 ring open 1.2\n', """
0   -0.165 0.560 -0.500  -0.306 0.425 -0.140 34
5.2 -0.175 0.555 -0.480  -0.306 0.420 -0.140 32""", 0.4)
lshot('21d_zamok_ekran', 5.2, SENS, '0.9 ring close 1.2\n1.5 sens sens_lock 1\n2.9 ring open 1.2\n3.5 sens sens_lock free\n', LCDS, 26, 25)
# ------------------------------------------------------------------ анкеры
SAFEIN = ON + [DOOR, NOBAG, OPENSD, '0 spot Fill 0.10 0.95 -0.75  0.00 0.10 0.48  2.6 44 1.7  1.0 0.98 0.95  0']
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
shot('22d_foto_ankerov_net', 4.2, SAFEIN + [CAPOFF, NOANC], PH(2.0), """
0   0.02 0.52 -0.26  0.005 0.180 0.300 36
4.2 0.02 0.51 -0.24  0.005 0.190 0.300 34""", 0.4)
onc = ''.join(f'{.1 + i * .55:.2f} put anchor_plug_{i + 1} {x * .5:.3f} 0.230 -0.260 -30 0 0\n{.12 + i * .55:.2f} vis anchor_plug_{i + 1} 1\n{.15 + i * .55:.2f} go anchor_plug_{i + 1} {x:.3f} 0.090 {z - .02:.3f} -10 0 0 0.8\n{1.0 + i * .55:.2f} go anchor_plug_{i + 1} {x:.3f} 0.0390 {z:.3f} 0 0 0 0.45\n' for i, (x, z) in enumerate(CAPS))
shot('22e_zaglushki_obratno', 5.0, SAFEIN + [CAPOFF], onc, f'\n0 {ACAM} 38\n5.0 0.05 0.60 -0.46  0.000 0.060 0.440 37', 0.4)

def build():
    names = []
    for name, dur, setup, cues, cams, sm in S:
        L = ['# ' + name, f'0 smooth {sm}']
        for l in LIGHT.splitlines(): L.append('-0.9 ' + l[2:])
        for block in setup:
            for l in block.splitlines():
                t, r = l.split(' ', 1); L.append(f'{-0.8 + float(t):.2f} {r}')
        for l in cues.strip().splitlines(): L.append(l)
        for l in cams.strip().splitlines(): t, r = l.split(None, 1); L.append(f'{t} cam {r}')
        L.append(f'{dur} end'); p = os.path.join(OUT, name + '.film'); open(p, 'w', encoding='utf-8').write('\n'.join(L) + '\n')
        subprocess.check_call([sys.executable, os.path.join(D, 'path.py'), p]); names.append((name, dur))
    return names
if __name__ == '__main__':
    n = build(); print(len(n), 'планов,', round(sum(d for _, d in n), 1), 'с')
