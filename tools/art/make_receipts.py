#!/usr/bin/env python3
# Чеки терминала iCT220 в составе АДМ — по фото заказчика 26.12: строки, шрифт и отступы как на чеках; номера, адрес, карта, ключи и IP вымышлены.
# Лента 57 мм, 12 точек на мм. Resources/Receipts/R_*.png
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import os, re, uuid, random
import numpy as np
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/ADM/Resources/Receipts'); os.makedirs(R, exist_ok=True)
K = 12; W = 57 * K; F = '/usr/share/fonts/truetype/liberation/LiberationSans-%s.ttf'; SN = '2600000123456'; TID = '46000123'; IP = ('192.168.1.50', '255.255.255.0', '192.168.1.1')
class P:
    def __init__(s): s.a = []; s.h = 0
    def sp(s, mm): s.h += mm; return s
    def t(s, txt, x=4.0, z=2.75, cond=1.0, al='l', bold=False, adv=True, col=52): s.a.append((s.h, txt, x, z, cond, al, bold, col)); s.h += (z * 1.17 if adv else 0); return s
    def eq(s, n=27, w=40, x=8.5): s.a.append((s.h, '=', x, w, n, 'eq', 0, 70)); s.h += 3.1; return s
    def line(s, x=4.0, w=34): s.a.append((s.h + 2.6, '_', x, w, 0, 'line', 0, 45)); s.h += 3.2; return s
    def save(s, name):
        H = int(s.h * K); im = Image.new('L', (W, H), 246); d = ImageDraw.Draw(im)
        for y, t, x, z, c, al, b, col in s.a:
            if al == 'eq':
                for i in range(c): u = (x + z * i / c) * K; d.rectangle((u, (y + 1.0) * K, u + z / c * K * .72, (y + 1.25) * K), fill=col); d.rectangle((u, (y + 1.75) * K, u + z / c * K * .72, (y + 2.0) * K), fill=col)
                continue
            if al == 'line': d.rectangle((x * K, y * K, (x + z) * K, y * K + 3), fill=col); continue
            f = ImageFont.truetype(F % ('Bold' if b else 'Regular'), int(z * K * 1.06)); w = max(1, int(d.textlength(t, font=f))); q = Image.new('L', (w + 8, int(z * K * 1.5)), 0); ImageDraw.Draw(q).text((2, 0), t, font=f, fill=255); q = q.resize((max(1, int(q.width * c)), q.height), Image.LANCZOS)
            X = x * K if al == 'l' else (x * K - q.width if al == 'r' else (W - q.width) / 2); im.paste(col, (int(X), int(y * K)), q)
        # термопечать: лёгкая неровность плотности и край бумаги
        g = np.asarray(im).astype(np.float32); r = np.random.default_rng(len(s.a)); g = 246 - (246 - g) * (0.90 + 0.10 * np.repeat(r.random((H // 6 + 1, 1)), 6, 0)[:H]); g += r.normal(0, 1.1, g.shape)
        im = Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)); rgb = Image.merge('RGB', (im, im.point(lambda v: int(v * .992)), im.point(lambda v: int(v * .968)))); rgb.save(f'{R}/R_{name}.png')
        m = f'{R}/R_{name}.png.meta'
        if not os.path.exists(m):
            t = open(os.path.join(R, '../Desktop/mai_splash.png.meta')).read(); t = re.sub(r'guid: \w+', 'guid: ' + uuid.uuid4().hex, t); t = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 4096', t); t = re.sub(r'nPOTScale: \d', 'nPOTScale: 0', t); t = re.sub(r'textureCompression: \d', 'textureCompression: 0', t); open(m, 'w').write(t)
        print(name, f'{s.h:.0f} мм', im.size)
# ---- внесение
p = P().sp(9); c = .60
for t in ('Банк ГПБ (АО)', 'ООО "РОМАШКА"', 'Московская обл, г Москва,', 'ул Учебная, д 1', 'Магазин 1'): p.t(t, z=2.8, cond=c, al='c')
p.t('Терминал: ' + TID, z=2.8, cond=c, adv=False).t('Чек 1', 52, 2.8, c, 'r'); p.t('ОДОБРЕНО', z=2.8, cond=c, al='c'); p.t('СУММА (РУБ):', z=2.8, cond=c, adv=False).t('100.00', 52, 2.8, c, 'r'); p.t('Карта:', z=2.8, cond=c, adv=False).t('220000******0000', 52, 2.8, c, 'r'); p.t('Ссылка:', z=2.8, cond=c, adv=False).t('000000000001', 52, 2.8, c, 'r'); p.t('ПЦ 26/12/26 12:41:08', z=2.8, cond=c, adv=False).t('АДМ 26/12/26 12:41:02', 52, 2.8, c, 'r')
p.sp(3).eq().sp(.6)
for t in ('26.12.26 12:41:00', 'ПО:33.103.204.97.78', 'TID:' + TID, 'SN:' + SN, None, 'TID: ' + TID, 'ID Внесения: 1', 'Код ответа терминала: 0', 'Внесено в сейф:') + tuple(f'RUB {n} x {1 if n == 100 else 0:04d} = {n if n == 100 else 0}' for n in (5, 10, 50, 100, 200, 500, 1000, 2000, 5000)): p.sp(3.2) if t is None else p.t(t)
p.line(); p.t('Итого:').t('Банкнот: 1', 8).t('Сумма: 100 RUB', 8).sp(3).t('Подпись кассира').sp(1.6).line(w=31).sp(8); p.save('deposit')
# ---- CD ключей
KEYS = (('00', '4A 11 C2'), ('01', '7D 90 3E'), ('02', 'C5 27 08'), ('03', '19 E4 6B'), ('04', '82 5F A7'), ('09', '5B 7E 1C'), ('24', 'E0 36 D9'))
p = P().sp(8).eq().t('CD ключей', al='c').eq().t('Внутреннего Пин-пад', al='c').eq()
for n, v in KEYS: p.t(f'Ключ[{n}] CD:', adv=False).t(v + ' 00', 25.5)
p.eq().sp(9); p.save('keys')
# ---- инфо терминала
p = P().sp(8).eq().t('Инфо терминала', al='c').eq(); T = lambda t, x=4.0, v=None, vx=24: (p.t(t, x, adv=False), p.t(v, vx)) if v else p.t(t, x)
T('TMSID: #0000' + TID); T('Приложение'); T('Univ. EMV POS 1.0.0', 8.5); T('SV 2.1/684gp', 8.5); T('GIT-SHA1-ID: 50cd1fa0', 8.5); T('Версия OS: 9.32.4.02 Patch E'); T('S/N: CT90012345'); T('Ref: 000030600000'); T('PCI FIRMWARE ver:'); T('PCI PTS v3', 8.5); T('CORE  :', 8.5, '820305v02.02'); T('PROTO :', 8.5, '820073v01.11'); T('Total RAM   :', 4, '16777216', 30.5); T('Total Flash: 16777216'); T('Коммуникационные линии'); T('Ethernet', 8.5); T('MODEM', 8.5)
T('NETWORK SETTINGS:'); T('IP:', 8.5, '0.0.0.0', 28.5); T('MASK:', 8.5, '0.0.0.0', 28.5); T('GATEWAY: 0.0.0.0', 8.5); T('Дата/Время'); T('Дата: 2026/12/26', 8.5); T('Время:', 8.5, '12:30:25', 26); T('Часовой пояс', 8.5, 'GMT+3', 41); T('Час. пояс серв. GMT+3', 8.5); T('Работа с кассой: Вкл.'); T('Built with SDK: 9.32.01'); T('Build configuration:'); T('TELIUM_GAZPROM_ADM_9321', 8.5); T('Build symbols:')
for t in 'ALFA AMEX_SLIP ASETOOL BALANCESIM CLESS_SUPPORTED EMVAPI EXPRESS_PAY EXPRESS_PAY_3 EX_RCPT FLASH_UPDATE GAZPROM GAZPROM_MAC_R33 GOLDENCROWN GOODS_LIST GPB_CARD_SPECIAL_ALG HRS I344_API JCB_CLESS MIR_CLESS MONIT MONIT_MAGNIT QPBOC REPORT_WITHOUT_CANCEL RTMS SECTLVDB SIGN_CAPT SM_VISTA TELIPRINT TLVDBVER=200 UNORDERED_REPORTS USE_ARCUS_SSL USE_DISPLAY_API USE_LIBSYS_FILES USE_ZLIB XGUI'.split(): T(t, 8.5)
T('_DEPRECATED_SYSTEMFIOCTL', 5.5); T('_SDK96_', 5.5); T('_DEPRECATED_TPASS_SDK0910', 5.5); T('00_', 4); T('_POWER_TIMERS', 8.5); T('LOG SIZE: 3000 records'); T('Сервер Слипов: Выкл.'); p.eq().sp(9); p.save('info')
# ---- печать настроек АДМ
p = P().sp(9)
for t in ('T: 26.12.26 12:35:29', 'АДМ', 'Vers.: 33.103.204', 'CRC: 474E6A95', 'ID', '4E000000:16000000:32000000', None, 'SN:' + SN, 'HFlags:00000000', 'Adm hard vers: 2', 'CRC config:E5B92763', 'New config vers:0', 'New config ID:1', 'SFlags:31200000', 'Терм CD:5B7E1C', 'CRC Card:856082A8', 'ВАЛИДАТОР', 'Vers.: 97.78', 'Data Vers.: 39', 'CRC: 5302674F', 'ID:                    1700001', None, 'Val. hard vers: 2', 'Терминал', 'Тип протокола:arcus', 'MID:', 'TID:' + TID, 'SN:', None,
          'Last card:****', 'Last tranzact: 000000000000', 'Note in bag: 0', 'Validator state: 4', 'Ter. err pack: 0', 'Ter. all pack: 12', 'Ter. Sesion: 1', 'Ter. Sesion ALL: 1', 'Bag sensor state: 0', 'Bag sensor count: 0', 'Note count: 0', 'Lock vers: 16', 'Lock bind count: 1', 'Lock bind count: 1', 'Lock key count: 2', 'Lock SYN byte: 1024', 'Lock SYN byte Err: 0', 'Lock fric.correct: 0', 'Service summ: 0', 'Event: 1,1,0,1', 'FlashBadBlock: 0', 'FlashErrRead: 0', 'AutoStopCode: 0', 'Monitoring point:', ' 5.200.48.157:17888', 'Eth.config:', 'ip:' + IP[0], 'mask: ' + IP[1], 'router: ' + IP[2], 'dns1: 0.0.0.0', 'dns2: 0.0.0.0', 'MAC:02:00:00:12:34:56', 'TcpSmall:18,11', 'TcpBig:6,8'): p.sp(3.2) if t is None else p.t(t, 4)
p.sp(9); p.save('settings')
# ---- тест связи
p = P().sp(7).eq().t('Терминал: ' + TID, z=2.8, cond=.62, al='c').t('- - - - - - - - - - - - - - -', z=2.0, al='c').t('Проверка связи', al='c', bold=False).t('- - - - - - - - - - - - - - -', z=2.0, al='c').t('Успешно', al='c').eq().sp(13)
for t in ('26.12.26 12:38:00', 'ПО:33.103.204', 'MID:p', 'TID:' + TID, 'Monitoring point:', ' 5.200.48.157:17888', 'Terminal last host:', '195.225.38.62:60671'): p.t(t)
p.line(w=29)
for t in ('Eth.config:', 'ip:' + IP[0], 'mask: ' + IP[1], 'router: ' + IP[2], 'dns1: 0.0.0.0', 'dns2: 0.0.0.0', 'MAC:02:00:00:12:34:56'): p.t(t)
p.line(w=29)
for t in ('Last connect MOST(sec.):', '6', 'Mid. answer MOST(ms):0', 'Cur. answer MOST(ms):0'): p.t(t)
p.line(w=29); p.t('Adm serial').t(SN).t('Terminal serial').sp(9); p.save('comm')
