using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Временный интерфейс (IMGUI): ЖК-экран АДМ, панель выбранного узла, заявки и подсказки, журнал.
    /// На следующих этапах — UI Toolkit.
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
        bool _showLog;
        TrainingSession.SessionResult? _result;

        GUIStyle _rich, _wrap, _btn;

        void Awake()
        {
            if (machine == null) machine = FindAnyObjectByType<AdmMachine>();
            if (selector == null) selector = FindAnyObjectByType<Selector>();
            if (session == null) session = FindAnyObjectByType<TrainingSession>();
            if (orbit == null) orbit = FindAnyObjectByType<OrbitCamera>();
        }

        void OnEnable()
        {
            AdmEvents.ActionPerformed += OnAction;
            if (session != null) session.Finished += OnFinished;
        }

        void OnDisable()
        {
            AdmEvents.ActionPerformed -= OnAction;
            if (session != null) session.Finished -= OnFinished;
        }

        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            _message = (r.Success ? "" : "✗ ") + r.Message;
            _messageUnsafe = r.SafetyViolation;
            if (session != null && session.InProgress && session.mode == TrainingMode.Learn) _hints = session.Hints(false);
        }

        void OnFinished(TrainingSession.SessionResult r) { _result = r; _hints.Clear(); }

        public static bool IsPointerOverHud(Vector2 screenPos)
        {
            var gui = new Vector2(screenPos.x, Screen.height - screenPos.y) / _scale;
            foreach (var r in _rects) if (r.Contains(gui)) return true;
            return false;
        }

        Rect Panel(Rect r)
        {
            _rects.Add(r);
            GUI.Box(r, GUIContent.none, _panel);
            return new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 12);
        }

        GUIStyle _panel, _title;
        Texture2D _panelBg;
        const float LW = 270f, RW = 300f; // ширины левой и правой колонок (в логических точках)

        static Texture2D Solid(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (_rich != null) return;
            _panelBg = Solid(new Color(0.09f, 0.10f, 0.12f, 0.88f));
            _panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            _panel.normal.background = _panelBg;
            _rich = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true, fontSize = 13 };
            _rich.normal.textColor = new Color(0.93f, 0.94f, 0.96f);
            _title = new GUIStyle(_rich) { fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            _wrap = new GUIStyle(_rich) { richText = false, fontSize = 12 };
            _btn = new GUIStyle(GUI.skin.button) { wordWrap = true, fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 6, 6) };
            _btn.normal.textColor = _btn.hover.textColor = _btn.active.textColor = Color.white;
        }

        void OnGUI()
        {
            Styles();
            // Масштаб: по плотности экрана, но так, чтобы в логических точках было не меньше 380 по высоте и 900 по ширине
            float dpiScale = Screen.dpi > 0 ? Screen.dpi / 160f : 1f;
            _scale = Mathf.Max(0.75f, Mathf.Min(dpiScale, Screen.height / 380f, Screen.width / 900f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;
            if (Event.current.type == EventType.Layout) _rects.Clear();

            float lcdBottom = DrawLcd();
            DrawComponent(lcdBottom + 6, h);
            DrawScenarios(w, h);
            DrawMessage(w, h);
            if (_showLog) DrawLog(w, h);
        }

        float DrawLcd()
        {
            float lcdW = LW - 16, lcdH = lcdW * LcdRenderer.PixH / LcdRenderer.PixW;
            var r = new Rect(8, 8, LW, lcdH + 38);
            var area = Panel(r);
            GUI.Label(new Rect(area.x, area.y, area.width, 20), "Экран АДМ · " + ModeRu(machine.Mode), _title);
            var ds = DisplayScreen.Instance;
            if (ds != null && ds.Texture != null)
                GUI.DrawTexture(new Rect(area.x, area.y + 24, lcdW, lcdH), ds.Texture, ScaleMode.StretchToFill, false);
            return r.yMax;
        }

        void DrawComponent(float top, float h)
        {
            var c = selector != null ? selector.Current : null;
            if (c == null) return;
            var actions = c.AvailableActions();
            float height = Mathf.Min(64 + actions.Count * 38, h - top - 8);
            var area = Panel(new Rect(8, top, LW, height));
            GUILayout.BeginArea(area);
            GUILayout.Label(c.DisplayName, _title);
            if (c.definition != null && !string.IsNullOrEmpty(c.definition.partNumber)) GUILayout.Label("ЗИП " + c.definition.partNumber, _wrap);
            _actScroll = GUILayout.BeginScrollView(_actScroll);
            foreach (var a in actions)
                if (GUILayout.Button(AdmMachine.ActionLabel(c, a), _btn, GUILayout.MinHeight(30), GUILayout.Width(area.width - 22)))
                    machine.Perform(c, a);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawScenarios(float w, float h)
        {
            var fm = machine.faults;
            int n = fm != null ? fm.catalog.Count : 0;
            var area = Panel(new Rect(w - RW - 8, 8, RW, h - 64));
            GUILayout.BeginArea(area);
            if (session.InProgress)
            {
                GUILayout.Label($"<b>Заявка:</b> {session.Scenario.title}", _rich);
                GUILayout.Label($"Режим: {ModeName(session.mode)} · ошибок {session.Mistakes} · ТБ {session.SafetyViolations} · лишних замен {session.WastedParts}", _wrap);
                GUILayout.BeginHorizontal();
                if (session.mode == TrainingMode.Practice && GUILayout.Button("Подсказка")) _hints = session.Hints(true);
                if (GUILayout.Button("Прервать")) { session.Abort(); _hints.Clear(); }
                GUILayout.EndHorizontal();
                if (session.mode == TrainingMode.Learn && _hints.Count == 0) _hints = session.Hints(false);
                _listScroll = GUILayout.BeginScrollView(_listScroll);
                foreach (var s in _hints) GUILayout.Label("• " + s, _wrap);
                GUILayout.EndScrollView();
            }
            else
            {
                if (_result.HasValue)
                {
                    var r = _result.Value;
                    GUILayout.Label($"<b>Устранено: {r.score}/100</b>\nПричина: {r.causeTitle}\nВремя {r.seconds:0} с · ошибок {r.mistakes} · ТБ {r.safetyViolations} · лишних замен {r.wastedParts} · подсказок {r.hints}", _rich);
                }
                GUILayout.Label("<b>Заявки</b> (причина скрыта и выбирается случайно)", _rich);
                session.mode = (TrainingMode)GUILayout.Toolbar((int)session.mode, new[] { "Обучение", "Тренировка", "Экзамен" });
                _listScroll = GUILayout.BeginScrollView(_listScroll);
                for (int i = 0; i < n; i++)
                {
                    var f = fm.catalog[i];
                    if (GUILayout.Button(f.title, _btn, GUILayout.MinHeight(30), GUILayout.Width(area.width - 22)))
                    {
                        session.Begin(f, session.mode);
                        _message = ""; _result = null;
                        _hints = session.Hints(false);
                    }
                }
                GUILayout.EndScrollView();
                if (GUILayout.Button("Исправная машина (свободная работа)", _btn, GUILayout.MinHeight(30))) { session.Abort(); machine.ResetAll(); machine.PowerOnImmediate(); _result = null; }
            }
            GUILayout.EndArea();

            var tools = Panel(new Rect(w - RW - 8, h - 50, RW, 42));
            GUILayout.BeginArea(tools);
            GUILayout.BeginHorizontal();
            if (orbit != null && GUILayout.Button("Вид")) orbit.ResetView();
            if (GUILayout.Button(_showLog ? "Скрыть журнал" : "Журнал")) _showLog = !_showLog;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawMessage(float w, float h)
        {
            var text = string.IsNullOrEmpty(_message) ? machine.LastMessage : _message;
            if (string.IsNullOrEmpty(text)) return;
            float x = LW + 16, mw = Mathf.Max(160, w - x - RW - 16);
            var area = Panel(new Rect(x, h - 70, mw, 62));
            var st = new GUIStyle(_wrap) { fontSize = 13 };
            if (_messageUnsafe) st.normal.textColor = new Color(1f, 0.55f, 0.45f);
            GUI.Label(area, (_messageUnsafe ? "⚠ НАРУШЕНИЕ ТБ: " : "") + text, st);
        }

        void DrawLog(float w, float h)
        {
            float x = LW + 16;
            var area = Panel(new Rect(x, 8, Mathf.Max(160, w - x - RW - 16), h * 0.5f));
            GUILayout.BeginArea(area);
            _logScroll = GUILayout.BeginScrollView(_logScroll);
            foreach (var l in session.Log) GUILayout.Label(l, _wrap);
            foreach (var p in session.PartsUsed) GUILayout.Label("ЗИП: " + p, _wrap);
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
                case FirmwareMode.Ready: return "рабочий режим";
                case FirmwareMode.Deposit: return "ждёт открытия зоны";
                case FirmwareMode.Service: return "сервисный режим";
                case FirmwareMode.Collection: return "инкассация";
            }
            return m.ToString();
        }
    }
}
