using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Сценарий: исправная включённая машина → неисправность со скрытой причиной → ремонт → оценка.
    /// Оценка: время, ошибочные действия, нарушения ТБ, лишние замены (заменён исправный узел), подсказки.
    /// </summary>
    public class TrainingSession : MonoBehaviour
    {
        public AdmMachine machine;
        public FaultManager faults;
        public TrainingMode mode = TrainingMode.Learn;

        public FaultDefinition Scenario { get; private set; }
        public FaultCause Cause { get; private set; }
        public bool InProgress { get; private set; }
        public float StartTime { get; private set; }
        public int Mistakes { get; private set; }
        public int SafetyViolations { get; private set; }
        public int WastedParts { get; private set; }
        public int HintsUsed { get; private set; }
        public readonly List<string> Log = new List<string>();
        public readonly List<string> PartsUsed = new List<string>();

        public event Action<SessionResult> Finished;

        [Serializable]
        public struct SessionResult
        {
            public string faultId;
            public string causeId;
            public string causeTitle;
            public TrainingMode mode;
            public float seconds;
            public int mistakes;
            public int safetyViolations;
            public int wastedParts;
            public int hints;
            public int score;
        }

        void Awake()
        {
            if (machine == null) machine = GetComponent<AdmMachine>();
            if (faults == null) faults = GetComponent<FaultManager>();
        }

        void OnEnable()
        {
            AdmEvents.ActionPerformed += OnAction;
            AdmEvents.FaultResolved += OnResolved;
            AdmEvents.PartReplaced += OnPart;
        }

        void OnDisable()
        {
            AdmEvents.ActionPerformed -= OnAction;
            AdmEvents.FaultResolved -= OnResolved;
            AdmEvents.PartReplaced -= OnPart;
        }

        public void Begin(FaultDefinition f, TrainingMode m, int causeIndex = -1)
        {
            mode = m;
            Scenario = f;
            Log.Clear(); PartsUsed.Clear();
            Mistakes = SafetyViolations = WastedParts = HintsUsed = 0;
            machine.ResetAll();
            machine.PowerOnImmediate();
            Cause = faults.Inject(f, causeIndex);
            StartTime = Time.time;
            InProgress = true;
            Log.Add($"Заявка: {f.title}");
        }

        public void Abort()
        {
            InProgress = false;
            faults.Clear();
        }

        /// <summary>Подсказка. Обучение — всегда (причина и ремонт), тренировка — по запросу (диагностика), экзамен — нет.</summary>
        public List<string> Hints(bool requested)
        {
            var h = new List<string>();
            if (!InProgress || Scenario == null || mode == TrainingMode.Exam) return h;
            if (mode == TrainingMode.Practice && !requested) return h;
            if (mode == TrainingMode.Practice) HintsUsed++;
            if (Scenario.collectorRequired) h.Add("Нужен доступ в сейф: вызовите инкассатора");
            foreach (var s in Scenario.diagnoseSteps) h.Add("Диагностика: " + s);
            if (mode == TrainingMode.Learn && Cause != null)
            {
                h.Add("Причина (видна только в обучении): " + Cause.title);
                foreach (var s in Cause.fixSteps) h.Add("Ремонт: " + s);
            }
            foreach (var s in Scenario.afterSteps) h.Add("После: " + s);
            return h;
        }

        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            if (!InProgress)
            {
                // свободный режим: действия тоже пишутся в журнал (без подсчёта ошибок и оценки)
                string fm = r.SafetyViolation ? "⚠ " : r.Success ? "" : "✗ ";
                Log.Add($"{Time.time,6:0}с  {fm}{AdmMachine.ActionLabel(c, a)} → {c.DisplayName}: {r.Message}");
                if (Log.Count > 300) Log.RemoveAt(0);
                return;
            }
            bool diag = a == ActionType.Inspect || a == ActionType.Measure || a == ActionType.Ring;
            if (!r.Success && !diag) Mistakes++;
            // ригели выдвинуты при открытой двери сейфа — без инкассаторов уже не убрать
            if (r.Success && a == ActionType.Lock && c.Id == AdmMachine.SafeDoorId && c.IsOpen) Mistakes++;
            if (r.SafetyViolation) SafetyViolations++;
            string mark = r.SafetyViolation ? "⚠ " : r.Success ? "" : "✗ ";
            Log.Add($"{Time.time - StartTime,6:0}с  {mark}{AdmMachine.ActionLabel(c, a)} → {c.DisplayName}: {r.Message}");
        }

        void OnPart(AdmComponent c, bool wasFaulty)
        {
            if (!InProgress) return;
            var pn = c.definition != null ? c.definition.partNumber : "";
            PartsUsed.Add($"{c.DisplayName} {pn}" + (wasFaulty ? "" : " — ЛИШНЯЯ ЗАМЕНА"));
            if (!wasFaulty) WastedParts++;
        }

        void OnResolved(FaultDefinition f, FaultCause cause)
        {
            if (!InProgress || f != Scenario) return;
            InProgress = false;
            var res = new SessionResult
            {
                faultId = f.id,
                causeId = cause != null ? cause.id : "",
                causeTitle = cause != null ? cause.title : "",
                mode = mode,
                seconds = Time.time - StartTime,
                mistakes = Mistakes,
                safetyViolations = SafetyViolations,
                wastedParts = WastedParts,
                hints = HintsUsed
            };
            res.score = Mathf.Clamp(100 - res.mistakes * 3 - res.safetyViolations * 20 - res.wastedParts * 10 - res.hints * 5, 0, 100);
            Log.Add($"Устранено. Причина: {res.causeTitle}. Время {res.seconds:0} с, ошибок {res.mistakes}, ТБ {res.safetyViolations}, лишних замен {res.wastedParts}. Оценка {res.score}/100");
            Finished?.Invoke(res);
        }
    }
}
