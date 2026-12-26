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
            if (MaiApp.IsOpen || ActForm.IsOpen || CameraFocus.Busy || CameraFocus.OverButton(screenPos)) return true;
            var gui = new Vector2(screenPos.x, Screen.height - screenPos.y) / _scale;
            foreach (var r in _rects) if (r.Contains(gui)) return true;
            return false;
        }

        // ------------------------------------------------------------------ стили

        static Texture2D Solid(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (_panel != null) return;
            // В браузере системных шрифтов нет, а встроенный шрифт Unity без кириллицы — надписи пропадают.
            // Для WebGL берём Liberation Sans (лицензия OFL) из Resources; на Android и Windows — системный, как было.
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                var f = Resources.Load<Font>("HudFont");
                if (f != null) GUI.skin.font = f;
            }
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

        // Надпись в одну строку, которая гарантированно помещается в прямоугольник: шрифт уменьшается до нужного
        readonly System.Collections.Generic.Dictionary<string, GUIStyle> _fitCache = new System.Collections.Generic.Dictionary<string, GUIStyle>();
        GUIStyle Fit(GUIStyle st, string text, float width, float height)
        {
            string key = st.GetHashCode() + "|" + text + "|" + (int)width + "|" + (int)height;
            if (_fitCache.TryGetValue(key, out var cached)) return cached;
            var f = new GUIStyle(st) { wordWrap = false, clipping = TextClipping.Overflow };
            var gc = new GUIContent(text);
            while (f.fontSize > 7)
            {
                var sz = f.CalcSize(gc);
                if (sz.x <= width && f.lineHeight + f.padding.vertical <= height + 2) break;
                f.fontSize--;
            }
            if (_fitCache.Count > 400) _fitCache.Clear();
            _fitCache[key] = f;
            return f;
        }

        bool FitButton(Rect r, string text, GUIStyle st) => GUI.Button(r, text, Fit(st, text, r.width, r.height));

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
            if (MaiApp.IsOpen || ActForm.IsOpen) return; // на экране ноутбука / бланк акта — MAI во весь экран
            _scale = Mathf.Clamp(Screen.height / 400f, 0.75f, 4f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;
            if (Event.current.type == EventType.Layout) _rects.Clear();

            float y = DrawLcd();
            if (PnrMode.Active) { DrawPnr(w, h); return; }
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
            { var lt = "Экран АДМ · " + ModeRu(machine.Mode); GUI.Label(new Rect(a.x, a.y, a.width - 28, 16), lt, Fit(_title, lt, a.width - 28, 16)); }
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
            int extra = c.Id == AdmMachine.ValidatorId || c.Id == AdmMachine.DisplayId || c.Id == AdmMachine.ValidatorDrawerId ? 1 : 0;
            float titleH = _title.CalcHeight(new GUIContent(c.DisplayName), LW - Pad * 2 - 22);
            float btnH = 0; foreach (var act in actions) btnH += Mathf.Max(26f, _btn.CalcHeight(new GUIContent(AdmMachine.ActionLabel(c, act)), LW - Pad * 2 - 14) + 2f) + 4f;
            btnH += extra * 30f;
            float height = Mathf.Min(titleH + 30 + btnH, h - top - 52);
            var a = Panel(new Rect(8, top, LW, height));
            GUI.Label(new Rect(a.x, a.y, a.width - 22, titleH), c.DisplayName, _title);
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
            // крышка тракта — отдельный узел внутри валидатора: её кнопка есть и в панели самого валидатора
            if (c.Id == AdmMachine.ValidatorId && machine.Get("validator_lid") is AdmComponent vl)
                if (Btn(vl.IsOpen ? "Закрыть крышку тракта" : "Открыть крышку тракта", a.width - 14))
                    machine.Perform(vl, vl.IsOpen ? ActionType.Close : ActionType.Open);
            // дисплей с кнопками: камера плавно наезжает на него (кнопки панели нажимаются как обычно), «Отдалить» — обратно
            // (и из панели «Зона валидатора»: дисплей с кнопками стоит на её панели)
            if ((c.Id == AdmMachine.DisplayId || c.Id == AdmMachine.ValidatorDrawerId) && !CameraFocus.Active && machine.Get(AdmMachine.DisplayId) != null)
                if (Btn("Приблизить к дисплею", a.width - 14))
                {
                    var t = machine.Get(AdmMachine.DisplayId).transform;
                    CameraFocus.Focus(t.position + t.up * 0.001f, -t.forward, t.up, new Vector2(0.13f, 0.106f));   // ряд кнопок под экраном виден целиком
                }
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
            if (FitButton(new Rect(a.x, a.y, bw, 24), listTitle, _showList || inSession ? _topOn : _btnTop)) _showList = !_showList;
            if (FitButton(new Rect(a.x + bw + 4, a.y, bw, 24), "Вид", _btnTop) && orbit != null) orbit.ResetView();
            if (FitButton(new Rect(a.x + 2 * (bw + 4), a.y, bw, 24), "Журнал", _showLog ? _topOn : _btnTop)) _showLog = !_showLog;
            DrawCashierButton(r.x);
            if (!inSession && PnrMode.Instance != null)
            {
                var q = Panel(new Rect(r.x - 4 - 128, 46, 128, 34));
                if (FitButton(new Rect(q.x, q.y, q.width, 24), "Режим ПНР ГПБ", _btnTop)) { _showList = _showLog = false; selector.Select(null); PnrMode.Instance.Enter(); }
            }
        }

        bool _pnrList;
        /// <summary>Панель режима «ПНР ГПБ»: что делать сейчас, кнопка действия и переход по шагам.</summary>
        void DrawPnr(float w, float h)
        {
            var p = PnrMode.Instance; const float W = 236f; float cw = W - Pad * 2;
            float th = _text.CalcHeight(new GUIContent(p.Text), cw), nh = p.Note == "" ? 0f : _small.CalcHeight(new GUIContent(p.Note), cw) + 2f;
            float bh = p.Label == "" ? 0f : Mathf.Max(32f, _btnTop.CalcHeight(new GUIContent(p.Label), cw) + 4f);
            float H = _pnrList ? h - 16f : 34f + th + nh + (bh > 0 ? bh + 6f : 0f) + 60f;
            var a = Panel(new Rect(w - W - 8, 8, W, H)); float y = a.y;
            string t = "ПНР ГПБ · " + p.Section; GUI.Label(new Rect(a.x, y, cw, 16), t, Fit(_title, t, cw, 16)); y += 15f;
            GUI.Label(new Rect(a.x, y, cw, 14), $"Действие {p.Index + 1} из {p.Count}" + (p.Mistakes > 0 ? $" · ошибок {p.Mistakes}" : ""), _small); y += 16f;
            if (_pnrList)
            {
                GUILayout.BeginArea(new Rect(a.x, y, cw, a.yMax - y - 30f)); _listScroll = GUILayout.BeginScrollView(_listScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
                foreach (var s in p.Sections) if (Btn(s.Item1, cw - 14)) { p.Go(s.Item2); _pnrList = false; }
                GUILayout.EndScrollView(); GUILayout.EndArea();
            }
            else
            {
                GUI.Label(new Rect(a.x, y, cw, th), p.Text, _text); y += th + 2f;
                if (nh > 0f) { GUI.Label(new Rect(a.x, y, cw, nh), p.Note, _small); y += nh; }
                if (bh > 0f) { y += 2f; if (GUI.Button(new Rect(a.x, y, cw, bh), p.Label, _topOn)) p.Do(null); }
            }
            float b = (cw - 12f) / 4f, by = a.yMax - 24f; if (!_pnrList) { if (FitButton(new Rect(a.x, by - 27f, cw, 23f), p.Hint ? "Подсказка: рамка включена" : "Подсказка: рамка выключена", _tab)) p.Hint = !p.Hint; }
            if (FitButton(new Rect(a.x, by, b, 24f), "Назад", _btnTop)) p.Go(p.Index - 1);
            if (FitButton(new Rect(a.x + b + 4f, by, b, 24f), "Дальше", _btnTop)) p.Go(p.Index + 1);
            if (FitButton(new Rect(a.x + 2 * (b + 4f), by, b, 24f), "Разделы", _pnrList ? _topOn : _btnTop)) _pnrList = !_pnrList;
            if (FitButton(new Rect(a.x + 3 * (b + 4f), by, b, 24f), "Выйти", _btnTop)) { _pnrList = false; p.Exit(); }
            // рамка вокруг того, что нужно нажать
            if (p.Hint && !_pnrList && p.Frame(out var f))
            {
                f = new Rect(f.x / _scale, f.y / _scale, f.width / _scale, f.height / _scale); float k = Mathf.Min(f.width, f.height) * 0.3f, q = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f); var c = new Color(1f, 0.62f, 0.12f, q);
                void L(float x, float yy, float ww, float hh) => GUI.DrawTexture(new Rect(x, yy, ww, hh), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0);
                foreach (float x in new[] { f.x, f.xMax - k }) foreach (float yy in new[] { f.y, f.yMax - 2f }) L(x, yy, k, 2f);
                foreach (float x in new[] { f.x, f.xMax - 2f }) foreach (float yy in new[] { f.y, f.yMax - k }) L(x, yy, 2f, k);
            }
        }

        /// <summary>Кассир: «Вызвать кассира» — идёт из соседнего кабинета и встаёт у сейфа; «Кассир уходит» — обратно.</summary>
        void DrawCashierButton(float rightEdge)
        {
            var wk = WomanWalker.Instance;
            if (wk == null) return;
            // ширина — по самой длинной из двух надписей, чтобы кнопка не прыгала и текст не переносился
            float tw = Mathf.Max(_btnTop.CalcSize(new GUIContent("Вызвать кассира")).x, _btnTop.CalcSize(new GUIContent("Кассир уходит")).x) + 4;
            float bw = Mathf.Max(tw, 116f) + Pad * 2;
            var r = new Rect(rightEdge - 4 - bw, 8, bw, 34);
            var a = Panel(r);
            bool here = wk.AtSafeOrComing;
            string label = here ? "Кассир уходит" : "Вызвать кассира";
            if (FitButton(new Rect(a.x, a.y, a.width, 24), label, here ? _topOn : _btnTop))
            { _message = wk.Toggle(); _messageUnsafe = false; }
            // инкассатор у АДМ (вызван из терминала или ПИН через меню) — кнопка, чтобы отпустить его
            if (machine != null && machine.CollectorPresent)
            {
                const string cl = "Инкассатор уходит";
                float cw = Mathf.Max(_btnTop.CalcSize(new GUIContent(cl)).x + 4, 116f) + Pad * 2;
                var rc = new Rect(r.x - 4 - cw, 8, cw, 34);
                var ac = Panel(rc);
                if (FitButton(new Rect(ac.x, ac.y, ac.width, 24), cl, _topOn))
                { _message = machine.DismissCollector(); _messageUnsafe = false; }
            }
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
                float hb = (a.width - 4) / 2f;
                if (session.mode == TrainingMode.Practice && GUILayout.Button("Подсказка", Fit(_btnTop, "Подсказка", hb, 26), GUILayout.Width(hb), GUILayout.Height(26))) _hints = session.Hints(true);
                if (GUILayout.Button("Прервать", Fit(_btnTop, "Прервать", hb, 26), GUILayout.Width(hb), GUILayout.Height(26))) { session.Abort(); _hints.Clear(); }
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
                float tbw = (a.width - 8) / 3f;
                for (int i = 0; i < 3; i++)
                    if (GUILayout.Button(names[i], Fit((int)session.mode == i ? _tabOn : _tab, names[i], tbw, 24), GUILayout.Width(tbw), GUILayout.Height(24))) session.mode = (TrainingMode)i;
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
            // высота — по тексту целиком; если сообщение очень длинное, шрифт уменьшается, а не обрезается
            float maxH = Mathf.Max(60f, h * 0.3f);
            float th = st.CalcHeight(new GUIContent(text), mw - Pad * 2);
            while (th > maxH && st.fontSize > 8) { st.fontSize--; th = st.CalcHeight(new GUIContent(text), mw - Pad * 2); }
            th = Mathf.Min(th + 2, maxH);
            // камера у дисплея: снизу экрана — кнопки аппарата, поэтому сообщение уходит наверх, под верхний ряд кнопок программы.
            // Плашка только показывает текст, поэтому касания не перехватывает: нажатие сквозь неё попадает в аппарат.
            float my = CameraFocus.Active ? 46f : h - th - Pad * 2 - 8;
            var r = new Rect(x, my, mw, th + Pad * 2);
            GUI.Box(r, GUIContent.none, _panel);
            GUI.Label(new Rect(r.x + Pad, r.y + Pad - 1, r.width - Pad * 2, r.height - Pad * 2 + 2), text, st);
        }

        void DrawLog(float w, float h)
        {
            float x = LW + 16, lw = Mathf.Max(160, w - x - RW - 16);
            var a = Panel(new Rect(x, 8, lw, h * 0.55f));
            GUILayout.BeginArea(a);
            Lbl("Журнал действий", _title, a.width);
            _logScroll = GUILayout.BeginScrollView(_logScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            if (session.Log.Count == 0 && session.PartsUsed.Count == 0)
                Lbl("Пока пусто. Здесь по порядку записываются ваши действия с машиной (что открыли, сняли, измерили) и ответ машины; в заявке — ещё ошибки, использованный ЗИП и итоговая оценка.", _small, a.width - 14);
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
