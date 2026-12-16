using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Интерфейс тренажёра (IMGUI), компактный под телефон:
    /// слева сверху — экран АДМ (та же точечная текстура, что на 3D-модели), под ним — выбранный узел и его действия;
    /// справа сверху — кнопки «Заявки», «Вид», «Журнал»; список заявок и ход заявки — выдвижная панель справа;
    /// снизу по центру — последнее сообщение. Всё масштабируется от высоты экрана (≈400 логических точек).
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public AdmMachine machine;
        public Selector selector;
        public TrainingSession session;
        public OrbitCamera orbit;

        static readonly List<Rect> _rects = new List<Rect>();
        static float _scale = 1f;

        string _message = "";
        bool _messageUnsafe;
        List<string> _hints = new List<string>();
        Vector2 _listScroll, _logScroll, _actScroll;
        bool _showLog, _showList, _bigLcd;
        TrainingSession.SessionResult? _result;

        GUIStyle _panel, _title, _small, _text, _btn, _btnTop, _topOn, _tab, _tabOn, _msg;
        const float LW = 210f, RW = 250f, Pad = 6f;

        void Awake()
        {
            if (machine == null) machine = FindAnyObjectByType<AdmMachine>();
            if (selector == null) selector = FindAnyObjectByType<Selector>();
            if (session == null) session = FindAnyObjectByType<TrainingSession>();
            if (orbit == null) orbit = FindAnyObjectByType<OrbitCamera>();
        }

        void Start()
        {
            // При запуске — исправная машина под напряжением, как на объекте (свободная работа)
            if (machine != null && session != null && !session.InProgress && !machine.Powered)
            {
                machine.ResetAll();
                machine.PowerOnImmediate();
            }
        }

        void OnEnable()
        {
            AdmEvents.ActionPerformed += OnAction;
            AdmEvents.PanelPressed += OnPanel;
            if (session != null) session.Finished += OnFinished;
        }

        void OnDisable()
        {
            AdmEvents.ActionPerformed -= OnAction;
            AdmEvents.PanelPressed -= OnPanel;
            if (session != null) session.Finished -= OnFinished;
        }

        void OnPanel(string key, string msg) { _message = msg; _messageUnsafe = false; }

        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            _message = (r.Success ? "" : "✗ ") + r.Message;
            _messageUnsafe = r.SafetyViolation;
            if (session != null && session.InProgress && session.mode == TrainingMode.Learn) _hints = session.Hints(false);
        }

        void OnFinished(TrainingSession.SessionResult r) { _result = r; _hints.Clear(); _showList = true; }

        public static bool IsPointerOverHud(Vector2 screenPos)
        {
            var gui = new Vector2(screenPos.x, Screen.height - screenPos.y) / _scale;
            foreach (var r in _rects) if (r.Contains(gui)) return true;
            return false;
        }

        // ------------------------------------------------------------------ стили

        static Texture2D Solid(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (_panel != null) return;
            var white = new Color(0.94f, 0.95f, 0.97f);
            _panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(6, 6, 5, 5), margin = new RectOffset() };
            _panel.normal.background = Solid(new Color(0.08f, 0.09f, 0.11f, 0.86f));
            _title = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = true, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 2) };
            _title.normal.textColor = white;
            _text = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, richText = true, padding = new RectOffset(0, 0, 1, 1) };
            _text.normal.textColor = white;
            _small = new GUIStyle(_text) { fontSize = 10 };
            _small.normal.textColor = new Color(0.70f, 0.74f, 0.80f);
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 11, wordWrap = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(7, 7, 5, 5), margin = new RectOffset(0, 0, 2, 2) };
            _btn.normal.background = Solid(new Color(0.22f, 0.24f, 0.28f, 1f));
            _btn.hover.background = _btn.normal.background;
            _btn.active.background = Solid(new Color(0.35f, 0.45f, 0.62f, 1f));
            _btn.normal.textColor = _btn.hover.textColor = _btn.active.textColor = white;
            _btnTop = new GUIStyle(_btn) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _topOn = new GUIStyle(_btnTop);
            _topOn.normal.background = _topOn.hover.background = Solid(new Color(0.30f, 0.46f, 0.72f, 1f));
            _tab = new GUIStyle(_btnTop) { fontStyle = FontStyle.Normal, fontSize = 10, padding = new RectOffset(2, 2, 4, 4) };
            _tabOn = new GUIStyle(_tab);
            _tabOn.normal.background = _tabOn.hover.background = Solid(new Color(0.30f, 0.46f, 0.72f, 1f));
            _msg = new GUIStyle(_text) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
        }

        // Высота считается заранее по ширине — длинные надписи переносятся и целиком помещаются в кнопку/строку
        bool Btn(string text, float width)
        {
            float h = Mathf.Max(26f, _btn.CalcHeight(new GUIContent(text), width) + 2f);
            return GUILayout.Button(text, _btn, GUILayout.Width(width), GUILayout.Height(h));
        }

        void Lbl(string text, GUIStyle st, float width)
        {
            float h = st.CalcHeight(new GUIContent(text), width);
            GUILayout.Label(text, st, GUILayout.Width(width), GUILayout.Height(h));
        }

        Rect Panel(Rect r)
        {
            _rects.Add(r);
            GUI.Box(r, GUIContent.none, _panel);
            return new Rect(r.x + Pad, r.y + Pad - 1, r.width - Pad * 2, r.height - Pad * 2 + 2);
        }

        // ------------------------------------------------------------------ кадр

        void OnGUI()
        {
            if (machine == null) return;
            Styles();
            _scale = Mathf.Clamp(Screen.height / 400f, 0.75f, 4f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;
            if (Event.current.type == EventType.Layout) _rects.Clear();

            float y = DrawLcd();
            DrawComponent(y + 6, h);
            DrawTopButtons(w);
            if (_showList || (session != null && session.InProgress)) DrawRightPanel(w, h);
            DrawMessage(w, h);
            if (_showLog) DrawLog(w, h);
        }

        float DrawLcd()
        {
            float width = _bigLcd ? LW * 1.6f : LW;
            float lcdW = width - Pad * 2, lcdH = lcdW * LcdRenderer.PixH / LcdRenderer.PixW;
            var r = new Rect(8, 8, width, lcdH + 30);
            var a = Panel(r);
            GUI.Label(new Rect(a.x, a.y, a.width - 28, 16), "Экран АДМ · " + ModeRu(machine.Mode), _title);
            if (GUI.Button(new Rect(a.xMax - 24, a.y - 1, 24, 16), _bigLcd ? "-" : "+", _tab)) _bigLcd = !_bigLcd;
            var ds = DisplayScreen.Instance;
            if (ds != null && ds.Texture != null)
                GUI.DrawTexture(new Rect(a.x, a.y + 18, lcdW, lcdH), ds.Texture, ScaleMode.StretchToFill, false);
            return r.yMax;
        }

        void DrawComponent(float top, float h)
        {
            var c = selector != null ? selector.Current : null;
            if (c == null) return;
            var actions = c.AvailableActions();
            float height = Mathf.Min(58 + actions.Count * 30, h - top - 52);
            var a = Panel(new Rect(8, top, LW, height));
            GUI.Label(new Rect(a.x, a.y, a.width - 22, 30), c.DisplayName, _title);
            if (GUI.Button(new Rect(a.xMax - 18, a.y, 18, 16), "x", _tab)) { selector.Select(null); return; }
            float y = a.y + _title.CalcHeight(new GUIContent(c.DisplayName), a.width - 22);
            if (c.definition != null && !string.IsNullOrEmpty(c.definition.partNumber))
            {
                GUI.Label(new Rect(a.x, y, a.width, 14), "ЗИП " + c.definition.partNumber, _small);
                y += 15;
            }
            GUILayout.BeginArea(new Rect(a.x, y, a.width, a.yMax - y));
            _actScroll = GUILayout.BeginScrollView(_actScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            foreach (var act in actions)
                if (Btn(AdmMachine.ActionLabel(c, act), a.width - 14))
                    machine.Perform(c, act);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawTopButtons(float w)
        {
            var r = new Rect(w - RW - 8, 8, RW, 34);
            var a = Panel(r);
            float bw = (a.width - 8) / 3f;
            bool inSession = session != null && session.InProgress;
            string listTitle = inSession ? "Заявка" : "Заявки";
            if (GUI.Button(new Rect(a.x, a.y, bw, 24), listTitle, _showList || inSession ? _topOn : _btnTop)) _showList = !_showList;
            if (GUI.Button(new Rect(a.x + bw + 4, a.y, bw, 24), "Вид", _btnTop) && orbit != null) orbit.ResetView();
            if (GUI.Button(new Rect(a.x + 2 * (bw + 4), a.y, bw, 24), "Журнал", _showLog ? _topOn : _btnTop)) _showLog = !_showLog;
            DrawCashierButton(r.x);
        }

        /// <summary>Кассир: «Вызвать кассира» — идёт из соседнего кабинета и встаёт у сейфа; «Кассир уходит» — обратно.</summary>
        void DrawCashierButton(float rightEdge)
        {
            var wk = WomanWalker.Instance;
            if (wk == null) return;
            var r = new Rect(rightEdge - 4 - 116, 8, 116, 34);
            var a = Panel(r);
            bool here = wk.AtSafeOrComing;
            if (GUI.Button(new Rect(a.x, a.y, a.width, 24), here ? "Кассир уходит" : "Вызвать кассира", here ? _topOn : _btnTop))
            { _message = wk.Toggle(); _messageUnsafe = false; }
        }

        void DrawRightPanel(float w, float h)
        {
            var fm = machine.faults;
            var a = Panel(new Rect(w - RW - 8, 46, RW, h - 46 - 52));
            GUILayout.BeginArea(a);
            if (session.InProgress)
            {
                Lbl("Заявка: " + session.Scenario.title, _title, a.width);
                Lbl($"Режим: {ModeName(session.mode)} · ошибок {session.Mistakes} · ТБ {session.SafetyViolations} · лишних замен {session.WastedParts}", _small, a.width);
                GUILayout.BeginHorizontal();
                if (session.mode == TrainingMode.Practice && GUILayout.Button("Подсказка", _btnTop)) _hints = session.Hints(true);
                if (GUILayout.Button("Прервать", _btnTop)) { session.Abort(); _hints.Clear(); }
                GUILayout.EndHorizontal();
                if (session.mode == TrainingMode.Learn && _hints.Count == 0) _hints = session.Hints(false);
                _listScroll = GUILayout.BeginScrollView(_listScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
                foreach (var s in _hints) Lbl("- " + s, _text, a.width - 14);
                GUILayout.EndScrollView();
            }
            else
            {
                if (_result.HasValue)
                {
                    var r = _result.Value;
                    Lbl($"Устранено: {r.score}/100", _title, a.width);
                    Lbl($"Причина: {r.causeTitle}\nВремя {r.seconds:0} с · ошибок {r.mistakes} · ТБ {r.safetyViolations} · лишних замен {r.wastedParts} · подсказок {r.hints}", _small, a.width);
                }
                Lbl("Выберите заявку — причина скрыта и выбирается случайно", _small, a.width);
                GUILayout.BeginHorizontal();
                var names = new[] { "Обучение", "Тренировка", "Экзамен" };
                for (int i = 0; i < 3; i++)
                    if (GUILayout.Button(names[i], (int)session.mode == i ? _tabOn : _tab)) session.mode = (TrainingMode)i;
                GUILayout.EndHorizontal();
                _listScroll = GUILayout.BeginScrollView(_listScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
                int n = fm != null ? fm.catalog.Count : 0;
                for (int i = 0; i < n; i++)
                {
                    var f = fm.catalog[i];
                    if (f == null) continue;
                    if (Btn(f.title, a.width - 14))
                    {
                        session.Begin(f, session.mode);
                        _message = ""; _result = null;
                        _hints = session.Hints(false);
                    }
                }
                if (Btn("Исправная машина (свободная работа)", a.width - 14))
                { session.Abort(); machine.ResetAll(); machine.PowerOnImmediate(); _result = null; _showList = false; }
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }

        void DrawMessage(float w, float h)
        {
            var text = string.IsNullOrEmpty(_message) ? machine.LastMessage : _message;
            if (string.IsNullOrEmpty(text)) return;
            text = (_messageUnsafe ? "НАРУШЕНИЕ ТБ: " : "") + text;
            float x = LW + 16, mw = Mathf.Clamp(w - x - RW - 16, 160, 520);
            x = Mathf.Max(x, (w - mw) / 2f);
            var st = new GUIStyle(_msg);
            if (_messageUnsafe) st.normal.textColor = new Color(1f, 0.6f, 0.5f);
            float th = Mathf.Min(st.CalcHeight(new GUIContent(text), mw - Pad * 2), 42);
            var a = Panel(new Rect(x, h - th - Pad * 2 - 8, mw, th + Pad * 2));
            GUI.Label(a, text, st);
        }

        void DrawLog(float w, float h)
        {
            float x = LW + 16, lw = Mathf.Max(160, w - x - RW - 16);
            var a = Panel(new Rect(x, 8, lw, h * 0.55f));
            GUILayout.BeginArea(a);
            Lbl("Журнал действий", _title, a.width);
            _logScroll = GUILayout.BeginScrollView(_logScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            foreach (var l in session.Log) Lbl(l, _small, a.width - 14);
            foreach (var p in session.PartsUsed) Lbl("ЗИП: " + p, _small, a.width - 14);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static string ModeName(TrainingMode m) => m == TrainingMode.Learn ? "обучение" : m == TrainingMode.Practice ? "тренировка" : "экзамен";

        static string ModeRu(FirmwareMode m)
        {
            switch (m)
            {
                case FirmwareMode.Off: return "выключена";
                case FirmwareMode.Booting: return "загрузка";
                case FirmwareMode.Ready: return "работа";
                case FirmwareMode.Deposit: return "ждёт открытия зоны";
                case FirmwareMode.Service: return "сервис";
                case FirmwareMode.Collection: return "инкассация";
            }
            return m.ToString();
        }
    }
}
