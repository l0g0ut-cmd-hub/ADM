using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Рисует строки прошивки в текстуру, как на настоящем графическом ЖК АДМ: тёмно-синие точки 5×7
    /// на голубой подсветке, видна сетка «погашенных» точек. Одна текстура — и для 3D-экрана, и для интерфейса.
    /// </summary>
    public static class LcdRenderer
    {
        public const int Cols = 23, Rows = 8, Margin = 2, Dot = 5; // 5 текселей на точку ЖК (4 + зазор): точки плотные, как на реальном экране
        public const int MarginY = 8;   // окно ЖК v5 — 72×40 мм (фото спереди): по высоте поля больше, точки остаются квадратными
        public const int PixW = Cols * 6 + Margin * 2, PixH = Rows * 8 + MarginY * 2;
        public static readonly Color32 Back = new Color32(196, 218, 252, 255);
        public static readonly Color32 DotOff = new Color32(184, 206, 244, 255);
        public static readonly Color32 DotOn = new Color32(14, 20, 96, 255);
        public static readonly Color32 Dark = new Color32(44, 52, 58, 255);

        static Dictionary<char, int> _index;
        static Color32[] _buf;

        public static Texture2D Create()
        {
            var t = new Texture2D(PixW * Dot, PixH * Dot, TextureFormat.RGBA32, true)
            { filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp, name = "ADM LCD" };
            Render(t, null, false);
            return t;
        }

        static int Glyph(char c)
        {
            if (_index == null)
            {
                _index = new Dictionary<char, int>();
                for (int i = 0; i < LcdFont.Chars.Length; i++) _index[LcdFont.Chars[i]] = i;
            }
            if (_index.TryGetValue(c, out int g)) return g;
            if (_index.TryGetValue(char.ToUpperInvariant(c), out g)) return g;
            return _index.TryGetValue('?', out g) ? g : 0;
        }

        /// <summary>lines == null или on == false — подсветка выключена, экран тёмный.</summary>
        public static void Render(Texture2D tex, string[] lines, bool on) => Render(tex, lines, on, null);

        /// <summary>qr — строки модулей QR-кода ('1' — тёмный): справа, 1 модуль = 1 точка ЖК, строки 1–6; как на видео
        /// с реальной АДМ заголовок (строка 0) подчёркнут, над строкой 7 слева от QR — черта.</summary>
        public static void Render(Texture2D tex, string[] lines, bool on, string[] qr)
        {
            int w = PixW * Dot, h = PixH * Dot;
            if (_buf == null || _buf.Length != w * h) _buf = new Color32[w * h];
            // фон и сетка погашенных точек
            for (int py = 0; py < PixH; py++)
                for (int px = 0; px < PixW; px++)
                    Fill(px, py, w, h, on ? DotOff : Dark, on ? Back : Dark);
            if (on && lines != null)
                for (int r = 0; r < Rows && r < lines.Length; r++)
                {
                    var s = lines[r] ?? "";
                    for (int i = 0; i < Cols && i < s.Length; i++)
                    {
                        if (s[i] == ' ') continue;
                        int g = Glyph(s[i]) * 6;
                        for (int x = 0; x < 6; x++)
                        {
                            byte col = LcdFont.Data[g + x];
                            for (int y = 0; y < 8; y++)
                                if ((col & (1 << y)) != 0)
                                    Fill(Margin + i * 6 + x, MarginY + r * 8 + y, w, h, DotOn, Back);
                        }
                    }
                }
            if (on && qr != null)
            {
                int n = qr.Length, x0 = PixW - Margin - n - 1, y0 = MarginY + 8 + 1;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < qr[y].Length; x++)
                        Fill(x0 + x, y0 + y, w, h, qr[y][x] == '1' ? DotOn : DotOff, Back);
                int tl = lines[0] != null ? lines[0].Length * 6 - 1 : 0;
                for (int x = 0; x < tl; x++) Fill(Margin + x, MarginY + 8, w, h, DotOn, Back);              // подчёркивание заголовка — на точку ниже строки, чтобы не срезать «хвосты» Д
                for (int x = 0; x < x0 - Margin - 3; x++) Fill(Margin + x, MarginY + 6 * 8 + 7, w, h, DotOn, Back); // черта над нижней строкой
            }
            tex.SetPixels32(_buf);
            tex.Apply(true); // мипмапы: при уменьшении точки не «теряются», текст остаётся чётким
        }

        // точка ЖК (px, py от левого верхнего угла) → блок Dot×Dot текселей, последний ряд/столбец — зазор
        static void Fill(int px, int py, int w, int h, Color32 dot, Color32 gap)
        {
            int x0 = px * Dot, y0 = h - (py + 1) * Dot; // в текстуре Unity строка 0 — снизу
            for (int y = 0; y < Dot; y++)
            {
                int row = (y0 + y) * w;
                for (int x = 0; x < Dot; x++)
                    _buf[row + x0 + x] = (x == Dot - 1 || y == Dot - 1) ? gap : dot;
            }
        }
    }
}
