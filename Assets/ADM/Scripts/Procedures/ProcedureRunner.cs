using System;
using UnityEngine;

namespace Adm
{
    /// <summary>Сверяет действия пользователя с эталонной процедурой.</summary>
    public class ProcedureRunner : MonoBehaviour
    {
        public ProcedureDefinition Procedure { get; private set; }
        public int StepIndex { get; private set; }
        public int Mistakes { get; private set; }
        public int SafetyViolations { get; private set; }
        public bool Running => Procedure != null && StepIndex < Procedure.steps.Count;

        public event Action<ProcedureStep> StepCompleted;
        public event Action<string> MistakeMade;
        public event Action Completed;

        public ProcedureStep Current => Running ? Procedure.steps[StepIndex] : null;

        public void Begin(ProcedureDefinition p)
        {
            Procedure = p;
            StepIndex = 0;
            Mistakes = 0;
            SafetyViolations = 0;
        }

        public void Stop() => Procedure = null;

        void OnEnable() => AdmEvents.ActionPerformed += OnAction;
        void OnDisable() => AdmEvents.ActionPerformed -= OnAction;

        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            if (!Running) return;
            if (r.SafetyViolation)
            {
                SafetyViolations++;
                MistakeMade?.Invoke("Нарушение ТБ: " + r.Message);
                return;
            }
            if (a == ActionType.Inspect || !r.Success) return;

            // Совпадение с текущим шагом или с одним из следующих после необязательных
            int i = StepIndex;
            while (i < Procedure.steps.Count)
            {
                var s = Procedure.steps[i];
                if (s.action == a && s.componentId == c.Id)
                {
                    StepIndex = i + 1;
                    StepCompleted?.Invoke(s);
                    if (!Running) Completed?.Invoke();
                    return;
                }
                if (!s.optional && Procedure.strictOrder) break;
                i++;
            }
            Mistakes++;
            MistakeMade?.Invoke($"Не по процедуре: {a} → {c.DisplayName}");
        }
    }
}
