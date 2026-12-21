# Акт оказания услуг (бланк заказчика)

Страница бланка в тренажёре — рендер docx заказчика (LibreOffice → PDF → PNG 150 dpi), без перевёрстки:
`Assets/ADM/Resources/ActPage.png` (бланк для заполнения) и `Assets/ADM/Textures/T_ActPaper.png` (лист на столе).
В docx шрифт Tahoma; в среде сборки его нет — подставлен DejaVu Sans Condensed (`act_fonts.conf`).
Если заказчик пришлёт PDF, сохранённый из Word, заменить обе картинки рендером этого PDF и сверить координаты полей
в `ActForm.Fields` (пункты страницы A4 595,3×841,9, снимаются pdfplumber: words/edges).
