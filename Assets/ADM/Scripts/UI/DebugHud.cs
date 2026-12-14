using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Временный интерфейс этапа 0 (IMGUI): дисплей АДМ, панель узла, сценарии.
    /// На этапе 5 будет заменён интерфейсом на UI Toolkit.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public AdmMachine machine;
        public Selector selector;
        public TrainingSession session;
        public OrbitCamera orbit;

        static readonly List<Rect> _screenRects = new List<Rect>();
        static float _scale = 1f;

        string _message = "";
        string _hint;
        Vector2 _logScroll;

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
            _message = (r.SafetyViolation ? "⚠ " : "") + r.Message;
            _hint = session != null && session.InProgress ? session.Hint(false) : null;
        }

        void OnFinished(TrainingSession.SessionResult r)
        {
            _message = $"Неисправность устранена. Время {r.seconds:0} с, ошибок {r.mistakes}, нарушений ТБ {r.safetyViolations}, подсказок {r.hints}";
            _hint = null;
        }

        /// <summary>Для Selector: не выбирать узел, если тап пришёлся на панель.</summary>
        public static bool IsPointerOverHud(Vector2 screenPos)
        {
            var gui = new Vector2(screenPos.x, Screen.height - screenPos.y) / _scale;
            foreach (var r in _screenRects) if (r.Contains(gui)) return true;
            return false;
        }

        Rect Panel(Rect r)
        {
            _screenRects.Add(r);
            GUI.Box(r, GUIContent.none);
            return new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16);
        }

        void OnGUI()
        {
            _scale = Mathf.Max(1f, Screen.dpi > 0 ? Screen.dpi / 160f : 1f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;
            if (Event.current.type == EventType.Layout) _screenRects.Clear();

            DrawDisplay();
            DrawComponentPanel(h);
            DrawTrainingPanel(w);
            DrawMessage(w, h);
        }

        void DrawDisplay()
        {
            var area = Panel(new Rect(10, 10, 260, 74));
            GUILayout.BeginArea(area);
            GUILayout.Label($"<b>Дисплей АДМ</b>  [{machine.State}]", Rich());
            var code = string.IsNullOrEmpty(machine.DisplayCode) ? "" : machine.DisplayCode + "  ";
            GUILayout.Label(code + machine.DisplayText);
            GUILayout.EndArea();
        }

        void DrawComponentPanel(float h)
        {
            var c = selector != null ? selector.Current : null;
            if (c == null) return;
            var actions = c.AvailableActions();
            float height = 90 + actions.Count * 34;
            var area = Panel(new Rect(10, 96, 260, Mathf.Min(height, h - 106)));
            GUILayout.BeginArea(area);
            GUILayout.Label($"<b>{c.DisplayName}</b>", Rich());
            if (c.definition != null && !string.IsNullOrEmpty(c.definition.partNumber))
                GUILayout.Label("P/N " + c.definition.partNumber);
            foreach (var a in actions)
                if (GUILayout.Button(ActionRu(a), GUILayout.Height(30)))
                    machine.Perform(c, a);
            GUILayout.EndArea();
        }

        void DrawTrainingPanel(float w)
        {
            var fm = machine.faults;
            int n = fm != null ? fm.catalog.Count : 0;
            var area = Panel(new Rect(w - 290, 10, 280, 150 + n * 34));
            GUILayout.BeginArea(area);
            GUILayout.Label("<b>Сценарии</b>", Rich());
            session.mode = (TrainingMode)GUILayout.Toolbar((int)session.mode, new[] { "Обучение", "Тренировка", "Экзамен" });
            for (int i = 0; i < n; i++)
            {
                var f = fm.catalog[i];
                if (GUILayout.Button($"{f.displayCode}  {f.title}", GUILayout.Height(30)))
                {
                    session.Begin(f, session.mode);
                    _message = "";
                    _hint = session.Hint(false);
                }
            }
            GUILayout.BeginHorizontal();
            if (session.mode == TrainingMode.Practice && session.InProgress && GUILayout.Button("Подсказка")) _hint = session.Hint(true);
            if (GUILayout.Button("Сброс")) { session.Abort(); machine.ResetAll(); _message = ""; _hint = null; }
            if (orbit != null && GUILayout.Button("Вид")) orbit.ResetView();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawMessage(float w, float h)
        {
            var text = _message;
            if (!string.IsNullOrEmpty(_hint)) text = (string.IsNullOrEmpty(text) ? "" : text + "\n") + "Шаг: " + _hint;
            if (string.IsNullOrEmpty(text)) return;
            var area = Panel(new Rect(w * 0.5f - 220, h - 84, 440, 74));
            GUI.Label(area, text);
        }

        static GUIStyle _rich;
        static GUIStyle Rich() => _rich ??= new GUIStyle(GUI.skin.label) { richText = true };

        public static string ActionRu(ActionType a)
        {
            switch (a)
            {
                case ActionType.Inspect: return "Осмотреть";
                case ActionType.Open: return "Открыть";
                case ActionType.Close: return "Закрыть";
                case ActionType.Unlock: return "Отпереть";
                case ActionType.Lock: return "Запереть";
                case ActionType.Remove: return "Снять";
                case ActionType.Install: return "Установить";
                case ActionType.Clean: return "Почистить";
                case ActionType.ClearJam: return "Устранить замятие";
                case ActionType.Replace: return "Заменить";
                case ActionType.Connect: return "Подключить разъёмы";
                case ActionType.Disconnect: return "Отключить разъёмы";
                case ActionType.PowerOn: return "Включить";
                case ActionType.PowerOff: return "Выключить";
                case ActionType.Reset: return "Сброс ошибки";
                case ActionType.Test: return "Самотест";
            }
            return a.ToString();
        }
    }
}
