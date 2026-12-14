namespace Adm
{
    /// <summary>Действие пользователя над узлом.</summary>
    public enum ActionType
    {
        Inspect, Open, Close, Unlock, Lock, Remove, Install,
        Clean, ClearJam, Replace, Connect, Disconnect,
        PowerOn, PowerOff, Reset, Test
    }

    /// <summary>Техническое состояние узла.</summary>
    public enum ComponentCondition { Ok, Dirty, Jammed, Damaged, Misaligned }

    /// <summary>Зона машины (разделение по данным производителя).</summary>
    public enum AdmZone { Body, Operator, Service, Safe, External }

    /// <summary>Режим работы машины.</summary>
    public enum MachineState { Off, Booting, Idle, Deposit, Error, Service }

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
    }
}
