using System;

namespace Adm
{
    /// <summary>Глобальная шина событий симуляции.</summary>
    public static class AdmEvents
    {
        public static event Action<AdmComponent, ActionType, ActionResult> ActionPerformed;
        public static event Action<MachineState> StateChanged;
        public static event Action<FaultDefinition> FaultInjected;
        public static event Action<FaultDefinition> FaultResolved;
        public static event Action<AdmComponent> Selected;

        internal static void RaiseAction(AdmComponent c, ActionType a, ActionResult r) => ActionPerformed?.Invoke(c, a, r);
        internal static void RaiseState(MachineState s) => StateChanged?.Invoke(s);
        internal static void RaiseFaultInjected(FaultDefinition f) => FaultInjected?.Invoke(f);
        internal static void RaiseFaultResolved(FaultDefinition f) => FaultResolved?.Invoke(f);
        public static void RaiseSelected(AdmComponent c) => Selected?.Invoke(c);
    }
}
