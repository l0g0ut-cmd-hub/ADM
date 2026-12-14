using System;

namespace Adm
{
    /// <summary>Глобальная шина событий симуляции.</summary>
    public static class AdmEvents
    {
        public static event Action<AdmComponent, ActionType, ActionResult> ActionPerformed;
        public static event Action<FirmwareMode> ModeChanged;
        public static event Action<FaultDefinition, FaultCause> FaultInjected;
        public static event Action<FaultDefinition, FaultCause> FaultResolved;
        public static event Action<AdmComponent, bool> PartReplaced;
        public static event Action<AdmComponent> Selected;

        internal static void RaiseAction(AdmComponent c, ActionType a, ActionResult r) => ActionPerformed?.Invoke(c, a, r);
        internal static void RaiseMode(FirmwareMode m) => ModeChanged?.Invoke(m);
        internal static void RaiseFaultInjected(FaultDefinition f, FaultCause c) => FaultInjected?.Invoke(f, c);
        internal static void RaiseFaultResolved(FaultDefinition f, FaultCause c) => FaultResolved?.Invoke(f, c);
        internal static void RaisePartReplaced(AdmComponent c, bool wasFaulty) => PartReplaced?.Invoke(c, wasFaulty);
        public static void RaiseSelected(AdmComponent c) => Selected?.Invoke(c);
    }
}
