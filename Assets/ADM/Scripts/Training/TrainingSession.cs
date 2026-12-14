using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Сценарий обучения: подготовка машины, неисправность, процедура и итог.</summary>
    public class TrainingSession : MonoBehaviour
    {
        public AdmMachine machine;
        public FaultManager faults;
        public ProcedureRunner runner;
        public TrainingMode mode = TrainingMode.Learn;

        public FaultDefinition Scenario { get; private set; }
        public bool InProgress { get; private set; }
        public float StartTime { get; private set; }
        public int HintsUsed { get; private set; }
        public readonly List<string> Log = new List<string>();

        public event Action<SessionResult> Finished;

        [Serializable]
        public struct SessionResult
        {
            public string faultId;
            public TrainingMode mode;
            public float seconds;
            public int mistakes;
            public int safetyViolations;
            public int hints;
            public bool procedureCompleted;
        }

        void Awake()
        {
            if (machine == null) machine = GetComponent<AdmMachine>();
            if (faults == null) faults = GetComponent<FaultManager>();
            if (runner == null) runner = GetComponent<ProcedureRunner>();
        }

        void OnEnable()
        {
            AdmEvents.ActionPerformed += OnAction;
            AdmEvents.FaultResolved += OnResolved;
        }

        void OnDisable()
        {
            AdmEvents.ActionPerformed -= OnAction;
            AdmEvents.FaultResolved -= OnResolved;
        }

        /// <summary>Машина включена и исправна, затем внедряется неисправность.</summary>
        public void Begin(FaultDefinition f, TrainingMode m)
        {
            mode = m;
            Scenario = f;
            Log.Clear();
            HintsUsed = 0;
            machine.ResetAll();
            machine.SetPowerImmediate(true);
            faults.Inject(f);
            if (f.procedure != null) runner.Begin(f.procedure); else runner.Stop();
            StartTime = Time.time;
            InProgress = true;
            Log.Add($"Сценарий: {f.title} [{f.displayCode}]");
        }

        public void Abort()
        {
            InProgress = false;
            runner.Stop();
            faults.Clear();
        }

        /// <summary>Подсказка: в обучении всегда видна, в тренировке по запросу, в экзамене недоступна.</summary>
        public string Hint(bool requested)
        {
            var s = runner.Current;
            if (s == null || mode == TrainingMode.Exam) return null;
            if (mode == TrainingMode.Practice && !requested) return null;
            if (mode == TrainingMode.Practice) HintsUsed++;
            var c = machine.Get(s.componentId);
            var target = c != null ? c.DisplayName : s.componentId;
            return string.IsNullOrEmpty(s.instruction) ? $"{s.action} → {target}" : s.instruction;
        }

        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            if (!InProgress) return;
            Log.Add($"{Time.time - StartTime,6:0.0}s  {a} → {c.DisplayName}: {(r.Success ? "OK" : r.Message)}");
        }

        void OnResolved(FaultDefinition f)
        {
            if (!InProgress || f != Scenario) return;
            InProgress = false;
            var res = new SessionResult
            {
                faultId = f.id,
                mode = mode,
                seconds = Time.time - StartTime,
                mistakes = runner.Mistakes,
                safetyViolations = runner.SafetyViolations,
                hints = HintsUsed,
                procedureCompleted = !runner.Running
            };
            Log.Add($"Устранено за {res.seconds:0}s, ошибок: {res.mistakes}, нарушений ТБ: {res.safetyViolations}");
            Finished?.Invoke(res);
        }
    }
}
