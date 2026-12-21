"""Лист на столе — бланк «Акт оказания услуг к заявке» (по docx заказчика): печатный вид A4 для 3D-листа."""
from PIL import Image, ImageDraw, ImageFont
W, H = 840, 1188
im = Image.new('RGB', (W, H), (247, 246, 241)); d = ImageDraw.Draw(im)
F = '/usr/share/fonts/truetype/dejavu/'
f = lambda s, b=False: ImageFont.truetype(F + ('DejaVuSans-Bold.ttf' if b else 'DejaVuSans.ttf'), s)
ink = (30, 30, 34); line = (90, 90, 95)
d.text((W // 2, 60), 'Акт оказания услуг к заявке №________ от ________', font=f(24, True), fill=ink, anchor='mm')
y = 110
for lab in ['Заказчик', 'Название объекта', 'Город', 'Адрес']:
    d.text((50, y), lab, font=f(17), fill=ink); d.line((260, y + 20, W - 50, y + 20), fill=line, width=1); y += 38
for lab in ['Время прибытия на объект', 'Время исполнения']:
    d.text((50, y), lab, font=f(17), fill=ink); d.line((300, y + 20, 440, y + 20), fill=line)
    d.text((460, y), 'Дата', font=f(17), fill=ink); d.line((510, y + 20, W - 50, y + 20), fill=line); y += 38
y += 6
d.text((50, y), 'Исполнитель оказывает, а Заказчик принимает и обязуется оплатить следующие работы и услуги:', font=f(13), fill=ink); y += 30
x0, x1, x2, x3 = 50, 90, 470, W - 50; ty = y
rows = [70, 40, 34, 34, 34, 34, 34, 34, 34, 34]
d.rectangle((x0, ty, x3, ty + 60 + sum(rows)), outline=line, width=2)
d.line((x0, ty + 60, x3, ty + 60), fill=line, width=2); d.line((x1, ty, x1, ty + 60 + sum(rows)), fill=line); d.line((x2, ty, x2, ty + 60 + sum(rows)), fill=line)
d.text((x0 + 12, ty + 20), '№', font=f(15, True), fill=ink)
d.multiline_text((x1 + 8, ty + 8), 'Оборудование, серийный номер,\nнеисправность, причина возникновения', font=f(14, True), fill=ink)
d.multiline_text((x2 + 8, ty + 8), 'Состояние АДМ после\nвыполненных работ.', font=f(14, True), fill=ink)
cy = ty + 60
d.text((x0 + 14, cy + 10), '1', font=f(15), fill=ink); d.multiline_text((x1 + 8, cy + 8), 'АДМ Moniron 6\nВыезд к месту установки', font=f(14), fill=ink)
d.text((x0 + 14, cy + 80), '2', font=f(15), fill=ink)
d.multiline_text((x1 + 8, cy + 78), 'Установлены детали/выполненные работы\n\n\n\n\n\nВид работ: монтаж-демонтаж/протяжка\nвитой пары/ работы инженера', font=f(13), fill=ink)
st = ['АДМ закреплён к полу анкерами (да/нет)', 'Дверь сейфа открыта (да/нет)', 'Мешок в сейфе (есть/нет)', 'Витая пара (есть/нет)',
      'Тест связи (успешно/ошибка)', 'Карты кассира (есть/нет)', 'Авторизация картой кассира', 'Тестовое внесение с кассиром', 'АДМ готов к работе (да/нет)']
yy = cy + 8
for s in st:
    d.text((x2 + 8, yy), s, font=f(12), fill=ink); yy += 38; d.line((x2, yy - 6, x3, yy - 6), fill=(170, 170, 172))
y = ty + 60 + sum(rows) + 16
d.multiline_text((50, y), 'Вышеперечисленные работы (услуги) выполнены полностью и в срок. Заказчик претензий по объему, качеству\n'
                 'и срокам выполнения работ (оказания услуг) не имеет. Настоящий Акт составлен в двух экземплярах, один из\n'
                 'которых находится у Исполнителя, второй – у Заказчика. Акт не является бухгалтерским документом.', font=f(11), fill=ink, spacing=4)
y += 70
d.text((50, y), 'Исполнитель (работу выполнил):', font=f(14, True), fill=ink); d.text((450, y), 'Заказчик (работу принял):', font=f(14, True), fill=ink)
y += 36; d.text((50, y), '______________ / ____________________', font=f(14), fill=ink); d.text((450, y), '_____________ / _______________', font=f(14), fill=ink)
y += 48
for lab in ['Замечания заказчика к выполнению работ', 'Замечания исполнителя по нарушениям условий эксплуатации', 'Рекомендации исполнителя по дальнейшей работе']:
    d.text((50, y), lab, font=f(13, True), fill=ink); d.line((50, y + 36, W - 50, y + 36), fill=line); y += 50
im.save('Assets/ADM/Textures/T_ActPaper.png')
print('ok', y)
