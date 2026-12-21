using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Акт оказания услуг к заявке (бланк заказчика, docx): шапка заявки и объекта, время прибытия и исполнения,
    /// таблица работ с выбором вида работ, состояние АДМ после работ (пары вариантов), подписи и замечания.
    /// Камера плавно наезжает на лист на столе, по «Закончить заполнение» — плавно отъезжает обратно.
    /// Заполненное хранится, пока открыт тренажёр.
    /// </summary>
    public class ActForm : MonoBehaviour
    {
        public static ActForm Instance { get; private set; }
        public static bool IsOpen => Instance != null && (Instance._open || Instance._fly != 0);

        bool _open;

        // ---- поля бланка
        string _req = "", _reqDate = "", _customer = "", _object = "", _city = "", _address = "";
        string _arrTime = "", _arrDate = "", _doneTime = "", _doneDate = "";
        string _sn = "", _works = "";
        int _kind = -1;                         // вид работ: 0 монтаж-демонтаж, 1 протяжка витой пары, 2 работы инженера
        readonly string[] _kinds = { "монтаж-демонтаж", "протяжка витой пары", "работы инженера" };
        static readonly (string q, string a, string b)[] States =
        {
            ("АДМ закреплён к полу анкерами", "да", "нет"),
            ("Дверь сейфа открыта", "да", "нет"),
            ("Мешок в сейфе", "есть", "нет"),
            ("Витая пара", "есть", "нет"),
            ("Тест связи", "успешно", "ошибка"),
            ("Карты кассира", "есть", "нет"),
            ("Авторизация картой кассира", "успешно", "отказ"),
            ("Тестовое внесение с кассиром", "успешно", "не успешно"),
            ("АДМ готов к работе", "да", "нет"),
        };
        readonly int[] _state = new int[States.Length];   // −1 не отмечено, 0 первый вариант, 1 второй
        string _execSign = "", _execName = "", _custSign = "", _custName = "";
        string _custRemarks = "", _execRemarks = "", _recommend = "", _remarks = "";
        Vector2 _scroll;

        public static void Open()
        {
            if (Instance == null) Instance = new GameObject("ActForm").AddComponent<ActForm>();
            if (Instance._open || Instance._fly != 0 || MaiApp.IsOpen || CameraFocus.Active) return;
            Instance.StartFly(1);
        }

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < _state.Length; i++) _state[i] = -1;
        }

        // ------------------------------------------------------------------ наезд камеры на лист и отъезд
        int _fly; float _flyT, _fadeIn = 1f;
        const float FlyTime = 0.9f;
        Vector3 _camPos0, _paperPos; Quaternion _camRot0, _paperRot;
        OrbitCamera _orbit;

        bool PaperPose(Camera cam, out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = default;
            var p = FindAnyObjectByType<PaperTarget>(); if (p == null) return false;
            var t = p.transform;
            var r = t.GetComponent<Renderer>();
            var b = r != null ? r.bounds : new Bounds(t.position, new Vector3(0.21f, 0.004f, 0.297f));
            float h = b.size.z, w = b.size.x;
            float vf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float d = Mathf.Max(h * 0.5f / vf, w * 0.5f / (vf * cam.aspect)) * 1.05f;
            pos = b.center + Vector3.up * d;
            rot = Quaternion.LookRotation(Vector3.down, Vector3.forward);   // верх листа — от сидящего за столом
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
            float u = Mathf.Clamp01(_flyT), k = u * u * u * (u * (u * 6f - 15f) + 10f);   // плавный разгон и остановка
            if (_fly < 0) k = 1f - k;
            var p = Vector3.Lerp(_camPos0, _paperPos, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.05f;
            cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(_camRot0, _paperRot, k));
            if (_flyT < 1f) return;
            if (_fly > 0) { _open = true; _fadeIn = 0f; }
            else { cam.transform.SetPositionAndRotation(_camPos0, _camRot0); if (_orbit != null) _orbit.enabled = true; }
            _fly = 0;
        }

        // ------------------------------------------------------------------ бланк
        GUIStyle _paper, _txt, _bold, _title, _small, _field, _area, _opt, _optOn, _btn, _cell;
        float _s = 1f;

        static Texture2D Px(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (_paper != null) return;
            var ink = new Color(0.08f, 0.08f, 0.1f);
            _paper = new GUIStyle { normal = { background = Px(new Color(0.985f, 0.983f, 0.975f)) }, padding = new RectOffset(18, 18, 14, 14) };
            _txt = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, normal = { textColor = ink } };
            _small = new GUIStyle(_txt) { fontSize = 9 };
            _bold = new GUIStyle(_txt) { fontStyle = FontStyle.Bold };
            _title = new GUIStyle(_bold) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            _field = new GUIStyle(GUI.skin.textField) { fontSize = 11, normal = { background = Px(new Color(0.93f, 0.95f, 1f)), textColor = new Color(0.05f, 0.15f, 0.5f) },
                focused = { background = Px(new Color(0.88f, 0.92f, 1f)), textColor = new Color(0.05f, 0.15f, 0.5f) }, padding = new RectOffset(4, 4, 3, 3) };
            _area = new GUIStyle(_field) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            _opt = new GUIStyle(GUI.skin.button) { fontSize = 10, normal = { background = Px(new Color(0.92f, 0.92f, 0.92f)), textColor = ink },
                hover = { background = Px(new Color(0.88f, 0.88f, 0.9f)), textColor = ink }, padding = new RectOffset(6, 6, 3, 3) };
            _optOn = new GUIStyle(_opt) { fontStyle = FontStyle.Bold, normal = { background = Px(new Color(0.75f, 0.84f, 1f)), textColor = new Color(0.05f, 0.15f, 0.5f) },
                hover = { background = Px(new Color(0.75f, 0.84f, 1f)), textColor = new Color(0.05f, 0.15f, 0.5f) } };
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { background = Px(new Color(0.16f, 0.4f, 0.75f)), textColor = Color.white },
                hover = { background = Px(new Color(0.2f, 0.45f, 0.82f)), textColor = Color.white }, active = { background = Px(new Color(0.12f, 0.32f, 0.62f)), textColor = Color.white } };
            _cell = new GUIStyle { normal = { background = Px(new Color(0.94f, 0.94f, 0.93f)) }, padding = new RectOffset(6, 6, 4, 4), margin = new RectOffset(0, 0, 2, 2) };
        }

        string F(string v, float w) => GUILayout.TextField(v ?? "", _field, GUILayout.Width(w));
        string Row(string label, string v, float lw, float fw)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _txt, GUILayout.Width(lw));
            v = F(v, fw);
            GUILayout.EndHorizontal();
            return v;
        }
        string Area(string label, string v, float w, float h)
        {
            GUILayout.Label(label, _bold);
            return GUILayout.TextArea(v ?? "", _area, GUILayout.Width(w), GUILayout.Height(h));
        }
        int Pick(int cur, string a, string b)
        {
            if (GUILayout.Button(a, cur == 0 ? _optOn : _opt, GUILayout.ExpandWidth(false))) cur = cur == 0 ? -1 : 0;
            if (GUILayout.Button(b, cur == 1 ? _optOn : _opt, GUILayout.ExpandWidth(false))) cur = cur == 1 ? -1 : 1;
            return cur;
        }

        void OnGUI()
        {
            if (!_open) return;
            Styles();
            _s = Mathf.Clamp(Screen.height / 520f, 0.8f, 3.5f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_s, _s, 1f));
            GUI.depth = -12;
            GUI.color = new Color(1, 1, 1, _fadeIn);
            float W = Screen.width / _s, H = Screen.height / _s;
            float pw = Mathf.Min(W - 20, 560), px = (W - pw) / 2f;
            var area = new Rect(px, 6, pw, H - 46);
            GUI.Box(area, GUIContent.none, _paper);
            GUILayout.BeginArea(new Rect(area.x + 14, area.y + 8, area.width - 28, area.height - 12));
            _scroll = GUILayout.BeginScrollView(_scroll, false, true);
            float cw = pw - 60;

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("Акт оказания услуг к заявке №", _title, GUILayout.ExpandWidth(false));
            _req = F(_req, 90);
            GUILayout.Label("от", _title, GUILayout.ExpandWidth(false));
            _reqDate = F(_reqDate, 80);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            float lw = 150, fw = cw - lw - 8;
            _customer = Row("Заказчик", _customer, lw, fw);
            _object = Row("Название объекта", _object, lw, fw);
            _city = Row("Город", _city, lw, fw);
            _address = Row("Адрес", _address, lw, fw);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Время прибытия на объект", _txt, GUILayout.Width(lw)); _arrTime = F(_arrTime, 70);
            GUILayout.Label("Дата", _txt, GUILayout.Width(34)); _arrDate = F(_arrDate, 90);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Время исполнения", _txt, GUILayout.Width(lw)); _doneTime = F(_doneTime, 70);
            GUILayout.Label("Дата", _txt, GUILayout.Width(34)); _doneDate = F(_doneDate, 90);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            GUILayout.Label("Исполнитель оказывает, а Заказчик принимает и обязуется оплатить следующие работы и услуги:", _txt);
            // таблица: № | оборудование и работы | состояние АДМ после работ
            GUILayout.BeginVertical(_cell);
            GUILayout.Label("№ 1.  Оборудование, серийный номер, неисправность, причина возникновения неисправности", _bold);
            GUILayout.BeginHorizontal();
            GUILayout.Label("АДМ Moniron 6, серийный №", _txt, GUILayout.Width(lw)); _sn = F(_sn, fw);
            GUILayout.EndHorizontal();
            GUILayout.Label("Выезд к месту установки", _txt);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_cell);
            GUILayout.Label("№ 2.  Установлены детали / выполненные работы", _bold);
            _works = GUILayout.TextArea(_works ?? "", _area, GUILayout.Width(cw - 12), GUILayout.Height(70));
            GUILayout.Label("Вид работ (нужное подчеркнуть):", _txt);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < _kinds.Length; i++)
                if (GUILayout.Button(_kinds[i], _kind == i ? _optOn : _opt, GUILayout.ExpandWidth(false))) _kind = _kind == i ? -1 : i;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_cell);
            GUILayout.Label("Состояние АДМ после выполненных работ", _bold);
            for (int i = 0; i < States.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(States[i].q, _txt, GUILayout.Width(Mathf.Min(260, cw - 170)));
                _state[i] = Pick(_state[i], States[i].a, States[i].b);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
            GUILayout.Space(6);

            GUILayout.Label("Вышеперечисленные работы (услуги) выполнены полностью и в срок. Заказчик претензий по объему, качеству и срокам " +
                            "выполнения работ (оказания услуг) не имеет. Настоящий Акт составлен в двух экземплярах, один из которых находится у " +
                            "Исполнителя, второй – у Заказчика. Акт не является бухгалтерским документом и служит только основанием для выставления " +
                            "счета, если выполненные работы являются платными.", _small);
            GUILayout.Space(6);
            float half = (cw - 20) / 2f;
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(half));
            GUILayout.Label("Исполнитель (работу выполнил):", _bold);
            GUILayout.BeginHorizontal(); _execSign = F(_execSign, half * 0.38f); GUILayout.Label("/", _txt, GUILayout.Width(10)); _execName = F(_execName, half * 0.55f); GUILayout.EndHorizontal();
            GUILayout.Label("подпись / расшифровка", _small);
            GUILayout.EndVertical();
            GUILayout.Space(20);
            GUILayout.BeginVertical(GUILayout.Width(half));
            GUILayout.Label("Заказчик (работу принял):", _bold);
            GUILayout.BeginHorizontal(); _custSign = F(_custSign, half * 0.38f); GUILayout.Label("/", _txt, GUILayout.Width(10)); _custName = F(_custName, half * 0.55f); GUILayout.EndHorizontal();
            GUILayout.Label("подпись / расшифровка", _small);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            _custRemarks = Area("Замечания заказчика к выполнению работ", _custRemarks, cw, 46);
            _execRemarks = Area("Замечания исполнителя по нарушениям условий эксплуатации", _execRemarks, cw, 46);
            _recommend = Area("Рекомендации исполнителя по дальнейшей работе", _recommend, cw, 46);
            _remarks = Area("Замечания", _remarks, cw, 46);
            GUILayout.Space(10);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (GUI.Button(new Rect((W - 220) / 2f, H - 36, 220, 30), "Закончить заполнение", _btn)) Finish();
        }
    }
}
