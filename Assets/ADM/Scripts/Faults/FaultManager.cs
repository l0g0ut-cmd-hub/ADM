using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Внедряет неисправность со скрытой причиной и проверяет её устранение:
    /// все эффекты причины сняты И машина вернулась в «ГОТОВ К РАБОТЕ».
    /// </summary>
    public class FaultManager : MonoBehaviour
    {
        public AdmMachine machine;
        [Tooltip("Каталог неисправностей (импорт из docs/kb/faults.json)")]
        public List<FaultDefinition> catalog = new List<FaultDefinition>();

        public FaultDefinition Active { get; private set; }
        public FaultCause Cause { get; private set; }

        void Awake()
        {
            if (machine == null) machine = GetComponent<AdmMachine>();
        }

        /// <summary>Внедрить неисправность. causeIndex меньше 0 — случайная причина.</summary>
        public FaultCause Inject(FaultDefinition f, int causeIndex = -1)
        {
            Active = f;
            Cause = null;
            if (f.causes.Count == 0) return null;
            if (causeIndex < 0 || causeIndex >= f.causes.Count) causeIndex = Random.Range(0, f.causes.Count);
            Cause = f.causes[causeIndex];

            foreach (var e in Cause.effects) Apply(e);
            if (f.blockCode != 0 && machine.Block == 0) machine.SetBlock(f.blockCode);
            machine.Evaluate();
            AdmEvents.RaiseFaultInjected(f, Cause);
            return Cause;
        }

        void Apply(CauseEffect e)
        {
            switch (e.kind)
            {
                case EffectKind.Condition:
                {
                    var c = machine.Get(e.target);
                    if (c == null) { Debug.LogWarning($"[ADM] {Active.id}/{Cause.id}: нет узла {e.target}"); return; }
                    c.SetCondition(e.condition);
                    break;
                }
                case EffectKind.SensorStuck:
                {
                    var c = machine.Get(e.target);
                    if (c == null || c.Sensor == null) { Debug.LogWarning($"[ADM] {Active.id}/{Cause.id}: нет датчика {e.target}"); return; }
                    c.SetCondition(e.condition);
                    c.Sensor.SetStuck(e.stuckValue);
                    break;
                }
                case EffectKind.Line:
                    machine.SetLine(e.target, e.line);
                    break;
                case EffectKind.Override:
                    machine.SetOverride(e.key, e.value, e.target);
                    break;
            }
        }

        /// <summary>Сняты ли все эффекты причины.</summary>
        public bool CauseCleared()
        {
            if (Cause == null) return true;
            foreach (var e in Cause.effects)
            {
                switch (e.kind)
                {
                    case EffectKind.Condition:
                    {
                        var c = machine.Get(e.target);
                        if (c != null && c.Condition != ComponentCondition.Ok) return false;
                        break;
                    }
                    case EffectKind.SensorStuck:
                    {
                        var c = machine.Get(e.target);
                        if (c != null && (c.Condition != ComponentCondition.Ok || (c.Sensor != null && c.Sensor.Stuck))) return false;
                        break;
                    }
                    case EffectKind.Line:
                        if (machine.GetLine(e.target) != LineState.Ok) return false;
                        break;
                    case EffectKind.Override:
                        // Переопределение с условием снятия (калибровка, перезагрузка, замена) должно уйти само
                        if (!string.IsNullOrEmpty(e.target) && machine.HasOverride(e.key)) return false;
                        break;
                }
            }
            return true;
        }

        /// <summary>Можно ли снять блокировку неисправности при выходе из сервисного режима.</summary>
        public bool ReadyToUnblock() => Active == null || CauseCleared();

        public void Clear() { Active = null; Cause = null; }

        public void CheckResolved()
        {
            if (Active == null || !CauseCleared() || !machine.IsReady) return;
            foreach (var e in Cause.effects)
                if (e.kind == EffectKind.Override && string.IsNullOrEmpty(e.target)) machine.ClearOverride(e.key);
            var f = Active; var c = Cause;
            Active = null; Cause = null;
            AdmEvents.RaiseFaultResolved(f, c);
        }

        void Update()
        {
            if (Active != null && Time.frameCount % 10 == 0) CheckResolved();
        }
    }
}
