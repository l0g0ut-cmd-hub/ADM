using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Внедряет неисправность и проверяет её устранение.</summary>
    public class FaultManager : MonoBehaviour
    {
        public AdmMachine machine;
        [Tooltip("Каталог неисправностей, доступных в тренажёре")]
        public List<FaultDefinition> catalog = new List<FaultDefinition>();

        public FaultDefinition Active { get; private set; }

        void Awake()
        {
            if (machine == null) machine = GetComponent<AdmMachine>();
        }

        public void Inject(FaultDefinition f)
        {
            Active = f;
            foreach (var e in f.effects)
            {
                var c = machine.Get(e.componentId);
                if (c == null) { Debug.LogWarning($"[ADM] {f.id}: нет узла {e.componentId}"); continue; }
                c.ApplySpec(e);
            }
            machine.ShowFault(f);
            AdmEvents.RaiseFaultInjected(f);
        }

        public void Clear() { Active = null; _pending = null; }

        public bool ConditionsMet()
        {
            if (Active == null) return true;
            foreach (var s in Active.resolvedWhen)
            {
                var c = machine.Get(s.componentId);
                if (c == null || !c.Matches(s)) return false;
            }
            return true;
        }

        /// <summary>Вызывается самотестом. True — неисправность устранена.</summary>
        internal bool TryResolveOnSelfTest()
        {
            if (Active == null) return true;
            if (!ConditionsMet()) return false;
            _pending = Active;
            Active = null;
            return true;
        }

        FaultDefinition _pending;

        /// <summary>
        /// Публикует событие устранения после того, как все подписчики
        /// получили само действие (чтобы процедура успела засчитать последний шаг).
        /// </summary>
        internal void FlushResolved()
        {
            if (_pending == null) return;
            var f = _pending;
            _pending = null;
            AdmEvents.RaiseFaultResolved(f);
        }

        void OnEnable() => AdmEvents.ActionPerformed += OnAction;
        void OnDisable() => AdmEvents.ActionPerformed -= OnAction;

        // Неисправности без обязательного самотеста закрываются сразу после выполнения условий.
        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            if (Active == null || !r.Success || Active.requiresSelfTest) return;
            if (ConditionsMet())
            {
                _pending = Active;
                Active = null;
            }
        }
    }
}
