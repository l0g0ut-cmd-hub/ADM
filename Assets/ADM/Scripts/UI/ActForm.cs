using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Акт оказания услуг к заявке — точная копия бланка заказчика: страница docx, отрендеренная целиком
    /// (Resources/ActPage, 150 dpi, A4 595,3×841,9 pt). Поля ввода лежат ровно поверх пустых мест бланка
    /// (координаты в пунктах страницы, сняты из PDF того же документа). Камера плавно наезжает на лист на столе,
    /// «Закончить заполнение» — плавный отъезд. Заполненное хранится, пока открыт тренажёр.
    /// </summary>
    public class ActForm : MonoBehaviour
    {
        public static ActForm Instance { get; private set; }
        public static bool IsOpen => Instance != null && (Instance._open || Instance._fly != 0);
        bool _open;

        const float PW = 595.3f, PH = 841.9f;   // страница, пункты

        enum K { Text, Area, Pick }
        struct Fld { public string key; public K kind; public Rect r; public string a, b; }
        static Fld T(string k, float x, float y, float w, float h) => new Fld { key = k, kind = K.Text, r = new Rect(x, y, w, h) };
        static Fld A(string k, float x, float y, float w, float h) => new Fld { key = k, kind = K.Area, r = new Rect(x, y, w, h) };
        static Fld P(string k, float y0, float y1, string a, string b) => new Fld { key = k, kind = K.Pick, r = new Rect(495.3f, y0 + 0.5f, 62.8f, y1 - y0 - 1f), a = a, b = b };

        static readonly Fld[] Fields =
        {
            T("req", 200.5f, 29f, 98f, 12f), T("reqDate", 316.6f, 29f, 45f, 12f),
            T("customer", 150f, 57f, 395f, 12.5f), T("object", 150f, 75.2f, 395f, 12.5f),
            T("city", 150f, 93.4f, 395f, 12.5f), T("address", 150f, 111.5f, 395f, 12.5f),
            T("arrTime", 195f, 129.7f, 130f, 12.5f), T("arrDate", 360f, 129.7f, 185f, 12.5f),
            T("doneTime", 150f, 147.8f, 175f, 12.5f), T("doneDate", 360f, 147.8f, 185f, 12.5f),
            T("sn", 149f, 242.3f, 139.5f, 16.3f),
            A("row2", 72f, 259.6f, 216.6f, 22.8f),
            T("vyezd", 495.3f, 242.3f, 62.8f, 16.3f),
            P("anchor", 259.1f, 282.9f, "да", "нет"),
            P("door", 282.9f, 300.2f, "да", "нет"),
            P("bag", 300.2f, 317.5f, "есть", "нет"),
            P("twisted", 317.5f, 334.8f, "есть", "нет"),
            P("link", 334.8f, 352.1f, "успешно", "ошибка"),
            P("cards", 352.1f, 369.4f, "есть", "нет"),
            P("auth", 369.4f, 393.2f, "успешно", "отказ"),
            P("deposit", 393.2f, 417.0f, "успешно", "не успешно"),
            P("ready", 417.0f, 434.3f, "да", "нет"),
            T("extra1", 289.7f, 434.6f, 204.8f, 16.7f), T("extra1v", 495.3f, 434.6f, 62.8f, 16.7f),
            T("extra2", 289.7f, 451.9f, 204.8f, 16.7f), T("extra2v", 495.3f, 451.9f, 62.8f, 16.7f),
            A("works", 43.5f, 331f, 245.4f, 137.6f),
            T("execSign", 48f, 560f, 63f, 12f), T("execName", 119.6f, 560f, 90f, 12f),
            T("custSign", 281.6f, 560f, 63f, 12f), T("custName", 353.2f, 560f, 90f, 12f),
            A("custRemarks", 171f, 595f, 374.5f, 48f), A("execRemarks", 171f, 643.8f, 374.5f, 48f),
            A("recommend", 171f, 692.6f, 374.5f, 48f), A("remarks", 171f, 741.4f, 374.5f, 33.4f),
        };
        // «Вид работ … (нужное подчеркнуть)»: слова на бланке, по которым подчёркивается выбранное
        static readonly Rect[][] Kinds =
        {
            new[] { new Rect(102.5f, 302f, 87f, 10f) },                                         // монтаж-демонтаж
            new[] { new Rect(190.5f, 302f, 81.3f, 10f), new Rect(48f, 319.5f, 24.5f, 10f) },     // протяжка витой пары
            new[] { new Rect(78.1f, 319.5f, 85.5f, 10f) },                                      // работы инженера
        };

        readonly Dictionary<string, string> _v = new Dictionary<string, string>();
        readonly Dictionary<string, int> _pick = new Dictionary<string, int>();
        int _kind = -1;
        Vector2 _scroll;
        Texture2D _page, _ul;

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
            if (_fly == 0) { if (_open && _fadeIn < 1f) _fadeIn = Mathf.Min(1f, _fadeIn + Time.unscaledDeltaTime / 0.3f); return; }
            var cam = Camera.main; if (cam == null) { _fly = 0; return; }
            _flyT += Time.unscaledDeltaTime / FlyTime;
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

        void OnGUI()
        {
            if (!_open) return;
            if (_page == null) _page = Resources.Load<Texture2D>("ActPage");
            if (_ul == null) _ul = Px(new Color(0.1f, 0.2f, 0.65f));
            float s = Mathf.Clamp(Screen.height / 520f, 0.8f, 3.5f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.depth = -12;
            GUI.color = new Color(1, 1, 1, _fadeIn);
            float W = Screen.width / s, H = Screen.height / s;
            float pw = Mathf.Min(W - 24, 760f), k = pw / PW, ph = PH * k;
            int fs = Mathf.Max(6, Mathf.RoundToInt(9.5f * k));          // кегль заполнения = кеглю бланка (9,5 pt)
            var ink = new Color(0.07f, 0.17f, 0.55f);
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
            GUI.Box(new Rect(0, 0, W, H), GUIContent.none, _bg);
            var view = new Rect((W - pw - 16) / 2f, 4, pw + 16, H - 44);
            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0, 0, pw, ph), false, true);
            if (_page != null) GUI.DrawTexture(new Rect(0, 0, pw, ph), _page, ScaleMode.StretchToFill);
            Rect R(Rect r) => new Rect(r.x * k, r.y * k, r.width * k, r.height * k);

            foreach (var f in Fields)
            {
                _v.TryGetValue(f.key, out var val); if (val == null) val = "";
                switch (f.kind)
                {
                    case K.Text: _v[f.key] = GUI.TextField(R(f.r), val, _in); break;
                    case K.Area: _v[f.key] = GUI.TextArea(R(f.r), val, _inArea); break;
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
            GUI.EndScrollView();
            if (GUI.Button(new Rect((W - 230) / 2f, H - 36, 230, 30), "Закончить заполнение", _btn)) Finish();
        }
    }
}
