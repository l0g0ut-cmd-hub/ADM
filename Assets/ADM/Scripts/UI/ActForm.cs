using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Акт оказания услуг к заявке — точная копия бланка заказчика: страница docx, отрендеренная целиком
    /// (PDF из Word заказчика, шрифт Tahoma; Resources/ActPage, 150 dpi, A4 595,25×842 pt). Поля ввода лежат ровно поверх пустых мест бланка
    /// (координаты в пунктах страницы, сняты из PDF того же документа). Камера плавно наезжает на лист на столе,
    /// «Закончить заполнение» — плавный отъезд. Заполненное хранится, пока открыт тренажёр.
    /// </summary>
    public class ActForm : MonoBehaviour
    {
        public static ActForm Instance { get; private set; }
        public static bool IsOpen => Instance != null && (Instance._open || Instance._fly != 0);
        bool _open;

        const float PW = 595.25f, PH = 842f;   // страница, пункты

        enum K { Text, Area, Pick, Check }
        struct Fld { public string key; public K kind; public Rect r; public string a, b; }
        static Fld T(string k, float x, float y, float w, float h) => new Fld { key = k, kind = K.Text, r = new Rect(x, y, w, h) };
        static Fld A(string k, float x, float y, float w, float h) => new Fld { key = k, kind = K.Area, r = new Rect(x, y, w, h) };
        static Fld C(string k, float x, float y, float w, float h) => new Fld { key = k, kind = K.Check, r = new Rect(x, y, w, h) };
        static Fld P(string k, float y0, float y1, string a, string b) => new Fld { key = k, kind = K.Pick, r = new Rect(495.4f, y0 + 0.4f, 62.9f, y1 - y0 - 0.8f), a = a, b = b };

        static readonly Fld[] Fields =
        {
            T("req", 206f, 29f, 133.5f, 12f), T("reqDate", 356.8f, 29f, 63.6f, 12f),
            T("customer", 150f, 57.5f, 395.5f, 12.8f), T("object", 150f, 76f, 395.5f, 12.8f),
            T("city", 150f, 94.8f, 395.5f, 12.8f), T("address", 150f, 113.3f, 395.5f, 12.8f),
            T("arrTime", 199f, 131.8f, 126.5f, 12.8f), T("arrDate", 383.5f, 131.8f, 162f, 12.8f),
            T("doneTime", 199f, 150.3f, 126.5f, 12.8f), T("doneDate", 383.5f, 150.3f, 162f, 12.8f),
            T("sn", 148f, 246f, 140.8f, 17f),
            A("row2", 71.8f, 263.8f, 217f, 17.2f),
            C("vyezd", 495.4f, 246f, 62.9f, 17f),   // «Выезд к месту установки» — нажатием ставится галочка
            P("anchor", 263.6f, 281.1f, "да", "нет"),
            P("door", 281.6f, 298.9f, "да", "нет"),
            P("bag", 299.4f, 316.6f, "есть", "нет"),
            P("twisted", 317.1f, 334.4f, "есть", "нет"),
            P("link", 334.9f, 352.1f, "успешно", "ошибка"),
            P("cards", 352.6f, 370.1f, "есть", "нет"),
            P("auth", 370.6f, 394.6f, "успешно", "отказ"),
            P("deposit", 395.1f, 419.4f, "успешно", "не успешно"),
            P("ready", 419.9f, 437.1f, "да", "нет"),
            T("extra1", 289.8f, 437.8f, 204.7f, 16.9f), T("extra1v", 495.4f, 437.8f, 62.9f, 16.9f),
            T("extra2", 289.8f, 455.6f, 204.7f, 16.8f), T("extra2v", 495.4f, 455.6f, 62.9f, 16.8f),
            A("works", 43f, 331f, 245.9f, 141.4f),
            T("execSign", 48f, 567f, 76.7f, 12.5f), T("execName", 134.8f, 567f, 109.1f, 12.5f),
            T("custSign", 281.6f, 567f, 76.7f, 12.5f), T("custName", 368.4f, 567f, 109.1f, 12.5f),
            A("custRemarks", 170.6f, 602.1f, 374.9f, 48.4f), A("execRemarks", 170.6f, 651.4f, 374.9f, 48.4f),
            A("recommend", 170.6f, 700.7f, 374.9f, 48.6f), A("remarks", 170.6f, 750.2f, 374.9f, 33.6f),
        };
        // «Вид работ … (нужное подчеркнуть)»: слова на бланке, по которым подчёркивается выбранное
        static readonly Rect[][] Kinds =
        {
            new[] { new Rect(101.5f, 301.4f, 83.8f, 10f) },                                     // монтаж-демонтаж
            new[] { new Rect(189.1f, 301.4f, 73.7f, 10f), new Rect(48f, 319.4f, 24f, 10f) },     // протяжка витой пары
            new[] { new Rect(78.5f, 319.4f, 82f, 10f) },                                        // работы инженера
        };

        readonly Dictionary<string, string> _v = new Dictionary<string, string>();
        readonly Dictionary<string, int> _pick = new Dictionary<string, int>();
        int _kind = -1;
        Texture2D _page, _ul, _check;
        Vector2 _scroll;
        Rect _view; float _maxScroll, _guiScale = 1f;
        // перетягивание пальцем (или мышью) по листу: сдвиг > 12 px — это прокрутка, а не нажатие
        Vector2 _dragStart; float _dragScroll0; bool _dragging, _down; int _dragFrame = -10;
        bool Dragged => Time.frameCount - _dragFrame < 4;   // палец только что листал бланк: это не нажатие на поле

        void DragScroll()
        {
            if (!_open) { _down = _dragging = false; return; }
            bool pressed; Vector2 pos;
            if (Input.touchCount > 0) { var t = Input.GetTouch(0); pos = t.position; pressed = t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled; }
            else { pos = Input.mousePosition; pressed = Input.GetMouseButton(0); }
            var gui = new Vector2(pos.x, Screen.height - pos.y) / _guiScale;
            if (pressed && !_down) { _down = true; _dragging = false; _dragStart = gui; _dragScroll0 = _scroll.y; if (!_view.Contains(gui)) _down = false; return; }
            if (!pressed) { _down = _dragging = false; return; }
            if (!_down) return;
            float dy = gui.y - _dragStart.y;
            if (!_dragging && Mathf.Abs(dy) * _guiScale > 12f) { _dragging = true; GUI.FocusControl(null); }
            if (_dragging) _dragFrame = Time.frameCount;
            if (_dragging) _scroll.y = Mathf.Clamp(_dragScroll0 - dy, 0f, _maxScroll);
        }

        public static void Open()
        {
            if (Instance == null) Instance = new GameObject("ActForm").AddComponent<ActForm>();
            if (Instance._open || Instance._fly != 0 || MaiApp.IsOpen || CameraFocus.Active) return;
            Instance.StartFly(1);
        }

        void Awake() { Instance = this; }

        // ------------------------------------------------------------------ наезд камеры на лист и отъезд
        int _fly; float _flyT, _fadeIn = 1f;
        const float FlyTime = 0.9f;
        Vector3 _camPos0, _paperPos; Quaternion _camRot0, _paperRot;
        OrbitCamera _orbit;

        bool PaperPose(Camera cam, out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = default;
            var p = FindAnyObjectByType<PaperTarget>(); if (p == null) return false;
            var r = p.GetComponent<Renderer>();
            var b = r != null ? r.bounds : new Bounds(p.transform.position, new Vector3(0.21f, 0.004f, 0.297f));
            float vf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float d = Mathf.Max(b.size.z * 0.5f / vf, b.size.x * 0.5f / (vf * cam.aspect)) * 1.05f;
            pos = b.center + Vector3.up * d;
            rot = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            return true;
        }

        void StartFly(int dir)
        {
            var cam = Camera.main;
            if (cam == null || !PaperPose(cam, out var pp, out var pr)) { _open = dir > 0; _fly = 0; _fadeIn = 1f; return; }
            _paperPos = pp; _paperRot = pr;
            if (dir > 0)
            {
                _camPos0 = cam.transform.position; _camRot0 = cam.transform.rotation;
                _orbit = cam.GetComponent<OrbitCamera>();
                if (_orbit != null) _orbit.enabled = false;
            }
            _fly = dir; _flyT = 0f;
        }

        void Finish() { _open = false; GUI.FocusControl(null); StartFly(-1); }

        void Update()
        {
            DragScroll();
            if (_fly == 0) { if (_open && _fadeIn < 1f) _fadeIn = Mathf.Min(1f, _fadeIn + AdmClock.Dt / 0.3f); return; }
            var cam = Camera.main; if (cam == null) { _fly = 0; return; }
            _flyT += AdmClock.Dt / FlyTime;
            float u = Mathf.Clamp01(_flyT), k = u * u * u * (u * (u * 6f - 15f) + 10f);
            if (_fly < 0) k = 1f - k;
            var p = Vector3.Lerp(_camPos0, _paperPos, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.05f;
            cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(_camRot0, _paperRot, k));
            if (_flyT < 1f) return;
            if (_fly > 0) { _open = true; _fadeIn = 0f; }
            else { cam.transform.SetPositionAndRotation(_camPos0, _camRot0); if (_orbit != null) _orbit.enabled = true; }
            _fly = 0;
        }

        // ------------------------------------------------------------------ бланк
        GUIStyle _in, _inArea, _pickSt, _btn, _bg;
        static Texture2D Px(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        /// <summary>Галочка ✔ текстурой (в шрифте IMGUI на телефоне этого знака нет — был бы «тофу»).</summary>
        static Texture2D CheckTex(Color ink)
        {
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 a = new Vector2(10, 34), b = new Vector2(26, 16), c = new Vector2(55, 52);
            float Seg(Vector2 p, Vector2 p0, Vector2 p1) { var d = p1 - p0; float u = Mathf.Clamp01(Vector2.Dot(p - p0, d) / d.sqrMagnitude); return (p - (p0 + d * u)).magnitude; }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float dist = Mathf.Min(Seg(p, a, b), Seg(p, b, c));
                    t.SetPixel(x, y, new Color(ink.r, ink.g, ink.b, Mathf.Clamp01(5.5f - dist)));
                }
            t.Apply(); return t;
        }

        void OnGUI()
        {
            if (!_open || AdmClock.Film) return;
            if (_page == null) _page = Resources.Load<Texture2D>("ActPage");
            if (_ul == null) _ul = Px(new Color(0.1f, 0.2f, 0.65f));
            float s = Mathf.Clamp(Screen.height / 520f, 0.8f, 3.5f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.depth = -12;
            GUI.color = new Color(1, 1, 1, _fadeIn);
            float W = Screen.width / s, H = Screen.height / s;
            // лист по ширине (крупный кегль), прокрутка ползунком или пальцем по листу; кнопка — справа от листа
            float k = Mathf.Min(760f, W - 200f) / PW, pw = PW * k, ph = PH * k;
            Styles(k);
            GUI.Box(new Rect(0, 0, W, H), GUIContent.none, _bg);
            float px0 = Mathf.Max(4f, (W - pw - 196f) / 2f);
            _view = new Rect(px0, 4f, pw + 16f, H - 8f); _maxScroll = Mathf.Max(0f, ph - (H - 8f)); _guiScale = s;
            _scroll.y = Mathf.Clamp(_scroll.y, 0f, _maxScroll);
            _scroll = GUI.BeginScrollView(_view, _scroll, new Rect(0, 0, pw, ph), false, true);
            Page(k);
            GUI.EndScrollView();
            float bx = px0 + pw + 30f, bw = Mathf.Min(170f, W - bx - 6f);
            if (GUI.Button(new Rect(bx, H - 52f, bw, 44f), "Закончить\nзаполнение", _btn)) Finish();
        }

        static readonly Color Ink = new Color(0.07f, 0.17f, 0.55f);

        void Styles(float k)
        {
            int fs = Mathf.Max(5, Mathf.RoundToInt(9.5f * k));          // кегль заполнения = кеглю бланка (Tahoma 9,5 pt)
            var ink = Ink;
            if (_in == null || _in.fontSize != fs)
            {
                var none = Px(new Color(1, 1, 1, 0));
                var foc = Px(new Color(0.75f, 0.85f, 1f, 0.35f));
                _in = new GUIStyle(GUI.skin.textField) { fontSize = fs, padding = new RectOffset(2, 2, 0, 0), alignment = TextAnchor.LowerLeft, clipping = TextClipping.Clip };
                _in.normal.background = none; _in.normal.textColor = ink; _in.hover.background = none; _in.hover.textColor = ink;
                _in.focused.background = foc; _in.focused.textColor = ink; _in.active.background = foc; _in.active.textColor = ink;
                _inArea = new GUIStyle(_in) { wordWrap = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(3, 3, 2, 2) };
                _pickSt = new GUIStyle(_in) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _btn = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
                _btn.normal.background = Px(new Color(0.16f, 0.4f, 0.75f)); _btn.normal.textColor = Color.white;
                _btn.hover.background = Px(new Color(0.2f, 0.45f, 0.82f)); _btn.hover.textColor = Color.white;
                _btn.active.background = Px(new Color(0.12f, 0.32f, 0.62f)); _btn.active.textColor = Color.white;
                _bg = new GUIStyle(); _bg.normal.background = Px(new Color(0.12f, 0.12f, 0.13f, 0.92f));
            }
        }

        /// <summary>Страница бланка с полями; k — пикселей на пункт, левый верхний угол в (0, 0).</summary>
        void Page(float k)
        {
            float pw = PW * k, ph = PH * k; var ink = Ink;
            if (_page != null) GUI.DrawTexture(new Rect(0, 0, pw, ph), _page, ScaleMode.StretchToFill);
            Rect R(Rect r) => new Rect(r.x * k, r.y * k, r.width * k, r.height * k);

            foreach (var f in Fields)
            {
                _v.TryGetValue(f.key, out var val); if (val == null) val = "";
                switch (f.kind)
                {
                    case K.Text: _v[f.key] = WebText.Field(R(f.r), val, _in, "act_" + f.key, false, Dragged); break;
                    case K.Area: _v[f.key] = WebText.Field(R(f.r), val, _inArea, "act_" + f.key, true, Dragged); break;
                    case K.Check:
                        bool on = _pick.TryGetValue(f.key, out var cv) && cv == 1;
                        if (GUI.Button(R(f.r), GUIContent.none, GUIStyle.none)) _pick[f.key] = on ? 0 : 1;
                        if (on)
                        {
                            if (_check == null) _check = CheckTex(ink);
                            var cr = R(f.r); float sz = cr.height * 0.9f;
                            GUI.DrawTexture(new Rect(cr.center.x - sz / 2f, cr.center.y - sz / 2f, sz, sz), _check);
                        }
                        break;
                    default:
                        int p = _pick.TryGetValue(f.key, out var pv) ? pv : -1;
                        if (GUI.Button(R(f.r), p == 0 ? f.a : p == 1 ? f.b : "", _pickSt)) _pick[f.key] = p == -1 ? 0 : p == 0 ? 1 : -1;
                        break;
                }
            }
            // вид работ: нажатие по слову на бланке — подчеркнуть, повторное — снять
            for (int i = 0; i < Kinds.Length; i++)
            {
                bool hit = false;
                foreach (var r in Kinds[i]) if (GUI.Button(R(new Rect(r.x, r.y - 1f, r.width, r.height + 2f)), GUIContent.none, GUIStyle.none)) hit = true;
                if (hit) _kind = _kind == i ? -1 : i;
                if (_kind == i)
                    foreach (var r in Kinds[i]) GUI.DrawTexture(new Rect(r.x * k, (r.yMax + 0.6f) * k, r.width * k, Mathf.Max(1.5f, 0.9f * k)), _ul);
            }
        }

        // ------------------------------------------------------------------ съёмка ролика: бланк заполняется прямо на листе
        internal static ActForm FilmOpen()
        {
            if (Instance == null) Instance = new GameObject("ActForm").AddComponent<ActForm>();
            return Instance;
        }
        internal void FilmSet(string key, string v) => _v[key] = v;
        internal void FilmPick(string key, int v) => _pick[key] = v;
        internal void FilmKind(int i) => _kind = i;
        internal void FilmDraw(float k)
        {
            if (_page == null) _page = Resources.Load<Texture2D>("ActPage");
            if (_ul == null) _ul = Px(new Color(0.1f, 0.2f, 0.65f));
            GUI.matrix = Matrix4x4.identity; GUI.color = Color.white;
            Styles(k); _in.fontStyle = _inArea.fontStyle = FontStyle.Bold; Page(k);   // издалека тонкие буквы не читаются
        }
    }
}
