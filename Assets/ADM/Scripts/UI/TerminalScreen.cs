using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Экран и клавиши терминала Ingenico iCT220 (ПО Ingenico, Газпромбанк): ЖК 16 знаков × 4 строки, меню «Настройки» — порядок и прокрутка
    /// по видео заказчика 26.12, остальные экраны — инструкция «Описание работы с терминалом Ingenico в составе АДМ». Чеки печатает этот же терминал.
    /// </summary>
    public class TerminalScreen : MonoBehaviour
    {
        public static TerminalScreen Instance { get; private set; }
        public Renderer lcd;
        public bool Cash = true;          // работа с кассой (АДМ): «Готов к работе»; без неё — «Вставьте карту»
        public string Pass = "";          // пароль меню; пусто — подходит любой из шести цифр
        public Action<string> OnPrint;    // имя напечатанного чека

        enum St { Off, Logo, PressF, Idle, Password, Menu, Msg, Pin, Entry, Insert }
        St _st = St.Off; float _until; Action _after, _enter; string _in = "", _title = "", _hint = ""; float _typed = -9f; int _max;
        sealed class Mn { public string title; public bool center; public string[] items; public int top, sel; public Action<int> act; public Action back; }
        readonly Stack<Mn> _menu = new Stack<Mn>(); bool _dirty = true; bool _power = true; int _lastSec = -1;
        static readonly string[] Settings = { "Пин-пад", "Дата", "Время", "Сеть", "Точки доступа", "Debug", "Загрузка пар-ов", "Загрузка ПО", "Переменные", "Очистка журнала", "Печать настроек", "Удал. SSL серт.",
            "Доп. настройки", "Язык/Language", "Arcus2 Настройки", "Аркус2 стартовое| меню", "Пароль товаров", "Список кассиров", "Сервисные карты", "Telium manager", "Инфо терминала", "ASE" };
        static readonly string[] PinPad = { "Мастер ключи", "TAK ключ", "Рабочие ключи", "Тип пин-пада", "CD ключей", "Очистка ключей", "SSL ключи", "Проверка SSL кл.", "CD SSL ключей", "Диагност. ключей", "KeyLoader", "Сгенерировать| PAN ключ" };   // порядок — видео заказчика 26.12 (iCT250); последний пункт есть только при входе из сервисного меню АДМ
        static readonly string[] PinPadCashless = PinPad.Take(PinPad.Length - 1).ToArray();

        void OnEnable() { Instance = this; _st = St.Idle; _dirty = true; }

        // ------------------------------------------------------------------ состояния
        public void Power(bool on) { if (_power == on) return; _power = on; _menu.Clear(); if (on) Boot(); else { _st = St.Off; _dirty = true; } }
        public void Boot() { _menu.Clear(); Wait(St.Logo, 1.6f, () => Wait(St.PressF, 2.6f, Home)); }
        public void Home() { _menu.Clear(); _st = St.Idle; _dirty = true; }
        void Wait(St s, float sec, Action then) { _st = s; _until = AdmClock.Now + sec; _after = then; _dirty = true; }
        public void AskPassword(Action ok) { _in = ""; _st = St.Password; _enter = ok; _max = 6; _dirty = true; }
        public void AskPin(Action ok) { _in = ""; _st = St.Pin; _enter = ok; _max = 6; _dirty = true; }
        /// <summary>Ввод цифр без маски (номер карты, срок действия).</summary>
        public void Ask(string title, int max, Action ok) { _in = ""; _title = title; _st = St.Entry; _enter = ok; _max = max; _dirty = true; }
        public void Say(string text, float sec, Action then) { _title = text; Wait(St.Msg, sec <= 0 ? 1e6f : sec, then ?? Home); }
        void Open(string title, bool center, string[] items, Action<int> act, Action back) { _menu.Push(new Mn { title = title, center = center, items = items, act = act, back = back }); _st = St.Menu; _dirty = true; }
        void Back() { if (_menu.Count > 0) _menu.Pop(); if (_menu.Count > 0) _st = St.Menu; else Home(); _dirty = true; }

        public void AdminMenu() => AskPassword(OpenSettings);
        public void CashPassword() => AskPassword(CashAsk);
        public void OpenSettings() => Open("Настройки:", true, Settings, i =>
        {
            if (Settings[i] == "Пин-пад") Open("Пин-пад:", true, Cash ? PinPad : PinPadCashless, k => { if (k == 4) Print("keys"); else if (k == 11) Say("Подождите...", 2.4f, () => { _st = St.Menu; _dirty = true; Print("pan"); }); }, null);
            else if (Settings[i] == "Инфо терминала") Print("info");
            else if (Settings[i] == "Arcus2 Настройки") CashAsk();
        }, null);
        /// <summary>Чтение криптограммы: карту не вставляют, жёлтая — ввод номера и срока действия руками.</summary>
        public void Crypto() { _menu.Clear(); _st = St.Insert; _dirty = true; }
        void CashAsk() => Open("Работа с кассой?", false, new[] { "Да", "Нет" }, i =>
        {
            if (i == 1) { Cash = false; Home(); return; }
            Say("Параметры кассы|загружены", 1.6f, () => { _menu.Clear(); Open("Касса", true, new[] { "Настройки", "Сохранить" }, k => { if (k == 1) { Cash = true; Home(); } }, null); });
        }, null);
        void Print(string what) { OnPrint?.Invoke(what); }

        // ------------------------------------------------------------------ клавиши
        bool _dot; float _dotAt = -9f;
        /// <summary>Нажать клавишу: 0–9, dot, F, f1, f2, f3, f4, R (красная), Y (жёлтая), G (зелёная).</summary>
        public void Press(string k)
        {
            Push(k); if (_st == St.Off) return; float now = AdmClock.Now;
            if (k == "Y" && now - _dotAt < 0.35f) { _dotAt = -9f; Boot(); return; }          // «.» и жёлтая вместе — перезагрузка
            if (k == "dot") _dotAt = now;
            switch (_st)
            {
                case St.Insert: if (k == "Y") Ask("Номер карты:", 16, () => Ask("Срок ММГГ:", 4, () => Say("Подождите...", 2.4f, Home))); else if (k == "R") Home(); break;
                case St.PressF: if (k == "F") AskPassword(CashAsk); break;
                case St.Idle: if (!Cash && k == "5") AdminMenu(); break;
                case St.Password: case St.Pin: case St.Entry:
                    if (k.Length == 1 && char.IsDigit(k[0])) { if (_in.Length < _max) { _in += k; _typed = now; } }
                    else if (k == "Y") { if (_in.Length > 0) _in = _in.Substring(0, _in.Length - 1); _typed = -9f; }
                    else if (k == "R") { Back(); return; }
                    else if (k == "G" && _in.Length >= (_st == St.Password ? 6 : _st == St.Entry ? _max : 4) && (_st != St.Password || Pass == "" || Pass == _in)) { var e = _enter; _enter = null; e?.Invoke(); }
                    break;
                case St.Menu:
                    var m = _menu.Peek(); int n = m.items.Length;
                    if (k == "f2") { m.sel = (m.sel + 1) % n; Fit(m, true); } else if (k == "f3") { m.sel = (m.sel + n - 1) % n; Fit(m, false); }
                    else if (k == "G") m.act(m.sel); else if (k == "R") Back();
                    break;
            }
            _dirty = true;
        }
        static int Lines(string s) => s.IndexOf('|') < 0 ? 1 : 2;
        /// <summary>Прокрутка: список идёт по кругу, пункты уходят вверх целиком, пока выбранный не поместится в три строки.</summary>
        static void Fit(Mn m, bool down)
        {
            int n = m.items.Length; int Row(int top) { int r = 0, i = top; for (int c = 0; c < n; c++, i = (i + 1) % n) { if (i == m.sel) return r + Lines(m.items[i]) <= 3 ? r : -1; r += Lines(m.items[i]); if (r >= 3) return -1; } return -1; }
            if (Row(m.top) >= 0) return;
            if (!down) { m.top = m.sel; return; }
            for (int c = 0; c < n && Row(m.top) < 0; c++) m.top = (m.top + 1) % n;
        }

        sealed class Mv { public Transform t; public Vector3 p; public Quaternion q; public float at; public bool left; }
        readonly List<Mv> _mv = new List<Mv>();
        void Push(string k)
        {
            string nm = k == "f2" || k == "f3" ? "f23" : k; var t = transform.Find("TKey_" + nm); if (t == null) return;
            var m = _mv.Find(x => x.t == t); if (m == null) _mv.Add(m = new Mv { t = t, p = t.localPosition, q = t.localRotation }); m.at = AdmClock.Now; m.left = k == "f2";
        }

        void Update()
        {
            float now = AdmClock.Now;
            foreach (var m in _mv)
            {
                float u = (now - m.at) / 0.30f, d = u >= 1f ? 0f : u < 0.3f ? Mathf.SmoothStep(0, 1, u / 0.3f) : 1f - Mathf.SmoothStep(0, 1, (u - 0.45f) / 0.55f);
                m.t.localPosition = m.p + m.q * Vector3.down * (0.0009f * d); if (m.t.name == "TKey_f23") m.t.localRotation = m.q * Quaternion.Euler(0, 0, (m.left ? 2.4f : -2.4f) * d);
            }
            if ((_st == St.Logo || _st == St.PressF || _st == St.Msg) && now >= _until) { var a = _after; _after = null; a?.Invoke(); }
            if (_typed > 0 && now - _typed > 0.45f) { _typed = -9f; _dirty = true; }
            if (_st == St.Idle) { int s = AdmClock.Date.Second; if (s != _lastSec) { _lastSec = s; _dirty = true; } }
            if (_dirty) { _dirty = false; Draw(); }
        }

        // ------------------------------------------------------------------ ЖК 128×64
        const int D = 8, MX = 3, MT = 4, MB = 6, PW = 128 + 2 * MX, PH = 64 + MT + MB;
        static readonly Color32 Lit = new Color32(228, 242, 243, 255), Grid = new Color32(220, 235, 237, 255), Ink = new Color32(74, 90, 118, 255), InkG = new Color32(94, 109, 135, 255), Dead = new Color32(146, 151, 132, 255);
        readonly bool[] _px = new bool[128 * 64]; Texture2D _tex; Color32[] _buf; MaterialPropertyBlock _mpb; static Dictionary<char, int> _ix; int _glowOn = -1;

        void Text(int row, int col, string s, bool inv = false)
        {
            if (_ix == null) { _ix = new Dictionary<char, int>(); for (int i = 0; i < TermFont.Chars.Length; i++) _ix[TermFont.Chars[i]] = i; }
            for (int c = 0; c < s.Length && col + c < 16; c++)
            {
                if (!_ix.TryGetValue(s[c], out int g)) g = 0;
                for (int y = 0; y < 16; y++) for (int x = 0; x < 8; x++) if ((TermFont.Data[g * 16 + y] & (0x80 >> x)) != 0) _px[(row * 16 + y) * 128 + (col + c) * 8 + x] = !inv;
            }
        }
        void Bar(int row, int c0 = 0, int c1 = 16) { for (int y = 0; y < 16; y++) for (int x = c0 * 8; x < c1 * 8; x++) _px[(row * 16 + y) * 128 + x] = true; }
        void Center(int row, string s) => Text(row, (16 - s.Length) / 2, s);
        /// <summary>Мелкая строка 6×8 с наклоном — дата и время под «Готов к работе».</summary>
        void Small(int y0, int x0, string s)
        {
            foreach (char ch in s) { int g = LcdFont.Chars.IndexOf(ch); if (g > 0) for (int x = 0; x < 6; x++) for (int y = 0; y < 8; y++) if ((LcdFont.Data[g * 6 + x] & (1 << y)) != 0) { int X = x0 + x + (y < 4 ? 1 : 0); if (X >= 0 && X < 128) _px[(y0 + y) * 128 + X] = true; } x0 += 6; }
        }
        static readonly string[] Plug = { "..#..#..", "..#..#..", ".######.", ".######.", ".######.", "..####..", "...##...", "...##..." }, Net = { ".####...", ".#..#...", ".####...", "..##....", "..######", "......#.", "...####.", "...####." };
        void Icon(int x0, int y0, string[] s) { for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) if (s[y][x] == '#') _px[(y0 + y) * 128 + x0 + x] = true; }

        void Draw()
        {
            Array.Clear(_px, 0, _px.Length);
            switch (_st)
            {
                case St.Logo: Center(1, "ingenico"); break;
                case St.PressF: Center(0, "Для настройки"); Center(1, "Работы с кассой"); Center(2, "Нажмите 'F'"); break;
                case St.Idle: Icon(6, 4, Plug); Icon(20, 4, Net); Center(1, Cash ? "Готов  к  работе" : "Вставьте  карту"); Small(36, 7, AdmClock.Date.ToString("HH:mm:ss") + " " + AdmClock.Date.ToString("dd'/'MM'/'yyyy")); break;
                case St.Insert: Center(1, "Вставьте  карту"); break;
                case St.Password: case St.Pin: case St.Entry:
                {
                    Bar(0); Text(0, 0, _st == St.Password ? "Введите пароль:" : _st == St.Pin ? "Введите ПИН:" : _title, true); bool show = _typed > 0; string v = _st == St.Entry ? _in : new string('*', Mathf.Max(0, _in.Length - (show ? 1 : 0))) + (show ? _in.Substring(_in.Length - 1) : "");
                    if (v.Length > 15) v = v.Substring(v.Length - 15); Text(2, 0, v); Bar(2, v.Length, v.Length + 1); break;
                }
                case St.Msg: { var l = _title.Split('|'); int r0 = l.Length > 2 ? 0 : 1; for (int i = 0; i < l.Length && i < 4; i++) Center(r0 + i, l[i]); break; }
                case St.Menu:
                {
                    var m = _menu.Peek(); if (m.center) Center(0, m.title); else Text(0, 0, m.title); int r = 1, n = m.items.Length, i = m.top;
                    for (int c = 0; c < n && r < 4; c++, i = (i + 1) % n) foreach (var l in m.items[i].Split('|')) { if (r > 3) break; if (i == m.sel) Bar(r); Text(r, 0, l, i == m.sel); r++; }
                    break;
                }
            }
            Upload();
        }

        void Upload()
        {
            bool on = _st != St.Off; int W = PW * D, H = PH * D; if (_tex == null) { _tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, name = "iCT220 LCD" }; _buf = new Color32[W * H]; }
            var back = on ? Lit : Dead;
            for (int py = 0; py < PH; py++)
                for (int px = 0; px < PW; px++)
                {
                    int x = px - MX, y = py - MT; bool act = on && x >= 0 && x < 128 && y >= 0 && y < 64, ink = act && _px[y * 128 + x]; Color32 a = ink ? Ink : back, b = ink ? InkG : act ? Grid : back;
                    for (int v = 0; v < D; v++) { int o = (H - 1 - (py * D + v)) * W + px * D; for (int u = 0; u < D; u++) _buf[o + u] = u == D - 1 || v == D - 1 ? b : a; }
                }
            // скруглённые углы окна
            for (int y = 0; y < 18; y++) for (int x = 0; x < 18; x++) if ((18 - x) * (18 - x) + (18 - y) * (18 - y) > 324) { var k = new Color32(9, 10, 12, 255); _buf[y * W + x] = _buf[y * W + W - 1 - x] = _buf[(H - 1 - y) * W + x] = _buf[(H - 1 - y) * W + W - 1 - x] = k; }
            _tex.SetPixels32(_buf); _tex.Apply(true);
            if (_glowOn != (on ? 1 : 0))   // без питания подсветка клавиш гаснет
            {
                _glowOn = on ? 1 : 0; var dark = new MaterialPropertyBlock(); dark.SetColor("_EmissionColor", Color.black);
                foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.name == "Glow") r.SetPropertyBlock(on ? null : dark);
            }
            if (lcd == null) return; _mpb ??= new MaterialPropertyBlock(); lcd.GetPropertyBlock(_mpb); _mpb.SetTexture("_MainTex", _tex); _mpb.SetTexture("_EmissionMap", _tex); _mpb.SetColor("_Color", on ? new Color(0.45f, 0.45f, 0.45f) : Color.white); _mpb.SetColor("_EmissionColor", on ? new Color(0.72f, 0.74f, 0.75f) : Color.black); lcd.SetPropertyBlock(_mpb);
        }
        /// <summary>Перерисовать сразу (снимки в редакторе).</summary>
        public void Refresh() { if (_st == St.Off && _power) _st = St.Idle; Draw(); }
    }

    /// <summary>
    /// Бумага терминала: лента 57 мм выходит из щели и загибается назад, как на фото ЗИП T-06037. Чеки — Resources/Receipts/R_*.png (12 точек на мм),
    /// первой выходит верхняя строка чека.
    /// </summary>
    public class TerminalPaper : MonoBehaviour
    {
        Mesh _m; Material _mat; float _len, _from, _to, _t0, _dur; public float Length => _len; float _total = 100f; bool _run;
        public static TerminalPaper For(TerminalScreen t)
        {
            var p = t.GetComponentInChildren<TerminalPaper>(true); if (p != null) return p;
            var g = new GameObject("TermPaper"); g.transform.SetParent(t.transform, false); g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>(); return g.AddComponent<TerminalPaper>();
        }
        public static Material Sheet(string name, out float mm)
        {
            var x = Resources.Load<Texture2D>("Receipts/R_" + name); mm = x != null ? x.height / 12f : 100f; var m = new Material(Shader.Find("Standard")) { mainTexture = x }; m.SetFloat("_Glossiness", 0.12f); return m;
        }
        /// <summary>Печатать чек: длина от текущей до to мм (0 — весь чек) за dur секунд.</summary>
        public void Print(string name, float to, float dur) { _mat = Sheet(name, out _total); GetComponent<MeshRenderer>().sharedMaterial = _mat; gameObject.SetActive(true); _from = 0; _to = to <= 0 ? _total : to; _t0 = AdmClock.Now; _dur = Mathf.Max(0.01f, dur); _run = true; Build(0.1f); }
        public void Tear() { gameObject.SetActive(false); _run = false; }
        void Update()
        {
            if (!_run) return; float u = Mathf.Clamp01((AdmClock.Now - _t0) / _dur), l = Mathf.Lerp(_from, _to, u); l = u < 1f ? Mathf.Floor(l / 0.8f) * 0.8f : l;   // шаг протяжки
            if (Mathf.Abs(l - _len) > 0.01f) Build(Mathf.Max(0.1f, l)); if (u >= 1f) _run = false;
        }
        void Build(float len)
        {
            _len = len; const int N = 64; if (_m == null) { _m = new Mesh { name = "term_paper" }; _m.MarkDynamic(); GetComponent<MeshFilter>().sharedMesh = _m; }
            var v = new Vector3[(N + 1) * 4]; var uv = new Vector2[v.Length]; var t = new int[N * 12]; float s = 169.9f, y = 60.2f, a = 66f * Mathf.Deg2Rad, ds = len / N; const float w = 28.5f;
            for (int i = 0; i <= N; i++)
            {
                float at = (1f - i / (float)N) * len, V = 1f - at / _total;   // у щели — ещё не вышедшая часть, на конце — верх чека
                for (int k = 0; k < 2; k++) { v[i * 4 + k] = v[i * 4 + 2 + k] = new Vector3((k == 0 ? -w : w), y, s - 92.5f) * 0.001f; uv[i * 4 + k] = new Vector2(k, V); uv[i * 4 + 2 + k] = new Vector2(0.01f, 0.5f); }   // оборот пустой
                float q = i * ds, kap = q < 20f ? 0.001f : 0.0090f; a -= kap * ds; y += Mathf.Sin(a) * ds; s += Mathf.Cos(a) * ds;
            }
            for (int i = 0; i < N; i++) { int b = i * 4, o = i * 12; t[o] = b; t[o + 1] = b + 4; t[o + 2] = b + 1; t[o + 3] = b + 1; t[o + 4] = b + 4; t[o + 5] = b + 5; t[o + 6] = b + 2; t[o + 7] = b + 3; t[o + 8] = b + 6; t[o + 9] = b + 3; t[o + 10] = b + 7; t[o + 11] = b + 6; }
            _m.Clear(); _m.vertices = v; _m.uv = uv; _m.triangles = t; _m.RecalculateNormals(); _m.RecalculateBounds();
        }
    }
}
