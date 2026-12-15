namespace Adm
{
    /// <summary>Действие пользователя над узлом.</summary>
    public enum ActionType
    {
        Inspect, Open, Close, Unlock, Lock, Remove, Install,
        Clean, ClearJam, Replace, Adjust, Connect, Disconnect,
        PowerOn, PowerOff, Measure, Ring,
        AuthService, AuthCollector, CallCollector,
        BoardPlus, BoardMinus, BoardSet,
        AuthCashier, InsertBanknote, TerminalRed
    }

    /// <summary>Техническое состояние узла.</summary>
    public enum ComponentCondition { Ok, Dirty, Jammed, Damaged, Misaligned }

    /// <summary>Зона машины.</summary>
    public enum AdmZone { Head, ServiceDrawer, ValidatorDrawer, Safe, Rear, External }

    /// <summary>Как узел двигается при открытии.</summary>
    public enum MotionKind { None, Hinge, Slide }

    /// <summary>Режим работы прошивки (код состояния АДМ 1…5).</summary>
    public enum FirmwareMode { Off, Booting, Ready, Deposit, Service, Collection }

    /// <summary>Состояние разъёма или линии.</summary>
    public enum LineState { Ok, Loose, Unplugged, Broken, Dead }

    public enum TrainingMode { Learn, Practice, Exam }

    /// <summary>Результат попытки действия.</summary>
    public readonly struct ActionResult
    {
        public readonly bool Success;
        public readonly string Message;
        public readonly bool SafetyViolation;

        public ActionResult(bool success, string message, bool safetyViolation = false)
        {
            Success = success;
            Message = message;
            SafetyViolation = safetyViolation;
        }

        public static ActionResult Ok(string msg = "") => new ActionResult(true, msg);
        public static ActionResult Fail(string msg) => new ActionResult(false, msg);
        public static ActionResult Unsafe(string msg) => new ActionResult(false, msg, true);
        /// <summary>Действие выполнено, но нарушена ТБ (например, CR2032 на обесточенной плате).</summary>
        public static ActionResult DoneUnsafe(string msg) => new ActionResult(true, msg, true);
    }
}
