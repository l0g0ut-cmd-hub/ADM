using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Корень машины: реестр узлов, питание, режим и дисплей.
    /// Все действия пользователя проходят через Perform().
    /// </summary>
    public class AdmMachine : MonoBehaviour
    {
        // id системных узлов. Уточнить по документации.
        public const string PowerSwitchId = "power_switch";
        public const string ControllerId = "controller";

        public FaultManager faults;
        public float bootSeconds = 2f;

        public MachineState State { get; private set; } = MachineState.Off;
        public bool Powered { get; private set; }
        public string DisplayCode { get; private set; } = "";
        public string DisplayText { get; private set; } = "";

        readonly Dictionary<string, AdmComponent> _components = new Dictionary<string, AdmComponent>();
        public IEnumerable<AdmComponent> Components => _components.Values;

        Coroutine _boot;

        bool _inited;

        void Awake() => Init();

        /// <summary>Регистрация узлов. Вызывается из Awake; публичный — для проверки в редакторе (CI).</summary>
        public void Init()
        {
            if (_inited) return;
            _inited = true;
            if (faults == null) faults = GetComponent<FaultManager>();
            foreach (var c in GetComponentsInChildren<AdmComponent>(true))
            {
                if (_components.ContainsKey(c.Id))
                {
                    Debug.LogError($"[ADM] Дублирующийся id узла: {c.Id}", c);
                    continue;
                }
                _components[c.Id] = c;
                c.Init();
                c.Bind(this);
            }
        }

        public AdmComponent Get(string id) =>
            id != null && _components.TryGetValue(id, out var c) ? c : null;

        /// <summary>Единая точка входа для действий пользователя.</summary>
        public ActionResult Perform(AdmComponent c, ActionType a)
        {
            var r = c.Apply(a);
            AdmEvents.RaiseAction(c, a, r);
            if (faults != null) faults.FlushResolved();
            return r;
        }

        /// <summary>Вернуть машину в исправное выключенное состояние.</summary>
        public void ResetAll()
        {
            if (_boot != null) { StopCoroutine(_boot); _boot = null; }
            foreach (var c in _components.Values) c.ResetToDefault();
            Powered = false;
            SetState(MachineState.Off, "", "");
        }

        public void SetPowerImmediate(bool on)
        {
            Powered = on;
            if (on) SetState(MachineState.Idle, "", "Готов к работе");
            else SetState(MachineState.Off, "", "");
        }

        internal ActionResult HandleSystemAction(AdmComponent source, ActionType a)
        {
            switch (a)
            {
                case ActionType.PowerOn:
                    if (Powered) return ActionResult.Fail("Уже включено");
                    Powered = true;
                    if (bootSeconds <= 0f) RunSelfTest();   // мгновенная загрузка (проверка в CI)
                    else _boot = StartCoroutine(Boot());
                    return ActionResult.Ok("Питание включено");

                case ActionType.PowerOff:
                    if (!Powered) return ActionResult.Fail("Уже выключено");
                    if (_boot != null) { StopCoroutine(_boot); _boot = null; }
                    Powered = false;
                    SetState(MachineState.Off, "", "");
                    return ActionResult.Ok("Питание выключено");

                case ActionType.Reset:
                case ActionType.Test:
                    if (!Powered) return ActionResult.Fail("Нет питания");
                    return RunSelfTest();
            }
            return ActionResult.Fail("Неизвестная команда");
        }

        IEnumerator Boot()
        {
            SetState(MachineState.Booting, "", "Загрузка...");
            yield return new WaitForSeconds(bootSeconds);
            RunSelfTest();
            if (faults != null) faults.FlushResolved();
            _boot = null;
        }

        /// <summary>Самотест: общая проверка узлов плюс условие активной неисправности.</summary>
        public ActionResult RunSelfTest()
        {
            var problem = FindGenericProblem();
            if (problem != null)
            {
                SetState(MachineState.Error, "TEST", problem);
                return ActionResult.Fail("Самотест: " + problem);
            }
            if (faults != null && faults.Active != null && !faults.TryResolveOnSelfTest())
            {
                var f = faults.Active;
                SetState(MachineState.Error, f.displayCode, f.displayText);
                return ActionResult.Fail($"Самотест: {f.displayCode} {f.displayText}");
            }
            SetState(MachineState.Idle, "", "Готов к работе");
            return ActionResult.Ok("Самотест пройден");
        }

        string FindGenericProblem()
        {
            foreach (var c in _components.Values)
            {
                var d = c.definition;
                if (d == null) continue;
                if (d.removable && !c.Installed) return $"не установлен: {c.DisplayName}";
                if (d.openable && c.IsOpen) return $"открыто: {c.DisplayName}";
                if (!c.AllConnected()) return $"не подключён: {c.DisplayName}";
                if (c.Condition == ComponentCondition.Damaged || c.Condition == ComponentCondition.Jammed)
                    return $"{AdmComponent.ConditionRu(c.Condition)}: {c.DisplayName}";
            }
            return null;
        }

        /// <summary>Показать код неисправности на дисплее (если машина включена).</summary>
        public void ShowFault(FaultDefinition f)
        {
            if (Powered && State != MachineState.Booting)
                SetState(MachineState.Error, f.displayCode, f.displayText);
        }

        void SetState(MachineState s, string code, string text)
        {
            State = s;
            DisplayCode = code;
            DisplayText = text;
            AdmEvents.RaiseState(s);
        }
    }
}
