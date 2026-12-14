#!/usr/bin/env python3
"""Генератор Assets/ADM/Scripts/UI/LcdFont.cs: глифы 5×7 в знакоместе 6×8 для ЖК 128×64 АДМ.
Буквы и цифры — из растрового X11-шрифта koi6x10 (пакет xfonts-cyrillic), «», ▶, ■, : и т.п. — вручную."""
import gzip, io, os
from PIL import PcfFontFile, ImageFont, Image, ImageDraw
SRC = "/usr/share/fonts/X11/cyrillic/koi6x10.pcf.gz"
pf = PcfFontFile.PcfFontFile(io.BytesIO(gzip.open(SRC).read()), "iso8859-1"); pf.save("/tmp/koi6x10")
font = ImageFont.load("/tmp/koi6x10.pil")
chars = (" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`|~"
         "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяabcdefghijklmnopqrstuvwxyz")
def bits(ch):
    im = Image.new('L', (6, 10), 0); d = ImageDraw.Draw(im); d.text((0, 0), ch.encode('koi8-r').decode('latin-1'), font=font, fill=255)
    px = im.load(); return [[1 if px[x, y] else 0 for x in range(6)] for y in range(8)]
hand = {
 ':': ["......","......","..##..","..##..","......","..##..","..##..","......"],
 '.': ["......","......","......","......","......","..##..","..##..","......"],
 ',': ["......","......","......","......","......","..##..","...#..","..#..."],
 '«': ["......","......","..#..#",".#..#.","#..#..",".#..#.","..#..#","......"],
 '»': ["......","......","#..#..",".#..#.","..#..#",".#..#.","#..#..","......"],
 '▶': ["......",".#....",".##...",".###..",".####.",".###..",".##...",".#...."],
 '■': ["......","......",".####.",".####.",".####.",".####.","......","......"],
 '◀': ["......","....#.","...##.","..###.",".####.","..###.","...##.","....#."],
 '▲': ["......","......","...#..","..###.",".#####","......","......","......"],
 '▼': ["......","......",".#####","..###.","...#..","......","......","......"],
}
g = {c: bits(c) for c in chars}
for c, rows in hand.items(): g[c] = [[1 if ch == '#' else 0 for ch in r] for r in rows]
keys = "".join(g.keys()); data = []
for c in keys:
    for x in range(6): data.append(sum(1 << y for y in range(8) if g[c][y][x]))
cs = keys.replace("\\", "\\\\").replace("\"", "\\\"")
body = ",\n            ".join(", ".join(str(v) for v in data[i:i+24]) for i in range(0, len(data), 24))
open("Assets/ADM/Scripts/UI/LcdFont.cs", "w").write(f'''namespace Adm
{{
    /// <summary>
    /// Шрифт графического ЖК 128×64 АДМ: знакоместо 6×8, глифы 5×7 (сгенерировано tools/art/make_lcd_font.py
    /// из X11 koi6x10 + ручные «», ▶, ■, :). Байт на столбец, бит y — строка y сверху.
    /// </summary>
    public static class LcdFont
    {{
        public const string Chars = "{cs}";
        public static readonly byte[] Data =
        {{
            {body}
        }};
    }}
}}
''')
