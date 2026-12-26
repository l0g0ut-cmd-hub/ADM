#!/usr/bin/env python3
# Видеоинструкция «ПНР АДМ с терминалом Ingenico (ГПБ)»: планы строго по пунктам документа.
# pnr.py [папка] — пишет по сценарию на каждый план: NN.film и NN.film.path. Координаты мировые, метры; АДМ: лицо z 0,19, верх 0,68, пол 0.
import os, sys, subprocess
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
0 put terminal 0.1420 0.0400 0.480 0 0 0
0 put fp_coil -0.0700 0.2985 0.480 0 0 0
0 put fp_key 0.1743 0.4190 0.375 90 25 0'''
AWAY = '''0 vis fp_coil 0
0 vis fp_key 0
0 vis fp_tie 0
0 vis fp_box1 0
0 vis fp_box2 0'''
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
shot('04_dostaem', 10.2, [NEW, INSAFE, '0.06 force safe_door open 0.01'], '''
0.2 parent fp_coil fp_box1
0.5 go fp_box2 0.0010 0.055 0.000 0 0 0 1.1
1.6 go fp_box2 0.440 0.0 -0.080 0 8 0 1.3
2.3 go fp_box1 -0.1385 0.055 0.000 0 0 0 1.1
3.4 go fp_box1 0.630 0.0 -0.030 0 -5 0 1.4
5.0 go terminal 0.142 0.120 0.080 0 0 0 1.0
6.0 go terminal 0.440 0.2580 -0.080 0 12 0 1.2
7.6 go fp_key 0.1743 0.4150 0.250 60 25 0 0.8
7.6 vis fp_tie 0
8.4 go fp_key 0.120 0.4700 -0.120 10 -20 0 1.1''', '''
0   0.62 0.86 -1.12  0.14 0.27 0.12 38
4.2 0.68 0.84 -1.10  0.22 0.27 0.12 38
6.8 0.54 0.74 -0.94  0.20 0.33 0.16 37
8.2 0.30 0.62 -0.52  0.15 0.42 0.26 34
10.2 0.24 0.60 -0.50  0.12 0.45 0.00 32''', 0.45)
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
